using System.Reflection;
using System.Xml.Serialization;
using static FastXml.Generation.XmlMetadata;

namespace FastXml.Generation;

/// <summary>Holds the exact bijection between declared enum constants and XML tokens.</summary>
internal sealed class EnumTokens
{
    private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<object, string> _names = [];

    /// <summary>Rejects flags, aliases, duplicate names and unsupported metadata before publication.</summary>
    internal EnumTokens(Type type)
    {
        if (!type.IsVisible || type.IsDefined(typeof(FlagsAttribute), false))
        {
            throw Invalid(type, "Use a public non-flags enum.");
        }

        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var metadata = Read(field);
            string token = metadata.FirstOrDefault()?.Name ?? field.Name;
            object value = field.GetValue(null)!;
            if (metadata.Any(a => a.Role != typeof(XmlEnumAttribute)) ||
                !_names.TryAdd(value, token) || !_values.TryAdd(token, value))
            {
                throw Invalid(field, "Use distinct enum values and XmlEnum tokens.");
            }
        }

        if (_names.Count == 0)
        {
            throw Invalid(type, "Declare at least one enum value.");
        }
    }

    /// <summary>Rejects unknown tokens without copying input into diagnostics.</summary>
    internal object Parse(string token) => _values.TryGetValue(token, out var value) ? value : throw new FormatException();

    /// <summary>Rejects unnamed numeric values.</summary>
    internal string Format(object value) => _names.TryGetValue(value, out var token) ? token :
        throw new FastXmlSerializationException("Unknown enum value.");
}
