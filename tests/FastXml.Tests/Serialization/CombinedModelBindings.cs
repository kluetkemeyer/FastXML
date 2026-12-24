global using CombinedReference = FastXml.Tests.Mapping.MappingFixture;
using FastXml.Tests.Serialization;
using Microsoft.CodeAnalysis.CSharp;
using static FastXml.Fixtures.CombinedModelTests;

[assembly: FastXml.FastXmlSerializable(typeof(Reading))]
[assembly: FastXml.FastXmlSerializable(typeof(Batch))]
[assembly: FastXml.FastXmlSerializable(typeof(StateLabel))]
[assembly: FastXml.FastXmlSerializable(typeof(NumberLabel))]

namespace FastXml.Fixtures;

public sealed partial class CombinedModelTests
{
    /// <summary>Cross-reads a source-generated consumer with public enum fields.</summary>
    private static void VerifyWidths(string source, string xml)
    {
        const string marker = "[assembly: FastXml.FastXmlSerializable(typeof(Widths))]";
        var input = GeneratorFixture.Compile(CSharpSyntaxTree.ParseText(marker + source));
        new GeneratorFixture().Verify(input, ("Widths", xml));
    }
}
