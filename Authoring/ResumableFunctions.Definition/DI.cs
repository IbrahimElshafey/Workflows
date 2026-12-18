using Microsoft.Extensions.DependencyInjection;
using System;
using ResumableFunctions.Authoring.Registration;

namespace ResumableFunctions.Authoring
{
    public static class DI
    {
        public static IServiceCollection RegisterWorkflows(this IServiceCollection services, Action<IWorkflowBuilder> register)
        {
            throw new NotImplementedException();
        }
    }
}
