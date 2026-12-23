using System.Numerics;
using System.Xml.Serialization;
using Xunit;
using static FastXml.Dynamic.Tests.Mapping.MappingFixture;
using static FastXml.Dynamic.Tests.Serialization.RuntimeMappingFixture;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Isolates member discovery, naming, content and order.</summary>
public sealed class MemberMappingTests
{
    /// <summary>Unannotated classes and properties keep their CLR names.</summary>
    [Fact]
    public void DefaultPropertyUsesMemberName()
    {
        var result = CrossRead(new Label { Name = "A & B" }, "<Label><Name>A &amp; B</Name></Label>");
        Assert.Equal("A & B", result.Name);
    }

    /// <summary>A mutable public field is mapped like a property.</summary>
    [Fact]
    public void PublicFieldIsAnElement()
    {
        var result = CrossRead(new Vector2(5, 6), "<Vector2><X>5</X><Y>6</Y></Vector2>");
        Assert.Equal(5, result.X);
        Assert.Equal(6, result.Y);
    }

    /// <summary>The root name is independent of the CLR class name.</summary>
    [Fact]
    public void RootNameIsExplicit()
    {
        Assert.NotNull(CrossRead(new Marker(), "<marker />"));
    }

    /// <summary>A type name supplies the fallback root name when XmlRoot is absent.</summary>
    [Fact]
    public void TypeNameSuppliesDefaultRoot()
    {
        Assert.NotNull(CrossRead(new TypedMarker(), "<token />"));
    }

    /// <summary>Separate element and attribute lookup tables permit equal expanded names.</summary>
    [Fact]
    public void AttributeAndElementMayShareName()
    {
        var result = CrossRead(new DualName { Code = 2, Value = 3 }, """<DualName id="2"><id>3</id></DualName>""");
        Assert.Equal(2, result.Code);
        Assert.Equal(3, result.Value);
    }

    /// <summary>A computed scalar has no input slot and is omitted in both directions.</summary>
    [Fact]
    public void GetterOnlyScalarIsSkipped()
    {
        var result = CrossRead(new Computed { Value = 3 }, "<Computed><Value>3</Value></Computed>");
        Assert.Equal(6, result.DoubleValue);
    }

    /// <summary>Element names can differ from property names.</summary>
    [Fact]
    public void ElementNameIsExplicit()
    {
        var result = CrossRead(new Renamed { Name = "X" }, "<Renamed><label>X</label></Renamed>");
        Assert.Equal("X", result.Name);
    }

    /// <summary>An attribute is escaped and restored as a scalar.</summary>
    [Fact]
    public void AttributeUsesConfiguredName()
    {
        var result = CrossRead(new Key { Value = "a\"&" }, """<Key id="a&quot;&amp;" />""");
        Assert.Equal("a\"&", result.Value);
    }

    /// <summary>Ignored state stays local in both directions.</summary>
    [Fact]
    public void IgnoredMemberRetainsInitializer()
    {
        Assert.Equal("local", CrossRead(new Cache { State = "changed" }, "<Cache />").State);
        Assert.Throws<FastXmlSerializationException>(() => Decode<Cache>("<Cache><State>incoming</State></Cache>"));
    }

    /// <summary>Text content has no child wrapper.</summary>
    [Fact]
    public void TextPreservesSignificantWhitespace()
    {
        var result = CrossRead(new Caption { Value = "  Ä & 字 " }, "<Caption>  Ä &amp; 字 </Caption>");
        Assert.Equal("  Ä & 字 ", result.Value);
    }

    /// <summary>Explicit order takes precedence over declaration order.</summary>
    [Fact]
    public void ExplicitOrderControlsSequence()
    {
        var result = CrossRead(new Pair { Second = 2, First = 1 }, "<Pair><First>1</First><Second>2</Second></Pair>");
        Assert.Equal(1, result.First);
        Assert.Equal(2, result.Second);
    }

    /// <summary>Namespace URIs distinguish equal local names independently of prefixes.</summary>
    [Fact]
    public void NamespacesDisambiguateElementsAndAttributes()
    {
        const string xml = """<r:item xmlns:r="urn:one" xmlns:s="urn:two" id="1" s:id="2"><r:n>A</r:n><s:n>B</s:n></r:item>""";
        var result = CrossRead(new Qualified { Id = 1, OtherId = 2, Name = "A", OtherName = "B" }, xml);
        Assert.Equal(1, result.Id);
        Assert.Equal(2, result.OtherId);
        Assert.Equal("A", result.Name);
        Assert.Equal("B", result.OtherName);
    }

    /// <summary>A conventional property.</summary>
    public sealed class Label
    {
        /// <summary>Gets or sets the visible label.</summary>
        public string? Name { get; set; }
    }

    /// <summary>An empty document with a custom root.</summary>
    [XmlRoot("marker")]
    public sealed class Marker;

    /// <summary>An XML type with no explicit root mapping.</summary>
    [XmlType("token")]
    public sealed class TypedMarker;

    /// <summary>Two XML node kinds with the same name.</summary>
    public sealed class DualName
    {
        /// <summary>Gets or sets the identifier attribute.</summary>
        [XmlAttribute("id")]
        public int Code { get; set; }

        /// <summary>Gets or sets the identifier element.</summary>
        [XmlElement("id")]
        public int Value { get; set; }
    }

    /// <summary>A stored value and a derived scalar.</summary>
    public sealed class Computed
    {
        /// <summary>Gets or sets the stored number.</summary>
        public int Value { get; set; }

        /// <summary>Gets the computed number.</summary>
        public int DoubleValue => Value * 2;
    }

    /// <summary>A renamed child.</summary>
    public sealed class Renamed
    {
        /// <summary>Gets or sets the label.</summary>
        [XmlElement("label")]
        public string? Name { get; set; }
    }

    /// <summary>A single attribute.</summary>
    public sealed class Key
    {
        /// <summary>Gets or sets the identifier.</summary>
        [XmlAttribute("id")]
        public string? Value { get; set; }
    }

    /// <summary>Local state with an initializer.</summary>
    public sealed class Cache
    {
        /// <summary>Gets or sets the ignored value.</summary>
        [XmlIgnore]
        public string State { get; set; } = "local";
    }

    /// <summary>A text-only element.</summary>
    public sealed class Caption
    {
        /// <summary>Gets or sets the text.</summary>
        [XmlText]
        public string? Value { get; set; }
    }

    /// <summary>Two members declared in reverse wire order.</summary>
    public sealed class Pair
    {
        /// <summary>Gets or sets the last value.</summary>
        [XmlElement(Order = 1)]
        public int Second { get; set; }

        /// <summary>Gets or sets the first value.</summary>
        [XmlElement(Order = 0)]
        public int First { get; set; }
    }

    /// <summary>Equal local names in different namespaces.</summary>
    [XmlRoot("item", Namespace = "urn:one")]
    public sealed class Qualified
    {
        /// <summary>Gets or sets the unqualified identifier.</summary>
        [XmlAttribute("id")]
        public int Id { get; set; }

        /// <summary>Gets or sets the qualified identifier.</summary>
        [XmlAttribute("id", Namespace = "urn:two")]
        public int OtherId { get; set; }

        /// <summary>Gets or sets the name in the root namespace.</summary>
        [XmlElement("n")]
        public string? Name { get; set; }

        /// <summary>Gets or sets the alternate name.</summary>
        [XmlElement("n", Namespace = "urn:two")]
        public string? OtherName { get; set; }
    }
}
