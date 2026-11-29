using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Workflows.Abstraction.Helpers;
using Workflows.Abstraction.Persistence;
using Workflows.Shared.Serialization;
using Workflows.Timers;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddWindowsService(options => options.ServiceName = "WorkflowsTimer");

var connectionString = builder.Configuration.GetConnectionString("Workflows");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:Workflows for the shared workflow database.");

switch (builder.Configuration["TimerService:DatabaseProvider"]?.Trim().ToUpperInvariant())
{
    case "SQLSERVER":
        builder.Services.AddWorkflowsSqlServer(connectionString);
        break;
    case "POSTGRES":
        builder.Services.AddWorkflowsPostgres(connectionString);
        break;
    case "SQLITE":
        builder.Services.AddWorkflowsSqlite(connectionString);
        break;
    default:
        throw new InvalidOperationException("Configure TimerService:DatabaseProvider as SqlServer, Postgres, or Sqlite.");
}

builder.Services.AddSingleton<IObjectSerializer, JsonObjectSerializer>();
builder.Services.AddHostedService(sp =>
    ActivatorUtilities.CreateInstance<Scheduler>(sp, TimerDispatchMode.Request));

using var host = builder.Build();
await host.RunAsync();
