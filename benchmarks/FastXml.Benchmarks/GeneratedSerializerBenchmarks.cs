using System.Text;
using System.Xml;
using System.Xml.Serialization;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace FastXml.Benchmarks;

/// <summary>Compares warmed serialization and deserialization of a generated document.</summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public abstract class GeneratedSerializerBenchmarks<T, TRuntime> : IDisposable
    where T : class
    where TRuntime : class
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };
    private static readonly XmlWriterSettings _output = new() { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true };
    private static readonly XmlReaderSettings _input = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 64 * 1024 * 1024
    };

    private TRuntime _runtimeValue = null!;
    private T _value = null!;
    private readonly XmlSerializer _reference = new(typeof(T));
    private readonly XmlSerializerNamespaces _namespaces = new();
    private readonly MemoryStream _buffer = new(8192);

    /// <summary>Checks exact compact UTF-8 bytes and all four readers before timing.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _value = CreateDocument();
        _runtimeValue = CreateRuntimeDocument(_value);
        _namespaces.Add("", "");
        ReferenceWrite();
        byte[] expected = _buffer.ToArray();
        ValidateReference(expected);
        CheckDocument(expected);
        StaticWrite();
        CheckDocument(expected);
        DynamicWrite();
        CheckDocument(expected);
        RuntimeWrite();
        CheckDocument(expected);
        CheckGrowth(WriteReference, expected);
        CheckGrowth(WriteStatic, expected);
        CheckGrowth(WriteRuntime, expected);
        Console.WriteLine($"Verified payload size: {expected.Length} bytes.");
    }

    /// <summary>Writes through a cached framework serializer with matching output settings.</summary>
    [Benchmark(Baseline = true), BenchmarkCategory("Write")]
    public long ReferenceWrite()
    {
        _buffer.SetLength(0);
        WriteReference(_buffer);
        return _buffer.Length;
    }

    /// <summary>Writes with the generated serializer.</summary>
    [Benchmark, BenchmarkCategory("Write")]
    public long StaticWrite()
    {
        _buffer.SetLength(0);
        WriteStatic(_buffer);
        return _buffer.Length;
    }

    /// <summary>Writes through the dynamic facade's registered path.</summary>
    [Benchmark, BenchmarkCategory("Write")]
    public long DynamicWrite()
    {
        _buffer.SetLength(0);
        FastDynamicXmlSerializer.Serialize(_buffer, _value, _compact);
        return _buffer.Length;
    }

    /// <summary>Writes through the dynamic cache for a root without a registration.</summary>
    [Benchmark, BenchmarkCategory("Write")]
    public long RuntimeWrite()
    {
        _buffer.SetLength(0);
        WriteRuntime(_buffer);
        return _buffer.Length;
    }

    /// <summary>Reads through the dynamic cache for a root without a registration.</summary>
    [Benchmark, BenchmarkCategory("Read")]
    public TRuntime RuntimeRead()
    {
        _buffer.Position = 0;
        return FastDynamicXmlSerializer.Deserialize<TRuntime>(_buffer);
    }

    /// <summary>Includes allocation and growth of the reference destination.</summary>
    [Benchmark(Baseline = true), BenchmarkCategory("Grow")]
    public long ReferenceGrow()
    {
        using var output = new MemoryStream();
        WriteReference(output);
        return output.Length;
    }

    /// <summary>Includes allocation and growth of the static destination.</summary>
    [Benchmark, BenchmarkCategory("Grow")]
    public long StaticGrow()
    {
        using var output = new MemoryStream();
        WriteStatic(output);
        return output.Length;
    }

    /// <summary>Includes allocation and growth of the runtime destination.</summary>
    [Benchmark, BenchmarkCategory("Grow")]
    public long RuntimeGrow()
    {
        using var output = new MemoryStream();
        WriteRuntime(output);
        return output.Length;
    }

    /// <summary>Reads through the cached framework serializer with a restricted reader.</summary>
    [Benchmark(Baseline = true), BenchmarkCategory("Read")]
    public T ReferenceRead()
    {
        _buffer.Position = 0;
        using var reader = XmlReader.Create(_buffer, _input);
        return (T)_reference.Deserialize(reader)!;
    }

    /// <summary>Reads with the generated serializer.</summary>
    [Benchmark, BenchmarkCategory("Read")]
    public T StaticRead()
    {
        _buffer.Position = 0;
        return FastStaticXmlSerializer.Deserialize<T>(_buffer);
    }

    /// <summary>Reads through the dynamic facade's registered path.</summary>
    [Benchmark, BenchmarkCategory("Read")]
    public T DynamicRead()
    {
        _buffer.Position = 0;
        return FastDynamicXmlSerializer.Deserialize<T>(_buffer);
    }

    /// <summary>Releases the reused document buffer after the case finishes.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases managed resources when requested by the caller.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _buffer.Dispose();
        }
    }

    /// <summary>Builds the synthetic document outside timed calls.</summary>
    protected abstract T CreateDocument();

    /// <summary>Copies the registered graph into its unregistered counterpart.</summary>
    protected abstract TRuntime CreateRuntimeDocument(T value);

    /// <summary>Checks every mapped member of the unregistered copy.</summary>
    protected abstract void ValidateRuntimeValue(T expected, TRuntime actual);

    /// <summary>Checks the framework bytes independently before using them as the benchmark baseline.</summary>
    protected abstract void ValidateReference(ReadOnlySpan<byte> expected);

    /// <summary>Checks the materialized model after reading each writer's output.</summary>
    protected abstract void ValidateValue(T expected, T actual);

    /// <summary>Applies identical framework settings to reused and growing streams.</summary>
    private void WriteReference(Stream output)
    {
        using var writer = XmlWriter.Create(output, _output);
        _reference.Serialize(writer, _value, _namespaces);
    }

    /// <summary>Writes the registered graph to either destination.</summary>
    private void WriteStatic(Stream output) => FastStaticXmlSerializer.Serialize(output, _value, _compact);

    /// <summary>Writes the unregistered graph to either destination.</summary>
    private void WriteRuntime(Stream output) => FastDynamicXmlSerializer.Serialize(output, _runtimeValue, _compact);

    /// <summary>Checks that stream expansion preserves the compact bytes.</summary>
    private static void CheckGrowth(Action<Stream> write, ReadOnlySpan<byte> expected)
    {
        using var output = new MemoryStream();
        write(output);
        if (!output.GetBuffer().AsSpan(0, (int)output.Length).SequenceEqual(expected))
        {
            throw new InvalidOperationException("Unexpected XML after buffer growth.");
        }
    }

    /// <summary>Requires identical bytes and a successful cross-read for every path.</summary>
    private void CheckDocument(ReadOnlySpan<byte> expected)
    {
        if (!_buffer.GetBuffer().AsSpan(0, (int)_buffer.Length).SequenceEqual(expected))
        {
            throw new InvalidOperationException("Unexpected generated XML.");
        }

        ValidateValue(_value, ReferenceRead());
        ValidateValue(_value, StaticRead());
        ValidateValue(_value, DynamicRead());
        ValidateRuntimeValue(_value, RuntimeRead());
    }
}
