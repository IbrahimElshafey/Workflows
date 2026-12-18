using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Abstraction.Helpers;
using ResumableFunctions.Communication.Abstraction;
using ResumableFunctions.Shared.Serialization;

namespace ResumableFunctions.Shared
{
    public static class DI
    {
        public static IServiceCollection AddResumableFunctionsShared(this IServiceCollection services)
        {
            services.AddSingleton<IObjectSerializer, JsonObjectSerializer>();
            services.AddSingleton<IExpressionSerializer, ExpressionSerializer>();
            services.AddSingleton<ITransportFactory, DefaultTransportFactory>();

            return services;
        }
    }
}
