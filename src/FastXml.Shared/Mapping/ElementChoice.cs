namespace FastXml.Mapping;

/// <summary>A concrete type permitted at one element or collection position.</summary>
internal sealed class ElementChoice
{
    /// <summary>Associates a validated wire name with one exact generated mapping.</summary>
    internal ElementChoice(string name, string? xmlNamespace, string typeName, int index, bool nullable)
    {
        Name = name;
        XmlNamespace = xmlNamespace;
        TypeName = typeName;
        Index = index;
        Nullable = nullable;
    }

    internal string Name { get; }
    internal string? XmlNamespace { get; }
    internal string TypeName { get; }
    internal int Index { get; }
    internal bool Nullable { get; }
}
