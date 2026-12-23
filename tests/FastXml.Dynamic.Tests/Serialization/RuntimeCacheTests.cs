using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using FastXml.Generation;
using Microsoft.CodeAnalysis.CSharp;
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
        Assert.Equal(1, FastXmlSerializerCache.GenerationCount<ColdModel>());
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
        Assert.Equal(1, FastXmlSerializerCache.GenerationCount<Box<int>>());
        Assert.Equal(1, FastXmlSerializerCache.GenerationCount<Box<string>>());
    }

    /// <summary>A registered type never invokes the fallback, even when its mapping would be invalid.</summary>
    [Fact]
    public void RegistrationSkipsGeneration()
    {
        var expected = new Registered();
        FastXmlSerializerRegistry.Register(new ConstantSerializer<Registered>(expected));
        FastDynamicXmlSerializer.Serialize(Stream.Null, new Registered());
        Assert.Same(expected, FastDynamicXmlSerializer.Deserialize<Registered>(Stream.Null));
        Assert.Equal(0, FastXmlSerializerCache.GenerationCount<Registered>());
    }

    /// <summary>Concurrent failures are cached for both directions and can be superseded by registration.</summary>
    [Fact]
    public async Task InvalidMappingFailsOnceUntilRegistration()
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = Enumerable.Range(0, 16).Select(async index =>
        {
            await start.Task;
            using var stream = new MemoryStream();
            if (index % 2 == 0)
            {
                Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Serialize(stream, new Invalid()));
            }
            else
            {
                Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Deserialize<Invalid>(stream));
            }

            Assert.Equal(0, stream.Length);
        }).ToArray();

        start.SetResult();
        await Task.WhenAll(calls).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Deserialize<Invalid>(Stream.Null));
        var expected = new Invalid();
        FastXmlSerializerRegistry.Register(new ConstantSerializer<Invalid>(expected));
        Assert.Same(expected, FastDynamicXmlSerializer.Deserialize<Invalid>(Stream.Null));
        Assert.Equal(1, FastXmlSerializerCache.GenerationCount<Invalid>());
    }

    /// <summary>Compiled accessors and generic cache entries must not keep an unloaded model alive.</summary>
    [Fact]
    public void CollectibleModelCanUnload()
    {
        var context = UseCollectibleModel();
        for (int i = 0; i < 10 && context.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(context.IsAlive);
    }

    /// <summary>A later explicit registration takes precedence over a previously cached runtime serializer.</summary>
    [Fact]
    public void RegistrationAfterRuntimeUseTakesPrecedence()
    {
        using var stream = new MemoryStream();
        FastDynamicXmlSerializer.Serialize(stream, new LateModel { Value = 1 }, _compact);
        Assert.Equal("<LateModel><Value>1</Value></LateModel>"u8, stream.ToArray());
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<LateModel>(stream));

        var expected = new LateModel { Value = 42 };
        var registered = new ConstantSerializer<LateModel>(expected);
        FastXmlSerializerRegistry.Register(registered);
        stream.SetLength(0);
        FastDynamicXmlSerializer.Serialize(stream, new LateModel { Value = 2 }, _compact);
        Assert.Equal("<registered/>"u8, stream.ToArray());
        stream.Position = 0;
        Assert.Same(expected, FastDynamicXmlSerializer.Deserialize<LateModel>(stream));
    }

    /// <summary>Releases all local model references before the caller tests collection.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseCollectibleModel()
    {
        var model = RuntimeModelFixture.Compile(CSharpSyntaxTree.ParseText("public class Item { public int Id; }"));
        using var buffer = new MemoryStream();
        Assert.True(model.Emit(buffer).Success);
        buffer.Position = 0;
        var context = new AssemblyLoadContext("runtime-model", isCollectible: true);
        var type = context.LoadFromStream(buffer).GetType("Item", throwOnError: true)!;
        var check = typeof(RuntimeCacheTests).GetMethod(nameof(CheckCollectible), BindingFlags.Static | BindingFlags.NonPublic)!;
        check.MakeGenericMethod(type).CreateDelegate<Action>()();
        context.Unload();
        return new WeakReference(context);
    }

    /// <summary>Exercises both generated directions without introducing framework serializer caches.</summary>
    private static void CheckCollectible<T>()
    {
        using var input = new MemoryStream("<Item><Id>5</Id></Item>"u8.ToArray());
        using var output = new MemoryStream();
        FastDynamicXmlSerializer.Serialize(output, FastDynamicXmlSerializer.Deserialize<T>(input), _compact);
        Assert.Equal(input.ToArray(), output.ToArray());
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

    private sealed class Invalid;

    private sealed class Registered;

    /// <summary>Distinguishes explicit registration from a runtime-generated mapping.</summary>
    private sealed class ConstantSerializer<T> : IFastXmlSerializer<T>
    {
        private readonly T _result;

        /// <summary>Stores an identifiable registration result.</summary>
        internal ConstantSerializer(T result) => _result = result;

        /// <inheritdoc />
        public void Serialize(Stream stream, T value, FastXmlSerializerOptions options) => stream.Write("<registered/>"u8);

        /// <inheritdoc />
        public T Deserialize(Stream stream) => _result;
    }
}
