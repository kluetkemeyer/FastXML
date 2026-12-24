using System.Xml.Serialization;
using FastXml.Fixtures;
using Xunit;

namespace FastXml.Dynamic.Tests.Serialization;

/// <summary>Checks invalid overrides without static registration.</summary>
public sealed class InvalidOverrideTests
{
    /// <summary>Changing the local name invalidates the inherited attribute.</summary>
    [Fact]
    public void RenamedAttributeFails() => AssertInvalid<Renamed>();

    /// <summary>Omitting the annotation changes the role to an element.</summary>
    [Fact]
    public void DroppedAttributeFails() => AssertInvalid<Dropped>();

    /// <summary>Changing only the namespace also changes the expanded name.</summary>
    [Fact]
    public void ChangedNamespaceFails() => AssertInvalid<ChangedNamespace>();

    /// <summary>Checks framework construction and both runtime directions before any I/O.</summary>
    private static void AssertInvalid<T>() where T : new()
    {
        Assert.Throws<InvalidOperationException>(() => new XmlSerializer(typeof(T)));
        using var stream = new MemoryStream("<Derived/>"u8.ToArray());
        Assert.Throws<FastXmlSerializationException>(() => GraphSerializer.Serialize(stream, new T()));
        Assert.Equal(0, stream.Position);
        Assert.Throws<FastXmlSerializationException>(() => GraphSerializer.Deserialize<T>(stream));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Changes the attribute name.</summary>
    public sealed class Renamed : OverrideTests.Base
    {
        /// <summary>Gets or sets the renamed code.</summary>
        [XmlAttribute("other")]
        public override string? Code { get; set; }
    }

    /// <summary>Drops the annotation.</summary>
    public sealed class Dropped : OverrideTests.Base
    {
        /// <summary>Gets or sets the code as an element.</summary>
        public override string? Code { get; set; }
    }

    /// <summary>Qualifies the inherited attribute.</summary>
    public sealed class ChangedNamespace : OverrideTests.Base
    {
        /// <summary>Gets or sets the qualified code.</summary>
        [XmlAttribute("code", Namespace = "urn:other")]
        public override string? Code { get; set; }
    }
}
