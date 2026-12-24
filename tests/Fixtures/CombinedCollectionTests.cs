using System.Xml.Linq;
using System.Xml.Serialization;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Checks adjacent sequences independently in the registered and runtime test assemblies.</summary>
public sealed partial class CombinedCollectionTests
{
    private const string _instance = "http://www.w3.org/2001/XMLSchema-instance";

    // Compile the public field pattern as a consumer, just like the generator model tests.
    private const string _members = """
        public class MixedMembers
        {
            public int[] Numbers;
            public System.Collections.Generic.List<string> Labels;
            public Entry[] Rows;
            public System.Collections.Generic.List<Entry> Notes;
            public System.DateTime[] Times { get; set; }
            public System.Collections.Generic.List<bool> Flags { get; set; }
            public Entry[] Items { get; set; }
            public System.Collections.Generic.List<Entry> Extras { get; set; }
        }

        public class Entry
        {
            [System.Xml.Serialization.XmlAttribute]
            public int Id { get; set; }
        }
        """;

    private const string _xml = """
        <MixedMembers>
          <Numbers><int>7</int><int>-2</int><int>7</int></Numbers>
          <Labels><string>b</string><string>a</string><string>b</string></Labels>
          <Rows><Entry Id="41"/><Entry Id="39"/></Rows>
          <Notes><Entry Id="53"/><Entry Id="51"/></Notes>
          <Times><dateTime>2024-03-01T12:34:56Z</dateTime><dateTime>2024-02-29T12:34:56Z</dateTime><dateTime>2024-03-01T12:34:56Z</dateTime></Times>
          <Flags><boolean>true</boolean><boolean>false</boolean></Flags>
          <Items><Entry Id="65"/><Entry Id="61"/></Items>
          <Extras><Entry Id="79"/><Entry Id="73"/></Extras>
        </MixedMembers>
        """;

    /// <summary>FastXML replaces initialized lists on presence, whereas the framework can append to them.</summary>
    [Fact]
    public void WrapperPresenceControlsInitializerReplacement()
    {
        var missing = GraphFixture.Decode<Defaults>("<Defaults/>");
        Assert.Equal([17], Assert.IsType<int[]>(missing.Values));
        Assert.Equal([23], missing.Codes);

        var nil = GraphFixture.Decode<Defaults>($"""
            <Defaults xmlns:i="{_instance}"><Values i:nil="true"/><Codes i:nil="true"/></Defaults>
            """);
        Assert.Null(nil.Values);
        Assert.Null(nil.Codes);

        var empty = GraphFixture.Decode<Defaults>("<Defaults><Values/><Codes/></Defaults>");
        Assert.Empty(Assert.IsType<int[]>(empty.Values));
        Assert.Empty(Assert.IsType<List<int>>(empty.Codes));

        var mixed = GraphFixture.Decode<Defaults>($"""
            <Defaults xmlns:i="{_instance}"><Values i:nil="true"/><Codes><int>9</int></Codes></Defaults>
            """);
        Assert.Null(mixed.Values);
        Assert.Equal([9], mixed.Codes);
    }

    /// <summary>Only the null wrapper carries a nil marker, even when both wrappers lack children.</summary>
    [Fact]
    public void NullAndEmptyWrappersHaveDistinctMarkup()
    {
        using var output = new MemoryStream();
        GraphSerializer.Serialize(output, new Defaults { Values = null, Codes = [] });
        output.Position = 0;
        var root = XElement.Load(output);
        Assert.Equal("Defaults", root.Name);
        Assert.Collection(root.Elements(),
            values =>
            {
                Assert.Equal("Values", values.Name);
                Assert.Equal("true", values.Attribute(XNamespace.Get(_instance) + "nil")?.Value);
                Assert.Empty(values.Nodes());
            },
            codes =>
            {
                Assert.Equal("Codes", codes.Name);
                Assert.Null(codes.Attribute(XNamespace.Get(_instance) + "nil"));
                Assert.Empty(codes.Nodes());
            });
    }

