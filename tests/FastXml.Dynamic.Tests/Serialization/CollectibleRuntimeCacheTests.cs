using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Xml.Serialization;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Dynamic.Tests.Serialization;

/// <summary>Checks that runtime mappings release collectible roots and their dependencies.</summary>
public sealed class CollectibleRuntimeCacheTests
{
    /// <summary>Only the collection item comes from the unloadable context.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollectionMemberReleasesItemType(bool useArray)
    {
        AssertCollected(UseCollectionMember(useArray));
    }

    /// <summary>Emitted models must disappear without an explicit context unload.</summary>
    [Fact]
    public void RunAndCollectReleasesModelAndAssembly()
    {
        AssertCollected(UseEmittedModel());
    }

    /// <summary>Keeps all strong references to the closed root and item in a separate stack frame.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (string Name, WeakReference Reference)[] UseCollectionMember(bool useArray)
    {
        var model = RuntimeModelFixture.Compile(CSharpSyntaxTree.ParseText("public class Item { public int Id; }"));
        using var buffer = new MemoryStream();
        var result = model.Emit(buffer);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        buffer.Position = 0;
        var context = new AssemblyLoadContext("collection-item", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(buffer);
            var item = assembly.GetType("Item", throwOnError: true)!;
            var collection = useArray ? item.MakeArrayType() : typeof(List<>).MakeGenericType(item);
            var root = typeof(Envelope<>).MakeGenericType(collection);
            Exercise(root, "<Envelope><Items><Item><Id>5</Id></Item><Item><Id>9</Id></Item></Items></Envelope>");
            return [("item type", new(item)), ("item assembly", new(assembly)), ("load context", new(context))];
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>Releases the emit builders and runtime type before collection starts.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (string Name, WeakReference Reference)[] UseEmittedModel()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("RuntimeItem"), AssemblyBuilderAccess.RunAndCollect);
        var builder = assembly.DefineDynamicModule("Model").DefineType("Item", TypeAttributes.Public);
        builder.DefineField("Id", typeof(int), FieldAttributes.Public);
        var item = builder.CreateType()!;
        Assert.True(item.IsCollectible);
        Exercise(item, "<Item><Id>7</Id></Item>");
        // Observe the runtime assembly itself, since the builder wrapper can die independently.
        return [("emitted type", new(item)), ("emitted assembly", new(item.Assembly))];
    }

    /// <summary>Closes the typed round trip over a root known only at runtime.</summary>
    private static void Exercise(Type root, string xml)
    {
        var method = typeof(CollectibleRuntimeCacheTests).GetMethod(nameof(RoundTrip), BindingFlags.Static | BindingFlags.NonPublic)!;
        method.MakeGenericMethod(root).CreateDelegate<Action<string>>()(xml);
    }

    /// <summary>Requires both directions to share one runtime mapping and preserve the independent document.</summary>
    private static void RoundTrip<T>(string xml)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        using var output = new MemoryStream();
        var value = FastDynamicXmlSerializer.Deserialize<T>(input);
        FastDynamicXmlSerializer.Serialize(output, value, new FastXmlSerializerOptions { PrettyPrint = false, WriteXmlDeclaration = false });
        Assert.Equal(xml, Encoding.UTF8.GetString(output.ToArray()));
        Assert.Equal(1, FastXmlSerializerCache.GenerationCount<T>());
    }

    /// <summary>Allows bounded finalization cycles and identifies any surviving targets.</summary>
    private static void AssertCollected((string Name, WeakReference Reference)[] targets)
    {
        for (int i = 0; i < 10 && targets.Any(target => target.Reference.IsAlive); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.All(targets, target => Assert.False(target.Reference.IsAlive, $"The {target.Name} is still alive."));
    }

    /// <summary>Host-defined root closed over a list or array of collectible items.</summary>
    [XmlRoot("Envelope")]
    public sealed class Envelope<TCollection>
    {
        /// <summary>Gets or sets the collection whose item type must be released.</summary>
        public TCollection Items { get; set; } = default!;
    }
}
