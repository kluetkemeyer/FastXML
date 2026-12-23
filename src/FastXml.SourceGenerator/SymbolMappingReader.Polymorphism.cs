using FastXml.Mapping;
using Microsoft.CodeAnalysis;

namespace FastXml.SourceGenerator;

/// <summary>Validates type permissions independently for declarations and individual member sites.</summary>
internal sealed partial class SymbolMappingReader
{
    /// <summary>Allows only concrete descendants with a unique XML identity in the declared namespace.</summary>
    private List<int>? ReadIncludes(INamedTypeSymbol model, AttributeData[] attributes, string xmlType,
        string? typeNamespace, string rootNamespace)
    {
        var indices = new List<int>();
        var names = new HashSet<string>(StringComparer.Ordinal) { xmlType };
        foreach (var attribute in attributes.Where(a => a.AttributeClass!.Name == "XmlIncludeAttribute"))
        {
            if (ChoiceType(attribute) is not { } target || !ConcreteChoice(target, model) ||
                SymbolEqualityComparer.Default.Equals(model, target))
            {
                return null;
            }

            var type = XmlAttributes(target).FirstOrDefault(a => a.AttributeClass!.Name == "XmlTypeAttribute");
            string? name = Name(type, "TypeName");
            if ((target.IsGenericType && name is null) || !names.Add(name ?? target.Name) ||
                (Namespace(type) ?? rootNamespace) != (typeNamespace ?? rootNamespace))
            {
                return null;
            }

            indices.Add(Index(target));
        }

        return indices;
    }

    /// <summary>Builds a closed list of concrete alternatives without registering them on the base type.</summary>
    private MemberMapping? MapChoices(string name, ITypeSymbol declared, ITypeSymbol value, bool collection,
        AttributeData[] attributes, string? memberNamespace, int? order, SpecifiedAccess specified)
    {
        var wrapper = attributes.FirstOrDefault(a => a.AttributeClass!.Name == "XmlArrayAttribute");
        bool wrapped = attributes.Any(a => a.AttributeClass!.Name == "XmlArrayItemAttribute");
        string xmlName = Name(wrapper, "ElementName") ?? name;
        string? xmlNamespace = Namespace(wrapper) ?? memberNamespace;
        if ((wrapped && !collection) || !ValidNamespace(xmlNamespace) ||
            (wrapper is not null && (!wrapped || !IsSupported(wrapper, "XmlArrayAttribute", "ElementName", "Namespace", "IsNullable", "Order"))))
        {
            return null;
        }

        var choices = new List<ElementChoice>();
        string role = wrapped ? "XmlArrayItemAttribute" : "XmlElementAttribute";
        foreach (var attribute in attributes)
        {
            if (attribute == wrapper)
            {
                continue;
            }

            if (attribute.AttributeClass!.Name != role || attribute.NamedArguments.Any(p =>
                p.Key is not ("ElementName" or "Type" or "Namespace" or "IsNullable") && (wrapped || p.Key != "Order")) ||
                ChoiceType(attribute) is not { } target || !ConcreteChoice(target, value))
            {
                return null;
            }

            string typeName = target.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string element = Name(attribute, "ElementName") ??
                (wrapped || attributes.Length > 1 ? DefaultItemName(target, ScalarKind.Empty) : name);
            string? ns = Namespace(attribute) ?? (wrapped ? null : memberNamespace);
            if (!MappingValidator.IsValidName(element) || !ValidNamespace(ns) ||
                choices.Any(c => c.TypeName == typeName))
            {
                return null;
            }

            choices.Add(new ElementChoice(element, ns, typeName, Index(target), Nullable(attribute, wrapped)));
        }

        var sequence = collection ? new CollectionMapping(declared is IArrayTypeSymbol, !wrapped,
            value.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
                SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier)),
            choices[0].Name, choices[0].XmlNamespace, choices.Count == 1 && choices[0].Nullable) : null;
        bool nullable = wrapped ? Nullable(wrapper, false) : !collection && choices.Count == 1 && choices[0].Nullable;
        return new MemberMapping(name, wrapped ? xmlName : choices[0].Name, false, ScalarKind.Empty,
            -1, nullable, false, wrapped ? xmlNamespace : choices[0].XmlNamespace, sequence, specified, choices, order: order);
    }

    /// <summary>Accepts a Type from the constructor or the named argument.</summary>
    private static INamedTypeSymbol? ChoiceType(AttributeData attribute) =>
        (attribute.NamedArguments.FirstOrDefault(p => p.Key == "Type").Value.Value ??
            attribute.ConstructorArguments.FirstOrDefault(a => a.Kind == TypedConstantKind.Type).Value) as INamedTypeSymbol;

    /// <summary>Requires a closed public class equal to or derived from the declared model.</summary>
    private static bool ConcreteChoice(INamedTypeSymbol target, ITypeSymbol declared)
    {
        if (target.TypeKind != TypeKind.Class || target.IsAbstract || target.IsUnboundGenericType ||
            declared.TypeKind != TypeKind.Class || !IsAccessible(target))
        {
            return false;
        }

        for (var level = target; level is not null; level = level.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(level, declared))
            {
                return true;
            }
        }

        return false;
    }
}
