using System.Xml.Serialization;
using Xunit;

namespace FastXml.Fixtures.TypeNames;

/// <summary>Exercises the same model names in the static registry and the unregistered runtime cache.</summary>
public sealed class TypeNameTests
{
    /// <summary>Resolves each short name independently before and after mapping both in a single graph.</summary>
    [Fact]
    public void SameShortNameKeepsSeparateRootsAndFlatItems()
    {
        var first = new First.Item { Value = 11 };
        var second = new Second.Item { Value = 22 };
        Assert.Equal(11, GraphFixture.CrossRead(first, "<FirstItem><Value>11</Value></FirstItem>").Value);
        Assert.Equal(22, GraphFixture.CrossRead(second, "<SecondItem><Value>22</Value></SecondItem>").Value);

        var pair = new Pair { A = [first, new() { Value = 33 }], B = [second] };
        var copy = GraphFixture.CrossRead(pair,
            "<Pair><A><Value>11</Value></A><A><Value>33</Value></A><B><Value>22</Value></B></Pair>");
        Assert.Collection(copy.A,
            item => Assert.Equal(11, Assert.IsType<First.Item>(item).Value),
            item => Assert.Equal(33, Assert.IsType<First.Item>(item).Value));
        Assert.Equal(22, Assert.IsType<Second.Item>(Assert.Single(copy.B)).Value);

        Assert.Equal(44, GraphFixture.Decode<Second.Item>("<SecondItem><Value>44</Value></SecondItem>").Value);
        Assert.Equal(55, GraphFixture.Decode<First.Item>("<FirstItem><Value>55</Value></FirstItem>").Value);
    }

    /// <summary>Preserves the default root and member names across multi-byte UTF-8 reads.</summary>
    [Fact]
    public void UnicodeIdentifiersSupplyExactDefaultNames()
    {
        var copy = GraphFixture.CrossRead(new Größe { Höhe = 17 }, "<Größe><Höhe>17</Höhe></Größe>");
        Assert.Equal(17, copy.Höhe);
    }

    /// <summary>Combines two flat sequences with identically named CLR item types.</summary>
    public sealed class Pair
    {
        /// <summary>Gets or sets items from the first namespace.</summary>
        [XmlElement]
        public First.Item[] A { get; set; } = [];

        /// <summary>Gets or sets items from the second namespace.</summary>
        [XmlElement]
        public Second.Item[] B { get; set; } = [];
    }

    /// <summary>Uses the CLR identifiers directly without XML name overrides.</summary>
    public sealed class Größe
    {
        /// <summary>Gets or sets the height.</summary>
        public int Höhe { get; set; }
    }
}
