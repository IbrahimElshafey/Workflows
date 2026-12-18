namespace ResumableFunctions.Primitives
{
    /// <summary>
    /// Defines who receives the command result and how execution resumes.
    /// </summary>
    public enum CommandExecutionMode
    {
        /// <summary>
        /// The executor calls a local handler after commit and stores its returned result in the inbox.
        /// </summary>
        Immediate,

        /// <summary>
        /// The orchestrator receives the result as an incoming signal and reactivates
        /// the runner later, allowing the workflow state to be persisted between invocations.
        /// </summary>
        Deferred
    }
}
