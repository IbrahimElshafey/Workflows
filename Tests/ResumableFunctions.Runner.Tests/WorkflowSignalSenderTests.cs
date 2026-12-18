using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Orchestrator;
using ResumableFunctions.Communication.Abstraction;
using ResumableFunctions.SignalSender;
using Xunit;

namespace ResumableFunctions.Runner.Tests;

public class WorkflowSignalSenderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SenderUsesTheSelectedDestination(bool useIpc)
    {
        var destination = new RecordingDestination();
        var services = new ServiceCollection();
        services.AddWorkflowSignalSender();

        if (useIpc)
        {
            services.AddSingleton<IMessageDispatcher>(destination);
            services.AddWorkflowIpcSignalSender();
            services.AddWorkflowSignalSender();
        }
        else
        {
            services.AddScoped<IOrchestrator>(_ => destination);
        }

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        Assert.Empty(scope.ServiceProvider.GetServices<IHostedService>());

        var sender = Assert.Single(scope.ServiceProvider.GetServices<IWorkflowSignalSender>());
        var payload = new { PaymentId = 42 };
        await sender.SendSignalAsync("Payments.Completed", payload);

        var signal = Assert.Single(useIpc ? destination.Remote : destination.Local);
        Assert.Equal("Payments.Completed", signal.SignalIdentifier);
        Assert.Same(payload, signal.Data);
        Assert.Empty(useIpc ? destination.Local : destination.Remote);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            sender.SendSignalAsync("Payments.Completed", payload, new CancellationToken(true)));
        Assert.Single(useIpc ? destination.Remote : destination.Local);
    }

    private sealed class RecordingDestination : IMessageDispatcher, IOrchestrator
    {
        public List<SignalDto> Local { get; } = new();
        public List<SignalDto> Remote { get; } = new();

        public Task ProcessSignalAsync(SignalDto signalDto)
        {
            Local.Add(signalDto);
            return Task.CompletedTask;
        }

        public Task DispatchAsync<T>(T message)
        {
            Remote.Add(Assert.IsType<SignalDto>(message));
            return Task.CompletedTask;
        }

        public Task<TResponse> DispatchAndReceiveAsync<TRequest, TResponse>(TRequest message)
            => throw new NotSupportedException();

        public Task ProcessCommandResultAsync(CommandResultDto commandResultDto)
            => throw new NotSupportedException();

        public Task<Guid> StartWorkflowAsync(string workflowName, int version, object input)
            => throw new NotSupportedException();

        public Task CancelWorkflowAsync(Guid instanceId, string token, string reason = "")
            => throw new NotSupportedException();
    }
}
