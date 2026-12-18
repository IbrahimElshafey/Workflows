using ResumableFunctions.Abstraction.DTOs;

namespace ResumableFunctions.Timers
{
    public interface ITimerSignalDispatcher
    {
        Task DispatchAsync(SignalDto signal);
    }
}
