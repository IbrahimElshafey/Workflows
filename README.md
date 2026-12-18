# 🏗️ ResumableFunctions Engine

[![.NET 10.0](https://img.shields.io/badge/.NET-10.0-blue.svg)](https://dotnet.microsoft.com/download)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Architecture: Hybrid](https://img.shields.io/badge/Architecture-Hybrid%20Document--Relational-orange.svg)](#)

A high-performance, lightweight, snapshot-serialized workflow engine for **.NET 10**.

Unlike traditional workflow engines (e.g., Temporal or Durable Functions) that rely on event-sourcing and expensive replay mechanisms to rebuild execution state, this engine directly serializes compiler-generated C# state machine states and container properties into JSON. This results in fast execution ticks, minimal database overhead, and instant workflow resumption.

---

## 🚀 Key Features

* **No Replay Overhead:** ResumableFunctions are suspended and serialized as complete execution snapshots. Resuming execution requires a single key-value database lookup and instant deserialization—no event replay necessary.
* **Pure C# Domain DSL:** Author workflows using standard C# control flow and native `IAsyncEnumerable<Wait>` generators with `yield return` statements. Workflow definitions remain 100% database and infrastructure-agnostic.
* **Stateless Compute (Runner):** The **Runner** contains zero database/I/O connections. It acts as a pure in-memory compute brain, executing in-process via high-performance `System.Threading.Channels` (`WorkflowExecutionChannel`), or out-of-process via IPC. Dynamic delegate compilation eliminates reflection bottlenecks.
* **ACID Persistence (Orchestrator):** The **Orchestrator** manages all state persistence using a **Hybrid Document-Relational Model**. Relational tables index active waits for fast signal routing, while execution context blobs are saved in a single document column.
* **Out-of-Process Worker Supervision:** Multi-version Side-by-Side (SxS) execution support via `WorkerProcessSupervisor`, launching isolated worker sub-processes managed via high-performance Named Pipe IPC.
* **Roslyn Static Analysis (`ResumableFunctions.Analyzers`):** Compilation-time diagnostics enforcing engine constraints—preventing scope closure variable captures, unsealed workflow containers, and unsafe runtime references.
* **CLI Tooling Suite (`dotnet-wf`):** Command-line utility for offline contract schema extraction, automated breaking change verification gates, pre-publish deployment manifests, and C# migration boilerplate generation.
* **Embedded ASP.NET Core Admin Dashboard (`ResumableFunctions.Admin.UI`):** Full-featured monitoring dashboard with visual DAG topology network graphs (vis-network), step trace timelines, JSON variable state inspection, and live workflow signal/cancellation controls.
* **Multiple Transport & Storage Providers:** Support for SQLite, PostgreSQL (with native JSONB optimization), Microsoft SQL Server, EF Core, gRPC streaming, and HTTP WebAPI transports.

---

## 🏛️ Architecture Overview

The engine is built on a strict separation of **Domain Definition**, **I/O & Persistence**, and **Compute & Execution**.

```mermaid
sequenceDiagram
    autonumber
    participant Client as External Signal / Client API
    participant Orch as Workflow Orchestrator
    participant DB as Database (RDBMS / JSONB)
    participant Runner as Stateless Runner / Worker

    Client->>Orch: Post Signal (Event / Webhook)
    Note over Orch: Find matching instance ID by querying indexed waits
    Orch->>DB: Query SignalWaits Table (Indexed Lookup)
    DB-->>Orch: Return Instance ID
    Orch->>DB: Load WorkflowInstance (JSON Snapshot)
    DB-->>Orch: Return Deserialized State
    Orch->>Runner: Dispatch RunWorkflowCommand (Context + Payload)
    Note over Runner: 100% Stateless RAM Tick
    Note over Runner: Compile/Evaluate matchers & advance state machine
    Runner-->>Orch: Return WorkflowRunResult (Updated Context + New Waits)
    Note over Orch: Commit changes in a single ACID Transaction
    Orch->>DB: Save state JSON, delete completed waits, insert new waits
    DB-->>Orch: Transaction Complete
    Orch-->>Client: Acknowledge Signal Processed
```

> [!NOTE]
> In embedded engine hosting, communication between Orchestrator and Runner is mediated via high-performance in-memory `System.Threading.Channels` (`WorkflowExecutionChannel`). In distributed or side-by-side deployment, execution is dispatched to isolated out-of-process workers over Named Pipe IPC or gRPC transport.

For a detailed look into each layer, explore the project documentation:
* [Architectural Reference Guide](_Documents/Architecture/Architectural%20Reference%20Guide.md)
* [Runner Evaluation Logic](_Documents/Architecture/Runner%20Evaluation%20Logic.md)
* [Hybrid Storage Architecture](_Documents/Architecture/Workflow%20Engine%20Storage%20Architecture.md)
* [Out-of-Process Worker Architecture](_Documents/Roadmap/Versioning/Out-of-Process%20Worker%20Supervisor%20Architecture.md)

---

## 📦 Project Structure

The repository contains 28 modular projects organized into clear functional layers:

| Layer / Directory | Project Name | Description |
| :--- | :--- | :--- |
| **Core** (`Core/`) | [`ResumableFunctions.Primitives`](Core/ResumableFunctions.Primitives/ResumableFunctions.Primitives.csproj) | Fundamental state and wait DTO data structures. |
| | [`ResumableFunctions.Abstraction`](Core/ResumableFunctions.Abstraction/ResumableFunctions.Abstraction.csproj) | Core interfaces for orchestrators, runners, and storage repositories. |
| | [`ResumableFunctions.Communication.Abstraction`](Core/ResumableFunctions.Communication.Abstraction/ResumableFunctions.Communication.Abstraction.csproj) | Decoupled message transport and subscriber contracts. |
| | [`ResumableFunctions.Serialization`](Core/ResumableFunctions.Serialization/ResumableFunctions.Serialization.csproj) | Newtonsoft.Json serialization for workflow state and wait DTOs. |
| | [`ResumableFunctions.Shared`](Core/ResumableFunctions.Common/ResumableFunctions.Shared.csproj) | Expression serialization (Nuqleon Bonsai), `System.Text.Json` helpers, DI utilities. |
| **Authoring** (`Authoring/`) | [`ResumableFunctions.Authoring`](Authoring/ResumableFunctions.Definition/ResumableFunctions.Authoring.csproj) | Authoring DSL (`WorkflowContainer`, `WaitSignal`, `WaitDelay`, `WaitGroup`). |
| | [`ResumableFunctions.Analyzers`](Authoring/ResumableFunctions.Analyzers/ResumableFunctions.Analyzers.csproj) | Roslyn static code analyzer preventing closure captures and engine rule violations. |
| **Runtime** (`Runtime/`) | [`ResumableFunctions.Runner`](Runtime/ResumableFunctions.Runner/ResumableFunctions.Runner.csproj) | Stateless state machine advancer and dynamic matcher compiler. |
| | [`ResumableFunctions.Orchestrator`](Runtime/ResumableFunctions.Orchestrator/ResumableFunctions.Orchestrator.csproj) | Persistence coordinator, timer scheduler, and signal router. |
|  | [`ResumableFunctions.Hosting.InProcess`](Runtime/ResumableFunctions.Hosting.InProcess/ResumableFunctions.Hosting.InProcess.csproj) | Provider-neutral mono-process bootstrapper combining Orchestrator, Runner, and a caller-selected store adapter. |
| | [`ResumableFunctions.Hosting.InProcess.Sqlite`](Runtime/ResumableFunctions.Hosting.InProcess.Sqlite/ResumableFunctions.Hosting.InProcess.Sqlite.csproj) | SQLite convenience overloads for the in-process host. |
| **SignalSender** (`SignalSender/`) | [`ResumableFunctions.SignalSender`](SignalSender/ResumableFunctions.SignalSender/ResumableFunctions.SignalSender.csproj) | Signal client for in-process and IPC dispatch. |
| | [`ResumableFunctions.Client.gRPC`](SignalSender/ResumableFunctions.Client.gRPC/ResumableFunctions.SignalSender.gRPC.csproj) | High-performance gRPC streaming transport for distributed nodes. |
| | [`ResumableFunctions.Client.WebApi`](SignalSender/ResumableFunctions.Client.WebApi/ResumableFunctions.SignalSender.HTTP.csproj) | HTTP WebAPI endpoints and transport client. |
| **Storage Adapters** (`DataStore/`) | [`ResumableFunctions.Storage.EntityFrameworkCore`](DataStore/ResumableFunctions.Storage.EntityFrameworkCore/ResumableFunctions.Storage.EntityFrameworkCore.csproj) | Primary EF Core DbContext (`ResumableFunctionsDbContext`) and TPH entity mappings. |
| | [`ResumableFunctions.Storage.Sqlite`](DataStore/ResumableFunctions.Storage.Sqlite/ResumableFunctions.Storage.Sqlite.csproj) | SQLite database provider adapter. |
| | [`ResumableFunctions.Storage.Postgres`](DataStore/ResumableFunctions.Storage.Postgres/ResumableFunctions.Storage.Postgres.csproj) | PostgreSQL provider adapter with native JSONB optimization. |
| | [`ResumableFunctions.Storage.SqlServer`](DataStore/ResumableFunctions.Storage.SqlServer/ResumableFunctions.Storage.SqlServer.csproj) | Microsoft SQL Server provider adapter. |
| **Operations** (`Operations/`) | [`ResumableFunctions.Admin.UI`](Operations/ResumableFunctions.Admin.UI/ResumableFunctions.Admin.UI.csproj) | Embedded ASP.NET Core MVC administration dashboard & visual DAG topology viewer. |
| | [`ResumableFunctions.Tools.CLI`](Operations/ResumableFunctions.Tools.CLI/ResumableFunctions.Tools.CLI.csproj) | `dotnet-wf` CLI tool for schema export, drift verification, and migration generation. |
| **Samples & Testing** (`Samples/`, `Tests/`) | [`Samples/InProcessSqliteSample`](Samples/InProcessSqliteSample/InProcessSqliteSample.csproj) | Interactive CLI checkout dashboard running on SQLite. |
| | [`Samples/ResumableFunctions.Admin.UI.Sample`](Samples/ResumableFunctions.Admin.UI.Sample/ResumableFunctions.Admin.UI.Sample.csproj) | Complete ASP.NET Core host embedding the Admin Web UI dashboard. |
| | [`Samples/OutOfProcessWorkerSample`](Samples/OutOfProcessWorkerSample/OutOfProcessWorkerSample.csproj) | Out-of-process worker process supervisor & `dotnet-wf` CLI demonstration. |
| | [`Samples/WorkflowSample`](Samples/WorkflowSample/WorkflowSample.csproj) | CLI sandbox with example workflow definitions. |
| | [`Tests/ResumableFunctions.Runner.Tests`](Tests/ResumableFunctions.Runner.Tests/ResumableFunctions.Runner.Tests.csproj) | Main unit and integration test suite. |
| | [`Tests/ResumableFunctions.Storage.Tests`](Tests/ResumableFunctions.Storage.Tests/ResumableFunctions.Storage.Tests.csproj) | Storage provider conformance test suite. |
| | [`Tests/ResumableFunctions.OutOfProcess.Tests`](Tests/ResumableFunctions.OutOfProcess.Tests/ResumableFunctions.OutOfProcess.Tests.csproj) | Out-of-process worker supervision test suite. |
| | [`Tests/ResumableFunctions.ProviderIsolation.Tests`](Tests/ResumableFunctions.ProviderIsolation.Tests/ResumableFunctions.ProviderIsolation.Tests.csproj) | Verifies a PostgreSQL consumer builds without SQLite dependencies. |
| | [`ResumableFunctions.Runner.TestShell`](Tests/ResumableFunctions.Runner.TestShell/ResumableFunctions.Runner.TestShell.csproj) | Test shell helper harness for runner verification. |
|  | [`ResumableFunctions.Benchmarks`](Tests/ResumableFunctions.Benchmarks/ResumableFunctions.Benchmarks.csproj) | BenchmarkDotNet performance suites for the runner and storage layers. |

> **Layering rule:** projects under `Core/`, `Authoring/`, and the runtime engine never reference a concrete storage provider — they depend only on the repository contracts in `ResumableFunctions.Abstraction`. `Runtime/ResumableFunctions.Hosting.InProcess` is the provider-neutral composition root and accepts a configured store adapter. Provider-specific convenience APIs live in separate extension projects such as `Runtime/ResumableFunctions.Hosting.InProcess.Sqlite`.

---

## 💻 Writing a Workflow

ResumableFunctions are authored by inheriting from `WorkflowContainer` and returning `IAsyncEnumerable<Wait>`.

```csharp
using ResumableFunctions.Definition;

[Workflow("OrderProcessingWorkflow", 1)]
public sealed partial class OrderProcessingWorkflow : WorkflowContainer
{
    // Domain properties are automatically serialized and restored
    public int CurrentOrderId { get; set; }
    public string CurrentCustomer { get; set; } = string.Empty;

    public async IAsyncEnumerable<Wait> Run(OrderProcessingState state)
    {
        // Stack locals cannot be captured by matcher lambdas - hand them off explicitly
        int minOrderId = state.MinOrderId;

        // 1. Wait for an external Order Submitted event
        yield return WaitSignal<OrderSubmittedEvent>("OrderSubmittedSignal", "Wait for Order Submission")
            .WithState(minOrderId) // Only local/parameter values need WithState
            .MatchIf((order, minId) => order.OrderId > minId)
            .AfterMatch((order) =>
            {
                CurrentOrderId = order.OrderId;
                CurrentCustomer = order.CustomerName;
            });

        // 2. Wait for a specific duration
        yield return WaitDelay(TimeSpan.FromMinutes(5), "Grace period before payment charging");

        // 3. Wait for payment signal matching this specific Order ID
        // Container properties are rebound to the live deserialized instance at match time,
        // so reading them directly needs no closure and no WithState.
        yield return WaitSignal<PaymentProcessedEvent>("PaymentProcessedSignal", "Wait for Payment")
            .MatchIf((payment) => payment.OrderId == CurrentOrderId)
            .AfterMatch((payment) =>
            {
                Console.WriteLine($"Payment processed: {payment.IsSuccessful}");
            });

        // 4. Parallel execution wait group
        yield return WaitGroup([
            WaitSignal<ShippingEvent>("InventoryAllocated", "Wait for Inventory").MatchIf((e) => e.OrderId == CurrentOrderId),
            WaitSignal<ShippingEvent>("LabelPrinted", "Wait for Label").MatchIf((e) => e.OrderId == CurrentOrderId)
        ], "Parallel Fulfillment Preparation");

        // 5. Invoke a Sub-Workflow
        yield return WaitSubWorkflow(ShippingSubWorkflow(), "Execute Shipping Sub-Workflow");

        Console.WriteLine($"Order {CurrentOrderId} for {CurrentCustomer} fully processed!");
    }
}
```

> [!IMPORTANT]
> `.WithState(...)` is only for values kept in **stack locals or parameters** - those are the only things matcher lambdas are forbidden to capture (`WF000`). Container properties are read directly inside `MatchIf`/`AfterMatch` because the compiled matcher is rebound to the live deserialized container instance; passing them to `WithState` is redundant and freezes the value at wait-creation time.

---

## 🛠️ CLI Suite (`dotnet-wf`)

The engine includes `dotnet-wf` (`ResumableFunctions.Tools.CLI`) for CI/CD and developer workflows:

```bash
# Extract contract schemas from workflow assembly
dotnet wf schema --assembly "./bin/Release/net10.0/OrderResumableFunctions.dll" --out "./_Schemas"

# Verify schema compatibility gate in CI/CD pipeline (exits 1 on breaking drift)
dotnet wf verify --old "./bin/V1/OrderResumableFunctions.dll" --new "./bin/V2/OrderResumableFunctions.dll"

# Generate deployment manifest for worker supervisor
dotnet wf compare --old "./bin/V1/ResumableFunctions.dll" --new "./bin/V2/ResumableFunctions.dll" --out "./Publish"

# Generate strongly-typed C# WorkflowMigration boilerplate
dotnet wf migrate --workflow "OrderProcessingWorkflow" --from 1 --to 2 --out "./Migrations"
```

---

## 🛠️ Getting Started & Demos

### Prerequisites
* [.NET 10.0 SDK](https://dotnet.microsoft.com/download)

### 1. Run the Interactive SQLite CLI Demo
```bash
dotnet run --project Samples/InProcessSqliteSample/InProcessSqliteSample.csproj
```
Interactive terminal dashboard to launch workflows, inspect active SQLite wait tables (`SignalWaitEntity`, `CommandWaitEntity`), dispatch signals, and track logs.

### 2. Run the Embedded Admin Web UI Demo
```bash
dotnet run --project Samples/ResumableFunctions.Admin.UI.Sample/ResumableFunctions.Admin.UI.Sample.csproj
```
Starts an ASP.NET Core server hosting the Admin UI at `http://localhost:5000/admin`. Explore active instances, visual DAG network graphs, step trace timelines, and live signal dispatching.

### 3. Run the Out-of-Process Worker & CLI Demo
```bash
dotnet run --project Samples/OutOfProcessWorkerSample/OutOfProcessWorkerSample.csproj
```
Demonstrates spawning isolated out-of-process worker sub-processes managed over Named Pipe IPC, sending IPC commands, and executing `dotnet-wf` schema/manifest extraction.

---

## 📚 Documentation & Reference Index

- 📘 [Project Summary Sheet](_Documents/PROJECT_SUMMARY.md)
- 📘 [Project Dependency Graph](_Documents/ProjectDependencies.md)
- 📘 [Wiki Documentation](ResumableFunctions.wiki/Home.md)
- 📘 [HowTo & Migration Guides](_Documents/HowTo/index.md)
- 📘 [Admin Web UI Overview](Operations/ResumableFunctions.Admin.UI/README.md)
- 📘 [CLI Tool Suite Reference](Operations/ResumableFunctions.Tools.CLI/README.md)
- 📘 [Roslyn Analyzers Guide](Authoring/ResumableFunctions.Analyzers/README.md)
