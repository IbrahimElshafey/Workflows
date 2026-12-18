using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public class CommandWaitEntity : WorkflowWaitEntity
    {
        public string CommandWaitId { get; set; } = string.Empty;
    }
}
