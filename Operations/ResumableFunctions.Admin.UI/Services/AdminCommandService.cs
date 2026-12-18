using Microsoft.Extensions.Options;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Orchestrator;
using ResumableFunctions.Abstraction.Persistence;

namespace ResumableFunctions.Admin.UI.Services
{
    public class AdminCommandService : IAdminCommandService
    {
        private readonly IOrchestrator? _orchestrator;
        private readonly IWorkflowStore? _store;

        public AdminCommandService(IOrchestrator? orchestrator = null, IWorkflowStore? store = null,
            IOptions<ResumableFunctionsAdminUIOptions>? options = null)
        {
            if (options?.Value.EnableWriteActions == false) return;
            _orchestrator = orchestrator;
            _store = store;
        }

        public bool CanDispatchSignal => _orchestrator is IInstanceSignalDispatcher;

        public bool CanExecuteActions => _orchestrator != null;

        public bool CanRetryCompensation => _store != null;

        public Task<Guid> StartInstanceAsync(string workflowName, int version, object? input, CancellationToken ct = default)
        {
            EnsureActionsEnabled();
            return _orchestrator!.StartWorkflowAsync(workflowName, version, input ?? new object());
        }

        public Task CancelInstanceAsync(Guid instanceId, string token, string? reason, CancellationToken ct = default)
        {
            EnsureActionsEnabled();
            return _orchestrator!.CancelWorkflowAsync(instanceId, token, reason ?? string.Empty);
        }

        public async Task DispatchSignalAsync(Guid instanceId, string signalIdentifier, object? payload, CancellationToken ct = default)
        {
            EnsureActionsEnabled();

            var signal = new SignalDto
            {
                Id = Guid.NewGuid(),
                SignalIdentifier = signalIdentifier,
                Data = Newtonsoft.Json.JsonConvert.SerializeObject(payload ?? new object()),
                ClientSentTime = DateTime.UtcNow,
                OrchestratorReceiveTime = DateTime.UtcNow
            };

            ct.ThrowIfCancellationRequested();
            if (_orchestrator is not IInstanceSignalDispatcher dispatcher ||
                !await dispatcher.TryDispatchAsync(instanceId, signal))
                throw new InvalidOperationException("The signal did not match this run.");
        }

        public bool CanStop => CanExecuteActions && _store is IWorkflowStopStore;

        public Task ForceCompensateAsync(Guid instanceId, string token, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(token);
            return StopAsync(instanceId, token, ct);
        }

        public Task TerminateInstanceAsync(Guid instanceId, CancellationToken ct = default) =>
            StopAsync(instanceId, null, ct);

        private async Task StopAsync(Guid instanceId, string? token, CancellationToken ct)
        {
            EnsureActionsEnabled();
            if (_store is not IWorkflowStopStore store || !await store.TryStopAsync(instanceId, token, ct))
                throw new InvalidOperationException("The run cannot be stopped in its current state.");
        }

        public async Task<bool> RetryCompensationAsync(Guid instanceId, CancellationToken ct = default)
        {
            if (_store == null)
            {
                throw new InvalidOperationException(
                    "Compensation retries are disabled because no IWorkflowStore is registered.");
            }

            // The store side is idempotent: only instances stuck in CompensationFailed are reset, and the
            // transition back to InError is what requeues compensation (sweeper and/or outbox notification).
            return await _store.ResetCompensationAsync(instanceId, ct);
        }

        private void EnsureActionsEnabled()
        {
            if (_orchestrator == null)
            {
                throw new InvalidOperationException(
                    "Write actions are disabled because no IOrchestrator is registered. " +
                    "Register the workflow engine or set EnableWriteActions=false.");
            }
        }
    }
}
