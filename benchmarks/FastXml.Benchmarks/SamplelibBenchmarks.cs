using System.Diagnostics;
using System.Text;
using System.Xml;

namespace FastXml.Benchmarks;

/// <summary>Runs the offline corpus separately from BenchmarkDotNet so only one large document stays live.</summary>
internal static class SamplelibBenchmarks
{
    private const string _directory = "benchmarks/Samplelib";

    /// <summary>Verifies the corpus and reports CSV measurements on standard output or checks only.</summary>
    internal static int Run(bool checkOnly)
    {
        if (!checkOnly)
        {
            Console.WriteLine("File,PrettyPrint,Declaration,Method,OutputBytes,DocumentsPerBatch,MedianUs,AllocatedBytesPerDocument,MiBPerSecond");
        }

        int valid = 0;
        int rejected = 0;
        foreach (string line in File.ReadLines(Path.Combine(_directory, "SHA256SUMS")))
        {
            string file = line[66..];
            if (Path.GetFileName(file) != file || !file.StartsWith("sample", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Invalid fixture name.");
            }

            Console.Error.WriteLine(file);
            if (RunFile(file, line[..64], checkOnly))
            {
                valid++;
            }
            else
            {
                rejected++;
            }
        }

        Console.Error.WriteLine($"Verified {valid} documents and rejected {rejected} malformed controls.");
        return valid == 22 && rejected == 3 ? 0 : 1;
    }

    /// <summary>Loads one fixture, requiring the malformed controls to fail during input parsing.</summary>
    private static bool RunFile(string file, string checksum, bool checkOnly)
    {
        bool malformed = file.StartsWith("sample-malformed-", StringComparison.Ordinal);
        SampleDocument document;
        try
        {
            document = new SampleDocument(Path.Combine(_directory, file), checksum);
        }
        catch (XmlException) when (malformed)
        {
            Console.Error.WriteLine("Rejected as expected.");
            return false;
        }

        if (malformed)
        {
            throw new InvalidDataException("Malformed control was accepted.");
        }

        using var output = new MemoryStream();
        foreach (bool pretty in new[] { false, true })
        {
            foreach (bool declaration in new[] { false, true })
            {
                var options = new FastXmlWriterOptions { PrettyPrint = pretty, WriteXmlDeclaration = declaration };
                Compare(document, file, output, options, checkOnly);
            }
        }

        return true;
    }

    /// <summary>Validates framework and FastXml output before comparing all methods for one layout.</summary>
    private static void Compare(SampleDocument document, string file, MemoryStream output,
        FastXmlWriterOptions options, bool checkOnly)
    {
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = options.PrettyPrint,
            IndentChars = "  ",
            NewLineChars = "\n",
            OmitXmlDeclaration = !options.WriteXmlDeclaration
        };
        byte[]? expected = null;
        foreach (var method in Enum.GetValues<Method>())
        {
            var effective = options with
            {
                SafeWrite = method is Method.SafeStrings or Method.SafeUtf8 or
                    Method.SafeStringsTrusted or Method.SafeUtf8Trusted,
                ValidateNames = method is not (Method.FastStringsTrusted or Method.FastUtf8Trusted or
                    Method.SafeStringsTrusted or Method.SafeUtf8Trusted)
            };
            bool utf8 = method is Method.FastUtf8 or Method.SafeUtf8 or Method.FastUtf8Trusted or Method.SafeUtf8Trusted;

            // Reset the existing destination before constructing a new writer for each document.
            Action write = () =>
            {
                output.SetLength(0);
                if (method == Method.DotNet)
                {
                    document.WriteReference(output, settings);
                }
                else
                {
                    document.WriteFast(output, effective, utf8);
                }
            };

            write();
            if (method == Method.DotNet)
            {
                document.Validate(output, options.WriteXmlDeclaration);
            }
            else if (expected is null)
            {
                document.Validate(output, options.WriteXmlDeclaration);
                expected = output.ToArray();
            }
            else if (!output.GetBuffer().AsSpan(0, checked((int)output.Length)).SequenceEqual(expected))
            {
                throw new InvalidDataException("FastXml output differs across input forms or validation modes.");
            }

            if (!checkOnly)
            {
                Measure(file, options, method, output.Length, write);
            }
        }
    }

    /// <summary>Reports the median of five warm batches, excluding setup, validation and output growth.</summary>
    private static void Measure(string file, FastXmlWriterOptions options, Method method, long bytes, Action write)
    {
        int count = (int)Math.Clamp(262144 / bytes, 1, 512);
        for (int i = 0; i < count; i++)
        {
            write();
        }

        Span<double> elapsed = stackalloc double[5];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int batch = 0; batch < elapsed.Length; batch++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
            {
                write();
            }

            elapsed[batch] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / count;
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        double perDocument = (double)allocated / (count * elapsed.Length);
        elapsed.Sort();
        double median = elapsed[elapsed.Length / 2];
        double throughput = bytes * 1_000_000.0 / (median * 1024 * 1024);
        Console.WriteLine(FormattableString.Invariant(
            $"{file},{options.PrettyPrint},{options.WriteXmlDeclaration},{method},{bytes},{count},{median:F3},{perDocument:F1},{throughput:F2}"));
    }

    private enum Method
    {
        DotNet,
        FastStrings,
        FastUtf8,
        SafeStrings,
        SafeUtf8,
        FastStringsTrusted,
        FastUtf8Trusted,
        SafeStringsTrusted,
        SafeUtf8Trusted
    }
}
