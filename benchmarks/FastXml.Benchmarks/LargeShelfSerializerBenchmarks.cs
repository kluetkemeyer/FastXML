using BenchmarkDotNet.Attributes;

namespace FastXml.Benchmarks;

/// <summary>Exercises repeated objects with three different text encoding costs.</summary>
public class LargeShelfSerializerBenchmarks : BookShelfSerializerBenchmarks
{
    /// <summary>Gets or sets the title distribution for the current document.</summary>
    [Params("Ascii", "Unicode", "Escaped")]
    public string Text { get; set; } = "Ascii";

    /// <inheritdoc />
    protected override int Count => 512;

    /// <inheritdoc />
    protected override string Prefix => Text switch
    {
        "Ascii" => "ABCDEFGHIJKL",
        "Unicode" => "東京 München 🛰",
        "Escaped" => "A&B<C&D<E&F<",
        _ => throw new InvalidOperationException("Unknown title distribution.")
    };
}
