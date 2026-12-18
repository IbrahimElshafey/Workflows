using Newtonsoft.Json.Schema.Generation;
using Workflows.Admin.UI.Extensions;
using Workflows.Authoring.Registration;
using Workflows.Hosting.InProcess;
using Workflows.Runner;
using Workflows.Shared;
using Workflows.Storage.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
var connectionString = builder.Configuration.GetConnectionString("Workflows")
    ?? "Data Source=workflows-admin-sample.db";

builder.Services.AddWorkflowsShared();
builder.Services.AddWorkflowsRunner();
builder.Services.AddSingleton<JSchemaGenerator>();
builder.Services.AddWorkflowsInProcessHost(connectionString);
builder.Services.AddWorkflowsAdminUI(options =>
    builder.Configuration.GetSection("Admin").Bind(options));
builder.Services.AddHostedService<SampleRegistration>();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    await services.GetRequiredService<WorkflowsDbContext>().Database.EnsureCreatedAsync();
    services.GetRequiredService<IWorkflowBuilder>()
        .RegisterWorkflow<ReviewWorkflow>()
        .RegisterSignal<Decision>("Decision");
}

app.UseRouting();
app.UseWorkflowsAdminUI();
app.MapGet("/", () => Results.LocalRedirect("~/" + (builder.Configuration["Admin:RoutePrefix"] ?? "admin").Trim('/')));
app.Run();

internal sealed class SampleRegistration(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var result = await scope.ServiceProvider.SyncWorkflowDefinitionsAsync();
        if (!result.Success)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Message)));
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
