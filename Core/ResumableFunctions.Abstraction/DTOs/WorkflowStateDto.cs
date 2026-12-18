using System;
using System.Collections.Generic;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;

namespace ResumableFunctions.Abstraction.DTOs
{
    /// <summary>
    /// Represents the persistent state of a workflow instance.
    /// Contains serialized workflow data and the current wait tree.
    /// </summary>
    public class WorkflowStateDto
    {
        // Transient marker for the first-wait template. Never copy to a live instance.
        public bool IsRegistration { get; set; }
        /// <summary>
        /// Unique identifier for this workflow state.
        /// </summary>
        public Guid Id { get; internal set; }

        /// <summary>
        /// UTC timestamp when this workflow state was created.
        /// </summary>
        public DateTime Created { get; internal set; }

        /// <summary>
        /// Serialized instance that contains the resumable workflow instance data and all locals (closures,methods private data) needed for execustion.
        /// </summary>
        public WorkflowStateObject StateObject { get; internal set; }

        /// <summary>
        /// List of current wait nodes (infrastructure DTOs) representing what the workflow is waiting for.
        /// </summary>
        public List<WaitInfrastructureDto> Waits { get; internal set; } = new();

        /// <summary>
        /// Current status of the workflow instance.
        /// </summary>
        public WorkflowInstanceStatus Status { get; internal set; }

        /// <summary>
        /// History of cancellation events for this workflow instance.
        /// Used to determine which waits should be cancelled during evaluation.
        /// </summary>
        public List<CancellationHistoryEntry> CancellationHistory { get; internal set; } = new();

        public string WorkflowType { get; internal set; }
        public int WorkflowVersion { get; internal set; }
        public int WaitCounter { get; set; }

        /// <summary>
        /// Optional error message associated with the current status (for example a failed
        /// compensation attempt). Persisted to the denormalized <c>WorkflowInstance.ErrorMessage</c> column.
        /// </summary>
        public string? ErrorMessage { get; set; }
    }
}

