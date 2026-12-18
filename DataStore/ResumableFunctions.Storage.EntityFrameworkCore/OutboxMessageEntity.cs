using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public class OutboxMessageEntity : ICommandDelivery
    {
        public Guid? LeaseOwner { get; set; }
        public DateTime? AvailableAt { get; set; }
        public int Attempts { get; set; }
        public string? LastError { get; set; }
        public int Id { get; set; }
        public Guid GlobalId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ProcessedAt { get; set; }
        public int Status { get; set; } // 0=Pending, 1=Sent, 2=Failed
        public string MessageType { get; set; } = string.Empty;
        public string Payload { get; set; } = string.Empty;
        public Guid WorkflowInstanceId { get; set; }
        public string CommandWaitId { get; set; } = string.Empty;
    }
}
