using System.Text;
using System.Xml.Serialization;
using FastXml.Fixtures;
using FastXml.Tests.Mapping;
using Xunit;
using static FastXml.Tests.Mapping.CollectionMappingTests;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Serialization.GeneratedMappingFixture;

[assembly: FastXml.FastXmlSerializable(typeof(Numbers))]
[assembly: FastXml.FastXmlSerializable(typeof(Playlist))]
[assembly: FastXml.FastXmlSerializable(typeof(Tags))]
[assembly: FastXml.FastXmlSerializable(typeof(Slots))]
[assembly: FastXml.FastXmlSerializable(typeof(Line))]
[assembly: FastXml.FastXmlSerializable(typeof(Order))]
[assembly: FastXml.FastXmlSerializable(typeof(Group<Group<int>>))]
[assembly: FastXml.FastXmlSerializable(typeof(PresenceMappingTests.Batch))]
[assembly: FastXml.FastXmlSerializable(typeof(InvalidMappingTests.Link))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Tests.Serialization.GeneratedCollectionTests.Chain))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Tests.Serialization.GeneratedCollectionTests.OptionalLine))]

namespace FastXml.Tests.Serialization;

/// <summary>Executes generated mappings for the collection reference fixtures.</summary>
public sealed class GeneratedCollectionTests
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Member names replace the nested model's own document root.</summary>
    [Fact]
    public void NestedAmountPreservesAttributeAndText()
    {
        var line = new Line { Cost = new Amount { Currency = "EUR", Value = 2.50m } };
        var result = CrossRead(line, """<Line><Cost currency="EUR">2.50</Cost></Line>""");
        Assert.Equal(2.50m, result.Cost?.Value);
        Assert.Equal("EUR", result.Cost?.Currency);
        Assert.Null(CrossRead(new Line(), "<Line/>").Cost);
    }

    /// <summary>A nil object clears a constructor default while an omitted member keeps it.</summary>
    [Fact]
    public void NullableObjectHonorsExplicitNil()
    {
        var result = CrossRead(new OptionalLine { Item = null },
            $"""<OptionalLine xmlns:i="{XmlSchemaInstance}"><Item i:nil="true"/></OptionalLine>""");
        Assert.Null(result.Item);
        Assert.NotNull(Decode<OptionalLine>("<OptionalLine/>").Item);
        Assert.Throws<FastXmlSerializationException>(() =>
            Decode<OptionalLine>($"<OptionalLine xmlns:i='{XmlSchemaInstance}'><Item i:nil='true'><Cost/></Item></OptionalLine>"));
    }

    /// <summary>An oversized array fails before writing any of its items.</summary>
    [Fact]
    public void OversizedArrayFailsBeforeIteration()
    {
        var numbers = new Numbers { Values = new int[1_000_001] };
        using var buffer = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(buffer, numbers, _compact));
        Assert.DoesNotContain("<int", Encoding.UTF8.GetString(buffer.ToArray()), StringComparison.Ordinal);
    }

    /// <summary>Missing, empty and populated arrays retain different meanings.</summary>
    [Fact]
    public void ArrayPreservesPresenceAndDuplicates()
    {
        Assert.Null(CrossRead(new Numbers(), "<Numbers/>").Values);
        Assert.Empty(Assert.IsType<int[]>(CrossRead(new Numbers { Values = [] }, "<Numbers><Values/></Numbers>").Values));
        var result = CrossRead(new Numbers { Values = [4, 3, 4] }, "<Numbers><Values><int>4</int><int>3</int><int>4</int></Values></Numbers>");
        Assert.NotNull(result.Values);
        Assert.Equal<int>([4, 3, 4], result.Values);
    }

    /// <summary>Custom item names and escaped strings survive a wrapper.</summary>
    [Fact]
    public void NamedListRoundTrips()
    {
        var result = CrossRead(new Playlist { Titles = ["A&B", "B"] },
            "<Playlist><songs><song>A&amp;B</song><song>B</song></songs></Playlist>");
        Assert.Equal<string>(["A&B", "B"], result.Titles);
    }

    /// <summary>Unwrapped lists use repeated sibling elements.</summary>
    [Fact]
    public void FlatListRoundTrips()
    {
        var result = CrossRead(new Tags { Values = ["a", "b"] }, "<Tags><tag>a</tag><tag>b</tag></Tags>");
        Assert.Equal<string>(["a", "b"], result.Values);
        Assert.Empty(CrossRead(new Tags(), "<Tags/>").Values);
    }

    /// <summary>Null items, empty strings and populated slots retain their indices.</summary>
    [Fact]
    public void NullableItemsRoundTrip()
    {
        var result = CrossRead(new Slots { Values = [null, "", "x"] },
            $"""<Slots xmlns:i="{XmlSchemaInstance}"><Values><slot i:nil="true"/><slot/><slot>x</slot></Values></Slots>""");
        Assert.Collection(result.Values, Assert.Null, item => Assert.Equal("", item), item => Assert.Equal("x", item));
    }

    /// <summary>A nil wrapper replaces an initialized array while absence preserves it.</summary>
    [Fact]
    public void NullableWrapperRoundTrips()
    {
        var result = CrossRead(new PresenceMappingTests.Batch { Items = null },
            $"""<Batch xmlns:s="{XmlSchemaInstance}"><Items s:nil="true"/></Batch>""");
        Assert.Null(result.Items);
        Assert.Equal(1, Assert.Single(Decode<PresenceMappingTests.Batch>("<Batch/>").Items!));
    }

    /// <summary>Nested closed generics retain an empty group.</summary>
    [Fact]
    public void NestedGenericGroupsRoundTrip()
    {
        var value = new Group<Group<int>> { Items = [new() { Items = [2, 4] }, new()] };
        var result = CrossRead(value, "<group><item><item>2</item><item>4</item></item><item/></group>");
        Assert.Equal(2, result.Items.Count);
        Assert.Equal<int>([2, 4], result.Items[0].Items);
        Assert.Empty(result.Items[1].Items);
    }

    /// <summary>Qualified item names and inherited child namespaces are matched by URI.</summary>
    [Fact]
    public void NamespacedOrderRoundTrips()
    {
        var value = new Order
        {
            Id = 9,
            Lines =
            [
                new Line { Cost = new Amount { Value = 1.5m, Currency = "EUR" } },
                new Line { Cost = new Amount { Value = 8m, Currency = "USD" } },
            ]
        };
        var result = CrossRead(value, """
            <order xmlns="urn:orders" xmlns:l="urn:lines" id="9">
              <lines>
                <l:line><l:Cost currency="EUR">1.5</l:Cost></l:line>
                <l:line><l:Cost currency="USD">8</l:Cost></l:line>
              </lines>
            </order>
            """);
        Assert.Equal(9, result.Id);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal("EUR", result.Lines[0].Cost?.Currency);
        Assert.Equal(8m, result.Lines[1].Cost?.Value);
    }

    /// <summary>Repeated singleton wrappers, unknown children and invalid values are rejected.</summary>
    [Theory]
    [InlineData("<Numbers><Values/><Values/></Numbers>")]
    [InlineData("<Numbers><Values><other/></Values></Numbers>")]
    [InlineData("<Numbers><Values unexpected='1'/></Numbers>")]
    [InlineData("<Numbers><Values><int>oops</int></Values></Numbers>")]
    [InlineData("<Numbers><Values><int xmlns='urn:other'>1</int></Values></Numbers>")]
    public void InvalidSequencesFail(string xml)
    {
        Assert.Throws<FastXmlSerializationException>(() => Decode<Numbers>(xml));
    }

    /// <summary>Recursive type discovery terminates and only active object cycles fail.</summary>
    [Fact]
    public void RecursiveObjectsRejectCycles()
    {
        var link = new InvalidMappingTests.Link { Next = new InvalidMappingTests.Link() };
        Assert.NotNull(CrossRead(link, "<Link><Next/></Link>").Next);
        link.Next.Next = link;
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, link));
    }

    /// <summary>A child shared by two branches is written twice, with no identity tracking on read.</summary>
    [Fact]
    public void SharedReferencesAndFlatArrays()
    {
        var book = new Book { Id = 7, Title = "A" };
        var shelf = new BookShelf { Featured = book, Books = [book], Sections = [2, 1, 2] };
        var copy = CrossRead(shelf, """
            <shelf>
              <featured id="7"><title>A</title><price>0</price><available>false</available></featured>
              <books><book id="7"><title>A</title><price>0</price><available>false</available></book></books>
              <section>2</section><section>1</section><section>2</section>
            </shelf>
            """);
        Assert.Equal(7, copy.Featured?.Id);
        Assert.NotSame(copy.Featured, Assert.Single(copy.Books));
        Assert.Equal<int>([2, 1, 2], copy.Sections);
    }

    /// <summary>Separate flat occurrences may be interleaved with other members.</summary>
    [Fact]
    public void FlatArrayAccumulatesAcrossSiblingMembers()
    {
        var shelf = Decode<BookShelf>("<shelf><section>5</section><books/><section>8</section></shelf>");
        Assert.Equal<int>([5, 8], shelf.Sections);
    }

    /// <summary>A null item cannot disappear from a non-nillable collection.</summary>
    [Fact]
    public void NonNullableItemsRejectNull()
    {
        var shelf = new BookShelf { Books = [null!] };
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, shelf));
        Assert.Throws<FastXmlSerializationException>(() =>
            Decode<BookShelf>($"<shelf xmlns:i='{XmlSchemaInstance}'><books><book i:nil='true'/></books></shelf>"));
    }

    /// <summary>Only the current path participates in cycle detection across sequence items.</summary>
    [Fact]
    public void RecursiveCollectionAllowsSharedSiblingsAndRejectsCycles()
    {
        var child = new Chain();
        var root = new Chain { Children = [child, child] };
        var result = CrossRead(root, "<Chain><node/><node/></Chain>");
        Assert.Equal(2, result.Children.Count);
        child.Children.Add(root);
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, root));
    }

    /// <summary>The 128th element is allowed and the next nested node is rejected in both directions.</summary>
    [Fact]
    public void RecursiveDepthIsBounded()
    {
        var root = new InvalidMappingTests.Link();
        var tail = root;
        for (int i = 1; i < 128; i++)
        {
            tail = tail.Next = new InvalidMappingTests.Link();
        }

        using var buffer = new MemoryStream();
        FastStaticXmlSerializer.Serialize(buffer, root, _compact);
        string xml = Encoding.UTF8.GetString(buffer.ToArray());
        Assert.NotNull(Decode<InvalidMappingTests.Link>(xml));
        tail.Next = new InvalidMappingTests.Link();
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, root));
        Assert.Throws<FastXmlSerializationException>(() =>
            Decode<InvalidMappingTests.Link>(xml.Replace("<Next/>", "<Next><Next/></Next>", StringComparison.Ordinal)));
    }

    /// <summary>An initialized object member that can be cleared explicitly.</summary>
    public sealed class OptionalLine
    {
        /// <summary>Gets or sets the optional line.</summary>
        [XmlElement(IsNullable = true)]
        public Line? Item { get; set; } = new();
    }

    /// <summary>Recursive sequence used to exercise the active path.</summary>
    public sealed class Chain
    {
        /// <summary>Gets or sets the child nodes.</summary>
        [XmlElement("node")]
        public List<Chain> Children { get; set; } = [];
    }
}
