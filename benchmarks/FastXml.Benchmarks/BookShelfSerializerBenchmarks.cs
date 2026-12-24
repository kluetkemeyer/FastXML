using System.Xml.Linq;
using FastXml.Fixtures;
using Runtime = FastXml.Dynamic.Tests.Fixtures;

namespace FastXml.Benchmarks;

/// <summary>Measures a nested reference, eight repeated objects and a flat scalar array.</summary>
public class BookShelfSerializerBenchmarks : GeneratedSerializerBenchmarks<BookShelf, Runtime.BookShelf>
{
    /// <summary>Gets the number of repeated books.</summary>
    protected virtual int Count => 8;

    /// <summary>Gets the common title prefix.</summary>
    protected virtual string Prefix => "A & B 🛰";

    /// <inheritdoc />
    protected override Runtime.BookShelf CreateRuntimeDocument(BookShelf value)
    {
        var books = value.Books.ConvertAll(BookSerializerBenchmarks.CopyBook);
        return new Runtime.BookShelf { Featured = books[3], Books = books, Sections = value.Sections };
    }

    /// <inheritdoc />
    protected override void ValidateRuntimeValue(BookShelf expected, Runtime.BookShelf actual)
    {
        if (actual.Featured is null || actual.Books.Count != expected.Books.Count ||
            !expected.Sections.SequenceEqual(actual.Sections))
        {
            throw new InvalidOperationException("Runtime shelf structure changed.");
        }

        BookSerializerBenchmarks.CheckBook(expected.Featured!, actual.Featured);
        for (int i = 0; i < expected.Books.Count; i++)
        {
            BookSerializerBenchmarks.CheckBook(expected.Books[i], actual.Books[i]);
        }
    }

    /// <inheritdoc />
    protected override BookShelf CreateDocument()
    {
        var shelf = new BookShelf { Sections = [3, 5, 3] };
        for (int i = 1; i <= Count; i++)
        {
            shelf.Books.Add(new Book { Id = i, Title = $"{Prefix} {i}", Price = i + 0.25m, Available = i % 2 == 0 });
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
            root.Element("books")?.Elements("book").Count() != Count || root.Elements("section").Count() != 3)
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
