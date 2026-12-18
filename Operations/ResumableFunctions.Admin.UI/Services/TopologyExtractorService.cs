using Microsoft.EntityFrameworkCore;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Admin.UI.Models;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Admin.UI.Services
{
    public class TopologyExtractorService : ITopologyExtractorService
    {
        private readonly ResumableFunctionsDbContext _dbContext;

        public TopologyExtractorService(ResumableFunctionsDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public async Task<TopologyGraphViewModel?> ExtractTopologyAsync(string workflowName, int version, CancellationToken ct = default)
        {
            // Try to extract topology from the first-wait template instance created at registration time.
            var templateInstance = await _dbContext.WorkflowInstances
                .AsNoTracking()
                .Where(i => i.WorkflowType == workflowName && i.WorkflowVersion == version)
                .OrderBy(i => i.Created)
                .FirstOrDefaultAsync(ct);

            var graph = new TopologyGraphViewModel();
            if (templateInstance?.Waits == null || templateInstance.Waits.Count == 0) return graph;

            await WorkflowStore.HydrateExternalChildWaitsAsync(_dbContext, templateInstance.Id, templateInstance.Waits, ct);
            graph.Nodes.Add(new TopologyNodeViewModel { Id = "start", Label = "Start", Type = "Start" });
            AddChildren(graph, "start", templateInstance.Waits);
            return graph;
        }

        private static void AddChildren(TopologyGraphViewModel graph, string parent, IEnumerable<WaitInfrastructureDto>? waits)
        {
            if (waits == null) return;
            foreach (var wait in waits)
            {
                var id = $"wait-{graph.Nodes.Count}";
                graph.Nodes.Add(MapWaitToNode(wait, id));
                graph.Edges.Add(new TopologyEdgeViewModel { From = parent, To = id });
                AddChildren(graph, id, wait.ChildWaits);
                if (wait is ExternalGroupWaitDto group) AddChildren(graph, id, group.ExternalChildWaits);
            }
        }

        private static TopologyNodeViewModel MapWaitToNode(WaitInfrastructureDto wait, string nodeId)
        {
            var node = new TopologyNodeViewModel
            {
                Id = nodeId,
                Label = string.IsNullOrEmpty(wait.WaitName) ? wait.WaitType.ToString() : wait.WaitName,
                Type = wait.WaitType.ToString()
            };

            switch (wait)
            {
                case SignalWaitDto signalWait:
                    node.SignalIdentifier = signalWait.SignalIdentifier;
                    break;
                case TimeWaitDto timeWait:
                    node.UniqueMatchId = timeWait.UniqueMatchId;
                    break;
                case CommandWaitDto commandWait:
                    node.HandlerKey = commandWait.HandlerKey;
                    break;
                case CompensationWaitDto compensationWait:
                    node.CompensationToken = compensationWait.Token;
                    break;
            }

            return node;
        }
    }
}
