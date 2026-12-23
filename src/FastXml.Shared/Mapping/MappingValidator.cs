using System.Xml;

namespace FastXml.Mapping;

/// <summary>Checks distinct member slots and forbids mixed content.</summary>
internal sealed class MappingValidator
{
    private readonly HashSet<string> _attributes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _elements = new(StringComparer.Ordinal);
    private bool _hasText;

    /// <summary>Rejects markup, prefixes and invalid XML characters before source emission.</summary>
    internal static bool IsValidName(string name)
    {
        try
        {
            return name.Length > 0 && XmlConvert.VerifyNCName(name) == name;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /// <summary>Reserves names independently for attributes and elements.</summary>
    internal bool TryAdd(MemberMapping member)
    {
        if (member.Text)
        {
            if (_hasText || _elements.Count != 0)
            {
                return false;
            }

            _hasText = true;
            return true;
        }

        if (!member.Attribute && _hasText)
        {
            return false;
        }

        if (member.NamedChoices)
        {
            return member.Choices.All(choice => _elements.Add(choice.Name));
        }

        if (member.Attribute && member.XmlName == "xmlns")
        {
            return false;
        }

        return IsValidName(member.XmlName) && (member.Attribute ? _attributes : _elements).Add(member.XmlName);
    }
}
