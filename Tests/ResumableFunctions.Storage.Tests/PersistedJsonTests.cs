using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.DTOs.Waits;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Authoring;
using ResumableFunctions.Shared.Serialization;
using ResumableFunctions.Storage.EntityFrameworkCore;
using Xunit;

namespace ResumableFunctions.Storage.Tests;

public class PersistedJsonTests
{
    private const SerializationScope Scope = SerializationScope.CompilerGeneratedStateMachine;
    private readonly JsonObjectSerializer _serializer = new();

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".json"));

    private static void AssertJson(string expected, object? actual) =>
        Assert.True(JToken.DeepEquals(JToken.Parse(expected), JToken.Parse(Assert.IsType<string>(actual))),
            $"Expected {expected} but wrote {actual}");

    [Fact]
    public void Waits_restore_nested_types_and_keep_discriminators()
    {
        var json = Fixture("waits");
        var waits = _serializer.Deserialize<List<WaitInfrastructureDto>>(json, Scope);
        var group = Assert.IsType<GroupWaitDto>(Assert.Single(waits));
        Assert.Equal(3, Assert.IsType<SignalWaitDto>(group.Child("accepted")).StateAfterWait);
        Assert.Contains("timeout", Assert.IsType<CommandWaitDto>(group.Child("notify")).CancelTokens);
        AssertJson(json, _serializer.Serialize(waits, Scope));
    }

    [Fact]
    public void State_preserves_unregistered_instances_and_nested_locals()
    {
        var json = Fixture("state");
        var state = _serializer.Deserialize<WorkflowStateObject>(json, Scope);
        Assert.Equal(-3, state.StateIndex);
        Assert.Equal(42, Assert.IsType<Dictionary<string, object>>(state.Instance)["Order"]);
        Assert.Equal(3, Assert.IsType<int>(state.Locals["attempt"]));
        Assert.Equal("Approve", Assert.IsType<WorkflowStateObject>(state.Locals["child"]).SubWorkflowMethod);

        var snapshot = new WorkflowStateObject
        {
            WorkflowType = "LegacyOrder",
            StateIndex = -3,
            Instance = new { Order = 42 },
            Locals =
            {
                ["state"] = new { Total = 12 },
                ["child"] = new WorkflowStateObject
                {
                    WorkflowType = "LegacyOrder", SubWorkflowMethod = "Approve", StateIndex = 2
                },
                ["attempt"] = 3
            }
        };
        AssertJson(json, _serializer.Serialize(snapshot, Scope));
    }

    [Fact]
    public void Authored_wait_restores_private_properties()
    {
        var json = Fixture("definition-wait");
        var wait = Assert.IsType<SignalWait<object>>(_serializer.Deserialize<Wait>(json, Scope));
        AssertJson(json, _serializer.Serialize(wait, Scope));
    }

    [Theory]
    [InlineData(nameof(WorkflowInstance.Waits), "waits")]
    [InlineData(nameof(WorkflowInstance.StateObject), "state")]
    public void Ef_columns_read_and_write_persisted_json(string property, string fixture)
    {
        using var context = new ResumableFunctionsDbContext(new DbContextOptionsBuilder<ResumableFunctionsDbContext>()
            .UseSqlite("Data Source=:memory:").Options);
        var converter = context.Model.FindEntityType(typeof(WorkflowInstance))!
            .FindProperty(property)!.GetValueConverter()!;
        var json = Fixture(fixture);
        var value = converter.ConvertFromProvider(json);
        AssertJson(json, converter.ConvertToProvider(value));
    }
}
