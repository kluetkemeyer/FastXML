using System.Xml.Serialization;
using Xunit;
using static FastXml.Dynamic.Tests.Mapping.MappingFixture;
using static FastXml.Dynamic.Tests.Serialization.RuntimeMappingFixture;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Isolates mapping failures from invalid values and cyclic instances.</summary>
public sealed class InvalidMappingTests
{
    /// <summary>Each invalid declaration must fail before reading from the stream.</summary>
    [Theory]
    [InlineData(typeof(DuplicateElements))]
    [InlineData(typeof(DuplicateAttributes))]
    [InlineData(typeof(ConflictingRoles))]
    [InlineData(typeof(ComplexAttributeTarget))]
    [InlineData(typeof(PartialOrder))]
    [InlineData(typeof(DuplicateOrder))]
    [InlineData(typeof(InvalidNullable))]
    [InlineData(typeof(MissingConstructor))]
    [InlineData(typeof(HiddenMember))]
    [InlineData(typeof(MultipleTextMembers))]
    public void InvalidDeclarationPreventsReading(Type model)
    {
        var check = typeof(InvalidMappingTests).GetMethod(nameof(RejectMapping), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        check.MakeGenericMethod(model).CreateDelegate<Action>()();
    }

    /// <summary>Recursive type definitions are legal for finite trees.</summary>
    [Fact]
    public void FiniteRecursiveModelIsValid()
    {
        var result = CrossRead(new Link { Next = new Link() }, "<Link><Next /></Link>");
        Assert.NotNull(result.Next);
        Assert.Null(result.Next.Next);
    }

    /// <summary>Re-entering the same instance along the active path is an error.</summary>
    [Fact]
    public void CyclicInstanceFailsWhileWriting()
    {
        var value = new Link();
        value.Next = value;
        using var output = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Serialize(output, value));
        Assert.True(output.CanWrite);
    }

    /// <summary>Rejects invalid metadata in both directions before accessing caller-owned streams.</summary>
    private static void RejectMapping<T>()
    {
        using var output = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Serialize(output, default(T)!));
        Assert.Equal(0, output.Length);
        using var input = new MemoryStream("<root/>"u8.ToArray());
        Assert.Throws<FastXmlSerializationException>(() => FastDynamicXmlSerializer.Deserialize<T>(input));
        Assert.Equal(0, input.Position);
    }

    /// <summary>Two elements compete for the same expanded name.</summary>
    public sealed class DuplicateElements
    {
        /// <summary>Gets or sets the first value.</summary>
        [XmlElement("value")]
        public int First { get; set; }

        /// <summary>Gets or sets the conflicting value.</summary>
        [XmlElement("value")]
        public int Second { get; set; }
    }

    /// <summary>Two attributes compete for the same expanded name.</summary>
    public sealed class DuplicateAttributes
    {
        /// <summary>Gets or sets the first attribute.</summary>
        [XmlAttribute("id")]
        public int First { get; set; }

        /// <summary>Gets or sets the conflicting attribute.</summary>
        [XmlAttribute("id")]
        public int Second { get; set; }
    }

    /// <summary>One member has incompatible XML roles.</summary>
    public sealed class ConflictingRoles
    {
        /// <summary>Gets or sets the ambiguous member.</summary>
        [XmlElement, XmlAttribute]
        public int Value { get; set; }
    }

    /// <summary>An object cannot be rendered as a scalar attribute.</summary>
    public sealed class ComplexAttributeTarget
    {
        /// <summary>Gets or sets an invalid attribute target.</summary>
        [XmlAttribute]
        public Link? Value { get; set; }
    }

    /// <summary>One element is missing its order.</summary>
    public sealed class PartialOrder
    {
        /// <summary>Gets or sets an ordered value.</summary>
        [XmlElement(Order = 0)]
        public int First { get; set; }

        /// <summary>Gets or sets an unordered value.</summary>
        public int Second { get; set; }
    }

    /// <summary>Two elements share an explicit position.</summary>
    public sealed class DuplicateOrder
    {
        /// <summary>Gets or sets the first value.</summary>
        [XmlElement(Order = 1)]
        public int First { get; set; }

        /// <summary>Gets or sets the competing value.</summary>
        [XmlElement(Order = 1)]
        public int Second { get; set; }
    }

    /// <summary>A nullable number with a forbidden nil policy.</summary>
    public sealed class InvalidNullable
    {
        /// <summary>Gets or sets a number with contradictory metadata.</summary>
        [XmlElement(IsNullable = false)]
        public int? Number { get; set; }
    }

    /// <summary>A model that cannot be constructed without arguments.</summary>
    public sealed class MissingConstructor
    {
        /// <summary>Initializes the model from a required argument.</summary>
        public MissingConstructor(int id)
        {
            Id = id;
        }

        /// <summary>Gets or sets the identifier.</summary>
        public int Id { get; set; }
    }

    /// <summary>A derived member hides a base member with an incompatible type.</summary>
    public sealed class HiddenMember : InheritanceMappingTests.Entity
    {
        /// <summary>Gets or sets the conflicting text identifier.</summary>
        public new string? Id { get; set; }
    }

    /// <summary>Two members claim the same text content.</summary>
    public sealed class MultipleTextMembers
    {
        /// <summary>Gets or sets the first text member.</summary>
        [XmlText]
        public string? First { get; set; }

        /// <summary>Gets or sets the conflicting text member.</summary>
        [XmlText]
        public string? Second { get; set; }
    }

    /// <summary>A recursive model that permits finite and cyclic instances.</summary>
    public sealed class Link
    {
        /// <summary>Gets or sets the next node.</summary>
        public Link? Next { get; set; }
    }
}
