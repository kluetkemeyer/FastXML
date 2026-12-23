using System.Diagnostics.CodeAnalysis;

namespace FastXml.Generation;

/// <summary>Stores one explicitly registered serializer per closed model type.</summary>
public static class FastXmlSerializerRegistry
{
    /// <summary>Publishes a stateless serializer for the lifetime of its model type.</summary>
    /// <param name="serializer">Instance shared across calls and threads.</param>
    /// <exception cref="ArgumentNullException">The serializer is null.</exception>
    /// <exception cref="FastXmlSerializationException">The model already has a registration.</exception>
    public static void Register<T>(IFastXmlSerializer<T> serializer)
    {
        ArgumentNullException.ThrowIfNull(serializer);
        if (Interlocked.CompareExchange(ref Registration<T>.Instance, serializer, null) is not null)
        {
            throw new FastXmlSerializationException($"A serializer for '{typeof(T)}' is already registered.");
        }
    }

    /// <summary>Looks up the declared type without scanning assemblies or creating serializers.</summary>
    internal static bool TryGet<T>([NotNullWhen(true)] out IFastXmlSerializer<T>? serializer)
    {
        serializer = Volatile.Read(ref Registration<T>.Instance);
        return serializer is not null;
    }

    // The runtime provides one slot per closed type, including in a native executable.
    private static class Registration<T>
    {
        internal static IFastXmlSerializer<T>? Instance;
    }
}
