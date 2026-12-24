using FastXml.Dynamic.Tests.Serialization;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Compiles the mixed field consumer without registration.</summary>
public sealed partial class CombinedCollectionTests
{
    /// <summary>Re-serializing the reconstructed model checks every item against the independent document.</summary>
    [Fact]
    public void FieldsAndPropertiesPreserveTheirOwnItems()
    {
        var syntax = CSharpSyntaxTree.ParseText(_members);
        RuntimeModelFixture.Verify(RuntimeModelFixture.Compile(syntax), ("MixedMembers", _xml));
    }
}
