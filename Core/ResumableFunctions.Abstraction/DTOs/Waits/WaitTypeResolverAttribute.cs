using System;
using ResumableFunctions.Primitives;

namespace ResumableFunctions.Abstraction.DTOs.Waits
{
    /// <summary>Maps persisted wait discriminators to types supplied by the DSL.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true)]
    internal abstract class WaitTypeResolverAttribute : Attribute
    {
        public abstract Type Resolve(WaitType waitType);
    }
}
