# ResumableFunctions.Serialization

The JSON implementation of `IObjectSerializer` depends on `ResumableFunctions.Abstraction` and Newtonsoft.Json. It keeps the `ResumableFunctions.Shared.Serialization` namespace. Hosts can register it with `AddResumableFunctionsShared()` from `ResumableFunctions.Shared`.

EF column conversions and the state serializer both use `JsonObjectSerializer.CreateStateSettings()`. The authoring registry supplies container and state types when workflows are registered. Storage processes without registrations can read instances and state as untyped data. The authored wait base class declares how wait discriminators map to concrete types.

[Persisted JSON fixtures](../../Tests/ResumableFunctions.Storage.Tests/Fixtures) were captured with the previous serializer. The tests check reads and compare writes structurally, including reference identifiers, enum names, and omitted defaults. Keep the original fixtures when adding new formats.
