using FastXml.Generation;

namespace FastXml;

/// <summary>Dispatches exclusively to explicitly registered serializers, including in Native AOT.</summary>
public static class FastStaticXmlSerializer
{
    /// <summary>Writes the value through the serializer registered for its declared type.</summary>
    /// <param name="stream">Caller-owned writable destination.</param>
    /// <param name="value">Root value.</param>
    /// <param name="options">Optional document formatting.</param>
    /// <exception cref="FastXmlSerializationException">The declared type is unregistered.</exception>
    public static void Serialize<T>(Stream stream, T value, FastXmlSerializerOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Resolve<T>().Serialize(stream, value, options);
    }

    /// <summary>Reads a document through the serializer registered for its declared type.</summary>
    /// <param name="stream">Caller-owned readable source.</param>
    /// <returns>The deserialized root value.</returns>
    /// <exception cref="FastXmlSerializationException">The declared type is unregistered.</exception>
    public static T Deserialize<T>(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Resolve<T>().Deserialize(stream);
    }

    /// <summary>Fails before accessing the stream if no matching registration exists.</summary>
    private static IFastXmlSerializer<T> Resolve<T>() =>
        FastXmlSerializerRegistry.TryGet<T>(out var serializer)
            ? serializer
            : throw new FastXmlSerializationException($"No serializer is registered for '{typeof(T)}'.");
}
