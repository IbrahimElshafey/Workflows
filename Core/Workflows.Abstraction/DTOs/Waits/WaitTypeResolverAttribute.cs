using System;
using Workflows.Primitives;

namespace Workflows.Abstraction.DTOs.Waits
{
    /// <summary>Maps persisted wait discriminators to types supplied by the DSL.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true)]
    internal abstract class WaitTypeResolverAttribute : Attribute
    {
        public abstract Type Resolve(WaitType waitType);
    }
}
