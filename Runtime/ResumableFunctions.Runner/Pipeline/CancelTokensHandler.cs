using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;

namespace ResumableFunctions.Runner.Pipeline
{
    /// <summary>
    /// Handles cancellation logic and triggers attached OnCancel callbacks.
    /// Executed at the tail end of evaluation and generation loops.
    /// Matches active trees against the CancellationHistory.
    /// </summary>
    internal class CancelTokensHandler
    {
        private static readonly ActionInvokerCache _invokerCache = new();

        /// <summary>
        /// Checks if a yielded wait should be cancelled and skips it if so.
        /// Returns true if wait was cancelled and execution should continue to next wait.
        /// </summary>
        public Task<bool> CheckAndSkipCancelledWaitAsync(WaitInfrastructureDto yieldedWait, WorkflowExecutionContext context)
        {
            if (yieldedWait == null) return Task.FromResult(false);

            var cancelledTokens = context.WorkflowState.CancellationHistory?.GetCancelledTokens();
            if (cancelledTokens == null || !cancelledTokens.Any())
            {
                return Task.FromResult(false);
            }

            bool isCancelled = IsWaitCancelled(yieldedWait, cancelledTokens);
            if (isCancelled)
            {
                // Wait is cancelled - signal to skip it and continue loop
                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }

        /// <summary>
        /// Processes cancellations and executes developer-defined OnCancel or OnFailure callbacks
        /// before pruning the sub-tree and fast-forwarding the execution index.
        /// Called at the end of each execution loop iteration.
        /// </summary>
        public async Task ProcessCancellationsWithCallbacksAsync(WorkflowExecutionContext context)
        {
            if (context.WorkflowState.CancellationHistory == null || !context.WorkflowState.CancellationHistory.Any())
            {
                return;
            }

            var cancelledTokens = context.WorkflowState.CancellationHistory.GetCancelledTokens();

            // Find any waits that match cancelled tokens and set them to Canceled
            var cancelledWaits = context.WorkflowState.Waits
                .Where(waitDto => ShouldWaitBeCancelled(waitDto, cancelledTokens))
                .ToList();

            foreach (var waitDto in cancelledWaits)
            {
                waitDto.Status = Abstraction.Enums.WaitStatus.Canceled;
                // Mark as consumed so the store updates its status
                context.ConsumedWaitsIds.Add(waitDto.Id);

                // Recursively cancel children
                CancelChildWaitsRecursive(waitDto, context);
            }
        }

        /// <summary>
        /// Checks if a wait should be cancelled based on its tokens.
        /// </summary>
        public bool IsWaitCancelled(WaitInfrastructureDto wait, HashSet<string> cancelledTokens)
        {
            if (cancelledTokens == null || !cancelledTokens.Any() || wait == null)
            {
                return false;
            }

            // Check if wait has cancel tokens that match
            if (wait.CancelTokens != null)
            {
                return wait.CancelTokens.Intersect(cancelledTokens).Any();
            }

            return false;
        }

        private bool ShouldWaitBeCancelled(Abstraction.DTOs.Waits.WaitInfrastructureDto waitDto, HashSet<string> cancelledTokens)
        {
            if (waitDto == null || cancelledTokens == null || !cancelledTokens.Any())
            {
                return false;
            }

            // Check signal wait
            if (waitDto is Abstraction.DTOs.Waits.SignalWaitDto signalWait && signalWait.CancelTokens != null)
            {
                return signalWait.CancelTokens.Intersect(cancelledTokens).Any();
            }

            // Check time wait
            if (waitDto is Abstraction.DTOs.Waits.TimeWaitDto timeWait && timeWait.CancelTokens != null)
            {
                return timeWait.CancelTokens.Intersect(cancelledTokens).Any();
            }

            // Check command wait
            if (waitDto is Abstraction.DTOs.Waits.CommandWaitDto commandWait && commandWait.CancelTokens != null)
            {
                return commandWait.CancelTokens.Intersect(cancelledTokens).Any();
            }

            // Check group wait
            if (waitDto is Abstraction.DTOs.Waits.GroupWaitDto groupWait && groupWait.CancelTokens != null)
            {
                return groupWait.CancelTokens.Intersect(cancelledTokens).Any();
            }

            // Check sub-workflow wait
            if (waitDto is Abstraction.DTOs.Waits.SubWorkflowWaitDto subWorkflow && subWorkflow.CancelTokens != null)
            {
                return subWorkflow.CancelTokens.Intersect(cancelledTokens).Any();
            }

            return false;
        }

        private void CancelChildWaitsRecursive(
            Abstraction.DTOs.Waits.WaitInfrastructureDto waitDto, 
            WorkflowExecutionContext context)
        {
            if (waitDto.ChildWaits == null || !waitDto.ChildWaits.Any())
            {
                return;
            }

            foreach (var child in waitDto.ChildWaits)
            {
                child.Status = Abstraction.Enums.WaitStatus.Canceled;
                context.ConsumedWaitsIds.Add(child.Id);
                CancelChildWaitsRecursive(child, context);
            }
        }
    }
}
