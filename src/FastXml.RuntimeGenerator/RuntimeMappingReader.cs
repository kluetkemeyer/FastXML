using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using FastXml.Mapping;
using static FastXml.Generation.XmlMetadata;

namespace FastXml.Generation;

/// <summary>Discovers one closed model graph before compiling or publishing any serializer.</summary>
internal sealed partial class RuntimeMappingReader
{
    private const BindingFlags _declared = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    private readonly Dictionary<Type, int> _indices = [];
    private readonly List<Type> _types = [];
    private readonly List<TypeMapping> _graph = [];
    private readonly List<RuntimeBinding[]> _bindings = [];

    /// <summary>Queues recursive edges by identity and validates every reachable namespace context.</summary>
    internal IRuntimeNode[] Build(Type root)
    {
        Index(root);
        for (int i = 0; i < _types.Count; i++)
        {
            _graph.Add(ReadModel(_types[i]));
        }

        if (MappingValidator.FindConflict(_graph) is { } conflict)
        {
            throw Invalid(_types[conflict.Index], $"Check '{conflict.Member}' for duplicate or reserved names and mixed content.");
        }

        // Every cycle has a backward edge. Simple forward-only graphs need no reference set.
        bool track = _graph.Where((model, index) => model.Included.Any(i => i <= index) ||
            model.Members.Any(m => (m.NestedIndex >= 0 && m.NestedIndex <= index) || m.Choices.Any(c => c.Index <= index))).Any();
        var nodes = new IRuntimeNode[_types.Count];
        for (int i = 0; i < nodes.Length; i++)
        {
            // Constructors capture the array. Only completed graphs can access its entries.
            var serializer = typeof(RuntimeSerializer<>).MakeGenericType(_types[i]);
            nodes[i] = (IRuntimeNode)Activator.CreateInstance(serializer,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DoNotWrapExceptions,
                null, [_graph[i], _bindings[i], nodes, track], null)!;
        }

        return nodes;
    }

    /// <summary>Indexes each model once and bounds generic expansion before following its members.</summary>
    private int Index(Type type)
    {
        if (!_indices.TryGetValue(type, out int index))
        {
            int remaining = 512;
            CheckShape(type, 0, ref remaining);
            index = _types.Count;
            _indices.Add(type, index);
            _types.Add(type);
        }

        return index;
    }

    /// <summary>Bounds both nesting and duplication of generic arguments in a single type expression.</summary>
    private static void CheckShape(Type type, int depth, ref int remaining)
    {
        if (depth >= 128 || --remaining < 0)
        {
            throw Invalid(type, "Reduce recursive generic expansion.");
        }

        if (type.HasElementType)
        {
            CheckShape(type.GetElementType()!, depth + 1, ref remaining);
        }

        foreach (var argument in type.GetGenericArguments())
        {
            CheckShape(argument, depth + 1, ref remaining);
        }
    }

    /// <summary>Validates construction, root identity, included types and inherited element order.</summary>
    private TypeMapping ReadModel(Type type)
    {
        if (!type.IsVisible || type.ContainsGenericParameters || type.IsByRefLike || type.IsPrimitive ||
            type == typeof(object) || type == typeof(ValueType) || type.IsDefined(typeof(IsReadOnlyAttribute), false) ||
            (!type.IsClass && !type.IsValueType) || type.IsSealed && type.IsAbstract ||
            (!type.IsValueType && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is null) ||
            Nullable.GetUnderlyingType(type) is not null || Scalar(type).Kind != ScalarKind.Empty ||
            typeof(IEnumerable).IsAssignableFrom(type) || typeof(IXmlSerializable).IsAssignableFrom(type))
        {
            throw Invalid(type, "Use a public mutable struct or a class with a public parameterless constructor.");
        }

        var metadata = Read(type);
        var root = metadata.FirstOrDefault(a => a.Role == typeof(XmlRootAttribute));
        var identity = metadata.FirstOrDefault(a => a.Role == typeof(XmlTypeAttribute));
        string xmlType = identity?.Name ?? type.Name.Split('`')[0];
        string name = root?.Name ?? xmlType;
        bool nullable = root?.Nullable ?? !type.IsValueType;
        if (!MappingValidator.IsValidName(name) || !MappingValidator.IsValidName(xmlType) ||
            (type.IsGenericType && _indices[type] == 0 && root?.Name is null && identity?.Name is null) ||
            (type.IsValueType && nullable))
        {
            throw Invalid(type, "Supply valid XML type and root names and disable nil for structs.");
        }

        var included = new List<int>();
        var names = new HashSet<string>(StringComparer.Ordinal) { xmlType };
        foreach (var include in metadata.Where(a => a.Role == typeof(XmlIncludeAttribute)))
        {
            var target = Concrete(type, type, include);
            var child = Read(target).FirstOrDefault(a => a.Role == typeof(XmlTypeAttribute));
            if (target == type || !names.Add(child?.Name ?? target.Name) || (target.IsGenericType && child?.Name is null) ||
                (child?.Namespace ?? root?.Namespace ?? "") != (identity?.Namespace ?? root?.Namespace ?? ""))
            {
                throw Invalid(type, "Use distinct XmlInclude descendants in the declared type namespace.");
            }

            included.Add(Index(target));
        }

        if (type.IsAbstract && included.Count == 0)
        {
            throw Invalid(type, "Declare concrete descendants using XmlInclude.");
        }

        var bindings = new List<RuntimeBinding>();
        var levels = new Stack<Type>();
        for (var level = type; level != null && level != typeof(object) && level != typeof(ValueType); level = level.BaseType)
        {
            levels.Push(level);
        }

        foreach (var level in levels)
        {
            var attributes = level == type ? metadata : Read(level);
            if (attributes.Any(a => a.Role != typeof(XmlRootAttribute) && a.Role != typeof(XmlTypeAttribute) && a.Role != typeof(XmlIncludeAttribute)))
            {
                throw Invalid(level, "Use only XmlRoot, XmlType and XmlInclude on models.");
            }

            string? ns = attributes.FirstOrDefault(a => a.Role == typeof(XmlTypeAttribute))?.Namespace ?? identity?.Namespace;
            var local = new List<RuntimeBinding>();
            foreach (var member in level.GetFields(_declared).Cast<MemberInfo>().Concat(level.GetProperties(_declared)))
            {
                if (Discover(member, bindings))
                {
                    if (bindings.Any(b => b.Member.Name == member.Name))
                    {
                        throw Invalid(member, "Do not hide inherited XML members.");
                    }

                    local.Add(MapMember(member, ns));
                }
            }

            bindings.AddRange(local.OrderBy(b => b.Mapping.Order));
        }

        var members = bindings.Select(b => b.Mapping).ToArray();
        var orders = new HashSet<int>();
        if (members.Any(m => m.Order.HasValue) && members.Any(m => !m.Attribute && !m.Text &&
            (m.Order is not int order || order < 0 || !orders.Add(order))))
        {
            throw Invalid(type, "Give all elements and arrays distinct nonnegative Order values.");
        }

        _bindings.Add([.. bindings]);
        return new TypeMapping(type.Name, name, root?.Namespace ?? "", nullable, members, type.IsAbstract,
            xmlType, identity?.Namespace, included, type.IsValueType);
    }

