using System.Xml.Serialization;
using FastXml.Fixtures;

[assembly: FastXml.FastXmlSerializable(typeof(Book))]

namespace FastXml.Fixtures;

/// <summary>A synthetic catalog entry shared by the test and benchmark consumers.</summary>
[XmlRoot("book")]
public sealed class Book
{
    /// <summary>Gets or sets the catalog key.</summary>
    [XmlAttribute("id")]
    public int Id { get; set; }

    /// <summary>Gets or sets the optional title.</summary>
    [XmlElement("title")]
    public string? Title { get; set; }

    /// <summary>Gets or sets the price in catalog currency.</summary>
    [XmlElement("price")]
    public decimal Price { get; set; }

    /// <summary>Gets or sets the availability flag.</summary>
    [XmlElement("available")]
    public bool Available { get; set; }

    /// <summary>Gets or sets local state excluded from the document.</summary>
    [XmlIgnore]
    public string? Note { get; set; }
}
