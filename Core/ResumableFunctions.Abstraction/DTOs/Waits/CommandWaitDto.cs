using System;
using ResumableFunctions.Primitives;

namespace ResumableFunctions.Abstraction.DTOs.Waits
{
    /// <summary>
    /// DTO for Command that stores command execution configuration.
    /// Inherits from WaitInfrastructureDto to maintain compatibility with the wait persistence system.
    /// </summary>
    public class CommandWaitDto : WaitInfrastructureDto
    {
        /// <summary>
        /// The serialized command payload.
        /// Will be populated by the workflow runner when it has access to IObjectSerializer.
        /// </summary>
        public object CommandData { get; set; }

        public object CommandResult { get; set; }

        /// <summary>
        /// Maximum number of retry attempts for command execution.
        /// </summary>
        public int MaxRetryAttempts { get; set; } = 1;

        /// <summary>
        /// Backoff time between retry attempts.
        /// </summary>
        public TimeSpan? RetryBackoff { get; set; }

        /// <summary>
        /// The name of the registered compensation method to run if the workflow rolls back.
        /// </summary>
        public string CompensationMethodName { get; set; }

        /// <summary>
        /// Serialized representation of the cancel action callback.
        /// </summary>
        public string CancelAction { get; set; }

        /// <summary>
        /// Serialized representation of the result action callback.
        /// </summary>
        public string ResultAction { get; set; }
        public string? FailureAction { get; set; }

        /// <summary>
        /// The key used to resolve the command handler from ICommandHandlerFactory.
        /// </summary>
        public string HandlerKey { get; set; }

        /// <summary>
        /// Selects a local result-returning handler or deferred dispatch with a callback.
        /// </summary>
        public CommandExecutionMode ExecutionMode { get; set; } = CommandExecutionMode.Immediate;

        /// <summary>
        /// Tokens associated with this command wait for compensation scoping.
        /// </summary>
        public string[] CompensationTokens { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Hash key for the deferred match expression template.
        /// Null for immediate commands.
        /// </summary>
        public string? MatchTemplateHashKey { get; set; }

        /// <summary>
        /// Instance-specific exact match values evaluated at registration time.
        /// </summary>
        public string? MatchExactMatchPart { get; set; }
    }
}