    /// <summary>Applies ignore, accessibility, mutability and override rules before mapping a slot.</summary>
    private static bool Discover(MemberInfo member, List<RuntimeBinding> bindings)
    {
        var property = member as PropertyInfo;
        bool overrides = property?.GetMethod is { IsVirtual: true } getter && getter.GetBaseDefinition() != getter;
        if (member.IsDefined(typeof(RequiredMemberAttribute), false))
        {
            throw Invalid(member, "Remove required members.");
        }

        if (member.IsDefined(typeof(XmlIgnoreAttribute), false) && !overrides)
        {
            return false;
        }

        if (overrides)
        {
            // Keep the base binding so virtual dispatch invokes the derived accessor exactly once.
            var inherited = bindings.FirstOrDefault(b => b.Member.Name == member.Name)?.Mapping;
            var metadata = Read(member);
            bool compatible = inherited is null || (!inherited.Attribute && !inherited.Text)
                ? metadata.Length == 0
                : metadata is [var role] && (inherited.Text
                    ? role.Role == typeof(XmlTextAttribute)
                    : role.Role == typeof(XmlAttributeAttribute) && inherited.MatchesAttribute(role.Name, role.Namespace));
            if (!compatible)
            {
                throw Invalid(member, "Repeat the inherited XmlText or XmlAttribute with the same expanded name.");
            }

            return false;
        }

        if (member is FieldInfo { IsStatic: true } or FieldInfo { IsPublic: false } or FieldInfo { IsInitOnly: true } ||
            (property != null && (property.GetIndexParameters().Length != 0 || property.GetAccessors().Length == 0 ||
            property.GetAccessors()[0].IsStatic || (property.SetMethod is null && Scalar(property.PropertyType).Kind != ScalarKind.Empty))))
        {
            if (Read(member).Length != 0)
            {
                throw Invalid(member, "Remove explicit mappings from excluded members.");
            }

            return false;
        }

        if (property != null && (property.GetMethod?.IsPublic != true || property.SetMethod?.IsPublic != true || InitOnly(property)) ||
            member.IsDefined(typeof(DefaultValueAttribute), false) ||
            member.DeclaringType!.GetMember("ShouldSerialize" + member.Name, MemberTypes.Method, _declared).Length != 0)
        {
            throw Invalid(member, "Use public mutable members without conditional serialization metadata.");
        }

        return true;
    }

    /// <summary>Checks the setter return modifier emitted for init accessors.</summary>
    private static bool InitOnly(PropertyInfo property) =>
        property.SetMethod?.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)) == true;

    /// <summary>Finds a public Boolean companion even if its own XML slot is ignored.</summary>
    private static (MemberInfo? Flag, SpecifiedAccess Access) Specified(MemberInfo member)
    {
        for (var level = member.DeclaringType; level != null; level = level.BaseType)
        {
            foreach (var flag in level.GetMember(member.Name + "Specified", MemberTypes.Field | MemberTypes.Property,
                _declared & ~BindingFlags.NonPublic))
            {
                if (flag is FieldInfo { IsStatic: false } field && field.FieldType == typeof(bool))
                {
                    return (field, field.IsInitOnly ? SpecifiedAccess.ReadOnly : SpecifiedAccess.ReadWrite);
                }

                if (flag is PropertyInfo { GetMethod: { IsPublic: true, IsStatic: false } } property &&
                    property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0 &&
                    property.SetMethod?.IsPublic != false && !InitOnly(property))
                {
                    return (property, property.SetMethod is null ? SpecifiedAccess.ReadOnly : SpecifiedAccess.ReadWrite);
                }

                throw Invalid(flag, "Use a public Boolean instance field or readable property with a public setter or no setter.");
            }
        }

        return (null, SpecifiedAccess.None);
    }
}
