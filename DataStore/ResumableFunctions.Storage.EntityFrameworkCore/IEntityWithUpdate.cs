using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public interface IEntityWithUpdate
    {
        DateTime? Modified { get; set; }
        string ConcurrencyToken { get; set; }
    }
}
