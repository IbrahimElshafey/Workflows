using Workflows.Abstraction.DTOs;

namespace Workflows.Timers
{
    public interface ITimerSignalDispatcher
    {
        Task DispatchAsync(SignalDto signal);
    }
}
