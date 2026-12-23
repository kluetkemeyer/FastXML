using System.Diagnostics.CodeAnalysis;
using FastXml.Generation;

namespace FastXml;

/// <summary>Prefers explicit registrations and delegates missing types to the runtime generator stub.</summary>
public static class FastDynamicXmlSerializer
{
    /// <summary>Writes one document using the declared root type.</summary>
    /// <param name="stream">Caller-owned writable destination.</param>
    /// <param name="value">Root value.</param>
    /// <param name="options">Optional document formatting.</param>
    /// <exception cref="NotImplementedException">Runtime generation for unregistered types is pending.</exception>
    [RequiresDynamicCode("Unregistered models require runtime code generation.")]
    [RequiresUnreferencedCode("Runtime generation inspects model members.")]
    public static void Serialize<T>(Stream stream, T value, FastXmlSerializerOptions options = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        Resolve<T>().Serialize(stream, value, options);
    }

    /// <summary>Reads one document using the declared root type.</summary>
    /// <param name="stream">Caller-owned readable source.</param>
    /// <returns>The deserialized root value.</returns>
    /// <exception cref="NotImplementedException">Runtime generation for unregistered types is pending.</exception>
    [RequiresDynamicCode("Unregistered models require runtime code generation.")]
    [RequiresUnreferencedCode("Runtime generation inspects model members.")]
    public static T Deserialize<T>(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Resolve<T>().Deserialize(stream);
    }

    /// <summary>Checks explicit registrations before entering the dynamic path.</summary>
    private static IFastXmlSerializer<T> Resolve<T>() =>
        FastXmlSerializerRegistry.TryGet<T>(out var serializer)
            ? serializer
            : FastXmlSerializerCache.GetOrCreate<T>();
}
