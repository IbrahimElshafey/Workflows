using ResumableFunctions.Abstraction.DTOs;

namespace ResumableFunctions.SignalSender;

internal sealed class WorkflowSignalSender(Func<SignalDto, Task> dispatch) : IWorkflowSignalSender
{
    public Task SendSignalAsync(string signalIdentifier, object data,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signalIdentifier);
        cancellationToken.ThrowIfCancellationRequested();

        return dispatch(new SignalDto
        {
            Id = Guid.NewGuid(),
            SignalIdentifier = signalIdentifier,
            Data = data,
            ClientSentTime = DateTime.UtcNow
        });
    }
}
