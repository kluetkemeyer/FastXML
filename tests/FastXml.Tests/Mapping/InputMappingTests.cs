using System.Xml;
using System.Xml.Serialization;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;

namespace FastXml.Tests.Mapping;

/// <summary>Characterizes reference input failures and unknown-content handling.</summary>
public sealed class InputMappingTests
{
    /// <summary>Invalid integer forms fail instead of silently assigning a default.</summary>
    [Theory]
    [InlineData("", typeof(FormatException))]
    [InlineData("1.2", typeof(FormatException))]
    [InlineData("2147483648", typeof(OverflowException))]
    public void InvalidIntegerFailsConversion(string text, Type cause)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read<Number>($"<Number><Value>{text}</Value></Number>"));
        Assert.IsType(cause, error.InnerException);
    }

    /// <summary>An unrecognized enum token cannot become the default enum value.</summary>
    [Fact]
    public void UnknownEnumNameFails()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Read<ScalarMappingTests.Scalar<ScalarMappingTests.Status>>("<scalar><Value>unknown</Value></scalar>"));
    }

    /// <summary>Both the root local name and its namespace have to match.</summary>
    [Theory]
    [InlineData("<number />")]
    [InlineData("""<Number xmlns="urn:other" />""")]
    public void WrongRootIsRejected(string xml)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read<Number>(xml));
        Assert.IsType<InvalidOperationException>(error.InnerException);
    }

    /// <summary>The protected reference reader rejects a DTD or incomplete document.</summary>
    [Theory]
    [InlineData("<!DOCTYPE Number><Number />")]
    [InlineData("<Number><Value>1</Value>")]
    [InlineData("<Number><Value>1</Number>")]
    public void InvalidDocumentFailsParsing(string xml)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read<Number>(xml));
        Assert.IsType<XmlException>(error.InnerException);
    }

    /// <summary>Unknown subtrees cannot supply values for known siblings.</summary>
    [Fact]
    public void UnknownContentIsReportedAndSkipped()
    {
        var elements = 0;
        var attributes = 0;
        var events = new XmlDeserializationEvents
        {
            OnUnknownElement = (_, _) => elements++,
            OnUnknownAttribute = (_, _) => attributes++,
        };
        const string xml = """<Number extra="1"><other><Value>9</Value></other><Value>2</Value></Number>""";
        var result = Read<Number>(xml, events);
        Assert.Equal(2, result.Value);
        Assert.Equal(1, elements);
        Assert.Equal(1, attributes);
    }

    /// <summary>The reference treats a second singleton as unknown and keeps the first value.</summary>
    [Fact]
    public void DuplicateSingletonIsReportedAsUnknown()
    {
        var duplicates = 0;
        var events = new XmlDeserializationEvents { OnUnknownElement = (_, _) => duplicates++ };
        var result = Read<Number>("<Number><Value>1</Value><Value>2</Value></Number>", events);
        Assert.Equal(1, result.Value);
        Assert.Equal(1, duplicates);
    }

    /// <summary>A single integer isolates reader behavior.</summary>
    public sealed class Number
    {
        /// <summary>Gets or sets the only known value.</summary>
        public int Value { get; set; }
    }
}
