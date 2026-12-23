using FastXml.Generation;

namespace FastXml;

/// <summary>Publishes a single runtime fallback per closed root without changing the static registry.</summary>
internal static class FastXmlSerializerCache
{
    /// <summary>Returns the completed graph or rethrows its cached generation failure.</summary>
    internal static IFastXmlSerializer<T> GetOrCreate<T>() => Entry<T>.Instance.Value;

    /// <summary>Counts factory executions independently of successful publication for contention tests.</summary>
    internal static int GenerationCount<T>() => Volatile.Read(ref Entry<T>.Attempts);

    // Generic storage shares the lifetime of T. No global dictionary roots collectible models.
    private static class Entry<T>
    {
        internal static int Attempts;
        internal static readonly Lazy<IFastXmlSerializer<T>> Instance = new(static () =>
        {
            Interlocked.Increment(ref Attempts);
            return FastXmlRuntimeGenerator.Generate<T>();
        }, LazyThreadSafetyMode.ExecutionAndPublication);
    }
}
