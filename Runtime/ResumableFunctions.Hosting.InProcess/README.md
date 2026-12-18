# ResumableFunctions.Hosting.InProcess

## 1. What is this?
An in-process host bootstrapper (targeting `net11.0`) designed for single-process architectures (monoliths or lightweight worker nodes). It runs the orchestrator, scheduler, in-memory runner, and workers within the same application process against a store adapter selected by the application.

Key features:
- Accepts a configured store adapter (SQLite, PostgreSQL, SQL Server, or a custom `IWorkflowStore`).
- Runs the orchestrator background scheduler.
- Sets up loopback/in-memory message transports for internal communication.

### Why is this a separate project from `Runtime/`?
This is the composition root. Keeping it outside `Runtime/` preserves the invariant that the orchestrator and runner depend only on the `ResumableFunctions.Abstraction` repository contracts, which is what lets SQLite, PostgreSQL, and SQL Server remain interchangeable. This project does not reference any concrete storage provider; the SQLite convenience overloads live in `ResumableFunctions.Hosting.InProcess.Sqlite`.

## 2. How to use?
Call `AddResumableFunctionsInProcessHost` on your services configuration collection during application bootstrapping and register the store adapter of your choice.

### PostgreSQL example:
```csharp
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Hosting.InProcess;

var builder = WebApplication.CreateBuilder(args);

// Bootstraps orchestrator, scheduler, PostgreSQL storage, and runner in-process
builder.Services.AddResumableFunctionsInProcessHost(
    connectionString,
    static (services, cs) => services.AddResumableFunctionsPostgres(cs));
```

Or register the store first and pass the configured registration:
```csharp
builder.Services.AddResumableFunctionsInProcessHost(
    services => services.AddResumableFunctionsPostgres(connectionString));
```

### SQLite example:
Reference `ResumableFunctions.Hosting.InProcess.Sqlite` for the convenient SQLite overload:
```csharp
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Hosting.InProcess;

builder.Services.AddResumableFunctionsInProcessHost("Data Source=workflows.db");
```
