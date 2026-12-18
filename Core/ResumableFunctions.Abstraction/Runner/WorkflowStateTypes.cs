using System;

namespace ResumableFunctions.Abstraction.Runner
{
    internal sealed record WorkflowStateTypes
    {
        public WorkflowStateTypes(Type container, Type state)
        {
            Container = container;
            State = state;
        }

        public Type Container { get; }
        public Type State { get; }
    }

    // EF model converters can run without a runner or service provider.
    internal interface IWorkflowStateTypeResolver
    {
        WorkflowStateTypes? Resolve(string workflowName);
    }

    internal static class WorkflowStateTypeResolver
    {
        internal static IWorkflowStateTypeResolver? Current { get; set; }
    }
}
