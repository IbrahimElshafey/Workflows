using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public interface IEntity
    {
        DateTime Created { get; set; }
    }
}
