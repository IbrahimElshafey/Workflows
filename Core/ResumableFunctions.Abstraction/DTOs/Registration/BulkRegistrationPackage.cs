using System.Collections.Generic;

namespace ResumableFunctions.Abstraction.DTOs.Registration
{
    public class BulkRegistrationPackage
    {
        public string RunnerName { get; set; }

        public List<WorkflowDefinition> ResumableFunctions { get; set; } = new();
        public List<SignalDefinition> Signals { get; set; } = new();
        public List<CommandDefinition> Commands { get; set; } = new();
    }
}