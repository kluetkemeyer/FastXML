using System.Xml.Serialization;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Exercises the same scalar contracts with generated and unregistered runtime models.</summary>
public sealed class BinaryTextTests
{
    /// <summary>Even an empty array produces a present attribute with an empty value.</summary>
    [Theory]
    [InlineData(false, "AP8Q+w==")]
    [InlineData(true, "")]
    public void AttributeUsesBase64(bool empty, string encoded)
    {
        byte[] bytes = empty ? [] : [0, 255, 16, 251];
        var model = new AttributePayload { Data = bytes };
        var copy = BinaryFixture.CrossRead(model, $"""<AttributePayload Data="{encoded}"/>""");
        Assert.Equal(bytes, copy.Data);
    }

    /// <summary>Matches XmlSerializer when empty Base64 produces no text node.</summary>
    [Theory]
    [InlineData(false, "AP8Q+w==")]
    [InlineData(true, "")]
    public void TextUsesBase64(bool empty, string encoded)
    {
        byte[] bytes = empty ? [] : [0, 255, 16, 251];
        var model = new BinaryText { Data = bytes };
        string xml = $"<BinaryText>{encoded}</BinaryText>";
        var expected = BinaryReference.Read<BinaryText>(xml).Data;
        Assert.Equal(empty ? null : bytes, expected);
        var copy = BinaryFixture.CrossRead(model, xml);
        using var output = new MemoryStream();
        BinarySerializer.Serialize(output, model);
        output.Position = 0;
        Assert.Equal(expected, BinarySerializer.Deserialize<BinaryText>(output).Data);
        Assert.Equal(expected, copy.Data);
    }

    /// <summary>Both readers leave the property unset for either spelling of an empty root.</summary>
    [Theory]
    [InlineData("<BinaryText/>")]
    [InlineData("<BinaryText></BinaryText>")]
    public void MissingTextLeavesBinaryDataUnset(string xml)
    {
        Assert.Null(BinaryReference.Read<BinaryText>(xml).Data);
        Assert.Null(BinaryFixture.Decode<BinaryText>(xml).Data);
    }

    /// <summary>Only a missing element preserves the initializer.</summary>
    [Fact]
    public void OmittedElementKeepsDefault()
    {
        const string xml = "<BinaryElement/>";
        Assert.Equal(new byte[] { 42 }, BinaryFixture.Decode<BinaryElement>(xml).Data);
        Assert.Equal(new byte[] { 42 }, BinaryReference.Read<BinaryElement>(xml).Data);
    }

    /// <summary>Explicit nil, zero bytes and populated content each replace the default.</summary>
    [Theory]
    [InlineData("""<Data xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:nil="true"/>""", null)]
    [InlineData("<Data/>", new byte[0])]
    [InlineData("<Data>AP8Q+w==</Data>", new byte[] { 0, 255, 16, 251 })]
    public void PresentElementReplacesDefault(string element, byte[]? expected)
    {
        string xml = $"<BinaryElement>{element}</BinaryElement>";
        var copy = BinaryFixture.CrossRead(new BinaryElement { Data = expected }, xml);
        Assert.Equal(expected, copy.Data);
        Assert.Equal(expected, BinaryReference.Read<BinaryElement>(xml).Data);
    }

    /// <summary>One-byte reads preserve spaces at both ends and across adjacent text nodes.</summary>
    [Theory]
    [InlineData("<![CDATA[  café  ]]>", "  café  ")]
    [InlineData("left<![CDATA[  a ]]><![CDATA[ b  ]]>right", "left  a  b  right")]
    public void CDataPreservesSpaces(string content, string expected)
    {
        string xml = $"<TextValue>{content}</TextValue>";
        Assert.Equal(expected, BinaryFixture.Decode<TextValue>(xml).Value);
        Assert.Equal(expected, BinaryReference.Read<TextValue>(xml).Value);
    }

    /// <summary>Checks the fallback root and exact BOM-free UTF-8 bytes with custom indentation.</summary>
    [Fact]
    public void TypeNameAndAttributeUseConfiguredFormat()
    {
        var model = new FormattedValue { Code = "é", Value = "雪" };
        using var output = new MemoryStream();
        BinarySerializer.Serialize(output, model, new FastXmlSerializerOptions
        {
            IndentCharacter = '\t',
            IndentSize = 1,
            NewLine = "\r\n",
        });
        Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<record Code=\"é\">\r\n\t<Value>雪</Value>\r\n</record>"u8, output.ToArray());
        var copy = BinaryFixture.CrossRead(model, """<record Code="é"><Value>雪</Value></record>""");
        Assert.Equal(model.Code, copy.Code);
        Assert.Equal(model.Value, copy.Value);
    }

    /// <summary>Maps bytes to an attribute.</summary>
    public sealed class AttributePayload
    {
        /// <summary>Gets or sets the attribute value.</summary>
        [XmlAttribute]
        public byte[]? Data { get; set; }
    }

    /// <summary>Maps bytes directly to root text.</summary>
    public sealed class BinaryText
    {
        /// <summary>Gets or sets the text content.</summary>
        [XmlText]
        public byte[]? Data { get; set; }
    }

    /// <summary>Distinguishes absence from a present nil or empty element.</summary>
    public sealed class BinaryElement
    {
        /// <summary>Gets or sets the optional payload.</summary>
        [XmlElement(IsNullable = true)]
        public byte[]? Data { get; set; } = [42];
    }

    /// <summary>Collects adjacent character data.</summary>
    public sealed class TextValue
    {
        /// <summary>Gets or sets the text content.</summary>
        [XmlText]
        public string? Value { get; set; }
    }

    /// <summary>Supplies a type name without an explicit root name.</summary>
    [XmlType("record")]
    public sealed class FormattedValue
    {
        /// <summary>Gets or sets the attribute value.</summary>
        [XmlAttribute]
        public string? Code { get; set; }

        /// <summary>Gets or sets the nested value.</summary>
        public string? Value { get; set; }
    }
}
