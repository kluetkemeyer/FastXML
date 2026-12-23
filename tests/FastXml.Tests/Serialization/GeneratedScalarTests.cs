using FastXml.Tests.Mapping;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Mapping.ScalarMappingTests;
using static FastXml.Tests.Serialization.GeneratedMappingFixture;

[assembly: FastXml.FastXmlSerializable(typeof(Scalar<float>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<double>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<Guid>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<byte[]>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<DateTime>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<DateTimeOffset>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<Status>))]
[assembly: FastXml.FastXmlSerializable(typeof(Scalar<int?[]>))]
[assembly: FastXml.FastXmlSerializable(typeof(PresenceMappingTests.Score))]

namespace FastXml.Tests.Serialization;

/// <summary>Checks the additional scalar conversions independently of the object graph.</summary>
public sealed class GeneratedScalarTests
{
    /// <summary>Single precision preserves finite values and XML infinity tokens.</summary>
    [Fact]
    public void SingleValues()
    {
        Check(1.25f, "1.25");
        Check(float.NegativeInfinity, "-INF");
    }

    /// <summary>Double precision preserves special values.</summary>
    [Fact]
    public void DoubleValues()
    {
        Check(-0.125d, "-0.125");
        Check(double.PositiveInfinity, "INF");
        Check(double.NaN, "NaN");
    }

    /// <summary>UUIDs use the hyphenated representation.</summary>
    [Fact]
    public void GuidValue()
    {
        const string text = "01234567-89ab-cdef-0123-456789abcdef";
        Check(new Guid(text), text);
    }

    /// <summary>Binary values are a single scalar with optional input whitespace.</summary>
    [Fact]
    public void BinaryValue()
    {
        Check<byte[]>([0, 1, 255], "AAH/");
        Check<byte[]>([], "");
        Assert.Equal<byte>([0, 1, 255], Decode<Scalar<byte[]>>("<scalar><Value> AA H/ </Value></scalar>").Value);
    }

    /// <summary>DateTime keeps the tick precision and UTC or unspecified kind.</summary>
    [Fact]
    public void DateTimeValue()
    {
        var time = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddTicks(1);
        Assert.Equal(DateTimeKind.Utc, Check(time, "2025-01-02T03:04:05.0000001Z").Kind);
        Assert.Equal(DateTimeKind.Unspecified, Check(new DateTime(2025, 1, 2), "2025-01-02T00:00:00").Kind);
    }

    /// <summary>Offset information survives serialization and parsing.</summary>
    [Fact]
    public void OffsetValue()
    {
        var time = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(330));
        Assert.Equal(time.Offset, Check(time, "2025-01-02T03:04:05+05:30").Offset);
    }

    /// <summary>Enum metadata replaces the default spelling only for the annotated member.</summary>
    [Fact]
    public void EnumValues()
    {
        Check(Status.New, "New");
        Check(Status.InProgress, "in-progress");
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, new Scalar<Status> { Value = (Status)9 }));
    }

    /// <summary>Null numbers and zero are distinct.</summary>
    [Fact]
    public void OptionalValue()
    {
        Assert.Null(CrossRead(new PresenceMappingTests.Score(), $"""<Score xmlns:i="{XmlSchemaInstance}"><Value i:nil="true"/></Score>""").Value);
        Assert.Equal(0, CrossRead(new PresenceMappingTests.Score { Value = 0 }, "<Score><Value>0</Value></Score>").Value);
    }

    /// <summary>Null items in a numeric array keep their index.</summary>
    [Fact]
    public void OptionalItems()
    {
        var result = CrossRead(new Scalar<int?[]> { Value = [2, null, 0] },
            $"""<scalar xmlns:i="{XmlSchemaInstance}"><Value><int>2</int><int i:nil="true"/><int>0</int></Value></scalar>""");
        Assert.Equal<int?>([2, null, 0], result.Value);
    }

    /// <summary>Invalid input is rejected without echoing the payload.</summary>
    [Fact]
    public void InvalidScalarValues()
    {
        Reject<Status>("InProgress");
        Reject<Status>("1");
        Reject<Guid>("not-a-guid");
        Reject<byte[]>("*");
        Reject<DateTime>("no-date");
        Reject<DateTimeOffset>("no-offset");
        Reject<DateTimeOffset>("2025-01-02T03:04:05");
    }

    /// <summary>Reads the hand-written token and both serializers' outputs.</summary>
    private static T Check<T>(T value, string text)
    {
        var result = CrossRead(new Scalar<T> { Value = value }, $"<scalar><Value>{text}</Value></scalar>");
        Assert.Equal(value, result.Value);
        return result.Value;
    }

    /// <summary>Asserts that a malformed token cannot be converted.</summary>
    private static void Reject<T>(string text) =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Scalar<T>>($"<scalar><Value>{text}</Value></scalar>"));
}
