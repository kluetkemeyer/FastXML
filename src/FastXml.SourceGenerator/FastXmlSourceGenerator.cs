using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace FastXml.SourceGenerator;

/// <summary>Generates static registrations for explicit assembly-level markers.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class FastXmlSourceGenerator : IIncrementalGenerator
{
    internal static readonly DiagnosticDescriptor InvalidModel = new(
        "FXM001", "Invalid XML mapping", "Cannot generate '{0}': {1}", "FastXml", DiagnosticSeverity.Error, true);

    /// <summary>Discovers assembly markers and tracks model changes across syntax trees.</summary>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterSourceOutput(context.CompilationProvider, Generate);
    }

    /// <summary>Emits one deterministic source per selected root and diagnoses duplicate markers.</summary>
    private static void Generate(SourceProductionContext context, Compilation compilation)
    {
        var marker = compilation.GetTypeByMetadataName("FastXml.FastXmlSerializableAttribute");
        if (marker is null)
        {
            return;
        }

        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, marker))
            {
                continue;
            }

            var location = attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation();
            if (attribute.ConstructorArguments.Length != 1 || attribute.ConstructorArguments[0].Value is not INamedTypeSymbol model)
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidModel, location, "root", "Specify a supported class or mutable struct."));
                continue;
            }

            if (!seen.Add(model))
            {
                context.ReportDiagnostic(Diagnostic.Create(InvalidModel, location, model.Name, "Remove the duplicate registration."));
                continue;
            }

            var mapping = SymbolMappingReader.Read(model, context, location);
            if (mapping is not null)
            {
                string source = SerializerEmitter.Emit(mapping, seen.Count);
                context.AddSource($"FastXml{seen.Count}.g.cs", SourceText.From(source, Encoding.UTF8));
            }
        }
    }
}
