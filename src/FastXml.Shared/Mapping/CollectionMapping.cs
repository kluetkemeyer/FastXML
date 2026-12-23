namespace FastXml.Mapping;

/// <summary>Describes a concrete sequence, its wrapper policy and item names.</summary>
internal sealed class CollectionMapping
{
    /// <summary>Records the collection shape and the closed element type.</summary>
    internal CollectionMapping(bool array, bool flat, string itemType, string itemName, string? itemNamespace, bool itemNullable)
    {
        Array = array;
        Flat = flat;
        ItemType = itemType;
        ItemName = itemName;
        ItemNamespace = itemNamespace;
        ItemNullable = itemNullable;
    }

    internal bool Array { get; }
    internal bool Flat { get; }
    internal string ItemType { get; }
    internal string ItemName { get; }
    internal string? ItemNamespace { get; }
    internal bool ItemNullable { get; }
}
