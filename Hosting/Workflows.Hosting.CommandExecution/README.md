# Workflows.Hosting.CommandExecution

Use this project in a worker host that executes deferred workflow commands. Configure the transport to receive `CommandDispatchNotification` and send `CommandResultDto` back to the orchestrator. Register an `IObjectSerializer` and map the transport's command-dispatch endpoint on the worker host.

```csharp
using Workflows.Hosting.CommandExecution;

builder.Services.AddWorkflowsCommandExecution()
    .AddCommandExecutor<SendEmailCommand, SendEmailResult, SendEmailExecutor>("EmailService.Send");
```

Implement `ICommandExecutor<SendEmailCommand, SendEmailResult>` on `SendEmailExecutor`. The handler key must match the key registered in the workflow definition.
