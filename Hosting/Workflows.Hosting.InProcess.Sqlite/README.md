# Workflows.Hosting.InProcess.Sqlite

SQLite convenience overloads for [`Workflows.Hosting.InProcess`](../Workflows.Hosting.InProcess/README.md). Reference this project when you want the short `AddWorkflowsInProcessHost(connectionString)` API. Applications using another provider should reference `Workflows.Hosting.InProcess` and the provider adapter directly.

```csharp
using Microsoft.Extensions.DependencyInjection;
using Workflows.Hosting.InProcess;

builder.Services.AddWorkflowsInProcessHost("Data Source=workflows.db");
```
