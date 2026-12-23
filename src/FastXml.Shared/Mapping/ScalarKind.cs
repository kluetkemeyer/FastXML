namespace FastXml.Mapping;

/// <summary>Identifies the XML conversion used by the generated reader and writer.</summary>
internal enum ScalarKind
{
    Empty,
    String,
    Boolean,
    SByte,
    Byte,
    Int16,
    UInt16,
    Int32,
    UInt32,
    Int64,
    UInt64,
    Decimal,
    Single,
    Double,
    DateTime,
    DateTimeOffset,
    Guid,
    Binary,
    Enum
}
