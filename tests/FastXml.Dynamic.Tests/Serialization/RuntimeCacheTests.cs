using System.Text;
using FastXml.Generation;
using Xunit;

namespace FastXml.Dynamic.Tests.Serialization;

/// <summary>Exercises the runtime cache independently of explicit registration and XML mapping.</summary>
public sealed class RuntimeCacheTests
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Concurrent first use publishes the same serializer to every caller.</summary>
    [Fact]
    public async Task ParallelColdCallsReuseOneInstance()
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = Enumerable.Range(0, 32).Select(async index =>
        {
            await start.Task;
            var serializer = FastXmlSerializerCache.GetOrCreate<ColdModel>();
            using var stream = new MemoryStream();
            FastDynamicXmlSerializer.Serialize(stream, new ColdModel { Value = index }, _compact);
            Assert.Equal($"<ColdModel><Value>{index}</Value></ColdModel>", Encoding.UTF8.GetString(stream.ToArray()));
            stream.Position = 0;
            Assert.Equal(index, FastDynamicXmlSerializer.Deserialize<ColdModel>(stream).Value);
            return serializer;
        }).ToArray();

        start.SetResult();
        var serializers = await Task.WhenAll(calls).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.All(serializers, serializer => Assert.Same(serializers[0], serializer));
        Assert.Same(serializers[0], FastXmlSerializerCache.GetOrCreate<ColdModel>());
    }

    /// <summary>Closed generic types keep independent cache entries and mappings.</summary>
    [Fact]
    public async Task ConcurrentDistinctTypesKeepIndependentMappings()
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var number = RoundTripAfterStart(start.Task, new Box<int> { Value = 12 }, "<box><Value>12</Value></box>");
        var text = RoundTripAfterStart(start.Task, new Box<string> { Value = "x" }, "<box><Value>x</Value></box>");
        start.SetResult();
        await Task.WhenAll(number, text).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(12, (await number).Value);
        Assert.Equal("x", (await text).Value);
        Assert.NotSame(FastXmlSerializerCache.GetOrCreate<Box<int>>(), FastXmlSerializerCache.GetOrCreate<Box<string>>());
    }

    /// <summary>A later explicit registration takes precedence over a previously cached runtime serializer.</summary>
    [Fact]
    public void RegistrationAfterRuntimeUseTakesPrecedence()
    {
        using var stream = new MemoryStream();
        FastDynamicXmlSerializer.Serialize(stream, new LateModel { Value = 1 }, _compact);
        Assert.Equal("<LateModel><Value>1</Value></LateModel>"u8, stream.ToArray());
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<LateModel>(stream));

        var registered = new LateSerializer();
        FastXmlSerializerRegistry.Register(registered);
        stream.SetLength(0);
        FastDynamicXmlSerializer.Serialize(stream, new LateModel { Value = 2 }, _compact);
        Assert.Equal("<registered/>"u8, stream.ToArray());
        stream.Position = 0;
        Assert.Same(registered.Result, FastDynamicXmlSerializer.Deserialize<LateModel>(stream));
    }

    /// <summary>Starts a round trip for a closed model type at the shared concurrency barrier.</summary>
    private static async Task<T> RoundTripAfterStart<T>(Task start, T model, string xml)
    {
        await start;
        using var stream = new MemoryStream();
        FastDynamicXmlSerializer.Serialize(stream, model, _compact);
        Assert.Equal(xml, Encoding.UTF8.GetString(stream.ToArray()));
        stream.Position = 0;
        return FastDynamicXmlSerializer.Deserialize<T>(stream);
    }

    /// <summary>Unique cold model for simultaneous first access.</summary>
    public sealed class ColdModel
    {
        /// <summary>Gets or sets the independent document value.</summary>
        public int Value { get; set; }
    }

    /// <summary>Uses a fixed XML root for both generic instantiations.</summary>
    [System.Xml.Serialization.XmlRoot("box")]
    public sealed class Box<T>
    {
        /// <summary>Gets or sets the typed value.</summary>
        public T Value { get; set; } = default!;
    }

    /// <summary>Model reserved for testing the transition to explicit registration.</summary>
    public sealed class LateModel
    {
        /// <summary>Gets or sets the document value.</summary>
        public int Value { get; set; }
    }

    /// <summary>Distinguishes explicit registration from a runtime-generated mapping.</summary>
    private sealed class LateSerializer : IFastXmlSerializer<LateModel>
    {
        internal LateModel Result { get; } = new() { Value = 42 };

        /// <inheritdoc />
        public void Serialize(Stream stream, LateModel value, FastXmlSerializerOptions options) => stream.Write("<registered/>"u8);

        /// <inheritdoc />
        public LateModel Deserialize(Stream stream) => Result;
    }
}
