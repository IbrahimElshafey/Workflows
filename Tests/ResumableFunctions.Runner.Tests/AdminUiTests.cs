using System.Net;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Schema.Generation;
using ResumableFunctions.Authoring;
using ResumableFunctions.Authoring.Registration;
using ResumableFunctions.Hosting.InProcess;
using ResumableFunctions.Runner;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Abstraction.Persistence;
using ResumableFunctions.Admin.UI.Extensions;
using ResumableFunctions.Admin.UI.Models;
using ResumableFunctions.Admin.UI.Services;
using ResumableFunctions.Primitives;
using ResumableFunctions.Shared;
using ResumableFunctions.Storage.EntityFrameworkCore;
using Xunit;

namespace ResumableFunctions.Runner.Tests;

public class AdminUiTests
{
    [Fact]
    public async Task StandaloneUiRendersAtCustomPrefixWithoutEngineOrWrites()
    {
        var connectionString = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared";
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddResumableFunctionsAdminUI(connectionString, o => o.RoutePrefix = "/ops/jobs/");
        await using var app = builder.Build();
        app.UseRouting();
        app.UseResumableFunctionsAdminUI();
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
        await db.Database.EnsureCreatedAsync();
        db.WorkflowDefinitions.Add(new WorkflowDefinitionEntity { WorkflowName = "Review", Version = 2 });
        await db.SaveChangesAsync();
        await app.StartAsync();

        using var client = app.GetTestClient();
        Assert.Contains("/ops/jobs/Instances", await client.GetStringAsync("/ops/jobs"));
        Assert.Contains("No instances found", await client.GetStringAsync("/ops/jobs/Instances"));
        Assert.Contains("Enter a valid instance ID", await client.GetStringAsync("/ops/jobs/Instances?Filter.InstanceId=bad"));
        Assert.DoesNotContain("Start instance", await client.GetStringAsync("/ops/jobs/Definitions/Detail/Review/2"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/admin/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/ops/jobs/Actions/Start", null)).StatusCode);
        Assert.False(scope.ServiceProvider.GetRequiredService<IAdminCommandService>().CanRetryCompensation);
    }

    [Workflow("AdminReview", 1)]
    public sealed class Review : WorkflowContainer
    {
        public string Subject { get; set; } = "";

        public async IAsyncEnumerable<Wait> Run(ReviewState state)
        {
            await Task.CompletedTask;
            yield return WaitSignal<ReviewState>("AdminDecision", "Decision");
        }
    }

    public sealed class ReviewState
    {
        public string Subject { get; set; } = "";
    }

    [Fact]
    public async Task IdenticalStartsReturnCommittedIdAndSignalOnlyAdvancesSelectedRun()
    {
        var cs = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared";
        await using var connection = new SqliteConnection(cs);
        await connection.OpenAsync();
        using var host = Host.CreateDefaultBuilder().ConfigureServices(services =>
        {
            services.AddResumableFunctionsShared();
            services.AddResumableFunctionsRunner();
            services.AddSingleton<JSchemaGenerator, MockSchemaGenerator>();
            services.AddResumableFunctionsInProcessHost(cs);
            services.AddResumableFunctionsAdminUI();
        }).Build();
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ResumableFunctionsDbContext>();
        await db.Database.EnsureCreatedAsync();
        services.GetRequiredService<IWorkflowBuilder>().RegisterWorkflow<Review>("AdminReview", 2)
            .RegisterSignal<ReviewState>("AdminDecision");
        await host.StartAsync();
        try
        {
            var sync = await services.SyncWorkflowDefinitionsAsync();
            Assert.True(sync.Success, string.Join(", ", sync.Errors.Select(e => e.Message)));
            var commands = services.GetRequiredService<IAdminCommandService>();
            Task<Guid> Start(string subject) =>
                commands.StartInstanceAsync("AdminReview", 2, new JObject { ["Subject"] = subject });
            var first = await Start("first");
            var second = await Start("second");
            Assert.NotEqual(first, second);
            Assert.Equal(second, await Start("second"));
            await commands.DispatchSignalAsync(second, "AdminDecision", new JObject());
            var queries = services.GetRequiredService<IAdminQueryService>();
            Assert.Equal(WorkflowInstanceStatus.Running, (await queries.GetInstanceDetailAsync(first, true))!.Status);
            var completed = await queries.GetInstanceDetailAsync(second, true);
            Assert.Equal(2, completed!.WorkflowVersion);
            Assert.Equal(WorkflowInstanceStatus.Completed, completed.Status);
            Assert.Contains((await queries.GetExecutionTraceAsync(second))!.Entries, e => e.Type == "SignalReceived");
            Assert.Equal(2, (await queries.GetDashboardMetricsAsync()).TotalInstances);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("undo")]
    public async Task StopUpdatesWaitIndexesAndRetainsOnlyRequestedRollback(string? rollback)
    {
        var services = new ServiceCollection();
        services.AddResumableFunctionsShared();
        services.AddResumableFunctionsSqlite("Data Source=:memory:");
        services.AddResumableFunctionsAdminUI(o => o.EnableWriteActions = false);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var id = Guid.NewGuid();
        var template = Guid.NewGuid();
        db.WorkflowInstances.AddRange(new WorkflowInstance
        {
            Id = id, WorkflowType = "Review", WorkflowVersion = 2, Status = (int)WorkflowInstanceStatus.Running,
            Waits = [
                new SignalWaitDto { Id = "signal", WaitType = WaitType.SignalWait, SignalIdentifier = "Decision" },
                new CompensationWaitDto { Id = "comp", WaitType = WaitType.Compensation, Token = "undo" },
                new CompensationWaitDto { Id = "other", WaitType = WaitType.Compensation, Token = "other" }
            ]
        }, new WorkflowInstance { Id = template, WorkflowType = "Review", Status = (int)WorkflowInstanceStatus.Running });
        db.SignalWaits.AddRange(new SignalWaitEntity { Id = "signal", WorkflowInstanceId = id },
            new SignalWaitEntity { Id = "prototype", WorkflowInstanceId = template, IsFirstWait = true });
        db.CompensationWaits.Add(new CompensationWaitEntity { Id = "comp", Token = "undo", WorkflowInstanceId = id });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var queries = scope.ServiceProvider.GetRequiredService<IAdminQueryService>();
        var dashboard = await queries.GetDashboardMetricsAsync();
        Assert.Equal(1, dashboard.TotalInstances);
        Assert.Equal(1, dashboard.ActiveSignalWaits);
        var page = await queries.QueryInstancesAsync(new InstanceFilterViewModel
        {
            Version = 2, CreatedBefore = DateTime.UtcNow.Date, Page = int.MaxValue
        }, 8, 5);
        Assert.Equal(5, page.PagedResult.PageSize);
        Assert.Equal(id, Assert.Single(page.PagedResult.Items).Id);
        Assert.False(scope.ServiceProvider.GetRequiredService<IAdminCommandService>().CanRetryCompensation);

        var store = Assert.IsAssignableFrom<IWorkflowStopStore>(scope.ServiceProvider.GetRequiredService<IWorkflowStore>());
        Assert.False(await store.TryStopAsync(template, null));
        Assert.False(await store.TryStopAsync(id, "unknown"));
        Assert.True(await store.TryStopAsync(id, rollback));
        Assert.False(await store.TryStopAsync(id, rollback));
        db.ChangeTracker.Clear();
        var run = await db.WorkflowInstances.SingleAsync(i => i.Id == id);
        Assert.Equal(rollback == null ? WorkflowInstanceStatus.Canceled : WorkflowInstanceStatus.InError,
            (WorkflowInstanceStatus)run.Status);
        Assert.Equal(WaitStatus.Canceled, run.Waits[0].Status);
        Assert.Equal(rollback == null ? WaitStatus.Canceled : WaitStatus.Waiting, run.Waits[1].Status);
        Assert.Equal((int)run.Waits[1].Status, (await db.CompensationWaits.SingleAsync()).Status);
        Assert.Equal((int)WaitStatus.Canceled, (await db.SignalWaits.SingleAsync(w => w.WorkflowInstanceId == id)).Status);
        Assert.Single(run.CancellationHistory);
        Assert.Equal(WaitStatus.Canceled, run.Waits[2].Status);
        if (rollback != null)
        {
            run.Status = (int)WorkflowInstanceStatus.CompensationFailed;
            run.Waits[1].Status = WaitStatus.InError;
            await db.SaveChangesAsync();
            Assert.True(await ((IWorkflowStore)store).ResetCompensationAsync(id));
            db.ChangeTracker.Clear();
            var retried = await db.WorkflowInstances.SingleAsync(i => i.Id == id);
            Assert.Equal(WaitStatus.Waiting, retried.Waits[1].Status);
            Assert.Equal(WaitStatus.Canceled, retried.Waits[2].Status);
        }
    }
}
