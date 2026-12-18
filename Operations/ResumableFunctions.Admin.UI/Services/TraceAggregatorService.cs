using Microsoft.EntityFrameworkCore;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Admin.UI.Models;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Admin.UI.Services
{
    public class TraceAggregatorService : ITraceAggregatorService
    {
        private readonly ResumableFunctionsDbContext _dbContext;

        public TraceAggregatorService(ResumableFunctionsDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public async Task<TraceViewModel?> GetExecutionTraceAsync(Guid instanceId, CancellationToken ct = default)
        {
            var instance = await _dbContext.WorkflowInstances
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == instanceId, ct);

            if (instance == null) return null;

            await WorkflowStore.HydrateExternalChildWaitsAsync(_dbContext, instanceId, instance.Waits, ct);
            var entries = new List<TraceEntryViewModel>();

            // 1. Instance creation
            entries.Add(new TraceEntryViewModel
            {
                Timestamp = instance.Created,
                Type = "InstanceCreated",
                Title = "Instance Created",
                Description = $"Workflow '{instance.WorkflowType}' v{instance.WorkflowVersion} instance created."
            });

            // 2. Signal inbox events
            var signalInbox = await _dbContext.SignalInbox
                .AsNoTracking()
                .Where(s => s.WorkflowInstanceId == instanceId)
                .OrderBy(s => s.ProcessedAt)
                .ToListAsync(ct);

            foreach (var signal in signalInbox)
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = signal.ProcessedAt,
                    Type = "SignalReceived",
                    Title = "Signal Received",
                    Description = $"Message {signal.MessageId} processed.",
                    SignalIdentifier = signal.MessageId
                });
            }

            // 3. Command dispatch events from outbox
            var outboxMessages = await _dbContext.OutboxMessages
                .AsNoTracking()
                .Where(o => o.WorkflowInstanceId == instanceId)
                .OrderBy(o => o.CreatedAt)
                .ToListAsync(ct);

            foreach (var msg in outboxMessages)
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = msg.ProcessedAt ?? msg.CreatedAt,
                    Type = "CommandDispatched",
                    Title = msg.Status switch { 1 => "Command sent", 2 => "Dispatch failed", _ => "Command queued" },
                    Description = $"Command {msg.CommandWaitId} · {msg.Attempts} attempts. {msg.LastError}",
                    CommandWaitId = msg.CommandWaitId,
                    PayloadJson = msg.Payload
                });
            }

            // 4. Command result events
            var commandResults = await _dbContext.CommandResults
                .AsNoTracking()
                .Where(c => _dbContext.CommandWaits.Any(w => w.CommandWaitId == c.CommandWaitId && w.WorkflowInstanceId == instanceId))
                .OrderBy(c => c.ReceivedAt)
                .ToListAsync(ct);

            foreach (var result in commandResults)
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = result.ReceivedAt,
                    Type = "CommandCompleted",
                    Title = result.IsSuccess ? "Command Completed" : "Command Failed",
                    Description = $"Command {result.CommandWaitId} result received.",
                    CommandWaitId = result.CommandWaitId,
                    ResultJson = result.ResultJson,
                    IsSuccess = result.IsSuccess
                });
            }

            // 5. Wait creation/completion from current wait tree
            CollectWaitTraceEntries(instance.Waits, entries);

            // 6. Cancellation history
            foreach (var cancellation in instance.CancellationHistory ?? new List<ResumableFunctions.Abstraction.DTOs.CancellationHistoryEntry>())
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = cancellation.CancelledAt,
                    Type = "Cancellation",
                    Title = "Cancellation Triggered",
                    Description = $"Token '{cancellation.Token}' cancelled. Reason: {cancellation.Reason}"
                });
            }

            foreach (var failure in await _dbContext.DlqMessages.AsNoTracking()
                .Where(m => m.WorkflowInstanceId == instanceId).ToListAsync(ct))
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = failure.CreatedAt, Type = "DeadLetter", Title = "Dead letter",
                    Description = $"{failure.FailureCount} failures. {failure.ErrorMessage}", PayloadJson = failure.PayloadJson
                });
            }
            foreach (var snapshot in await _dbContext.WorkflowInstanceSnapshots.AsNoTracking()
                .Where(s => s.WorkflowInstanceId == instanceId)
                .Select(s => new { s.CreatedAt, s.FromVersion, s.ToVersion, s.Reason }).ToListAsync(ct))
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = snapshot.CreatedAt, Type = "Snapshot", Title = "Migration snapshot",
                    Description = $"v{snapshot.FromVersion} to v{snapshot.ToVersion}. {snapshot.Reason}"
                });
            }
            if (instance.CompletedAt.HasValue)
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = instance.CompletedAt.Value, Type = "InstanceEnded",
                    Title = ((WorkflowInstanceStatus)instance.Status).ToString(),
                    Description = instance.ErrorMessage ?? instance.LastAdvanceReason ?? string.Empty
                });
            }

            entries = entries.OrderBy(e => e.Timestamp).ToList();

            return new TraceViewModel
            {
                InstanceId = instanceId,
                WorkflowType = instance.WorkflowType,
                Entries = entries
            };
        }

        private static void CollectWaitTraceEntries(List<WaitInfrastructureDto>? waits, List<TraceEntryViewModel> entries)
        {
            if (waits == null) return;

            foreach (var wait in waits)
            {
                entries.Add(new TraceEntryViewModel
                {
                    Timestamp = wait.Created,
                    Type = "WaitCreated",
                    Title = $"{wait.WaitType} Created",
                    Description = $"Wait '{wait.WaitName}' created at line {wait.InCodeLine}. Current status: {wait.Status}.",
                    WaitId = wait.Id
                });

                CollectWaitTraceEntries(wait.ChildWaits, entries);

                if (wait is ExternalGroupWaitDto externalGroup)
                {
                    CollectWaitTraceEntries(externalGroup.ExternalChildWaits, entries);
                }
            }
        }
    }
}
