using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Hosting.InProcess;
using Xunit;

namespace ResumableFunctions.ProviderIsolation.Tests
{
    public class PostgresConsumerIsolationTests
    {
        private const string PostgresConnectionString =
            "Host=localhost;Database=workflows;Username=postgres;Password=postgres";

        [Fact]
        public void AddResumableFunctionsInProcessHost_AcceptsPostgresStoreRegistration()
        {
            var services = new ServiceCollection();

            services.AddResumableFunctionsInProcessHost(
                PostgresConnectionString,
                static (s, cs) => s.AddResumableFunctionsPostgres(cs));

            Assert.Contains(
                services,
                d => d.ServiceType.FullName == "ResumableFunctions.Storage.EntityFrameworkCore.ResumableFunctionsDbContext");
        }

        [Fact]
        public void AddResumableFunctionsInProcessHost_AcceptsConfiguredStoreDelegate()
        {
            var services = new ServiceCollection();

            services.AddResumableFunctionsInProcessHost(s => s.AddResumableFunctionsPostgres(PostgresConnectionString));

            Assert.Contains(
                services,
                d => d.ServiceType.FullName == "ResumableFunctions.Storage.EntityFrameworkCore.ResumableFunctionsDbContext");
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
