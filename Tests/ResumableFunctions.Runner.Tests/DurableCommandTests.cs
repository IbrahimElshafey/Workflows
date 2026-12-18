using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Persistence;
using ResumableFunctions.Abstraction.Runner;
using ResumableFunctions.Authoring;
using ResumableFunctions.Hosting.InProcess;
using ResumableFunctions.Primitives;
using ResumableFunctions.Runner.Tests.TestData;
using ResumableFunctions.Shared;
using ResumableFunctions.Storage.EntityFrameworkCore;
using Xunit;

namespace ResumableFunctions.Runner.Tests;

[Workflow("DurableInventory", 1)]
public sealed class DurableInventoryWorkflow : WorkflowContainer
{
    public string Receipt { get; set; } = "";

    public async IAsyncEnumerable<Wait> Run(ClientIntegrationWorkflowState state = null!)
    {
        yield return ExecuteImmediate<ReserveInventoryCommand, ReserveInventoryResult>(
                "reserve", new ReserveInventoryCommand { ProductId = "SKU" })
            .WithRetries(2, TimeSpan.Zero)
            .OnResult(result => Receipt = result.ReservationId)
            .OnFailure(async error =>
            {
                await Task.Yield();
                Receipt = error.Message;
            });

        yield return WaitSignal<string>("Finished", "Receipt-" + Receipt);
        await Task.CompletedTask;
    }
}

[Workflow("CorrelatedCommand", 1)]
public sealed class CorrelatedCommandWorkflow : WorkflowContainer
{
    public async IAsyncEnumerable<Wait> Run(ClientIntegrationWorkflowState state = null!)
    {
        yield return ExecuteDeferred<TestCommand, TestResult>("test-handler", new TestCommand { Message = "hello" })
            .MatchIf((input, result) => result.Response == input.Message);
        yield return WaitSignal<string>("Finished", "Finish signal");
        await Task.CompletedTask;
    }
}

