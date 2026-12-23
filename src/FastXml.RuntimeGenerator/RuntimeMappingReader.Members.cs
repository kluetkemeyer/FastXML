using System.Reflection;
using System.Xml.Serialization;
using FastXml.Mapping;
using static FastXml.Generation.XmlMetadata;

namespace FastXml.Generation;

internal sealed partial class RuntimeMappingReader
{
    /// <summary>Separates the wrapper from the value or repeated item, including their independent nil policies.</summary>
    private RuntimeBinding MapMember(MemberInfo member, string? inherited)
    {
        Type declared = member is FieldInfo field ? field.FieldType : ((PropertyInfo)member).PropertyType;
        Type? item = declared.IsSZArray && declared != typeof(byte[]) ? declared.GetElementType() :
            declared.IsGenericType && declared.GetGenericTypeDefinition() == typeof(List<>) ? declared.GetGenericArguments()[0] : null;
        Type value = item ?? declared;
        Type underlying = Nullable.GetUnderlyingType(value) ?? value;
        bool optional = underlying != value;
        var (flag, access) = Specified(member);
        var metadata = Read(member);
        var elements = metadata.Where(a => a.Role == typeof(XmlElementAttribute)).ToArray();
        var items = metadata.Where(a => a.Role == typeof(XmlArrayItemAttribute)).ToArray();
        var other = metadata.Except(elements).Except(items).ToArray();
        var role = other.FirstOrDefault();
        bool flat = item != null && elements.Length != 0;
        bool wrapped = item != null && !flat;
        bool attribute = role?.Role == typeof(XmlAttributeAttribute);
        bool text = role?.Role == typeof(XmlTextAttribute);
        if (other.Length > 1 || (elements.Length != 0 && (other.Length != 0 || items.Length != 0)) ||
            (!wrapped && items.Length != 0) || (role != null && (wrapped ? role.Role != typeof(XmlArrayAttribute) : !attribute && !text)))
        {
            throw Invalid(member, "Use a single XML role and apply XmlArrayItem only to wrapped sequences.");
        }

        role ??= elements.FirstOrDefault();
        int? order = role?.Order;
        if (elements.Any(a => a.Order != order))
        {
            throw Invalid(member, "Use the same Order on all element choices.");
        }

        string name = role?.Name ?? member.Name;
        string? ns = role?.Namespace ?? (attribute ? null : inherited);
        var alternatives = wrapped ? items : elements;
        var itemRole = alternatives.FirstOrDefault();
        bool nullable = role?.Nullable ?? (item == null && optional);
        bool itemNullable = itemRole?.Nullable ?? (optional || (wrapped && !value.IsValueType));
        var (scalar, defaultName) = Scalar(underlying);
        int nested = -1;
        var choices = new List<ElementChoice>();
        string itemName = name;
        string? itemNamespace = wrapped ? itemRole?.Namespace : ns;
        if (alternatives.Any(a => a.Target != null))
        {
            var targets = new HashSet<Type>();
            foreach (var alternative in alternatives)
            {
                var target = Concrete(member, value, alternative);
                if (!targets.Add(target))
                {
                    throw Invalid(member, "Use each concrete choice only once.");
                }

                string element = alternative.Name ?? (wrapped || alternatives.Length > 1 ? ItemName(target, member) : member.Name);
                choices.Add(new ElementChoice(element, alternative.Namespace ?? (wrapped ? null : inherited),
                    target.Name, Index(target), alternative.Nullable ?? wrapped));
            }

            itemName = choices[0].Name;
            itemNamespace = choices[0].XmlNamespace;
            itemNullable = choices.Count == 1 && choices[0].Nullable;
            if (!wrapped)
            {
                name = itemName;
                ns = itemNamespace;
                nullable = !flat && itemNullable;
            }
        }
        else
        {
            if (alternatives.Length > 1 || ((attribute || text) && (scalar == ScalarKind.Empty || optional)) ||
                (value.IsValueType && optional != (item == null ? nullable : itemNullable)))
            {
                throw Invalid(member, "Check scalar roles, repeated alternatives and IsNullable against the value type.");
            }

            if (scalar == ScalarKind.Empty)
            {
                nested = Index(underlying);
            }

            if (wrapped)
            {
                itemName = itemRole?.Name ?? defaultName ?? ItemName(underlying, member);
            }
        }

        if (item != null && !MappingValidator.IsValidName(itemName))
        {
            throw Invalid(member, "Supply a valid collection item name.");
        }

        var sequence = item == null ? null : new CollectionMapping(declared.IsArray, flat, value.Name,
            itemName, itemNamespace, itemNullable);
        var mapping = new MemberMapping(member.Name, name, attribute, scalar, nested, nullable, text, ns, sequence,
            access, choices, optional, order: order, structValue: underlying.IsValueType && nested >= 0);
        return new RuntimeBinding(mapping, member, flag, value);
    }

    /// <summary>Validates an exact, locally permitted class before adding it to the graph.</summary>
    private static Type Concrete(MemberInfo owner, Type declared, XmlMetadata metadata)
    {
        if (metadata.Target is not { IsClass: true, IsAbstract: false } target || !declared.IsClass ||
            !declared.IsAssignableFrom(target) || target.ContainsGenericParameters)
        {
            throw Invalid(owner, "Specify an assignable concrete XML type.");
        }

        return target;
    }

    /// <summary>Uses the XML type name independently of an item's document root.</summary>
    private static string ItemName(Type type, MemberInfo owner) =>
        Read(type).FirstOrDefault(a => a.Role == typeof(XmlTypeAttribute))?.Name ??
        (type.IsGenericType ? throw Invalid(owner, "Specify an explicit XML name for generic items.") : type.Name);

    /// <summary>Maps supported scalar identities to their wire conversions and default item names.</summary>
    private static (ScalarKind Kind, string? Name) Scalar(Type type)
    {
        if (type.IsEnum)
        {
            return (ScalarKind.Enum, null);
        }

        if (type == typeof(Guid))
        {
            return (ScalarKind.Guid, "guid");
        }

        if (type == typeof(DateTimeOffset))
        {
            return (ScalarKind.DateTimeOffset, "dateTimeOffset");
        }

        if (type == typeof(byte[]))
        {
            return (ScalarKind.Binary, "base64Binary");
        }

        return Type.GetTypeCode(type) switch
        {
            TypeCode.String => (ScalarKind.String, "string"),
            TypeCode.Boolean => (ScalarKind.Boolean, "boolean"),
            TypeCode.SByte => (ScalarKind.SByte, "byte"),
            TypeCode.Byte => (ScalarKind.Byte, "unsignedByte"),
            TypeCode.Int16 => (ScalarKind.Int16, "short"),
            TypeCode.UInt16 => (ScalarKind.UInt16, "unsignedShort"),
            TypeCode.Int32 => (ScalarKind.Int32, "int"),
            TypeCode.UInt32 => (ScalarKind.UInt32, "unsignedInt"),
            TypeCode.Int64 => (ScalarKind.Int64, "long"),
            TypeCode.UInt64 => (ScalarKind.UInt64, "unsignedLong"),
            TypeCode.Decimal => (ScalarKind.Decimal, "decimal"),
            TypeCode.Single => (ScalarKind.Single, "float"),
            TypeCode.Double => (ScalarKind.Double, "double"),
            TypeCode.DateTime => (ScalarKind.DateTime, "dateTime"),
            _ => (ScalarKind.Empty, null)
        };
    }
}
