using System.Xml.Linq;
using FastXml.Fixtures;

namespace FastXml.Benchmarks;

/// <summary>Measures a nested reference, eight repeated objects and a flat scalar array.</summary>
public class BookShelfSerializerBenchmarks : GeneratedSerializerBenchmarks<BookShelf>
{
    /// <inheritdoc />
    protected override BookShelf CreateDocument()
    {
        var shelf = new BookShelf { Sections = [3, 5, 3] };
        for (int i = 1; i <= 8; i++)
        {
            shelf.Books.Add(new Book { Id = i, Title = $"A & B 🛰 {i}", Price = i + 0.25m, Available = i % 2 == 0 });
        }

        shelf.Featured = shelf.Books[3];
        return shelf;
    }

    /// <inheritdoc />
    protected override void ValidateReference(ReadOnlySpan<byte> expected)
    {
        using var buffer = new MemoryStream(expected.ToArray());
        var root = XElement.Load(buffer);
        if (root.Name != "shelf" || (int?)root.Element("featured")?.Attribute("id") != 4 ||
            root.Element("books")?.Elements("book").Count() != 8 || root.Elements("section").Count() != 3)
        {
            throw new InvalidOperationException("Invalid shelf baseline.");
        }
    }

    /// <inheritdoc />
    protected override void ValidateValue(BookShelf expected, BookShelf actual)
    {
        if (actual.Featured is null || expected.Books.Count != actual.Books.Count ||
            !expected.Sections.SequenceEqual(actual.Sections))
        {
            throw new InvalidOperationException("Shelf structure changed during a round trip.");
        }

        BookSerializerBenchmarks.CheckBook(expected.Featured!, actual.Featured);
        for (int i = 0; i < expected.Books.Count; i++)
        {
            BookSerializerBenchmarks.CheckBook(expected.Books[i], actual.Books[i]);
        }
    }
}
