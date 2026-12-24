using BenchmarkDotNet.Running;

namespace FastXml.Benchmarks;

/// <summary>Runs selected benchmarks in Release builds.</summary>
internal static class Program
{
    /// <summary>Forwards command-line filters and reports incomplete measurements as failures.</summary>
    private static int Main(string[] args)
    {
        if (args is ["--runtime" or "--static" or "--framework", "read" or "write"])
        {
            BookSerializerProbe.Run(args[0], args[1] == "read");
            return 0;
        }

        if (args is ["--samplelib"] or ["--samplelib", "--check"])
        {
            return SamplelibBenchmarks.Run(args.Length == 2);
        }

        var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
        return summaries.Any(summary => summary.HasCriticalValidationErrors ||
            summary.Reports.Any(report => !report.Success)) ? 1 : 0;
    }
}
