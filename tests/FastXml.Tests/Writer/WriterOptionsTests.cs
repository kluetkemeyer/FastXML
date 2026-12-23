using Xunit;

namespace FastXml.Tests.Writer;

/// <summary>Checks option defaults, independent overrides and construction.</summary>
public sealed class WriterOptionsTests
{
    /// <summary>Zero initialization, construction and the named default must agree.</summary>
    [Fact]
    public void DefaultsAreConsistent()
    {
        FastXmlWriterOptions options = default;
        Assert.False(options.SafeWrite);
        Assert.True(options.PrettyPrint);
        Assert.True(options.WriteXmlDeclaration);
        Assert.Equal(2, options.IndentSize);
        Assert.Equal(' ', options.IndentCharacter);
        Assert.Equal("\n", options.NewLine);
        Assert.Equal(options, new FastXmlWriterOptions());
        Assert.Equal(options, FastXmlWriterOptions.Default);
        Assert.Equal(options, new FastXmlWriterOptions
        {
            SafeWrite = false,
            PrettyPrint = true,
            WriteXmlDeclaration = true,
            IndentSize = 2,
            IndentCharacter = ' ',
            NewLine = "\n"
        });
    }

    /// <summary>Changing a copy must leave the original options intact.</summary>
    [Fact]
    public void WithExpressionPreservesTheOriginal()
    {
        var original = new FastXmlWriterOptions { SafeWrite = true, IndentCharacter = '\t' };
        var copy = original with { PrettyPrint = false, WriteXmlDeclaration = false, IndentSize = 0, NewLine = "\r\n" };
        Assert.True(copy.SafeWrite);
        Assert.False(copy.PrettyPrint);
        Assert.False(copy.WriteXmlDeclaration);
        Assert.Equal(0, copy.IndentSize);
        Assert.Equal('\t', copy.IndentCharacter);
        Assert.Equal("\r\n", copy.NewLine);
        Assert.True(original.PrettyPrint);
        Assert.True(original.WriteXmlDeclaration);
        Assert.Equal(2, original.IndentSize);
        Assert.Equal("\n", original.NewLine);
    }

    /// <summary>Both constructors without settings select the default format.</summary>
    [Fact]
    public void ConstructorsWithoutOptionsUseDefaults()
    {
        using var first = new FastXmlWriter(Stream.Null);
        using var second = new FastXmlWriter(Stream.Null, stackalloc byte[128]);
        Assert.Equal(FastXmlWriterOptions.Default, first.Options);
        Assert.Equal(FastXmlWriterOptions.Default, second.Options);
    }

    /// <summary>Both constructors with options expose the supplied settings.</summary>
    [Fact]
    public void ConstructorsWithOptionsPreserveSettings()
    {
        var options = new FastXmlWriterOptions { SafeWrite = true, NewLine = "\r\n", IndentSize = 4 };
        using var first = new FastXmlWriter(Stream.Null, options);
        using var second = new FastXmlWriter(Stream.Null, stackalloc byte[128], options);
        Assert.Equal(options, first.Options);
        Assert.Equal(options, second.Options);
    }
}
