using System.Xml.Serialization;

namespace FastXml.Fixtures.TypeNames.Second;

/// <summary>Shares a CLR short name and payload shape with the other sequence's item.</summary>
[XmlType("SecondItem")]
public sealed class Item
{
    /// <summary>Gets or sets the value identifying this item across reads.</summary>
    public int Value { get; set; }
}
