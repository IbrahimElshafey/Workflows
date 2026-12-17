# Workflows project evaluation and v1 beta launch plan

18 December 2026 · Repository revision `5343a89` · Engineering review

**Fund a limited beta. Hold the public release.** The strongest use case is a .NET team that wants a long-running business process to live inside its existing application. The first proof should be an approval that survives a deployment, accepts a retried message and times out predictably. A developer should be able to demonstrate all three from a clean install.

## 1. What is good

| Strength | Evidence in this repository | Why it matters |
|---|---|---|
| C# authoring with early feedback | `Workflows.Definition`, the Roslyn analyzer, code fixes and `AnalyzerTests` | Developers can catch mistakes such as capturing local state before discovering them on resume. |
| Execution and persistence have distinct owners | Runner and Orchestrator are separate projects. Neither directly references an EF provider. | The team can exercise workflow behavior in memory and test transaction failures separately. Preserve this boundary. |
| Persistence reflects how workflows are used | The EF store saves state and exposes lookups for signal waits and due timers. | An incoming event can find candidates without reconstructing every running workflow. Actual throughput still needs measurement. |
| Tests cover expensive failure modes | `DlqAtomicityTests`, `CompensationReliabilityTests`, `WorkflowRehydrationTests` and `MigrationSnapshotTests` | These give maintainers a starting point for changing storage without silently breaking parked instances. |

The most valuable combination is C# authoring, compile-time feedback and durable resumption. Make that the first five minutes of the demonstration. Worker deployment choices can come later.

## 2. Is it worth investing in?

**Yes, for a time-boxed engineering investment.** I would allocate two engineers for up to four weeks, with a decision after week two. This is a proposed budget and assumes an internal pilot team is available. The repository provides evidence of technical progress. It gives no reliable estimate of demand, operating cost or revenue.

Recruit two .NET teams maintaining approvals or fulfillment processes. Have each implement one real wait, timeout and retry using Workflows. Compare implementation time, custom persistence code and recovery effort with their current approach. Record every intervention by an engine maintainer.

- **Week two decision.** Continue if one team can install the package and resume an instance after a process restart without private APIs. If that fails, focus the remaining effort on the host and recovery path. Freeze provider expansion.
- **After the pilot.** Expand investment if both teams can run the exercise independently, at least one elects to keep using it, and the failure tests below show no unexplained state loss or duplicate business effects. If neither team sees a maintenance advantage, keep it as an internal library and pause platform work.

The main investment risk is supporting every combination of host, database, worker version and transport before establishing which combination users need.

## 3. How to launch v1 beta

**Proposed support promise for `1.0.0-beta.1`** — one .NET 11 process, local SQLite, trusted workflow code, one database owner, signals, durable waits and timeouts. Use synthetic data. Keep the dashboard optional and disabled in the quickstart. Label other providers, remote workers, live migrations and independent timer deployments experimental. Publish the exact supported upgrade path, even if the first beta requires a new database.

### Release work in order

