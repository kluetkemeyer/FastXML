using System.Numerics;
using System.Xml.Serialization;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Mapping.MemberMappingTests;
using static FastXml.Tests.Serialization.GeneratedMappingFixture;
using static FastXml.Tests.Serialization.GeneratedMemberTests;

[assembly: FastXml.FastXmlSerializable(typeof(Pair))]
[assembly: FastXml.FastXmlSerializable(typeof(Qualified))]
[assembly: FastXml.FastXmlSerializable(typeof(Vector2))]
[assembly: FastXml.FastXmlSerializable(typeof(Point))]
[assembly: FastXml.FastXmlSerializable(typeof(Route))]
[assembly: FastXml.FastXmlSerializable(typeof(OrderedList))]
[assembly: FastXml.FastXmlSerializable(typeof(Reset))]
[assembly: FastXml.FastXmlSerializable(typeof(Choices))]

namespace FastXml.Tests.Serialization;

/// <summary>Checks ordered XML, expanded names and value-type assignments through generated code.</summary>
public sealed class GeneratedMemberTests
{
    /// <summary>Explicit order applies to both directions and permits omitted positions.</summary>
    [Fact]
    public void ExplicitOrder()
    {
        var result = CrossRead(new Pair { Second = 2, First = 1 }, "<Pair><First>1</First><Second>2</Second></Pair>");
        Assert.Equal(1, result.First);
        Assert.Equal(2, Decode<Pair>("<Pair><Second>2</Second></Pair>").Second);
        Assert.Throws<FastXmlSerializationException>(() => Decode<Pair>("<Pair><Second>2</Second><First>1</First></Pair>"));
    }

    /// <summary>The base block precedes sorted local members and contiguous flat items share one position.</summary>
    [Fact]
    public void OrderedInheritanceAndCollections()
    {
        var value = new OrderedList { Key = 1, Items = [3, 5], Tail = [7] };
        var result = CrossRead(value, "<OrderedList><Key>1</Key><i>3</i><i>5</i><Tail><int>7</int></Tail></OrderedList>");
        Assert.Equal(1, result.Key);
        Assert.Equal<int>([3, 5], result.Items);
        Assert.Equal(7, Assert.Single(result.Tail));
    }

