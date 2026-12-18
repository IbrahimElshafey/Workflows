# ResumableFunctions.Orchestrator

## 1. What is this?
The control plane orchestrator (targeting `net10.0`) of the workflows engine. It is the sole owner of database transactions: it routes signals and command results, persists execution state, and fires delayed steps through the timer engine.

Key responsibilities:
- **Instance Coordination**: starts instances, applies signals, command results, cancellation and compensation, and commits the resulting state atomically.
- **Scheduler**: `Scheduler` is a hosted worker that leases persisted timers from the shared workflow database and dispatches them through `IOrchestrator`. It drains due timers, then sleeps until the next timer is eligible. A committed timer can wake the scheduler immediately within the same host. A database check at least every 30 seconds detects timers written by other processes. Failed or interrupted dispatches can be retried after the five-minute lease expires.
- **Persistence Handling**: drives `IWorkflowStore` (SQLite / SQL Server / PostgreSQL) to load and commit snapshots.
- **Runner Proxying**: dispatches execution requests to the `ResumableFunctions.Runner` over the configured transport.

## Hosting the scheduler separately

The in-process host schedules and dispatches timers by default. To use the [standalone Windows timer service](../../Runtime/ResumableFunctions.Hosting.TimerService/README.md), set `runScheduler: false` on `AddResumableFunctionsInProcessHost`. The workflow host will then process only timer requests recorded by the service.

## 2. How to use?
Inject `IOrchestrator` (namespace `ResumableFunctions.Abstraction.Orchestrator`) into your controllers, web APIs or message handlers:

```csharp
using System;
using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Orchestrator;

public class OrderController
{
    private readonly IOrchestrator _orchestrator;

    public OrderController(IOrchestrator orchestrator)
    {
        _orchestrator = orchestrator;
    }

    public async Task<Guid> StartOrderProcess(decimal amount)
    {
        // Returns the new WorkflowInstanceId
        return await _orchestrator.StartWorkflowAsync(
            workflowName: "OrderProcessingWorkflow",
            version: 1,
            input: new { Amount = amount });
    }

    public Task Cancel(Guid instanceId) =>
        _orchestrator.CancelWorkflowAsync(instanceId, token: "user-cancel", reason: "Requested by customer");

    public Task SubmitSignal(SignalDto signal) =>
        _orchestrator.ProcessSignalAsync(signal);
}
```

Version is an `int`, not a semantic version string, and the caller does not supply the instance ID — the engine generates it and returns it from `StartWorkflowAsync`.
