using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Storage.EntityFrameworkCore;
using Xunit;

using ResumableFunctions.Runner.Tests.Infrastructure;

namespace ResumableFunctions.Storage.Tests
{
    public class ConcurrencyAndSoftDeleteTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<ResumableFunctionsDbContext> _options;
        private readonly WorkflowAuditingInterceptor _interceptor;

        public ConcurrencyAndSoftDeleteTests()
        {
            // Use SQLite in-memory database with shared cache for the duration of the test run
            _connection = new SqliteConnection($"Data Source=InMemory_{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
            _connection.Open();

            _interceptor = new WorkflowAuditingInterceptor();

            _options = new DbContextOptionsBuilder<ResumableFunctionsDbContext>()
                .UseSqlite(_connection)
                .AddInterceptors(_interceptor)
                .Options;

            // Initialize database schema
            using var context = new ResumableFunctionsDbContext(_options);
            context.Database.EnsureCreated();
        }

        public void Dispose()
        {
            _connection.Close();
            _connection.Dispose();
        }

        [Fact]
        public async Task ConcurrencyToken_ShouldThrowDbUpdateConcurrencyException_OnConflict()
        {
            var instanceId = Guid.NewGuid();

            // 1. Arrange: Insert a workflow instance
            using (var context = new ResumableFunctionsDbContext(_options))
            {
                var instance = new WorkflowInstance
                {
                    Id = instanceId,
                    Status = 1, // Running
                    WorkflowType = "TestWorkflow",
                    Created = DateTime.UtcNow,
                    StateObject = new WorkflowStateObject { WorkflowType = "TestWorkflow", StateIndex = 0 }
                };
                context.WorkflowInstances.Add(instance);
                await context.SaveChangesAsync();
            }

            // 2. Act: Fetch in two different contexts simulating two independent Runner nodes
            using var contextScope1 = new ResumableFunctionsDbContext(_options);
            using var contextScope2 = new ResumableFunctionsDbContext(_options);

            var instance1 = await contextScope1.WorkflowInstances.FindAsync(instanceId);
            var instance2 = await contextScope2.WorkflowInstances.FindAsync(instanceId);

            instance1.Should().NotBeNull();
            instance2.Should().NotBeNull();
            instance1!.ConcurrencyToken.Should().Be(instance2!.ConcurrencyToken);

            // Modify and save first instance (advancing token in database)
            instance1.Status = 2; // Completed
            await contextScope1.SaveChangesAsync();

            // Modify second instance (using stale token) and try to save
            instance2.Status = 3; // Cancelled
            
            // 3. Assert: Throws DbUpdateConcurrencyException
            Func<Task> saveAction = () => contextScope2.SaveChangesAsync();
            await saveAction.Should().ThrowAsync<DbUpdateConcurrencyException>();
        }

        [Fact]
        public async Task HardDelete_ShouldRemoveRowFromDatabase_AndPruneDirectly()
        {
            var instanceId = Guid.NewGuid();
            var waitId = Guid.NewGuid().ToString();

            // 1. Arrange: Save a workflow instance and an active wait record
            using (var context = new ResumableFunctionsDbContext(_options))
            {
                var instance = new WorkflowInstance
                {
                    Id = instanceId,
                    Status = 1,
                    WorkflowType = "TestWorkflow",
                    Created = DateTime.UtcNow
                };
                context.WorkflowInstances.Add(instance);

                var wait = new SignalWaitEntity
                {
                    Id = waitId,
                    WorkflowInstanceId = instanceId,
                    Status = 1, // Waiting
                    SignalPath = "some/signal/path",
                    Created = DateTime.UtcNow
                };
                context.SignalWaits.Add(wait);
                await context.SaveChangesAsync();
            }

            // 2. Act: Delete the wait record
            using (var context = new ResumableFunctionsDbContext(_options))
            {
                var wait = await context.SignalWaits.FindAsync(waitId);
                wait.Should().NotBeNull();
                
                context.SignalWaits.Remove(wait!);
                await context.SaveChangesAsync();
            }

            // 3. Assert: Verify the wait record is completely removed from the database (hard delete)
            using (var context = new ResumableFunctionsDbContext(_options))
            {
                var activeWait = await context.SignalWaits.FindAsync(waitId);
                activeWait.Should().BeNull();

                var activeWaitsList = await context.SignalWaits
                    .Where(w => w.WorkflowInstanceId == instanceId)
                    .ToListAsync();
                activeWaitsList.Should().BeEmpty();

                // No soft-delete filters in TPC — the row is physically gone
                var deletedWait = await context.SignalWaits
                    .FirstOrDefaultAsync(w => w.Id == waitId);

                deletedWait.Should().BeNull();
            }
        }
    }

}
