using System.Xml.Serialization;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Exercises the same combined mappings through each test project's serializer.</summary>
public sealed partial class CombinedModelTests
{
    /// <summary>Checks distinct named tokens across member kinds and underlying widths.</summary>
    [Fact]
    public void EnumFieldsAndPropertiesPreserveBothWidths()
    {
        VerifyWidths("""
            public enum State : short { Low = short.MinValue, High = short.MaxValue }
            public enum Priority : int { Low = int.MinValue, High = int.MaxValue }
            public class Widths
            {
                public State ShortField;
                public Priority IntField;
                public State ShortProperty { get; set; }
                public Priority IntProperty { get; set; }
            }
            """, """
            <Widths>
              <ShortField>Low</ShortField><IntField>High</IntField>
              <ShortProperty>High</ShortProperty><IntProperty>Low</IntProperty>
            </Widths>
            """);
    }

    /// <summary>Checks that present values survive assignment into a nullable mutable struct.</summary>
    [Fact]
    public void PresentMembersReplaceInitializers()
    {
        var copy = GraphFixture.CrossRead(new Reading
        {
            StateCode = State.Low,
            Rank = Priority.Low,
            Count = -4,
            Position = new Point { X = 3, Y = -8 },
        }, """
            <Reading><StateCode>low</StateCode><Rank>Low</Rank><Count>-4</Count>
              <Position><X>3</X><Y>-8</Y></Position>
            </Reading>
            """);

        Assert.Equal(State.Low, copy.StateCode);
        Assert.Equal(Priority.Low, copy.Rank);
        Assert.Equal(-4, copy.Count);
        Assert.Equal(3, copy.Position?.X);
        Assert.Equal(-8, copy.Position?.Y);
    }

    /// <summary>Zero values must overwrite nonzero defaults and remain present.</summary>
    [Fact]
    public void ZeroMembersArePresent()
    {
        var copy = GraphFixture.CrossRead(new Reading
        {
            StateCode = State.None,
            Rank = Priority.None,
            Count = 0,
            Position = new Point(),
        }, """
            <Reading><StateCode>None</StateCode><Rank>None</Rank><Count>0</Count>
              <Position><X>0</X><Y>0</Y></Position>
            </Reading>
            """);

        Assert.Equal(State.None, copy.StateCode);
        Assert.Equal(Priority.None, copy.Rank);
        Assert.Equal(0, copy.Count);
        Assert.Equal(0, copy.Position?.X);
        Assert.Equal(0, copy.Position?.Y);
    }

    /// <summary>Missing input retains initializers even though writing them produces explicit elements.</summary>
    [Fact]
    public void OmittedMembersKeepInitializers()
    {
        const string xml = "<Reading/>";
        var reference = CombinedReference.Read<Reading>(xml);
        foreach (var copy in new[] { reference, GraphFixture.Decode<Reading>(xml) })
        {
            Assert.Equal(State.High, copy.StateCode);
            Assert.Equal(Priority.High, copy.Rank);
            Assert.Equal(7, copy.Count);
            Assert.Equal(1, copy.Position?.X);
            Assert.Equal(2, copy.Position?.Y);
        }
    }

    /// <summary>Explicit nil clears each nullable initializer.</summary>
    [Fact]
    public void NilMembersClearInitializers()
    {
        var copy = GraphFixture.CrossRead(new Reading { Rank = null, Count = null, Position = null }, """
            <Reading xmlns:i="http://www.w3.org/2001/XMLSchema-instance">
              <StateCode>High</StateCode><Rank i:nil="true"/><Count i:nil="true"/><Position i:nil="true"/>
            </Reading>
            """);

        Assert.Equal(State.High, copy.StateCode);
        Assert.Null(copy.Rank);
        Assert.Null(copy.Count);
        Assert.Null(copy.Position);
    }

