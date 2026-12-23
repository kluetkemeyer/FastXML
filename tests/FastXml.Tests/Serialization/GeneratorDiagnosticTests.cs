using System.Reflection;
using System.Xml.Serialization;
using FastXml.SourceGenerator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Tests.Serialization;

/// <summary>Compiles synthetic declarations to exercise generator failures without breaking the test build.</summary>
public sealed class GeneratorDiagnosticTests
{
    private static readonly MetadataReference[] _references =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Xml.ReaderWriter").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location),
        MetadataReference.CreateFromFile(typeof(XmlRootAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(FastXmlSerializableAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(FastXmlWriter).Assembly.Location)
    ];

    /// <summary>Unsupported mappings fail at a source location before any partial serializer is emitted.</summary>
    [Theory]
    [InlineData("[XmlElement(IsNullable = false)] public int? Number;")]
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
    public void InvalidModelsReportDiagnostic(string body)
    {
        var result = Generate(body);
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal("FXM001", error.Id);
        Assert.True(error.Location.IsInSource);
        Assert.Empty(result.GeneratedTrees);
    }

    /// <summary>Repeated attributes report the conflicting registration.</summary>
    [Fact]
    public void DuplicateRegistrationIsDiagnosed()
    {
        var result = Generate("", "[assembly: FastXmlSerializable(typeof(Sample))]");
        Assert.Equal("FXM001", Assert.Single(result.Diagnostics).Id);
        Assert.Single(result.GeneratedTrees);
    }

    /// <summary>Escaped identifiers and Unicode names compile with deterministic source text.</summary>
    [Fact]
    public void ValidMemberNamesAreDeterministic()
    {
        const string body = "[XmlAttribute(\"é\")] public int @event { get; set; } public long Count;";
        var first = Generate(body);
        var second = Generate(body);
        Assert.Empty(first.Diagnostics);
        Assert.Equal(Assert.Single(first.GeneratedTrees).ToString(), Assert.Single(second.GeneratedTrees).ToString());
    }

    /// <summary>Runs the actual generator and verifies that the resulting compilation is valid C#.</summary>
    private static GeneratorDriverRunResult Generate(string body, string marker = "")
    {
        var syntax = CSharpSyntaxTree.ParseText($$"""
            using FastXml;
            using System.Xml.Serialization;
            [assembly: FastXmlSerializable(typeof(Sample))]
            {{marker}}
            public sealed class Sample { {{body}} }
            """);
        var compilation = CSharpCompilation.Create("ModelTests", [syntax], _references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new FastXmlSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        Assert.DoesNotContain(output.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        return driver.GetRunResult();
    }
}
