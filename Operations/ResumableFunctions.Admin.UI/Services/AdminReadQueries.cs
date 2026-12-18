using Microsoft.EntityFrameworkCore;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Admin.UI.Services;

internal static class AdminReadQueries
{
    // Registration creates a persistent prototype. It is not a user-initiated run.
    public static IQueryable<WorkflowInstance> Runs(this ResumableFunctionsDbContext db) =>
        db.WorkflowInstances.AsNoTracking().Where(i =>
            !db.SignalWaits.Any(w => w.WorkflowInstanceId == i.Id && w.IsFirstWait) &&
            !db.ExternalChildWaits.Any(w => w.WorkflowInstanceId == i.Id && w.IsFirstWait));
}
