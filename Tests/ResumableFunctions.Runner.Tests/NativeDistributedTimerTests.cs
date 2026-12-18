using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Abstraction.Helpers;
using ResumableFunctions.Abstraction.Orchestrator;
using ResumableFunctions.Abstraction.Persistence;
using ResumableFunctions.Orchestrator;
using ResumableFunctions.Runner.Tests.Infrastructure;
using ResumableFunctions.Storage.EntityFrameworkCore;
using ResumableFunctions.Timers;
using Xunit;

namespace ResumableFunctions.Runner.Tests
{
    public class NativeDistributedTimerTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _connectionString = $"Data Source=Timers_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        private readonly DbContextOptions<ResumableFunctionsDbContext> _options;

        public NativeDistributedTimerTests()
        {
            _connection = new SqliteConnection(_connectionString);
            _connection.Open();

            _options = new DbContextOptionsBuilder<ResumableFunctionsDbContext>()
                .UseSqlite(_connectionString)
                .Options;

            using var context = new ResumableFunctionsDbContext(_options);
            context.Database.EnsureCreated();
        }

        public void Dispose()
        {
            _connection.Dispose();
        }

        [Fact]
        public async Task ClaimDueTimersAsync_ShouldClaimWaitingTimersAtomically()
        {
            // Arrange
            using var context = new ResumableFunctionsDbContext(_options);
            var serializer = new TestObjectSerializer();
            var store = new WorkflowStore(context, serializer);

            var instanceId = Guid.NewGuid();
            context.WorkflowInstances.Add(new WorkflowInstance
            {
                Id = instanceId,
                WorkflowType = "TestWorkflow",
                WorkflowVersion = 1,
                Status = (int)WorkflowInstanceStatus.Running,
                Created = DateTime.UtcNow
            });

            var timer1Id = Guid.NewGuid().ToString();
            var timer2Id = Guid.NewGuid().ToString();

            context.TimeWaits.Add(new TimeWaitEntity
            {
                Id = timer1Id,
                WorkflowInstanceId = instanceId,
                UniqueMatchId = "Timer_1",
                ExecutionTime = DateTime.UtcNow.AddMinutes(-10),
                Status = (int)WaitStatus.Waiting
            });

            context.TimeWaits.Add(new TimeWaitEntity
            {
                Id = timer2Id,
                WorkflowInstanceId = instanceId,
                UniqueMatchId = "Timer_2",
                ExecutionTime = DateTime.UtcNow.AddMinutes(10), // Future (Not Due)
                Status = (int)WaitStatus.Waiting
            });

            await context.SaveChangesAsync();

            var dueTimer = await context.TimeWaits.AsNoTracking().SingleAsync(w => w.Id == timer1Id);
            (await store.GetNextTimerDispatchTimeAsync()).Should().Be(dueTimer.ExecutionTime);

            // Act - Node A claims due timers
            var claimedNodeA = await store.ClaimDueTimersAsync(10, "Node_A");

            // Assert
            claimedNodeA.Should().HaveCount(1);
            claimedNodeA[0].Id.Should().Be(timer1Id);

            await store.RecoverStaleTimersAsync(TimeSpan.FromMinutes(5));

            // Act - Node B attempts to claim due timers concurrently
            var claimedNodeB = await store.ClaimDueTimersAsync(10, "Node_B");

            // Assert - Node B receives 0 timers because Node A already claimed timer1
            claimedNodeB.Should().BeEmpty();

            var timer = await context.TimeWaits.AsNoTracking().SingleAsync(w => w.Id == timer1Id);
            timer.Status.Should().Be((int)WaitStatus.Waiting);
            timer.DispatchLeaseExpiresAt.Should().BeAfter(DateTime.UtcNow);
            (await store.GetNextTimerDispatchTimeAsync()).Should().Be(timer.DispatchLeaseExpiresAt);

            // Simulate expiry without waiting for the lease duration.
            await context.TimeWaits.Where(w => w.Id == timer1Id).ExecuteUpdateAsync(setters =>
                setters.SetProperty(w => w.DispatchLeaseExpiresAt, (DateTime?)DateTime.UtcNow.AddSeconds(-1)));
            (await store.ClaimDueTimersAsync(10, "Node_B")).Should().ContainSingle(w => w.Id == timer1Id);
        }

