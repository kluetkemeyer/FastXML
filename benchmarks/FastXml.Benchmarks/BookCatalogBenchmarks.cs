using System.Globalization;
using System.Text;
using System.Xml;
using BenchmarkDotNet.Attributes;

namespace FastXml.Benchmarks;

/// <summary>Generates a complete 50 MB catalog directly in each writer's timed loop.</summary>
[MemoryDiagnoser]
public class BookCatalogBenchmarks : IDisposable
{
    private const int _targetBytes = 50_000_000;
    private readonly char[] _idBuffer = new char[10];
    private MemoryStream _output = null!;
    private XmlWriterSettings _settings = null!;
    private int _books;

    /// <summary>Gets or sets whether to indent with two spaces and LF.</summary>
    [Params(false, true)]
    public bool PrettyPrint { get; set; }

    /// <summary>Gets or sets whether to emit the UTF-8 XML declaration.</summary>
    [Params(false, true)]
    public bool Declaration { get; set; }

    /// <summary>Calculates the count, parses the reference and checks all FastXml paths before timing.</summary>
    [GlobalSetup]
    public void Prepare()
    {
        (_books, int bytes) = CalculateSize();
        _output = new MemoryStream(bytes);
        _settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = PrettyPrint,
            IndentChars = "  ",
            NewLineChars = "\n",
            OmitXmlDeclaration = !Declaration
        };

        if (DotNet() != bytes)
        {
            throw new InvalidDataException("Calculated and actual catalog sizes differ.");
        }

