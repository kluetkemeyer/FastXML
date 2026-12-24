using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml;

namespace FastXml.Generation;

/// <summary>Provides document handling for generated serializers of explicitly selected models.</summary>
/// <typeparam name="T">Concrete declared model type.</typeparam>
public abstract class FastXmlObjectSerializer<T> : IFastXmlSerializer<T>
{
    private const string _namespaceDeclaration = "http://www.w3.org/2000/xmlns/";
    private const string _schemaInstance = "http://www.w3.org/2001/XMLSchema-instance";
    private const int _maxScalarLength = 4 * 1024 * 1024;
    private static readonly XmlReaderSettings _settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 64 * 1024 * 1024,
        CloseInput = false
    };

    private readonly string _root;
    private readonly bool _nullable;
    private readonly int _memberCount;

    /// <summary>Stores the generated document name, root nullability and number of distinct slots.</summary>
    protected FastXmlObjectSerializer(string root, bool nullable, int memberCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(memberCount);
        _root = XmlConvert.VerifyNCName(root);
        _nullable = nullable;
        _memberCount = memberCount;
    }

    /// <inheritdoc />
    public void Serialize(Stream stream, T value, FastXmlSerializerOptions options)
    {
        if (value is null ? !_nullable : !typeof(T).IsValueType && !Accepts(value.GetType()))
        {
            throw new FastXmlSerializationException($"Invalid root value for '{_root}'.");
        }

        var writer = new FastXmlWriter(stream, stackalloc byte[4096], options.ToWriterOptions());
        try
        {
            writer.WriteStartElement(_root);
            if (RootNamespace.Length != 0)
            {
                writer.WriteAttribute("xmlns"u8, RootNamespace);
            }
            if (value is null)
            {
                writer.WriteAttribute("xmlns:xsi"u8, _schemaInstance);
                writer.WriteAttribute("xsi:nil"u8, "true"u8);
            }
            else
            {
                WriteMembers(ref writer, value);
            }

            writer.WriteEndElement(_root, TextSlot >= 0 ? FastXmlWriter.Inline : 0);
            writer.Complete();
        }
        catch (FastXmlSerializationException error)
        {
            error.PrependName(_root);
            throw;
        }
        finally
        {
            writer.Dispose();
        }
    }

    /// <inheritdoc />
    public T Deserialize(Stream stream)
    {
        try
        {
            using var reader = XmlReader.Create(stream, _settings);
            var previous = ScalarBuffer.Current;
            var buffer = ArrayPool<char>.Shared.Rent(128);
            ScalarBuffer.Current = (reader, buffer);
            try
            {
                return ReadDocument(reader);
            }
            catch (Exception error) when (error is FormatException or OverflowException)
            {
                throw Invalid(reader, "Invalid scalar value");
            }
            finally
            {
                ScalarBuffer.Current = previous;
                ArrayPool<char>.Shared.Return(buffer, clearArray: true);
            }
        }
        catch (XmlException error)
        {
            // Parser messages can include input text. Keep only the trusted path and location.
            throw new FastXmlSerializationException($"Malformed XML for '{_root}' at {error.LineNumber},{error.LinePosition}.");
        }
    }

    /// <summary>Gets the default namespace of the document root.</summary>
    protected virtual string RootNamespace => "";

    /// <summary>Gets the slot for text content, or minus one for ordinary element content.</summary>
    protected virtual int TextSlot => -1;

    /// <summary>Indicates whether this member accepts repeated siblings.</summary>
    protected virtual bool IsRepeated(int slot) => false;

    /// <summary>Restricts root writes to the declared type and generated inclusions.</summary>
    protected virtual bool Accepts(Type type) => type == typeof(T);

    /// <summary>Dispatches a resolved XML type through the generated allowlist.</summary>
    protected virtual T ReadTyped(XmlReader reader, string name, string xmlNamespace) =>
        throw Invalid(reader, "Unknown XML type");

    /// <summary>Writes a validated discriminator without changing the enclosing element's default namespace.</summary>
    protected static void WriteType(ref FastXmlWriter writer, string name, string? xmlNamespace)
    {
        writer.WriteAttribute("xmlns:xsi"u8, _schemaInstance);
        if (!string.IsNullOrEmpty(xmlNamespace))
        {
            writer.WriteAttribute("xmlns:t"u8, xmlNamespace);
        }

        writer.WriteAttribute("xsi:type"u8, name);
    }

    /// <summary>Constructs a model using its declared initializer values.</summary>
    protected abstract T Create();

    /// <summary>Writes attributes first, followed by child elements or a scalar text value.</summary>
    protected abstract void WriteMembers(ref FastXmlWriter writer, T model);

    /// <summary>Returns a slot index for an expanded name and node kind, or minus one for unknown content.</summary>
    protected abstract int FindMember(string name, string xmlNamespace, bool attribute, string inherited);

    /// <summary>Converts one lexical value and assigns it to the selected member.</summary>
    protected abstract void Assign(ref T model, int slot, string text);

    /// <summary>Consumes exactly one root and checks the remainder through EOF.</summary>
    private T ReadDocument(XmlReader reader)
    {
        if (reader.Read() && reader.NodeType == XmlNodeType.XmlDeclaration && reader.GetAttribute("encoding") is string encoding &&
            !encoding.Equals("utf-8", StringComparison.OrdinalIgnoreCase) &&
            !encoding.Equals("utf-16", StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid(reader, "Unsupported XML encoding");
        }

        if (reader.MoveToContent() != XmlNodeType.Element || !reader.IsStartElement(_root, RootNamespace))
        {
            throw Invalid(reader, "Unexpected root");
        }

        var result = ReadObject(reader, _nullable);
        if (reader.MoveToContent() != XmlNodeType.None)
        {
            throw Invalid(reader, "Unexpected trailing content");
        }

        return result;
    }

    /// <summary>Reads the current element under the name supplied by its parent.</summary>
    protected T ReadObject(XmlReader reader, bool nullable) => ReadObject(reader, nullable, true);

    /// <summary>Permits type dispatch only when an element name has not already selected the concrete type.</summary>
    protected T ReadObject(XmlReader reader, bool nullable, bool allowType)
    {
        CheckDepth(reader.Depth);
        if (ReadNil(reader, nullable))
        {
            return default!;
        }

        if (reader.HasAttributes && reader.GetAttribute("type", _schemaInstance) is string qname)
        {
            if (!allowType || qname.Length > _maxScalarLength)
            {
                throw Invalid(reader, "Unexpected XML type");
            }

            qname = qname.Trim(' ', '\t', '\r', '\n');
            int colon = qname.IndexOf(':');
            if (qname.Length == 0 || colon == 0 || colon == qname.Length - 1)
            {
                throw Invalid(reader, "Invalid XML type name");
            }

            string prefix = colon < 0 ? "" : XmlConvert.VerifyNCName(qname[..colon]);
            string name = XmlConvert.VerifyNCName(qname[(colon + 1)..]);
            string ns = reader.LookupNamespace(prefix) ?? throw Invalid(reader, "Unbound XML type prefix");
            return ReadTyped(reader, name, ns);
        }

        return ReadExact(reader);
    }

    /// <summary>Reads the concrete payload after the caller has verified its discriminator and depth.</summary>
    protected T ReadExact(XmlReader reader)
    {
        string inherited = reader.NamespaceURI;
        T model = Create();
        Span<bool> seen = _memberCount <= 256 ? stackalloc bool[_memberCount] : new bool[_memberCount];
        seen.Clear();
        int attributes = 0;
        while (reader.MoveToNextAttribute())
        {
            if (reader.NamespaceURI == _namespaceDeclaration)
            {
                continue;
            }

            if (++attributes > 256)
            {
                throw Invalid(reader, "Attribute limit exceeded");
            }

            if (reader.NamespaceURI == _schemaInstance && reader.LocalName is "nil" or "type")
            {
                continue;
            }

            if (reader.Value.Length > _maxScalarLength)
            {
                throw Invalid(reader, "Invalid attribute");
            }

            int slot = Resolve(reader, seen, "");
            Assign(ref model, slot, reader.Value);
        }

        reader.MoveToElement();
        bool empty = reader.IsEmptyElement;
        reader.ReadStartElement();
        if (empty)
        {
            return model;
        }

        if (TextSlot >= 0)
        {
            // XmlText has no member element. With no text node, keep the constructor value.
            if (reader.MoveToContent() == XmlNodeType.EndElement)
            {
                reader.ReadEndElement();
            }
            else
            {
                Assign(ref model, TextSlot, ReadScalarContent(reader, static text => text.ToString()));
            }

            return model;
        }

        ReadElements(reader, ref model, seen, inherited);
        reader.ReadEndElement();
        return model;
    }

    /// <summary>Processes the children of one model. Generated overrides keep sequence builders local to this call.</summary>
    protected virtual void ReadElements(XmlReader reader, ref T model, Span<bool> seen, string inherited)
    {
        while (reader.MoveToContent() == XmlNodeType.Element)
        {
            int slot = Resolve(reader, seen, inherited);
            Assign(ref model, slot, ReadScalar(reader));
        }
    }

    /// <summary>Reads a nil marker and consumes the complete empty element if it is true.</summary>
    protected bool ReadNil(XmlReader reader, bool nullable)
    {
        if (!reader.HasAttributes || reader.GetAttribute("nil", _schemaInstance) is not string marker || !XmlConvert.ToBoolean(marker))
        {
            return false;
        }

        if (!nullable)
        {
            throw Invalid(reader, "Unexpected nil value");
        }

        if (StartContainer(reader))
        {
            if (reader.NodeType != XmlNodeType.EndElement)
            {
                throw Invalid(reader, "Unexpected nil content");
            }

            reader.ReadEndElement();
        }

        return true;
    }

    /// <summary>Consumes a collection wrapper or nil element and indicates whether an end tag remains.</summary>
    protected bool StartContainer(XmlReader reader)
    {
        CheckAttributes(reader);
        bool hasEnd = !reader.IsEmptyElement;
        reader.ReadStartElement();
        return hasEnd;
    }

    /// <summary>Rejects unexpected attributes on wrappers, scalar nodes and nil elements.</summary>
    private void CheckAttributes(XmlReader reader)
    {
        while (reader.MoveToNextAttribute())
        {
            if (reader.NamespaceURI != _namespaceDeclaration &&
                !(reader.NamespaceURI == _schemaInstance && reader.LocalName == "nil"))
            {
                throw Invalid(reader, "Unexpected attribute");
            }
        }

        reader.MoveToElement();
    }

    /// <summary>Checks an item's expanded name and the limits before materializing its value.</summary>
    protected void CheckItem(XmlReader reader, string name, string xmlNamespace, int count)
    {
        CheckDepth(reader.Depth);
        if (!reader.IsStartElement(name, xmlNamespace))
        {
            throw Invalid(reader, "Unexpected collection item");
        }

        CheckCount(count + 1);
    }

    /// <summary>Bounds the number of items per sequence in either direction.</summary>
    protected static void CheckCount(int count)
    {
        if (count > 1_000_000)
        {
            throw new FastXmlSerializationException("Collection item limit exceeded.");
        }
    }

    /// <summary>Records the declared member name when propagating a generated write failure.</summary>
    protected static void PrependWriteMember(FastXmlSerializationException error, string member)
    {
        ArgumentNullException.ThrowIfNull(error);
        error.PrependName(member);
    }

    /// <summary>Zero-based depth counts object, wrapper and scalar elements alike.</summary>
    protected static void CheckDepth(int depth)
    {
        if (depth >= 128)
        {
            throw new FastXmlSerializationException("XML depth limit exceeded.");
        }
    }

    /// <summary>Emits an explicit null at the current member or item position.</summary>
    protected static void WriteNil(ref FastXmlWriter writer, string name, int depth, string? xmlNamespace)
    {
        CheckDepth(depth);
        writer.WriteStartElement(name, depth);
        if (xmlNamespace is not null)
        {
            writer.WriteAttribute("xmlns"u8, xmlNamespace);
        }

        writer.WriteAttribute("xmlns:xsi"u8, _schemaInstance);
        writer.WriteAttribute("xsi:nil"u8, "true"u8);
        writer.WriteEndElement(name, depth);
    }

    /// <summary>Rejects unexpected namespaces, unknown members and repeated singleton positions.</summary>
    protected int Resolve(XmlReader reader, Span<bool> seen, string inherited)
    {
        bool attribute = reader.NodeType == XmlNodeType.Attribute;
        int slot = FindMember(reader.LocalName, reader.NamespaceURI, attribute, inherited);
        if (!attribute)
        {
            CheckDepth(reader.Depth);
        }

        if (slot < 0 || (seen[slot] && !IsRepeated(slot)))
        {
            throw Invalid(reader, "Unknown or duplicate member");
        }

        seen[slot] = true;
        return slot;
    }

    /// <summary>Reads scalar character data with no nested markup or application attributes.</summary>
    protected string ReadScalar(XmlReader reader, bool hasAttributes = false) =>
        ReadScalar(reader, static text => text.ToString(), hasAttributes);

    /// <summary>Requires an explicit designator so a missing offset cannot silently use the host time zone.</summary>
    protected static DateTimeOffset ParseOffset(string text)
    {
        var value = text.AsSpan().Trim(" \t\r\n");
        if (!value.Contains('T') || (value[^1] != 'Z' && (value.Length < 6 || value[^6] is not ('+' or '-') || value[^3] != ':')))
        {
            throw new FormatException();
        }

        return XmlConvert.ToDateTimeOffset(text);
    }

    /// <summary>Parses integers and decimals directly from the bounded character buffer.</summary>
    protected TNumber ReadNumber<TNumber>(XmlReader reader) where TNumber : INumberBase<TNumber> =>
        ReadScalar(reader, static text => TNumber.Parse(text,
            typeof(TNumber) == typeof(decimal) ? NumberStyles.Integer | NumberStyles.AllowDecimalPoint : NumberStyles.Integer,
            CultureInfo.InvariantCulture));

    /// <summary>Recognizes only XML boolean tokens after removing surrounding XML whitespace.</summary>
    protected bool ReadBoolean(XmlReader reader) =>
        ReadScalar(reader, static text => text.Trim(" \t\r\n") switch
        {
            "true" or "1" => true,
            "false" or "0" => false,
            _ => throw new FormatException()
        });

    /// <summary>Converts a complete scalar while the rented buffer is still owned by this call.</summary>
    private TResult ReadScalar<TResult>(XmlReader reader, Func<ReadOnlySpan<char>, TResult> convert, bool hasAttributes = false)
    {
        if (!hasAttributes && reader.HasAttributes)
        {
            if (reader.GetAttribute("nil", _schemaInstance) is string marker && XmlConvert.ToBoolean(marker))
            {
                throw Invalid(reader, "Unexpected nil scalar");
            }

            CheckAttributes(reader);
        }

        bool empty = reader.IsEmptyElement;
        reader.ReadStartElement();
        return empty ? convert([]) : ReadScalarContent(reader, convert);
    }

    /// <summary>Reads character data after the start tag and consumes the matching end tag.</summary>
    private TResult ReadScalarContent<TResult>(XmlReader reader, Func<ReadOnlySpan<char>, TResult> convert)
    {
        var current = ScalarBuffer.Current;
        if (current.Reader == reader && current.Buffer is { } buffer)
        {
            return ReadBuffered(reader, convert, buffer);
        }

        // Protected helpers can also be called directly by derived serializers.
        var chunk = ArrayPool<char>.Shared.Rent(128);
        try
        {
            return ReadBuffered(reader, convert, chunk);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(chunk, clearArray: true);
        }
    }

    /// <summary>Converts only the populated prefix before another scalar can reuse the buffer.</summary>
    private TResult ReadBuffered<TResult>(XmlReader reader, Func<ReadOnlySpan<char>, TResult> convert, char[] chunk)
    {
        // Bound accumulation across text, CDATA and comments before appending each chunk.
        StringBuilder? accumulated = null;
        int buffered = 0;
        while (reader.NodeType != XmlNodeType.EndElement)
        {
            if (reader.NodeType is XmlNodeType.Element or XmlNodeType.None)
            {
                throw Invalid(reader, "Unexpected scalar content");
            }

            if (reader.HasValue && reader.NodeType is not (XmlNodeType.Comment or XmlNodeType.ProcessingInstruction))
            {
                int count;
                while ((count = reader.ReadValueChunk(chunk, buffered, chunk.Length - buffered)) != 0)
                {
                    buffered += count;
                    if ((accumulated?.Length ?? 0) + buffered > _maxScalarLength)
                    {
                        throw Invalid(reader, "Scalar limit exceeded");
                    }

                    // Leave space for a surrogate pair on the next read.
                    if (buffered >= chunk.Length - 1)
                    {
                        accumulated ??= new StringBuilder();
                        accumulated.Append(chunk, 0, buffered);
                        buffered = 0;
                    }
                }
            }

            reader.Read();
        }

        reader.ReadEndElement();
        return accumulated is null
            ? convert(chunk.AsSpan(0, buffered))
            : convert(accumulated.Append(chunk, 0, buffered).ToString());
    }

    /// <summary>Reports a model-owned name and parser position without including input-derived data.</summary>
    private FastXmlSerializationException Invalid(XmlReader reader, string category)
    {
        var line = (IXmlLineInfo)reader;
        return new FastXmlSerializationException($"{category} for '{_root}' at {line.LineNumber},{line.LinePosition}.");
    }
}
