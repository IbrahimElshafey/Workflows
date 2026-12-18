using System;
using System.Threading;
using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Abstraction.Persistence;
using ResumableFunctions.Abstraction.Runner;
using ResumableFunctions.Timers;

namespace ResumableFunctions.Orchestrator
{
    public class WorkflowRunnerClient : IWorkflowRunnerClient
    {
        private readonly IWorkflowStore _workflowStore;
        private readonly TimerScheduleWakeup? _timerWakeup;

        public WorkflowRunnerClient(IWorkflowStore workflowStore, TimerScheduleWakeup? timerWakeup = null)
        {
            _workflowStore = workflowStore ?? throw new ArgumentNullException(nameof(workflowStore));
            _timerWakeup = timerWakeup;
        }

        public async Task<AsyncResult> SendWorkflowRunResultAsync(
            AsyncResult runResult,
            WorkflowExecutionResponse result,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(result);
            // SaveContextSyncAsync marks new waits as persisted, so inspect them before saving.
            var wakeScheduler = _timerWakeup != null && HasNewTimer(result.UpdatedState.Waits);

            var requestedId = result.UpdatedState.Id;
            // Persist timer waits and cancellations with the workflow state.
            await _workflowStore.SaveContextSyncAsync(
                result.UpdatedState,
                result.ConsumedWaitsIds,
                result.TriggeringSignalId);

            if (wakeScheduler)
                _timerWakeup!.Notify();

            // The store can coalesce an identical start onto an existing instance.
            return requestedId == result.UpdatedState.Id
                ? runResult
                : new AsyncResult(result.UpdatedState.Id, runResult.Data, runResult.Status, runResult.Message, runResult.SentDate);
        }

        private static bool HasNewTimer(IEnumerable<WaitInfrastructureDto>? waits)
        {
            return waits?.Any(wait => (wait is TimeWaitDto && !wait.IsPersisted && wait.Status == WaitStatus.Waiting) ||
                                       HasNewTimer(wait.ChildWaits)) == true;
        }
    }
}
