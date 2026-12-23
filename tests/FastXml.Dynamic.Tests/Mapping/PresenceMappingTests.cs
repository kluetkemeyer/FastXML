using System.Xml.Serialization;
using Xunit;
using static FastXml.Dynamic.Tests.Mapping.MappingFixture;
using static FastXml.Dynamic.Tests.Serialization.RuntimeMappingFixture;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Distinguishes missing, empty, nil and populated members.</summary>
public sealed class PresenceMappingTests
{
    /// <summary>A missing member leaves the object's initializer in effect.</summary>
    [Fact]
    public void OmittedNullLeavesInitializer()
    {
        // Reading the omitted value restores the initializer. Both writers must then emit it.
        var result = CrossRead(new Note { Value = null }, "<Note />", afterRead: "<Note><Value>initial</Value></Note>");
        Assert.Equal("initial", result.Value);
    }

    /// <summary>An empty element overwrites the initializer with an empty string.</summary>
    [Fact]
    public void EmptyElementIsEmptyString()
    {
        var result = CrossRead(new Note { Value = "" }, "<Note><Value /></Note>");
        Assert.Equal("", result.Value);
    }

    /// <summary>Explicit nil clears the initial text.</summary>
    [Fact]
    public void NilClearsReference()
    {
        var result = CrossRead(new Message { Value = null }, $"""<Message xmlns:i="{XmlSchemaInstance}"><Value i:nil="true"/></Message>""");
        Assert.Null(result.Value);
    }

    /// <summary>A nullable number defaults to an explicit nil representation.</summary>
    [Fact]
    public void NullableNumberCanBeNil()
    {
        var result = CrossRead(new Score(), $"""<Score xmlns:i="{XmlSchemaInstance}"><Value i:nil="true"/></Score>""");
        Assert.Null(result.Value);
    }

    /// <summary>A zero is distinct from a missing number.</summary>
    [Fact]
    public void NullableNumberCanBeZero()
    {
        var result = CrossRead(new Score { Value = 0 }, "<Score><Value>0</Value></Score>");
        Assert.Equal(0, result.Value);
    }

    /// <summary>Null attributes disappear entirely.</summary>
    [Fact]
    public void NullAttributeIsAbsent()
    {
        Assert.Null(CrossRead(new Tag(), "<Tag />").Code);
    }

    /// <summary>An empty attribute stays present.</summary>
    [Fact]
    public void EmptyAttributeIsPresent()
    {
        Assert.Equal("", CrossRead(new Tag { Code = "" }, """<Tag Code="" />""").Code);
    }

    /// <summary>A nullable document root can represent a null object.</summary>
    [Fact]
    public void NilRootReturnsNull()
    {
        Assert.Null(CrossRead<Message?>(null, $"""<Message xmlns:i="{XmlSchemaInstance}" i:nil="true" />"""));
    }

    /// <summary>A nillable wrapper preserves null independently of its item policy.</summary>
    [Fact]
    public void NilWrapperClearsArray()
    {
        const string xml = $"""<Batch xmlns:i="{XmlSchemaInstance}"><Items i:nil="true" /></Batch>""";
        Assert.Null(CrossRead(new Batch { Items = null }, xml).Items);
    }

    /// <summary>An array with an explicit nil wrapper policy.</summary>
    public sealed class Batch
    {
        /// <summary>Gets or sets the entire array.</summary>
        [XmlArray(IsNullable = true)]
        public int[]? Items { get; set; } = [1];
    }

    /// <summary>Optional text with an initial value.</summary>
    public sealed class Note
    {
        /// <summary>Gets or sets the optional text.</summary>
        [XmlElement(IsNullable = false)]
        public string? Value { get; set; } = "initial";
    }

    /// <summary>Explicitly nillable text and root.</summary>
    [XmlRoot(IsNullable = true)]
    public sealed class Message
    {
        /// <summary>Gets or sets text that can be cleared.</summary>
        [XmlElement(IsNullable = true)]
        public string? Value { get; set; } = "initial";
    }

    /// <summary>A nullable value type.</summary>
    public sealed class Score
    {
        /// <summary>Gets or sets the score.</summary>
        public int? Value { get; set; }
    }

    /// <summary>An optional attribute.</summary>
    public sealed class Tag
    {
        /// <summary>Gets or sets the code.</summary>
        [XmlAttribute]
        public string? Code { get; set; }
    }
}
