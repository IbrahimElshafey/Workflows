# ResumableFunctions Engine: features and how it works

Reviewed 2026-12-14 against the working tree at commit `8b58a8c`.

## Overview

The ResumableFunctions Engine is a durable workflow engine for .NET 11. ResumableFunctions are C# async iterators (`IAsyncEnumerable<Wait>` with `yield return`). At a durable suspension, the engine saves a JSON execution snapshot. When a signal, timer or command result arrives, the Runner restores the snapshot and continues from the saved step.

Archived schema checks and side-by-side deployment help keep saved snapshots usable across deployments.

## Key features

The engine combines snapshot-based durability with compile-time safety and an operations toolkit.

- **Snapshot resume.** The execution snapshot captures the iterator position, workflow state and pending waits.
- **Plain C# authoring.** Loops, conditionals and helper methods work as usual; workflows are `sealed` classes deriving from `WorkflowContainer`, with dependency injection supported.
- **Rich wait types.** Signals, timers (`WaitDelay`, `WaitUntil`), commands (`ExecuteImmediate`, `ExecuteDeferred`), groups (`WaitGroup`, `WaitMany`, `WaitAny`) and sub-workflows.
- **Saga compensation.** `RegisterCompensation` attaches a rollback to a command; rollbacks run in last-in, first-out order.
- **Stateless Runner, transactional Orchestrator.** The Runner advances workflow state in memory. The Orchestrator coordinates persistence.
- **Safe concurrency.** Instance leases coordinate processing, and an inbox deduplicates signals by message ID.
- **Roslyn analyzers.** Rules reject closure captures, unsafe locals across `yield return`, unsealed containers and archived-schema drift at compile time.
- **Side-by-side versioning.** Running instances stay on the version they started with, in isolated worker processes; forced migration is an opt-in tool.
- **Tooling.** The `dotnet-wf` CLI extracts schemas, verifies breaking changes, generates migration boilerplate and writes a deployment manifest.
- **Admin dashboard.** An embedded ASP.NET Core UI shows instance topology graphs, step timelines, state JSON, and signal and cancel controls.
- **Storage and transport choices.** SQLite, PostgreSQL (JSONB), SQL Server and EF Core stores; in-process channels, Named Pipe IPC, gRPC or HTTP between components.

## How it works

The Orchestrator routes incoming work, loads the instance snapshot and commits the result after the Runner advances the workflow.

1. **Arrival.** A signal, command result or timer reaches the Orchestrator. Duplicate signals are dropped through an inbox table. Command results are matched by their `CommandWaitId`, and a result for a wait that is no longer `Waiting` is discarded.
2. **Routing and locking.** The Orchestrator finds the target instance through indexed wait tables and uses the instance lock manager to coordinate processing. The EF Core lock manager acquires a database-backed lease with a conditional update.
3. **Load.** It reads the instance's JSON snapshot and sends the Runner the context plus the incoming payload.
4. **Advance.** The Runner, which has no database connection, evaluates the wait's match predicate, runs the callbacks, resumes the state machine to its next `yield return`, and returns a `WorkflowRunResult` holding the updated context and the new waits.
5. **Commit.** The Orchestrator persists the state JSON and wait changes together. Command notifications can be dispatched from the transactional outbox, and timer waits are recorded for the scheduler.
6. **Suspend or finish.** The instance sleeps until the next event, or completes.

Storage is hybrid. Active waits are relational rows, so the Orchestrator can find candidate waits before loading workflow snapshots. Candidate instance states are loaded in bulk. The full execution context is one document column. `WaitGroup` keeps its children inside the snapshot; `WaitMany` and `WaitAny` keep them in an `ExternalChildWaits` table so the snapshot stays small at high fan-out.

Match predicates are expression trees. They are serialized with the wait and compiled to delegates by the Runner. In embedded hosting the Orchestrator and Runner talk over in-memory channels; in distributed or side-by-side deployments the supervised worker processes use Named Pipe IPC. The repository also provides gRPC and HTTP transports.

## Authoring workflows

A workflow is a sealed `WorkflowContainer` with an async iterator such as `Run`. Command handlers perform the work triggered by command waits.

```csharp
[Workflow("OrderWorkflow", 1)]
public sealed class OrderWorkflow : WorkflowContainer
{
    public int OrderId { get; set; }
    public string TransactionId { get; set; } = string.Empty;

    public async IAsyncEnumerable<Wait> Run(OrderState state)
    {
        yield return WaitSignal<OrderSubmittedEvent>("OrderSubmitted", "WaitForOrder")
            .AfterMatch(order => OrderId = order.OrderId);

        yield return ExecuteDeferred<ProcessPaymentCommand, PaymentResult>(
                "ProcessPayment",
                new ProcessPaymentCommand { OrderId = OrderId.ToString() })
            .WithRetries(maxAttempts: 3, backoff: TimeSpan.FromSeconds(15))
            .OnResult(result => TransactionId = result.TransactionId);
    }
}
```

| Primitive | Completes when |
| --- | --- |
| `WaitSignal<T>` | a matching external event arrives |
| `WaitDelay`, `WaitUntil` | a duration passes, or a clock time is reached |
| `ExecuteImmediate` | a short, inline command returns (payments, writes) |
| `ExecuteDeferred` | a long-running command reports its result |
| `WaitGroup` | the configured match policy is satisfied (children kept in the snapshot) |
| `WaitMany` | all children complete (children kept in an indexed table) |
| `WaitAny` | any child completes and the remaining siblings are canceled |
| `WaitSubWorkflow` | a nested workflow finishes |

Builder methods refine each wait: `.WithState`, `.MatchIf`, `.AfterMatch`, `.WithRetries`, `.OnResult`, `.RegisterCompensation`, `.WithCancelToken` and `.OnCanceled`.

