using FastXml.AotSmoke;

[assembly: FastXml.FastXmlSerializable(typeof(Link))]

namespace FastXml.AotSmoke;

/// <summary>Recursive root used to verify native reference tracking.</summary>
public sealed class Link
{
    /// <summary>Gets or sets the next link, or null at the end of the chain.</summary>
    public Link? Next { get; set; }
}
