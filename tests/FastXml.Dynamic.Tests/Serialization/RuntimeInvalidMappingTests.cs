using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Dynamic.Tests.Serialization;

/// <summary>Checks runtime rejection of unsupported model declarations.</summary>
public sealed class RuntimeInvalidMappingTests
{
    /// <summary>Unsupported mappings fail before either operation touches the stream.</summary>
    [Theory]
    [InlineData("[XmlElement(IsNullable = false)] public int? Number;")]
    [InlineData("[XmlElement(DataType = \"int\")] public int Number;")]
    [InlineData("public System.Collections.Generic.Dictionary<int, string> Items;")]
    [InlineData("public System.Collections.Generic.List<int> Items { get; }")]
    [InlineData("[XmlElement] private int Number;")]
    [InlineData("public int Number; public bool ShouldSerializeNumber() => false;")]
    [InlineData("[System.Flags] public enum Flags { A = 1, B = 2 } public Flags Value;")]
    [InlineData("public int Value; [XmlIgnore] public int ValueSpecified;")]
    [InlineData("public int Value; [XmlIgnore] public bool? ValueSpecified { get; set; }")]
    [InlineData("public int Value; [XmlIgnore] public bool ValueSpecified { get; private set; }")]
    [InlineData("public int Value; [XmlIgnore] public static bool ValueSpecified;")]
    [InlineData("[XmlElement(IsNullable = true)] public int Number;")]
    [InlineData("[XmlArrayItem(IsNullable = false)] public int?[] Values;")]
    [InlineData("[XmlElement(IsNullable = false)] public int?[] Values;")]
    [InlineData("[XmlAttribute] public int? Number;")]
    [InlineData("[XmlRoot(IsNullable = true)] public struct Point { public int X; } public Point Position;")]
    [InlineData("public enum Kind { A, B = 0 } public Kind Value;")]
    [InlineData("public enum Kind { A, [XmlEnum(\"A\")] B } public Kind Value;")]
    [InlineData("[XmlInclude(typeof(B))] public class A {} public class B {} public A Item;")]
    [InlineData("[XmlInclude(typeof(B))] public abstract class A {} [XmlType(Namespace = \"urn:b\")] public class B : A {} public A Item;")]
    [InlineData("public abstract class A {} public A Item;")]
    [InlineData("public class A {} public class B : A {} [XmlElement(\"x\", typeof(A)), XmlElement(\"x\", typeof(B))] public A Item;")]
    [InlineData("public class A {} public class B : A {} [XmlElement(\"x\", typeof(B)), XmlElement(\"y\", typeof(B))] public A Item;")]
    [InlineData("public class A {} public class B {} [XmlElement(\"x\", typeof(B))] public A Item;")]
    [InlineData("public int[,] Values { get; set; }")]
    [InlineData("public int[][] Values { get; set; }")]
    [InlineData("public class Box<T> { public T Item; } public Box<int>[] Values { get; set; }")]
    [InlineData("public class Tree<T> { public Tree<T[]> Child; } public Tree<int> Root;")]
    [InlineData("[XmlAttribute] public int[] Values { get; set; }")]
    [InlineData("[XmlArray, XmlElement] public int[] Values { get; set; }")]
    [InlineData("[XmlArrayItem(IsNullable = true)] public int[] Values { get; set; }")]
    [InlineData("public int Value { get; init; }")]
    [InlineData("public Sample(int value) { }")]
    [InlineData("[XmlAttribute, XmlElement] public int Value { get; set; }")]
    [InlineData("[XmlAttribute(\"xmlns\")] public string Text { get; set; }")]
    [InlineData("[XmlElement(\"bad\\\"name\")] public int Value { get; set; }")]
    [InlineData("[XmlElement(\"x\")] public int One { get; set; } [XmlElement(\"x\")] public int Two { get; set; }")]
    [InlineData("[XmlElement(Order = 0)] public int First; public int Second;")]
    [InlineData("[XmlElement(Order = 1)] public int First; [XmlArray(Order = 1)] public int[] Second;")]
    [InlineData("[XmlElement(Order = -1)] public int First;")]
    [InlineData("public class A {} public class B : A {} [XmlElement(\"x\", typeof(A), Order = 1), XmlElement(\"y\", typeof(B), Order = 2)] public A Item;")]
    [InlineData("[XmlElement(\"x\", Namespace = \"urn:n\")] public int First; [XmlElement(\"x\", Namespace = \"urn:n\")] public int Second;")]
    [InlineData("[XmlAttribute(\"x\", Namespace = \"urn:n\")] public int First; [XmlAttribute(\"x\", Namespace = \"urn:n\")] public int Second;")]
    [InlineData("[XmlElement(Namespace = \"http://www.w3.org/2000/xmlns/\")] public int First;")]
    [InlineData("public class Child { public int Value; [XmlElement(\"Value\", Namespace = \"urn:n\")] public int Other; } [XmlElement(Namespace = \"urn:n\")] public Child Nested;")]
    [InlineData("[XmlAttribute(\"nil\", Namespace = \"http://www.w3.org/2001/XMLSchema-instance\")] public bool Nil;")]
    [InlineData("[XmlElement(Namespace = \"bad\\u0001uri\")] public int Invalid;")]
    [InlineData("public readonly struct Fixed {} public Fixed First;")]
    public void InvalidModelsAreRejected(string body)
    {
        var syntax = CSharpSyntaxTree.ParseText($$"""
            using System.Xml.Serialization;
            public sealed class Sample { {{body}} }
            """);
        RuntimeModelFixture.VerifyInvalid(RuntimeModelFixture.Compile(syntax), "Sample");
    }

    /// <summary>Escaped identifiers and Unicode names survive runtime mapping.</summary>
    [Fact]
    public void ValidMemberNamesRoundTrip()
    {
        var syntax = CSharpSyntaxTree.ParseText("""
            using System.Xml.Serialization;
            public sealed class Sample { [XmlAttribute("é")] public int @event { get; set; } public long Count; }
            """);
        RuntimeModelFixture.Verify(RuntimeModelFixture.Compile(syntax), ("Sample", "<Sample é='7'><Count>3</Count></Sample>"));
    }
}
