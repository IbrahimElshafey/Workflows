using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Workflows.Abstraction.DTOs;
using Workflows.Abstraction.Orchestrator;
using Workflows.Abstraction.Persistence;
using Workflows.Abstraction.Runner;
using Workflows.Communication.Abstraction;
using Workflows.Storage.EntityFrameworkCore;
using Workflows.Orchestrator;
using Workflows.Runner;
using Workflows.Timers;
using Workflows.SignalSender;

namespace Workflows.Hosting.InProcess
{
    public static class InProcessHost
    {
        /// <summary>
        /// Registers the in-process host against a store adapter selected by the caller,
        /// e.g. <c>s => s.AddWorkflowsPostgres(connectionString)</c>.
        /// </summary>
        public static IServiceCollection AddWorkflowsInProcessHost(
            this IServiceCollection services,
            Action<IServiceCollection> registerStore)
        {
            return services.AddWorkflowsInProcessHost(registerStore, runScheduler: true);
        }

        /// <summary>
        /// Registers the in-process host against a store adapter selected by the caller,
        /// e.g. <c>s => s.AddWorkflowsPostgres(connectionString)</c>.
        /// </summary>
        public static IServiceCollection AddWorkflowsInProcessHost(
            this IServiceCollection services,
            Action<IServiceCollection> registerStore,
            bool runScheduler)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (registerStore == null) throw new ArgumentNullException(nameof(registerStore));

            // 1. EF Core Database Context & Persistence Store Registrations
            registerStore(services);

            return services.AddInProcessHostServices(runScheduler);
        }

        /// <summary>
        /// Registers the in-process host against a store adapter selected by the caller,
        /// e.g. <c>AddWorkflowsPostgres</c> for a Postgres-backed host.
        /// </summary>
        public static IServiceCollection AddWorkflowsInProcessHost(
            this IServiceCollection services,
            string connectionString,
            Action<IServiceCollection, string> registerStore)
        {
            return services.AddWorkflowsInProcessHost(connectionString, registerStore, runScheduler: true);
        }

        public static IServiceCollection AddWorkflowsInProcessHost(
            this IServiceCollection services,
            string connectionString,
            Action<IServiceCollection, string> registerStore,
            bool runScheduler)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (string.IsNullOrEmpty(connectionString)) throw new ArgumentNullException(nameof(connectionString));
            if (registerStore == null) throw new ArgumentNullException(nameof(registerStore));

            return services.AddWorkflowsInProcessHost(s => registerStore(s, connectionString), runScheduler);
        }

        private static IServiceCollection AddInProcessHostServices(this IServiceCollection services, bool runScheduler)
        {
            // Dispatch directly or consume requests created by the standalone timer service.
            if (runScheduler)
                services.TryAddSingleton<TimerScheduleWakeup>();

            var timerMode = runScheduler ? TimerDispatchMode.Direct : TimerDispatchMode.ConsumeRequests;
            services.AddSingleton(sp => ActivatorUtilities.CreateInstance<Scheduler>(sp, timerMode));
            services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<Scheduler>());
            services.AddScoped<ITimerSignalDispatcher, OrchestratorTimerSignalDispatcher>();

            services.AddSingleton<IWorkflowInstanceCache, WorkflowInstanceCache>();
            services.AddSingleton<BackgroundWorkerChannel>();

            // Compensation retry/backoff defaults. Callers may override by registering their own
            // CompensationWorkerOptions singleton before calling AddWorkflowsInProcessHost.
            services.TryAddSingleton<CompensationWorkerOptions>();

            // Default no-op DLQ publisher so CompensationWorker can always resolve one. A publisher
            // registered earlier by the host application wins over this default.
            services.TryAddSingleton<IDlqPublisher, NoOpDlqPublisher>();
            services.AddSingleton<IOutboxNotificationDispatcher, OutboxNotificationDispatcher>();

            services.AddSingleton<WorkflowExecutionChannel>();
            services.AddSingleton<InboxOptions>();
            services.AddScoped<WorkflowExecutionSession>();
            services.AddScoped<WorkflowRunnerClient>(); // Direct DB writer used by Commit Worker
            services.AddScoped<IWorkflowRunnerClient, ChannelWorkflowRunnerClient>(); // Proxied client for the Runner

            services.AddHostedService<RunnerWorker>();
            services.AddHostedService<CoordinatorCommitWorker>();
            services.AddHostedService<CommandExecutorWorker>();
            services.AddHostedService<CompensationWorker>();
            services.AddHostedService<CancelerWorker>();
            services.AddHostedService<InboxPollerWorker>();
            services.AddHostedService<LockExpiryWorker>();

            services.AddScoped<CommandResultInboxWriter>();
            services.TryAddScoped<IWorkflowCommandContext, WorkflowCommandContext>();

            services.AddScoped<Workflows.Orchestrator.IWorkflowCloner, Workflows.Orchestrator.WorkflowCloner>();
            services.AddScoped<Workflows.Orchestrator.ISignalPreFilter, Workflows.Orchestrator.SignalPreFilter>();
            services.AddScoped<Workflows.Orchestrator.Orchestrator>();
            services.AddScoped<IOrchestrator, InboxOrchestrator>();
            services.AddWorkflowSignalSender();
            services.AddScoped<WorkflowVersionRouter>();

            // 4. In-Process Message Transport & Routing Setup
            services.AddSingleton<InProcessMessageTransport>();
            services.AddSingleton<InProcessMessageSubscriber>();

            var routingBuilder = new TransportRoutingBuilder();
            routingBuilder.UseDefault<InProcessMessageTransport, InProcessMessageSubscriber>();
            
            // Explicitly configure rules for runner requests to go through our in-process loopback transport
            routingBuilder.ForMessage<StartWorkflowRequest>()
                .Use<InProcessMessageTransport, InProcessMessageSubscriber>("in-process-runner");
            routingBuilder.ForMessage<WorkflowExecutionRequest>()
                .Use<InProcessMessageTransport, InProcessMessageSubscriber>("in-process-runner");

            services.AddSingleton(routingBuilder);
            services.AddSingleton<ITransportFactory, DefaultTransportFactory>();
            services.AddSingleton<IMessageDispatcher, DefaultMessageDispatcher>();

            // 5. Runner Proxy (resolves IWorkflowRunner to RunnerProxy on the Orchestrator side)
            services.AddScoped<IWorkflowRunner, RunnerProxy>();

            return services;
        }
    }
}
