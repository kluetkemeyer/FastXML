using Xunit;
using static FastXml.Tests.Writer.WriterFixture;

namespace FastXml.Tests.Writer;

/// <summary>Separates caller-validated names from document structure and value validation.</summary>
public sealed class WriterNameTests
{
    /// <summary>Zero initialization and explicit defaults must enforce the same name rules.</summary>
    [Fact]
    public void NamesAreCheckedByDefault()
    {
        Assert.True(default(FastXmlWriterOptions).ValidateNames);
        Assert.True(new FastXmlWriterOptions().ValidateNames);
        Assert.Equal(FastXmlWriterOptions.Default, new FastXmlWriterOptions { ValidateNames = true });
        Assert.Throws<ArgumentException>(() => Render(Compact, static (ref FastXmlWriter writer) =>
            writer.WriteEmptyElement("abc!def"u8)));
    }

    /// <summary>Deliberately invalid names prove that both input forms bypass the lexical check.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrustedNamesPassThroughUnchanged(bool safe)
    {
        var options = Compact with { ValidateNames = false, SafeWrite = safe };
        var bytes = Render(options, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("1root");
            writer.WriteAttribute("2attr"u8, "a&b"u8);
            writer.WriteElement("3item"u8, "<text>");
            writer.WriteEndElement("1root"u8);
        }, bufferSize: 1);
        Assert.Equal("<1root 2attr=\"a&amp;b\"><3item>&lt;text&gt;</3item></1root>"u8.ToArray(), bytes);
    }

    /// <summary>SafeWrite still compares names and checks duplicates across encodings.</summary>
    [Fact]
    public void TrustedNamesKeepStructuralChecks()
    {
        var options = Safe with { ValidateNames = false };
        Assert.Throws<InvalidOperationException>(() => Render(options, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("a");
            writer.WriteEndElement("b"u8);
        }));
        Assert.Throws<InvalidOperationException>(() => Render(options, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("a");
            writer.WriteAttribute("id", "1");
            writer.WriteAttribute("id"u8, "2"u8);
            writer.WriteEndElement("a");
        }));
    }

    /// <summary>Trust applies only to element and attribute names.</summary>
    [Fact]
    public void TrustedNamesKeepValueAndInstructionChecks()
    {
        var options = Compact with { ValidateNames = false };
        Assert.Throws<ArgumentException>(() => Render(options, static (ref FastXmlWriter writer) =>
            writer.WriteElement("a"u8, "abc\0def"u8)));
        Assert.Throws<ArgumentException>(() => Render(options, static (ref FastXmlWriter writer) =>
            writer.WriteProcessingInstruction("1bad", "data")));
    }

    /// <summary>Mixed names, escapes and supplementary scalars survive scratch buffer boundaries.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(256)]
    public void MixedNamesAndContentRoundTrip(int bufferSize)
    {
        var bytes = Render(Safe, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("My_Élément-1");
            writer.WriteAttribute("名"u8, " !\"#$%&'()*+,-./"u8);
            writer.WriteText("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"u8);
            writer.WriteText("東京🚀"u8);
            writer.WriteEndElement("My_Élément-1"u8);
        }, bufferSize);
        AssertDocument("<My_Élément-1 名=\" !&quot;#$%&amp;'()*+,-./\">" +
            "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz東京🚀</My_Élément-1>", bytes);
    }
}
