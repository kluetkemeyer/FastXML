namespace FastXml.Mapping;

/// <summary>One member with a scalar or object value, optionally repeated.</summary>
internal sealed class MemberMapping
{
    /// <summary>Captures the CLR member, XML slot and invariant conversion.</summary>
    internal MemberMapping(string name, string xmlName, bool attribute, ScalarKind scalar,
        int nestedIndex, bool nullable, bool text, string? xmlNamespace, CollectionMapping? collection,
        IReadOnlyList<ElementChoice>? choices = null, bool optionalValue = false,
        IReadOnlyDictionary<string, string>? enumTokens = null)
    {
        Name = name;
        XmlName = xmlName;
        Attribute = attribute;
        Scalar = scalar;
        NestedIndex = nestedIndex;
        Nullable = nullable;
        Text = text;
        XmlNamespace = xmlNamespace;
        Collection = collection;
        Choices = choices ?? [];
        OptionalValue = optionalValue;
        EnumTokens = enumTokens;
    }

    internal IReadOnlyList<ElementChoice> Choices { get; }
    internal bool OptionalValue { get; }
    internal IReadOnlyDictionary<string, string>? EnumTokens { get; }
    internal bool CanBeNull => OptionalValue || NestedIndex >= 0 || Choices.Count > 0 || Scalar is ScalarKind.String or ScalarKind.Binary;
    internal bool NamedChoices => Choices.Count > 0 && Collection?.Flat != false;
    internal string Name { get; }
    internal string XmlName { get; }
    internal bool Attribute { get; }
    internal ScalarKind Scalar { get; }
    internal int NestedIndex { get; }
    internal bool Nullable { get; }
    internal bool Text { get; }
    internal string? XmlNamespace { get; }
    internal CollectionMapping? Collection { get; }
}
