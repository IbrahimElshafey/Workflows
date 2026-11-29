using System.Threading.Tasks;
using Workflows.Abstraction.DTOs;
using Workflows.Abstraction.Orchestrator;
using Workflows.Timers;

namespace Workflows.Hosting.InProcess
{
    internal sealed class OrchestratorTimerSignalDispatcher(IOrchestrator orchestrator) : ITimerSignalDispatcher
    {
        public Task DispatchAsync(SignalDto signal) => orchestrator.ProcessSignalAsync(signal);
    }
}
