using System.Text;
using System.Xml;
using System.Xml.Linq;
using BenchmarkDotNet.Attributes;

namespace FastXml.Benchmarks;

/// <summary>Compares full writer lifetimes with a reused destination and matching UTF-8 documents.</summary>
[MemoryDiagnoser]
public class WriterBenchmarks : IDisposable
{
    private MemoryStream _output = null!;
    private XmlWriterSettings _settings = null!;

    /// <summary>Gets or sets the workload. Zero writes a single scalar instead of a catalog.</summary>
    [Params(0, 8, 256)]
    public int Items { get; set; }

    /// <summary>Gets or sets whether to insert LF and two spaces per level.</summary>
    [Params(false, true)]
    public bool PrettyPrint { get; set; }

    /// <summary>Checks the framework baseline independently so it can run before FastXml is implemented.</summary>
    [GlobalSetup(Target = nameof(DotNet))]
    public void PrepareReference()
    {
        _settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = PrettyPrint,
            IndentChars = "  ",
            NewLineChars = "\n",
            OmitXmlDeclaration = false,
            CloseOutput = false
        };
        _output = new MemoryStream(128 * 1024);
        DotNet();
        _output.Position = 0;
        var root = XElement.Load(_output);
        if (Items == 0 ? root.Name != "message" || root.Value != "Hello" :
            root.Name != "catalog" || root.Elements("item").Count() != Items)
        {
            throw new InvalidOperationException("Unexpected reference document.");
        }
    }

    /// <summary>Validates each FastXml path against the exact reference bytes outside the timed region.</summary>
    [GlobalSetup(Targets = [nameof(FastStrings), nameof(FastUtf8), nameof(SafeUtf8),
        nameof(FastStringsTrusted), nameof(FastUtf8Trusted), nameof(SafeUtf8Trusted)])]
    public void PrepareComparison()
    {
        PrepareReference();
        var reference = _output.ToArray();
        FastStrings();
        CheckBytes(reference);
        FastUtf8();
        CheckBytes(reference);
        SafeUtf8();
        CheckBytes(reference);
        FastStringsTrusted();
        CheckBytes(reference);
        FastUtf8Trusted();
        CheckBytes(reference);
        SafeUtf8Trusted();
        CheckBytes(reference);
    }

    /// <summary>Releases the shared destination after the benchmark case.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the destination even when benchmark setup was interrupted.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _output?.Dispose();
        }
    }

    /// <summary>Writes through the framework XML writer with its standard validation enabled.</summary>
    [Benchmark(Baseline = true)]
    public long DotNet()
    {
        _output.SetLength(0);
        using (var writer = XmlWriter.Create(_output, _settings))
        {
            writer.WriteStartDocument();
            if (Items == 0)
            {
                writer.WriteElementString("message", "Hello");
            }
            else
            {
                writer.WriteStartElement("catalog");
                for (int i = 0; i < Items; i++)
                {
                    writer.WriteStartElement("item");
                    writer.WriteAttributeString("type", "A & B");
                    writer.WriteElementString("name", "München < 東京 & 🚀");
                    if (Items > 8)
                    {
                        writer.WriteStartElement("details");
                        writer.WriteElementString("unit", "µm");
                        writer.WriteElementString("note", "X & Y < Z");
                        writer.WriteEndElement();
                    }

                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            writer.WriteEndDocument();
        }

        return _output.Length;
    }

    /// <summary>Writes the same strings with explicit depth and caller-provided scratch space.</summary>
    [Benchmark]
    public long FastStrings() => WriteStrings(validateNames: true);

    /// <summary>Uses the same strings with names checked in advance.</summary>
    [Benchmark]
    public long FastStringsTrusted() => WriteStrings(validateNames: false);

    /// <summary>Renders the string workload with the requested name policy.</summary>
    private long WriteStrings(bool validateNames)
    {
        _output.SetLength(0);
        var options = new FastXmlWriterOptions { PrettyPrint = PrettyPrint, ValidateNames = validateNames };
        using (var writer = new FastXmlWriter(_output, stackalloc byte[4096], options))
        {
            if (Items == 0)
            {
                writer.WriteElement("message", "Hello");
            }
            else
            {
                writer.WriteStartElement("catalog");
                for (int i = 0; i < Items; i++)
                {
                    writer.WriteStartElement("item", 1);
                    writer.WriteAttribute("type", "A & B");
                    writer.WriteElement("name", "München < 東京 & 🚀", 2);
                    if (Items > 8)
                    {
                        writer.WriteStartElement("details", 2);
                        writer.WriteElement("unit", "µm", 3);
                        writer.WriteElement("note", "X & Y < Z", 3);
                        writer.WriteEndElement("details", 2);
                    }

                    writer.WriteEndElement("item", 1);
                }

                writer.WriteEndElement("catalog");
            }

            writer.Complete();
        }

        return _output.Length;
    }

    /// <summary>Uses pre-encoded literals and caller-managed structure.</summary>
    [Benchmark]
    public long FastUtf8() => WriteUtf8(false);

    /// <summary>Isolates the cost of structural validation for the same UTF-8 workload.</summary>
    [Benchmark]
    public long SafeUtf8() => WriteUtf8(true);

    /// <summary>Uses UTF-8 literals with names checked in advance.</summary>
    [Benchmark]
    public long FastUtf8Trusted() => WriteUtf8(safe: false, validateNames: false);

    /// <summary>Checks document structure while trusting prevalidated UTF-8 names.</summary>
    [Benchmark]
    public long SafeUtf8Trusted() => WriteUtf8(safe: true, validateNames: false);

    /// <summary>Renders a complete document into the preallocated destination.</summary>
    private long WriteUtf8(bool safe, bool validateNames = true)
    {
        _output.SetLength(0);
        var options = new FastXmlWriterOptions { SafeWrite = safe, PrettyPrint = PrettyPrint, ValidateNames = validateNames };
        using (var writer = new FastXmlWriter(_output, stackalloc byte[4096], options))
        {
            if (Items == 0)
            {
                writer.WriteElement("message"u8, "Hello"u8);
            }
            else
            {
                writer.WriteStartElement("catalog"u8);
                for (int i = 0; i < Items; i++)
                {
                    writer.WriteStartElement("item"u8, 1);
                    writer.WriteAttribute("type"u8, "A & B"u8);
                    writer.WriteElement("name"u8, "München < 東京 & 🚀"u8, 2);
                    if (Items > 8)
                    {
                        writer.WriteStartElement("details"u8, 2);
                        writer.WriteElement("unit"u8, "µm"u8, 3);
                        writer.WriteElement("note"u8, "X & Y < Z"u8, 3);
                        writer.WriteEndElement("details"u8, 2);
                    }

                    writer.WriteEndElement("item"u8, 1);
                }

                writer.WriteEndElement("catalog"u8);
            }

            writer.Complete();
        }

        return _output.Length;
    }

    /// <summary>Rejects missing, additional or altered bytes before any timing begins.</summary>
    private void CheckBytes(ReadOnlySpan<byte> expected)
    {
        if (!_output.GetBuffer().AsSpan(0, checked((int)_output.Length)).SequenceEqual(expected))
        {
            throw new InvalidOperationException("FastXml output differs from System.Xml.XmlWriter.");
        }
    }
}
