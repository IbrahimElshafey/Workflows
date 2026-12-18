using ResumableFunctions.Admin.UI.Models;

namespace ResumableFunctions.Admin.UI.Services
{
    /// <summary>
    /// Builds a unified execution trace timeline for a workflow instance.
    /// </summary>
    public interface ITraceAggregatorService
    {
        Task<TraceViewModel?> GetExecutionTraceAsync(Guid instanceId, CancellationToken ct = default);
    }
}
