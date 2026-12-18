using System;
using ResumableFunctions.Abstraction.Enums;

namespace ResumableFunctions.Abstraction.Helpers
{    /// <summary>
     /// Defines a pluggable mechanism for serializing and deserializing workflow data,
     /// supporting both clean data transfer and complex internal state hydration.
     /// </summary>
    public interface IObjectSerializer
    {
        /// <summary>
        /// Serializes an object based on the requested scope.
        /// </summary>
        /// <param name="obj">The object to serialize.</param>
        /// <param name="scope">The scope determining how strictly to serialize fields and types.</param>
        object Serialize(object obj, SerializationScope scope = SerializationScope.Standard);

        /// <summary>
        /// Serializes an object directly into a stream.
        /// </summary>
        void Serialize(object obj, System.IO.Stream stream, SerializationScope scope = SerializationScope.Standard);

        /// <summary>
        /// Deserializes a string back into an object of a specific type.
        /// </summary>
        T Deserialize<T>(object serializedObj, SerializationScope scope = SerializationScope.Standard);

        /// <summary>
        /// Deserializes a stream back into an object of a specific type.
        /// </summary>
        T Deserialize<T>(System.IO.Stream stream, SerializationScope scope = SerializationScope.Standard);

        /// <summary>
        /// Deserializes a string into a specific type determined at runtime.
        /// </summary>
        object Deserialize(object serializedObj, Type type, SerializationScope scope = SerializationScope.Standard);

        /// <summary>
        /// Deserializes a stream into a specific type determined at runtime.
        /// </summary>
        object Deserialize(System.IO.Stream stream, Type type, SerializationScope scope = SerializationScope.Standard);
    }
}
