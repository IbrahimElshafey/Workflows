using Microsoft.Extensions.DependencyInjection;
using Workflows.Abstraction.Helpers;
using Workflows.Communication.Abstraction;
using Workflows.Shared.Serialization;

namespace Workflows.Shared
{
    public static class DI
    {
        public static IServiceCollection AddWorkflowsShared(this IServiceCollection services)
        {
            services.AddSingleton<IObjectSerializer, JsonObjectSerializer>();
            services.AddSingleton<IExpressionSerializer, ExpressionSerializer>();
            services.AddSingleton<ITransportFactory, DefaultTransportFactory>();

            return services;
        }
    }
}
