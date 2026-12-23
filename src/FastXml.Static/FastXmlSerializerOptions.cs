namespace FastXml;

/// <summary>Immutable document formatting shared by both serializer entry points.</summary>
public readonly record struct FastXmlSerializerOptions
{
    private readonly FastXmlWriterOptions _writer;

    /// <summary>Gets the same settings as a zero-initialized instance.</summary>
    public static FastXmlSerializerOptions Default => default;

    /// <summary>Gets or sets whether to indent elements. Defaults to true.</summary>
    public bool PrettyPrint
    {
        get => _writer.PrettyPrint;
        init => _writer = _writer with { PrettyPrint = value };
    }

    /// <summary>Gets or sets whether to emit the UTF-8 declaration. Defaults to true.</summary>
    public bool WriteXmlDeclaration
    {
        get => _writer.WriteXmlDeclaration;
        init => _writer = _writer with { WriteXmlDeclaration = value };
    }

    /// <summary>Gets or sets the nonnegative indentation width. Defaults to two.</summary>
    public int IndentSize
    {
        get => _writer.IndentSize;
        init => _writer = _writer with { IndentSize = value };
    }

    /// <summary>Gets or sets the space or tab used for indentation. Defaults to space.</summary>
    public char IndentCharacter
    {
        get => _writer.IndentCharacter;
        init => _writer = _writer with { IndentCharacter = value };
    }

    /// <summary>Gets or sets the LF, CR or CRLF separator. Defaults to LF.</summary>
    public string NewLine
    {
        get => _writer.NewLine;
        init => _writer = _writer with { NewLine = value };
    }

    /// <summary>Returns the formatting with the writer's default validation policy.</summary>
    internal FastXmlWriterOptions ToWriterOptions() => _writer;
}
