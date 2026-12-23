using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Serialization.GeneratorFixture;

namespace FastXml.Tests.Serialization;

/// <summary>Exercises edits on the same Roslyn driver using only the consumer's input trees.</summary>
public sealed class GeneratorIncrementalTests
{
    private const string _marker = "[assembly: FastXml.FastXmlSerializable(typeof(Sample))]";
    private const string _model = "public class Sample { public int Value; }";
    private const string _xml = "<Sample><Value>7</Value></Sample>";

    /// <summary>Identical inputs reuse Roslyn's previous output step.</summary>
    [Fact]
    public void UnchangedCompilationUsesCachedOutput()
    {
        var fixture = new GeneratorFixture();
        var input = Compile(CSharpSyntaxTree.ParseText(_marker + _model));
        var first = fixture.Verify(input, ("Sample", _xml));
        var second = fixture.Verify(input, ("Sample", _xml));
        var outputs = second.TrackedOutputSteps.Values.SelectMany(steps => steps).SelectMany(step => step.Outputs);
        Assert.NotEmpty(outputs);
        Assert.All(outputs, output => Assert.Equal(IncrementalStepRunReason.Cached, output.Reason));
        Assert.Equal(Source(first), Source(second));
    }

    /// <summary>Changing a declaration replaces both the reader and the writer for the same root.</summary>
    [Theory]
    [InlineData("public int Value; public string Extra;", "<Sample><Value>7</Value><Extra>x</Extra></Sample>")]
    [InlineData("", "<Sample/>")]
    [InlineData("public string Value;", "<Sample><Value>text</Value></Sample>")]
    [InlineData("[XmlElement(\"renamed\")] public int Value;", "<Sample><renamed>7</renamed></Sample>")]
    [InlineData("[XmlAttribute(\"id\")] public int Value;", "<Sample id=\"7\"/>")]
    [InlineData("public int Value; [XmlIgnore] public bool ValueSpecified;", _xml)]
    public void MemberEditReplacesMapping(string members, string xml)
    {
        var fixture = new GeneratorFixture();
        var original = CSharpSyntaxTree.ParseText(_model);
        var input = Compile(CSharpSyntaxTree.ParseText(_marker), original);
        var before = fixture.Verify(input, ("Sample", _xml));
        var updated = CSharpSyntaxTree.ParseText($"using System.Xml.Serialization; public class Sample {{ {members} }}");
        var after = fixture.Verify(input.ReplaceSyntaxTree(original, updated), ("Sample", xml));
        Assert.NotEqual(Source(before), Source(after));
    }

    /// <summary>Editing a referenced type changes its parent output and leaves the independent root byte-for-byte stable.</summary>
    [Fact]
    public void NestedEditChangesOnlyDependentSource()
    {
        var fixture = new GeneratorFixture();
        var roots = CSharpSyntaxTree.ParseText("""
            [assembly: FastXml.FastXmlSerializable(typeof(Envelope))]
            [assembly: FastXml.FastXmlSerializable(typeof(Receipt))]
            public class Envelope { public Detail Item; }
            public class Receipt { public int Id; }
            """);
        var detail = CSharpSyntaxTree.ParseText("public class Detail { public int Count; }");
        var input = Compile(roots, detail);
        var receipt = ("Receipt", "<Receipt><Id>5</Id></Receipt>");
        var before = fixture.Verify(input, ("Envelope", "<Envelope><Item><Count>2</Count></Item></Envelope>"), receipt);
        var changed = CSharpSyntaxTree.ParseText("public class Detail { public string Description; }");
        var after = fixture.Verify(input.ReplaceSyntaxTree(detail, changed),
            ("Envelope", "<Envelope><Item><Description>new</Description></Item></Envelope>"), receipt);

        var sources = before.GeneratedSources.ToDictionary(source => source.HintName, source => source.SourceText.ToString());
        var stable = Assert.Single(after.GeneratedSources, source => source.SourceText.ToString() == sources[source.HintName]);
        Assert.Contains("Receipt", stable.SourceText.ToString(), StringComparison.Ordinal);
    }

    /// <summary>Renaming an included type updates the discriminator even when the abstract root stays unchanged.</summary>
    [Fact]
    public void IncludedTypeEditUpdatesDiscriminator()
    {
        var fixture = new GeneratorFixture();
        var root = CSharpSyntaxTree.ParseText("""
            using System.Xml.Serialization;
            [assembly: FastXml.FastXmlSerializable(typeof(Entry))]
            [XmlInclude(typeof(Book))]
            public abstract class Entry { [XmlAttribute] public int Id; }
            """);
        var original = CSharpSyntaxTree.ParseText("public class Book : Entry { public int Pages; }");
        var input = Compile(root, original);
        var before = fixture.Verify(input,
            ("Entry", $"""<Entry xmlns:i="{XmlSchemaInstance}" i:type="Book" Id="2"><Pages>7</Pages></Entry>"""));
        var updated = CSharpSyntaxTree.ParseText("""
            [System.Xml.Serialization.XmlType("volume")]
            public class Book : Entry { public int Pages; }
            """);
        var after = fixture.Verify(input.ReplaceSyntaxTree(original, updated),
            ("Entry", $"""<Entry xmlns:i="{XmlSchemaInstance}" i:type="volume" Id="2"><Pages>7</Pages></Entry>"""));
        Assert.NotEqual(Source(before), Source(after));
    }

    /// <summary>A broken revision retracts the serializer and a corrected revision clears the diagnostic.</summary>
    [Fact]
    public void InvalidEditAndRecoveryReplaceDiagnostics()
    {
        var fixture = new GeneratorFixture();
        var model = CSharpSyntaxTree.ParseText(_model);
        var input = Compile(CSharpSyntaxTree.ParseText(_marker), model);
        var first = fixture.Verify(input, ("Sample", _xml));
        var invalid = CSharpSyntaxTree.ParseText("public class Sample { public int[,] Value; }");
        var broken = input.ReplaceSyntaxTree(model, invalid);
        var result = fixture.Run(broken, out _);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("FXM001", diagnostic.Id);
        Assert.True(diagnostic.Location.IsInSource);
        Assert.Empty(result.GeneratedTrees);

        var repaired = broken.ReplaceSyntaxTree(invalid, CSharpSyntaxTree.ParseText(_model));
        Assert.Equal(Source(first), Source(fixture.Verify(repaired, ("Sample", _xml))));
    }

    /// <summary>Removing and restoring the marker withdraws and restores the generated registration.</summary>
    [Fact]
    public void RegistrationFollowsMarkerRemovalAndReturn()
    {
        var fixture = new GeneratorFixture();
        var marker = CSharpSyntaxTree.ParseText(_marker);
        var input = Compile(marker, CSharpSyntaxTree.ParseText(_model));
        var first = fixture.Verify(input, ("Sample", _xml));
        var unmarked = input.RemoveSyntaxTrees(marker);
        var removed = fixture.Run(unmarked, out _);
        Assert.Empty(removed.Diagnostics);
        Assert.Empty(removed.GeneratedTrees);
        var restored = unmarked.AddSyntaxTrees(CSharpSyntaxTree.ParseText(_marker));
        Assert.Equal(Source(first), Source(fixture.Verify(restored, ("Sample", _xml))));
    }

    /// <summary>Returns the generated text of a single-root compilation for comparison across revisions.</summary>
    private static string Source(GeneratorRunResult result) => Assert.Single(result.GeneratedSources).SourceText.ToString();
}
