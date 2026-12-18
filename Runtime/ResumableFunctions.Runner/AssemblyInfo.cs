using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("ResumableFunctions.Runner.Tests")]
[assembly: InternalsVisibleTo("ResumableFunctions.Storage.Tests")]
[assembly: InternalsVisibleTo("DynamicProxyGenAssembly2")] // Required for Moq to create proxies of internal interfaces
[assembly: InternalsVisibleTo("ResumableFunctions.Hosting.InProcess")]
[assembly: InternalsVisibleTo("ResumableFunctions.TestShell")]

