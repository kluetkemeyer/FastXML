using System.Text;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Exercises member conversions with static registration and independent runtime generation.</summary>
public sealed class InvalidScalarTests
{
    private static readonly DateTimeOffset _initial = new(2025, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(345));

    /// <summary>Both inclusive byte limits survive short reads and framework interchange.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void ByteLimitsRoundTrip(byte value)
    {
        var model = new ScalarModels.Scalar<byte> { Value = value };
        var result = ScalarFixture.CrossRead(model, $"<scalar><Value>{value}</Value></scalar>");
        Assert.Equal(value, result.Value);
    }

    /// <summary>Conversion fails immediately outside either end of the unsigned range.</summary>
    [Theory]
    [InlineData("-1")]
    [InlineData("256")]
    public void ByteOutsideRangeFails(string token)
    {
        Reject<ScalarModels.Scalar<byte>>($"<scalar><Value>{token}</Value></scalar>", "Invalid scalar value", token);
    }

    /// <summary>Omission retains both initializers while an explicit nil clears only the nullable value.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OffsetPresencePreservesOrClearsInitializers(bool nil)
    {
        string xml = nil
            ? $"""<Offsets xmlns:xsi="{ScalarMapping.XmlSchemaInstance}"><Optional xsi:nil="true"/></Offsets>"""
            : "<Offsets/>";
        foreach (var result in new[] { ScalarMapping.Read<Offsets>(xml), ScalarFixture.Decode<Offsets>(xml) })
        {
            Assert.True(_initial.EqualsExact(result.Required));
            Assert.Equal(nil ? (DateTimeOffset?)null : _initial, result.Optional);
        }
    }

    /// <summary>FastXML requires a token even where the framework supplies the default offset value.</summary>
    [Fact]
    public void EmptyOffsetIsNotMissing()
    {
        const string xml = "<Offsets><Required/></Offsets>";
        Assert.Equal(default, ScalarMapping.Read<Offsets>(xml).Required);
        Reject<Offsets>(xml, "Invalid scalar value", "<Required/>");
    }

    /// <summary>An empty nullable element without a nil marker still needs a valid token.</summary>
    [Fact]
    public void EmptyOffsetIsNotNil()
    {
        Reject<Offsets>("<Offsets><Optional/></Offsets>", "Invalid scalar value", "<Optional/>");
    }

    /// <summary>An explicit zone must survive even when the initializer uses a different offset.</summary>
    [Fact]
    public void ExplicitOffsetRoundTrips()
    {
        var value = new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.FromMinutes(-210));
        const string text = "2026-02-03T04:05:06-03:30";
        var result = ScalarFixture.CrossRead(new Offsets { Required = value, Optional = value },
            $"<Offsets><Required>{text}</Required><Optional>{text}</Optional></Offsets>");
        Assert.True(value.EqualsExact(result.Required));
        Assert.True(value.EqualsExact(Assert.IsType<DateTimeOffset>(result.Optional)));
    }

    /// <summary>Legal escapes preserve literal text resembling a forbidden reference.</summary>
    [Fact]
    public void EscapedTextRoundTrips()
    {
        var model = new ScalarModels.Scalar<string> { Value = "<&#x0;>" };
        var result = ScalarFixture.CrossRead(model, "<scalar><Value>&lt;&amp;#x0;&gt;</Value></scalar>");
        Assert.Equal(model.Value, result.Value);
    }

    /// <summary>XML parsing rejects a reference to NUL before string assignment.</summary>
    [Fact]
    public void NullCharacterReferenceFailsOnRead()
    {
        Reject<ScalarModels.Scalar<string>>("<scalar><Value>private-text&#x0;</Value></scalar>", "Malformed XML", "private-text");
    }

    /// <summary>Writing a forbidden character leaves the caller's destination open.</summary>
    [Fact]
    public void NullCharacterFailsOnWrite()
    {
        using var output = new MemoryStream();
        var model = new ScalarModels.Scalar<string> { Value = "private-text\0end" };
        var error = Assert.Throws<ArgumentException>(() => ScalarSerializer.Serialize(output, model));
        Assert.StartsWith("Invalid XML control character.", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private-text", error.ToString(), StringComparison.Ordinal);
        Assert.True(output.CanWrite);
    }

    /// <summary>Checks the public failure category and redaction on a caller-owned one-byte stream.</summary>
    private static void Reject<T>(string xml, string category, string payload)
    {
        using var input = new ScalarMapping.ShortReadStream(Encoding.UTF8.GetBytes(xml));
        var error = Assert.Throws<FastXmlSerializationException>(() => ScalarSerializer.Deserialize<T>(input));
        Assert.StartsWith(category, error.Message, StringComparison.Ordinal);
        // Stack traces can contain the same digits as a byte token in paths or line numbers.
        Assert.DoesNotContain(payload, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("&#x0;", error.Message, StringComparison.Ordinal);
        Assert.Null(error.InnerException);
        Assert.True(input.CanRead);
    }

    /// <summary>Non-default initializers distinguish absence from assignment.</summary>
    public sealed class Offsets
    {
        /// <summary>Gets or sets the non-nullable value.</summary>
        public DateTimeOffset Required { get; set; } = _initial;

        /// <summary>Gets or sets the value that permits explicit nil.</summary>
        public DateTimeOffset? Optional { get; set; } = _initial;
    }
}
