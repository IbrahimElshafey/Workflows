# ResumableFunctions.Common (ResumableFunctions.Shared)

A shared infrastructure implementation library (targeting `netstandard2.1`) for the **ResumableFunctions Engine**. The project file is `ResumableFunctions.Shared.csproj` and the public namespace is `ResumableFunctions.Shared` — not `ResumableFunctions.Common`.

---

## 🚀 Key Features

* **Expression Serialization:** uses `Nuqleon.Linq.Expressions.Bonsai.Serialization` to serialize/deserialize C# lambda match expressions across process boundaries.
* **JSON Serialization Helpers:** Provides `JsonElement` path helpers and registers the Newtonsoft.Json implementation of `IObjectSerializer` from [ResumableFunctions.Serialization](../ResumableFunctions.Serialization).
* **Dependency Injection Extensions:** `AddResumableFunctionsShared()` registers the serializers and the default transport factory used by hosts.

---

## 🛠️ Usage

Reference this project from runtime hosts or worker assemblies:

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResumableFunctions.Shared;   // note: namespace is ResumableFunctions.Shared

var services = new ServiceCollection();

// Register expression-tree serializers, JSON serializers and ITransportFactory
services.AddResumableFunctionsShared();
```

`AddResumableFunctionsShared()` is the base registration; `AddResumableFunctionsRunner()` (ResumableFunctions.Runner) and `AddResumableFunctionsInProcessHost(connectionString)` (ResumableFunctions.Hosting.InProcess) build on top of it.