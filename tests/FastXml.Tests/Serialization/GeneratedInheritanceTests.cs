using System.Xml.Serialization;
using Xunit;
using static FastXml.Tests.Mapping.InheritanceMappingTests;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Serialization.GeneratedInheritanceTests;
using static FastXml.Tests.Serialization.GeneratedMappingFixture;

[assembly: FastXml.FastXmlSerializable(typeof(Shape))]
[assembly: FastXml.FastXmlSerializable(typeof(Drawing))]
[assembly: FastXml.FastXmlSerializable(typeof(Gallery))]
[assembly: FastXml.FastXmlSerializable(typeof(Row))]
[assembly: FastXml.FastXmlSerializable(typeof(BaseRecord))]
[assembly: FastXml.FastXmlSerializable(typeof(Page))]
[assembly: FastXml.FastXmlSerializable(typeof(Report))]

namespace FastXml.Tests.Serialization;

/// <summary>Checks type identity and the scope of each permitted subtype.</summary>
public sealed class GeneratedInheritanceTests
{
    /// <summary>A QName is resolved using the current prefix bindings.</summary>
    [Fact]
    public void AbstractRootUsesIncludedType()
    {
        const string xml = $"""<shape xmlns:i="{XmlSchemaInstance}" xmlns:t="urn:shapes" i:type="t:disk" id="3"><t:Radius>4</t:Radius></shape>""";
        var circle = Assert.IsType<Circle>(CrossRead<Shape>(new Circle { Id = 3, Radius = 4 }, xml));
        Assert.Equal(3, circle.Id);
        Assert.Equal(4, circle.Radius);
    }

    /// <summary>Member choices preserve inherited attributes without an additional type marker.</summary>
    [Fact]
    public void MemberChoiceUsesItsOwnName()
    {
        var result = CrossRead(new Drawing { Item = new Square { Id = 2, Side = 8 } },
            """<Drawing><square id="2"><Side>8</Side></square></Drawing>""");
        Assert.Equal(8, Assert.IsType<Square>(result.Item).Side);
    }

    /// <summary>Wrapped items retain order, inherited attributes and type-specific namespaces.</summary>
    [Fact]
    public void WrappedChoicesPreserveOrder()
    {
        var result = CrossRead(new Gallery { Items = [new Square { Id = 1, Side = 6 }, new Circle { Id = 2, Radius = 3 }] },
            """<Gallery><items><square id="1"><Side>6</Side></square><circle id="2"><Radius xmlns="urn:shapes">3</Radius></circle></items></Gallery>""");
        Assert.Equal(6, Assert.IsType<Square>(result.Items[0]).Side);
        Assert.Equal(3, Assert.IsType<Circle>(result.Items[1]).Radius);
    }

    /// <summary>Flat choices share one sequence builder.</summary>
    [Fact]
    public void FlatChoicesPreserveOrder()
    {
        var row = CrossRead(new Row { Items = [new Circle { Radius = 1 }, new Square { Side = 2 }] },
            """<Row><disk id="0"><Radius xmlns="urn:shapes">1</Radius></disk><box id="0"><Side>2</Side></box></Row>""");
        Assert.Collection(row.Items, item => Assert.IsType<Circle>(item), item => Assert.IsType<Square>(item));
    }

    /// <summary>A concrete base can represent itself or its explicitly included subtype.</summary>
    [Fact]
    public void ConcreteBaseAndDerivedDocument()
    {
        Assert.IsType<BaseRecord>(CrossRead(new BaseRecord { Id = 2 }, "<BaseRecord><Id>2</Id></BaseRecord>"));
        var result = CrossRead<BaseRecord>(new Entry { Id = 3, Text = "a" },
            $"""<BaseRecord xmlns:i="{XmlSchemaInstance}" i:type="Entry"><Id>3</Id><Text>a</Text></BaseRecord>""");
        Assert.Equal("a", Assert.IsType<Entry>(result).Text);
    }

    /// <summary>Nested objects use the declared member name and an included type.</summary>
    [Fact]
    public void NestedIncludedType()
    {
        var page = CrossRead(new Page { Item = new Entry { Id = 2 } },
            $"""<Page xmlns:i="{XmlSchemaInstance}"><Item i:type="Entry"><Id>2</Id></Item></Page>""");
        Assert.IsType<Entry>(page.Item);
    }

    /// <summary>Flat children use the XML type namespace even when the document root is unqualified.</summary>
    [Fact]
    public void FlatItemsUseTypeNamespace()
    {
        var report = CrossRead(new Report { Items = [1] }, """<Report><item xmlns="urn:items">1</item></Report>""");
        Assert.Equal(1, Assert.Single(report.Items));
    }

    /// <summary>Local alternatives never grant permission on the root.</summary>
    [Fact]
    public void UnknownRuntimeTypeFailsBeforeRoot()
    {
        using var buffer = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize<Shape>(buffer, new Square()));
        Assert.Equal(0, buffer.Length);
    }

    /// <summary>The declared type is the only source of type names trusted on input.</summary>
    [Theory]
    [InlineData("<shape/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' i:type=''/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' i:type=':disk'/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' i:type='t:'/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' i:type='disk'/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' i:type='unbound:disk'/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' xmlns:t='urn:other' i:type='t:disk'/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' xmlns:t='urn:shapes' i:type='t:unknown'/>")]
    [InlineData($"<shape xmlns:i='{XmlSchemaInstance}' xmlns:t='urn:shapes' i:type='t:disk:extra'/>")]
    public void InvalidDiscriminatorFails(string xml)
    {
        Assert.Throws<FastXmlSerializationException>(() => Decode<Shape>(xml));
    }

    /// <summary>Alternative names share one singleton position and cannot redirect to another type.</summary>
    [Theory]
    [InlineData("<Drawing><square/><circle/></Drawing>")]
    [InlineData("<Drawing><other/></Drawing>")]
    [InlineData($"<Drawing xmlns:i='{XmlSchemaInstance}'><square i:type='disk'/></Drawing>")]
    public void InvalidChoiceFails(string xml)
    {
        Assert.Throws<FastXmlSerializationException>(() => Decode<Drawing>(xml));
    }

    /// <summary>A type with its own element namespace.</summary>
    [XmlType(Namespace = "urn:items")]
    public sealed class Report
    {
        /// <summary>Gets or sets the repeated items.</summary>
        [XmlElement("item")]
        public int[] Items { get; set; } = [];
    }

    /// <summary>A local flat sequence of shapes.</summary>
    public sealed class Row
    {
        /// <summary>Gets or sets the shapes in order.</summary>
        [XmlElement("disk", Type = typeof(Circle))]
        [XmlElement("box", Type = typeof(Square))]
        public List<Shape> Items { get; set; } = [];
    }

    /// <summary>A concrete base document.</summary>
    [XmlInclude(typeof(Entry))]
    public class BaseRecord
    {
        /// <summary>Gets or sets the shared key.</summary>
        public int Id { get; set; }
    }

    /// <summary>A record with additional content.</summary>
    public sealed class Entry : BaseRecord
    {
        /// <summary>Gets or sets the entry text.</summary>
        public string? Text { get; set; }
    }

    /// <summary>A model that introduces a record by its member name.</summary>
    public sealed class Page
    {
        /// <summary>Gets or sets the nested record.</summary>
        public BaseRecord? Item { get; set; }
    }
}
