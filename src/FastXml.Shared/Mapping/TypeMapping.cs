namespace FastXml.Mapping;

/// <summary>Describes a closed document independently of Roslyn and reflection handles.</summary>
internal sealed class TypeMapping
{
    /// <summary>Creates a document plan with validated, ordered members.</summary>
    internal TypeMapping(string typeName, string root, string rootNamespace, bool nullable, IReadOnlyList<MemberMapping> members,
        bool abstractType, string xmlType, string? typeNamespace, IReadOnlyList<int> included, bool structType)
    {
        TypeName = typeName;
        Root = root;
        RootNamespace = rootNamespace;
        Nullable = nullable;
        Members = members;
        Abstract = abstractType;
        XmlType = xmlType;
        TypeNamespace = typeNamespace;
        Included = included;
        Struct = structType;
    }

    internal bool Struct { get; }
    internal bool Abstract { get; }
    internal string XmlType { get; }
    internal string? TypeNamespace { get; }
    internal IReadOnlyList<int> Included { get; }
    internal string TypeName { get; }
    internal string Root { get; }
    internal string RootNamespace { get; }
    internal bool Nullable { get; }
    internal IReadOnlyList<MemberMapping> Members { get; }
}
