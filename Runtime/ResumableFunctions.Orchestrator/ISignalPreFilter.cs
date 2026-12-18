using System;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;

namespace ResumableFunctions.Orchestrator
{
    public interface ISignalPreFilter
    {
        bool IsMatch(SignalWaitDto signalWait, SignalDto signalDto, WorkflowStateDto state);
    }
}
