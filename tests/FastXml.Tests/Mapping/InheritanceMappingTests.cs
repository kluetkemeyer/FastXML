using System.Xml.Serialization;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;

namespace FastXml.Tests.Mapping;

/// <summary>Separates inherited state, overrides, type identity and explicit element choices.</summary>
public sealed class InheritanceMappingTests
{
    /// <summary>A concrete root includes state from its base before its own elements.</summary>
    [Fact]
    public void DerivedRootIncludesBaseMembers()
    {
        var result = Verify(new Product { Id = 7, Code = "A" }, "<Product><Id>7</Id><Code>A</Code></Product>");
        Assert.Equal(7, result.Id);
        Assert.Equal("A", result.Code);
    }

    /// <summary>All levels of a three-level hierarchy participate once.</summary>
    [Fact]
    public void GrandchildPreservesAllLevels()
    {
        var value = new StockItem { Id = 7, Code = "A", Count = 5 };
        var result = Verify(value, "<StockItem><Id>7</Id><Code>A</Code><Count>5</Count></StockItem>");
        Assert.Equal(7, result.Id);
        Assert.Equal("A", result.Code);
        Assert.Equal(5, result.Count);
    }

    /// <summary>An override with the same mapping represents a single slot.</summary>
    [Fact]
    public void OverrideIsMappedOnce()
    {
        var result = Verify(new Revision { Id = 9 }, "<Revision><Id>9</Id></Revision>");
        Assert.Equal(9, result.Id);
    }

    /// <summary>A known derived root uses its XML type identity and the declared root name.</summary>
    [Fact]
    public void AbstractRootUsesIncludedXmlType()
    {
        const string xml = $"""<shape xmlns:i="{XmlSchemaInstance}" xmlns:t="urn:shapes" i:type="t:disk" id="3"><t:Radius>4</t:Radius></shape>""";
        var result = Verify<Shape>(new Circle { Id = 3, Radius = 4 }, xml);
        var circle = Assert.IsType<Circle>(result);
        Assert.Equal(3, circle.Id);
        Assert.Equal(4, circle.Radius);
    }

    /// <summary>A member can select its subtype through the element name alone.</summary>
    [Fact]
    public void ElementChoiceSelectsConcreteType()
    {
        var value = new Drawing { Item = new Square { Id = 2, Side = 8 } };
        var result = Verify(value, """<Drawing><square id="2"><Side>8</Side></square></Drawing>""");
        var square = Assert.IsType<Square>(result.Item);
        Assert.Equal(2, square.Id);
        Assert.Equal(8, square.Side);
    }

    /// <summary>Different item names retain their concrete types and relative order.</summary>
    [Fact]
    public void HeterogeneousArrayPreservesOrder()
    {
        var value = new Gallery
        {
            Items = [new Square { Id = 1, Side = 6 }, new Circle { Id = 2, Radius = 3 }],
        };
        const string xml = """
            <Gallery><items><square id="1"><Side>6</Side></square><circle id="2"><Radius xmlns="urn:shapes">3</Radius></circle></items></Gallery>
            """;
        var result = Verify(value, xml);
        Assert.Equal(2, result.Items.Length);
        var square = Assert.IsType<Square>(result.Items[0]);
        Assert.Equal(1, square.Id);
        Assert.Equal(6, square.Side);
        var circle = Assert.IsType<Circle>(result.Items[1]);
        Assert.Equal(2, circle.Id);
        Assert.Equal(3, circle.Radius);
    }

    /// <summary>Knowing a subtype at a different member does not register it on the root.</summary>
    [Fact]
    public void UndeclaredDerivedRootFailsToWrite()
    {
        var serializer = new XmlSerializer(typeof(Shape));
        using var output = new MemoryStream();
        Assert.Throws<InvalidOperationException>(() => serializer.Serialize(output, new Square()));
    }

    /// <summary>An unknown XML type or an abstract type without a discriminator cannot be instantiated.</summary>
    [Theory]
    [InlineData("<shape />")]
    [InlineData($"""<shape xmlns:i="{XmlSchemaInstance}" i:type="disk" />""")]
    [InlineData($"""<shape xmlns:i="{XmlSchemaInstance}" xmlns:t="urn:shapes" i:type="t:unknown" />""")]
    public void UnresolvedAbstractRootFailsToRead(string xml)
    {
        Assert.Throws<InvalidOperationException>(() => Read<Shape>(xml));
    }

    /// <summary>Captures the reference writer's failure when only the included type has a namespace.</summary>
    [Fact]
    public void IncludedTypeWithDifferentNamespaceFailsOnReferenceWrite()
    {
        var serializer = new XmlSerializer(typeof(Symbol));
        using var output = new MemoryStream();
        var error = Assert.Throws<InvalidOperationException>(() => serializer.Serialize(output, new Dot()));
        Assert.IsType<InvalidOperationException>(error.InnerException);
    }

    /// <summary>A root whose XML type has no namespace.</summary>
    [XmlRoot("symbol")]
    [XmlInclude(typeof(Dot))]
    public abstract class Symbol;

    /// <summary>An included subtype in a different namespace.</summary>
    [XmlType("dot", Namespace = "urn:shapes")]
    public sealed class Dot : Symbol;

    /// <summary>Base class with a virtual member.</summary>
    public class Entity
    {
        /// <summary>Gets or sets the common identifier.</summary>
        public virtual int Id { get; set; }
    }

    /// <summary>First concrete extension.</summary>
    public class Product : Entity
    {
        /// <summary>Gets or sets the product code.</summary>
        public string? Code { get; set; }
    }

    /// <summary>Second concrete extension.</summary>
    public sealed class StockItem : Product
    {
        /// <summary>Gets or sets available stock.</summary>
        public int Count { get; set; }
    }

    /// <summary>Overrides an existing property.</summary>
    public sealed class Revision : Entity
    {
        /// <inheritdoc />
        public override int Id { get; set; }
    }

    /// <summary>Abstract document with one globally included concrete type.</summary>
    [XmlRoot("shape")]
    [XmlType(Namespace = "urn:shapes")]
    [XmlInclude(typeof(Circle))]
    public abstract class Shape
    {
        /// <summary>Gets or sets the inherited attribute.</summary>
        [XmlAttribute("id")]
        public int Id { get; set; }
    }

    /// <summary>A type with its own XML namespace.</summary>
    [XmlType("disk", Namespace = "urn:shapes")]
    public sealed class Circle : Shape
    {
        /// <summary>Gets or sets the radius.</summary>
        public int Radius { get; set; }
    }

    /// <summary>A subtype selected only at specific use sites.</summary>
    [XmlType(Namespace = "")]
    public sealed class Square : Shape
    {
        /// <summary>Gets or sets the side length.</summary>
        public int Side { get; set; }
    }

    /// <summary>A single polymorphic member.</summary>
    public sealed class Drawing
    {
        /// <summary>Gets or sets a shape selected by element name.</summary>
        [XmlElement("circle", typeof(Circle))]
        [XmlElement("square", typeof(Square))]
        public Shape? Item { get; set; }
    }

    /// <summary>A heterogeneous collection.</summary>
    public sealed class Gallery
    {
        /// <summary>Gets or sets explicitly named item types.</summary>
        [XmlArray("items")]
        [XmlArrayItem("circle", typeof(Circle))]
        [XmlArrayItem("square", typeof(Square))]
        public Shape[] Items { get; set; } = [];
    }
}
