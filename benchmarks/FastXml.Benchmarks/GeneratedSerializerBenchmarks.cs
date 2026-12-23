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
public abstract class GeneratedSerializerBenchmarks<T> : IDisposable where T : class
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };
    private static readonly XmlWriterSettings _output = new() { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true };
    private static readonly XmlReaderSettings _input = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 64 * 1024 * 1024
    };

    private T _value = null!;
    private readonly XmlSerializer _reference = new(typeof(T));
    private readonly XmlSerializerNamespaces _namespaces = new();
    private readonly MemoryStream _buffer = new(8192);

    /// <summary>Checks exact compact UTF-8 bytes and all three readers before timing.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _value = CreateDocument();
        _namespaces.Add("", "");
        ReferenceWrite();
        byte[] expected = _buffer.ToArray();
        ValidateReference(expected);
        CheckDocument(expected);
        StaticWrite();
        CheckDocument(expected);
        DynamicWrite();
        CheckDocument(expected);
    }

    /// <summary>Writes through a cached framework serializer with matching output settings.</summary>
    [Benchmark(Baseline = true), BenchmarkCategory("Write")]
    public long ReferenceWrite()
    {
        _buffer.SetLength(0);
        using (var writer = XmlWriter.Create(_buffer, _output))
        {
            _reference.Serialize(writer, _value, _namespaces);
        }

        return _buffer.Length;
    }

    /// <summary>Writes with the generated serializer.</summary>
    [Benchmark, BenchmarkCategory("Write")]
    public long StaticWrite()
    {
        _buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(_buffer, _value, _compact);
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

    /// <summary>Checks the framework bytes independently before using them as the benchmark baseline.</summary>
    protected abstract void ValidateReference(ReadOnlySpan<byte> expected);

    /// <summary>Checks the materialized model after reading each writer's output.</summary>
    protected abstract void ValidateValue(T expected, T actual);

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
    }
}