    /// <summary>A completed position cannot be revisited through inheritance or repetition.</summary>
    [Theory]
    [InlineData("<OrderedList><i>3</i><Key>1</Key></OrderedList>")]
    [InlineData("<OrderedList><i>3</i><Tail/><i>5</i></OrderedList>")]
    public void OutOfOrderInputFails(string xml) =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<OrderedList>(xml));

    /// <summary>Names are identified by URI, local name and node kind.</summary>
    [Fact]
    public void QualifiedMembers()
    {
        var value = new Qualified { Id = 1, OtherId = 2, Name = "A", OtherName = "B" };
        var result = CrossRead(value, """<r:item xmlns:r="urn:one" xmlns:s="urn:two" id="1" s:id="2"><r:n>A</r:n><s:n>B</s:n></r:item>""");
        Assert.Equal(1, result.Id);
        Assert.Equal(2, result.OtherId);
        Assert.Equal("A", result.Name);
        Assert.Equal("B", result.OtherName);
    }

    /// <summary>Neither a matching prefix nor a matching local name authorizes a different URI.</summary>
    [Theory]
    [InlineData("<item xmlns='urn:one' xmlns:s='urn:other' s:id='2'/>")]
    [InlineData("<item xmlns='urn:one'><n xmlns='urn:other'>B</n></item>")]
    public void UnknownNamespaceFails(string xml) =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Qualified>(xml));

    /// <summary>An explicit empty namespace resets inherited bindings on flat and ordinary elements.</summary>
    [Fact]
    public void NamespaceReset()
    {
        var result = CrossRead(new Reset { Number = 1, Items = ["A"] },
            """<Reset xmlns="urn:one"><Number xmlns="">1</Number><i xmlns="">A</i></Reset>""");
        Assert.Equal(1, result.Number);
        Assert.Equal("A", Assert.Single(result.Items));
    }

    /// <summary>Choices with identical local names are distinguished by namespace.</summary>
    [Fact]
    public void QualifiedChoices()
    {
        var result = CrossRead(new Choices { Value = new Right() }, """<Choices><v xmlns="urn:right"/></Choices>""");
        Assert.IsType<Right>(result.Value);
        Assert.IsType<Left>(Decode<Choices>("<Choices><v xmlns='urn:left'/></Choices>").Value);
    }

    /// <summary>A framework struct maps writable fields and ignores computed members.</summary>
    [Fact]
    public void StructRootFields() =>
        Assert.Equal(new Vector2(5, 6), CrossRead(new Vector2(5, 6), "<Vector2><X>5</X><Y>6</Y></Vector2>"));

    /// <summary>Attributes and child elements mutate the same struct and nil roots are forbidden.</summary>
    [Fact]
    public void StructRootProperties()
    {
        var result = CrossRead(new Point { X = 4, Y = 7 }, """<Point x="4"><Y>7</Y></Point>""");
        Assert.Equal(4, result.X);
        Assert.Equal(7, result.Y);
        Assert.Throws<FastXmlSerializationException>(() => Decode<Point>($"<Point xmlns:i='{XmlSchemaInstance}' i:nil='true'/>"));
    }

    /// <summary>Struct members, nullable structs and arrays must keep their assigned values.</summary>
    [Fact]
    public void NestedStructs()
    {
        var point = new Point { X = 1, Y = 2 };
        var result = CrossRead(new Route { Start = point, Steps = [point] },
            $"""<Route xmlns:i="{XmlSchemaInstance}"><Start x="1"><Y>2</Y></Start><End i:nil="true"/><Steps><Point x="1"><Y>2</Y></Point></Steps></Route>""");
        Assert.Equal(point, result.Start);
        Assert.Null(result.End);
        Assert.Equal(point, Assert.Single(result.Steps));
        Assert.Equal(point, Decode<Route>("<Route><End x='1'><Y>2</Y></End></Route>").End);
    }

    /// <summary>The base sequence always comes first.</summary>
    public class Header
    {
        /// <summary>Gets or sets the header key.</summary>
        [XmlElement(Order = 9)]
        public int Key { get; set; }
    }

    /// <summary>Reversed declarations of two collection shapes.</summary>
    public sealed class OrderedList : Header
    {
        /// <summary>Gets or sets the wrapped suffix.</summary>
        [XmlArray(Order = 2)]
        public int[] Tail { get; set; } = [];

        /// <summary>Gets or sets the repeated prefix.</summary>
        [XmlElement("i", Order = 1)]
        public List<int> Items { get; set; } = [];
    }

    /// <summary>Unqualified content below a qualified root.</summary>
    [XmlRoot(Namespace = "urn:one")]
    public sealed class Reset
    {
        /// <summary>Gets or sets a number.</summary>
        [XmlElement(Namespace = "")]
        public int Number { get; set; }

        /// <summary>Gets or sets the flat items.</summary>
        [XmlElement("i", Namespace = "")]
        public string[] Items { get; set; } = [];
    }

    /// <summary>A base for local choices.</summary>
    public abstract class Side;

    /// <summary>The first alternative.</summary>
    public sealed class Left : Side;

    /// <summary>The second alternative.</summary>
    public sealed class Right : Side;

    /// <summary>One position with two namespace-qualified choices.</summary>
    public sealed class Choices
    {
        /// <summary>Gets or sets the selected side.</summary>
        [XmlElement("v", typeof(Left), Namespace = "urn:left", Order = 1)]
        [XmlElement("v", typeof(Right), Namespace = "urn:right", Order = 1)]
        public Side? Value { get; set; }
    }

    /// <summary>A mutable value with separate attribute and element assignments.</summary>
    public struct Point
    {
        /// <summary>Gets or sets the horizontal coordinate.</summary>
        [XmlAttribute("x")]
        public int X { get; set; }

        /// <summary>Gets or sets the vertical coordinate.</summary>
        public int Y { get; set; }
    }

    /// <summary>A nested value and a collection of values.</summary>
    public sealed class Route
    {
        /// <summary>Gets or sets the mandatory start.</summary>
        public Point Start { get; set; }

        /// <summary>Gets or sets the optional endpoint.</summary>
        public Point? End { get; set; }

        /// <summary>Gets or sets the intermediate points.</summary>
        public Point[] Steps { get; set; } = [];
    }
}
