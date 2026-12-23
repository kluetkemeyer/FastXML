using FastXml.Generation;

namespace FastXml.Fixtures;

/// <summary>Stateless test double for two fixed XML documents used to measure call overhead.</summary>
internal sealed class DispatchProbeSerializer : IFastXmlSerializer<DispatchProbeSerializer.Signal>
{
    internal static readonly FastXmlSerializerOptions Compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Writes one of the two fixture documents after checking option forwarding.</summary>
    public void Serialize(Stream stream, Signal value, FastXmlSerializerOptions options)
    {
        if (options != Compact)
        {
            throw new InvalidOperationException("The dispatch probe requires compact output without a declaration.");
        }

        stream.Write(value.Enabled ? "<v>1</v>"u8 : "<v>0</v>"u8);
    }

    /// <summary>Checks the exact fixture bytes and returns the decoded signal.</summary>
    public Signal Deserialize(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[8];
        stream.ReadExactly(bytes);
        if (bytes.SequenceEqual("<v>1</v>"u8))
        {
            return new Signal(true);
        }

        if (bytes.SequenceEqual("<v>0</v>"u8))
        {
            return new Signal(false);
        }

        throw new InvalidDataException("Unexpected dispatch probe document.");
    }

    /// <summary>A single value with two possible wire representations.</summary>
    internal readonly record struct Signal(bool Enabled);
}
