using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Orchestrator;
using ResumableFunctions.Abstraction.Persistence;
using ResumableFunctions.Abstraction.Runner;
using ResumableFunctions.Communication.Abstraction;
using ResumableFunctions.Storage.EntityFrameworkCore;
using ResumableFunctions.Orchestrator;
using ResumableFunctions.Runner;
using ResumableFunctions.Timers;
using ResumableFunctions.SignalSender;

namespace ResumableFunctions.Hosting.InProcess
{
    public static class InProcessHost
    {
        /// <summary>
        /// Registers the in-process host against a store adapter selected by the caller,
        /// e.g. <c>s => s.AddResumableFunctionsPostgres(connectionString)</c>.
        /// </summary>
        public static IServiceCollection AddResumableFunctionsInProcessHost(
            this IServiceCollection services,
            Action<IServiceCollection> registerStore)
        {
            return services.AddResumableFunctionsInProcessHost(registerStore, runScheduler: true);
        }

        /// <summary>
        /// Registers the in-process host against a store adapter selected by the caller,
        /// e.g. <c>s => s.AddResumableFunctionsPostgres(connectionString)</c>.
        /// </summary>
        public static IServiceCollection AddResumableFunctionsInProcessHost(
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
        /// e.g. <c>AddResumableFunctionsPostgres</c> for a Postgres-backed host.
        /// </summary>
        public static IServiceCollection AddResumableFunctionsInProcessHost(
            this IServiceCollection services,
            string connectionString,
            Action<IServiceCollection, string> registerStore)
        {
            return services.AddResumableFunctionsInProcessHost(connectionString, registerStore, runScheduler: true);
        }

        public static IServiceCollection AddResumableFunctionsInProcessHost(
            this IServiceCollection services,
            string connectionString,
            Action<IServiceCollection, string> registerStore,
            bool runScheduler)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (string.IsNullOrEmpty(connectionString)) throw new ArgumentNullException(nameof(connectionString));
            if (registerStore == null) throw new ArgumentNullException(nameof(registerStore));

            return services.AddResumableFunctionsInProcessHost(s => registerStore(s, connectionString), runScheduler);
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
            // CompensationWorkerOptions singleton before calling AddResumableFunctionsInProcessHost.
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

            services.AddScoped<ResumableFunctions.Orchestrator.IWorkflowCloner, ResumableFunctions.Orchestrator.WorkflowCloner>();
            services.AddScoped<ResumableFunctions.Orchestrator.ISignalPreFilter, ResumableFunctions.Orchestrator.SignalPreFilter>();
            services.AddScoped<ResumableFunctions.Orchestrator.Orchestrator>();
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
