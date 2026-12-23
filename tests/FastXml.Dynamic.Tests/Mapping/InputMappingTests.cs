using Xunit;
using static FastXml.Dynamic.Tests.Serialization.RuntimeMappingFixture;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Checks runtime reader failures and strict handling of unknown content.</summary>
public sealed class InputMappingTests
{
    /// <summary>Invalid integer forms fail instead of silently assigning a default.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("2147483648")]
    public void InvalidIntegerFailsConversion(string text)
    {
        Assert.Throws<FastXmlSerializationException>(() => Decode<Number>($"<Number><Value>{text}</Value></Number>"));
    }

    /// <summary>An unrecognized enum token cannot become the default enum value.</summary>
    [Fact]
    public void UnknownEnumNameFails()
    {
        Assert.Throws<FastXmlSerializationException>(() =>
            Decode<ScalarMappingTests.Scalar<ScalarMappingTests.Status>>("<scalar><Value>unknown</Value></scalar>"));
    }

    /// <summary>Both the root local name and its namespace have to match.</summary>
    [Theory]
    [InlineData("<number />")]
    [InlineData("""<Number xmlns="urn:other" />""")]
    public void WrongRootIsRejected(string xml)
    {
        Assert.Throws<FastXmlSerializationException>(() => Decode<Number>(xml));
    }

    /// <summary>The runtime reader rejects a DTD or incomplete document.</summary>
    [Theory]
    [InlineData("<!DOCTYPE Number><Number />")]
    [InlineData("<Number><Value>1</Value>")]
    [InlineData("<Number><Value>1</Number>")]
    public void InvalidDocumentFailsParsing(string xml)
    {
        Assert.Throws<FastXmlSerializationException>(() => Decode<Number>(xml));
    }

    /// <summary>Unexpected attributes and elements are rejected in strict mode.</summary>
    [Theory]
    [InlineData("<Number extra='1'><Value>2</Value></Number>")]
    [InlineData("<Number><other><Value>9</Value></other><Value>2</Value></Number>")]
    public void UnknownContentIsRejected(string xml) =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Number>(xml));

    /// <summary>A repeated singleton is ambiguous and must be rejected.</summary>
    [Fact]
    public void DuplicateSingletonIsRejected() =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Number>("<Number><Value>1</Value><Value>2</Value></Number>"));

    /// <summary>A single integer isolates reader behavior.</summary>
    public sealed class Number
    {
        /// <summary>Gets or sets the only known value.</summary>
        public int Value { get; set; }
    }
}
