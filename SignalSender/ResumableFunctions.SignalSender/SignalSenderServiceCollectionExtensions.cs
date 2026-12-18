using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResumableFunctions.Abstraction.Orchestrator;
using ResumableFunctions.Communication.Abstraction;

namespace ResumableFunctions.SignalSender;

public static class SignalSenderServiceCollectionExtensions
{
    /// <summary>
    /// Registers a scoped client that sends signals directly to the local orchestrator.
    /// </summary>
    public static IServiceCollection AddWorkflowSignalSender(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<IWorkflowSignalSender>(sp =>
            new WorkflowSignalSender(sp.GetRequiredService<IOrchestrator>().ProcessSignalAsync));
        return services;
    }

    /// <summary>
    /// Selects transport-based signal dispatch. Configure an <see cref="IMessageDispatcher"/>
    /// with a route for <c>SignalDto</c> to the remote orchestrator.
    /// </summary>
    public static IServiceCollection AddWorkflowIpcSignalSender(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.RemoveAll<IWorkflowSignalSender>();
        services.AddScoped<IWorkflowSignalSender>(sp =>
            new WorkflowSignalSender(sp.GetRequiredService<IMessageDispatcher>().DispatchAsync));
        return services;
    }
}