| When and owner | Work | Evidence required to proceed |
|---|---|---|
| Week 1 · Build maintainer | Align all three SDK setup steps in [CI](../.github/workflows/dotnet.yml) with [global.json](../global.json). Correct the .NET 10 badge, prerequisites, CLI paths and stale project count in the root README. | A fresh Windows and Linux checkout restores, builds and tests with the declared SDK. Save test results and review new warnings. |
| Week 1 · Host maintainer | Investigate sample startup. Instrument schema creation, registration, synchronization and scheduler startup. Add a noninteractive smoke mode with a timeout and explicit errors. | A fresh database reaches the first wait, closes cleanly and reloads the same instance on the next run. |
| Week 2 · API maintainer | Implement or remove the public [RegisterWorkflows stub](../Definition/Workflows.Definition/DI.cs). Replace the [sample's private field lookup](../Samples/InProcessSqliteSample/Program.cs) for `registrationPackage` with a supported registration and synchronization API. | A separate consumer builds from prerelease packages using only documented public APIs. Renaming a private field cannot break the sample. |
| Week 2 · Runtime maintainer | Automate the failure scenarios below. Define acknowledgement timing, retry limits, deduplication retention and the application handler's responsibilities. | Repeated runs produce the expected persisted state and effect counts. Every failure can be traced by instance and message ID. |
| Week 3 · Host and operations maintainers | Provide backup, restore, stuck-instance diagnosis and rollback instructions. For dashboard use, require explicit access policies, redact sensitive state and default writes to off. | A second operator restores a backup and resumes a parked workflow. If the UI ships, automated tests deny anonymous reads and unauthorized writes. |
| Week 4 · Release maintainer | Pack the supported libraries and analyzer. Install from a clean feed into an empty project. Publish a compatibility table, known issues, changelog and issue template. | Two pilot developers reach a persisted wait within 15 minutes each using the guide alone. Tag the tested commit and distribute the tested artifacts to those teams. |

These are proposed gates. Delay the beta if a correctness gate fails. For a failed rollout, stop accepting signals, preserve the database and logs, and rehearse recovery on a copy. Reconcile external effects before replaying messages. Use a previous binary only with a compatible schema and snapshot format.

### Failure tests for the release candidate

Use a file-backed database and separate processes. Inspect the database after restart and record external effects in a separate test service.

| Scenario | Expected result |
|---|---|
| Kill the host before saving an approval, then retry the same message ID. Repeat after commit but before acknowledgement. | One transition, one consumed wait and a recoverable outcome for the caller in both cases. |
| Race a timeout against an approval, then restart after the deadline. | One branch wins. No pending timer can advance the completed step. |
| Kill the host after a handler records an effect but before it returns. | A retry carries the same operation key. The test handler deduplicates it. A database transaction alone cannot guarantee exactly one external action. |
| Send an invalid payload, then a valid event for another instance. | The bad event is diagnosable and retries are bounded. The healthy workflow progresses. |
| Park an instance on the previous supported build and upgrade. | The new build resumes it correctly or refuses the incompatible version before changing state. |

## 4. Would I use it in my projects?

**Yes for a supervised internal pilot.** I would start with a purchase request that waits for a manager, sends a reminder and records the outcome. I would keep a manual recovery path and use an application-owned operation key for notifications. I would measure time to resume, overdue timers, duplicate deliveries and manual repairs.

For a short synchronous request, ordinary application code is simpler. For payments, irreversible fulfillment or a shared multi-tenant service, I would defer adoption until recovery, access isolation and load tests pass on the intended deployment. A team that requires PostgreSQL should run its pilot on PostgreSQL and include it in CI before relying on these results.

## 5. How I would organize the code

Keep the existing project layout through beta. Change dependencies first. The clearest design test is whether an application author can define a workflow without knowing the store, and whether a maintainer can change a provider without changing workflow execution.

| Boundary | Owns | Allowed dependencies |
|---|---|---|
| Authoring | Primitives, workflow definitions, signal and command declarations | Small public contracts only. Ship analyzers as build assets. |
| Execution | Runner, matching, evaluation and result construction | Definition model and execution contracts. No EF, hosting or provider references. |
| Coordination | Orchestrator, retries and commit decisions | Execution, clock, dispatch and persistence interfaces. Keep timer polling outside the decision logic. |
| Adapters | EF Core, provider specifics, timer polling, HTTP, gRPC and worker IPC | Implement the relevant interfaces. Keep wire formats and EF entities internal to adapters. |
| Composition | In-process host, standalone services and sample applications | Select concrete adapters and configure lifetimes here. Offer one SQLite convenience entry point. |
| Operations | Admin UI, CLI and migration tooling | Explicit query, command and version contracts. Avoid direct access to runtime internals. |

### Refactor in small, verifiable steps

1. **Before beta, simplify registration.** Let the definition builder produce a validated registration package. Let the host pass it to the repository. Keep database synchronization out of the definition assembly. Prove the change by removing reflection and manual repository wiring from the sample.
2. **Separate store responsibilities behind the existing interface.** [WorkflowStore](../DataStore/Workflows.Storage.EntityFrameworkCore/WorkflowStore.cs) handles timers, snapshots, worker capabilities, compensation and signal processing. Extract read queries first, then timer claims and worker tracking. Keep state updates, wait changes and message receipts under one transaction owner. Run atomicity and concurrency tests after each extraction.
3. **Narrow shared dependencies.** [Common.Abstraction](../Core/Workflows.Common.Abstraction/Workflows.Common.Abstraction.csproj) references Definition, so storage inherits an authoring dependency. Move the minimal shared records and interfaces into the existing lower-level contracts. Move concrete serialization into an implementation module. Keep persisted JSON fixtures to catch compatibility breaks.
4. **Isolate provider selection.** The in-process host directly references SQLite. Keep its convenient API in a SQLite extension while making the underlying host accept a configured store. Verify that a PostgreSQL consumer can build without pulling in SQLite.
5. **Enforce the boundaries in CI.** Check project references for forbidden dependencies, compare public APIs against the beta baseline and run a consumer test against packed artifacts. Start with folders and internal classes. Create a new assembly only for a meaningful dependency, distribution or deployment boundary.

## Review evidence and limits

- On Windows with SDK `11.0.101`, `dotnet test Workflows.sln -c Release -p:NuGetAudit=false` passed **229 tests** across Runner (180), Storage (46) and OutOfProcess (3), with zero skipped. The subsequent incremental `dotnet build Workflows.sln -c Release --no-restore` reported 19 warnings and zero errors. The test compilation also emitted warnings. Dependency auditing was disabled for this run.
- The [provider matrix](../Tests/Workflows.Storage.Tests/StoreProviderMatrixTests.cs) adds PostgreSQL and SQL Server only when connection strings are present. The storage result does not establish parity across providers.
- **Open startup issue.** From an empty temporary directory, launching the Release `InProcessSqliteSample.dll` with redirected input `6` followed by a newline printed the banner and database path but no menu within 60 seconds. The process was terminated. Reproduce with an interactive console as well. The cause and impact on interactive use remain unknown.
- [Admin options](../Administration/Workflows.Admin.UI/WorkflowsAdminUIOptions.cs) enable writes by default. The [actions controller](../Administration/Workflows.Admin.UI/Controllers/ActionsController.cs) checks capabilities and antiforgery tokens. The reviewed [route setup](../Administration/Workflows.Admin.UI/Extensions/AdminUIApplicationBuilderExtensions.cs) does not itself require an authorization policy. Host configuration can provide additional controls.
- This review sampled code and exercised local tests. It did not measure production throughput, verify a deployed security configuration, run a prolonged recovery trial or validate customer demand.
