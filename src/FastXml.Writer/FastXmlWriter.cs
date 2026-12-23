namespace FastXml;

/// <summary>Writes XML 1.0 as UTF-8 without a byte order mark to a caller-owned stream.</summary>
/// <remarks>
/// Contract only. All operations currently throw <see cref="NotImplementedException"/>.
/// Pass this mutable writer by reference. Do not copy it or retain its scratch buffer elsewhere.
/// Names and values supplied as byte spans are UTF-8 and are borrowed only during the call.
/// </remarks>
public ref struct FastXmlWriter : IDisposable
{
    /// <summary>Suppresses the leading line break and indentation, including in pretty mode.</summary>
    public const int Inline = -1;

    /// <summary>Creates a writer with internal scratch storage and default settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    public FastXmlWriter(Stream stream) => throw new NotImplementedException();

    /// <summary>Creates a writer with internal scratch storage and explicit settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    /// <param name="options">Settings for this document.</param>
    public FastXmlWriter(Stream stream, FastXmlWriterOptions options) => throw new NotImplementedException();

    /// <summary>Creates a writer with caller-provided scratch storage and default settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    /// <param name="buffer">Nonempty scratch storage borrowed exclusively for the writer's lifetime.</param>
    public FastXmlWriter(Stream stream, Span<byte> buffer) => throw new NotImplementedException();

    /// <summary>Creates a writer with caller-provided scratch storage and explicit settings.</summary>
    /// <param name="stream">Writable destination that remains open after disposal.</param>
    /// <param name="buffer">Nonempty scratch storage borrowed exclusively for the writer's lifetime.</param>
    /// <param name="options">Settings for this document.</param>
    public FastXmlWriter(Stream stream, Span<byte> buffer, FastXmlWriterOptions options) => throw new NotImplementedException();

    /// <summary>Gets the effective settings for this writer.</summary>
    public readonly FastXmlWriterOptions Options => throw new NotImplementedException();

    /// <summary>Starts an element and leaves its attribute list open.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteStartElement(string name, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Starts an element and leaves its attribute list open.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteStartElement(scoped ReadOnlySpan<byte> name, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Closes the named element, using a short empty tag if the start tag is still pending.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEndElement(string name, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Closes the named element, using a short empty tag if the start tag is still pending.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEndElement(scoped ReadOnlySpan<byte> name, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a complete empty element without attributes.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEmptyElement(string name, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a complete empty element without attributes.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteEmptyElement(scoped ReadOnlySpan<byte> name, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(string name, string value) => throw new NotImplementedException();

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(scoped ReadOnlySpan<byte> name, string value) => throw new NotImplementedException();

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(string name, scoped ReadOnlySpan<byte> value) => throw new NotImplementedException();

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Unescaped text.</param>
    public void WriteAttribute(scoped ReadOnlySpan<byte> name, scoped ReadOnlySpan<byte> value) => throw new NotImplementedException();

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    public void WriteAttribute<T>(string name, T value)
        where T : IUtf8SpanFormattable => throw new NotImplementedException();

    /// <summary>Adds an escaped attribute to the pending start tag.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified attribute name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    public void WriteAttribute<T>(scoped ReadOnlySpan<byte> name, T value)
        where T : IUtf8SpanFormattable => throw new NotImplementedException();

    /// <summary>Writes escaped character data without inserting whitespace.</summary>
    /// <param name="value">Unescaped text.</param>
    public void WriteText(string value) => throw new NotImplementedException();

    /// <summary>Writes escaped character data without inserting whitespace.</summary>
    /// <param name="value">Unescaped text.</param>
    public void WriteText(scoped ReadOnlySpan<byte> value) => throw new NotImplementedException();

    /// <summary>Writes escaped character data without inserting whitespace.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    public void WriteValue<T>(T value)
        where T : IUtf8SpanFormattable => throw new NotImplementedException();

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(string name, string value, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(scoped ReadOnlySpan<byte> name, string value, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(string name, scoped ReadOnlySpan<byte> value, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Unescaped text.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement(
        scoped ReadOnlySpan<byte> name,
        scoped ReadOnlySpan<byte> value,
        int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement<T>(string name, T value, int indentationLevel = 0)
        where T : IUtf8SpanFormattable => throw new NotImplementedException();

    /// <summary>Writes a complete element containing escaped character data.</summary>
    /// <typeparam name="T">A value with a direct UTF-8 representation.</typeparam>
    /// <param name="name">Qualified element name.</param>
    /// <param name="value">Value to format with invariant XML conventions.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteElement<T>(scoped ReadOnlySpan<byte> name, T value, int indentationLevel = 0)
        where T : IUtf8SpanFormattable => throw new NotImplementedException();

    /// <summary>Writes a CDATA section without inserting whitespace.</summary>
    /// <param name="value">Text without the CDATA terminator.</param>
    public void WriteCData(string value) => throw new NotImplementedException();

    /// <summary>Writes a CDATA section without inserting whitespace.</summary>
    /// <param name="value">Text without the CDATA terminator.</param>
    public void WriteCData(scoped ReadOnlySpan<byte> value) => throw new NotImplementedException();

    /// <summary>Writes an XML comment.</summary>
    /// <param name="value">Comment text without consecutive or trailing hyphens.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteComment(string value, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes an XML comment.</summary>
    /// <param name="value">Comment text without consecutive or trailing hyphens.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteComment(scoped ReadOnlySpan<byte> value, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a processing instruction.</summary>
    /// <param name="target">Processing instruction target.</param>
    /// <param name="data">Instruction data without the closing delimiter.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteProcessingInstruction(string target, string data, int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Writes a processing instruction.</summary>
    /// <param name="target">Processing instruction target.</param>
    /// <param name="data">Instruction data without the closing delimiter.</param>
    /// <param name="indentationLevel">Caller-supplied depth or <see cref="Inline"/> for mixed content. Ignored in compact mode.</param>
    public void WriteProcessingInstruction(
        scoped ReadOnlySpan<byte> target,
        scoped ReadOnlySpan<byte> data,
        int indentationLevel = 0) => throw new NotImplementedException();

    /// <summary>Copies trusted XML verbatim without escaping.</summary>
    /// <param name="xml">Trusted markup. Rejected when SafeWrite is enabled.</param>
    public void WriteRaw(string xml) => throw new NotImplementedException();

    /// <summary>Copies trusted XML verbatim without escaping.</summary>
    /// <param name="xml">Trusted markup. Rejected when SafeWrite is enabled.</param>
    public void WriteRaw(scoped ReadOnlySpan<byte> xml) => throw new NotImplementedException();

    /// <summary>Drains buffered bytes and flushes the destination without completing the document.</summary>
    public void Flush() => throw new NotImplementedException();

    /// <summary>Checks completeness in SafeWrite mode, drains buffered output and ends the document.</summary>
    public void Complete() => throw new NotImplementedException();

    /// <summary>Drains remaining output and releases borrowed resources without closing the destination or adding end tags.</summary>
    public void Dispose() => throw new NotImplementedException();
}
