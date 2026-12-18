using ResumableFunctions.Admin.UI.Models;

namespace ResumableFunctions.Admin.UI.Services
{
    /// <summary>
    /// Projects the saved wait tree for a registered workflow version.
    /// </summary>
    public interface ITopologyExtractorService
    {
        Task<TopologyGraphViewModel?> ExtractTopologyAsync(string workflowName, int version, CancellationToken ct = default);
    }
}
