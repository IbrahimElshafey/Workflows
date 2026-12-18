using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;

namespace ResumableFunctions.Storage.EntityFrameworkCore;

public partial class WorkflowStore
{
    public async Task<bool> TryStopAsync(Guid instanceId, string? compensationToken, CancellationToken ct = default)
    {
        var run = await _dbContext.WorkflowInstances.SingleOrDefaultAsync(i => i.Id == instanceId, ct);
        if (run == null || run.Status != (int)WorkflowInstanceStatus.Running ||
            run.LockExpiresAt > DateTime.UtcNow) return false;

        var waiting = (int)WaitStatus.Waiting;
        var canceled = (int)WaitStatus.Canceled;
        var signals = await _dbContext.SignalWaits
            .Where(w => w.WorkflowInstanceId == instanceId && w.Status == waiting).ToListAsync(ct);
        var children = await _dbContext.ExternalChildWaits
            .Where(w => w.WorkflowInstanceId == instanceId && w.Status == waiting).ToListAsync(ct);

        // A dispatched command may already have external effects. Never abandon an in-flight result.
        if (signals.Any(w => w.IsFirstWait) || children.Any(w => w.IsFirstWait || !string.IsNullOrEmpty(w.CommandWaitId)) ||
            await _dbContext.CommandWaits.AnyAsync(w => w.WorkflowInstanceId == instanceId && w.Status == waiting, ct) ||
            await _dbContext.OutboxMessages.AnyAsync(m => m.WorkflowInstanceId == instanceId && m.Status == 0, ct))
            return false;

        var active = ActiveWaits(run.Waits).ToList();
        if (active.Any(w => w is SignalWaitDto { IsFirstWait: true } or CommandWaitDto)) return false;
        var rollback = compensationToken != null;
        if (rollback && (string.IsNullOrWhiteSpace(compensationToken) ||
            !active.OfType<CompensationWaitDto>().Any(w => w.Token == compensationToken))) return false;

        var timers = await _dbContext.TimeWaits
            .Where(w => w.WorkflowInstanceId == instanceId && w.Status == waiting).ToListAsync(ct);
        var compensations = await _dbContext.CompensationWaits
            .Where(w => w.WorkflowInstanceId == instanceId && w.Status == waiting).ToListAsync(ct);

        foreach (var wait in active)
            if (!rollback || wait is not CompensationWaitDto comp || comp.Token != compensationToken)
                wait.Status = WaitStatus.Canceled;
        foreach (var row in signals) row.Status = canceled;
        foreach (var row in timers) row.Status = canceled;
        foreach (var row in children)
            if (!rollback || row.Token != compensationToken) row.Status = canceled;
        foreach (var row in compensations)
            if (!rollback || row.Token != compensationToken) row.Status = canceled;

        var now = DateTime.UtcNow;
        run.Status = (int)(rollback ? WorkflowInstanceStatus.InError : WorkflowInstanceStatus.Canceled);
        run.CompletedAt = rollback ? null : now;
        run.Modified = now;
        run.LastAdvanceReason = rollback ? $"Manual rollback ({compensationToken})" : "Terminated by administrator";
        run.CancellationHistory.Add(new CancellationHistoryEntry
        {
            Token = compensationToken ?? "admin-terminate", CancelledAt = now, Reason = run.LastAdvanceReason
        });
        run.ActiveWaitCount = CountActiveWaitsRecursive(run.Waits);
        run.ConcurrencyToken = Guid.NewGuid().ToString();
        _dbContext.Entry(run).Property(i => i.Waits).IsModified = true;
        // EF commits the state, audit entry and wait indexes together with the concurrency check.
        await _dbContext.SaveChangesAsync(ct);
        _cache?.Remove(instanceId);
        if (rollback) _outboxNotificationDispatcher?.NotifyCompensationRequired(instanceId);
        return true;
    }

    private static IEnumerable<WaitInfrastructureDto> ActiveWaits(IEnumerable<WaitInfrastructureDto>? waits)
    {
        if (waits == null) yield break;
        foreach (var wait in waits)
        {
            if (wait.Status == WaitStatus.Waiting) yield return wait;
            foreach (var child in ActiveWaits(wait.ChildWaits)) yield return child;
        }
    }
}
