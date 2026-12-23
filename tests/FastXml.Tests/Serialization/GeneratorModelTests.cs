using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Serialization.GeneratorFixture;

namespace FastXml.Tests.Serialization;

/// <summary>Compiles and executes generated consumers for supported model graphs.</summary>
public sealed class GeneratorModelTests
{
    /// <summary>Compiles the public field pattern used by schema-generated consumers, including mixed accessors.</summary>
    [Theory]
    [InlineData("public string FirstOrder;", "public bool FirstOrderSpecified;", "<FirstOrder>ABC</FirstOrder>")]
    [InlineData("public string FirstOrder = \"hidden\";", "public bool FirstOrderSpecified;", "")]
    [InlineData("public string FirstOrder;", "public bool FirstOrderSpecified { get; set; }", "<FirstOrder/>")]
    [InlineData("public string FirstOrder { get; set; }", "public bool FirstOrderSpecified;", "<FirstOrder>ABC</FirstOrder>")]
    [InlineData("public string FirstOrder = \"hidden\";", "public readonly bool FirstOrderSpecified;", "")]
    public void SpecifiedFields(string value, string flag, string content)
    {
        var input = Compile(CSharpSyntaxTree.ParseText($$"""
            using System.Xml.Serialization;
            [assembly: FastXml.FastXmlSerializable(typeof(OptionalOrder))]
            public class OptionalOrder
            {
                {{value}}
                [XmlIgnore] {{flag}}
            }
            """));
        new GeneratorFixture().Verify(input, ("OptionalOrder", $"<OptionalOrder>{content}</OptionalOrder>"));
    }

    /// <summary>A partial root uses a nested struct in both a nullable slot and a qualified list.</summary>
    [Fact]
    public void PartialRootSharesNestedStruct()
    {
        var root = CSharpSyntaxTree.ParseText("""
            using System.Xml.Serialization;
            [assembly: FastXml.FastXmlSerializable(typeof(Route))]
            [XmlRoot("route", Namespace = "urn:route")]
            public partial class Route
            {
                public struct Point { [XmlAttribute("x")] public int X; public int Y; }
                [XmlElement(Order = 1)] public Point? End;
            }
            """);
        var members = CSharpSyntaxTree.ParseText("""
            using System.Collections.Generic;
            using System.Xml.Serialization;
            public partial class Route
            {
                [XmlArray("path", Order = 0), XmlArrayItem("p", Namespace = "urn:points")]
                public List<Point> Steps { get; set; }
            }
            """);
        new GeneratorFixture().Verify(Compile(root, members), ("Route", """
            <route xmlns="urn:route" xmlns:p="urn:points">
              <path><p:p x="2"><p:Y>3</p:Y></p:p></path>
              <End x="4"><Y>5</Y></End>
            </route>
            """));
    }

    /// <summary>Two marked roots use the same subtypes through a discriminator and through item names.</summary>
    [Fact]
    public void AbstractRootAndPolymorphicArrayShareDescendants()
    {
        var input = Compile(CSharpSyntaxTree.ParseText("""
            using System.Xml.Serialization;
            [assembly: FastXml.FastXmlSerializable(typeof(Entry))]
            [assembly: FastXml.FastXmlSerializable(typeof(Catalog))]
            [XmlInclude(typeof(Book)), XmlInclude(typeof(Note))]
            public abstract class Entry { [XmlAttribute("id")] public int Id; }
            [XmlType("volume")] public sealed class Book : Entry { public int? Pages; }
            public sealed class Note : Entry { public string Text; }
            public sealed class Catalog
            {
                [XmlArrayItem("book", typeof(Book)), XmlArrayItem("note", typeof(Note))]
                public Entry[] Items;
            }
            """));
        new GeneratorFixture().Verify(input,
            ("Entry", $"""<Entry xmlns:i="{XmlSchemaInstance}" i:type="volume" id="1"><Pages>20</Pages></Entry>"""),
            ("Catalog", $"""
                <Catalog xmlns:i="{XmlSchemaInstance}">
                  <Items><note id="2"><Text>A &amp; B</Text></note><book id="3"><Pages i:nil="true"/></book></Items>
                </Catalog>
                """));
    }

    /// <summary>A self-reference through a list terminates at the leaves and preserves repeated siblings.</summary>
    [Fact]
    public void RecursiveChildrenReuseTheRootMapping()
    {
        var input = Compile(CSharpSyntaxTree.ParseText("""
            using System.Xml.Serialization;
            [assembly: FastXml.FastXmlSerializable(typeof(Node))]
            public sealed class Node
            {
                [XmlAttribute("id")] public int Id;
                [XmlElement("child")] public System.Collections.Generic.List<Node> Children;
            }
            """));
        new GeneratorFixture().Verify(input, ("Node", """
            <Node id="1"><child id="2"><child id="3"/></child><child id="4"/></Node>
            """));
    }

    /// <summary>A closed generic wrapper contains values with enum attributes and decimal text.</summary>
    [Fact]
    public void ClosedGenericListContainsTextAndAttributes()
    {
        var input = Compile(CSharpSyntaxTree.ParseText("""
            using System.Xml.Serialization;
            [assembly: FastXml.FastXmlSerializable(typeof(Invoice))]
            public enum Currency { [XmlEnum("eur")] Euro, [XmlEnum("usd")] Dollar }
            public class Price { [XmlAttribute] public Currency Unit; [XmlText] public decimal Amount; }
            public class Lines<T> { [XmlElement("line")] public T[] Items; }
            public class Invoice { public Lines<Price> Charges; }
            """));
        new GeneratorFixture().Verify(input, ("Invoice", """
            <Invoice><Charges><line Unit="eur">1.25</line><line Unit="usd">3</line></Charges></Invoice>
            """));
    }
}