    /// <summary>Checks scalar properties alongside an ordered list with duplicates.</summary>
    [Fact]
    public void BatchRestoresEveryMember()
    {
        var copy = GraphFixture.CrossRead(new Batch
        {
            Name = "A&B",
            Size = 3,
            Rank = Priority.High,
            Values = [4, 0, 4],
        }, """
            <Batch><Name>A&amp;B</Name><Size>3</Size><Rank>High</Rank>
              <Values><int>4</int><int>0</int><int>4</int></Values>
            </Batch>
            """);

        Assert.Equal("A&B", copy.Name);
        Assert.Equal(3, copy.Size);
        Assert.Equal(Priority.High, copy.Rank);
        Assert.Equal<int>([4, 0, 4], copy.Values);
    }

    /// <summary>Exact leaf content requires a single inherited enum token.</summary>
    [Fact]
    public void DerivedLabelWritesEnumTextOnce()
    {
        var copy = GraphFixture.CrossRead(new StateLabel { Value = State.Low, Id = 5 },
            """<StateLabel Id="5">low</StateLabel>""");
        Assert.Equal(State.Low, copy.Value);
        Assert.Equal(5, copy.Id);
    }

    /// <summary>Exact leaf content requires a single inherited numeric value.</summary>
    [Fact]
    public void DerivedLabelWritesNumericTextOnce()
    {
        var copy = GraphFixture.CrossRead(new NumberLabel { Value = -17, Id = 6 },
            """<NumberLabel Id="6">-17</NumberLabel>""");
        Assert.Equal(-17, copy.Value);
        Assert.Equal(6, copy.Id);
    }

    /// <summary>A signed 16-bit state.</summary>
    public enum State : short
    {
        /// <summary>Minimum value with a custom token.</summary>
        [XmlEnum("low")]
        Low = short.MinValue,
        /// <summary>Zero state.</summary>
        None = 0,
        /// <summary>Maximum state.</summary>
        High = short.MaxValue,
    }

    /// <summary>A signed 32-bit priority.</summary>
    public enum Priority : int
    {
        /// <summary>Minimum priority.</summary>
        Low = int.MinValue,
        /// <summary>Zero priority.</summary>
        None = 0,
        /// <summary>Maximum priority.</summary>
        High = int.MaxValue,
    }

    /// <summary>Mutable coordinates.</summary>
    public struct Point
    {
        /// <summary>Horizontal position.</summary>
        public int X { get; set; }
        /// <summary>Vertical position.</summary>
        public int Y { get; set; }
    }

    /// <summary>A reading with nonzero defaults.</summary>
    public sealed class Reading
    {
        /// <summary>Current state.</summary>
        public State StateCode { get; set; } = State.High;
        /// <summary>Optional priority.</summary>
        public Priority? Rank { get; set; } = Priority.High;
        /// <summary>Optional count.</summary>
        public int? Count { get; set; } = 7;
        /// <summary>Optional coordinates.</summary>
        public Point? Position { get; set; } = new Point { X = 1, Y = 2 };
    }

    /// <summary>A named sequence with scalar metadata.</summary>
    public sealed class Batch
    {
        /// <summary>Batch name.</summary>
        public string? Name { get; set; }
        /// <summary>Declared size.</summary>
        public int Size { get; set; }
        /// <summary>Batch priority.</summary>
        public Priority Rank { get; set; }
        /// <summary>Ordered samples.</summary>
        public List<int> Values { get; set; } = [];
    }

    /// <summary>Supplies inherited enum text.</summary>
    public class StateText
    {
        /// <summary>State token.</summary>
        [XmlText]
        public State Value { get; set; }
    }

    /// <summary>Adds an attribute to enum content.</summary>
    public sealed class StateLabel : StateText
    {
        /// <summary>Label identifier.</summary>
        [XmlAttribute]
        public int Id { get; set; }
    }

    /// <summary>Supplies inherited numeric text.</summary>
    public class NumberText
    {
        /// <summary>Signed number.</summary>
        [XmlText]
        public int Value { get; set; }
    }

    /// <summary>Adds an attribute to numeric content.</summary>
    public sealed class NumberLabel : NumberText
    {
        /// <summary>Label identifier.</summary>
        [XmlAttribute]
        public int Id { get; set; }
    }
}
