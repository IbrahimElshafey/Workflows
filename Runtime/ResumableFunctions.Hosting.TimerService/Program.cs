using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ResumableFunctions.Abstraction.Helpers;
using ResumableFunctions.Abstraction.Persistence;
using ResumableFunctions.Shared.Serialization;
using ResumableFunctions.Timers;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddWindowsService(options => options.ServiceName = "ResumableFunctionsTimer");

var connectionString = builder.Configuration.GetConnectionString("Workflows");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:ResumableFunctions for the shared workflow database.");

switch (builder.Configuration["TimerService:DatabaseProvider"]?.Trim().ToUpperInvariant())
{
    case "SQLSERVER":
        builder.Services.AddResumableFunctionsSqlServer(connectionString);
        break;
    case "POSTGRES":
        builder.Services.AddResumableFunctionsPostgres(connectionString);
        break;
    case "SQLITE":
        builder.Services.AddResumableFunctionsSqlite(connectionString);
        break;
    default:
        throw new InvalidOperationException("Configure TimerService:DatabaseProvider as SqlServer, Postgres, or Sqlite.");
}

builder.Services.AddSingleton<IObjectSerializer, JsonObjectSerializer>();
builder.Services.AddHostedService(sp =>
    ActivatorUtilities.CreateInstance<Scheduler>(sp, TimerDispatchMode.Request));

using var host = builder.Build();
await host.RunAsync();
