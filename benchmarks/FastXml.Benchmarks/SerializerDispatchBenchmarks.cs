using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using FastXml.Fixtures;
using FastXml.Generation;
using static FastXml.Fixtures.DispatchProbeSerializer;

namespace FastXml.Benchmarks;

/// <summary>Measures registered dispatch over fixed probe bytes. No model mapping runs here.</summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class SerializerDispatchBenchmarks : IDisposable
{
    private static readonly DispatchProbeSerializer _probe = new();
    private readonly MemoryStream _buffer = new(8);

    /// <summary>Registers once per benchmark process, including in-process jobs.</summary>
    static SerializerDispatchBenchmarks()
    {
        FastXmlSerializerRegistry.Register(_probe);
    }

    /// <summary>Verifies each output and cross-reads it through the other entry points before timing.</summary>
    [GlobalSetup]
    public void Setup()
    {
        DirectWrite();
        CheckOutput();
        StaticWrite();
        CheckOutput();
        DynamicWrite();
        CheckOutput();
    }

    /// <summary>Writes through the test double directly.</summary>
    [Benchmark(Baseline = true), BenchmarkCategory("Write")]
    public long DirectWrite()
    {
        _buffer.SetLength(0);
        _probe.Serialize(_buffer, new Signal(true), Compact);
        return _buffer.Length;
    }

    /// <summary>Writes through the static registry.</summary>
    [Benchmark, BenchmarkCategory("Write")]
    public long StaticWrite()
    {
        _buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(_buffer, new Signal(true), Compact);
        return _buffer.Length;
    }

    /// <summary>Writes through the registered path of the dynamic facade.</summary>
    [Benchmark, BenchmarkCategory("Write")]
    public long DynamicWrite()
    {
        _buffer.SetLength(0);
        FastDynamicXmlSerializer.Serialize(_buffer, new Signal(true), Compact);
        return _buffer.Length;
    }

    /// <summary>Reads through the test double directly.</summary>
    [Benchmark(Baseline = true), BenchmarkCategory("Read")]
    public bool DirectRead()
    {
        _buffer.Position = 0;
        return _probe.Deserialize(_buffer).Enabled;
    }

    /// <summary>Reads through the static registry.</summary>
    [Benchmark, BenchmarkCategory("Read")]
    public bool StaticRead()
    {
        _buffer.Position = 0;
        return FastStaticXmlSerializer.Deserialize<Signal>(_buffer).Enabled;
    }

    /// <summary>Reads through the registered path of the dynamic facade.</summary>
    [Benchmark, BenchmarkCategory("Read")]
    public bool DynamicRead()
    {
        _buffer.Position = 0;
        return FastDynamicXmlSerializer.Deserialize<Signal>(_buffer).Enabled;
    }

    /// <summary>Releases the reusable stream after each benchmark case.</summary>
    [GlobalCleanup]
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Disposes managed resources when requested by the caller.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _buffer.Dispose();
        }
    }

    /// <summary>Rejects missing output and incorrect probe values.</summary>
    private void CheckOutput()
    {
        if (!_buffer.ToArray().AsSpan().SequenceEqual("<v>1</v>"u8) || !DirectRead() || !StaticRead() || !DynamicRead())
        {
            throw new InvalidOperationException("The registered serializer probe failed.");
        }
    }
}
