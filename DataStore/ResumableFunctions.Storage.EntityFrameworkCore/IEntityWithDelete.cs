using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public interface IEntityWithDelete
    {
        bool IsDeleted { get; set; }
    }
}
