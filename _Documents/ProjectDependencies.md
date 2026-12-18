# Workflows.sln Project Dependency Graph

This diagram shows the direct project-to-project references inside `Workflows.sln`. Arrows point from a project to the projects it directly references.

```mermaid
graph TD
    %% Foundation / Core libraries
    Primitives["Workflows.Primitives"]
    Abstraction["Workflows.Abstraction"]
    Communication["Workflows.Communication.Abstraction"]
    Definition["Workflows.Definition"]
    CommonAbstraction["Workflows.Common.Abstraction"]
    CommonShared["Workflows.Common (Workflows.Shared)"]

    Abstraction --> Primitives
    Definition --> Primitives
    Definition --> Abstraction
    CommonAbstraction --> Abstraction
    CommonAbstraction --> Communication
    CommonAbstraction --> Definition
    CommonShared --> CommonAbstraction

    %% Runtime
    Runner["Workflows.Runner"]
    Orchestrator["Workflows.Orchestrator"]
    RunnerTestShell["Workflows.Runner.TestShell"]

    Runner --> Abstraction
    Runner --> CommonAbstraction
    Runner --> Communication
    Runner --> Definition
    Orchestrator --> Abstraction
    Orchestrator --> CommonAbstraction
    Orchestrator --> Communication
    RunnerTestShell --> Runner

    %% Storage
    StorageEF["Workflows.Storage.EntityFrameworkCore"]
    StorageSqlite["Workflows.Storage.Sqlite"]
    StoragePostgres["Workflows.Storage.Postgres"]
    StorageSqlServer["Workflows.Storage.SqlServer"]

    StorageEF --> Abstraction
    StorageEF --> CommonAbstraction
    StorageSqlite --> StorageEF
    StoragePostgres --> StorageEF
    StorageSqlServer --> StorageEF

    %% Clients
    Client["Workflows.SignalSender"]
    ClientWebApi["Workflows.Client.WebApi"]
    ClientGrpc["Workflows.Client.gRPC"]

    Client --> Abstraction
    Client --> Communication
    ClientWebApi --> Client
    ClientGrpc --> Client

    %% Admin UI & Tools
    AdminUI["Workflows.Admin.UI"]
    ToolsCLI["Workflows.Tools.CLI"]
    Analyzers["Workflows.Analyzers"]

    AdminUI --> Abstraction
    AdminUI --> StorageEF
    AdminUI --> StorageSqlite
    AdminUI --> StorageSqlServer
    AdminUI --> StoragePostgres

    ToolsCLI --> Analyzers
    ToolsCLI --> Definition
    ToolsCLI --> CommonShared

    %% Hosting
    HostingInProcess["Workflows.Hosting.InProcess"]
    HostingInProcessSqlite["Workflows.Hosting.InProcess.Sqlite"]

    HostingInProcess --> Orchestrator
    HostingInProcess --> Runner
    HostingInProcess --> StorageEF
    HostingInProcessSqlite --> HostingInProcess
    HostingInProcessSqlite --> StorageSqlite

    %% Samples
    SampleInProcessSqlite["InProcessSqliteSample"]
    SampleAdminUI["Workflows.Admin.UI.Sample"]
    SampleOutOfProcess["OutOfProcessWorkerSample"]
    SampleWorkflow["WorkflowSample"]

    SampleInProcessSqlite --> Analyzers
    SampleInProcessSqlite --> Definition
    SampleInProcessSqlite --> HostingInProcess
    SampleInProcessSqlite --> HostingInProcessSqlite
    SampleInProcessSqlite --> StorageSqlite
    SampleInProcessSqlite --> Abstraction
    SampleInProcessSqlite --> CommonAbstraction

    SampleAdminUI --> AdminUI
    SampleAdminUI --> Orchestrator
    SampleAdminUI --> HostingInProcess
    SampleAdminUI --> HostingInProcessSqlite
    SampleAdminUI --> StorageSqlite
    SampleAdminUI --> StorageSqlServer

    SampleOutOfProcess --> HostingInProcess
    SampleOutOfProcess --> ToolsCLI
    SampleOutOfProcess --> Runner
    SampleOutOfProcess --> Abstraction
    SampleOutOfProcess --> CommonAbstraction

    SampleWorkflow --> Analyzers
    SampleWorkflow --> Definition
    SampleWorkflow --> Runner
    SampleWorkflow --> Abstraction

    %% Tests
    TestSomething["TestSomething"]
    TestRunner["Workflows.Runner.Tests"]

    TestSomething --> Abstraction
    TestSomething --> CommonAbstraction

    TestRunner --> Analyzers
    TestRunner --> CommonAbstraction
    TestRunner --> Runner
    TestRunner --> Definition
    TestRunner --> Abstraction
    TestRunner --> HostingInProcess
    TestRunner --> HostingInProcessSqlite
    TestRunner --> RunnerTestShell
    TestRunner --> Client
    TestRunner --> ClientWebApi
    TestRunner --> ClientGrpc
    TestRunner --> StorageEF
    TestRunner --> StorageSqlite
    TestRunner --> ToolsCLI
```

## Key Observations

- **Foundational layer**: `Workflows.Primitives` is referenced by `Workflows.Abstraction` and `Workflows.Definition`.
- **Central hub**: `Workflows.Common.Abstraction` pulls together `Workflows.Abstraction`, `Workflows.Communication.Abstraction`, and `Workflows.Definition`, and is consumed by `Workflows.Runner`, `Workflows.Orchestrator`, tests, and samples.
- **Storage providers**: `Workflows.Storage.Sqlite`, `Workflows.Storage.Postgres`, and `Workflows.Storage.SqlServer` all depend on `Workflows.Storage.EntityFrameworkCore`, which in turn references `Workflows.Abstraction` and `Workflows.Common.Abstraction`.
- **Client stack**: `Workflows.Client.WebApi` and `Workflows.Client.gRPC` both depend on the shared `Workflows.SignalSender` project.
- **CLI & Tools**: `Workflows.Tools.CLI` brings together Roslyn `Workflows.Analyzers`, `Workflows.Definition`, and `Workflows.Common` to offer schema extraction, verification, manifest generation, and migration boilerplate creation.
- **Hosting providers**: `Workflows.Hosting.InProcess` is provider-neutral and depends on `Workflows.Storage.EntityFrameworkCore` for the store contracts only. The SQLite convenience overloads live in `Workflows.Hosting.InProcess.Sqlite`, which references both the host and `Workflows.Storage.Sqlite`. A PostgreSQL consumer can reference the host and `Workflows.Storage.Postgres` without pulling in SQLite.
- **Out-of-Process Worker Supervision**: `Samples/OutOfProcessWorkerSample` references `Workflows.Hosting.InProcess` (which contains `WorkerProcessSupervisor`), `Workflows.Tools.CLI`, and `Workflows.Runner` for managing dynamic out-of-process worker execution over IPC.
- **Admin Dashboard UI**: `Workflows.Admin.UI` integrates directly with all EF Core storage providers (`Sqlite`, `SqlServer`, `Postgres`) to render live database metrics, DAG topology networks, and instance execution traces.
- **Leaf analyzer**: `Workflows.Analyzers` has no project references of its own and targets `netstandard2.0` for Roslyn compiler integration.