public class DurableCommandTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImmediateRetriesWithSameCommittedIdAndResumesOnce(bool exhaust)
    {
        var cs = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared";
        await using var connection = new SqliteConnection(cs);
        await connection.OpenAsync();
        var calls = new List<string>();
        using var host = new HostBuilder().ConfigureServices(services =>
        {
            services.AddResumableFunctionsShared();
            services.AddResumableFunctionsRunner();
            services.AddSingleton<Newtonsoft.Json.Schema.Generation.JSchemaGenerator, MockSchemaGenerator>();
            services.AddResumableFunctionsInProcessHost(cs);
            services.AddSyncCommand<ReserveInventoryCommand, ReserveInventoryResult>("reserve", (sp, input) =>
            {
                var ctx = sp.GetRequiredService<IWorkflowCommandContext>();
                var db = sp.GetRequiredService<ResumableFunctionsDbContext>();
                var row = db.OutboxMessages.Single(x => x.CommandWaitId == ctx.CommandId);
                Assert.Equal(row.WorkflowInstanceId, ctx.WorkflowInstanceId);
                Assert.NotNull(row.LeaseOwner);
                calls.Add(ctx.CommandId);
                if (calls.Count == 1) throw new InvalidOperationException("transient");
                if (exhaust) throw new InvalidOperationException("exhausted");
                return new ReserveInventoryResult { ReservationId = input.ProductId + "-receipt" };
            });
        }).Build();
        await using var scope = host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ResumableFunctionsDbContext>();
        await db.Database.EnsureCreatedAsync();
        var builder = (WorkflowBuilder)sp.GetRequiredService<IWorkflowRegistry>();
        builder.RegisterCommand<ReserveInventoryCommand, ReserveInventoryResult>("reserve", default);
        builder.RegisterWorkflow<DurableInventoryWorkflow>("DurableInventory", 1);
        await host.StartAsync().WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            var started = await sp.GetRequiredService<IWorkflowRunner>()
                .StartWorkflow("DurableInventory", 1, new object()).WaitAsync(TimeSpan.FromSeconds(10));
            await UntilAsync(() => db.CommandResults.AnyAsync(x => x.Status != 0));
            var row = await db.OutboxMessages.AsNoTracking().SingleAsync();
            Assert.True(row.Status == (exhaust ? 2 : 1), row.LastError);
            var inbox = await db.CommandResults.SingleAsync();
            Assert.True(inbox.Status == 1, inbox.LastError);
            var state = await sp.GetRequiredService<IWorkflowStore>().GetInstanceStateAsync(started.Id);
            var receipt = exhaust ? "exhausted" : "SKU-receipt";
            Assert.Contains(state.Waits, w => w.WaitName == "Receipt-" + receipt);
            Assert.Equal(exhaust ? 2 : 1, row.Attempts);
            Assert.Equal(new[] { row.CommandWaitId, row.CommandWaitId }, calls);
            Assert.Contains(receipt, inbox.ResultJson);
            await sp.GetRequiredService<CommandResultInboxWriter>().WriteAsync(row.CommandWaitId, "duplicate", true);
            Assert.Equal(1, await db.CommandResults.CountAsync());
        }
        finally { await host.StopAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
    }

    private sealed class Dispatcher : IDispatcher<TestCommand>
    {
        public readonly TaskCompletionSource<string> Dispatched = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ValueTask DispatchAsync(TestCommand input, string commandId, Guid instanceId, CancellationToken token)
        {
            Assert.Equal("hello", input.Message);
            Assert.NotEqual(Guid.Empty, instanceId);
            Dispatched.SetResult(commandId);
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task RegistrationDoesNotDispatchAndLiveDeferredWaitRequiresMatchingCallback()
    {
        var cs = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared";
        await using var connection = new SqliteConnection(cs);
        await connection.OpenAsync();
        var dispatcher = new Dispatcher();
        using var host = new HostBuilder().ConfigureServices(services =>
        {
            services.AddResumableFunctionsShared();
            services.AddResumableFunctionsRunner();
            services.AddSingleton<Newtonsoft.Json.Schema.Generation.JSchemaGenerator, MockSchemaGenerator>();
            services.AddResumableFunctionsInProcessHost(cs);
            services.AddKeyedSingleton<IDispatcher<TestCommand>>("test-handler", dispatcher);
        }).Build();
        await using var scope = host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ResumableFunctionsDbContext>();
        await db.Database.EnsureCreatedAsync();
        var builder = (WorkflowBuilder)sp.GetRequiredService<IWorkflowRegistry>();
        builder.RegisterCommand<TestCommand, TestResult>("test-handler", default);
        builder.RegisterWorkflow<CorrelatedCommandWorkflow>("CorrelatedCommand", 1);
        await host.StartAsync();
        try
        {
            var runner = sp.GetRequiredService<IWorkflowRunner>();
            await runner.StartRegistrationAsync("CorrelatedCommand", 1).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.False(await db.OutboxMessages.AnyAsync());
            var live = await runner.StartWorkflow("CorrelatedCommand", 1, new object())
                .WaitAsync(TimeSpan.FromSeconds(10));
            var id = await dispatcher.Dispatched.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await UntilAsync(() => db.OutboxMessages.AnyAsync(x => x.Status == 1));
            Assert.False(await db.CommandResults.AnyAsync());
            var writer = sp.GetRequiredService<CommandResultInboxWriter>();
            await writer.WriteAsync(id, new TestResult { Response = "wrong" }, true);
            await UntilAsync(async () => !await db.CommandResults.AnyAsync());
            await writer.WriteAsync(id, new TestResult { Response = "hello" }, true);
            await UntilAsync(() => db.CommandResults.AnyAsync(x => x.Status == 1));
            var state = await sp.GetRequiredService<IWorkflowStore>().GetInstanceStateAsync(live.Id);
            Assert.Contains(state.Waits, w => w.WaitName == "Finish signal");
        }
        finally { await host.StopAsync().WaitAsync(TimeSpan.FromSeconds(5)); }
    }

    [Fact]
    public async Task CompetingWorkersRecoverExpiredLeaseAndIgnoreStaleNotifications()
    {
        var cs = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared";
        await using var connection = new SqliteConnection(cs);
        await connection.OpenAsync();
        var calls = 0;
        var services = new ServiceCollection();
        services.AddDbContext<ResumableFunctionsDbContext>(o => o.UseSqlite(cs));
        services.AddSyncCommand<int, int>("double", (_, input) =>
        {
            Interlocked.Increment(ref calls);
            return input * 2;
        });
        await using var first = services.BuildServiceProvider();
        await using var second = services.BuildServiceProvider();
        await using var scope = first.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
        await db.Database.EnsureCreatedAsync();
        var command = new CommandDispatchNotification
        {
            CommandWaitId = "expired", HandlerKey = "double", CommandData = "3",
            ExecutionMode = CommandExecutionMode.Immediate
        };
        db.OutboxMessages.Add(new OutboxMessageEntity
        {
            GlobalId = Guid.NewGuid(), CommandWaitId = command.CommandWaitId,
            Payload = JsonConvert.SerializeObject(command), LeaseOwner = Guid.NewGuid(),
            AvailableAt = DateTime.UtcNow.AddMinutes(-1)
        });
        db.OutboxMessages.Add(new OutboxMessageEntity
        {
            GlobalId = Guid.NewGuid(), CommandWaitId = "missing",
            Payload = JsonConvert.SerializeObject(new CommandDispatchNotification
            {
                CommandWaitId = "missing", HandlerKey = "missing", ExecutionMode = CommandExecutionMode.Deferred
            })
        });
        await db.SaveChangesAsync();
        var channel = new BackgroundWorkerChannel();
        using var a = new CommandExecutorWorker(channel, first);
        using var b = new CommandExecutorWorker(new BackgroundWorkerChannel(), second);
        await Task.WhenAll(a.StartAsync(default), b.StartAsync(default));
        try
        {
            await UntilAsync(() => db.OutboxMessages.AllAsync(x => x.Status != 0));
            await channel.CommandWriter.WriteAsync(command);
            await UntilAsync(() => Task.FromResult(!channel.CommandReader.TryPeek(out _)));
        }
        finally { await Task.WhenAll(a.StopAsync(default), b.StopAsync(default)); }
        Assert.Equal(1, calls);
        Assert.Equal("6", (await db.CommandResults.SingleAsync()).ResultJson);
        var failed = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.CommandWaitId == "missing");
        Assert.Equal(2, failed.Status);
        Assert.NotNull(failed.LastError);
    }

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!await condition()) await Task.Delay(50, timeout.Token);
    }
}
