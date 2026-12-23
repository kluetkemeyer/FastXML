using System.Xml.Serialization;
using FastXml.AotSmoke;

[assembly: FastXml.FastXmlSerializable(typeof(Publication))]
[assembly: FastXml.FastXmlSerializable(typeof(Catalog))]

namespace FastXml.AotSmoke;

/// <summary>A mixed catalog consumed by the native smoke executable.</summary>
public sealed class Catalog
{
    /// <summary>Gets or sets the catalog entries.</summary>
    [XmlArrayItem("magazine", typeof(Magazine))]
    [XmlArrayItem("note", typeof(PublicationNote))]
    public Publication[] Entries { get; set; } = [];
}

/// <summary>A standalone publication admits only a magazine.</summary>
[XmlInclude(typeof(Magazine))]
public abstract class Publication;

/// <summary>A site-specific alternative.</summary>
public sealed class PublicationNote : Publication;

/// <summary>A publication with non-string scalar members.</summary>
[XmlType("periodical")]
public sealed class Magazine : Publication
{
    /// <summary>Gets or sets the publication schedule.</summary>
    [XmlAttribute]
    public Schedule Frequency { get; set; }

    /// <summary>Gets or sets the optional issue number.</summary>
    public int? Issue { get; set; }

    /// <summary>Gets or sets the preview bytes.</summary>
    public byte[]? Preview { get; set; }
}

/// <summary>Publication schedules with explicit XML names.</summary>
public enum Schedule
{
    /// <summary>One issue per week.</summary>
    [XmlEnum("weekly")]
    Weekly,

    /// <summary>One issue per month.</summary>
    [XmlEnum("monthly")]
    Monthly
}
