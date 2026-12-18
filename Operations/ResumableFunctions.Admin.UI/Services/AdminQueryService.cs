using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Abstraction.Runner;
using ResumableFunctions.Primitives;
using ResumableFunctions.Admin.UI.Models;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Admin.UI.Services
{
    public class AdminQueryService : IAdminQueryService
    {
        private readonly ResumableFunctionsDbContext _dbContext;
        private readonly IMetricsAggregatorService _metricsAggregator;
        private readonly ITopologyExtractorService _topologyExtractor;
        private readonly ITraceAggregatorService _traceAggregator;
        private readonly WorkflowRunnerOptions _runnerOptions;

        public AdminQueryService(
            ResumableFunctionsDbContext dbContext,
            IMetricsAggregatorService metricsAggregator,
            ITopologyExtractorService topologyExtractor,
            ITraceAggregatorService traceAggregator,
            WorkflowRunnerOptions? runnerOptions = null)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
            _metricsAggregator = metricsAggregator ?? throw new ArgumentNullException(nameof(metricsAggregator));
            _topologyExtractor = topologyExtractor ?? throw new ArgumentNullException(nameof(topologyExtractor));
            _traceAggregator = traceAggregator ?? throw new ArgumentNullException(nameof(traceAggregator));
            _runnerOptions = runnerOptions ?? new WorkflowRunnerOptions();
        }

        public Task<DashboardViewModel> GetDashboardMetricsAsync(CancellationToken ct = default)
            => _metricsAggregator.GetDashboardMetricsAsync(ct);

        public async Task<InstanceListViewModel> QueryInstancesAsync(
            InstanceFilterViewModel filter,
            int defaultPageSize,
            int maxPageSize,
            CancellationToken ct = default)
        {
            var pageSize = Math.Min(filter.PageSize > 0 ? filter.PageSize : defaultPageSize, maxPageSize);
            var page = Math.Max(filter.Page, 1);

            var query = _dbContext.Runs();

            if (!string.IsNullOrWhiteSpace(filter.InstanceId))
            {
                query = Guid.TryParse(filter.InstanceId, out var instanceId)
                    ? query.Where(i => i.Id == instanceId)
                    : query.Where(i => false);
            }

            if (!string.IsNullOrWhiteSpace(filter.WorkflowType))
            {
                query = query.Where(i => i.WorkflowType == filter.WorkflowType);
            }

            if (filter.Version.HasValue)
                query = query.Where(i => i.WorkflowVersion == filter.Version.Value);

            if (filter.Status.HasValue)
            {
                var statusValue = (int)filter.Status.Value;
                query = query.Where(i => i.Status == statusValue);
            }

            if (filter.CreatedAfter.HasValue)
            {
                var start = DateTime.SpecifyKind(filter.CreatedAfter.Value.Date, DateTimeKind.Utc);
                query = query.Where(i => i.Created >= start);
            }

            if (filter.CreatedBefore.HasValue && filter.CreatedBefore.Value.Date < DateTime.MaxValue.Date)
            {
                var end = DateTime.SpecifyKind(filter.CreatedBefore.Value.Date.AddDays(1), DateTimeKind.Utc);
                query = query.Where(i => i.Created < end);
            }

            if (filter.StuckRollbacks == true)
            {
                var compensationFailedValue = (int)WorkflowInstanceStatus.CompensationFailed;
                query = query.Where(i => i.Status == compensationFailedValue);
            }

            if (filter.HasError.HasValue)
            {
                if (filter.HasError.Value)
                    query = query.Where(i => !string.IsNullOrEmpty(i.ErrorMessage));
                else
                    query = query.Where(i => string.IsNullOrEmpty(i.ErrorMessage));
            }

            var totalCount = await query.CountAsync(ct);

            page = Math.Min(page, Math.Max(0, totalCount - 1) / pageSize + 1);
            filter.PageSize = pageSize;
            filter.Page = page;
            var items = await query
                .OrderByDescending(i => i.Created)
                .ThenBy(i => i.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new InstanceSummaryViewModel
                {
                    Id = i.Id,
                    WorkflowType = i.WorkflowType,
                    WorkflowVersion = i.WorkflowVersion,
                    Status = (WorkflowInstanceStatus)i.Status,
                    Created = i.Created,
                    Modified = i.Modified,
                    CompletedAt = i.CompletedAt,
                    LockedBy = i.LockedBy,
                    LockExpiresAt = i.LockExpiresAt,
                    ActiveWaitsCount = i.ActiveWaitCount,
                    ErrorMessage = i.ErrorMessage,
                    LastAdvanceReason = i.LastAdvanceReason
                })
                .ToListAsync(ct);

            return new InstanceListViewModel
            {
                Filter = filter,
                PagedResult = new PagedResult<InstanceSummaryViewModel>
                {
                    Items = items,
                    Page = page,
                    PageSize = pageSize,
                    TotalCount = totalCount
                }
            };
        }

        public async Task<InstanceDetailViewModel?> GetInstanceDetailAsync(Guid instanceId, bool canExecuteActions, CancellationToken ct = default)
        {
            var instance = await _dbContext.WorkflowInstances.AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == instanceId, ct);

            if (instance == null) return null;

            await WorkflowStore.HydrateExternalChildWaitsAsync(_dbContext, instanceId, instance.Waits, ct);
            var stateObject = instance.StateObject;
            var variablesJson = stateObject?.Instance != null
                ? JsonConvert.SerializeObject(stateObject.Instance, Formatting.Indented)
                : "{}";

            var localsJson = stateObject?.Locals != null
                ? JsonConvert.SerializeObject(stateObject.Locals, Formatting.Indented)
                : "{}";

            var waitTree = BuildWaitTree(instance.Waits);
            var active = Flatten(waitTree).Where(w => w.Status == nameof(WaitStatus.Waiting)).ToList();
            var activeSignalWaits = active.Where(w => !string.IsNullOrEmpty(w.SignalIdentifier))
                .Select(w => new SignalWaitOption
                {
                    WaitId = w.Id, SignalIdentifier = w.SignalIdentifier!, ExactMatchFilter = w.ExactMatchFilter
                }).ToList();
            var subWorkflowDepth = CalculateSubWorkflowDepth(instance.Waits);

            return new InstanceDetailViewModel
            {
                Id = instance.Id,
                WorkflowType = instance.WorkflowType,
                WorkflowVersion = instance.WorkflowVersion,
                Status = (WorkflowInstanceStatus)instance.Status,
                Created = instance.Created,
                Modified = instance.Modified,
                CompletedAt = instance.CompletedAt,
                LockedBy = instance.LockedBy,
                LockedAt = instance.LockedAt,
                LockExpiresAt = instance.LockExpiresAt,
                ErrorMessage = instance.ErrorMessage,
                LastAdvanceReason = instance.LastAdvanceReason,
                VariablesJson = variablesJson,
                LocalsJson = localsJson,
                WaitTree = waitTree,
                CancellationHistory = instance.CancellationHistory ?? new List<ResumableFunctions.Abstraction.DTOs.CancellationHistoryEntry>(),
                CanExecuteActions = canExecuteActions && instance.Status == (int)WorkflowInstanceStatus.Running
                    && !active.Any(w => w.IsFirstWait),
                IsTemplate = active.Any(w => w.IsFirstWait),
                CanStop = active.All(w => w.CommandWaitId == null) && !(instance.LockExpiresAt > DateTime.UtcNow),
                CompensationTokens = active.Where(w => !string.IsNullOrEmpty(w.CompensationToken))
                    .Select(w => w.CompensationToken!).Distinct().ToList(),
                ActiveCancelTokens = active.SelectMany(w => w.CancelTokens).Distinct().ToList(),
                ActiveSignalWaits = activeSignalWaits,
                SubWorkflowDepth = subWorkflowDepth,
                MaxSubWorkflowDepth = _runnerOptions.MaxSubWorkflowDepth
            };
        }

        public async Task<DefinitionListViewModel> GetDefinitionsAsync(CancellationToken ct = default)
        {
            var definitions = await _dbContext.WorkflowDefinitions
                .AsNoTracking()
                .OrderBy(d => d.WorkflowName)
                .ThenBy(d => d.Version)
                .ToListAsync(ct);

            var instanceCounts = await _dbContext.Runs()
                .GroupBy(i => new { i.WorkflowType, i.WorkflowVersion })
                .Select(g => new { g.Key.WorkflowType, g.Key.WorkflowVersion, Count = g.Count() })
                .ToListAsync(ct);

            var groups = definitions
                .GroupBy(d => d.WorkflowName)
                .Select(g => new DefinitionGroupViewModel
                {
                    WorkflowName = g.Key,
                    Versions = g.Select(d => new DefinitionVersionViewModel
                    {
                        WorkflowName = d.WorkflowName,
                        Version = d.Version,
                        WorkflowTypeName = d.WorkflowTypeName,
                        RegisteredAt = d.RegisteredAt,
                        InstanceCount = instanceCounts
                            .FirstOrDefault(c => c.WorkflowType == d.WorkflowName && c.WorkflowVersion == d.Version)?.Count ?? 0
                    }).ToList(),
                    TotalInstances = instanceCounts
                        .Where(c => c.WorkflowType == g.Key)
                        .Sum(c => c.Count)
                })
                .ToList();

            return new DefinitionListViewModel { Groups = groups };
        }

        public async Task<DefinitionDetailViewModel?> GetDefinitionDetailAsync(string workflowName, int version, CancellationToken ct = default)
        {
            var definition = await _dbContext.WorkflowDefinitions
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.WorkflowName == workflowName && d.Version == version, ct);

            if (definition == null) return null;

            var instanceCount = await _dbContext.Runs()
                .CountAsync(i => i.WorkflowType == workflowName && i.WorkflowVersion == version, ct);

            var topology = await _topologyExtractor.ExtractTopologyAsync(workflowName, version, ct);

            return new DefinitionDetailViewModel
            {
                WorkflowName = definition.WorkflowName,
                Version = definition.Version,
                WorkflowTypeName = definition.WorkflowTypeName,
                WorkflowTypeSchema = definition.WorkflowTypeSchema,
                RegisteredAt = definition.RegisteredAt,
                InstanceCount = instanceCount,
                Topology = topology ?? new TopologyGraphViewModel()
            };
        }

        public Task<TraceViewModel?> GetExecutionTraceAsync(Guid instanceId, CancellationToken ct = default)
            => _traceAggregator.GetExecutionTraceAsync(instanceId, ct);

        /// <summary>
        /// Computes the deepest sub-workflow nesting recorded in the persisted wait tree.
        /// A sub-workflow wait owns the child instance's waits, so each such node adds one level.
        /// </summary>
        private static int CalculateSubWorkflowDepth(IEnumerable<WaitInfrastructureDto>? waits)
        {
            if (waits == null) return 0;

            var deepest = 0;
            foreach (var wait in waits)
            {
                var nested = CalculateSubWorkflowDepth(wait.ChildWaits);
                if (wait is ExternalGroupWaitDto externalGroup)
                {
                    var externalNested = CalculateSubWorkflowDepth(externalGroup.ExternalChildWaits);
                    if (externalNested > nested) nested = externalNested;
                }

                if (wait.WaitType == WaitType.SubWorkflowWait || wait.WaitType == WaitType.PlaceholderSubWorkflow)
                {
                    nested++;
                }

                if (nested > deepest) deepest = nested;
            }

            return deepest;
        }

        private static List<WaitTreeNodeViewModel> BuildWaitTree(List<WaitInfrastructureDto>? waits)
        {
            if (waits == null) return new List<WaitTreeNodeViewModel>();
            return waits.Select(MapWait).ToList();
        }

        private static WaitTreeNodeViewModel MapWait(WaitInfrastructureDto wait)
        {
            var node = new WaitTreeNodeViewModel
            {
                Id = wait.Id,
                WaitName = wait.WaitName,
                WaitType = wait.WaitType.ToString(),
                Status = wait.Status.ToString(),
                CallerName = wait.CallerName,
                InCodeLine = wait.InCodeLine,
                Created = wait.Created,
                ChildWaits = BuildWaitTree(wait.ChildWaits),
                CancelTokens = wait.CancelTokens?.ToList() ?? new List<string>()
            };

            switch (wait)
            {
                case SignalWaitDto signalWait:
                    node.SignalIdentifier = signalWait.SignalIdentifier;
                    node.ExactMatchFilter = signalWait.ExactMatchPart;
                    node.IsFirstWait = signalWait.IsFirstWait;
                    break;
                case TimeWaitDto timeWait:
                    node.ExecutionTime = timeWait.ExecutionTime;
                    node.UniqueMatchId = timeWait.UniqueMatchId;
                    break;
                case CommandWaitDto commandWait:
                    node.HandlerKey = commandWait.HandlerKey;
                    node.CommandWaitId = commandWait.Id;
                    break;
                case CompensationWaitDto compensationWait:
                    node.CompensationToken = compensationWait.Token;
                    node.Attempts = compensationWait.Attempts;
                    node.LastError = compensationWait.LastError;
                    node.NextAttemptUtc = compensationWait.NextAttemptUtc;
                    break;
                case ExternalGroupWaitDto externalGroup:
                    node.ChildWaits.AddRange(BuildWaitTree(externalGroup.ExternalChildWaits));
                    break;
            }

            return node;
        }

        private static IEnumerable<WaitTreeNodeViewModel> Flatten(IEnumerable<WaitTreeNodeViewModel> waits)
        {
            foreach (var wait in waits)
            {
                yield return wait;
                foreach (var child in Flatten(wait.ChildWaits)) yield return child;
            }
        }
    }
}
