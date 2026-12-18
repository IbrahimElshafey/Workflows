using Microsoft.EntityFrameworkCore;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Admin.UI.Models;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Admin.UI.Services
{
    public class MetricsAggregatorService : IMetricsAggregatorService
    {
        private readonly ResumableFunctionsDbContext _dbContext;

        public MetricsAggregatorService(ResumableFunctionsDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public async Task<DashboardViewModel> GetDashboardMetricsAsync(CancellationToken ct = default)
        {
            var model = new DashboardViewModel();

            var query = _dbContext.Runs();

            var counts = await query.GroupBy(i => i.Status)
                .Select(g => new { Status = (WorkflowInstanceStatus)g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Status, g => g.Count, ct);
            model.TotalInstances = counts.Values.Sum();
            model.RunningInstances = counts.GetValueOrDefault(WorkflowInstanceStatus.Running);
            model.SuspendedInstances = counts.GetValueOrDefault(WorkflowInstanceStatus.InProgress);
            model.CompletedInstances = counts.GetValueOrDefault(WorkflowInstanceStatus.Completed);
            model.FaultedInstances = counts.GetValueOrDefault(WorkflowInstanceStatus.InError);
            model.CanceledInstances = counts.GetValueOrDefault(WorkflowInstanceStatus.Canceled);
            model.FailedRollbacks = counts.GetValueOrDefault(WorkflowInstanceStatus.CompensationFailed);
            model.FailedMigrations = counts.GetValueOrDefault(WorkflowInstanceStatus.MigrationFailed);
            model.NewInstances = counts.GetValueOrDefault(WorkflowInstanceStatus.New);

            var waiting = (int)WaitStatus.Waiting;
            var external = _dbContext.ExternalChildWaits.Where(w => w.Status == waiting && !w.IsFirstWait);
            model.ActiveSignalWaits = await _dbContext.SignalWaits.CountAsync(w => w.Status == waiting && !w.IsFirstWait, ct)
                + await external.CountAsync(w => !string.IsNullOrEmpty(w.SignalPath), ct);
            model.ActiveCommandWaits = await _dbContext.CommandWaits.CountAsync(w => w.Status == waiting, ct)
                + await external.CountAsync(w => !string.IsNullOrEmpty(w.CommandWaitId), ct);
            model.ActiveTimeWaits = await _dbContext.TimeWaits.CountAsync(w => w.Status == waiting, ct)
                + await external.CountAsync(w => w.ExecutionTime.HasValue, ct);
            model.ActiveCompensationWaits = await _dbContext.CompensationWaits.CountAsync(w => w.Status == waiting, ct)
                + await external.CountAsync(w => !string.IsNullOrEmpty(w.Token), ct);

            model.FailureRate = model.TotalInstances == 0
                ? 0
                : Math.Round((double)model.FaultedInstances / model.TotalInstances * 100, 2);

            // Average execution latency: use CompletedAt - Created for completed instances
            double elapsed = 0;
            long finished = 0;
            await foreach (var item in query.Where(i => i.Status == (int)WorkflowInstanceStatus.Completed && i.CompletedAt.HasValue)
                .Select(i => new { i.Created, i.CompletedAt }).AsAsyncEnumerable().WithCancellation(ct))
            {
                elapsed += (item.CompletedAt!.Value - item.Created).TotalMilliseconds;
                finished++;
            }
            model.AverageExecutionLatencyMs = finished == 0 ? 0 : Math.Round(elapsed / finished, 2);

            model.InstancesByWorkflowType = await query
                .GroupBy(i => i.WorkflowType)
                .Select(g => new WorkflowTypeCount { WorkflowType = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToListAsync(ct);

            model.DailyInstanceCounts = await BuildDailyCountsAsync(ct);
            model.Alerts = await BuildAlertsAsync(ct);

            return model;
        }

        private async Task<List<DailyInstanceCount>> BuildDailyCountsAsync(CancellationToken ct)
        {
            var last30Days = Enumerable.Range(0, 30)
                .Select(offset => DateTime.UtcNow.Date.AddDays(-offset))
                .Reverse()
                .ToList();

            var startedCounts = await _dbContext.Runs()
                .Where(i => i.Created >= last30Days.First())
                .GroupBy(i => i.Created.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count, ct);

            var completedCounts = await _dbContext.Runs()
                .Where(i => i.Status == (int)WorkflowInstanceStatus.Completed && i.CompletedAt.HasValue && i.CompletedAt!.Value >= last30Days.First())
                .GroupBy(i => i.CompletedAt!.Value.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count, ct);

            var faultedCounts = await _dbContext.Runs()
                .Where(i => i.Status == (int)WorkflowInstanceStatus.InError && i.CompletedAt.HasValue && i.CompletedAt!.Value >= last30Days.First())
                .GroupBy(i => i.CompletedAt!.Value.Date)
                .Select(g => new { Date = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Date, x => x.Count, ct);

            return last30Days.Select(date => new DailyInstanceCount
            {
                Date = date,
                Started = startedCounts.GetValueOrDefault(date),
                Completed = completedCounts.GetValueOrDefault(date),
                Faulted = faultedCounts.GetValueOrDefault(date)
            }).ToList();
        }

        private async Task<List<AlertViewModel>> BuildAlertsAsync(CancellationToken ct)
        {
            var alerts = new List<AlertViewModel>();

            // Stuck instances: Running but lock expired or no recent activity
            var stuckThreshold = DateTime.UtcNow.AddHours(-1);
            var stuckInstances = await _dbContext.Runs()
                .Where(i => i.Status == (int)WorkflowInstanceStatus.Running
                            && (!i.LockExpiresAt.HasValue || i.LockExpiresAt.Value < DateTime.UtcNow)
                            && (i.Modified ?? i.Created) < stuckThreshold && i.ActiveWaitCount == 0)
                .OrderBy(i => i.Modified)
                .Take(5)
                .Select(i => new { i.Id })
                .ToListAsync(ct);

            foreach (var inst in stuckInstances)
            {
                alerts.Add(new AlertViewModel
                {
                    Severity = AlertSeverity.Warning,
                    Title = "Potentially Stuck Instance",
                    Message = $"Instance {inst.Id} is Running but has no valid lock or recent activity.",
                    InstanceId = inst.Id.ToString(),
                    DetectedAt = DateTime.UtcNow
                });
            }

            // Faulted instances in last 24 hours
            var recentFaultCount = await _dbContext.Runs()
                .CountAsync(i => i.Status == (int)WorkflowInstanceStatus.InError
                                 && i.CompletedAt.HasValue
                                 && i.CompletedAt!.Value > DateTime.UtcNow.AddDays(-1), ct);

            if (recentFaultCount > 0)
            {
                alerts.Add(new AlertViewModel
                {
                    Severity = AlertSeverity.Critical,
                    Title = "Recent Faulted Instances",
                    Message = $"{recentFaultCount} instance(s) faulted in the last 24 hours.",
                    DetectedAt = DateTime.UtcNow
                });
            }

            return alerts;
        }
    }
}
