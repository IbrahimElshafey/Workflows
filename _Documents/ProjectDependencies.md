# ResumableFunctions.sln Project Dependency Graph

This diagram shows the direct project-to-project references inside `ResumableFunctions.sln`. Arrows point from a project to the projects it directly references.

```mermaid
graph TD
    %% Foundation / Core libraries
    Primitives["ResumableFunctions.Primitives"]
    Abstraction["ResumableFunctions.Abstraction"]
    Communication["ResumableFunctions.Communication.Abstraction"]
    Definition["ResumableFunctions.Definition"]
    Serialization["ResumableFunctions.Serialization"]
    CommonShared["ResumableFunctions.Common (ResumableFunctions.Shared)"]

    Abstraction --> Primitives
    Definition --> Primitives
    Definition --> Abstraction
    Serialization --> Abstraction
    CommonShared --> Communication
    CommonShared --> Serialization

    %% Runtime
    Runner["ResumableFunctions.Runner"]
    Orchestrator["ResumableFunctions.Orchestrator"]
    RunnerTestShell["ResumableFunctions.Runner.TestShell"]

    Runner --> Abstraction
    Runner --> CommonShared
    Runner --> Communication
    Runner --> Definition
    Orchestrator --> Abstraction
    Orchestrator --> Communication
    RunnerTestShell --> Runner

    %% Storage
    StorageEF["ResumableFunctions.Storage.EntityFrameworkCore"]
    StorageSqlite["ResumableFunctions.Storage.Sqlite"]
    StoragePostgres["ResumableFunctions.Storage.Postgres"]
    StorageSqlServer["ResumableFunctions.Storage.SqlServer"]

    StorageEF --> Abstraction
    StorageEF --> Serialization
    StorageSqlite --> StorageEF
    StoragePostgres --> StorageEF
    StorageSqlServer --> StorageEF

    %% Clients
    Client["ResumableFunctions.SignalSender"]
    ClientWebApi["ResumableFunctions.Client.WebApi"]
    ClientGrpc["ResumableFunctions.Client.gRPC"]

    Client --> Abstraction
    Client --> Communication
    ClientWebApi --> Client
    ClientGrpc --> Client

    %% Admin UI & Tools
    AdminUI["ResumableFunctions.Admin.UI"]
    ToolsCLI["ResumableFunctions.Tools.CLI"]
    Analyzers["ResumableFunctions.Analyzers"]

    AdminUI --> Abstraction
    AdminUI --> StorageEF
    AdminUI --> StorageSqlite
    AdminUI --> StorageSqlServer
    AdminUI --> StoragePostgres

    ToolsCLI --> Analyzers
    ToolsCLI --> Definition

    %% Hosting
    HostingInProcess["ResumableFunctions.Hosting.InProcess"]
    HostingInProcessSqlite["ResumableFunctions.Hosting.InProcess.Sqlite"]

    HostingInProcess --> Orchestrator
    HostingInProcess --> Runner
    HostingInProcess --> StorageEF
    HostingInProcessSqlite --> HostingInProcess
    HostingInProcessSqlite --> StorageSqlite

    %% Samples
    SampleInProcessSqlite["InProcessSqliteSample"]
    SampleAdminUI["ResumableFunctions.Admin.UI.Sample"]
    SampleOutOfProcess["OutOfProcessWorkerSample"]
    SampleWorkflow["WorkflowSample"]

    SampleInProcessSqlite --> Analyzers
    SampleInProcessSqlite --> Definition
    SampleInProcessSqlite --> HostingInProcess
    SampleInProcessSqlite --> HostingInProcessSqlite
    SampleInProcessSqlite --> StorageSqlite
    SampleInProcessSqlite --> Abstraction
    SampleInProcessSqlite --> CommonShared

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
    SampleOutOfProcess --> CommonShared

    SampleWorkflow --> Analyzers
    SampleWorkflow --> Definition
    SampleWorkflow --> Runner
    SampleWorkflow --> Abstraction

    %% Tests
    TestSomething["TestSomething"]
    TestRunner["ResumableFunctions.Runner.Tests"]

    TestSomething --> Abstraction
    TestSomething --> CommonShared

    TestRunner --> Analyzers
    TestRunner --> CommonShared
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

- **Foundational layer**: `ResumableFunctions.Primitives` is referenced by `ResumableFunctions.Abstraction` and `ResumableFunctions.Definition`.
- Workflow state and wait DTOs live in `ResumableFunctions.Abstraction`. The JSON converters in `ResumableFunctions.Serialization` use these contracts. `ResumableFunctions.Shared` provides expression serialization and registers the serializers and transport factory.
- **Storage providers**: `ResumableFunctions.Storage.Sqlite`, `ResumableFunctions.Storage.Postgres`, and `ResumableFunctions.Storage.SqlServer` all depend on `ResumableFunctions.Storage.EntityFrameworkCore`, which in turn references `ResumableFunctions.Abstraction` and `ResumableFunctions.Serialization`.
- **Client stack**: `ResumableFunctions.Client.WebApi` and `ResumableFunctions.Client.gRPC` both depend on the shared `ResumableFunctions.SignalSender` project.
- **CLI & Tools**: `ResumableFunctions.Tools.CLI` brings together Roslyn `ResumableFunctions.Analyzers` and `ResumableFunctions.Definition` to offer schema extraction, verification, manifest generation, and migration boilerplate creation.
- **Hosting providers**: `ResumableFunctions.Hosting.InProcess` is provider-neutral and depends on `ResumableFunctions.Storage.EntityFrameworkCore` for the store contracts only. The SQLite convenience overloads live in `ResumableFunctions.Hosting.InProcess.Sqlite`, which references both the host and `ResumableFunctions.Storage.Sqlite`. A PostgreSQL consumer can reference the host and `ResumableFunctions.Storage.Postgres` without pulling in SQLite.
- **Out-of-Process Worker Supervision**: `Samples/OutOfProcessWorkerSample` references `ResumableFunctions.Hosting.InProcess` (which contains `WorkerProcessSupervisor`), `ResumableFunctions.Tools.CLI`, and `ResumableFunctions.Runner` for managing dynamic out-of-process worker execution over IPC.
- **Admin Dashboard UI**: `ResumableFunctions.Admin.UI` integrates directly with all EF Core storage providers (`Sqlite`, `SqlServer`, `Postgres`) to render live database metrics, DAG topology networks, and instance execution traces.
- **Leaf analyzer**: `ResumableFunctions.Analyzers` has no project references of its own and targets `netstandard2.0` for Roslyn compiler integration.
