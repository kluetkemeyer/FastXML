using FastXml.Tests.Serialization;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using static FastXml.Fixtures.CombinedCollectionTests;

[assembly: FastXml.FastXmlSerializable(typeof(Defaults))]
[assembly: FastXml.FastXmlSerializable(typeof(Inventory))]
[assembly: FastXml.FastXmlSerializable(typeof(Batch<Entry>))]
[assembly: FastXml.FastXmlSerializable(typeof(Sequence))]

namespace FastXml.Fixtures;

/// <summary>Registers the static roots and compiles the mixed field consumer.</summary>
public sealed partial class CombinedCollectionTests
{
    /// <summary>Re-serializing the reconstructed model checks every item against the independent document.</summary>
    [Fact]
    public void FieldsAndPropertiesPreserveTheirOwnItems()
    {
        var syntax = CSharpSyntaxTree.ParseText("[assembly: FastXml.FastXmlSerializable(typeof(MixedMembers))]\n" + _members);
        new GeneratorFixture().Verify(GeneratorFixture.Compile(syntax), ("MixedMembers", _xml));
    }
}
