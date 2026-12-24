using FastXml.Tests.Serialization;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.ModelDiscoveryTests.Parcel))]

namespace FastXml.Fixtures;

public sealed partial class ModelDiscoveryTests
{
    /// <summary>Requires a generated mapping in the consumer before emitting it.</summary>
    static partial void GenerateSerializer(ref CSharpCompilation consumer)
    {
        consumer = consumer.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "[assembly: FastXml.FastXmlSerializable(typeof(Shipment))]"));
        var run = new GeneratorFixture().Run(consumer, out var output);
        Assert.Empty(run.Diagnostics);
        Assert.Single(Assert.Single(run.Results).GeneratedSources);
        consumer = (CSharpCompilation)output;
    }
}
