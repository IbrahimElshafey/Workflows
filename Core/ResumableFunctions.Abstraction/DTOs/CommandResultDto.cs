using System;

namespace ResumableFunctions.Abstraction.DTOs
{
    /// <summary>
    /// Data Transfer Object representing the result of a command execution returned from external systems.
    /// </summary>
    public class CommandResultDto
    {
        public string CommandWaitId { get; set; } = string.Empty;
        public object Result { get; set; }
        public DateTime ClientSentTime { get; set; }
        public DateTime OrchestratorReceiveTime { get; set; }
    }
}
