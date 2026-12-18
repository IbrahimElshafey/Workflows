using System;
using System.Collections.Generic;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Enums;
using ResumableFunctions.Authoring.Registration;
using ResumableFunctions.Shared.Serialization;
using Xunit;

namespace ResumableFunctions.Runner.Tests
{
    public class JsonObjectSerializerTests
    {
        public class TestTarget
        {
            public int Number { get; set; }
            public string? Text { get; set; }
            public List<string>? Items { get; set; }
            public int[]? Array { get; set; }
            public bool Flag { get; set; }
        }

        [Fact]
        public void StateSerializer_ResolvesRegisteredTypesAfterSerializerCreation()
        {
            var serializer = new JsonObjectSerializer();
            const string name = "SerializerFixtureWorkflow";
            WorkflowDefinitionRegistry.AddOrUpdate(name, 2, (typeof(TestTarget), typeof(object), typeof(TestTarget), "Run"));
            WorkflowDefinitionRegistry.AddOrUpdate(name, 1, (typeof(object), typeof(object), typeof(object), "Run"));

            var state = serializer.Deserialize<WorkflowStateObject>("""
                {"WorkflowType":"SerializerFixtureWorkflow","Instance":{"Number":7},"Locals":{"state":{"Number":42}}}
                """, SerializationScope.CompilerGeneratedStateMachine);

            Assert.Equal(7, Assert.IsType<TestTarget>(state.Instance).Number);
            Assert.Equal(42, Assert.IsType<TestTarget>(state.Locals["state"]).Number);
        }

        [Fact]
        public void Serializer_SkipsDefaultValuesAndEmptyCollections()
        {
            var serializer = new JsonObjectSerializer();
            var target = new TestTarget
            {
                Number = 0, // default int
                Text = null, // default string
                Items = new List<string>(), // empty collection
                Array = System.Array.Empty<int>(), // empty array
                Flag = false // default bool
            };

            var serialized = serializer.Serialize(target);
            var json = serialized.ToString();

            // None of these properties should be in the serialized JSON
            Assert.DoesNotContain("\"Number\"", json);
            Assert.DoesNotContain("\"Text\"", json);
            Assert.DoesNotContain("\"Items\"", json);
            Assert.DoesNotContain("\"Array\"", json);
            Assert.DoesNotContain("\"Flag\"", json);
        }

        [Fact]
        public void Serializer_IncludesNonDefaultValuesAndNonEmptyCollections()
        {
            var serializer = new JsonObjectSerializer();
            var target = new TestTarget
            {
                Number = 42,
                Text = "hello",
                Items = new List<string> { "item" },
                Array = new int[] { 1, 2, 3 },
                Flag = true
            };

            var serialized = serializer.Serialize(target);
            var json = serialized.ToString();

            // All of these properties should be in the serialized JSON
            Assert.Contains("\"Number\"", json);
            Assert.Contains("\"Text\"", json);
            Assert.Contains("\"Items\"", json);
            Assert.Contains("\"Array\"", json);
            Assert.Contains("\"Flag\"", json);
        }
    }
}