    /// <summary>Each item selects its own included type even when every item is derived.</summary>
    [Fact]
    public void IncludedTypesStayAtTheirDeclaredPositions()
    {
        var model = new Inventory
        {
            Mixed = [new Entry { Id = 1 }, new Marked { Id = 2, Tag = "x" }, new Entry { Id = 3 }],
            Specialized = [new Marked { Id = 4, Tag = "y" }, new Marked { Id = 5, Tag = "z" }],
        };
        var copy = GraphFixture.CrossRead(model, $"""
            <Inventory xmlns:i="{_instance}">
              <Mixed><Entry Id="1"/><Entry i:type="Marked" Id="2" Tag="x"/><Entry Id="3"/></Mixed>
              <Specialized><Entry i:type="Marked" Id="4" Tag="y"/><Entry i:type="Marked" Id="5" Tag="z"/></Specialized>
            </Inventory>
            """);
        Assert.Collection(copy.Mixed,
            item => Assert.Equal(1, Assert.IsType<Entry>(item).Id),
            item => AssertMarked(item, 2, "x"),
            item => Assert.Equal(3, Assert.IsType<Entry>(item).Id));
        Assert.Collection(copy.Specialized,
            item => AssertMarked(item, 4, "y"),
            item => AssertMarked(item, 5, "z"));
    }

    /// <summary>Explicit names bind a closed generic root and the items in its list.</summary>
    [Fact]
    public void ClosedGenericCollectionUsesExplicitNames()
    {
        var model = new Batch<Entry> { Rows = [new() { Id = 8 }, new() { Id = 6 }] };
        var copy = GraphFixture.CrossRead(model, """<batch><Rows><row Id="8"/><row Id="6"/></Rows></batch>""");
        Assert.Equal([8, 6], copy.Rows.Select(row => row.Id));
    }

    /// <summary>The flat reader leaves the first different sibling for exactly one assignment.</summary>
    [Fact]
    public void OrderedItemsStopBeforeTheFollowingSibling()
    {
        var model = new Sequence { Start = 13, Values = [4, 2, 4], End = 19 };
        var copy = GraphFixture.CrossRead(model,
            "<Sequence><Start>13</Start><v>4</v><v>2</v><v>4</v><End>19</End></Sequence>");
        Assert.Equal(13, copy.Start);
        Assert.Equal([4, 2, 4], copy.Values);
        Assert.Equal(19, copy.End);
        Assert.Equal(1, copy.Assignments);
    }

    /// <summary>Checks both inherited and derived attributes at a known item position.</summary>
    private static void AssertMarked(Entry item, int id, string tag)
    {
        var marked = Assert.IsType<Marked>(item);
        Assert.Equal(id, marked.Id);
        Assert.Equal(tag, marked.Tag);
    }

    /// <summary>Distinct defaults expose missing, cleared and replaced wrappers.</summary>
    public sealed class Defaults
    {
        /// <summary>Initialized array.</summary>
        [XmlArray(IsNullable = true)]
        public int[]? Values { get; set; } = [17];

        /// <summary>Initialized list.</summary>
        [XmlArray(IsNullable = true)]
        public List<int>? Codes { get; set; } = [23];
    }

    /// <summary>Both wrappers declare the same base item type.</summary>
    public sealed class Inventory
    {
        /// <summary>Base and derived items.</summary>
        public Entry[] Mixed { get; set; } = [];

        /// <summary>Only derived items.</summary>
        public List<Entry> Specialized { get; set; } = [];
    }

    /// <summary>Identifiable collection element with one permitted subtype.</summary>
    [XmlInclude(typeof(Marked))]
    public class Entry
    {
        /// <summary>Item identity.</summary>
        [XmlAttribute]
        public int Id { get; set; }
    }

    /// <summary>Included element carrying additional data.</summary>
    public sealed class Marked : Entry
    {
        /// <summary>Subtype marker.</summary>
        [XmlAttribute]
        public string? Tag { get; set; }
    }

    /// <summary>Named collection owner closed over the entry type.</summary>
    [XmlRoot("batch")]
    [XmlType("entryBatch")]
    public sealed class Batch<T>
    {
        /// <summary>Named items.</summary>
        [XmlArrayItem("row")]
        public List<T> Rows { get; set; } = [];
    }

    /// <summary>Declared out of order to require explicit XML ordering.</summary>
    public sealed class Sequence
    {
        /// <summary>Trailing sibling.</summary>
        [XmlElement(Order = 2)]
        public int End
        {
            get;
            set
            {
                Assignments++;
                field = value;
            }
        }

        /// <summary>Repeated middle elements.</summary>
        [XmlElement("v", Order = 1)]
        public List<int> Values { get; set; } = [];

        /// <summary>Leading sibling.</summary>
        [XmlElement(Order = 0)]
        public int Start { get; set; }

        /// <summary>Number of trailing setter calls.</summary>
        [XmlIgnore]
        public int Assignments { get; private set; }
    }
}
