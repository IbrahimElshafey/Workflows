using System;
using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Orchestrator;

namespace ResumableFunctions.Hosting.InProcess
{
    public class InboxOrchestrator : IOrchestrator, IInstanceSignalDispatcher
    {
        private readonly ResumableFunctions.Orchestrator.Orchestrator _inner;
        private readonly CommandResultInboxWriter _inboxWriter;
        private readonly InboxOptions _options;

        public InboxOrchestrator(
            ResumableFunctions.Orchestrator.Orchestrator inner, 
            CommandResultInboxWriter inboxWriter,
            InboxOptions options)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _inboxWriter = inboxWriter ?? throw new ArgumentNullException(nameof(inboxWriter));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public Task ProcessCommandResultAsync(CommandResultDto commandResultDto)
        {
            if (commandResultDto == null) throw new ArgumentNullException(nameof(commandResultDto));
            if (_options.BypassInbox)
            {
                return _inner.ProcessCommandResultAsync(commandResultDto);
            }
            return _inboxWriter.WriteAsync(commandResultDto.CommandWaitId, commandResultDto.Result, true);
        }

        public Task<bool> TryDispatchAsync(Guid instanceId, SignalDto signal) =>
            _inner.TryDispatchAsync(instanceId, signal);

        public Task ProcessSignalAsync(SignalDto signalDto)
        {
            return _inner.ProcessSignalAsync(signalDto);
        }

        public Task<Guid> StartWorkflowAsync(string workflowName, int version, object input)
        {
            return _inner.StartWorkflowAsync(workflowName, version, input);
        }

        public Task CancelWorkflowAsync(Guid instanceId, string token, string reason = "")
        {
            return _inner.CancelWorkflowAsync(instanceId, token, reason);
        }
    }
}
