using System.Reflection;
using System.Xml;
using System.Xml.Serialization;
using FastXml.Mapping;

namespace FastXml.Generation;

/// <summary>Reads explicit attribute arguments without running user constructors or losing omitted defaults.</summary>
internal sealed class XmlMetadata
{
    /// <summary>Decodes the supported options and rejects unknown XML roles at the declaration.</summary>
    private XmlMetadata(MemberInfo owner, CustomAttributeData data)
    {
        Role = data.AttributeType;
        string[] allowed = Role.Name switch
        {
            nameof(XmlRootAttribute) => ["ElementName", "Namespace", "IsNullable"],
            nameof(XmlTypeAttribute) => ["TypeName", "Namespace"],
            nameof(XmlElementAttribute) => ["ElementName", "Namespace", "IsNullable", "Order", "Type"],
            nameof(XmlArrayAttribute) => ["ElementName", "Namespace", "IsNullable", "Order"],
            nameof(XmlArrayItemAttribute) => ["ElementName", "Namespace", "IsNullable", "Type"],
            nameof(XmlAttributeAttribute) => ["AttributeName", "Namespace"],
            nameof(XmlEnumAttribute) => ["Name"],
            nameof(XmlIncludeAttribute) => ["Type"],
            nameof(XmlTextAttribute) or nameof(XmlIgnoreAttribute) => [],
            _ => throw Invalid(owner, "Remove unsupported XML metadata.")
        };

        foreach (var argument in data.ConstructorArguments)
        {
            if (argument.ArgumentType == typeof(string))
            {
                Name = (string?)argument.Value;
            }
            else if (argument.Value is Type target && allowed.Contains("Type"))
            {
                Target = target;
            }
            else
            {
                throw Invalid(owner, "Remove unsupported XML constructor arguments.");
            }
        }

        foreach (var argument in data.NamedArguments)
        {
            if (!allowed.Contains(argument.MemberName))
            {
                throw Invalid(owner, $"Remove unsupported {Role.Name}.{argument.MemberName}.");
            }

            var value = argument.TypedValue.Value;
            switch (argument.MemberName)
            {
                case "Namespace": Namespace = (string?)value; break;
                case "IsNullable": Nullable = (bool?)value; break;
                case "Order": Order = (int?)value; break;
                case "Type": Target = (Type?)value; break;
                default: Name = (string?)value; break;
            }
        }

        if (string.IsNullOrEmpty(Name))
        {
            Name = null;
        }

        if (Name is not null && Role != typeof(XmlEnumAttribute) && !MappingValidator.IsValidName(Name))
        {
            throw Invalid(owner, "Supply a valid unqualified XML name.");
        }

        if (Namespace == "http://www.w3.org/2000/xmlns/" ||
            (Namespace == "http://www.w3.org/XML/1998/namespace" && Role != typeof(XmlAttributeAttribute)))
        {
            throw Invalid(owner, "Remove the reserved namespace binding.");
        }

        try
        {
            XmlConvert.VerifyXmlChars(Namespace ?? "");
            XmlConvert.VerifyXmlChars(Name ?? "");
        }
        catch (XmlException)
        {
            throw Invalid(owner, "Remove illegal XML characters from the mapping.");
        }
    }

    internal Type Role { get; }
    internal string? Name { get; }
    internal string? Namespace { get; }
    internal bool? Nullable { get; }
    internal int? Order { get; }
    internal Type? Target { get; }

    /// <summary>Reads only serialization metadata declared directly on this type or member.</summary>
    internal static XmlMetadata[] Read(MemberInfo member) => member.CustomAttributes
        .Where(a => a.AttributeType.Namespace == typeof(XmlRootAttribute).Namespace)
        .Select(a => new XmlMetadata(member, a)).ToArray();

    /// <summary>Reports trusted CLR metadata and a correction without embedding any document content.</summary>
    internal static FastXmlSerializationException Invalid(MemberInfo member, string correction) =>
        new($"Invalid mapping for '{(member is Type ? member.Name : member.DeclaringType?.Name + "." + member.Name)}'. {correction}");
}