Durable state and callbacks follow these rules.

- Durable data lives in properties of the workflow class or its state POCO, as IDs and pointers rather than file bytes or large object graphs.
- Keep values needed across a `yield return` in durable state. Use `.WithState(...)` to pass a local or helper parameter to a callback. Container members and workflow input state are already persisted. Use a named serializable type when handing off structured data.
- Lambdas passed to builders must not capture outer locals.
- Immediate commands implement `IImmediateCommand<TCommand, TResult>`. Deferred commands implement `IDeferredCommand<TCommand, TResult>` and declare a `MatchingFunction` expression that correlates a result with its command.
- A loop of unknown length is written as a flat `while` over state properties. Recursive `WaitSubWorkflow` nests another snapshot inside the parent for every level, so it suits only small, bounded depth.

## Safety by construction

The engine turns the main risk of snapshotting, state that does not survive a suspension, into compile errors.

### Analyzer rules

- `WF000` rejects a builder lambda that captures an outer local variable or parameter. Data enters a callback through `.WithState(...)` instead.
- `WF_ERR_UNSAFE_STATE` rejects a local variable that is declared before a `yield return` and used after it.
- `WF301` compares an archived workflow against its saved JSON schema contract and fails the build on drift, such as a renamed or retyped state property. The check follows nested state types and includes types passed through `.WithState<T>()`.
- `WF008` and `WF009` flag redundant `.WithState(...)` hand-offs of container members and the workflow input parameter. The builder rejects anonymous hand-off types at runtime.
- `WF010` and `WF011` flag serialization hazards involving ignored members and state types that need polymorphic serialization.
- `WF400` flags tail-position self-recursion through `WaitSubWorkflow` and offers a code fix that converts it to a loop.
- Further rules require sealed workflow containers and flag unsafe runtime references.

### Runtime safeguards

- **Serialized callbacks.** An instance lock manager processes the callbacks of one instance one at a time, so parallel branches can safely write to shared properties such as a dictionary of results.
- **Idempotent intake.** A signal inbox drops duplicate signals by message ID.
- **Stale-result protection.** Command results are matched by `CommandWaitId`. A result that arrives after its wait has completed, or after a group sibling cancelled it, is discarded.

## Compensation and sagas

A command can register a rollback with `RegisterCompensation`. Yielding `Compensate(token)` puts the instance in `InError` and requests a background rollback. The `CompensationWorker` runs registered callbacks in last-in, first-out order using the stored command results. It also scans for pending rollbacks so they can resume after a restart.

The worker retries failures with configurable backoff and defaults to three attempts per wait. A successful rollback ends in `Canceled`. When a wait exhausts its attempts, the worker saves `CompensationFailed` and a dead-letter record in the same transaction. The Admin UI lists stuck rollbacks and can queue a retry when write actions are enabled.

## Versioning and deployment

Instances store their workflow version. During side-by-side deployment, worker capability records help route work to a process that can execute the pinned version.

- **Worker retirement.** The supervisor uses Named Pipe IPC. The drain worker counts active instances and pending compensation, applies a configurable grace period that defaults to two minutes, and keeps workers with parked instances by default. Retired worker versions can be archived and restarted for late work.
- **Opt-in migration.** A `WorkflowMigration<TOld, TNew>` class maps instance state and active waits. Migration supports in-place updates and cancellation with optional respawn. The runtime saves a pre-migration snapshot before applying the migration. A failed migration parks the original instance in `MigrationFailed`, with the snapshot available for recovery through the store.

### `dotnet-wf` tooling

- `verify` compares state contracts from two builds offline.
- `schema` exports `<Assembly>_Schema.json` with workflow names, versions and container properties.
- `migrate` generates strongly typed migration boilerplate.
- `compare` generates `deployment-manifest.json` with compatibility results and deployment intent. The manifest defaults to draining old workers. It emits an immediate-drop instruction only when `--allow-instant-drop` is supplied and the comparison finds no breaking changes.

## Storage, hosting and admin

The same engine runs embedded in one process or distributed across workers.

- **Stores.** EF Core-backed SQLite, PostgreSQL (with JSONB) and SQL Server providers.
- **Hosting.** An in-process host combines the Orchestrator, SQLite and the Runner. For side-by-side versions, the Runner runs in supervised worker processes. Transports include in-memory channels, Named Pipe IPC, gRPC streaming and an HTTP Web API.
- **Timers.** The default host uses the database-backed scheduler in `Runtime/ResumableFunctions.Timers`. The standalone Windows timer service records due requests in the shared database while the workflow host is offline. Configure the host with `runScheduler: false` to consume those requests. Existing databases need the timer dispatch columns described in the [timer service setup](../Runtime/ResumableFunctions.Hosting.TimerService/README.md).
- **Admin UI.** An ASP.NET Core dashboard shows a graph of each instance's waits, step timelines and the state JSON, and lets an operator send signals or cancel an instance. Instance details also show sub-workflow depth and the configured depth limit.
- **Samples.** The repository includes in-process SQLite, out-of-process worker, workflow and admin UI samples.

## Tests, benchmarks and CI

- The test shell supports direct and rehydrating modes. Rehydrating mode rebuilds the service provider after every yield and resumes from the serialized snapshot.
- The repository has separate Runner, storage and out-of-process test projects. The BenchmarkDotNet project measures in-memory Runner ticks and end-to-end signal-to-commit latency with SQLite and PostgreSQL configurations.
- `global.json` requests SDK `11.0.100` with `latestFeature` roll-forward. The GitHub Actions jobs still provision `10.0.x`, so their SDK setup is out of sync with the repository.
