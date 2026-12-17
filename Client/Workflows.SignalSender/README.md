# Workflows.SignalSender

Inject `IWorkflowSignalSender` to send named signals to workflows. Use the signal identifier and payload type declared by the workflow.

## In-process

`AddWorkflowsInProcessHost(...)` registers the sender automatically. For a custom host with an existing `IOrchestrator` registration, call `AddWorkflowSignalSender()`. The scoped sender calls that orchestrator directly.

```csharp
using Workflows.SignalSender;

// In a service that receives IWorkflowSignalSender through DI
await signalSender.SendSignalAsync("Payments.Completed", new { PaymentId = paymentId }, cancellationToken);
```

## IPC

For a separate process, call `AddWorkflowIpcSignalSender()` and configure a `SignalDto` route to the remote orchestrator. For example, with the existing HTTP transport:

```csharp
using Workflows.Abstraction.DTOs;
using Workflows.Client.WebApi;
using Workflows.Communication.Abstraction;
using Workflows.Shared;
using Workflows.SignalSender;

var routing = new TransportRoutingBuilder();
routing.ForMessage<SignalDto>()
    .Use<HttpWorkflowMessageTransport, HttpWorkflowMessageSubscriber>(
        "https://orchestrator.example.com/api/workflows/signal");

builder.Services.AddWorkflowsShared();
builder.Services.AddWorkflowsHttpTransport();
builder.Services.AddSingleton(routing);
builder.Services.AddWorkflowIpcSignalSender();
```

The remote host must map the orchestrator signal endpoint. For gRPC, use `AddWorkflowsGrpcTransport()` and route `SignalDto` through `GrpcWorkflowMessageTransport` and `GrpcWorkflowMessageSubscriber` to the orchestrator's base address.

Validate and authorize incoming events before forwarding them. The cancellation token is checked before dispatch begins.
