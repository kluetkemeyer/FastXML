using System.Text;
using Xunit;
using static FastXml.Tests.Writer.WriterFixture;

namespace FastXml.Tests.Writer;

/// <summary>Specifies which errors are structural and which apply to both modes.</summary>
public sealed class WriterValidationTests
{
    /// <summary>Names are compared exactly before a closing tag can reach the destination.</summary>
    [Theory]
    [InlineData("child")]
    [InlineData("CHILD")]
    [InlineData("Parent")]
    [InlineData("ns:Child")]
    public void MismatchedEndTagFailsBeforeEmission(string wrongName)
    {
        using var output = new MemoryStream();
        var writer = new FastXmlWriter(output, Safe);
        try
        {
            writer.WriteStartElement("Parent");
            writer.WriteStartElement("Child"u8);
            writer.WriteText("content");
            writer.Flush();
            long before = output.Length;
            try
            {
                writer.WriteEndElement(wrongName);
                Assert.Fail("SafeWrite accepted a mismatched end tag.");
            }
            catch (InvalidOperationException)
            {
                Assert.Equal(before, output.Length);
            }
        }
        finally
        {
            writer.Dispose();
        }

        Assert.Equal("<Parent><Child>content", Encoding.UTF8.GetString(output.ToArray()));
    }

    /// <summary>Unchecked output uses the supplied end name without repairing nesting.</summary>
    [Fact]
    public void UncheckedModeTrustsExplicitEndNames()
    {
        var actual = Render(Compact, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("a");
            writer.WriteText("value");
            writer.WriteEndElement("b"u8);
        });
        Assert.Equal("<a>value</b>"u8.ToArray(), actual);
    }

    /// <summary>Each invalid operation must fail at the call site rather than only at completion.</summary>
    [Theory]
    [InlineData("underflow")]
    [InlineData("missing root")]
    [InlineData("unclosed root")]
    [InlineData("second root")]
    [InlineData("late attribute")]
    [InlineData("duplicate attribute")]
    [InlineData("orphan attribute")]
    [InlineData("raw string")]
    [InlineData("raw bytes")]
    [InlineData("top-level text")]
    [InlineData("pending mismatch")]
    public void SafeWriteRejectsInvalidTransitions(string scenario)
    {
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var writer = new FastXmlWriter(Stream.Null, Safe);
            switch (scenario)
            {
                case "underflow":
                    writer.WriteEndElement("missing");
                    break;
                case "missing root":
                    writer.Complete();
                    break;
                case "unclosed root":
                    writer.WriteStartElement("r");
                    writer.Complete();
                    break;
                case "second root":
                    writer.WriteEmptyElement("r");
                    writer.WriteEmptyElement("s");
                    break;
                case "late attribute":
                    writer.WriteStartElement("r");
                    writer.WriteText("text");
                    writer.WriteAttribute("a", "1");
                    break;
                case "duplicate attribute":
                    writer.WriteStartElement("r");
                    writer.WriteAttribute("a", "1");
                    writer.WriteAttribute("a"u8, "2"u8);
                    break;
                case "orphan attribute":
                    writer.WriteAttribute("a", "1");
                    break;
                case "raw string":
                    writer.WriteRaw("<r/>");
                    break;
                case "raw bytes":
                    writer.WriteRaw("<r/>"u8);
                    break;
                case "top-level text":
                    writer.WriteText("value");
                    break;
                case "pending mismatch":
                    writer.WriteStartElement("r");
                    writer.WriteEndElement("s"u8);
                    break;
                default:
                    Assert.Fail("Unknown validation scenario.");
                    break;
            }
        });
    }

    /// <summary>Rejects invalid XML names and delimiters that would break out of a node.</summary>
    [Theory]
    [InlineData("name", "")]
    [InlineData("name", "1invalid")]
    [InlineData("name", "two words")]
    [InlineData("comment", "a--b")]
    [InlineData("comment", "tail-")]
    [InlineData("CDATA", "x]]>y")]
    [InlineData("instruction", "?>")]
    public void SafeWriteRejectsInvalidTokens(string kind, string value)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
        {
            using var writer = new FastXmlWriter(Stream.Null, Safe);
            writer.WriteStartElement("r");
            switch (kind)
            {
                case "name":
                    writer.WriteStartElement(value);
                    break;
                case "comment":
                    writer.WriteComment(value);
                    break;
                case "CDATA":
                    writer.WriteCData(value);
                    break;
                case "instruction":
                    writer.WriteProcessingInstruction("test", value);
                    break;
                default:
                    Assert.Fail("Unknown token type.");
                    break;
            }
        });
    }

    /// <summary>Malformed UTF-8 must not silently become replacement characters.</summary>
    [Theory]
    [InlineData("80")]
    [InlineData("C0AF")]
    [InlineData("EDA080")]
    [InlineData("F09F98")]
    [InlineData("F4908080")]
    public void InvalidUtf8IsRejected(string hex)
    {
        var bytes = Convert.FromHexString(hex);
        foreach (var options in new[] { Compact, Safe })
        {
            Assert.ThrowsAny<ArgumentException>(() =>
            {
                using var writer = new FastXmlWriter(Stream.Null, options);
                writer.WriteStartElement("r");
                writer.WriteText(bytes);
            });
        }
    }

    /// <summary>XML 1.0 disallows NUL, unpaired surrogates and most C0 controls.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(0xD800)]
    [InlineData(0xDFFF)]
    [InlineData(0xFFFE)]
    public void InvalidUnicodeIsRejected(int codeUnit)
    {
        var text = new string((char)codeUnit, 1);
        foreach (var options in new[] { Compact, Safe })
        {
            Assert.ThrowsAny<ArgumentException>(() =>
            {
                using var writer = new FastXmlWriter(Stream.Null, options);
                writer.WriteElement("r", text);
            });
        }
    }

    /// <summary>Formatting must never introduce non-whitespace characters into the XML.</summary>
    [Theory]
    [InlineData(-1, ' ', "\n")]
    [InlineData(2, 'x', "\n")]
    [InlineData(2, ' ', "<tag>")]
    [InlineData(2, ' ', "")]
    public void InvalidFormattingOptionsAreRejected(int size, char character, string newLine)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
        {
            using var writer = new FastXmlWriter(Stream.Null, new FastXmlWriterOptions
            {
                IndentSize = size,
                IndentCharacter = character,
                NewLine = newLine
            });
        });
    }

    /// <summary>Only the inline sentinel may use a negative level in pretty mode.</summary>
    [Fact]
    public void InvalidDepthIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            using var writer = new FastXmlWriter(Stream.Null);
            writer.WriteEmptyElement("r", -2);
        });
    }
}
