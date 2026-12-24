namespace FastXml;

/// <summary>Reports a serializer registration or document processing failure.</summary>
public sealed class FastXmlSerializationException : Exception
{
    private Stack<string>? _writePath;

    /// <summary>Creates an exception with the default message.</summary>
    public FastXmlSerializationException()
    {
    }

    /// <summary>Creates an exception with a payload-free diagnostic.</summary>
    public FastXmlSerializationException(string? message) : base(message)
    {
    }

    /// <summary>Creates an exception with a diagnostic and its underlying cause.</summary>
    public FastXmlSerializationException(string? message, Exception? innerException) : base(message, innerException)
    {
    }

    /// <inheritdoc />
    public override string Message => _writePath is null
        ? base.Message
        : $"{base.Message} Path: {string.Join(".", _writePath)}";

    /// <summary>Collects trusted names from the failed member back to the root.</summary>
    internal void PrependName(string name) => (_writePath ??= new()).Push(name);
}
