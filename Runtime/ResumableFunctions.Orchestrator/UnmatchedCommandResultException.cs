namespace ResumableFunctions.Orchestrator;

public sealed class UnmatchedCommandResultException(string waitId)
    : Exception($"Command result did not match wait '{waitId}'.");
