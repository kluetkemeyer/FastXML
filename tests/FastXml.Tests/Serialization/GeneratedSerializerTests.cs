using System.Text;
using System.Xml.Serialization;
using FastXml.Fixtures;
using FastXml.Tests.Mapping;
using Xunit;

[assembly: FastXml.FastXmlSerializable(typeof(InheritanceMappingTests.StockItem))]
[assembly: FastXml.FastXmlSerializable(typeof(InheritanceMappingTests.Revision))]
[assembly: FastXml.FastXmlSerializable(typeof(MemberMappingTests.Key))]
[assembly: FastXml.FastXmlSerializable(typeof(MemberMappingTests.Label))]
[assembly: FastXml.FastXmlSerializable(typeof(MemberMappingTests.Marker))]
[assembly: FastXml.FastXmlSerializable(typeof(MemberMappingTests.DualName))]
[assembly: FastXml.FastXmlSerializable(typeof(PresenceMappingTests.Note))]

namespace FastXml.Tests.Serialization;

/// <summary>Exercises generated code in a consuming assembly without manual registration.</summary>
public sealed class GeneratedSerializerTests
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>The generated serializer writes real values and the reference can read them.</summary>
    [Fact]
    public void GeneratedBookCrossReadsReference()
    {
        var book = new Book { Id = 42, Title = "A & B 🛰", Price = 3.50m, Available = true, Note = "local" };
        using var buffer = new MemoryStream();
        FastStaticXmlSerializer.Serialize(buffer, book, _compact);
        Assert.Equal("""<book id="42"><title>A &amp; B 🛰</title><price>3.50</price><available>true</available></book>"""u8, buffer.ToArray());
        var reference = new XmlSerializer(typeof(Book));
        var copy = MappingFixture.Read<Book>(Encoding.UTF8.GetString(buffer.ToArray()));
        Assert.Equal(book.Title, copy.Title);
        Assert.Equal(book.Price, copy.Price);
        Assert.Equal(book.Id, copy.Id);
        Assert.True(copy.Available);
        Assert.Null(copy.Note);
        buffer.SetLength(0);
        reference.Serialize(buffer, book);
        buffer.Position = 0;
        var result = FastDynamicXmlSerializer.Deserialize<Book>(buffer);
        Assert.Equal(book.Id, result.Id);
        Assert.Equal(book.Title, result.Title);
        Assert.Equal(book.Price, result.Price);
        Assert.True(result.Available);
        Assert.Null(result.Note);
        Assert.True(buffer.CanRead);
    }

    /// <summary>Known member roles have independent name tables.</summary>
    [Fact]
    public void SameNameAttributeAndElement()
    {
        var result = Read<MemberMappingTests.DualName>("""<DualName id="4"><id>8</id></DualName>""");
        Assert.Equal(4, result.Code);
        Assert.Equal(8, result.Value);
    }

    /// <summary>Base members precede derived ones and overridden slots appear once.</summary>
    [Fact]
    public void InheritedSlotsAreMappedOnce()
    {
        var value = new InheritanceMappingTests.StockItem { Id = 5, Code = "A", Count = 7 };
        using var buffer = new MemoryStream();
        FastStaticXmlSerializer.Serialize(buffer, value, _compact);
        Assert.Equal("<StockItem><Id>5</Id><Code>A</Code><Count>7</Count></StockItem>"u8, buffer.ToArray());
        var item = Read<InheritanceMappingTests.StockItem>("<StockItem><Count>3</Count><Code>B</Code><Id>9</Id></StockItem>");
        Assert.Equal(9, item.Id);
        Assert.Equal("B", item.Code);
        Assert.Equal(3, item.Count);
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, new InheritanceMappingTests.Revision { Id = 2 }, _compact);
        Assert.Equal("<Revision><Id>2</Id></Revision>"u8, buffer.ToArray());
    }

    /// <summary>Escaping, empty strings, omitted references and initializers remain distinguishable.</summary>
    [Fact]
    public void PresenceRoundTrips()
    {
        Assert.Equal("initial", Read<PresenceMappingTests.Note>("<Note/>").Value);
        Assert.Equal("", Read<PresenceMappingTests.Note>("<Note><Value/></Note>").Value);
        Assert.Equal(" x & y ", Read<MemberMappingTests.Label>("<Label><Name> x &amp; y </Name></Label>").Name);
        Assert.Equal("a&b", Read<MemberMappingTests.Key>("""<Key id="a&amp;b"/>""").Value);
        Assert.NotNull(Read<MemberMappingTests.Marker>("<marker />"));
        using var buffer = new MemoryStream();
        FastStaticXmlSerializer.Serialize(buffer, new PresenceMappingTests.Note { Value = null }, _compact);
        Assert.Equal("<Note/>"u8, buffer.ToArray());
    }

    /// <summary>A nil root stays distinct from a new instance with default members.</summary>
    [Fact]
    public void NullRootRoundTrips()
    {
        using var buffer = new MemoryStream();
        FastStaticXmlSerializer.Serialize<Book?>(buffer, null, _compact);
        Assert.Equal("""<book xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:nil="true"/>"""u8, buffer.ToArray());
        buffer.Position = 0;
        Assert.Null(FastStaticXmlSerializer.Deserialize<Book?>(buffer));
    }

    /// <summary>Streaming reads tolerate split Unicode and combine text on either side of CDATA.</summary>
    [Fact]
    public void ShortReadsKeepScalarContent()
    {
        string title = new string('x', 1023) + "🛰";
        string xml = $"<book><title>{title}<![CDATA[<a>]]><!--ignored--> &amp; 字</title></book>";
        using var input = new MappingFixture.ShortReadStream(Encoding.UTF8.GetBytes(xml));
        Assert.Equal(title + "<a> & 字", FastStaticXmlSerializer.Deserialize<Book>(input).Title);
        Assert.True(input.CanRead);
    }

    /// <summary>Numeric reads combine split tokens and preserve the original XML grammar.</summary>
    [Fact]
    public void SplitNumbersAndBooleans()
    {
        string spaces = new(' ', 1024);
        var book = Read<Book>($"<book><price>{spaces}+12<![CDATA[.5]]>0 </price><available> tr<!--split-->ue </available></book>");
        Assert.Equal(12.50m, book.Price);
        Assert.True(book.Available);
        Assert.False(Read<Book>("<book><available> 0 </available></book>").Available);
    }

    /// <summary>Input size is checked across consecutive chunks and CDATA boundaries.</summary>
    [Fact]
    public void ScalarLimitIsInclusive()
    {
        string text = new('x', 4 * 1024 * 1024);
        Assert.Equal(text, Read<Book>($"<book><title>{text}</title></book>").Title);
        Assert.Throws<FastXmlSerializationException>(() => Read<Book>($"<book><title>{text}<![CDATA[y]]></title></book>"));
    }

    /// <summary>Byte order marks on UTF-16 streams are recognized during short reads.</summary>
    [Fact]
    public void Utf16DocumentIsDecoded()
    {
        using var input = new MappingFixture.ShortReadStream(Encoding.Unicode.GetBytes("\uFEFF<book><title>字</title></book>"));
        Assert.Equal("字", FastStaticXmlSerializer.Deserialize<Book>(input).Title);
    }

    /// <summary>Malformed UTF-8 bytes must never turn into replacement characters.</summary>
    [Fact]
    public void InvalidBytesAreRejected()
    {
        using var input = new MemoryStream([.. "<book><title>"u8, 0xFF, .. "</title></book>"u8]);
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<Book>(input));
    }

    /// <summary>The writer receives declaration, separator and indentation options.</summary>
    [Fact]
    public void OutputOptionsAreHonored()
    {
        using var buffer = new MemoryStream();
        var options = new FastXmlSerializerOptions { IndentSize = 1, IndentCharacter = '\t', NewLine = "\r\n" };
        FastStaticXmlSerializer.Serialize(buffer, new MemberMappingTests.Label { Name = "title" }, options);
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<Label>\r\n\t<Name>title</Name>\r\n</Label>"u8, buffer.ToArray());
    }

    /// <summary>Invalid input fails without disclosing synthetic payload values.</summary>
    [Theory]
    [InlineData("<!DOCTYPE book><book />")]
    [InlineData("<book /><book />")]
    [InlineData("<other />")]
    [InlineData("<book xmlns='urn:unknown' />")]
    [InlineData("<book id='2147483648'/>")]
    [InlineData("<book id='sensitive'/>")]
    [InlineData("<book sensitive='1'/>")]
    [InlineData("<book><sensitive/></book>")]
    [InlineData("<book><title>x</title><title>y</title></book>")]
    [InlineData("<book><title><sensitive/></title></book>")]
    [InlineData("<book><price>1,5</price></book>")]
    [InlineData("<book><price>1E3</price></book>")]
    [InlineData("<book><price>5-</price></book>")]
    [InlineData("<book><price>1,000.5</price></book>")]
    [InlineData("<book><available>True</available></book>")]
    [InlineData("<book><available>yes</available></book>")]
    [InlineData("<book xmlns:i='http://www.w3.org/2001/XMLSchema-instance' i:nil='true'><title/></book>")]
    [InlineData("<?xml version='1.0' encoding='iso-8859-1'?><book/>")]
    [InlineData("<book><title>sensitive")]
    public void BadInputFailsSafely(string xml)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var error = Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<Book>(input));
        Assert.DoesNotContain("sensitive", error.ToString(), StringComparison.Ordinal);
        Assert.True(input.CanRead);
    }

    /// <summary>Reads an independent UTF-8 fixture through the public static entry point.</summary>
    private static T Read<T>(string xml)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return FastStaticXmlSerializer.Deserialize<T>(input);
    }
}
