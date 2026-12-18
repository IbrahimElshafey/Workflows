using System;
using ResumableFunctions.Abstraction.DTOs;

namespace ResumableFunctions.Abstraction.Persistence
{
    public interface IOutboxNotificationDispatcher
    {
        void NotifyCommandDispatched(CommandDispatchNotification notification);
        void NotifyCompensationRequired(Guid instanceId);
        void NotifyCancellationRequested(Guid instanceId, string token, string reason);
    }
}
