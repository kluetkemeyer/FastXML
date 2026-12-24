using BenchmarkDotNet.Attributes;

namespace FastXml.Benchmarks;

/// <summary>Scales the same ASCII shelf across three orders of magnitude.</summary>
public class ScalingShelfBenchmarks : BookShelfSerializerBenchmarks
{
    /// <summary>Gets or sets the repeated book count within the document limit.</summary>
    [Params(5_000, 50_000, 500_000)]
    public int Books { get; set; }

    /// <inheritdoc />
    protected override int Count => Books;

    /// <inheritdoc />
    protected override string Prefix => "ABCDEFGHIJKL";
}
