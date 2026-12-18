using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Workflows.Hosting.InProcess;
using Xunit;

namespace Workflows.ProviderIsolation.Tests
{
    public class PostgresConsumerIsolationTests
    {
        private const string PostgresConnectionString =
            "Host=localhost;Database=workflows;Username=postgres;Password=postgres";

        [Fact]
        public void AddWorkflowsInProcessHost_AcceptsPostgresStoreRegistration()
        {
            var services = new ServiceCollection();

            services.AddWorkflowsInProcessHost(
                PostgresConnectionString,
                static (s, cs) => s.AddWorkflowsPostgres(cs));

            Assert.Contains(
                services,
                d => d.ServiceType.FullName == "Workflows.Storage.EntityFrameworkCore.WorkflowsDbContext");
        }

        [Fact]
        public void AddWorkflowsInProcessHost_AcceptsConfiguredStoreDelegate()
        {
            var services = new ServiceCollection();

            services.AddWorkflowsInProcessHost(s => s.AddWorkflowsPostgres(PostgresConnectionString));

            Assert.Contains(
                services,
                d => d.ServiceType.FullName == "Workflows.Storage.EntityFrameworkCore.WorkflowsDbContext");
        }

        [Fact]
        public void InProcessHost_Assembly_DoesNotReferenceSqlite()
        {
            var references = typeof(InProcessHost).Assembly.GetReferencedAssemblies();

            Assert.DoesNotContain(
                references,
                r => r.Name != null && r.Name.Contains("sqlite", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void BuildOutput_DoesNotContainSqliteArtifacts()
        {
            var sqliteArtifacts = Directory.GetFiles(AppContext.BaseDirectory)
                .Select(Path.GetFileName)
                .Where(name => name != null && name.Contains("sqlite", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            Assert.Empty(sqliteArtifacts);
        }
    }
}
