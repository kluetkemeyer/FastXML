using System.Xml.Serialization;
using Xunit;
using static FastXml.Dynamic.Tests.Mapping.MappingFixture;
using static FastXml.Dynamic.Tests.Serialization.RuntimeMappingFixture;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Isolates collection shape and presence before combining nested models.</summary>
public sealed class CollectionMappingTests
{
    /// <summary>A default array uses the member wrapper and XML primitive item name.</summary>
    [Fact]
    public void ArrayPreservesOrderAndDuplicates()
    {
        var result = CrossRead(new Numbers { Values = [3, 1, 3] }, "<Numbers><Values><int>3</int><int>1</int><int>3</int></Values></Numbers>");
        Assert.NotNull(result.Values);
        Assert.Equal<int>([3, 1, 3], result.Values);
    }

    /// <summary>The default null array omits its wrapper.</summary>
    [Fact]
    public void MissingArrayStaysNull()
    {
        Assert.Null(CrossRead(new Numbers(), "<Numbers />").Values);
    }

    /// <summary>An empty wrapper allocates an empty array.</summary>
    [Fact]
    public void EmptyArrayHasWrapper()
    {
        var result = CrossRead(new Numbers { Values = [] }, "<Numbers><Values /></Numbers>");
        Assert.NotNull(result.Values);
        Assert.Empty(result.Values);
    }

    /// <summary>Wrapped lists allow independent wrapper and item names.</summary>
    [Fact]
    public void ListUsesCustomNames()
    {
        var result = CrossRead(new Playlist { Titles = ["A", "B"] }, "<Playlist><songs><song>A</song><song>B</song></songs></Playlist>");
        Assert.Equal<string>(["A", "B"], result.Titles);
    }

    /// <summary>XmlElement produces a flat list of repeated elements.</summary>
    [Fact]
    public void FlatListOmitsWrapper()
    {
        var result = CrossRead(new Tags { Values = ["a", "b"] }, "<Tags><tag>a</tag><tag>b</tag></Tags>");
        Assert.Equal<string>(["a", "b"], result.Values);
    }

    /// <summary>Zero flat items leave the initialized list empty.</summary>
    [Fact]
    public void FlatListCanBeEmpty()
    {
        Assert.Empty(CrossRead(new Tags(), "<Tags />").Values);
    }

    /// <summary>Explicit nil slots preserve the positions of later items.</summary>
    [Fact]
    public void NilItemPreservesIndex()
    {
        const string xml = $"""<Slots xmlns:i="{XmlSchemaInstance}"><Values><slot i:nil="true"/><slot/><slot>x</slot></Values></Slots>""";
        var result = CrossRead(new Slots { Values = [null, "", "x"] }, xml);
        Assert.Collection(result.Values, Assert.Null, item => Assert.Equal("", item), item => Assert.Equal("x", item));
    }

    /// <summary>A nested object uses the member name even when its own root is different.</summary>
    [Fact]
    public void NestedRootDoesNotRenameMember()
    {
        var value = new Line { Cost = new Amount { Currency = "EUR", Value = 2.5m } };
        var result = CrossRead(value, """<Line><Cost currency="EUR">2.5</Cost></Line>""");
        Assert.NotNull(result.Cost);
        Assert.Equal("EUR", result.Cost.Currency);
        Assert.Equal(2.5m, result.Cost.Value);
    }

    /// <summary>Two closed generic levels preserve both item and group boundaries.</summary>
    [Fact]
    public void NestedGenericListsRetainEmptyGroup()
    {
        var value = new Group<Group<int>> { Items = [new() { Items = [1, 2] }, new()] };
        var result = CrossRead(value, "<group><item><item>1</item><item>2</item></item><item /></group>");
        Assert.Equal(2, result.Items.Count);
        Assert.Equal<int>([1, 2], result.Items[0].Items);
        Assert.Empty(result.Items[1].Items);
    }

    /// <summary>Wrapper, item and content namespaces are resolved independently in a nested order.</summary>
    [Fact]
    public void NamespacedOrderContainsRepeatedLinesAndAmounts()
    {
        var order = new Order
        {
            Id = 15,
            Lines =
            [
                new Line { Cost = new Amount { Currency = "EUR", Value = 2.5m } },
                new Line { Cost = new Amount { Currency = "USD", Value = 7m } },
            ],
        };
        const string xml = """
            <order xmlns="urn:orders" xmlns:l="urn:lines" id="15">
              <lines>
                <l:line><l:Cost currency="EUR">2.5</l:Cost></l:line>
                <l:line><l:Cost currency="USD">7</l:Cost></l:line>
              </lines>
            </order>
            """;
        var result = CrossRead(order, xml);
        Assert.Equal(15, result.Id);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("EUR", result.Lines[0].Cost?.Currency);
        Assert.Equal(2.5m, result.Lines[0].Cost?.Value);
        Assert.Equal("USD", result.Lines[1].Cost?.Currency);
        Assert.Equal(7m, result.Lines[1].Cost?.Value);
    }

    /// <summary>A default array.</summary>
    public sealed class Numbers
    {
        /// <summary>Gets or sets the optional array.</summary>
        public int[]? Values { get; set; }
    }

    /// <summary>A named list wrapper.</summary>
    public sealed class Playlist
    {
        /// <summary>Gets or sets the ordered titles.</summary>
        [XmlArray("songs")]
        [XmlArrayItem("song")]
        public List<string> Titles { get; set; } = [];
    }

    /// <summary>Unwrapped repeated elements.</summary>
    public sealed class Tags
    {
        /// <summary>Gets or sets the tags.</summary>
        [XmlElement("tag")]
        public List<string> Values { get; set; } = [];
    }

    /// <summary>A sequence of optional values.</summary>
    public sealed class Slots
    {
        /// <summary>Gets or sets position-sensitive entries.</summary>
        [XmlArrayItem("slot", IsNullable = true)]
        public string?[] Values { get; set; } = [];
    }

    /// <summary>A reusable generic container.</summary>
    [XmlRoot("group")]
    public sealed class Group<T>
    {
        /// <summary>Gets or sets the group members.</summary>
        [XmlElement("item")]
        public List<T> Items { get; set; } = [];
    }

    /// <summary>A document with a separate namespace for its line items.</summary>
    [XmlRoot("order", Namespace = "urn:orders")]
    public sealed class Order
    {
        /// <summary>Gets or sets the order number.</summary>
        [XmlAttribute("id")]
        public int Id { get; set; }

        /// <summary>Gets or sets the ordered lines.</summary>
        [XmlArray("lines")]
        [XmlArrayItem("line", Namespace = "urn:lines")]
        public List<Line> Lines { get; set; } = [];
    }

    /// <summary>A nested reference.</summary>
    public sealed class Line
    {
        /// <summary>Gets or sets the line cost.</summary>
        public Amount? Cost { get; set; }
    }

    /// <summary>A decimal with currency metadata.</summary>
    [XmlRoot("amount")]
    public sealed class Amount
    {
        /// <summary>Gets or sets the currency.</summary>
        [XmlAttribute("currency")]
        public string? Currency { get; set; }

        /// <summary>Gets or sets the numeric amount.</summary>
        [XmlText]
        public decimal Value { get; set; }
    }
}
