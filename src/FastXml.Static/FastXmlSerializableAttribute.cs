namespace FastXml;

/// <summary>Marks a root type for future build-time serializer generation.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class FastXmlSerializableAttribute : Attribute
{
    /// <summary>Declares a model in the consuming assembly.</summary>
    /// <param name="type">Closed root type.</param>
    /// <exception cref="ArgumentNullException">The type is null.</exception>
    public FastXmlSerializableAttribute(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        Type = type;
    }

    /// <summary>Gets the declared root type.</summary>
    public Type Type { get; }
}
