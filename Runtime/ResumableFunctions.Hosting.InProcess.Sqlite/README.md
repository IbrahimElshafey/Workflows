# ResumableFunctions.Hosting.InProcess.Sqlite

SQLite convenience overloads for [`ResumableFunctions.Hosting.InProcess`](../ResumableFunctions.Hosting.InProcess/README.md). Reference this project when you want the short `AddResumableFunctionsInProcessHost(connectionString)` API. Applications using another provider should reference `ResumableFunctions.Hosting.InProcess` and the provider adapter directly.

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Hosting.InProcess;

builder.Services.AddResumableFunctionsInProcessHost("Data Source=workflows.db");
```
