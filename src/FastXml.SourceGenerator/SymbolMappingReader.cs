using System.Xml;
using FastXml.Mapping;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FastXml.SourceGenerator;

/// <summary>Converts Roslyn declarations to a checked graph of reachable models.</summary>
internal sealed partial class SymbolMappingReader
{
    private readonly List<INamedTypeSymbol> _models = [];
    private readonly Dictionary<INamedTypeSymbol, int> _indices = new(SymbolEqualityComparer.Default);

    /// <summary>Assigns indices before discovery so recursive member types reuse their existing plan.</summary>
    internal static IReadOnlyList<TypeMapping>? Read(INamedTypeSymbol root, SourceProductionContext context, Location? marker)
    {
        var reader = new SymbolMappingReader();
        reader.Index(root);
        var mappings = new List<TypeMapping>();
        for (int i = 0; i < reader._models.Count; i++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var mapping = reader.ReadType(reader._models[i], context, marker);
            if (mapping is null)
            {
                return null;
            }

            mappings.Add(mapping);
        }

        if (MappingValidator.FindConflict(mappings) is { } conflict)
        {
            var model = reader._models[conflict.Index];
            Report(context, model.GetMembers(conflict.Member).FirstOrDefault() ?? model, marker,
                "Use unique valid XML names within each namespace and keep text separate from child elements.");
            return null;
        }

        return mappings;
    }

    /// <summary>Queues a closed model once per root, including self-references.</summary>
    private int Index(INamedTypeSymbol model)
    {
        if (!_indices.TryGetValue(model, out int index))
        {
            index = _models.Count;
            _indices.Add(model, index);
            _models.Add(model);
        }

        return index;
    }

    /// <summary>Reads one public model, reporting the first unsupported declaration at its source.</summary>
    private TypeMapping? ReadType(INamedTypeSymbol model, SourceProductionContext context, Location? marker)
    {
        if (model.TypeKind is not (TypeKind.Class or TypeKind.Struct) || model.IsReadOnly || model.IsRefLikeType || model.IsStatic || model.IsUnboundGenericType || model.SpecialType != SpecialType.None ||
            Scalar(model) != ScalarKind.Empty || model.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
            (!model.IsAbstract && !model.InstanceConstructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0)) ||
            !IsAccessible(model) || model.AllInterfaces.Any(i => i.ToDisplayString() is
                "System.Collections.IEnumerable" or "System.Xml.Serialization.IXmlSerializable"))
        {
            Report(context, model, marker, "Use a public mutable struct, a class with a public parameterless constructor or an abstract base with included types.");
            return null;
        }

        var attributes = XmlAttributes(model);
        if (attributes.Any(a => !IsSupported(a, "XmlRootAttribute", "ElementName", "IsNullable", "Namespace") &&
            !IsSupported(a, "XmlTypeAttribute", "TypeName", "Namespace") && a.AttributeClass!.Name != "XmlIncludeAttribute"))
        {
            Report(context, model, marker, "Use XmlRoot, XmlType or XmlInclude on a model.");
            return null;
        }

        var root = attributes.FirstOrDefault(a => a.AttributeClass!.Name == "XmlRootAttribute");
        var type = attributes.FirstOrDefault(a => a.AttributeClass!.Name == "XmlTypeAttribute");
        string name = Name(root, "ElementName") ?? Name(type, "TypeName") ?? model.Name;
        string rootNamespace = Namespace(root) ?? "";
        if (!MappingValidator.IsValidName(name) || !ValidNamespace(rootNamespace) ||
            (model.IsGenericType && _indices[model] == 0 && Name(root, "ElementName") is null && Name(type, "TypeName") is null))
        {
            Report(context, model, marker, "Supply a valid unqualified XML root name.");
            return null;
        }

        string xmlType = Name(type, "TypeName") ?? model.Name;
        string? typeNamespace = Namespace(type);
        var included = ReadIncludes(model, attributes, xmlType, typeNamespace, rootNamespace);
        if (!MappingValidator.IsValidName(xmlType) || !ValidNamespace(typeNamespace) || included is null ||
            (model.IsAbstract && included.Count == 0))
        {
            Report(context, model, marker, "Use distinct concrete XmlInclude subtypes with valid names in the declared type namespace.");
            return null;
        }

