using FastXml.Fixtures;
using FastXml.Generation;
using Xunit;
using static FastXml.Fixtures.DispatchProbeSerializer;

namespace FastXml.Tests.Serialization;

/// <summary>Exercises the consumer APIs independently of XML code generation.</summary>
public sealed class SerializerContractTests
{
    /// <summary>Zero initialization selects the same formatting as the writer.</summary>
    [Fact]
    public void FormattingDefaultsMatchWriter()
    {
        FastXmlSerializerOptions options = default;
        var writer = FastXmlWriterOptions.Default;
        Assert.Equal(options, FastXmlSerializerOptions.Default);
        Assert.Equal(options, new FastXmlSerializerOptions());
        Assert.Equal(writer.PrettyPrint, options.PrettyPrint);
        Assert.Equal(writer.WriteXmlDeclaration, options.WriteXmlDeclaration);
        Assert.Equal(writer.IndentSize, options.IndentSize);
        Assert.Equal(writer.IndentCharacter, options.IndentCharacter);
        Assert.Equal(writer.NewLine, options.NewLine);
        Assert.Equal(["IndentCharacter", "IndentSize", "NewLine", "PrettyPrint", "WriteXmlDeclaration"],
            typeof(FastXmlSerializerOptions).GetProperties().Where(p => p.CanWrite).Select(p => p.Name).Order());
    }

    /// <summary>A shared stateless registration keeps concurrent streams and values isolated.</summary>
    [Fact]
    public async Task ParallelCallsCrossReadIndependentDocuments()
    {
        FastXmlSerializerRegistry.Register(new DispatchProbeSerializer());
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = Enumerable.Range(0, 32).Select(async index =>
        {
            using var stream = new MemoryStream();
            var value = new Signal(index % 2 == 0);
            await start.Task;
            if (index % 4 < 2)
            {
                FastStaticXmlSerializer.Serialize(stream, value, Compact);
                stream.Position = 0;
                Assert.Equal(value, FastDynamicXmlSerializer.Deserialize<Signal>(stream));
            }
            else
            {
                FastDynamicXmlSerializer.Serialize(stream, value, Compact);
                stream.Position = 0;
                Assert.Equal(value, FastStaticXmlSerializer.Deserialize<Signal>(stream));
            }

            Assert.Equal(value.Enabled ? "<v>1</v>"u8 : "<v>0</v>"u8, stream.ToArray());
            Assert.Equal(stream.Length, stream.Position);
        }).ToArray();

        start.SetResult();
        await Task.WhenAll(calls).WaitAsync(TimeSpan.FromSeconds(10));
    }

    /// <summary>Invalid streams are rejected before attempting to resolve the type.</summary>
    [Fact]
    public void NullStreamsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => FastStaticXmlSerializer.Serialize(null!, 1));
        Assert.Throws<ArgumentNullException>(() => FastStaticXmlSerializer.Deserialize<int>(null!));
        Assert.Throws<ArgumentNullException>(() => FastDynamicXmlSerializer.Serialize(null!, 1));
        Assert.Throws<ArgumentNullException>(() => FastDynamicXmlSerializer.Deserialize<int>(null!));
    }

    /// <summary>Both facades forward the stream, value and complete formatting settings to one instance.</summary>
    [Fact]
    public void RegisteredSerializerIsSharedByBothFacades()
    {
        var serializer = new Recorder();
        FastXmlSerializerRegistry.Register(serializer);
        var options = new FastXmlSerializerOptions
        {
            PrettyPrint = false,
            WriteXmlDeclaration = false,
            IndentCharacter = '\t',
            IndentSize = 3,
            NewLine = "\r\n"
        };
        Assert.False(options.PrettyPrint);
        Assert.False(options.WriteXmlDeclaration);
        Assert.Equal('\t', options.IndentCharacter);
        Assert.Equal(3, options.IndentSize);
        Assert.Equal("\r\n", options.NewLine);
        using var stream = new MemoryStream();
        var value = new Model();
        FastStaticXmlSerializer.Serialize(stream, value);
        Assert.Equal(default, serializer.Options);
        Assert.Same(stream, serializer.Destination);
        Assert.Same(value, FastDynamicXmlSerializer.Deserialize<Model>(stream));
        FastDynamicXmlSerializer.Serialize(stream, value, options);
        Assert.Equal(options, serializer.Options);
        Assert.Same(value, FastStaticXmlSerializer.Deserialize<Model>(stream));
        Assert.True(stream.CanWrite);
    }

    /// <summary>Replacing a registered instance would silently change the contract for other consumers.</summary>
    [Fact]
    public void DuplicateRegistrationIsRejected()
    {
        var serializer = new DuplicateSerializer();
        FastXmlSerializerRegistry.Register(serializer);
        Assert.Throws<FastXmlSerializationException>(() => FastXmlSerializerRegistry.Register(new DuplicateSerializer()));
        Assert.Same(serializer, FastStaticXmlSerializer.Deserialize<DuplicateSerializer>(Stream.Null));
    }

    /// <summary>Unregistered static calls fail before any stream access.</summary>
    [Fact]
    public void UnknownStaticTypeIsRejected()
    {
        using var stream = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(stream, 42));
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Deserialize<int>(stream));
        Assert.Equal(0, stream.Length);
    }

    /// <summary>Runtime generation is explicitly unavailable during the stub phase.</summary>
    [Fact]
    public void MissingDynamicSerializerReportsStub()
    {
        using var stream = new MemoryStream();
        Assert.Throws<NotImplementedException>(() => FastDynamicXmlSerializer.Serialize(stream, 42));
        Assert.Throws<NotImplementedException>(() => FastDynamicXmlSerializer.Deserialize<int>(stream));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Assembly markers retain the closed model type and reject null.</summary>
    [Fact]
    public void MarkerIdentifiesModel()
    {
        Assert.Equal(typeof(Model), new FastXmlSerializableAttribute(typeof(Model)).Type);
        Assert.Throws<ArgumentNullException>(() => new FastXmlSerializableAttribute(null!));
        Assert.Throws<ArgumentNullException>(() => FastXmlSerializerRegistry.Register<Model>(null!));
    }

    /// <summary>Unique registration target for the forwarding test.</summary>
    private sealed class Model;

    /// <summary>Records the arguments for a single isolated call sequence.</summary>
    private sealed class Recorder : IFastXmlSerializer<Model>
    {
        private Model? _value;

        internal Stream? Destination { get; private set; }

        internal FastXmlSerializerOptions Options { get; private set; }

        /// <inheritdoc />
        public void Serialize(Stream stream, Model value, FastXmlSerializerOptions options)
        {
            Destination = stream;
            Options = options;
            _value = value;
        }

        /// <inheritdoc />
        public Model Deserialize(Stream stream)
        {
            Assert.Same(Destination, stream);
            return Assert.IsType<Model>(_value);
        }
    }

    /// <summary>Uses the registered instance as an identity token.</summary>
    private sealed class DuplicateSerializer : IFastXmlSerializer<DuplicateSerializer>
    {
        /// <inheritdoc />
        public void Serialize(Stream stream, DuplicateSerializer value, FastXmlSerializerOptions options) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public DuplicateSerializer Deserialize(Stream stream) => this;
    }
}
