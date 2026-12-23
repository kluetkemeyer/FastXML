namespace FastXml.Generation;

/// <summary>Compiles the complete graph for one unregistered root.</summary>
internal static class FastXmlRuntimeGenerator
{
    /// <summary>Reports invalid CLR metadata before either operation can touch a stream.</summary>
    internal static IFastXmlSerializer<T> Generate<T>()
    {
        try
        {
            return (IFastXmlSerializer<T>)new RuntimeMappingReader().Build(typeof(T))[0];
        }
        catch (Exception error) when (error is ArgumentException or TypeLoadException or System.Reflection.CustomAttributeFormatException)
        {
            throw new FastXmlSerializationException($"Invalid XML model metadata for '{typeof(T).Name}'.", error);
        }
    }
}
