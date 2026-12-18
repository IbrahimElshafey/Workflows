namespace ResumableFunctions.SignalSender;

/// <summary>
/// Sends named signals to the workflow orchestrator.
/// </summary>
public interface IWorkflowSignalSender
{
    /// <summary>
    /// Sends a signal using the identifier and payload type expected by the workflow definition.
    /// </summary>
    /// <param name="signalIdentifier">The signal identifier registered by the workflow.</param>
    /// <param name="data">The signal payload. IPC transports require a serializable payload.</param>
    /// <param name="cancellationToken">Token checked before dispatch begins.</param>
    Task SendSignalAsync(string signalIdentifier, object data,
        CancellationToken cancellationToken = default);
}