        ValidateReference();
        byte[] expected = _output.ToArray();
        DotNetBufferedIds();
        CheckBytes(expected);
        FastStrings();
        CheckBytes(expected);
        FastUtf8();
        CheckBytes(expected);
        SafeStrings();
        CheckBytes(expected);
        SafeUtf8();
        CheckBytes(expected);
        FastStringsTrusted();
        CheckBytes(expected);
        FastUtf8Trusted();
        CheckBytes(expected);
        SafeStringsTrusted();
        CheckBytes(expected);
        SafeUtf8Trusted();
        CheckBytes(expected);
        Console.WriteLine($"Catalog verified with {_books} books and {bytes} UTF-8 bytes.");
    }

    /// <summary>Releases the reused destination after this case.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the stream even if setup stopped before the first measurement.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _output?.Dispose();
        }
    }

    /// <summary>Writes through System.Xml, formatting each integer ID inside its attribute.</summary>
    [Benchmark(Baseline = true)]
    public long DotNet() => WriteReference(bufferedIds: false);

    /// <summary>Uses the same framework writer with a reusable character buffer for integer IDs.</summary>
    [Benchmark]
    public long DotNetBufferedIds() => WriteReference(bufferedIds: true);

    /// <summary>Generates the catalog from strings with caller-managed nesting.</summary>
    [Benchmark]
    public long FastStrings() => WriteCatalog(utf8: false, safe: false);

    /// <summary>Repeats FastStrings with element and attribute names checked in advance.</summary>
    [Benchmark]
    public long FastStringsTrusted() => WriteCatalog(utf8: false, safe: false, validateNames: false);

    /// <summary>Generates the catalog from UTF-8 literals with caller-managed nesting.</summary>
    [Benchmark]
    public long FastUtf8() => WriteCatalog(utf8: true, safe: false);

    /// <summary>Repeats FastUtf8 with element and attribute names checked in advance.</summary>
    [Benchmark]
    public long FastUtf8Trusted() => WriteCatalog(utf8: true, safe: false, validateNames: false);

    /// <summary>Generates the catalog from strings with structural checks.</summary>
    [Benchmark]
    public long SafeStrings() => WriteCatalog(utf8: false, safe: true);

    /// <summary>Repeats SafeStrings with element and attribute names checked in advance.</summary>
    [Benchmark]
    public long SafeStringsTrusted() => WriteCatalog(utf8: false, safe: true, validateNames: false);

    /// <summary>Generates the catalog from UTF-8 literals with structural checks.</summary>
    [Benchmark]
    public long SafeUtf8() => WriteCatalog(utf8: true, safe: true);

    /// <summary>Repeats SafeUtf8 with element and attribute names checked in advance.</summary>
    [Benchmark]
    public long SafeUtf8Trusted() => WriteCatalog(utf8: true, safe: true, validateNames: false);

    /// <summary>Counts complete books until the UTF-8 document first reaches the decimal target.</summary>
    private (int Books, int Bytes) CalculateSize()
    {
        int bytes = "<catalog></catalog>"u8.Length + (PrettyPrint ? 1 : 0);
        if (Declaration)
        {
            bytes += "<?xml version=\"1.0\" encoding=\"utf-8\"?>"u8.Length + (PrettyPrint ? 1 : 0);
        }

        // Exclude the variable ID. Pretty output adds six LFs and twenty spaces per book.
        int fixedBytes = "<book id=\"\" category=\"Science Fiction\">"u8.Length
            + "<title>Stars Beyond Reach</title><author>Elena Vance</author>"u8.Length
            + "<year>2023</year><price currency=\"USD\">18.50</price></book>"u8.Length
            + (PrettyPrint ? 26 : 0);
        int books = 0;
        int digits = 1;
        int nextPower = 10;
        while (bytes < _targetBytes)
        {
            books++;
            if (books == nextPower)
            {
                digits++;
                nextPower *= 10;
            }

            bytes += fixedBytes + digits;
        }

        return (books, bytes);
    }

    /// <summary>Writes the framework reference with either typed IDs or an invariant reusable digit buffer.</summary>
    private long WriteReference(bool bufferedIds)
    {
        _output.SetLength(0);
        using (var writer = XmlWriter.Create(_output, _settings))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("catalog");
            for (int id = 1; id <= _books; id++)
            {
                writer.WriteStartElement("book");
                writer.WriteStartAttribute("id");
                if (bufferedIds)
                {
                    if (!id.TryFormat(_idBuffer, out int length, provider: CultureInfo.InvariantCulture))
                    {
                        throw new InvalidOperationException("Book ID exceeds the digit buffer.");
                    }

                    writer.WriteChars(_idBuffer, 0, length);
                }
                else
                {
                    writer.WriteValue(id);
                }

                writer.WriteEndAttribute();
                writer.WriteAttributeString("category", "Science Fiction");
                writer.WriteElementString("title", "Stars Beyond Reach");
                writer.WriteElementString("author", "Elena Vance");
                writer.WriteElementString("year", "2023");
                writer.WriteStartElement("price");
                writer.WriteAttributeString("currency", "USD");
                writer.WriteString("18.50");
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        return _output.Length;
    }

    /// <summary>Writes every field directly, keeping both loops free of input parsing and materialized books.</summary>
    private long WriteCatalog(bool utf8, bool safe, bool validateNames = true)
    {
        _output.SetLength(0);
        var options = new FastXmlWriterOptions
        {
            PrettyPrint = PrettyPrint,
            WriteXmlDeclaration = Declaration,
            SafeWrite = safe,
            ValidateNames = validateNames
        };
        using (var writer = new FastXmlWriter(_output, stackalloc byte[4096], options))
        {
            if (utf8)
            {
                writer.WriteStartElement("catalog"u8);
                for (int id = 1; id <= _books; id++)
                {
                    writer.WriteStartElement("book"u8, 1);
                    writer.WriteAttribute("id"u8, id);
                    writer.WriteAttribute("category"u8, "Science Fiction"u8);
                    writer.WriteElement("title"u8, "Stars Beyond Reach"u8, 2);
                    writer.WriteElement("author"u8, "Elena Vance"u8, 2);
                    writer.WriteElement("year"u8, "2023"u8, 2);
                    writer.WriteStartElement("price"u8, 2);
                    writer.WriteAttribute("currency"u8, "USD"u8);
                    writer.WriteText("18.50"u8);
                    writer.WriteEndElement("price"u8, FastXmlWriter.Inline);
                    writer.WriteEndElement("book"u8, 1);
                }

                writer.WriteEndElement("catalog"u8);
            }
            else
            {
                writer.WriteStartElement("catalog");
                for (int id = 1; id <= _books; id++)
                {
                    writer.WriteStartElement("book", 1);
                    writer.WriteAttribute("id", id);
                    writer.WriteAttribute("category", "Science Fiction");
                    writer.WriteElement("title", "Stars Beyond Reach", 2);
                    writer.WriteElement("author", "Elena Vance", 2);
                    writer.WriteElement("year", "2023", 2);
                    writer.WriteStartElement("price", 2);
                    writer.WriteAttribute("currency", "USD");
                    writer.WriteText("18.50");
                    writer.WriteEndElement("price", FastXmlWriter.Inline);
                    writer.WriteEndElement("book", 1);
                }

                writer.WriteEndElement("catalog");
            }

            writer.Complete();
        }

        return _output.Length;
    }

    /// <summary>Reads every book in order and verifies the ID, fixed fields and document end.</summary>
    private void ValidateReference()
    {
        _output.Position = 0;
        using var reader = XmlReader.Create(_output, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = _output.Length,
            IgnoreWhitespace = true
        });
        reader.ReadStartElement("catalog");
        for (int id = 1; id <= _books; id++)
        {
            if (!reader.IsStartElement("book") || reader.AttributeCount != 2 ||
                reader.GetAttribute("id") != id.ToString(CultureInfo.InvariantCulture) ||
                reader.GetAttribute("category") != "Science Fiction")
            {
                throw new InvalidDataException("Unexpected book or attributes.");
            }

            reader.ReadStartElement();
            if (reader.ReadElementContentAsString("title", "") != "Stars Beyond Reach" ||
                reader.ReadElementContentAsString("author", "") != "Elena Vance" ||
                reader.ReadElementContentAsString("year", "") != "2023" ||
                reader.GetAttribute("currency") != "USD" ||
                reader.ReadElementContentAsString("price", "") != "18.50")
            {
                throw new InvalidDataException("Unexpected book contents.");
            }

            reader.ReadEndElement();
        }

        reader.ReadEndElement();
        if (!reader.EOF)
        {
            throw new InvalidDataException("Unexpected content after the catalog.");
        }
    }

    /// <summary>Requires exact equality with the validated reference, including its length.</summary>
    private void CheckBytes(ReadOnlySpan<byte> expected)
    {
        if (!_output.GetBuffer().AsSpan(0, checked((int)_output.Length)).SequenceEqual(expected))
        {
            throw new InvalidDataException("Catalog bytes differ from System.Xml.XmlWriter.");
        }
    }
}
