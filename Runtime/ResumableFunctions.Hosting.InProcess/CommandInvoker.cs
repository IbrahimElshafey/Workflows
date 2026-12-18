using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Runner;
using ResumableFunctions.Communication.Abstraction;
using ResumableFunctions.Primitives;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Hosting.InProcess;

internal sealed class WorkflowCommandContext : IWorkflowCommandContext
{
    public Guid WorkflowInstanceId { get; private set; }
    public string CommandId { get; private set; } = string.Empty;
    public void SetContext(Guid workflowInstanceId, string commandId) =>
        (WorkflowInstanceId, CommandId) = (workflowInstanceId, commandId);
}

internal abstract class CommandInvoker
{
    public static async Task<CommandResultEntity?> InvokeAsync(IServiceProvider services,
        CommandDispatchNotification message, Guid instanceId, CancellationToken token)
    {
        services.GetService<IWorkflowCommandContext>()?.SetContext(instanceId, message.CommandWaitId);
        var key = message.HandlerKey;
        var registry = services.GetService<CommandRegistryOptions>();
        var workflows = services.GetService<IWorkflowRegistry>();
        Type? input = null, output = null;
        if (registry != null && registry.Commands.TryGetValue(key, out var metadata))
        {
            input = metadata.InputType;
            output = metadata.OutputType;
        }
        else if (workflows != null && workflows.CommandTypes.TryGetValue(key, out var types))
        {
            (input, output) = types;
        }

        if (input != null && output != null)
        {
            var invoker = (CommandInvoker)Activator.CreateInstance(typeof(CommandInvoker<,>).MakeGenericType(input, output))!;
            return await invoker.ExecuteAsync(services, message, instanceId, token);
        }

        return await ForwardAsync(services, message);
    }

    protected static async Task<CommandResultEntity?> ForwardAsync(IServiceProvider services, CommandDispatchNotification message)
    {
        if (message.ExecutionMode != CommandExecutionMode.Deferred)
            throw new InvalidOperationException($"No immediate handler registered for '{message.HandlerKey}'.");
        await services.GetRequiredService<IMessageDispatcher>().DispatchAsync(message);
        return null;
    }

    protected abstract Task<CommandResultEntity?> ExecuteAsync(IServiceProvider services,
        CommandDispatchNotification message, Guid instanceId, CancellationToken token);
}

internal sealed class CommandInvoker<TInput, TOutput> : CommandInvoker
{
    protected override async Task<CommandResultEntity?> ExecuteAsync(IServiceProvider services,
        CommandDispatchNotification message, Guid instanceId, CancellationToken token)
    {
        var key = message.HandlerKey;
        var json = message.CommandData as string ?? JsonConvert.SerializeObject(message.CommandData);
        var input = JsonConvert.DeserializeObject<TInput>(json)
            ?? throw new InvalidOperationException($"Missing input for '{key}'.");
        if (message.ExecutionMode == CommandExecutionMode.Deferred)
        {
            if (services.GetKeyedService<IDispatcher<TInput>>(key) is { } dispatcher)
                await dispatcher.DispatchAsync(input, message.CommandWaitId, instanceId, token);
            else if (services.GetService<IDeferredCommandDispatcher<TInput>>() is { } legacy)
                await legacy.DispatchAsync(input, message.CommandWaitId, instanceId, token);
            else
                return await ForwardAsync(services, message);
            return null;
        }

        if (message.ExecutionMode != CommandExecutionMode.Immediate)
            throw new InvalidOperationException($"Unknown execution mode for '{key}'.");

        TOutput result;
        if (services.GetKeyedService<ICommandHandler<TInput, TOutput>>(key) is { } handler)
            result = await handler.HandleAsync(input, token);
        else if (services.GetKeyedService<Func<IServiceProvider, TInput, TOutput>>(key) is { } function)
            result = function(services, input);
        else if ((services.GetKeyedService<IImmediateCommandHandler<TInput, TOutput>>(key)
            ?? services.GetService<IImmediateCommandHandler<TInput, TOutput>>()) is { } immediate)
            result = await immediate.HandleAsync(input, token);
        else
            throw new InvalidOperationException($"No immediate handler registered for '{key}'.");

        return CommandResultInboxWriter.Create(message.CommandWaitId, result, true);
    }
}
