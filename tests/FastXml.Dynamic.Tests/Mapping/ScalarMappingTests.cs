using System.Globalization;
using System.Xml.Serialization;
using Xunit;
using static FastXml.Dynamic.Tests.Mapping.MappingFixture;
using static FastXml.Dynamic.Tests.Serialization.RuntimeMappingFixture;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Exercises one closed scalar mapping per case.</summary>
public sealed class ScalarMappingTests
{
    /// <summary>A symbolic value with one explicit wire name.</summary>
    public enum Status
    {
        /// <summary>The default spelling.</summary>
        New,

        /// <summary>A name containing punctuation.</summary>
        [XmlEnum("in-progress")]
        InProgress,
    }

    /// <summary>Checks the XML spelling and parsed value for SignedByte.</summary>
    [Fact]
    public void SignedByteUsesXmlForm() => Check(sbyte.MinValue, "-128");

    /// <summary>Checks the XML spelling and parsed value for UnsignedByte.</summary>
    [Fact]
    public void UnsignedByteUsesXmlForm() => Check(byte.MaxValue, "255");

    /// <summary>Checks the XML spelling and parsed value for Int16.</summary>
    [Fact]
    public void Int16UsesXmlForm() => Check(short.MinValue, "-32768");

    /// <summary>Checks the XML spelling and parsed value for UInt16.</summary>
    [Fact]
    public void UInt16UsesXmlForm() => Check(ushort.MaxValue, "65535");

    /// <summary>Checks the XML spelling and parsed value for Int32.</summary>
    [Fact]
    public void Int32UsesXmlForm() => Check(int.MinValue, "-2147483648");

    /// <summary>Checks the XML spelling and parsed value for UInt32.</summary>
    [Fact]
    public void UInt32UsesXmlForm() => Check(uint.MaxValue, "4294967295");

    /// <summary>Checks the XML spelling and parsed value for Int64.</summary>
    [Fact]
    public void Int64UsesXmlForm() => Check(long.MinValue, "-9223372036854775808");

    /// <summary>Checks the XML spelling and parsed value for UInt64.</summary>
    [Fact]
    public void UInt64UsesXmlForm() => Check(ulong.MaxValue, "18446744073709551615");

    /// <summary>Checks the XML spelling and parsed value for BooleanTrue.</summary>
    [Fact]
    public void BooleanTrueUsesXmlForm() => Check(true, "true");

    /// <summary>Checks the XML spelling and parsed value for BooleanFalse.</summary>
    [Fact]
    public void BooleanFalseUsesXmlForm() => Check(false, "false");

    /// <summary>Checks the XML spelling and parsed value for Single.</summary>
    [Fact]
    public void SingleUsesXmlForm() => Check(1.25f, "1.25");

    /// <summary>Checks the XML spelling and parsed value for Double.</summary>
    [Fact]
    public void DoubleUsesXmlForm() => Check(-0.125d, "-0.125");

    /// <summary>Checks the XML spelling and parsed value for PositiveInfinity.</summary>
    [Fact]
    public void PositiveInfinityUsesXmlForm() => Check(double.PositiveInfinity, "INF");

    /// <summary>Checks the XML spelling and parsed value for NegativeInfinity.</summary>
    [Fact]
    public void NegativeInfinityUsesXmlForm() => Check(float.NegativeInfinity, "-INF");

    /// <summary>Checks the XML spelling and parsed value for NotANumber.</summary>
    [Fact]
    public void NotANumberUsesXmlForm() => Check(double.NaN, "NaN");

    /// <summary>Checks the XML spelling and parsed value for Guid.</summary>
    [Fact]
    public void GuidUsesXmlForm() => Check(new Guid("01234567-89ab-cdef-0123-456789abcdef"), "01234567-89ab-cdef-0123-456789abcdef");

    /// <summary>Checks the XML spelling and parsed value for DefaultEnum.</summary>
    [Fact]
    public void DefaultEnumUsesXmlForm() => Check(Status.New, "New");

    /// <summary>Checks the XML spelling and parsed value for RenamedEnum.</summary>
    [Fact]
    public void RenamedEnumUsesXmlForm() => Check(Status.InProgress, "in-progress");

    /// <summary>Checks the XML spelling and parsed value for Whitespace.</summary>
    [Fact]
    public void WhitespaceUsesXmlForm() => Check("   ", "   ");

    /// <summary>Binary data is a Base64 scalar even though the CLR type is an array.</summary>
    [Fact]
    public void ByteArrayUsesBase64() => Check<byte[]>([0, 1, 255], "AAH/");

    /// <summary>Decimal values preserve the decimal point under different cultures.</summary>
    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void DecimalUsesInvariantFormat(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            Check(12.50m, "12.50");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>UTC timestamps preserve their kind and subsecond ticks.</summary>
    [Fact]
    public void DateTimePreservesUtc()
    {
        var value = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddTicks(1);
        var result = Check(value, "2025-01-02T03:04:05.0000001Z");
        Assert.Equal(DateTimeKind.Utc, result.Kind);
    }

    /// <summary>Equal instants with different offsets are distinguishable.</summary>
    [Fact]
    public void DateTimeOffsetPreservesOffset()
    {
        var value = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(330));
        var result = Check(value, "2025-01-02T03:04:05+05:30");
        Assert.Equal(value.Offset, result.Offset);
    }

    /// <summary>Both numeric forms are accepted on input.</summary>
    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    public void BooleanAcceptsNumericInput(string text, bool expected)
    {
        Assert.Equal(expected, Decode<Scalar<bool>>($"<scalar><Value>{text}</Value></scalar>").Value);
    }

    /// <summary>Checks a single typed value against its literal XML representation.</summary>
    private static T Check<T>(T value, string text)
    {
        var result = CrossRead(new Scalar<T> { Value = value }, $"<scalar><Value>{text}</Value></scalar>");
        Assert.Equal(value, result.Value);
        return result.Value;
    }

    /// <summary>Holds a single scalar with a stable root for every closed type.</summary>
    [XmlRoot("scalar")]
    public sealed class Scalar<T>
    {
        /// <summary>Gets or sets the scalar under test.</summary>
        public T Value { get; set; } = default!;
    }
}
