using Xunit;
using static FastXml.Tests.Writer.WriterFixture;

namespace FastXml.Tests.Writer;

/// <summary>Defines the byte-level contract for compact and formatted documents.</summary>
public sealed class WriterFormattingTests
{
    private const string _declaration = "<?xml version=\"1.0\" encoding=\"utf-8\"?>";

    /// <summary>Enumerates the complete boolean options matrix on the same nested document.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void DocumentHonorsAllSwitches(bool safe, bool pretty, bool declaration)
    {
        var options = new FastXmlWriterOptions
        {
            SafeWrite = safe,
            PrettyPrint = pretty,
            WriteXmlDeclaration = declaration
        };
        var actual = Render(options, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("Root");
            writer.WriteStartElement("Person"u8, 1);
            writer.WriteAttribute("Id", 42);
            writer.WriteElement("Name"u8, "Max", 2);
            writer.WriteEndElement("Person", 1);
            writer.WriteEmptyElement("Other"u8, 1);
            writer.WriteEndElement("Root"u8);
        });

        var header = declaration ? _declaration + (pretty ? "\n" : "") : "";
        var body = pretty
            ? "<Root>\n  <Person Id=\"42\">\n    <Name>Max</Name>\n  </Person>\n  <Other/>\n</Root>"
            : "<Root><Person Id=\"42\"><Name>Max</Name></Person><Other/></Root>";
        AssertDocument(header + body, actual);
    }

    /// <summary>Verifies explicit depth, zero-width indentation and the selected line separator.</summary>
    [Theory]
    [InlineData(0, ' ', "\n", "\n")]
    [InlineData(1, '\t', "\r\n", "\r\n\t\t")]
    [InlineData(4, ' ', "\r", "\r        ")]
    [InlineData(2, ' ', "\n", "\n    ")]
    public void IndentationUsesCallerDepth(int size, char character, string newLine, string prefix)
    {
        var options = new FastXmlWriterOptions { IndentSize = size, IndentCharacter = character, NewLine = newLine };
        var actual = Render(options, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("r");
            writer.WriteEmptyElement("leaf", 2);
            writer.WriteEndElement("r");
        });
        AssertDocument($"{_declaration}{newLine}<r>{prefix}<leaf/>{newLine}</r>", actual);
    }

    /// <summary>Inline markup must never change the text surrounding a child.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MixedContentPreservesWhitespace(bool safe)
    {
        var actual = Render(new FastXmlWriterOptions { SafeWrite = safe }, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("p");
            writer.WriteText("A ");
            writer.WriteStartElement("b"u8, FastXmlWriter.Inline);
            writer.WriteText("bold"u8);
            writer.WriteEndElement("b", FastXmlWriter.Inline);
            writer.WriteText(" word.");
            writer.WriteEndElement("p"u8, FastXmlWriter.Inline);
        });
        AssertDocument(_declaration + "\n<p>A <b>bold</b> word.</p>", actual);
    }

    /// <summary>Short tags with and without attributes do not leave a start tag open.</summary>
    [Fact]
    public void PendingTagClosesAsEmpty()
    {
        var actual = Render(Safe, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("r");
            writer.WriteStartElement("a");
            writer.WriteAttribute("x"u8, ""u8);
            writer.WriteEndElement("a"u8);
            writer.WriteEmptyElement("b");
            writer.WriteEndElement("r");
        });
        AssertDocument("<r><a x=\"\"/><b/></r>", actual);
    }

    /// <summary>Processing instructions, comments and CDATA have separate escaping rules.</summary>
    [Fact]
    public void SpecialNodesPreserveLiteralContent()
    {
        var actual = Render(Safe, static (ref FastXmlWriter writer) =>
        {
            writer.WriteProcessingInstruction("before", "id='42'");
            writer.WriteComment("first");
            writer.WriteStartElement("r");
            writer.WriteCData("a < b");
            writer.WriteCData("c & d"u8);
            writer.WriteComment("last"u8);
            writer.WriteEndElement("r");
            writer.WriteProcessingInstruction("after"u8, "done"u8);
        });
        AssertDocument("<?before id='42'?><!--first--><r><![CDATA[a < b]]><![CDATA[c & d]]><!--last--></r><?after done?>", actual);
    }

    /// <summary>Raw calls are explicit opt-ins to verbatim output in unchecked mode.</summary>
    [Fact]
    public void RawMarkupIsNotDoubleEscaped()
    {
        var actual = Render(Compact, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("r");
            writer.WriteRaw("<a/>");
            writer.WriteRaw("<b>&amp;</b>"u8);
            writer.WriteEndElement("r");
        });
        AssertDocument("<r><a/><b>&amp;</b></r>", actual);
    }
}
