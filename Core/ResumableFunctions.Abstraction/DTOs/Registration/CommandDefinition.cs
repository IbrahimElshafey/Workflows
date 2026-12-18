using System;
using ResumableFunctions.Primitives;

namespace ResumableFunctions.Abstraction.DTOs.Registration
{
    public class CommandDefinition
    {
        /// <summary>
        /// The unique name of the command (e.g., "EmailService.Send").
        /// </summary>
        public string CommandName { get; set; }

        /// <summary>
        /// The .NET type name of the request object sent to the external system.
        /// </summary>
        public string PayloadTypeName { get; set; }
        public string PayloadSchema { get; set; }

        /// <summary>
        /// The .NET type name of the result object expected back.
        /// </summary>
        public string ResultTypeName { get; set; }
        public string ResultSchema { get; set; }

        /// <summary>
        /// Metadata regarding the expected timeout for this command.
        /// </summary>
        public TimeSpan DefaultTimeout { get; set; } = TimeSpan.FromMinutes(5);

        public CommandExecutionMode ExecutionMode { get; set; }

        /// <summary>
        /// True when the command payload type implements IDeferredCommand and supplies a MatchingFunction.
        /// </summary>
        public bool HasMatchingFunction { get; set; }
    }
}
