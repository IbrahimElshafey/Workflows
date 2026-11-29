# 🏗️ Workflows Engine: Project Summary

A high-performance, lightweight, snapshot-serialized workflow engine for **.NET 10**.

Unlike traditional workflow engines (such as Temporal or Durable Functions) that rely on event-sourcing and expensive replay mechanisms to rebuild execution state, this engine directly serializes compiler-generated C# state machine states and container properties into JSON. This results in sub-millisecond execution ticks, minimal database overhead, and instant workflow resumption.

---

## 🏛️ Architectural Pillars

The engine is built on a strict separation of **Domain Definition**, **I/O & Persistence**, **Compute & Execution**, **Client Interfaces**, and **Tooling/Administration**.

```mermaid
graph TD
    subgraph Client & Administration
        Client[Workflows.Client / gRPC / WebApi]
        AdminUI[Workflows.Admin.UI]
        CLI[Workflows.Tools.CLI / dotnet-wf]
    end

    subgraph Hosting & Control Plane
        Host[Workflows.Hosting.InProcess]
        Supervisor[WorkerProcessSupervisor]
        Orch[Workflows.Orchestrator]
    end

    subgraph I/O & Storage Layer
        DB[(RDBMS: Sqlite / Postgres / SqlServer)]
        EFCore[Workflows.Storage.EntityFrameworkCore]
    end

    subgraph Compute & Execution (Stateless)
        Runner[Workflows.Runner]
        Defs[Workflows.Definition]
        Analyzers[Workflows.Analyzers Roslyn]
    end

    Client -- Signals/Commands --> Orch
    AdminUI -- Visual Monitoring / Signals --> Orch
    Orch -- In-Memory Channel / Named Pipe IPC --> Runner
    Orch -- Commit SQL Index & JSON Blob --> EFCore
    EFCore --> DB
    Supervisor -- Spawns Isolated ALC Processes --> Runner
    Analyzers -- Build-Time Rules --> Defs
```

### 1. [Workflows.Definition](../Definition/Workflows.Definition/Workflows.Definition.csproj) (DSL Layer)
* **Responsibility**: Defines a zero-dependency, fluent Domain Specific Language (DSL) for authoring workflows.
* **Key Concept**: Developers inherit from `WorkflowContainer` and return `IAsyncEnumerable<Wait>` using native C# `yield return` statements for control flow.
* **Wait Primitives**: Provides core suspension nodes: `WaitSignal`, `WaitDelay` (Timers), `WaitGroup` (Parallel branching/MatchAny/MatchAll), `WaitSubWorkflow` (Recursive child execution), and Saga compensations.
* **Clean Abstraction**: Infrastructure-specific DTOs are kept `internal` and shared with the Runner using `[InternalsVisibleTo]`, keeping the author's IDE workspace clean.

### 2. [Workflows.Orchestrator](../Runtime/Workflows.Orchestrator/Workflows.Orchestrator.csproj) (I/O & Persistence)
* **Responsibility**: Central transaction coordinator and signal router. It maps incoming signals to instances.
* **Persistence Strategy**: Implements a **Hybrid Document-Relational Model** to balance execution speed and query performance.
* **State Hydration**: When a signal arrives, the Orchestrator performs a quick SQL index lookup to locate the instance, loads and deserializes its JSON state, and dispatches it to the stateless Runner.

### 3. [Workflows.Runner](../Runtime/Workflows.Runner/Workflows.Runner.csproj) (Compute & Execution)
* **Responsibility**: The stateless "brain" of the engine. It handles compiler state machine progression, C# expression tree parsing, and delegate evaluation.
* **Stateless execution**: It does not touch databases or I/O. It consumes execution requests, runs in-memory ticks, and returns updated context snapshots and wait DTOs.
* **Optimized Hot Paths**: Memory-caches compiled delegates to avoid reflection costs on repeat runs.

### 4. [Workflows.Abstraction](../Core/Workflows.Abstraction/Workflows.Abstraction.csproj) & [Workflows.Communication.Abstraction](../Core/Workflows.Communication.Abstraction/Workflows.Communication.Abstraction.csproj)
* **Responsibility**: Decoupling boundaries of the engine. Defines transports (`IMessageTransport`, `IMessageSubscriber`, `IMessageDispatcher`) and routes execution requests via loopback (`InProcessMessageTransport`), Named Pipe IPC (`WorkerProcessSupervisor`), or gRPC/HTTP transports.

### 5. [Workflows.Admin.UI](../Administration/Workflows.Admin.UI/Workflows.Admin.UI.csproj) (Administration & Dashboard)
* **Responsibility**: Embedded ASP.NET Core MVC administration dashboard module.
* **Key Features**: Visual DAG topology rendering (`vis-network`), step execution trace timeline, JSON variable state inspector, and live signal/cancellation control panel.

