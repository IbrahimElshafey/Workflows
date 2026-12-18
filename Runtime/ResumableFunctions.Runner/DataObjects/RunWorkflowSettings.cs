using ResumableFunctions.Abstraction.Enums;

namespace ResumableFunctions.Runner.DataObjects
{
    public class RunWorkflowSettings
    {
        public WaitStatus WaitStatusIfProcessingError { get; internal set; }
        internal bool UserSerialization { get;  set; }

    }
}


