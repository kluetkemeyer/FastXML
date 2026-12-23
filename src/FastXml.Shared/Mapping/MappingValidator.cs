using System.Xml;

namespace FastXml.Mapping;

/// <summary>Checks distinct member slots and forbids mixed content.</summary>
internal sealed class MappingValidator
{
    private readonly HashSet<(string Name, string Namespace)> _attributes = [];
    private readonly HashSet<(string Name, string Namespace)> _elements = [];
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

    /// <summary>Checks every reachable namespace context, including shared and recursive models.</summary>
    internal static (int Index, string Member)? FindConflict(IReadOnlyList<TypeMapping> graph)
    {
        var pending = new Queue<(int Index, string Namespace)>();
        var visited = new HashSet<(int, string)>();
        pending.Enqueue((0, graph[0].RootNamespace));
        while (pending.Count != 0)
        {
            var current = pending.Dequeue();
            if (!visited.Add(current))
            {
                continue;
            }

            var model = graph[current.Index];
            foreach (int child in model.Included)
            {
                pending.Enqueue((child, current.Namespace));
            }

            var validator = new MappingValidator();
            foreach (var member in model.Members)
            {
                if (!validator.TryAdd(member, current.Namespace))
                {
                    return (current.Index, member.Name);
                }

                string ns = member.XmlNamespace ?? current.Namespace;
                if (member.NestedIndex >= 0)
                {
                    pending.Enqueue((member.NestedIndex, member.Collection?.ItemNamespace ?? ns));
                }

                if (member.Choices.Count == 0)
                {
                    continue;
                }

                var items = new HashSet<(string, string)>();
                foreach (var choice in member.Choices)
                {
                    string itemNamespace = choice.XmlNamespace ?? (member.NamedChoices ? current.Namespace : ns);
                    if (!items.Add((choice.Name, itemNamespace)))
                    {
                        return (current.Index, member.Name);
                    }

                    pending.Enqueue((choice.Index, itemNamespace));
                }
            }
        }

        return null;
    }

    /// <summary>Reserves expanded names independently for attributes and elements.</summary>
    private bool TryAdd(MemberMapping member, string inherited)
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
            return member.Choices.All(choice => _elements.Add((choice.Name, choice.XmlNamespace ?? inherited)));
        }

        string ns = member.XmlNamespace ?? (member.Attribute ? "" : inherited);
        if (member.Attribute && ((member.XmlName == "xmlns" && ns.Length == 0) ||
            (ns == "http://www.w3.org/2001/XMLSchema-instance" && member.XmlName is "nil" or "type")))
        {
            return false;
        }

        return IsValidName(member.XmlName) && (member.Attribute ? _attributes : _elements).Add((member.XmlName, ns));
    }
}