### 6. [Workflows.Tools.CLI](../Tools/Workflows.Tools.CLI/Workflows.Tools.CLI.csproj) & [Workflows.Analyzers](../Definition/Workflows.Analyzers/Workflows.Analyzers.csproj) (Tooling & Static Analysis)
* **Responsibility**: `dotnet-wf` command-line utility and Roslyn build-time code analyzer.
* **CLI Capabilities**: Offline contract schema JSON export, CI/CD schema drift verification gate, pre-publish deployment manifests, and strongly-typed C# `WorkflowMigration` class generation.
* **Roslyn Checks**: Enforces `sealed` containers, prevents variable closure captures, and blocks unsafe runtime dependencies.

---

## 💾 The Storage Layer (Hybrid Document-Relational)

To achieve sub-millisecond routing and avoid full-table scans of JSON blobs, the persistence layer separates the **Source of Truth** from the **Routing Indexes**.

### 1. The Aggregate Root (`WorkflowInstances` Table)
Stores the entire execution context in a single, versioned database row containing a serialized JSON/JSONB blob.
* `Id` (Guid, PK)
* `Status` (`WorkflowInstanceStatus`: `New`, `InProgress`, `Completed`, `InError`, `Canceled`, `Running`)
* `WorkflowType` / `WorkflowVersion` — definition identity and version pinning
* `StateObject` (JSON/JSONB): Serialized `WorkflowStateObject` containing local variables, state machine step index, and wait tree.
* `ConcurrencyToken`, `LockedBy`, `LockedAt`, `LockExpiresAt` — optimistic concurrency plus lease-based instance locking
* `ActiveWaitCount`, `ErrorMessage`, `LastAdvanceReason`, `CancellationHistory`

### 2. The Indexing Tables
Flat relational tables index active waits to support fast, direct lookups when signals, callbacks or timers arrive.

| Index Table | Purpose | Keys |
| :--- | :--- | :--- |
| `SignalWaits` | Indexes pending signal waits | `WorkflowInstanceId`, `SignalPath` (Indexed) |
| `CommandWaits` | Tracks pending outgoing asynchronous commands | `WorkflowInstanceId`, `CommandWaitId` |
| `TimeWaits` | Delay/timer registration consumed by the native distributed timer engine | `WorkflowInstanceId`, `ExecutionTime` |
| `CompensationWaits` | Indexes Saga undo/rollback operations | `WorkflowInstanceId`, `CompensationWaitId` |
| `ExternalChildWaits` | Correlates sub-workflow instances with their parent wait | `WorkflowInstanceId`, `ChildWaitId` |

### 3. Infrastructure Tables

| Table | Purpose |
| :--- | :--- |
| `SignalInbox` | Deduplicates and queues inbound signals before orchestration (`HasSignalBeenProcessedAsync`, `PruneProcessedSignalsAsync`). |
| `OutboxMessages` | Transactional outbox drained by `OutboxNotificationDispatcher` for at-least-once dispatch. |
| `CommandResults` | Stores command results keyed by `CommandWaitId` until the waiting instance consumes them. |
| `WorkerCapabilities` | DB-backed capability routing: which workflow DLL versions each worker host can execute. |
| `DlqMessages` | Dead-letter outbox for instances that exhaust their failure threshold (schema only — see [`Architecture/Poison Message & DLQ Handling.md`](Architecture/Poison%20Message%20&%20DLQ%20Handling.md)). |
| `WorkflowDefinitions`, `SignalDefinitions`, `CommandDefinitions` | Registry tables populated at startup by the workflow builder. |
| `TemplateCache` | Cached compiled workflow templates keyed by definition + version. |

---

## 📂 Codebase Directory Map (All 26 Projects)

