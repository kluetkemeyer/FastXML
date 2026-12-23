namespace FastXml.Generation;

/// <summary>Processes one declared model type. Registered instances must support concurrent calls.</summary>
/// <typeparam name="T">Declared root type.</typeparam>
public interface IFastXmlSerializer<T>
{
    /// <summary>Writes one document and leaves the caller's stream open.</summary>
    /// <param name="stream">Writable destination borrowed for this call.</param>
    /// <param name="value">Root value.</param>
    /// <param name="options">Output formatting.</param>
    public void Serialize(Stream stream, T value, FastXmlSerializerOptions options);

    /// <summary>Reads one document and leaves the caller's stream open.</summary>
    /// <param name="stream">Readable input borrowed for this call.</param>
    /// <returns>The root value.</returns>
    public T Deserialize(Stream stream);
}
