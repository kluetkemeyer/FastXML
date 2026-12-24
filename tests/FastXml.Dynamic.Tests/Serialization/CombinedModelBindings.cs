global using CombinedReference = FastXml.Dynamic.Tests.Mapping.MappingFixture;
using FastXml.Dynamic.Tests.Serialization;
using Microsoft.CodeAnalysis.CSharp;

namespace FastXml.Fixtures;

public sealed partial class CombinedModelTests
{
    /// <summary>Cross-reads a plain consumer with public enum fields.</summary>
    private static void VerifyWidths(string source, string xml)
    {
        var input = RuntimeModelFixture.Compile(CSharpSyntaxTree.ParseText(source));
        RuntimeModelFixture.Verify(input, ("Widths", xml));
    }
}
