# ResumableFunctions command execution and scaling

The EF Core in-process host saves every command before execution. **Immediate** means the local handler returns the result. **Deferred** means the dispatcher hands off the request and the workflow waits for a callback. Both modes suspend the workflow. A handler can run again after a crash, so use the command wait ID as an idempotency key.

## 1. From workflow code to a result

| Choice | Immediate | Deferred |
| --- | --- | --- |
| Workflow API | `ExecuteImmediate<TInput,TResult>` | `ExecuteDeferred<TInput,TResult>` |
| Typical DI registration | `AddSyncCommand` with a handler or delegate | `AddStandardAsyncCommand` or a configured message route |
| Successful dispatch | The executor saves the result and acknowledges the outbox in one transaction | The dispatcher returns successfully. A callback must still deliver the result |
| Example | Reserve inventory in a local service | Request a shipment and wait for the carrier |

Register the command type and result type with `RegisterCommand` under the same key as the handler. Start the hosted workers before calling definition sync. The registration run creates a first-wait template. The built-in runner suppresses command publication for this run. The [SQLite sample](../../Samples/InProcessSqliteSample/Program.cs) shows the startup order.

```mermaid
sequenceDiagram
    participant R as Runner
    participant C as Coordinator
    participant D as Database
    participant W as Command worker
    participant A as Application
    R->>C: Yield a command wait
    C->>D: Commit state, waits and outbox row together
    C--)W: Wake worker after commit
    W->>D: Claim a due row using a unique lease owner
    alt Immediate
        W->>A: Call local handler
        A-->>W: Return result
        W->>D: Commit inbox result and outbox acknowledgment
    else Deferred
        W->>A: Dispatch with command wait ID
        W->>D: Acknowledge dispatch
        A->>C: Callback with same ID
        C->>D: Insert result in default inbox
    end
    C->>D: Claim result and load workflow
    C->>R: Resume matching active wait
    R->>C: Return updated state
    C->>D: Commit workflow changes, then acknowledge inbox
```

[WorkflowStore](../../DataStore/ResumableFunctions.Storage.EntityFrameworkCore/WorkflowStore.cs) collects waiting commands recursively. [CommandExecutorWorker](../../Runtime/ResumableFunctions.Hosting.InProcess/CommandExecutorWorker.cs) reads the committed payload even when a channel notification wakes it. A one-second sweep recovers lost notifications. [CommandInvoker](../../Runtime/ResumableFunctions.Hosting.InProcess/CommandInvoker.cs) selects the handler or dispatcher in a fresh service scope. Immediate handlers can inject `IWorkflowCommandContext` and forward `CommandId` to the service performing the effect.

A deferred dispatcher receives `commandId` and `workflowInstanceId`. Return the command ID unchanged in `CommandResultDto.CommandWaitId` through `IOrchestrator.ProcessCommandResultAsync`. [InboxPollerWorker](../../Runtime/ResumableFunctions.Hosting.InProcess/InboxPollerWorker.cs) polls every 500 ms. An identical duplicate is harmless. A different callback arriving while one is pending must retry. A rejected match releases the ID for a later callback. A processed result wins over later replies. Leave `InboxOptions.BypassInbox` disabled for durable callbacks.

### Retries and recovery

- `.WithRetries(3, TimeSpan.FromSeconds(5))` allows three attempts in total with five seconds between failures. The default is one attempt. An unspecified backoff defaults to one second. Inbox processing allows five attempts one second apart.
- Both tables use status 0 for pending or leased, 1 for acknowledged and 2 for exhausted. `Attempts` counts recorded failures. `LastError` records the latest error. A missing route fails dispatch. A successful handoff with no callback leaves the workflow waiting. Applications need a timeout policy for that case.
- On exhaustion an explicit `.OnFailure(...)` receives a reconstructed exception through the inbox. The workflow can continue after the callback. Without that callback the request stays failed and the wait requires operator intervention. Check the external outcome before replaying any command. Preserve the original wait ID.
- A crash after an external effect and before acknowledgment can repeat that effect. Store the ID and outcome alongside the effect when possible. For an external API, use its idempotency mechanism. A database lease alone cannot provide exactly-once effects.

## 2. Multiple application units

