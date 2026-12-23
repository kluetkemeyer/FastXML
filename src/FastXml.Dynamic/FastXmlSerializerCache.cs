using FastXml.Generation;

namespace FastXml;

/// <summary>Boundary for future runtime serializer caching.</summary>
internal static class FastXmlSerializerCache
{
    /// <summary>Forwards the miss to the generator stub until a cacheable implementation exists.</summary>
    internal static IFastXmlSerializer<T> GetOrCreate<T>() => FastXmlRuntimeGenerator.Generate<T>();
}
