using System;
using ResumableFunctions.Abstraction.DTOs;

namespace ResumableFunctions.Orchestrator
{
    public interface IWorkflowCloner
    {
        WorkflowStateDto CloneStateWithNewIds(WorkflowStateDto source, out string newTriggeringWaitId, string oldTriggeringWaitId);
    }
}
