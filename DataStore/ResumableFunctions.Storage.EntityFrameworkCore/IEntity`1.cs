using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public interface IEntity<TId> : IEntity
    {
        TId Id { get; set; }
    }
}
