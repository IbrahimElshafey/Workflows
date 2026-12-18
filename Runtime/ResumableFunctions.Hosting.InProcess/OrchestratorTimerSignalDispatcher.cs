using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Orchestrator;
using ResumableFunctions.Timers;

namespace ResumableFunctions.Hosting.InProcess
{
    internal sealed class OrchestratorTimerSignalDispatcher(IOrchestrator orchestrator) : ITimerSignalDispatcher
    {
        public Task DispatchAsync(SignalDto signal) => orchestrator.ProcessSignalAsync(signal);
    }
}
