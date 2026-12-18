using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Abstraction.Runner;
using ResumableFunctions.Authoring;
using ResumableFunctions.Primitives;
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Abstraction.Helpers;

namespace ResumableFunctions.Runner.Tests.Infrastructure
{
    /// <summary>
    /// Helper class to build test scenarios for WorkflowRunner with real (non-mocked) dependencies
    /// </summary>
    public class WorkflowTestBuilder
    {
        private readonly InMemoryWorkflowRegistry _registry;
        private readonly InMemoryWorkflowRunnerClient _client;
        private readonly InMemoryCommandHandlerFactory _handlerFactory;
        private readonly TestServiceProvider _serviceProvider;
        private readonly TestObjectSerializer _objectSerializer;

        public InMemoryWorkflowRunnerClient Client => _client;

        public WorkflowTestBuilder()
        {
            _registry = new InMemoryWorkflowRegistry();
            _client = new InMemoryWorkflowRunnerClient();
            _handlerFactory = new InMemoryCommandHandlerFactory();
            _serviceProvider = new TestServiceProvider();
            _objectSerializer = new TestObjectSerializer();
        }

        public WorkflowTestBuilder RegisterWorkflow<TWorkflow>(string workflowType) where TWorkflow : WorkflowContainer
        {
            Type workflowTypeClass = typeof(TWorkflow);
            var attribute = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<WorkflowAttribute>(workflowTypeClass);
            var startMethodName = (attribute == null || string.IsNullOrEmpty(attribute.StartMethod)) ? "Run" : attribute.StartMethod;

            var methodInfo = workflowTypeClass.GetMethod(
                startMethodName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            Type stateType = typeof(object);
            if (attribute != null && attribute.StateType != null)
            {
                stateType = attribute.StateType;
            }
            else if (methodInfo != null && methodInfo.GetParameters().Length == 1)
            {
                stateType = methodInfo.GetParameters()[0].ParameterType;
            }

            // Extract the generated state machine type if available, otherwise fallback to workflow type itself for testing
            Type stateMachineType = workflowTypeClass;
            if (methodInfo != null)
            {
                var stateMachineAttribute = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>(methodInfo);
                if (stateMachineAttribute != null)
                {
                    stateMachineType = stateMachineAttribute.StateMachineType;
                }
                else
                {
                    var asyncIteratorAttribute = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Runtime.CompilerServices.AsyncIteratorStateMachineAttribute>(methodInfo);
                    if (asyncIteratorAttribute != null)
                    {
                        stateMachineType = asyncIteratorAttribute.StateMachineType;
                    }
                }
            }

            var version = attribute?.Version ?? 1;
            _registry.AddWorkflow(workflowType, version, (workflowTypeClass, stateMachineType, stateType, startMethodName));
            return this;
        }

        public WorkflowTestBuilder RegisterSignal<TSignal>(string signalIdentifier)
        {
            _registry.SignalTypes[signalIdentifier] = typeof(TSignal);
            return this;
        }

        public WorkflowTestBuilder SetupCommandHandler<TCommand, TResult>(
            string handlerKey,
            Func<TCommand, Task<TResult>> handler)
        {
            _handlerFactory.RegisterHandler(handlerKey, handler);
            _registry.CommandTypes[handlerKey] = (typeof(TCommand), typeof(TResult));
            return this;
        }

        public IWorkflowRunner Build(Action<IServiceCollection>? configure = null)
        {
            var services = new ServiceCollection();
            services.AddResumableFunctionsRunner();
            services.AddSingleton<IWorkflowRegistry>(_registry);
            services.AddSingleton<IWorkflowRunnerClient>(_client);
            services.AddSingleton<ICommandHandlerFactory>(_handlerFactory);
            services.AddSingleton<IObjectSerializer>(_objectSerializer);
            services.AddSingleton<IExpressionSerializer>(new TestExpressionSerializer());
            configure?.Invoke(services);
            var provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IWorkflowRunner>();
        }

        public WorkflowExecutionRequest CreateExecutionRequest<TWorkflow>(
            string triggeringWaitId,
            string workflowType,
            WorkflowStateObject? stateObject = null,
            SignalDto? signal = null,
            List<ResumableFunctions.Abstraction.DTOs.Waits.WaitInfrastructureDto>? waits = null)
            where TWorkflow : WorkflowContainer
        {
            if (stateObject != null)
            {
                stateObject.WorkflowType ??= workflowType;
            }
            return new WorkflowExecutionRequest
            {
                TriggeringWaitId = triggeringWaitId,
                Signal = signal,
                WorkflowState = new WorkflowStateDto
                {
                    WorkflowType = workflowType,
                    StateObject = stateObject ?? new WorkflowStateObject
                    {
                        WorkflowType = workflowType,
                        StateIndex = -1,
                        Instance = Activator.CreateInstance<TWorkflow>(),
                        Locals = new Dictionary<string, object>()
                    },
                    Waits = waits ?? new List<ResumableFunctions.Abstraction.DTOs.Waits.WaitInfrastructureDto>(),
                    Status = WorkflowInstanceStatus.Running
                }
            };
        }

        public ResumableFunctions.Abstraction.DTOs.Waits.SignalWaitDto CreateSignalWaitDto(
            string signalIdentifier,
            string waitName,
            string? waitId = null)
        {
            return new ResumableFunctions.Abstraction.DTOs.Waits.SignalWaitDto
            {
                Id = waitId ?? Guid.NewGuid().ToString(),
                SignalIdentifier = signalIdentifier,
                WaitName = waitName,
                Status = WaitStatus.Waiting,
                WaitType = WaitType.SignalWait,
                ChildWaits = new List<ResumableFunctions.Abstraction.DTOs.Waits.WaitInfrastructureDto>()
            };
        }

        public SignalDto CreateSignal(string signalIdentifier, object data)
        {
            return new SignalDto
            {
                SignalIdentifier = signalIdentifier,
                Data = data
            };
        }
    }
}
