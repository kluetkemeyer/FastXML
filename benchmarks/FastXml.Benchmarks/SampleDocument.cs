using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace FastXml.Benchmarks;

/// <summary>Prepares a bounded sequence of writer calls from one local Samplelib fixture.</summary>
internal sealed class SampleDocument
{
    private readonly List<Operation> _operations = [];

    /// <summary>Parses one verified source and prepares both input forms outside the timed region.</summary>
    internal SampleDocument(string file, string checksum)
    {
        using var source = File.OpenRead(file);
        if (source.Length > 32 * 1024 * 1024 || Convert.ToHexStringLower(SHA256.HashData(source)) != checksum)
        {
            throw new InvalidDataException("Unexpected Samplelib size or checksum.");
        }

        source.Position = 0;
        using var normalized = Path.GetFileName(file) == "sample-entities.xml" ? NormalizeEntities(source) : null;
        var names = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var node in ReadNodes((Stream?)normalized ?? source))
        {
            if (_operations.Count >= 4_000_000)
            {
                throw new InvalidDataException("Sample exceeds the operation limit.");
            }

            if (!names.TryGetValue(node.Name, out var name))
            {
                name = Encoding.UTF8.GetBytes(node.Name);
                names.Add(node.Name, name);
            }

            _operations.Add(new Operation(node, name, Encoding.UTF8.GetBytes(node.Value)));
        }
    }

    /// <summary>Independently reads the generated document and compares every normalized event.</summary>
    internal void Validate(MemoryStream output, bool declaration)
    {
        if (output.GetBuffer().AsSpan(0, checked((int)output.Length)).StartsWith("<?xml "u8) != declaration)
        {
            throw new InvalidDataException("Unexpected XML declaration.");
        }

        output.Position = 0;
        if (!ReadNodes(output).SequenceEqual(_operations.Select(static operation => operation.Node)))
        {
            throw new InvalidDataException("Generated XML differs from the source events.");
        }
    }

    /// <summary>Replays the prepared events using the namespace-aware framework writer.</summary>
    internal void WriteReference(MemoryStream output, XmlWriterSettings settings)
    {
        using var writer = XmlWriter.Create(output, settings);
        writer.WriteStartDocument();
        foreach (var operation in _operations)
        {
            var node = operation.Node;
            switch (node.Kind)
            {
                case XmlNodeType.Element:
                    writer.WriteStartElement(node.Prefix, node.LocalName, node.NamespaceUri);
                    break;
                case XmlNodeType.Attribute:
                    writer.WriteAttributeString(node.Prefix, node.LocalName, node.NamespaceUri, node.Value);
                    break;
                case XmlNodeType.EndElement:
                    writer.WriteEndElement();
                    break;
                case XmlNodeType.Text:
                    writer.WriteString(node.Value);
                    break;
                case XmlNodeType.CDATA:
                    writer.WriteCData(node.Value);
                    break;
                case XmlNodeType.Comment:
                    writer.WriteComment(node.Value);
                    break;
                case XmlNodeType.ProcessingInstruction:
                    writer.WriteProcessingInstruction(node.Name, node.Value);
                    break;
                default:
                    throw new InvalidDataException("Unsupported XML event.");
            }
        }

        writer.WriteEndDocument();
    }

    /// <summary>Replays the same events with a caller-provided stack buffer and explicit closing names.</summary>
    internal void WriteFast(MemoryStream output, FastXmlWriterOptions options, bool utf8)
    {
        using var writer = new FastXmlWriter(output, stackalloc byte[4096], options);
        foreach (var operation in _operations)
        {
            var node = operation.Node;
            if (utf8)
            {
                switch (node.Kind)
                {
                    case XmlNodeType.Element:
                        writer.WriteStartElement(operation.Name, node.Level);
                        break;
                    case XmlNodeType.Attribute:
                        writer.WriteAttribute(operation.Name, operation.Value);
                        break;
                    case XmlNodeType.EndElement:
                        writer.WriteEndElement(operation.Name, node.Level);
                        break;
                    case XmlNodeType.Text:
                        writer.WriteText(operation.Value);
                        break;
                    case XmlNodeType.CDATA:
                        writer.WriteCData(operation.Value);
                        break;
                    case XmlNodeType.Comment:
                        writer.WriteComment(operation.Value, node.Level);
                        break;
                    case XmlNodeType.ProcessingInstruction:
                        writer.WriteProcessingInstruction(operation.Name, operation.Value, node.Level);
                        break;
                    default:
                        throw new InvalidDataException("Unsupported XML event.");
                }
            }
            else
            {
                switch (node.Kind)
                {
                    case XmlNodeType.Element:
                        writer.WriteStartElement(node.Name, node.Level);
                        break;
                    case XmlNodeType.Attribute:
                        writer.WriteAttribute(node.Name, node.Value);
                        break;
                    case XmlNodeType.EndElement:
                        writer.WriteEndElement(node.Name, node.Level);
                        break;
                    case XmlNodeType.Text:
                        writer.WriteText(node.Value);
                        break;
                    case XmlNodeType.CDATA:
                        writer.WriteCData(node.Value);
                        break;
                    case XmlNodeType.Comment:
                        writer.WriteComment(node.Value, node.Level);
                        break;
                    case XmlNodeType.ProcessingInstruction:
                        writer.WriteProcessingInstruction(node.Name, node.Value, node.Level);
                        break;
                    default:
                        throw new InvalidDataException("Unsupported XML event.");
                }
            }
        }

        writer.Complete();
    }

    /// <summary>Reads without resolution or DTD processing and normalizes empty tags and layout whitespace.</summary>
    private static IEnumerable<Node> ReadNodes(Stream source)
    {
        const int maxDepth = 256;
        using var reader = XmlReader.Create(source, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 64 * 1024 * 1024
        });
        var inline = new bool[maxDepth + 1];
        while (reader.Read())
        {
            int depth = reader.Depth;
            if (depth >= maxDepth)
            {
                throw new InvalidDataException("Sample exceeds the depth limit.");
            }

            var kind = reader.NodeType;
            if (kind == XmlNodeType.XmlDeclaration ||
                (kind == XmlNodeType.Whitespace && (depth == 0 || reader.Value.Contains('\n'))))
            {
                continue;
            }

            if (kind is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA)
            {
                // A text-bearing parent must not acquire indentation before subsequent children or its end tag.
                inline[depth] = true;
                kind = kind == XmlNodeType.CDATA ? kind : XmlNodeType.Text;
            }

            int level = inline[depth] || (kind == XmlNodeType.EndElement && inline[depth + 1])
                ? FastXmlWriter.Inline : depth;
            var node = new Node(kind, reader.Name, reader.Prefix, reader.LocalName, reader.NamespaceURI, reader.Value, level);
            yield return node;
            if (kind == XmlNodeType.Element)
            {
                bool empty = reader.IsEmptyElement;
                inline[depth + 1] = reader.XmlSpace == XmlSpace.Preserve;
                while (reader.MoveToNextAttribute())
                {
                    yield return new Node(XmlNodeType.Attribute, reader.Name, reader.Prefix, reader.LocalName,
                        reader.NamespaceURI, reader.Value, level);
                }

                reader.MoveToElement();
                if (empty)
                {
                    yield return node with { Kind = XmlNodeType.EndElement };
                }
            }
        }
    }

    /// <summary>Maps the known internal references of this exact fixture to text without interpreting any DTD.</summary>
    private static MemoryStream NormalizeEntities(FileStream source)
    {
        const string expected = "8fb8a1a819c8580c3da4e7bbbaadf6ff4544003e464b6698e1db9fcfedfd2658";
        if (Convert.ToHexStringLower(SHA256.HashData(source)) != expected)
        {
            throw new InvalidDataException("Entity fixture needs manual review.");
        }

        source.Position = 0;
        using var reader = new StreamReader(source, leaveOpen: true);
        string text = reader.ReadToEnd();
        string body = text[text.IndexOf("<catalog>", StringComparison.Ordinal)..]
            .Replace("&full-name;", "Acme Corporation — the world's finest products since 1950", StringComparison.Ordinal)
            .Replace("&company;", "Acme Corporation", StringComparison.Ordinal)
            .Replace("&copy;", "©", StringComparison.Ordinal)
            .Replace("&trade;", "™", StringComparison.Ordinal);
        return new MemoryStream(Encoding.UTF8.GetBytes(body));
    }

    /// <summary>Stores qualified names for FastXml and namespace components for the framework writer.</summary>
    private readonly record struct Node(XmlNodeType Kind, string Name, string Prefix, string LocalName,
        string NamespaceUri, string Value, int Level);

    /// <summary>Pairs a parsed event with pre-encoded name and value bytes.</summary>
    private readonly record struct Operation(Node Node, byte[] Name, byte[] Value);
}
