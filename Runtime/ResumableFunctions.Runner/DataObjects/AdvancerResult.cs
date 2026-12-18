using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;

namespace ResumableFunctions.Runner.DataObjects
{
    public class AdvancerResult
    {
        public WaitInfrastructureDto Wait { get; set; }
        public WorkflowStateObject State { get; set; }
    }
}
