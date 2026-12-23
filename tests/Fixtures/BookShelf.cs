using System.Xml.Serialization;
using FastXml.Fixtures;

[assembly: FastXml.FastXmlSerializable(typeof(BookShelf))]

namespace FastXml.Fixtures;

/// <summary>Combines a nested reference, a wrapped list and a flat array in one document.</summary>
[XmlRoot("shelf")]
public sealed class BookShelf
{
    /// <summary>Gets or sets the featured book, which may also appear in the list.</summary>
    [XmlElement("featured")]
    public Book? Featured { get; set; }

    /// <summary>Gets or sets the ordered inventory.</summary>
    [XmlArray("books")]
    [XmlArrayItem("book", IsNullable = false)]
    public List<Book> Books { get; set; } = [];

    /// <summary>Gets or sets the section numbers.</summary>
    [XmlElement("section")]
    public int[] Sections { get; set; } = [];
}