A unit is one process, container or pod. When two units share a database they may read the same due row. [CommandDelivery](../../Runtime/ResumableFunctions.Hosting.InProcess/CommandDelivery.cs) uses a conditional database update. Only the winner executes. A lease lasts 60 seconds and renews every 20 seconds. A stopped worker leaves a reclaimable row. A replaced owner cannot acknowledge the new owner's work. Synchronize host clocks.

With separate databases each unit has independent workflows, command IDs and inboxes. Route callbacks to the database that owns the wait. Two independent stores cannot coordinate execution of the same business request.

**Beta recommendation** — run one active workflow host per database until independent-process crash tests pass. Multiple hosts need compatible workflow versions, handler registrations and routes. Workflow advancement and inbox acknowledgment are separate commits. Replaying a result checks for a still-waiting command. Test cache coherence and concurrency across hosts before scaling the entire runtime.

### Upgrade an existing database

Stop all older workers first. Back up the store and reconcile duplicate outbox wait IDs. For SQL Server also check for IDs exceeding 450 characters. Apply exactly one upgrade for the existing schema, using [SQLite](../../DataStore/CommandDelivery.Sqlite.sql), [PostgreSQL](../../DataStore/CommandDelivery.Postgres.sql) or [SQL Server](../../DataStore/CommandDelivery.SqlServer.sql). Fresh EF databases already include these columns and indexes. `EnsureCreated` does not upgrade existing tables.

Old outbox payloads without a mode default to Deferred. Review pending legacy immediate commands before restarting workers. Older workers ignore leases, so avoid mixed-version deployments during this upgrade.

## 3. Proposed path to distributed execution

### Move command execution out of process

Use the existing [command execution host](../../Runtime/ResumableFunctions.Hosting.CommandExecution/README.md) as a starting point. Put a durable transport between the outbox publisher and executors. Include the command ID, instance ID, handler key, schema version and payload in the message. Acknowledge publication only after the transport accepts durable responsibility. Persist the executor outcome and outgoing reply together where possible. On redelivery, return the stored outcome without repeating the effect.

This stage can scale slow business operations while runners remain local. It requires no change to the workflow author's command syntax.

### Move runners across the network

Persist a work item with a stable step ID, expected workflow version and workflow definition version before calling a remote runner. Send the input and state snapshot. The runner returns a proposed state change and command waits. It must be safe to replay that computation, including any user code executed before a yield.

| Network event | Coordinator action |
| --- | --- |
| Runner disappears before replying | Reassign the same step. No proposed command has been authorized. |
| Two runners return the same step | Accept one response using a conditional version update and a unique step ID. Commit the accepted step, state, waits and outbox together. |
| Commit succeeds but acknowledgement is lost | Return the recorded outcome on retry. Discard newly generated waits from a replay of an accepted step. |
| Late response arrives after cancellation or a newer step | Reject the stale response before writing any commands. |

A remote runner introduces uncertainty about which step response was accepted. An external executor introduces uncertainty about whether a business effect occurred. The coordinator's step record resolves the first question. The executor and downstream system must resolve the second.

## 4. Release tests for the proposed design

Run these against a real shared database with independent host processes. Use a test carrier that records every request and separately counts shipments by idempotency key.

| Injected condition | Required observation |
| --- | --- |
| Roll back the workflow save | No dispatch and no visible outbox entry. |
| Kill the host after commit but before notification | A replacement picks up the pending request. |
| Pause the channel reader while two sweepers race, then release it | One valid claim and no dispatch from the late notification. |
| Stop the executor after the carrier accepts a shipment | Recovery reuses the same key, produces one shipment and returns the result. |
| Let a lease expire while the first worker is still running | The old token cannot finalize the new claim. The provider deduplicates overlapping calls. |
| Deliver the same reply concurrently to two hosts | One committed workflow transition and one set of subsequent commands. |
| Deploy a replica missing the handler or deliver a malformed payload | The request remains recoverable with a visible error. No false Sent status. |
| Drop a remote runner acknowledgement and replay the step | One accepted step and one outbox entry per logical command. |

[DurableCommandTests](../../Tests/ResumableFunctions.Runner.Tests/DurableCommandTests.cs) exercises local retries, failure callbacks, deferred matching, registration, duplicate results, stale notifications and lease recovery with two SQLite service providers. The independent-process crash scenarios above remain release checks.
