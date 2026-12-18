[Outdated]
# 🏗️ ResumableFunctions Engine: Architectural Reference Guide

## Core Philosophy
The ResumableFunctions engine is built on a strict separation between **Domain Definition**, **I/O & Persistence**, and **Compute & Execution**. By leveraging the C# compiler's native state machine (`IAsyncEnumerable`), the system provides a highly scalable, snapshot-based workflow engine without the overhead of event-sourcing/replay mechanisms.

---

### 1. ResumableFunctions.Definition (The DSL Layer)
**Responsibility:** Provide a pure, zero-dependency Domain Specific Language (DSL) for developers to author workflows.

* **Zero Dependencies:** This library has no knowledge of databases, messaging queues, or execution contexts. It is purely standard C#.
* **The State Machine:** ResumableFunctions are defined by inheriting from `WorkflowContainer` and using native C# `IAsyncEnumerable<Wait>` with `yield return` statements for control flow.
* **Wait Primitives:** Provides the core suspension instructions: `WaitSignal`, `WaitUntil` (Time), `WaitGroup` (MatchAny/MatchAll), `WaitSubWorkflow`, `ExecuteCommand`, and `Compensate`.
* **Clean Abstraction:** Infrastructure-specific Data Transfer Objects (DTOs) like `WaitDto` or `WorkflowStateObject` are kept `internal`. The library uses the `[InternalsVisibleTo("ResumableFunctions.Runner")]` pattern. This ensures the workflow author's IntelliSense remains perfectly clean while still allowing the engine to extract necessary structural data.

---

### 2. ResumableFunctions.Orchestrator (The IO & Routing Layer)
**Responsibility:** Act as the "Traffic Cop." It handles incoming webhooks/signals, fast database queries, and payload routing. It is deliberately "dumb" regarding C# internals.

* **Partial Matching:** When a signal arrives, the Orchestrator does *not* evaluate C# expressions. It performs a fast, relational database lookup (Partial Match) against flat, mandatory indexing keys (`ExactMatchPart` strings) extracted during the workflow's previous step.
* **Storage Split Strategy:**
    * **SQL (Relational):** Used for querying flat data like Registration, Signals, Wait indexes (including the dedicated `CompensationWaits` table mapped using TPC), and command queues.
    * **NoSQL/Document (JSON):** Used for storing the `WorkflowStateObject` (serialized closures, local variables, and the state machine index).
* **Transaction Coordinator:** It is the sole owner of ACID transactions. When the Runner returns a result, the Orchestrator atomically updates the `WorkflowStateObject`, deletes the old waits, and inserts the new waits.
* **State Hydration:** Once a partial match is found, the Orchestrator fetches the raw `WorkflowStateObject` from the DB (or memory cache) and sends it over the communication bus to the Runner.

---

### 3. ResumableFunctions.Runner (The Compute & Execution Layer)
**Responsibility:** Act as the "Brain." It handles state machine manipulation, C# expression tree parsing, delegate compilation, and exact matching. **It is 100% stateless and never touches the database directly.**

* **The Template Cache:** Memory-caches previously seen workflow step structures (`MatchExpressionTemplate`). This eliminates the performance penalty of parsing and compiling C# Expression Trees (`Reflection.Emit`) on every execution.
* **Exact Matching:** If a cache miss occurs, it deserializes the expression, extracts routing keys, compiles a `CompiledMatchDelegate`, and executes it in memory to validate that an incoming signal satisfies the workflow's logic.
* **State Machine Execution:**
    1. Injects the signal payload into the workflow's closure (`AfterMatchAction`).
    2. Hydrates the C# compiler-generated state machine using `ICoreRunner` (reflection-free).
    3. Advances the `IAsyncEnumerable` to the next `yield return`.
* **Unified Wait Serialization:**
    - All yielded wait types are processed by specialized `WaitSerializer` subclasses.
    - Every wait serialization suspends execution of the C# state machine run loop (`ContinueExecutionLoop = false`).
    - The serializer returns a boolean indicating whether the instance should be retained in the memory cache (`KeepInCache = true` for `Immediate` execution mode) or unloaded (`false` for `Deferred` execution mode).
* **DTO Generation:** It parses any newly yielded waits, extracts the flat mandatory DB keys, maps everything into DTOs, serializes the new state context, and returns the payload to the Orchestrator.

---

### 4. Communication Abstraction (The Decoupling Layer)
**Responsibility:** Ensure the Orchestrator and Runner are logically decoupled, allowing execution loops to run safely and asynchronously with zero-network overhead.

* **Transport Agnostic:** Communication is defined by interfaces (e.g., `IWorkflowRunnerClient`), but the runtime is configured to use a high-performance in-memory loopback transport (`InProcessMessageTransport`, `InProcessMessageSubscriber`) and `System.Threading.Channels` (`WorkflowExecutionChannel`).
* **The Flow:**
    1.  **Signal Arrival:** Orchestrator receives an external event.
    2.  **Dispatch to Compute:** Orchestrator dispatches a `WorkflowExecutionRequest` containing the signal payload and instance state into the in-memory execution channel.
    3.  **Processing:** The background `RunnerWorker` hosted service reads the request from the channel, routes the version, resolves the correct `WorkflowRunner`, and advances the state machine in a stateless RAM tick.
    4.  **Result Return:** The Runner returns a `WorkflowRunResult` (containing the updated Context and new wait DTOs) back to the session completion source.
    5.  **Persistence:** The `CoordinatorCommitWorker` commits the changes to the database in a single ACID transaction.
* **Cancellation & Compensation:** 
    - **Cancellation:** The Runner evaluates cancellation tokens to fast-forward state (skipping cancelled branches) in its execution index. The actual invocation of the cancel action delegate is handled asynchronously by the Orchestrator using the database outbox.
    - **Sagas & Compensation:** When a compensation wait is yielded, the Runner suspends execution and yields a `CompensationWaitDto`. The Orchestrator / Saga background worker executes the undo/rollback actions sequentially based on the database index in `CompensationWaits`.