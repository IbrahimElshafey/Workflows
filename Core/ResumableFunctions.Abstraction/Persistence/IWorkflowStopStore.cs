using System;
using System.Threading;
using System.Threading.Tasks;

namespace ResumableFunctions.Abstraction.Persistence;

/// <summary>Stops an unlocked run, optionally leaving its selected rollback active for the compensation worker.</summary>
public interface IWorkflowStopStore
{
    Task<bool> TryStopAsync(Guid instanceId, string? compensationToken, CancellationToken ct = default);
}
