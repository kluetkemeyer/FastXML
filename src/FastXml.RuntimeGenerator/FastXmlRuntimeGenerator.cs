namespace FastXml.Generation;

/// <summary>Defines the runtime generation boundary for the dynamic facade.</summary>
internal static class FastXmlRuntimeGenerator
{
    /// <summary>Fails explicitly until runtime mapping and emission are implemented.</summary>
    internal static IFastXmlSerializer<T> Generate<T>() =>
        throw new NotImplementedException("Runtime XML serializer generation is not implemented.");
}
