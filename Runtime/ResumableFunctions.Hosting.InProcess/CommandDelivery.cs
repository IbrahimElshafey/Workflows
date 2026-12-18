using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Orchestrator;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Hosting.InProcess;

// AvailableAt is the retry deadline when unowned and the lease expiry while owned.
internal sealed class CommandDelivery<T>(IServiceProvider services, int id)
    where T : class, ICommandDelivery
{
    private readonly Guid _owner = Guid.NewGuid();
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);
    public int MaxAttempts { get; set; } = 5;
    public string? FailureWaitId { get; set; }
    public TimeSpan Backoff { get; set; } = TimeSpan.FromSeconds(1);

    public static IQueryable<T> Ready(ResumableFunctionsDbContext db)
    {
        var now = DateTime.UtcNow;
        return db.Set<T>().Where(x => x.Status == 0 && (x.AvailableAt == null || x.AvailableAt <= now));
    }

    private IQueryable<T> Owned(ResumableFunctionsDbContext db) =>
        db.Set<T>().Where(x => x.Id == id && x.Status == 0 && x.LeaseOwner == _owner);

    public async Task RunAsync(Func<IServiceProvider, T, CancellationToken, Task<CommandResultEntity?>> execute,
        CancellationToken token)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
        var expiry = DateTime.UtcNow + Lease;
        var claimed = await Ready(db).Where(x => x.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(x => x.LeaseOwner, _owner)
            .SetProperty(x => x.AvailableAt, expiry), token);
        if (claimed == 0) return;

        var row = await Owned(db).AsNoTracking().SingleOrDefaultAsync(token);
        if (row == null) return;
        using var work = CancellationTokenSource.CreateLinkedTokenSource(token);
        var renewal = RenewAsync(work);
        var executed = false;
        try
        {
            await using var execution = services.CreateAsyncScope();
            var result = await execute(execution.ServiceProvider, row, work.Token);
            executed = true;
            work.Token.ThrowIfCancellationRequested();

            // Fence late workers and commit an immediate result with its acknowledgment.
            await using var tx = await db.Database.BeginTransactionAsync(token);
            var now = DateTime.UtcNow;
            var updated = await Owned(db).ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, 1)
                .SetProperty(x => x.ProcessedAt, now)
                .SetProperty(x => x.AvailableAt, (DateTime?)null)
                .SetProperty(x => x.LeaseOwner, (Guid?)null)
                .SetProperty(x => x.LastError, (string?)null), token);
            if (updated == 0) return;
            if (result != null)
                await new CommandResultInboxWriter(db).InsertAsync(result, token);
            await tx.CommitAsync(token);
        }
        catch (UnmatchedCommandResultException) when (typeof(T) == typeof(CommandResultEntity))
        {
            // A rejected callback must leave room for a later matching one.
            await Owned(db).ExecuteDeleteAsync(token);
        }
        // An acknowledgment failure is ambiguous. Leave the lease to expire instead
        // of reporting a handler failure after an external effect may have succeeded.
        catch (Exception ex) when (!executed && !work.IsCancellationRequested)
        {
            var attempts = row.Attempts + 1;
            var exhausted = attempts >= MaxAttempts;
            var now = DateTime.UtcNow;
            DateTime? next = exhausted ? null : now + Backoff;
            DateTime? processed = exhausted ? now : null;
            var error = ex.GetBaseException().Message;
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(token);
            var updated = await Owned(db).ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, exhausted ? 2 : 0)
                .SetProperty(x => x.Attempts, attempts)
                .SetProperty(x => x.AvailableAt, next)
                .SetProperty(x => x.ProcessedAt, processed)
                .SetProperty(x => x.LeaseOwner, (Guid?)null)
                .SetProperty(x => x.LastError, error), token);
            if (updated == 1 && exhausted && FailureWaitId != null)
                await new CommandResultInboxWriter(db).InsertAsync(
                    CommandResultInboxWriter.Create(FailureWaitId, error, false), token);
            await tx.CommitAsync(token);
        }
        finally
        {
            await work.CancelAsync();
            await renewal;
        }
    }

    private async Task RenewAsync(CancellationTokenSource work)
    {
        try
        {
            using var timer = new PeriodicTimer(Lease / 3);
            while (await timer.WaitForNextTickAsync(work.Token))
            {
                await using var scope = services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
                var expiry = DateTime.UtcNow + Lease;
                if (await Owned(db).ExecuteUpdateAsync(u => u.SetProperty(x => x.AvailableAt, expiry), work.Token) == 0)
                {
                    await work.CancelAsync();
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested) { }
        catch
        {
            await work.CancelAsync();
            throw;
        }
    }
}
