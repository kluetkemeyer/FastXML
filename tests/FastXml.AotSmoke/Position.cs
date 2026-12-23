using System.Xml.Serialization;
using FastXml.AotSmoke;

[assembly: FastXml.FastXmlSerializable(typeof(Position))]

namespace FastXml.AotSmoke;

/// <summary>A value-type root with a qualified attribute and ordered elements.</summary>
[XmlRoot(Namespace = "urn:location")]
public struct Position
{
    /// <summary>Gets or sets the shelf number.</summary>
    [XmlAttribute("id", Namespace = "urn:inventory")]
    public int Shelf { get; set; }

    /// <summary>Gets or sets the row number.</summary>
    [XmlElement("id", Namespace = "urn:row", Order = 1)]
    public int Row { get; set; }

    /// <summary>Gets or sets whether the row was supplied.</summary>
    [XmlIgnore]
    public bool RowSpecified { get; set; }

    /// <summary>Gets or sets the section number.</summary>
    [XmlElement("id", Order = 0)]
    public int Section { get; set; }
}
