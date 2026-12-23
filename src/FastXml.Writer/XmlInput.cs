using System.Buffers;
using System.Text;

namespace FastXml;

/// <summary>One borrowed string or UTF-8 span, valid only during the current operation.</summary>
internal readonly ref struct XmlInput
{
    /// <summary>Borrows a non-null UTF-16 value.</summary>
    internal XmlInput(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>Borrows UTF-8 bytes without decoding them into a string.</summary>
    internal XmlInput(ReadOnlySpan<byte> bytes) => Bytes = bytes;

    internal string? Text { get; }
    internal ReadOnlySpan<byte> Bytes { get; }
    internal bool IsEmpty => Text is null ? Bytes.IsEmpty : Text.Length == 0;

    /// <summary>Rejects malformed scalars and names outside the XML 1.0 Name production.</summary>
    internal void ValidateName()
    {
        if (IsEmpty)
        {
            throw new ArgumentException("An XML name cannot be empty.");
        }

        int length = Text?.Length ?? Bytes.Length;
        for (int i = 0; i < length;)
        {
            int value = Text is null ? Bytes[i] : Text[i];
            // ASCII letters are valid at every position in either encoding.
            if (char.IsAsciiLetter((char)value))
            {
                i++;
                continue;
            }

            int width = 1;
            if (value >= 128)
            {
                var status = Text is null
                    ? Rune.DecodeFromUtf8(Bytes[i..], out var scalar, out width)
                    : Rune.DecodeFromUtf16(Text.AsSpan(i), out scalar, out width);
                if (status != OperationStatus.Done)
                {
                    throw new ArgumentException("Invalid encoding in XML name.");
                }

                value = scalar.Value;
            }

            if (!IsNameStart(value) && (i == 0 || !IsNameContinuation(value)))
            {
                throw new ArgumentException("Invalid XML name.");
            }

            i += width;
        }
    }

    /// <summary>Tests the remaining XML 1.0 NameStartChar ranges after the ASCII letter check.</summary>
    private static bool IsNameStart(int value) => value is
        '_' or ':' or
        >= 0xC0 and <= 0xD6 or >= 0xD8 and <= 0xF6 or >= 0xF8 and <= 0x2FF or
        >= 0x370 and <= 0x37D or >= 0x37F and <= 0x1FFF or >= 0x200C and <= 0x200D or
        >= 0x2070 and <= 0x218F or >= 0x2C00 and <= 0x2FEF or >= 0x3001 and <= 0xD7FF or
        >= 0xF900 and <= 0xFDCF or >= 0xFDF0 and <= 0xFFFD or >= 0x10000 and <= 0xEFFFF;

    /// <summary>Tests additional NameChar ranges permitted after the first scalar.</summary>
    private static bool IsNameContinuation(int value) => value is
        '-' or '.' or >= '0' and <= '9' or 0xB7 or >= 0x300 and <= 0x36F or >= 0x203F and <= 0x2040;
}
