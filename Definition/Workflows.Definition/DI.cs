using Microsoft.Extensions.DependencyInjection;
using System;
using Workflows.Authoring.Registration;

namespace Workflows.Authoring
{
    public static class DI
    {
        public static IServiceCollection RegisterWorkflows(this IServiceCollection services, Action<IWorkflowBuilder> register)
        {
            throw new NotImplementedException();
        }
    }
}