        [Fact]
        public async Task RecoverStaleTimersAsync_ShouldResetStaleMatchedTimersToWaiting()
        {
            // Arrange
            using var context = new ResumableFunctionsDbContext(_options);
            var serializer = new TestObjectSerializer();
            var store = new WorkflowStore(context, serializer);

            var instanceId = Guid.NewGuid();
            context.WorkflowInstances.Add(new WorkflowInstance
            {
                Id = instanceId,
                WorkflowType = "StaleWorkflow",
                WorkflowVersion = 1,
                Status = (int)WorkflowInstanceStatus.Running,
                Created = DateTime.UtcNow
            });

            var timerId = Guid.NewGuid().ToString();
            context.TimeWaits.Add(new TimeWaitEntity
            {
                Id = timerId,
                WorkflowInstanceId = instanceId,
                UniqueMatchId = "StaleTimer",
                ExecutionTime = DateTime.UtcNow.AddMinutes(-10), // Matched 10 mins ago
                Status = (int)WaitStatus.Matched
            });

            await context.SaveChangesAsync();

            // Act - Recover stale timers older than 5 minutes
            await store.RecoverStaleTimersAsync(TimeSpan.FromMinutes(5));

            // Assert
            var recoveredTimer = await context.TimeWaits.AsNoTracking().SingleAsync(w => w.Id == timerId);
            recoveredTimer.Should().NotBeNull();
            recoveredTimer!.Status.Should().Be((int)WaitStatus.Waiting);
        }

        [Fact]
        public async Task ClusteredScheduler_MultiNodeConcurrentExecution_ZeroDuplicates()
        {
            // Arrange
            using var setupContext = new ResumableFunctionsDbContext(_options);
            var instanceId = Guid.NewGuid();
            setupContext.WorkflowInstances.Add(new WorkflowInstance
            {
                Id = instanceId,
                WorkflowType = "MultiNodeWorkflow",
                WorkflowVersion = 1,
                Status = (int)WorkflowInstanceStatus.Running,
                Created = DateTime.UtcNow
            });

            int totalTimers = 20;
            var expectedTimerIds = new HashSet<string>();
            for (int i = 0; i < totalTimers; i++)
            {
                var signalId = Guid.NewGuid().ToString();
                expectedTimerIds.Add(signalId);
                setupContext.TimeWaits.Add(new TimeWaitEntity
                {
                    Id = $"2/{i}/{instanceId}",
                    WorkflowInstanceId = instanceId,
                    UniqueMatchId = signalId,
                    ExecutionTime = DateTime.UtcNow.AddMilliseconds(-50), // All due immediately
                    Status = (int)WaitStatus.Waiting
                });
            }
            await setupContext.SaveChangesAsync();

            var processedSignals = new List<string>();
            var lockObj = new object();

            var mockOrchestrator = new TestMockOrchestrator(signal =>
            {
                lock (lockObj)
                {
                    processedSignals.Add(signal.Id.ToString());
                }
                return Task.CompletedTask;
            });

            // Service providers for Node A and Node B
            var servicesA = new ServiceCollection();
            servicesA.AddDbContext<ResumableFunctionsDbContext>(o => o.UseSqlite(_connectionString));
            servicesA.AddSingleton<IObjectSerializer, TestObjectSerializer>();
            servicesA.AddScoped<IWorkflowStore, WorkflowStore>();
            servicesA.AddSingleton<IOrchestrator>(mockOrchestrator);
            servicesA.AddSingleton<ITimerSignalDispatcher>(mockOrchestrator);
            var spA = servicesA.BuildServiceProvider();

            var servicesB = new ServiceCollection();
            servicesB.AddDbContext<ResumableFunctionsDbContext>(o => o.UseSqlite(_connectionString));
            servicesB.AddSingleton<IObjectSerializer, TestObjectSerializer>();
            servicesB.AddScoped<IWorkflowStore, WorkflowStore>();
            servicesB.AddSingleton<IOrchestrator>(mockOrchestrator);
            servicesB.AddSingleton<ITimerSignalDispatcher>(mockOrchestrator);
            var spB = servicesB.BuildServiceProvider();

            var schedulerA = new Scheduler(spA);
            var schedulerB = new Scheduler(spB);

            // Act - Start both scheduler nodes concurrently
            await schedulerA.StartAsync(CancellationToken.None);
            await schedulerB.StartAsync(CancellationToken.None);

            // Wait for both nodes to poll and process all timers
            await Task.Delay(1000);

            await schedulerA.StopAsync(CancellationToken.None);
            await schedulerB.StopAsync(CancellationToken.None);

            // Assert
            lock (lockObj)
            {
                processedSignals.Should().BeEquivalentTo(expectedTimerIds);
            }
        }

        private class TestMockOrchestrator : IOrchestrator, ITimerSignalDispatcher
        {
            private readonly Func<SignalDto, Task> _handler;

            public TestMockOrchestrator(Func<SignalDto, Task> handler)
            {
                _handler = handler;
            }

            public Task ProcessSignalAsync(SignalDto signalDto) => _handler(signalDto);
            public Task DispatchAsync(SignalDto signal) => _handler(signal);
            public Task ProcessCommandResultAsync(CommandResultDto commandResultDto) => Task.CompletedTask;
            public Task<Guid> StartWorkflowAsync(string workflowName, int version, object input) => Task.FromResult(Guid.NewGuid());
            public Task CancelWorkflowAsync(Guid instanceId, string token, string reason = "") => Task.CompletedTask;
        }
    }
}
