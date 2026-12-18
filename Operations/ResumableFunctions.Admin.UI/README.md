# ResumableFunctions.Admin.UI

An ASP.NET Core MVC Razor class library for workflow monitoring and administration. See the [SQLite sample](../../Samples/ResumableFunctions.Admin.UI.Sample/README.md) for a runnable host.

## Embed in a workflow host

Reference `Operations/ResumableFunctions.Admin.UI/ResumableFunctions.Admin.UI.csproj`. Register the engine and its store before the UI. This example assumes the host already configures authentication.

```csharp
using ResumableFunctions.Admin.UI.Extensions;

builder.Services.AddAuthorization(options =>
    options.AddPolicy("WorkflowOperators", policy => policy.RequireRole("WorkflowOperator")));

builder.Services.AddResumableFunctionsAdminUI(options =>
{
    options.RoutePrefix = "ops/workflows";
    options.AuthorizationPolicy = "WorkflowOperators";
    options.EnableWriteActions = true;
});

var app = builder.Build();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseResumableFunctionsAdminUI();
app.Run();
```

The default path is `/admin`. The module imposes no authorization policy by default. Protect all pages before exposing the module because variables, payloads and errors may contain sensitive data. POST actions check server capabilities and antiforgery tokens.

## Monitor an existing database

For a separate monitoring host, use a connection with read permissions and an existing workflow schema.

```csharp
builder.Services.AddResumableFunctionsAdminUI(connectionString, options =>
{
    options.Provider = ResumableFunctions.Admin.UI.AdminDbProvider.Sqlite;
    options.EnableWriteActions = false;
    options.AuthorizationPolicy = "WorkflowOperators";
});
```

Providers include `Sqlite` (default), `SqlServer` and `Postgres`. An existing `ResumableFunctionsDbContext` takes precedence. The module leaves schema creation and migrations to the host. Register custom `IAdminQueryService` and `IAdminCommandService` implementations before calling the extension to replace the defaults.

## Tracking

- Select a status on the dashboard to open the filtered run list. Registration templates are excluded from counts and searches.
- Filter by ID, name, version, status, error, failed rollback or inclusive UTC dates. `PageSize` defaults to 25 and `MaxPageSize` to 250.
- Enable automatic refresh for a 30-second interval. Editing a form disables polling on that page.
- Open a definition version to inspect its schema and the observed wait tree from a saved instance. The graph cannot predict unexecuted branches.
- Open a run to inspect JSON state, nested waits, locks, cancellations and compensation attempts. Traces combine retained inbox, outbox, result, snapshot, dead-letter and state records. Wait status appears alongside creation time because the engine does not retain every transition timestamp.

## Operator actions

`EnableWriteActions` defaults to true. Available controls depend on registered services and run state.

| Action | Requirement and effect |
| --- | --- |
| Start | `IOrchestrator` starts the selected version with a JSON object. Identical starts may resolve to an existing running instance. |
| Signal | The orchestrator implements `IInstanceSignalDispatcher`. Matching rules apply only to the selected run. |
| Cancel token | `IOrchestrator` records an active token for the cancellation worker. |
| Terminate | Requires an orchestrator and an `IWorkflowStore` implementing `IWorkflowStopStore`. Cancels pending waits without rollback. |
| Stop and compensate | Uses the same stop capability and leaves the selected compensation token for the compensation worker. Other waits are canceled. |
| Retry compensation | `IWorkflowStore` requeues a failed rollback. Canceled and completed compensations remain inactive. |

The EF store refuses to stop templates, locked runs and runs with outstanding commands. Workers must be running for asynchronous cancellation and compensation.

Static assets use `/_content/ResumableFunctions.Admin.UI/`. Bootstrap, Bootstrap Icons, Chart.js and vis-network load from CDNs.
