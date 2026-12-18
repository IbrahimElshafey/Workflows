using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System;

namespace ResumableFunctions.Storage.EntityFrameworkCore
{
    public class DateTimeUtcConverter : ValueConverter<DateTime, DateTime>
    {
        public DateTimeUtcConverter() : base(
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
        {
        }
    }
}
