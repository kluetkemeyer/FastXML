using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Unicode;

namespace FastXml;

/// <summary>Writes XML 1.0 as UTF-8 without a byte order mark to a caller-owned stream.</summary>
/// <remarks>
/// After an error, dispose the writer and discard the partial document.
/// Invalid XML characters and tokens cause argument exceptions. SafeWrite reports invalid
/// document structure with <see cref="InvalidOperationException"/>.
/// Pass this mutable writer by reference. Do not copy it or retain its scratch buffer elsewhere.
/// Names and values supplied as byte spans are UTF-8 and are borrowed only during the call.
/// </remarks>
public ref struct FastXmlWriter : IDisposable
{
    /// <summary>Suppresses the leading line break and indentation, including in pretty mode.</summary>
    public const int Inline = -1;

    private static readonly SearchValues<byte> _plainAscii = CreatePlainAscii();

    private readonly Stream _stream;
    private WriterPath? _path;
    private Span<byte> _buffer;
    private int _count;
    private bool _hasOutput;
    private bool _pending;
    private bool _completed;

    /// <summary>Creates a writer with internal scratch storage and default settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    public FastXmlWriter(Stream stream)
        : this(stream, default(FastXmlWriterOptions))
    {
    }

    /// <summary>Creates a writer with internal scratch storage and explicit settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    /// <param name="options">Settings for this document.</param>
    public FastXmlWriter(Stream stream, FastXmlWriterOptions options)
        : this(stream, new byte[4096], options)
    {
    }

    /// <summary>Creates a writer with caller-provided scratch storage and default settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    /// <param name="buffer">Nonempty scratch storage borrowed exclusively for the writer's lifetime.</param>
    public FastXmlWriter(Stream stream, Span<byte> buffer)
        : this(stream, buffer, default)
    {
    }

    /// <summary>Creates a writer with caller-provided scratch storage and explicit settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    /// <param name="buffer">Nonempty scratch storage borrowed exclusively for the writer's lifetime.</param>
    /// <param name="options">Settings for this document.</param>
    public FastXmlWriter(Stream stream, Span<byte> buffer, FastXmlWriterOptions options)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite)
        {
            throw new ArgumentException("The destination must be writable.", nameof(stream));
        }

        if (buffer.IsEmpty)
        {
            throw new ArgumentException("Scratch storage cannot be empty.", nameof(buffer));
        }

        if (options.IndentSize < 0 || options.IndentCharacter is not (' ' or '\t') ||
            options.NewLine is not ("\n" or "\r" or "\r\n"))
        {
            throw new ArgumentException("Invalid XML indentation or line separator.", nameof(options));
        }

        _stream = stream;
        _buffer = buffer;
        Options = options;
        _path = options.SafeWrite ? new WriterPath() : null;
        if (options.WriteXmlDeclaration)
        {
            Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>"u8);
            _hasOutput = true;
        }
    }

    /// <summary>Gets the effective settings for this writer.</summary>
    public readonly FastXmlWriterOptions Options { get; }

    /// <summary>Starts an element and leaves its attribute list open.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteStartElement(string name, int indentationLevel = 0) => StartElement(new XmlInput(name), indentationLevel, keepOpen: true);

    /// <summary>Starts an element and leaves its attribute list open.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteStartElement(scoped ReadOnlySpan<byte> name, int indentationLevel = 0) => StartElement(new XmlInput(name), indentationLevel, keepOpen: true);

    /// <summary>Closes the named element, using a short empty tag if the start tag is still pending.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEndElement(string name, int indentationLevel = 0) => EndElement(new XmlInput(name), indentationLevel);

    /// <summary>Closes the named element, using a short empty tag if the start tag is still pending.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEndElement(scoped ReadOnlySpan<byte> name, int indentationLevel = 0) => EndElement(new XmlInput(name), indentationLevel);

    /// <summary>Writes a complete empty element without attributes.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEmptyElement(string name, int indentationLevel = 0) => EmptyElement(new XmlInput(name), indentationLevel);

    /// <summary>Writes a complete empty element without attributes.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEmptyElement(scoped ReadOnlySpan<byte> name, int indentationLevel = 0) => EmptyElement(new XmlInput(name), indentationLevel);

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(string name, string value) => WriteAttributeCore(new XmlInput(name), new XmlInput(value));

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(scoped ReadOnlySpan<byte> name, string value) => WriteAttributeCore(new XmlInput(name), new XmlInput(value));

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(string name, scoped ReadOnlySpan<byte> value) => WriteAttributeCore(new XmlInput(name), new XmlInput(value));

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(scoped ReadOnlySpan<byte> name, scoped ReadOnlySpan<byte> value) => WriteAttributeCore(new XmlInput(name), new XmlInput(value));

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    public void WriteAttribute<T>(string name, T value)
        where T : IUtf8SpanFormattable => WriteFormatted(value, new XmlInput(name), attribute: true);

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    public void WriteAttribute<T>(scoped ReadOnlySpan<byte> name, T value)
        where T : IUtf8SpanFormattable => WriteFormatted(value, new XmlInput(name), attribute: true);

    /// <summary>Writes escaped character data without inserting whitespace.</summary>
    /// <param name="value">Unescaped text.</param>
    public void WriteText(string value) => WriteTextCore(new XmlInput(value));

    /// <summary>Writes escaped character data without inserting whitespace.</summary>
    /// <param name="value">Unescaped text.</param>
    public void WriteText(scoped ReadOnlySpan<byte> value) => WriteTextCore(new XmlInput(value));

    /// <summary>Writes escaped character data without inserting whitespace.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    public void WriteValue<T>(T value)
        where T : IUtf8SpanFormattable => WriteFormatted(value);

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(string name, string value, int indentationLevel = 0) => WriteElementCore(new XmlInput(name), new XmlInput(value), indentationLevel);

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(scoped ReadOnlySpan<byte> name, string value, int indentationLevel = 0) =>
        WriteElementCore(new XmlInput(name), new XmlInput(value), indentationLevel);

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(string name, scoped ReadOnlySpan<byte> value, int indentationLevel = 0) =>
        WriteElementCore(new XmlInput(name), new XmlInput(value), indentationLevel);

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(
        scoped ReadOnlySpan<byte> name,
        scoped ReadOnlySpan<byte> value,
        int indentationLevel = 0) => WriteElementCore(new XmlInput(name), new XmlInput(value), indentationLevel);

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement<T>(string name, T value, int indentationLevel = 0)
        where T : IUtf8SpanFormattable
    {
        WriteStartElement(name, indentationLevel);
        WriteValue(value);
        WriteEndElement(name, Inline);
    }

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement<T>(scoped ReadOnlySpan<byte> name, T value, int indentationLevel = 0)
        where T : IUtf8SpanFormattable
    {
        WriteStartElement(name, indentationLevel);
        WriteValue(value);
        WriteEndElement(name, Inline);
    }

    /// <summary>Writes a CDATA section without inserting whitespace.</summary>
    /// <param name="value">Text without the CDATA terminator.</param>
    public void WriteCData(string value) => WriteCDataCore(new XmlInput(value));

    /// <summary>Writes a CDATA section without inserting whitespace.</summary>
    /// <param name="value">Text without the CDATA terminator.</param>
    public void WriteCData(scoped ReadOnlySpan<byte> value) => WriteCDataCore(new XmlInput(value));

    /// <summary>Writes an XML comment.</summary>
    /// <param name="value">Comment text without consecutive or trailing hyphens.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteComment(string value, int indentationLevel = 0) => WriteCommentCore(new XmlInput(value), indentationLevel);

    /// <summary>Writes an XML comment.</summary>
    /// <param name="value">Comment text without consecutive or trailing hyphens.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteComment(scoped ReadOnlySpan<byte> value, int indentationLevel = 0) => WriteCommentCore(new XmlInput(value), indentationLevel);

    /// <summary>Writes a processing instruction.</summary>
    /// <param name="target">Processing instruction target.</param>
    /// <param name="data">Instruction data without the closing delimiter.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteProcessingInstruction(string target, string data, int indentationLevel = 0) => WriteInstruction(new XmlInput(target), new XmlInput(data), indentationLevel);

    /// <summary>Writes a processing instruction.</summary>
    /// <param name="target">Processing instruction target.</param>
    /// <param name="data">Instruction data without the closing delimiter.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteProcessingInstruction(
        scoped ReadOnlySpan<byte> target,
        scoped ReadOnlySpan<byte> data,
        int indentationLevel = 0) => WriteInstruction(new XmlInput(target), new XmlInput(data), indentationLevel);

    /// <summary>Copies trusted XML verbatim without escaping.</summary>
    /// <param name="xml">Trusted markup. Rejected when SafeWrite is enabled.</param>
    public void WriteRaw(string xml) => WriteRawCore(new XmlInput(xml));

    /// <summary>Copies trusted XML verbatim without escaping.</summary>
    /// <param name="xml">Trusted markup. Rejected when SafeWrite is enabled.</param>
    public void WriteRaw(scoped ReadOnlySpan<byte> xml) => WriteRawCore(new XmlInput(xml));

    /// <summary>Drains buffered bytes and flushes the destination without completing the document.</summary>
    public void Flush()
    {
        EnsureWritable();
        Drain();
        _stream.Flush();
    }

    /// <summary>Checks completeness in SafeWrite mode, drains buffered output and ends the document.</summary>
    public void Complete()
    {
        EnsureWritable();
        _path?.CheckComplete();
        Drain();
        _completed = true;
    }

    /// <summary>Drains remaining output and releases borrowed resources without closing the destination or adding end tags.</summary>
    public void Dispose()
    {
        try
        {
            Drain();
        }
        finally
        {
            _buffer = default;
            _path = null;
        }
    }

    /// <summary>Starts a tag, borrowing its name only through this call.</summary>
    private void StartElement(scoped XmlInput name, int indentationLevel, bool keepOpen)
    {
        EnsureWritable();
        if (Options.ValidateNames)
        {
            name.ValidateName();
        }

        ValidateDepth(indentationLevel);
        FinishStart();
        _path?.Start(name, keepOpen);
        Indent(indentationLevel);
        _hasOutput = true;
        AppendByte((byte)'<');
        AppendName(name);
        _pending = keepOpen;
    }

    /// <summary>Checks an explicit close before emitting whitespace or a tag.</summary>
    private void EndElement(scoped XmlInput name, int indentationLevel)
    {
        EnsureWritable();
        if (Options.ValidateNames)
        {
            name.ValidateName();
        }

        ValidateDepth(indentationLevel);
        _path?.FinishAttributes();
        _path?.Pop(name);
        if (_pending)
        {
            Append("/>"u8);
            _pending = false;
            return;
        }

        Indent(indentationLevel);
        AppendEndTag(name);
    }

    /// <summary>Writes the long form of a closing tag for a checked or trusted name.</summary>
    private void AppendEndTag(scoped XmlInput name)
    {
        Append("</"u8);
        AppendName(name);
        AppendByte((byte)'>');
    }

    /// <summary>Emits an empty element using the same root and pending-tag rules.</summary>
    private void EmptyElement(scoped XmlInput name, int indentationLevel)
    {
        StartElement(name, indentationLevel, keepOpen: false);
        Append("/>"u8);
    }

    /// <summary>Writes both tags around a borrowed value without adding text whitespace.</summary>
    private void WriteElementCore(scoped XmlInput name, scoped XmlInput value, int indentationLevel)
    {
        StartElement(name, indentationLevel, keepOpen: false);
        AppendByte((byte)'>');
        WriteContent(value, ContentKind.Text);
        AppendEndTag(name);
    }

    /// <summary>Validates the attribute phase and writes a double-quoted value.</summary>
    private void WriteAttributeCore(scoped XmlInput name, scoped XmlInput value)
    {
        EnsureWritable();
        if (!_pending)
        {
            throw new InvalidOperationException("Attributes require a pending start tag.");
        }

        if (Options.ValidateNames)
        {
            name.ValidateName();
        }

        _path?.AddAttribute(name);
        AppendByte((byte)' ');
        AppendName(name);
        Append("=\""u8);
        WriteContent(value, ContentKind.Attribute);
        AppendByte((byte)'"');
    }

    /// <summary>Writes text, closing the attribute list even for an empty value.</summary>
    private void WriteTextCore(scoped XmlInput value)
    {
        EnsureWritable();
        _path?.CheckContent();
        FinishStart();
        WriteContent(value, ContentKind.Text);
        _hasOutput = true;
    }

    /// <summary>Writes a literal section after rejecting an embedded closing delimiter.</summary>
    private void WriteCDataCore(scoped XmlInput value)
    {
        EnsureWritable();
        _path?.CheckContent();
        if (value.Text?.Contains("]]>", StringComparison.Ordinal) ?? value.Bytes.IndexOf("]]>"u8) >= 0)
        {
            throw new ArgumentException("CDATA cannot contain its closing delimiter.", nameof(value));
        }

        FinishStart();
        Append("<![CDATA["u8);
        WriteContent(value, ContentKind.Literal);
        Append("]]>"u8);
        _hasOutput = true;
    }

    /// <summary>Writes a comment after rejecting forbidden hyphen sequences.</summary>
    private void WriteCommentCore(scoped XmlInput value, int indentationLevel)
    {
        EnsureWritable();
        if (value.Text is string text
            ? text.Contains("--", StringComparison.Ordinal) || text.EndsWith('-')
            : value.Bytes.IndexOf("--"u8) >= 0 || value.Bytes.EndsWith("-"u8))
        {
            throw new ArgumentException("Invalid hyphen sequence in comment.", nameof(value));
        }

        BeginNode(indentationLevel);
        Append("<!--"u8);
        WriteContent(value, ContentKind.Literal);
        Append("-->"u8);
    }

    /// <summary>Validates the processing instruction target and delimiter before emission.</summary>
    private void WriteInstruction(scoped XmlInput target, scoped XmlInput data, int indentationLevel)
    {
        EnsureWritable();
        target.ValidateName();
        if (target.Text?.Equals("xml", StringComparison.OrdinalIgnoreCase) ?? Ascii.EqualsIgnoreCase(target.Bytes, "xml"u8))
        {
            throw new ArgumentException("The XML target is reserved.", nameof(target));
        }

        if (data.Text?.Contains("?>", StringComparison.Ordinal) ?? data.Bytes.IndexOf("?>"u8) >= 0)
        {
            throw new ArgumentException("Invalid processing instruction data.", nameof(data));
        }

        BeginNode(indentationLevel);
        Append("<?"u8);
        AppendName(target);
        if (!data.IsEmpty)
        {
            AppendByte((byte)' ');
            WriteContent(data, ContentKind.Literal);
        }

        Append("?>"u8);
    }

    /// <summary>Copies trusted markup with character validation only in unchecked mode.</summary>
    private void WriteRawCore(scoped XmlInput xml)
    {
        EnsureWritable();
        if (_path is not null)
        {
            throw new InvalidOperationException("SafeWrite does not allow raw markup.");
        }

        FinishStart();
        WriteContent(xml, ContentKind.Literal);
        _hasOutput = true;
    }

    /// <summary>Rejects use of default, disposed or completed writers.</summary>
    private readonly void EnsureWritable()
    {
        ObjectDisposedException.ThrowIf(_buffer.IsEmpty, typeof(FastXmlWriter));
        if (_completed)
        {
            throw new InvalidOperationException("The document is already complete.");
        }
    }

    /// <summary>Ends the pending start tag without closing its element.</summary>
    private void FinishStart()
    {
        if (_pending)
        {
            _path?.FinishAttributes();
            AppendByte((byte)'>');
            _pending = false;
        }
    }

    /// <summary>Starts a formatted node after any pending parent tag.</summary>
    private void BeginNode(int indentationLevel)
    {
        ValidateDepth(indentationLevel);
        FinishStart();
        Indent(indentationLevel);
        _hasOutput = true;
    }

    /// <summary>Checks formatted depths before computing the indentation width.</summary>
    private readonly void ValidateDepth(int indentationLevel)
    {
        if (Options.PrettyPrint &&
            (indentationLevel < Inline || (long)indentationLevel * Options.IndentSize > int.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(indentationLevel));
        }
    }

    /// <summary>Inserts separators only between nodes and fills scratch storage in bounded slices.</summary>
    private void Indent(int indentationLevel)
    {
        if (!Options.PrettyPrint || indentationLevel == Inline)
        {
            return;
        }

        if (_hasOutput)
        {
            Append(Options.NewLine switch
            {
                "\r\n" => "\r\n"u8,
                "\r" => "\r"u8,
                _ => "\n"u8
            });
        }

        int remaining = indentationLevel * Options.IndentSize;
        while (remaining > 0)
        {
            if (_count == _buffer.Length)
            {
                Drain();
            }

            int length = Math.Min(remaining, _buffer.Length - _count);
            _buffer.Slice(_count, length).Fill((byte)Options.IndentCharacter);
            _count += length;
            remaining -= length;
        }
    }

    /// <summary>Formats invariant UTF-8 on the stack, renting temporary storage for larger custom values.</summary>
    private void WriteFormatted<T>(T value, scoped XmlInput name = default, bool attribute = false)
        where T : IUtf8SpanFormattable
    {
        EnsureWritable();
        ArgumentNullException.ThrowIfNull(value);
        ReadOnlySpan<char> format = typeof(T) == typeof(DateTime) || typeof(T) == typeof(DateTimeOffset) ||
            typeof(T) == typeof(DateOnly) || typeof(T) == typeof(TimeOnly) ? "O" : default;
        scoped Span<byte> buffer = stackalloc byte[128];
        byte[]? rented = null;
        try
        {
            int written;
            while (!value.TryFormat(buffer, out written, format, CultureInfo.InvariantCulture))
            {
                if (buffer.Length >= 16 * 1024 * 1024)
                {
                    throw new ArgumentException("Formatted value exceeds 16 MiB.", nameof(value));
                }

                int size = buffer.Length * 2;
                if (rented is not null)
                {
                    ArrayPool<byte>.Shared.Return(rented, clearArray: true);
                    rented = null;
                }

                buffer = rented = ArrayPool<byte>.Shared.Rent(size);
            }

            scoped ReadOnlySpan<byte> bytes = buffer[..written];
            if (typeof(T) == typeof(double) || typeof(T) == typeof(float) || typeof(T) == typeof(Half))
            {
                if (bytes.SequenceEqual("Infinity"u8))
                {
                    bytes = "INF"u8;
                }
                else if (bytes.SequenceEqual("-Infinity"u8))
                {
                    bytes = "-INF"u8;
                }
            }

            if (attribute)
            {
                WriteAttributeCore(name, new XmlInput(bytes));
            }
            else
            {
                WriteTextCore(new XmlInput(bytes));
            }
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented, clearArray: true);
            }
        }
    }

    /// <summary>Copies a checked or trusted name, encoding directly into the scratch buffer when possible.</summary>
    private void AppendName(scoped XmlInput name)
    {
        if (name.Text is null)
        {
            Append(name.Bytes);
            return;
        }

        // A failed TryGetBytes can allocate. Only count bytes near the buffer boundary,
        // where the worst case of three UTF-8 bytes per UTF-16 code unit may not fit.
        var space = _buffer[_count..];
        if (name.Text.Length > space.Length / 3 && Encoding.UTF8.GetByteCount(name.Text) > space.Length)
        {
            WriteContent(name, ContentKind.Literal);
            return;
        }

        _count += Encoding.UTF8.GetBytes(name.Text, space);
    }

    /// <summary>Processes UTF-8 directly or transcodes a string in complete scalar chunks.</summary>
    private void WriteContent(scoped XmlInput value, ContentKind kind)
    {
        if (value.Text is null)
        {
            WriteUtf8(value.Bytes, kind);
            return;
        }

        ReadOnlySpan<char> remaining = value.Text;
        Span<byte> chunk = stackalloc byte[512];
        while (!remaining.IsEmpty)
        {
            var status = Utf8.FromUtf16(remaining, chunk, out int consumed, out int written, replaceInvalidSequences: false);
            if (status is not (OperationStatus.Done or OperationStatus.DestinationTooSmall))
            {
                throw new ArgumentException("Invalid UTF-16 sequence.", nameof(value));
            }

            WriteUtf8(chunk[..written], kind);
            remaining = remaining[consumed..];
        }
    }

    /// <summary>Collects printable ASCII that needs no escaping in any content context.</summary>
    private static SearchValues<byte> CreatePlainAscii()
    {
        Span<byte> allowed = stackalloc byte[95];
        int length = 0;
        for (byte value = 32; value <= 126; value++)
        {
            if (value is not ((byte)'&' or (byte)'<' or (byte)'>' or (byte)'"'))
            {
                allowed[length++] = value;
            }
        }

        return SearchValues.Create(allowed[..length]);
    }

    /// <summary>Validates XML characters and emits contiguous unescaped runs without transcoding.</summary>
    private void WriteUtf8(scoped ReadOnlySpan<byte> bytes, ContentKind kind)
    {
        if (!bytes.ContainsAnyExcept(_plainAscii))
        {
            Append(bytes);
            return;
        }

        int start = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            byte current = bytes[i];
            if (current >= 128)
            {
                if (Rune.DecodeFromUtf8(bytes[i..], out var scalar, out int width) != OperationStatus.Done ||
                    scalar.Value is 0xFFFE or 0xFFFF)
                {
                    throw new ArgumentException("Invalid UTF-8 sequence or XML character.", nameof(bytes));
                }

                i += width - 1;
                continue;
            }

            if (current < ' ' && current is not (9 or 10 or 13))
            {
                throw new ArgumentException("Invalid XML control character.", nameof(bytes));
            }

            if (kind == ContentKind.Literal)
            {
                continue;
            }

            // Character references survive XML line-ending and attribute normalization.
            ReadOnlySpan<byte> escape = current switch
            {
                (byte)'&' => "&amp;"u8,
                (byte)'<' => "&lt;"u8,
                (byte)'>' => "&gt;"u8,
                (byte)'\r' => "&#xD;"u8,
                (byte)'"' when kind == ContentKind.Attribute => "&quot;"u8,
                (byte)'\t' when kind == ContentKind.Attribute => "&#x9;"u8,
                (byte)'\n' when kind == ContentKind.Attribute => "&#xA;"u8,
                _ => default
            };
            if (!escape.IsEmpty)
            {
                Append(bytes[start..i]);
                Append(escape);
                start = i + 1;
            }
        }

        Append(bytes[start..]);
    }

    /// <summary>Writes a single markup byte without constructing or copying a span.</summary>
    private void AppendByte(byte value)
    {
        if (_count == _buffer.Length)
        {
            Drain();
        }

        _buffer[_count++] = value;
    }

    /// <summary>Buffers short runs and forwards large runs directly, even with one byte of scratch space.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Append(scoped ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > _buffer.Length - _count)
        {
            Drain();
            if (bytes.Length >= _buffer.Length)
            {
                _stream.Write(bytes);
                return;
            }
        }

        bytes.CopyTo(_buffer[_count..]);
        _count += bytes.Length;
    }

    /// <summary>Drains once without retrying a potentially partial stream write during disposal.</summary>
    private void Drain()
    {
        if (_count != 0)
        {
            var bytes = _buffer[.._count];
            _count = 0;
            _stream.Write(bytes);
        }
    }

    private enum ContentKind
    {
        Text,
        Attribute,
        Literal
    }
}
