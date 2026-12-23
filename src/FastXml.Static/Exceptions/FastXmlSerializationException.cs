namespace FastXml;

/// <summary>Reports a serializer registration or document processing failure.</summary>
public sealed class FastXmlSerializationException : Exception
{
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
}
