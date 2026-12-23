using System.Reflection;
using System.Xml.Serialization;
using FastXml.Dynamic.Tests.Mapping;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Dynamic.Tests.Serialization;

/// <summary>Compiles model declarations without any source generator or registration.</summary>
internal static class RuntimeModelFixture
{
    private static readonly MetadataReference[] _references =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location),
        MetadataReference.CreateFromFile(typeof(XmlRootAttribute).Assembly.Location)
    ];

    /// <summary>Creates a plain consumer compilation with no serializer code.</summary>
    internal static CSharpCompilation Compile(params SyntaxTree[] trees) =>
        CSharpCompilation.Create("RuntimeModelTests", trees, _references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    /// <summary>Exercises each independently compiled root through the dynamic entry point.</summary>
    internal static void Verify(CSharpCompilation input, params (string Root, string Xml)[] documents)
    {
        var assembly = Load(input);
        var check = typeof(RuntimeModelFixture).GetMethod(nameof(CheckModel), BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var (root, xml) in documents)
        {
            var type = assembly.GetType(root, throwOnError: true)!;
            check.MakeGenericMethod(type).CreateDelegate<Action<string>>()(xml);
        }
    }

    /// <summary>Checks that invalid model metadata is rejected before stream access.</summary>
    internal static void VerifyInvalid(CSharpCompilation input, string root)
    {
        var type = Load(input).GetType(root, throwOnError: true)!;
        var check = typeof(RuntimeModelFixture).GetMethod(nameof(CheckInvalid), BindingFlags.Static | BindingFlags.NonPublic)!;
        check.MakeGenericMethod(type).CreateDelegate<Action>()();
    }

    /// <summary>Loads a uniquely identified consumer containing only model definitions.</summary>
    private static Assembly Load(CSharpCompilation input)
    {
        using var buffer = new MemoryStream();
        var emitted = input.Emit(buffer);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        return Assembly.Load(buffer.ToArray());
    }

    /// <summary>Uses the reference reader to construct the model from independent XML.</summary>
    private static void CheckModel<T>(string xml) =>
        RuntimeMappingFixture.CrossRead(MappingFixture.Read<T>(xml), xml);

    /// <summary>Requires consistent mapping errors in both directions without reading or writing bytes.</summary>
    private static void CheckInvalid<T>()
    {
        using var output = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Serialize(output, default(T)!));
        Assert.Equal(0, output.Length);
        Assert.True(output.CanWrite);
        using var input = new MemoryStream("<Sample/>"u8.ToArray());
        Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Deserialize<T>(input));
        Assert.Equal(0, input.Position);
        Assert.True(input.CanRead);
    }
}
