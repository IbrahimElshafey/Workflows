# ResumableFunctions project evaluation

18 December 2026 · Windows working tree based on `6113f7b` · Engineering review

**Fund a four-week internal pilot. Hold the public release.** The engine has useful coverage for durable waits, recovery and persistence. The main open question is whether a team can install the packages, park an approval and resume it after a restart using documented APIs alone. The sample still depends on a private field, and its startup needs another test.

See [Next steps and enhancements](Next-Steps-Enhancements.md) for the proposed beta scope, release checks and follow-up work.

## What works well

| Strength | Evidence in this repository | Why it matters |
|---|---|---|
| C# authoring with early feedback | `ResumableFunctions.Definition`, the Roslyn analyzer, code fixes and `AnalyzerTests` | Developers can catch mistakes such as capturing local state before discovering them on resume. |
| Execution and persistence have distinct owners | Runner and Orchestrator are separate projects. Neither directly references an EF provider. | The team can exercise workflow behavior in memory and test transaction failures separately. Preserve this boundary. |
| Persistence reflects how workflows are used | The EF store saves state and exposes lookups for signal waits and due timers. | An incoming event can find candidates without reconstructing every running workflow. Actual throughput still needs measurement. |
| Tests cover expensive failure modes | `DlqAtomicityTests`, `CompensationReliabilityTests`, `WorkflowRehydrationTests` and `MigrationSnapshotTests` | These give maintainers a starting point for changing storage without silently breaking parked instances. |

## Architecture changes in the working tree

| Change | Evidence | What it establishes |
|---|---|---|
| Storage no longer inherits authoring through `Common.Abstraction`. | [Shared contracts](../Core/ResumableFunctions.Abstraction), [state type resolution](../Core/ResumableFunctions.Abstraction/Runner/WorkflowStateTypes.cs) and [JSON implementation](../Core/ResumableFunctions.Serialization) | Storage can read persisted data without a project dependency on the workflow DSL. The definition registry supplies type information when available. |
| Persisted JSON has a compatibility baseline. | [Fixtures](../Tests/ResumableFunctions.Storage.Tests/Fixtures) and [round-trip tests](../Tests/ResumableFunctions.Storage.Tests/PersistedJsonTests.cs) | The tests check nested waits, state and authored waits against stored JSON. They also exercise EF column conversions. A full upgrade still needs a restart test. |
| Applications select the storage provider. | [In-process host](../Runtime/ResumableFunctions.Hosting.InProcess/README.md), [SQLite extension](../Runtime/ResumableFunctions.Hosting.InProcess.Sqlite/README.md) and [PostgreSQL consumer tests](../Tests/ResumableFunctions.ProviderIsolation.Tests) | The host accepts a configured store. The PostgreSQL consumer can build without SQLite artifacts. |
| CI uses the repository SDK and checks dependency boundaries. | [Build, test and benchmark jobs](../.github/workflows/dotnet.yml) and [SDK selection](../global.json) | The build checks restored storage dependencies for authoring and communication libraries and checks the PostgreSQL consumer for SQLite. |

## Remaining adoption risks

- **Public registration.** [RegisterWorkflows](../Authoring/ResumableFunctions.Definition/DI.cs) throws `NotImplementedException`. The [SQLite sample](../Samples/InProcessSqliteSample/Program.cs) reads the private `registrationPackage` field through reflection. A field rename could break the quickstart.
- **Startup.** An earlier Windows run of the Release sample from an empty directory printed the database path but did not reach the menu within 60 seconds with redirected input. The process was stopped. The cause and interactive behavior remain unverified.
- **Installation.** The [root README](../README.md) still points to .NET 10 in the badge, prerequisites and CLI example. The proposed beta targets .NET 11.
- [Admin options](../Operations/ResumableFunctions.Admin.UI/ResumableFunctionsAdminUIOptions.cs) enable writes by default. The [actions controller](../Operations/ResumableFunctions.Admin.UI/Controllers/ActionsController.cs) checks capabilities and antiforgery tokens. The reviewed [route setup](../Operations/ResumableFunctions.Admin.UI/Extensions/AdminUIApplicationBuilderExtensions.cs) does not itself require an authorization policy. Host configuration can provide additional controls.

## Where to use it

A supervised purchase approval is a good first pilot. Have the workflow wait for a manager, send a reminder and record the outcome. Keep a manual recovery path and an application-owned operation key for notifications. Measure resume time, overdue timers, duplicate deliveries and manual repairs.

For a short synchronous request, ordinary application code is simpler. Defer payments, irreversible fulfillment and shared multi-tenant use until recovery, access isolation and load tests pass on the intended deployment. Demand, operating cost and maintenance savings remain unmeasured.

## Verification and limits

The latest local Windows run used SDK `11.0.101` and `dotnet test ResumableFunctions.sln -p:NuGetAudit=false`. **All 243 tests passed**, with zero skipped. Dependency auditing was disabled.

| Suite | Passed |
|---|---:|
| Runner | 185 |
| Storage | 51 |
| Provider isolation | 4 |
| Out of process | 3 |

The storage dependency check passed locally for all four storage projects. A simulated authoring dependency triggered the expected failure. The hosted CI run remains unverified.

The [provider matrix](../Tests/ResumableFunctions.Storage.Tests/StoreProviderMatrixTests.cs) includes PostgreSQL and SQL Server only when connection strings are available. The consumer tests verify packaging and registration. Live database parity, production throughput, deployed access controls and recovery across releases remain open.
