# ResumableFunctions next steps and enhancements

18 December 2026 · Proposed plan for `1.0.0-beta.1` · [Project evaluation](Project-Evaluation.md)

**First milestone** — a developer installs the packages, starts an approval, stops the process at a persisted wait and resumes the same instance after restart. A second run demonstrates a timeout. Both runs must work from the published guide alone.

## Pilot scope

Support one .NET 11 process, local SQLite, trusted workflow code, one database owner, signals, durable waits and timeouts. Use synthetic data. Keep the dashboard optional and disabled in the quickstart. Label other providers, remote workers, live migrations and independent timer deployments experimental. Publish the exact supported upgrade path, even if the first beta requires a new database.

Budget two engineers for up to four weeks. Recruit two .NET teams with approval or fulfillment processes. Ask each to implement a real wait, timeout and retry. Compare implementation time, custom persistence code and recovery effort with their current approach. Record every intervention by an engine maintainer.

## Release work in order

| When and owner | Work | Evidence required to proceed |
|---|---|---|
| Week 1 · Build maintainer | Update the [README](../README.md) badge, prerequisites and CLI example for .NET 11. Verify or remove the project count. Confirm [CI](../.github/workflows/dotnet.yml) resolves the SDK in [global.json](../global.json). | A fresh Windows and Linux checkout restores, builds and tests with the declared SDK. Save test results and review new warnings. |
| Week 1 · Host maintainer | Reproduce [sample startup](../Samples/InProcessSqliteSample/Program.cs) with interactive and redirected input. Instrument schema creation, registration, synchronization and scheduler startup. Add a noninteractive smoke mode with a timeout and explicit errors. | A fresh database reaches the first wait, closes cleanly and reloads the same instance on the next run. |
| Week 2 · API maintainer | Implement or remove the public [RegisterWorkflows stub](../Authoring/ResumableFunctions.Definition/DI.cs). Replace the [sample's private field lookup](../Samples/InProcessSqliteSample/Program.cs) for `registrationPackage` with a supported registration and synchronization API. | A separate consumer builds from prerelease packages using only documented public APIs. Renaming a private field cannot break the sample. |
| Week 2 · Runtime maintainer | Automate the failure scenarios below. Define acknowledgement timing, retry limits, deduplication retention and the application handler's responsibilities. | Repeated runs produce the expected persisted state and effect counts. Every failure can be traced by instance and message ID. |
| Week 3 · Host and operations maintainers | Provide backup, restore, stuck-instance diagnosis and rollback instructions. For dashboard use, require explicit access policies, redact sensitive state and default writes to off. | A second operator restores a backup and resumes a parked workflow. If the UI ships, automated tests deny anonymous reads and unauthorized writes. |
| Week 4 · Release maintainer | Pack the supported libraries and analyzer. Install from a clean feed into an empty project. Publish a compatibility table, known issues, changelog and issue template. | Two pilot developers reach a persisted wait within 15 minutes each using the guide alone. Tag the tested commit and distribute the tested artifacts to those teams. |

**Week two decision.** Continue if one team can install the package and resume an instance after a restart without private APIs. Otherwise concentrate on registration and recovery and freeze provider expansion.

## Failure tests for the release candidate

Use a file-backed database and separate processes. Inspect the database after restart and record external effects in a separate test service.

| Scenario | Expected result |
|---|---|
| Kill the host before saving an approval, then retry the same message ID. Repeat after commit but before acknowledgement. | One transition, one consumed wait and a recoverable outcome for the caller in both cases. |
| Race a timeout against an approval, then restart after the deadline. | One branch wins. No pending timer can advance the completed step. |
| Kill the host after a handler records an effect but before it returns. | A retry carries the same operation key. The test handler deduplicates it. A database transaction alone cannot guarantee exactly one external action. |
| Send an invalid payload, then a valid event for another instance. | The bad event is diagnosable and retries are bounded. The healthy workflow progresses. |
| Park an instance on the previous supported build and upgrade. | The new build resumes it correctly or refuses the incompatible version before changing state. |

Delay the beta if a correctness gate fails. For a failed rollout, stop accepting signals, preserve the database and logs, and rehearse recovery on a copy. Reconcile external effects before replaying messages. Use a previous binary only with a compatible schema and snapshot format.

**After the pilot**, expand investment if both teams complete the exercise independently, at least one chooses to keep using ResumableFunctions and the tests show no unexplained state loss or duplicate business effects. If neither team sees a maintenance advantage, keep ResumableFunctions internal and pause platform expansion.

## Follow-up enhancements

1. **Preserve compatibility across releases.** Retain the [original JSON fixtures](../Tests/ResumableFunctions.Storage.Tests/Fixtures) when the format changes. Add a fixture for each new supported shape and extend the [serializer and EF tests](../Tests/ResumableFunctions.Storage.Tests/PersistedJsonTests.cs). Verify older snapshots still load or fail before any write.
2. **Protect the public API.** Capture a baseline from the first tested beta packages. Compare later builds against it in CI and compile a clean consumer from packed artifacts. Keep the existing storage and provider isolation checks.
3. **Separate store responsibilities.** Extract read queries from [WorkflowStore](../DataStore/ResumableFunctions.Storage.EntityFrameworkCore/WorkflowStore.cs), then timer claims and worker tracking. Keep state updates, wait changes and message receipts under one transaction owner. Run atomicity and concurrency tests after each extraction.
4. **Expand provider coverage when a pilot needs it.** Run the [provider matrix](../Tests/ResumableFunctions.Storage.Tests/StoreProviderMatrixTests.cs) against the target database in CI. Repeat the restart and failure scenarios on that provider before adding it to the support table.

## Design constraints for future changes

| Boundary | Owns | Allowed dependencies |
|---|---|---|
| Authoring | Primitives, workflow definitions, signal and command declarations | Small public contracts only. Ship analyzers as build assets. |
| Execution | Runner, matching, evaluation and result construction | Definition model and execution contracts. No EF, hosting or provider references. |
| Coordination | Orchestrator, retries and commit decisions | Execution, clock, dispatch and persistence interfaces. Keep timer polling outside the decision logic. |
| Adapters | EF Core, provider specifics, timer polling, HTTP, gRPC and worker IPC | Implement the relevant interfaces. Keep wire formats and EF entities internal to adapters. |
| Composition | In-process host, standalone services and sample applications | Select concrete adapters and configure lifetimes here. Offer one SQLite convenience entry point. |
| Operations | Admin UI, CLI and migration tooling | Explicit query, command and version contracts. Avoid direct access to runtime internals. |