        var members = new List<MemberMapping>();
        var orders = new HashSet<int>();
        var hierarchy = new Stack<INamedTypeSymbol>();
        for (var level = model; level is not null && level.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType); level = level.BaseType)
        {
            hierarchy.Push(level);
        }

        foreach (var level in hierarchy)
        {
            var metadata = XmlAttributes(level);
            if (metadata.Any(a => a.AttributeClass!.Name is not ("XmlRootAttribute" or "XmlTypeAttribute" or "XmlIncludeAttribute")))
            {
                Report(context, level, marker, "XML metadata on base types is not supported.");
                return null;
            }

            string? memberNamespace = Namespace(metadata.FirstOrDefault(a => a.AttributeClass!.Name == "XmlTypeAttribute")) ?? typeNamespace;
            int first = members.Count;
            foreach (var symbol in level.GetMembers().OrderBy(s => s is IFieldSymbol ? 0 : 1))
            {
                if (!TryAdd(symbol, memberNamespace, members, out var error))
                {
                    Report(context, symbol, marker, error);
                    return null;
                }
            }

            // Sort each declaring level separately so base members always come first.
            if (members.Skip(first).Any(m => m.Order.HasValue))
            {
                var sorted = members.Skip(first).OrderBy(m => m.Order).ToArray();
                for (int i = 0; i < sorted.Length; i++)
                {
                    members[first + i] = sorted[i];
                }
            }
        }

        if (members.Any(m => m.Order.HasValue) && members.Where(m => !m.Attribute && !m.Text)
            .Any(m => m.Order is not int order || order < 0 || !orders.Add(order)))
        {
            Report(context, model, marker, "Give every element and array in the hierarchy a unique nonnegative Order.");
            return null;
        }

        bool nullable = Nullable(root, !model.IsValueType);
        if (model.IsValueType && nullable)
        {
            Report(context, model, marker, "A struct root cannot be nillable.");
            return null;
        }

        return new TypeMapping(model.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), name, rootNamespace, nullable, members,
            model.IsAbstract, xmlType, typeNamespace, included, model.IsValueType);
    }

    /// <summary>Checks every containing type because the serializer is emitted beside the consumer's types.</summary>
    private static bool IsAccessible(INamedTypeSymbol model)
    {
        for (var type = model; type is not null; type = type.ContainingType)
        {
            if (type.DeclaredAccessibility != Accessibility.Public || type.IsFileLocal || !SyntaxFacts.IsValidIdentifier(type.Name))
            {
                return false;
            }
        }

        for (var ns = model.ContainingNamespace; !ns.IsGlobalNamespace; ns = ns.ContainingNamespace)
        {
            if (!SyntaxFacts.IsValidIdentifier(ns.Name))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Resolves each member once. A plain override reuses the inherited slot.</summary>
    private bool TryAdd(ISymbol symbol, string? memberNamespace, List<MemberMapping> members, out string error)
    {
        error = "Use public writable fields or properties and remove unsupported XML metadata.";
        if (symbol is not (IPropertySymbol or IFieldSymbol) || symbol.IsImplicitlyDeclared)
        {
            return true;
        }

        var attributes = XmlAttributes(symbol);
        if (attributes.Any(a => a.AttributeClass!.Name == "XmlIgnoreAttribute"))
        {
            return !symbol.IsOverride && symbol is not (IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true });
        }

        if (symbol.IsStatic || symbol.DeclaredAccessibility != Accessibility.Public ||
            symbol is IFieldSymbol { IsReadOnly: true } or IPropertySymbol { IsIndexer: true })
        {
            return attributes.Length == 0;
        }

        if (symbol.IsOverride)
        {
            // Virtual dispatch already reaches the override through the inherited slot.
            var inherited = members.FirstOrDefault(m => m.Name == symbol.Name);
            error = "Repeat the inherited XmlText or XmlAttribute with the same expanded name.";
            if (inherited is null || (!inherited.Attribute && !inherited.Text))
            {
                return attributes.Length == 0;
            }

            if (attributes.Length != 1)
            {
                return false;
            }

            var role = attributes[0];
            return inherited.Text
                ? IsSupported(role, "XmlTextAttribute")
                : IsSupported(role, "XmlAttributeAttribute", "AttributeName", "Namespace") &&
                    inherited.MatchesAttribute(Name(role, "AttributeName"), Namespace(role));
        }

        if (symbol is IPropertySymbol { SetMethod: null } readOnly)
        {
            return attributes.Length == 0 && Scalar(readOnly.Type) != ScalarKind.Empty;
        }

        if (symbol is IPropertySymbol property && (property.IsRequired || property.SetMethod?.IsInitOnly == true ||
            property.GetMethod?.DeclaredAccessibility != Accessibility.Public ||
            property.SetMethod?.DeclaredAccessibility != Accessibility.Public) ||
            symbol is IFieldSymbol { IsRequired: true } || members.Any(m => m.Name == symbol.Name))
        {
            return false;
        }

        if (symbol.GetAttributes().Any(a =>
            a.AttributeClass?.ToDisplayString() == "System.ComponentModel.DefaultValueAttribute") ||
            symbol.ContainingType.GetMembers("ShouldSerialize" + symbol.Name).OfType<IMethodSymbol>().Any())
        {
            error = "Remove conflicting roles or unsupported conditional serialization metadata.";
            return false;
        }

        if (FindSpecified(symbol) is not { } specified)
        {
            error = $"Use a public instance Boolean field or readable property named '{symbol.Name}Specified' with a public setter or no setter.";
            return false;
        }

        var valueType = symbol is IFieldSymbol field ? field.Type : ((IPropertySymbol)symbol).Type;
        var member = MapValue(symbol.Name, valueType, attributes, memberNamespace, specified, out error);
        if (member is null)
        {
            return false;
        }

        if (!SyntaxFacts.IsValidIdentifier(symbol.Name))
        {
            error = "Use a valid C# member name.";
            return false;
        }

        members.Add(member);
        return true;
    }

    /// <summary>Finds the companion from the declaring type, independently of its own XML role or XmlIgnore.</summary>
    private static SpecifiedAccess? FindSpecified(ISymbol member)
    {
        string name = member.Name + "Specified";
        for (var level = member.ContainingType; level is not null; level = level.BaseType)
        {
            foreach (var candidate in level.GetMembers(name))
            {
                if (candidate.DeclaredAccessibility != Accessibility.Public || candidate is not (IFieldSymbol or IPropertySymbol))
                {
                    continue;
                }

                return candidate switch
                {
                    { IsStatic: true } => null,
                    IFieldSymbol { Type.SpecialType: SpecialType.System_Boolean } field =>
                        field.IsReadOnly ? SpecifiedAccess.ReadOnly : SpecifiedAccess.ReadWrite,
                    IPropertySymbol
                    {
                        Type.SpecialType: SpecialType.System_Boolean,
                        IsIndexer: false,
                        GetMethod.DeclaredAccessibility: Accessibility.Public
                    } property => property.SetMethod switch
                    {
                        null => SpecifiedAccess.ReadOnly,
                        { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false } => SpecifiedAccess.ReadWrite,
                        _ => null
                    },
                    _ => null
                };
            }
        }

        return SpecifiedAccess.None;
    }

    /// <summary>Resolves an ordinary member or the item type and shape of a sequence.</summary>
    private MemberMapping? MapValue(string name, ITypeSymbol declared, AttributeData[] attributes, string? memberNamespace,
        SpecifiedAccess specified, out string error)
    {
        error = "Use an element, scalar attribute, text value, one-dimensional array or List<T>.";
        var roles = attributes.Where(a => a.AttributeClass!.Name is "XmlArrayAttribute" or "XmlElementAttribute").ToArray();
        int? order = Order(roles.FirstOrDefault());
        if (roles.Any(a => Order(a) != order))
        {
            error = "Use the same Order on all element choices.";
            return null;
        }

        var item = ItemType(declared);
        bool collection = item is not null;
        var value = item ?? declared;
        if (attributes.Any(a => a.AttributeClass!.Name is "XmlElementAttribute" or "XmlArrayItemAttribute" && ChoiceType(a) is not null))
        {
            error = "Use unique element names and distinct concrete types assignable to this member.";
            return MapChoices(name, declared, value, collection, attributes, memberNamespace, order, specified);
        }

        var underlying = Underlying(value);
        bool optional = underlying is not null;
        var scalar = Scalar(underlying ?? value);
        IReadOnlyDictionary<string, string>? tokens = null;
        if (scalar == ScalarKind.Enum && (tokens = EnumTokens((INamedTypeSymbol)(underlying ?? value))) is null)
        {
            error = "Use an accessible non-flags enum with unique values and XML tokens.";
            return null;
        }

        int nested = -1;
        if (scalar == ScalarKind.Empty)
        {
            int remaining = 512;
            if ((underlying ?? value) is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct, SpecialType: SpecialType.None } model ||
                ItemType(model) is not null || !FiniteGeneric(model, 0, ref remaining))
            {
                return null;
            }

            nested = Index(model);
        }

        var role = attributes.FirstOrDefault(a => a.AttributeClass!.Name != "XmlArrayItemAttribute");
        var itemRole = attributes.FirstOrDefault(a => a.AttributeClass!.Name == "XmlArrayItemAttribute");
        if (attributes.Length != (role is null ? 0 : 1) + (itemRole is null ? 0 : 1))
        {
            return null;
        }

        bool attribute = role?.AttributeClass?.Name == "XmlAttributeAttribute";
        bool text = role?.AttributeClass?.Name == "XmlTextAttribute";
        bool flat = collection && role?.AttributeClass?.Name == "XmlElementAttribute";
        string xmlName = Name(role, attribute ? "AttributeName" : "ElementName") ?? name;
        string? ns = Namespace(role) ?? (attribute ? null : memberNamespace);
        if (!ValidNamespace(ns) && !(attribute && ns == "http://www.w3.org/XML/1998/namespace"))
        {
            error = "Use a valid XML namespace binding.";
            return null;
        }

        bool nullable = Nullable(role, !collection && optional);
        CollectionMapping? sequence = null;
        if (collection)
        {
            if (!optional && !flat && value is INamedTypeSymbol { IsGenericType: true } && Name(itemRole, "ElementName") is null &&
                Name(XmlAttributes(value).FirstOrDefault(a => a.AttributeClass!.Name == "XmlTypeAttribute"), "TypeName") is null)
            {
                error = "Specify an XmlArrayItem or XmlType name for generic items.";
                return null;
            }

            sequence = MapCollection(declared, value, scalar, role, itemRole, flat, xmlName, memberNamespace);
            if (sequence is null)
            {
                error = "Use XmlArray with one valid XmlArrayItem, or a single XmlElement for flat items.";
                return null;
            }
        }
        else if (itemRole is not null || (role is not null &&
            !IsSupported(role, "XmlElementAttribute", "ElementName", "IsNullable", "Namespace", "Order") &&
            !(nested < 0 && (IsSupported(role, "XmlAttributeAttribute", "AttributeName", "Namespace") || IsSupported(role, "XmlTextAttribute")))) ||
            (value.IsValueType && nullable != optional) || (optional && (attribute || text)))
        {
            return null;
        }

        return new MemberMapping(name, xmlName, attribute, scalar, nested, nullable, text, ns,
            sequence, specified, optionalValue: optional, enumTokens: tokens, order: order, structValue: value.IsValueType && nested >= 0);
    }

    /// <summary>Limits expanding generic definitions such as recursive models that add a type argument level per edge.</summary>
    private static bool FiniteGeneric(ITypeSymbol value, int depth, ref int remaining)
    {
        // A definition can duplicate a type argument at each level, so depth alone cannot bound the work.
        if (depth >= 128 || --remaining < 0)
        {
            return false;
        }

        if (value is IArrayTypeSymbol array)
        {
            return FiniteGeneric(array.ElementType, depth + 1, ref remaining);
        }

        if (value is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var argument in named.TypeArguments)
        {
            if (!FiniteGeneric(argument, depth + 1, ref remaining))
            {
                return false;
            }
        }

        return named.ContainingType is null || FiniteGeneric(named.ContainingType, depth + 1, ref remaining);
    }

    /// <summary>Identifies supported sequence shapes. Binary data has a separate scalar contract.</summary>
    private static ITypeSymbol? ItemType(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol { IsSZArray: true } array when array.ElementType.SpecialType != SpecialType.System_Byte => array.ElementType,
        INamedTypeSymbol named when named.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.List<T>" =>
            named.TypeArguments[0],
        _ => null
    };

    /// <summary>Separates wrapper presence from item nullability and validates collection metadata.</summary>
    private static CollectionMapping? MapCollection(ITypeSymbol declared, ITypeSymbol item, ScalarKind scalar,
        AttributeData? role, AttributeData? itemRole, bool flat, string xmlName, string? memberNamespace)
    {
        if (flat)
        {
            if (itemRole is not null || !IsSupported(role!, "XmlElementAttribute", "ElementName", "IsNullable", "Namespace", "Order"))
            {
                return null;
            }

            itemRole = role;
        }
        else if ((role is not null && !IsSupported(role, "XmlArrayAttribute", "ElementName", "IsNullable", "Namespace", "Order")) ||
            (itemRole is not null && !IsSupported(itemRole, "XmlArrayItemAttribute", "ElementName", "IsNullable", "Namespace")))
        {
            return null;
        }

        var underlying = Underlying(item);
        bool nullable = Nullable(itemRole, underlying is not null || (!flat && item.IsReferenceType));
        string itemName = flat ? xmlName : Name(itemRole, "ElementName") ?? DefaultItemName(underlying ?? item, scalar);
        if ((item.IsValueType && nullable != (underlying is not null)) || !MappingValidator.IsValidName(itemName) ||
            !ValidNamespace(Namespace(role)) || !ValidNamespace(Namespace(itemRole)))
        {
            return null;
        }

        var format = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
        return new CollectionMapping(declared is IArrayTypeSymbol, flat, item.ToDisplayString(format),
            itemName, Namespace(itemRole) ?? (flat ? memberNamespace : null), nullable);
    }

    /// <summary>Uses the XML primitive name or the object's type name, independently of its document root.</summary>
    private static string DefaultItemName(ITypeSymbol item, ScalarKind scalar) => scalar switch
    {
        ScalarKind.Boolean => "boolean",
        ScalarKind.SByte => "byte",
        ScalarKind.Byte => "unsignedByte",
        ScalarKind.UInt16 => "unsignedShort",
        ScalarKind.UInt32 => "unsignedInt",
        ScalarKind.UInt64 => "unsignedLong",
        ScalarKind.Guid => "guid",
        ScalarKind.DateTime => "dateTime",
        ScalarKind.DateTimeOffset => "dateTimeOffset",
        ScalarKind.Binary => "base64Binary",
        ScalarKind.Empty or ScalarKind.Enum => Name(XmlAttributes(item).FirstOrDefault(a => a.AttributeClass!.Name == "XmlTypeAttribute"), "TypeName") ?? item.Name,
        _ => item.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat).TrimEnd('?')
    };

    /// <summary>Distinguishes an omitted position from an explicitly specified negative position.</summary>
    private static int? Order(AttributeData? attribute) =>
        attribute?.NamedArguments.FirstOrDefault(p => p.Key == "Order").Value.Value as int?;

    /// <summary>Returns the explicit nil policy or the role's default.</summary>
    private static bool Nullable(AttributeData? attribute, bool fallback) =>
        attribute?.NamedArguments.FirstOrDefault(p => p.Key == "IsNullable").Value.Value as bool? ?? fallback;

    /// <summary>A missing namespace inherits the current element's namespace.</summary>
    private static string? Namespace(AttributeData? attribute) =>
        attribute?.NamedArguments.FirstOrDefault(p => p.Key == "Namespace").Value.Value as string;

    /// <summary>Rejects illegal XML characters and reserved default namespace bindings before source emission.</summary>
    private static bool ValidNamespace(string? value)
    {
        if (value is null)
        {
            return true;
        }

        try
        {
            return XmlConvert.VerifyXmlChars(value) is not ("http://www.w3.org/2000/xmlns/" or "http://www.w3.org/XML/1998/namespace");
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /// <summary>Selects only scalars with matching XML conversions in both directions.</summary>
    private static ScalarKind Scalar(ITypeSymbol type) => type.SpecialType switch
    {
        SpecialType.System_String => ScalarKind.String,
        SpecialType.System_Boolean => ScalarKind.Boolean,
        SpecialType.System_SByte => ScalarKind.SByte,
        SpecialType.System_Byte => ScalarKind.Byte,
        SpecialType.System_Int16 => ScalarKind.Int16,
        SpecialType.System_UInt16 => ScalarKind.UInt16,
        SpecialType.System_Int32 => ScalarKind.Int32,
        SpecialType.System_UInt32 => ScalarKind.UInt32,
        SpecialType.System_Int64 => ScalarKind.Int64,
        SpecialType.System_UInt64 => ScalarKind.UInt64,
        SpecialType.System_Decimal => ScalarKind.Decimal,
        SpecialType.System_Single => ScalarKind.Single,
        SpecialType.System_Double => ScalarKind.Double,
        SpecialType.System_DateTime => ScalarKind.DateTime,
        _ when type.TypeKind == TypeKind.Enum => ScalarKind.Enum,
        _ when type is IArrayTypeSymbol { IsSZArray: true, ElementType.SpecialType: SpecialType.System_Byte } => ScalarKind.Binary,
        _ when type.ToDisplayString() == "System.Guid" => ScalarKind.Guid,
        _ when type.ToDisplayString() == "System.DateTimeOffset" => ScalarKind.DateTimeOffset,
        _ => ScalarKind.Empty
    };

    /// <summary>Returns the scalar wrapped by Nullable or null for a non-nullable type.</summary>
    private static ITypeSymbol? Underlying(ITypeSymbol value) =>
        value is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named
            ? named.TypeArguments[0] : null;

    /// <summary>Builds a bijection between fully qualified enum constants and wire tokens.</summary>
    private static Dictionary<string, string>? EnumTokens(INamedTypeSymbol type)
    {
        if (!IsAccessible(type) || type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute"))
        {
            return null;
        }

        string prefix = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
        var values = new HashSet<object>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
        {
            var attributes = XmlAttributes(field);
            string token = Name(attributes.FirstOrDefault(), "Name") ?? field.Name;
            if (attributes.Any(a => !IsSupported(a, "XmlEnumAttribute", "Name")) ||
                !SyntaxFacts.IsValidIdentifier(field.Name) || !names.Add(token) || !values.Add(field.ConstantValue!))
            {
                return null;
            }

            tokens.Add(prefix + ".@" + field.Name, token);
        }

        return tokens.Count == 0 ? null : tokens;
    }

    /// <summary>Includes unknown XML metadata so unsupported roles produce diagnostics.</summary>
    private static AttributeData[] XmlAttributes(ISymbol symbol) => symbol.GetAttributes()
        .Where(a => a.AttributeClass?.ContainingNamespace.ToDisplayString() == "System.Xml.Serialization").ToArray();

    /// <summary>Accepts only the name constructor and the explicitly supported named arguments.</summary>
    private static bool IsSupported(AttributeData attribute, string name, params string[] settings) =>
        attribute.AttributeClass!.Name == name &&
        attribute.ConstructorArguments.All(a => a.Type?.SpecialType == SpecialType.System_String) &&
        attribute.NamedArguments.All(a => settings.Contains(a.Key));

    /// <summary>Uses the named argument in preference to the constructor argument.</summary>
    private static string? Name(AttributeData? attribute, string setting)
    {
        if (attribute is null)
        {
            return null;
        }

        var value = attribute.NamedArguments.FirstOrDefault(a => a.Key == setting).Value.Value as string ??
            attribute.ConstructorArguments.FirstOrDefault(a => a.Type?.SpecialType == SpecialType.System_String).Value as string;
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>Uses the assembly marker as the location for external model declarations.</summary>
    private static void Report(SourceProductionContext context, ISymbol symbol, Location? marker, string message)
    {
        var location = symbol.Locations.FirstOrDefault(l => l.IsInSource) ?? marker;
        context.ReportDiagnostic(Diagnostic.Create(FastXmlSourceGenerator.InvalidModel, location, symbol.ToDisplayString(), message));
    }
}
