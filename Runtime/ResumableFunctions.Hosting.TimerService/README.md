# Standalone Windows timer service

`ResumableFunctionsTimer` records due timer requests in the shared workflow database. It can run while the workflow host is stopped and requires no runner assemblies, orchestrator assemblies, or workflow endpoint. A request stays in the timer row until the workflow host processes the wait. Cancelling the wait also prevents its request from being claimed. The service can be deployed on a separate Windows machine that can reach the database.

## One-time setup

1. Upgrade the database schema with the nullable columns below. Apply only the statements for columns that are missing. Fresh databases created from the current EF model or SQL Server schema already have the columns.
2. Configure the workflow host with `AddResumableFunctionsInProcessHost(connectionString, runScheduler: false)`. With a custom provider registration, pass `runScheduler: false` after the registration delegate. The host will consume recorded requests and resume workflows.
3. Publish the service from the repository root.

```powershell
dotnet publish Runtime/ResumableFunctions.Hosting.TimerService -c Release -r win-x64 --self-contained true
```

4. Copy the publish directory to the deployment machine. Set `TimerService:DatabaseProvider` to `SqlServer`, `Postgres`, or `Sqlite` and `ConnectionStrings:ResumableFunctions` to the same database used by the workflow host. Use an absolute database file path for SQLite. Configuration comes from `appsettings.json` beside the executable and can be overridden with environment variables such as `ConnectionStrings__ResumableFunctions`. Give the service identity access to the database. For a remote machine, use SQL Server or PostgreSQL.
5. Register the service from an elevated PowerShell using the deployed path. The example uses the default service identity. Choose an identity with the database permissions required by your deployment.

```powershell
$timerExe = 'C:\Services\ResumableFunctionsTimer\ResumableFunctions.Hosting.TimerService.exe'
New-Service -Name ResumableFunctionsTimer -BinaryPathName ('"{0}"' -f $timerExe) -StartupType Automatic
sc.exe failure ResumableFunctionsTimer reset= 86400 actions= restart/5000/restart/15000/restart/60000
Start-Service ResumableFunctionsTimer
```

## Database columns for existing deployments

```sql
-- SQL Server
ALTER TABLE [TimeWaits] ADD [DispatchLeaseExpiresAt] datetime2 NULL;
ALTER TABLE [TimeWaits] ADD [DispatchRequestedAt] datetime2 NULL;

-- PostgreSQL
ALTER TABLE "TimeWaits" ADD COLUMN "DispatchLeaseExpiresAt" timestamp with time zone NULL;
ALTER TABLE "TimeWaits" ADD COLUMN "DispatchRequestedAt" timestamp with time zone NULL;

-- SQLite
ALTER TABLE "TimeWaits" ADD COLUMN "DispatchLeaseExpiresAt" TEXT NULL;
ALTER TABLE "TimeWaits" ADD COLUMN "DispatchRequestedAt" TEXT NULL;
```

The service sleeps until the next known timer deadline and checks at least every 30 seconds for new timers. When the workflow host is idle, it checks for requests every 30 seconds. A newly created timer can therefore take up to about 60 seconds across both checks. A request already recorded in the database is eligible as soon as the workflow host starts.
