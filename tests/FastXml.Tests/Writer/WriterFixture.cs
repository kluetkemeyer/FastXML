using System.Text;
using System.Xml.Linq;
using Xunit;

namespace FastXml.Tests.Writer;

/// <summary>Exercises the mutable writer without copying it or capturing it in a closure.</summary>
internal static class WriterFixture
{
    /// <summary>Runs a sequence of operations on one writer.</summary>
    internal delegate void WriteAction(ref FastXmlWriter writer);

    /// <summary>Gets compact output settings for exact fragment comparisons.</summary>
    internal static FastXmlWriterOptions Compact => new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Gets compact settings with structural validation enabled.</summary>
    internal static FastXmlWriterOptions Safe => Compact with { SafeWrite = true };

    /// <summary>Completes a document and returns all bytes, including any bytes emitted by disposal.</summary>
    internal static byte[] Render(FastXmlWriterOptions options, WriteAction write, int bufferSize = 256)
    {
        using var output = new MemoryStream();
        Span<byte> buffer = stackalloc byte[bufferSize];
        var writer = new FastXmlWriter(output, buffer, options);
        try
        {
            write(ref writer);
            writer.Complete();
        }
        finally
        {
            writer.Dispose();
        }

        Assert.True(output.CanWrite);
        return output.ToArray();
    }

    /// <summary>Requires exact UTF-8 bytes without a BOM and a separately parseable XML document.</summary>
    internal static void AssertDocument(string expected, byte[] actual)
    {
        Assert.Equal(Encoding.UTF8.GetBytes(expected), actual);
        using var input = new MemoryStream(actual);
        XDocument.Load(input, LoadOptions.PreserveWhitespace);
    }
}
