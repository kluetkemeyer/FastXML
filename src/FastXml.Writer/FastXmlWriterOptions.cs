namespace FastXml;

/// <summary>Immutable UTF-8 writer settings. Zero initialization selects the documented defaults.</summary>
public readonly record struct FastXmlWriterOptions
{
    // Normalize explicit defaults so equivalent configurations also compare equal.
    private readonly int? _indentSize;
    private readonly char? _indentCharacter;
    private readonly string? _newLine;

    /// <summary>Gets the standard settings without allocating an options object.</summary>
    public static FastXmlWriterOptions Default => default;

    /// <summary>Gets or sets whether to track and validate the open XML path. Defaults to false.</summary>
    public bool SafeWrite { get; init; }

    /// <summary>Gets or sets whether to validate element and attribute names. Defaults to true.</summary>
    /// <remarks>
    /// Disable only for correctly encoded XML names verified in advance, for example by a source generator.
    /// Invalid names can produce malformed XML even with SafeWrite. Values and processing instruction
    /// targets remain checked.
    /// </remarks>
    public bool ValidateNames
    {
        get => !field;
        init => field = !value;
    }

    /// <summary>Gets or sets whether to insert line breaks and indentation. Defaults to true.</summary>
    public bool PrettyPrint
    {
        get => !field;
        init => field = !value;
    }

    /// <summary>Gets or sets whether to emit the XML 1.0 declaration. Defaults to true.</summary>
    public bool WriteXmlDeclaration
    {
        get => !field;
        init => field = !value;
    }

    /// <summary>Gets or sets the nonnegative number of characters per indentation level. Defaults to two.</summary>
    public int IndentSize
    {
        get => _indentSize ?? 2;
        init => _indentSize = value == 2 ? null : value;
    }

    /// <summary>Gets or sets the indentation character, either a space (default) or a tab.</summary>
    public char IndentCharacter
    {
        get => _indentCharacter ?? ' ';
        init => _indentCharacter = value == ' ' ? null : value;
    }

    /// <summary>Gets or sets the formatting line separator. Supports LF (default), CRLF and CR.</summary>
    public string NewLine
    {
        get => _newLine ?? "\n";
        init => _newLine = value == "\n" ? null : value;
    }
}
