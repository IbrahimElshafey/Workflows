using System;
using Microsoft.Extensions.DependencyInjection;

namespace Workflows.Hosting.InProcess
{
    public static class InProcessHostSqliteExtensions
    {
        /// <summary>
        /// Registers the in-process host with SQLite storage.
        /// </summary>
        public static IServiceCollection AddWorkflowsInProcessHost(this IServiceCollection services, string connectionString)
        {
            return services.AddWorkflowsInProcessHost(connectionString, static (s, cs) => s.AddWorkflowsSqlite(cs));
        }

        /// <summary>
        /// Registers the in-process host with SQLite storage.
        /// </summary>
        public static IServiceCollection AddWorkflowsInProcessHost(
            this IServiceCollection services, string connectionString, bool runScheduler)
        {
            return services.AddWorkflowsInProcessHost(
                connectionString, static (s, cs) => s.AddWorkflowsSqlite(cs), runScheduler);
        }
    }
}
