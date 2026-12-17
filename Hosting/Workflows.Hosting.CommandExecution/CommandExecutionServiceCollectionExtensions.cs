using Microsoft.Extensions.DependencyInjection;
using Workflows.Hosting.CommandExecution.Internal;

namespace Workflows.Hosting.CommandExecution
{
    public static class CommandExecutionServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the hosted worker for deferred commands. Configure an
        /// <c>IMessageSubscriber</c>, <c>IMessageDispatcher</c>, and <c>IObjectSerializer</c>
        /// in the worker host.
        /// </summary>
        public static CommandExecutionBuilder AddWorkflowsCommandExecution(this IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);

            var registry = new CommandExecutorRegistry();
            services.AddSingleton(registry);
            services.AddHostedService<CommandExecutorWorker>();

            return new CommandExecutionBuilder(services, registry);
        }
    }
}
