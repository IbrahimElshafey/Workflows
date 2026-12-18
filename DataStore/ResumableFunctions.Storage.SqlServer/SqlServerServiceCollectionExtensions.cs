using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class SqlServerServiceCollectionExtensions
    {
        public static IServiceCollection AddResumableFunctionsSqlServer(this IServiceCollection services, string connectionString)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (string.IsNullOrEmpty(connectionString)) throw new ArgumentNullException(nameof(connectionString));

            services.AddResumableFunctionsEntityFrameworkCore();

            services.AddDbContext<ResumableFunctionsDbContext>((sp, options) =>
            {
                var interceptor = sp.GetRequiredService<WorkflowAuditingInterceptor>();
                options.UseSqlServer(connectionString)
                       .AddInterceptors(interceptor);
            });

            return services;
        }
    }
}
