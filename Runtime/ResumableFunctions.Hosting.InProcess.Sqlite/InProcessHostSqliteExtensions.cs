using System;
using Microsoft.Extensions.DependencyInjection;

namespace ResumableFunctions.Hosting.InProcess
{
    public static class InProcessHostSqliteExtensions
    {
        /// <summary>
        /// Registers the in-process host with SQLite storage.
        /// </summary>
        public static IServiceCollection AddResumableFunctionsInProcessHost(this IServiceCollection services, string connectionString)
        {
            return services.AddResumableFunctionsInProcessHost(connectionString, static (s, cs) => s.AddResumableFunctionsSqlite(cs));
        }

        /// <summary>
        /// Registers the in-process host with SQLite storage.
        /// </summary>
        public static IServiceCollection AddResumableFunctionsInProcessHost(
            this IServiceCollection services, string connectionString, bool runScheduler)
        {
            return services.AddResumableFunctionsInProcessHost(
                connectionString, static (s, cs) => s.AddResumableFunctionsSqlite(cs), runScheduler);
        }
    }
}
