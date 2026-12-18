Wrong or questionable references, ordered by severity:

**1. `ResumableFunctions.Hosting.InProcess` → `ResumableFunctions.Storage.Sqlite`**
A hosting library hard-binds one provider. Consumers can't pick Postgres/SqlServer without dragging Sqlite in. Hosting should depend on `ResumableFunctions.Abstraction` only; the composition root (sample/app) chooses the provider.

**2. `ResumableFunctions.Admin.UI` → all three providers + `StorageEF`**
Same issue, worse. A UI library shouldn't reference concrete providers. Depend on the abstraction; the host registers the provider. Currently every consumer of Admin.UI ships all three drivers.

**3. `ResumableFunctions.Hosting.InProcess` hosts `WorkerProcessSupervisor`, and `OutOfProcessWorkerSample` references it**
An out-of-process supervisor living in an "InProcess" project is a naming/responsibility mismatch. Extract `ResumableFunctions.Hosting.OutOfProcess` (or `Workers`).

**4. `ResumableFunctions.Runner.Tests` → everything (14 references)**
One test project spanning Runner, Hosting, Clients, Storage, and CLI is integration tests labeled as unit tests. Split: `Runner.Tests` (Runner, Definition, Abstraction) and `Integration.Tests` for the rest. Also `Analyzers` as a plain project reference should be `OutputItemType="Analyzer" ReferenceOutputAssembly="false"` (applies to every consumer: tests, samples, CLI).

**5. `ResumableFunctions.Tools.CLI` → `ResumableFunctions.Analyzers`**
A CLI referencing a `netstandard2.0` Roslyn analyzer project is only valid if it uses it as a library (Roslyn APIs for schema extraction). If so, split the shared analysis logic from the analyzer packaging; otherwise drop the reference. Also: `OutOfProcessWorkerSample → Tools.CLI` pulls a CLI tool into a runtime sample. Likely wants the shared library only.

**6–9. Shared dependencies and storage isolation (resolved)**

The orchestrator uses the contracts directly. Storage references `ResumableFunctions.Abstraction` and `ResumableFunctions.Serialization`. The runner uses `ResumableFunctions.Shared` for registration and expression serialization and references authoring explicitly. CI checks restored storage dependencies, and the storage tests cover the persisted JSON format.

**10. Redundant direct references (minimal-graph hygiene)**
- `SampleInProcessSqlite → StorageSqlite, Abstraction, Shared, Definition` are all reachable via `HostingInProcess`/others.
- `SampleOutOfProcess → Runner, Abstraction, Shared` reachable via `HostingInProcess`.
- `Runner.Tests` lists `Abstraction`, `Definition`, `StorageEF`, `Client` while also referencing projects that bring them in.
Keep explicit references only where the code directly uses the types (arguably a valid practice), but then be consistent; currently it's mixed.

**11. Naming/placement**
- `TestSomething` is a placeholder; remove or rename.
- `ResumableFunctions.Runner.TestShell` is referenced only by tests; fine, but it's test infrastructure and should sit under the tests folder/naming (`.Testing`).
- `Communication.Abstraction` is referenced by `Client`, so Client depends on the same contract as Runner/Orchestrator. That's good; just keep Client free of `ResumableFunctions.Shared`.

**Acceptable as-is:** `Primitives` leaf, `Analyzers` leaf, Sqlite/Postgres/SqlServer → `StorageEF`, `Client.WebApi`/`gRPC` → `Client`.

**Other priorities:** #1–#2 (provider leakage into Hosting/Admin.UI), #4 (test project scope + analyzer reference form).