| Directory / Project | Layer | Purpose |
| :--- | :--- | :--- |
| **[`Workflows.sln`](../Workflows.sln)** | Root Solution | Houses all code modules, tools, and sample applications. |
| **[`Core/Workflows.Primitives/`](../Core/Workflows.Primitives/Workflows.Primitives.csproj)** | Primitives | Primitive state structures and wait definitions. |
| **[`Core/Workflows.Abstraction/`](../Core/Workflows.Abstraction/Workflows.Abstraction.csproj)** | Interfaces | Interfaces for orchestrator, runner, and storage repositories. |
| **[`Core/Workflows.Communication.Abstraction/`](../Core/Workflows.Communication.Abstraction/Workflows.Communication.Abstraction.csproj)** | Messaging | Interface decoupling client, runner, and orchestrator boundaries. |
| **[`Definition/Workflows.Definition/`](../Definition/Workflows.Definition/Workflows.Definition.csproj)** | DSL | Declarative primitives, fluent builders, and scan registration. |
| **[`Core/Workflows.Common.Abstraction/`](../Core/Workflows.Common.Abstraction/Workflows.Common.Abstraction.csproj)** | Shared Contracts | Shared serialization, JSON, and expression conversion interfaces. |
| **[`Core/Workflows.Common/`](../Core/Workflows.Common/Workflows.Shared.csproj)** | Shared Impl | Nuqleon Bonsai expression serializers, System.Text.Json, DI helpers. |
| **[`Runtime/Workflows.Runner/`](../Runtime/Workflows.Runner/Workflows.Runner.csproj)** | Compute | Stateful compiler wrapper, state advancer, and expression matchers. |
| **[`Runtime/Workflows.Orchestrator/`](../Runtime/Workflows.Orchestrator/Workflows.Orchestrator.csproj)** | Persistence | Coordinate transactions, query indexes, trigger timers, schedule tasks. |
| **[`Hosting/Workflows.Hosting.InProcess/`](../Hosting/Workflows.Hosting.InProcess/Workflows.Hosting.InProcess.csproj)** | Host | In-memory runner client, Named Pipe IPC worker supervisor, SQLite setup. |
| **[`Client/Workflows.Client/`](../Client/Workflows.Client/Workflows.Client.csproj)** | Client SDK | Client API for posting signals and background command execution. |
| **[`Client/Workflows.Client.gRPC/`](../Client/Workflows.Client.gRPC/Workflows.Client.gRPC.csproj)** | Client Transport | gRPC streaming transport for distributed orchestrators and workers. |
| **[`Client/Workflows.Client.WebApi/`](../Client/Workflows.Client.WebApi/Workflows.Client.WebApi.csproj)** | Client Transport | HTTP WebAPI endpoints for orchestrator/worker interaction. |
| **[`DataStore/Workflows.Storage.EntityFrameworkCore/`](../DataStore/Workflows.Storage.EntityFrameworkCore/Workflows.Storage.EntityFrameworkCore.csproj)** | Storage Base | `WorkflowsDbContext` entity mappings and TPH table configurations. |
| **[`DataStore/Workflows.Storage.Sqlite/`](../DataStore/Workflows.Storage.Sqlite/Workflows.Storage.Sqlite.csproj)** | Storage Provider | SQLite dialect and EF Core mappings. |
| **[`DataStore/Workflows.Storage.Postgres/`](../DataStore/Workflows.Storage.Postgres/Workflows.Storage.Postgres.csproj)** | Storage Provider | Postgres dialect with JSONB column optimization. |
| **[`DataStore/Workflows.Storage.SqlServer/`](../DataStore/Workflows.Storage.SqlServer/Workflows.Storage.SqlServer.csproj)** | Storage Provider | Microsoft SQL Server dialect and EF Core mappings. |
| **[`Administration/Workflows.Admin.UI/`](../Administration/Workflows.Admin.UI/Workflows.Admin.UI.csproj)** | Admin UI | Embedded ASP.NET Core MVC dashboard & vis-network DAG renderer. |
| **[`Tools/Workflows.Tools.CLI/`](../Tools/Workflows.Tools.CLI/Workflows.Tools.CLI.csproj)** | CLI Tools | `dotnet-wf` tool for schema extraction, verification gate, and migrations. |
| **[`Definition/Workflows.Analyzers/`](../Definition/Workflows.Analyzers/Workflows.Analyzers.csproj)** | Analyzers | Roslyn code analyzer checking scope closures and container rules. |
| **[`Samples/InProcessSqliteSample/`](../Samples/InProcessSqliteSample/InProcessSqliteSample.csproj)** | Sample | Interactive CLI database monitoring dashboard. |
| **[`Samples/Workflows.Admin.UI.Sample/`](../Samples/Workflows.Admin.UI.Sample/Workflows.Admin.UI.Sample.csproj)** | Sample | Embedded ASP.NET Core Admin Web UI host. |
| **[`Samples/OutOfProcessWorkerSample/`](../Samples/OutOfProcessWorkerSample/OutOfProcessWorkerSample.csproj)** | Sample | Named Pipe IPC out-of-process worker process supervisor & CLI demo. |
| **[`Samples/WorkflowSample/`](../Samples/WorkflowSample/WorkflowSample.csproj)** | Sample | CLI sandbox with example workflow templates. |
| **[`Tests/Workflows.Runner.Tests/`](../Tests/Workflows.Runner.Tests/Workflows.Runner.Tests.csproj)** | Test Suite | Primary unit and integration test project. |
| **[`Tests/Workflows.Runner.TestShell/`](../Tests/Workflows.Runner.TestShell/Workflows.Runner.TestShell.csproj)** | Test Shell | Helper shell harness for runner verification tests. |
| **[`Tests/TestSomething/`](../Tests/TestSomething/TestSomething.csproj)** | Test Host | Minimal test scratch host. |
