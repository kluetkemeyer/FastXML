using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using FastXml.SourceGenerator;
using FastXml.Tests.Mapping;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastXml.Tests.Serialization;

/// <summary>Keeps the Roslyn driver across edits while each test owns its compilation history.</summary>
internal sealed class GeneratorFixture
{
    private static readonly MetadataReference[] _references =
    [
        MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Xml.ReaderWriter").Location),
        MetadataReference.CreateFromFile(Assembly.Load("System.Collections").Location),
        MetadataReference.CreateFromFile(typeof(XmlRootAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(FastXmlSerializableAttribute).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(FastXmlWriter).Assembly.Location)
    ];

    private GeneratorDriver _driver = CSharpGeneratorDriver.Create(
        [new FastXmlSourceGenerator().AsSourceGenerator()],
        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    /// <summary>Creates a consumer compilation without any generated trees.</summary>
    internal static CSharpCompilation Compile(params SyntaxTree[] trees) =>
        CSharpCompilation.Create("ModelTests", trees, _references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    /// <summary>Updates the same driver and checks the consumer even when a mapping diagnostic is expected.</summary>
    internal GeneratorDriverRunResult Run(CSharpCompilation input, out Compilation output)
    {
        _driver = _driver.RunGeneratorsAndUpdateCompilation(input, out output, out _);
        Assert.DoesNotContain(output.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        return _driver.GetRunResult();
    }

    /// <summary>Emits the current revision and exercises its registrations against independent XML documents.</summary>
    internal GeneratorRunResult Verify(CSharpCompilation input, params (string Root, string Xml)[] documents)
    {
        var run = Run(input, out var output);
        Assert.Empty(run.Diagnostics);
        var result = Assert.Single(run.Results);
        Assert.Equal(documents.Length, result.GeneratedSources.Length);

        using var buffer = new MemoryStream();
        var emitted = output.Emit(buffer);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        // Loading each image separately gives every revision its own closed registration slots.
        var assembly = Assembly.Load(buffer.ToArray());
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        var check = typeof(GeneratorFixture).GetMethod(nameof(CheckModel), BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var (root, xml) in documents)
        {
            var type = assembly.GetType(root, throwOnError: true)!;
            check.MakeGenericMethod(type).CreateDelegate<Action<string>>()(xml);
        }

        return result;
    }

    /// <summary>Uses the reference reader to construct the model and checks both serializers in both directions.</summary>
    private static void CheckModel<T>(string xml) =>
        GeneratedMappingFixture.CrossRead(MappingFixture.Read<T>(xml), xml);
}
