using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ResumableFunctions.Admin.UI.Services;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Admin.UI.Extensions
{
    public static class AdminUIServiceCollectionExtensions
    {
        /// <summary>
        /// Adds the ResumableFunctions Admin UI module to the ASP.NET Core application.
        /// Reuses the host workflow database if present. Otherwise configures standalone queries using the connection string.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="connectionString">Connection string to the workflows database.</param>
        /// <param name="configureOptions">Optional configuration action.</param>
        public static IServiceCollection AddResumableFunctionsAdminUI(
            this IServiceCollection services,
            string connectionString,
            Action<ResumableFunctionsAdminUIOptions>? configureOptions = null)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
            var options = Configure(services, configureOptions);
            if (services.Any(d => d.ServiceType == typeof(ResumableFunctionsDbContext)))
                return services;

            services.AddDbContext<ResumableFunctionsDbContext>(db =>
            {
                switch (options.Provider)
                {
                    case AdminDbProvider.Sqlite: db.UseSqlite(connectionString); break;
                    case AdminDbProvider.SqlServer: db.UseSqlServer(connectionString); break;
                    case AdminDbProvider.Postgres: db.UseNpgsql(connectionString); break;
                    default: throw new NotSupportedException($"Unsupported provider {options.Provider}.");
                }
            });
            return services;
        }

        /// <summary>Uses the host's workflow database or custom admin query service.</summary>
        public static IServiceCollection AddResumableFunctionsAdminUI(this IServiceCollection services,
            Action<ResumableFunctionsAdminUIOptions>? configureOptions = null)
        {
            ArgumentNullException.ThrowIfNull(services);
            Configure(services, configureOptions);
            return services;
        }

        private static ResumableFunctionsAdminUIOptions Configure(IServiceCollection services,
            Action<ResumableFunctionsAdminUIOptions>? configure)
        {
            var options = new ResumableFunctionsAdminUIOptions();
            configure?.Invoke(options);
            options.RoutePrefix = options.RoutePrefix.Trim('/');
            if (options.RoutePrefix.Split('/').Any(part => part.Length == 0 ||
                part.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_')))
                throw new ArgumentException("Use a literal admin path such as ops/workflows.");
            if (options.PageSize < 1 || options.MaxPageSize < 1)
                throw new ArgumentException("Page sizes must be positive.");
            services.AddSingleton(Options.Create(options));

            // Admin services
            if (!services.Any(d => d.ServiceType == typeof(IAdminQueryService)))
            {
                services.AddScoped<IAdminQueryService, AdminQueryService>();
                services.TryAddScoped<ITopologyExtractorService, TopologyExtractorService>();
                services.TryAddScoped<ITraceAggregatorService, TraceAggregatorService>();
                services.TryAddScoped<IMetricsAggregatorService, MetricsAggregatorService>();
            }
            services.TryAddScoped<IAdminCommandService, AdminCommandService>();

            // MVC controllers and Razor views from this assembly
            services
                .AddControllersWithViews(mvc => mvc.Conventions.Add(new AdminConvention(options)))
                .AddApplicationPart(typeof(AdminUIServiceCollectionExtensions).Assembly);

            return options;
        }

        private sealed class AdminConvention(ResumableFunctionsAdminUIOptions options) : IControllerModelConvention
        {
            public void Apply(ControllerModel controller)
            {
                if (controller.ControllerType.Assembly != typeof(AdminConvention).Assembly) return;
                foreach (var selector in controller.Selectors)
                {
                    var route = selector.AttributeRouteModel!;
                    route.Template = $"{options.RoutePrefix}/{route.Template}".TrimEnd('/');
                }
                if (!string.IsNullOrWhiteSpace(options.AuthorizationPolicy))
                    controller.Filters.Add(new AuthorizeFilter(options.AuthorizationPolicy));
            }
        }
    }
}
