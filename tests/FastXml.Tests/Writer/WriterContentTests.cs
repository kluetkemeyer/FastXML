using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Xunit;
using static FastXml.Tests.Writer.WriterFixture;

namespace FastXml.Tests.Writer;

/// <summary>Exercises encoding, escaping, primitive formatting and buffer growth.</summary>
public sealed class WriterContentTests
{
    /// <summary>UTF-8 and UTF-16 names and values can be mixed independently.</summary>
    [Fact]
    public void EveryTextOverloadEscapesOnce()
    {
        var actual = Render(Safe, static (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("Été"u8);
            writer.WriteAttribute("a", "<&\"");
            writer.WriteAttribute("b", "<&\""u8);
            writer.WriteAttribute("c"u8, "<&\"");
            writer.WriteAttribute("d"u8, "<&\""u8);
            writer.WriteElement("α", "😀<&");
            writer.WriteElement("β", "😀<&"u8);
            writer.WriteElement("γ"u8, "😀<&");
            writer.WriteElement("δ"u8, "😀<&"u8);
            writer.WriteEndElement("Été");
        });

        const string attribute = "\"&lt;&amp;&quot;\"";
        const string text = "😀&lt;&amp;";
        AssertDocument($"<Été a={attribute} b={attribute} c={attribute} d={attribute}>" +
            $"<α>{text}</α><β>{text}</β><γ>{text}</γ><δ>{text}</δ></Été>", actual);
    }

    /// <summary>Escaping must preserve special characters even after XML whitespace normalization.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("  \t\r\n ")]
    [InlineData("]]> & < > ' \"")]
    [InlineData("é e\u0301 地球 🛰️")]
    [InlineData("&lt;already escaped&gt;")]
    public void ValuesRoundTripThroughIndependentReader(string value)
    {
        var actual = Render(Safe, (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("r");
            writer.WriteAttribute("value", value);
            writer.WriteText(Encoding.UTF8.GetBytes(value));
            writer.WriteEndElement("r");
        });
        using var input = new MemoryStream(actual);
        var root = XElement.Load(input, LoadOptions.PreserveWhitespace);
        Assert.Equal(value, root.Attribute("value")?.Value);
        Assert.Equal(value, root.Value);
    }

    /// <summary>Formatting stays independent of the current culture and uses XML lexical forms.</summary>
    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void NumericFormattingIsInvariant(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var actual = Render(Safe, static (ref FastXmlWriter writer) =>
            {
                writer.WriteStartElement("r");
                writer.WriteAttribute("min"u8, long.MinValue);
                writer.WriteAttribute("max", ulong.MaxValue);
                writer.WriteElement("price", 123.45m);
                writer.WriteElement("rate"u8, 1.25);
                writer.WriteElement("inf", double.PositiveInfinity);
                writer.WriteStartElement("n");
                writer.WriteValue(-42);
                writer.WriteEndElement("n");
                writer.WriteEndElement("r");
            });
            AssertDocument("<r min=\"-9223372036854775808\" max=\"18446744073709551615\">" +
                "<price>123.45</price><rate>1.25</rate><inf>INF</inf><n>-42</n></r>", actual);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>Four-byte scalars cross different offsets in a small caller buffer.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(62)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(131072)]
    public void LongTextAndMultibyteScalarsSurviveBufferBoundaries(int length)
    {
        var text = new string('x', length) + "🚀e\u0301";
        var encoded = Encoding.UTF8.GetBytes(text);
        var actual = Render(Compact, (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("r");
            writer.WriteText(text);
            writer.WriteText(encoded);
            writer.WriteEndElement("r");
        }, 64);
        AssertDocument($"<r>{text}{text}</r>", actual);
    }

    /// <summary>Checks deep nesting, names larger than the buffer and reuse after a subtree closes.</summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(32, 63)]
    [InlineData(256, 64)]
    [InlineData(512, 65)]
    [InlineData(8, 8192)]
    public void DeepAndWideSubtreesRemainBalanced(int depth, int nameLength)
    {
        var prefix = new string('n', nameLength);
        var actual = Render(Safe, (ref FastXmlWriter writer) =>
        {
            writer.WriteStartElement("root");
            for (int i = 0; i < depth; i++)
            {
                writer.WriteStartElement(prefix + i.ToString(CultureInfo.InvariantCulture));
            }

            writer.WriteText("leaf");
            for (int i = depth - 1; i >= 0; i--)
            {
                writer.WriteEndElement(prefix + i.ToString(CultureInfo.InvariantCulture));
            }

            writer.WriteEmptyElement("sibling");
            writer.WriteEndElement("root");
        }, 64);

        using var input = new MemoryStream(actual);
        var root = XElement.Load(input);
        Assert.Equal("sibling", root.Elements().Last().Name.LocalName);
        var node = root;
        for (int i = 0; i < depth; i++)
        {
            node = node.Elements().First();
            Assert.Equal(prefix + i.ToString(CultureInfo.InvariantCulture), node.Name.LocalName);
        }

        Assert.Equal("leaf", node.Value);
    }

    /// <summary>Validation must own its copy of a transient name after a call returns.</summary>
    [Fact]
    public void SafeWriteDoesNotRetainCallerNameSpan()
    {
        var actual = Render(Safe, static (ref FastXmlWriter writer) =>
        {
            Span<byte> name = stackalloc byte[4];
            "root"u8.CopyTo(name);
            writer.WriteStartElement(name);
            name.Fill((byte)'x');
            writer.WriteEndElement("root"u8);
        });
        AssertDocument("<root/>", actual);
    }
}
