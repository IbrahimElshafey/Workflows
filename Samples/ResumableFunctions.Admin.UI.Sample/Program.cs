using Newtonsoft.Json.Schema.Generation;
using ResumableFunctions.Admin.UI.Extensions;
using ResumableFunctions.Authoring.Registration;
using ResumableFunctions.Hosting.InProcess;
using ResumableFunctions.Runner;
using ResumableFunctions.Shared;
using ResumableFunctions.Storage.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
var connectionString = builder.Configuration.GetConnectionString("Workflows")
    ?? "Data Source=workflows-admin-sample.db";

builder.Services.AddResumableFunctionsShared();
builder.Services.AddResumableFunctionsRunner();
builder.Services.AddSingleton<JSchemaGenerator>();
builder.Services.AddResumableFunctionsInProcessHost(connectionString);
builder.Services.AddResumableFunctionsAdminUI(options =>
    builder.Configuration.GetSection("Admin").Bind(options));
builder.Services.AddHostedService<SampleRegistration>();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    await services.GetRequiredService<ResumableFunctionsDbContext>().Database.EnsureCreatedAsync();
    services.GetRequiredService<IWorkflowBuilder>()
        .RegisterWorkflow<ReviewWorkflow>()
        .RegisterSignal<Decision>("Decision");
}

app.UseRouting();
app.UseResumableFunctionsAdminUI();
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
