using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Xml.Serialization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Exercises member discovery in separate registered and unregistered test processes.</summary>
public sealed partial class ModelDiscoveryTests
{
    /// <summary>Checks writable interface properties and a concrete property without mapping the computed scalar.</summary>
    [Fact]
    public void ConcreteImplementation()
    {
        var item = new Parcel { Id = 17, Code = "ABC", Weight = 4 };
        const string xml = "<Parcel><Weight>4</Weight><Id>17</Id><Code>ABC</Code></Parcel>";
        var copy = Check(item, xml);
        var identified = Assert.IsAssignableFrom<IIdentified>(copy);
        Assert.Equal(17, identified.Id);
        Assert.Equal("ABC", identified.Code);
        Assert.Equal(4, copy.Weight);
        Assert.Equal(8, copy.DoubleWeight);
    }

    /// <summary>Compiles a consumer with only the model as a direct application dependency.</summary>
    [Fact]
    public void IndirectAssemblyReference()
    {
        var helper = Emit(Compile("ParcelHelper", """
            public static class Calculator
            {
                /// <summary>Computes a value outside the XML contract.</summary>
                public static int Twice(int value) => value * 2;
            }
            """));
        var model = Emit(Compile("ParcelModel", """
            public sealed class Shipment
            {
                public int Weight { get; set; }
                public int DoubleWeight => Calculator.Twice(Weight);
            }
            """).AddReferences(MetadataReference.CreateFromImage(helper)));
        var consumer = Compile("ParcelConsumer", """
            public static class Consumer
            {
                /// <summary>Uses the external model as the concrete serializer root.</summary>
                public static int Run()
                {
                    var item = new Shipment { Weight = 7 };
                    var copy = FastXml.Fixtures.ModelDiscoveryTests.Check(item, "<Shipment><Weight>7</Weight></Shipment>");
                    return copy.DoubleWeight;
                }
            }
            """).AddReferences(
                MetadataReference.CreateFromImage(model),
                MetadataReference.CreateFromFile(typeof(ModelDiscoveryTests).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(FastXmlSerializableAttribute).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(FastXmlWriter).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(XmlRootAttribute).Assembly.Location),
                MetadataReference.CreateFromFile(Assembly.Load("System.Xml.ReaderWriter").Location),
                MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location));
        GenerateSerializer(ref consumer);

        // Make the implementation available at runtime without exposing its metadata to the consumer compiler.
        var context = new AssemblyLoadContext("ParcelDiscovery");
        context.LoadFromStream(new MemoryStream(helper));
        var external = context.LoadFromStream(new MemoryStream(model));
        var application = context.LoadFromStream(new MemoryStream(Emit(consumer)));
        Assert.Contains(external.GetReferencedAssemblies(), a => a.Name == "ParcelHelper");
        Assert.DoesNotContain(application.GetReferencedAssemblies(), a => a.Name == "ParcelHelper");
        var run = application.GetType("Consumer", throwOnError: true)!.GetMethod("Run")!.CreateDelegate<Func<int>>();
        Assert.Equal(14, run());
    }

    /// <summary>Checks the exact compact output and returns the cross-read model to the compiled caller.</summary>
    public static T Check<T>(T item, string xml)
    {
        using var buffer = new MemoryStream();
        GraphSerializer.Serialize(buffer, item, new FastXmlSerializerOptions { PrettyPrint = false, WriteXmlDeclaration = false });
        Assert.Equal(xml, Encoding.UTF8.GetString(buffer.ToArray()));
        return GraphFixture.CrossRead(item, xml);
    }

    /// <summary>Creates a library with only core framework references.</summary>
    private static CSharpCompilation Compile(string name, string source) =>
        CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
             MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    /// <summary>Returns a loadable image or reports compiler diagnostics for this link in the chain.</summary>
    private static byte[] Emit(Compilation compilation)
    {
        using var buffer = new MemoryStream();
        var result = compilation.Emit(buffer);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return buffer.ToArray();
    }

    /// <summary>Only the static test assembly supplies a generator and assembly marker.</summary>
    static partial void GenerateSerializer(ref CSharpCompilation consumer);

    /// <summary>Declares the public identity contract.</summary>
    public interface IIdentified
    {
        /// <summary>Gets or sets the identifier.</summary>
        public int Id { get; set; }

        /// <summary>Gets or sets the tracking code.</summary>
        public string? Code { get; set; }
    }

    /// <summary>Combines interface and concrete members.</summary>
    public sealed class Parcel : IIdentified
    {
        /// <summary>Stores the parcel weight.</summary>
        public int Weight { get; set; }

        /// <inheritdoc/>
        public int Id { get; set; }

        /// <inheritdoc/>
        public string? Code { get; set; }

        /// <summary>Gets a computed value outside the XML mapping.</summary>
        public int DoubleWeight => Weight * 2;
    }
}
