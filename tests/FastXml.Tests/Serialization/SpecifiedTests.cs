using System.Text;
using System.Xml.Linq;
using System.Xml.Serialization;
using FastXml.Tests.Mapping;
using Xunit;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Mapping.SpecifiedModels;

[assembly: FastXml.FastXmlSerializable(typeof(OptionalOrder))]
[assembly: FastXml.FastXmlSerializable(typeof(Comment))]
[assembly: FastXml.FastXmlSerializable(typeof(Assignment))]
[assembly: FastXml.FastXmlSerializable(typeof(Quantity))]
[assembly: FastXml.FastXmlSerializable(typeof(Discount))]
[assembly: FastXml.FastXmlSerializable(typeof(Options))]
[assembly: FastXml.FastXmlSerializable(typeof(Shipment))]
[assembly: FastXml.FastXmlSerializable(typeof(Batch))]
[assembly: FastXml.FastXmlSerializable(typeof(Labels))]
[assembly: FastXml.FastXmlSerializable(typeof(Versioned))]
[assembly: FastXml.FastXmlSerializable(typeof(Choice))]
[assembly: FastXml.FastXmlSerializable(typeof(Initialized))]
[assembly: FastXml.FastXmlSerializable(typeof(Computed))]
[assembly: FastXml.FastXmlSerializable(typeof(Visible))]
[assembly: FastXml.FastXmlSerializable(typeof(Caption))]
[assembly: FastXml.FastXmlSerializable(typeof(PrivateFlag))]

namespace FastXml.Tests.Serialization;

/// <summary>Checks member presence independently from the value stored in the model.</summary>
public sealed class SpecifiedTests
{
    /// <summary>A missing order retains defaults and an empty element is still present.</summary>
    [Theory]
    [InlineData(false, "hidden", "", false, null)]
    [InlineData(true, null, "", false, null)]
    [InlineData(true, "", "<FirstOrder/>", true, "")]
    [InlineData(true, "A&B", "<FirstOrder>A&amp;B</FirstOrder>", true, "A&B")]
    public void OptionalProperty(bool specified, string? value, string content, bool expected, string? text) =>
        Check(new OptionalOrder { FirstOrder = value, FirstOrderSpecified = specified }, $"<OptionalOrder>{content}</OptionalOrder>", copy =>
        {
            Assert.Equal(expected, copy.FirstOrderSpecified);
            Assert.Equal(text, copy.FirstOrder);
        });

    /// <summary>Omitted, nil, empty and nonempty nillable strings have distinct input states.</summary>
    [Theory]
    [InlineData(false, null, "", "initial")]
    [InlineData(true, null, "<Text i:nil='true'/>", null)]
    [InlineData(true, "", "<Text/>", "")]
    [InlineData(true, "note", "<Text>note</Text>", "note")]
    public void NillableString(bool specified, string? value, string content, string? expected) =>
        Check(new Comment { Text = value, TextSpecified = specified }, $"<Comment xmlns:i='{XmlSchemaInstance}'>{content}</Comment>", copy =>
        {
            Assert.Equal(specified, copy.TextSpecified);
            Assert.Equal(expected, copy.Text);
        });

    /// <summary>Element and attribute setters observe different assignment order in the reference reader.</summary>
    [Fact]
    public void SetterOrderMatchesReference() =>
        CheckRead<Assignment>("<Assignment Id='3'><Name>n</Name></Assignment>", copy =>
        {
            Assert.False(copy.AttributeFlag);
            Assert.True(copy.ElementFlag);
            Assert.True(copy.IdSpecified);
            Assert.True(copy.NameSpecified);
        });

    /// <summary>The flag uses the CLR name even for a renamed, qualified element.</summary>
    [Theory]
    [InlineData(false, 8, "", 9)]
    [InlineData(true, 0, "<qty xmlns='urn:order'>0</qty>", 0)]
    public void RenamedProperty(bool specified, int value, string content, int expected) =>
        Check(new Quantity { Count = value, CountSpecified = specified }, $"<Quantity>{content}</Quantity>", copy =>
        {
            Assert.Equal(specified, copy.CountSpecified);
            Assert.Equal(expected, copy.Count);
        });

    /// <summary>Suppression precedes nil handling, and an explicit nil still signals presence.</summary>
    [Theory]
    [InlineData(false, null, "", 5)]
    [InlineData(false, 3, "", 5)]
    [InlineData(true, null, "<Value i:nil='true'/>", null)]
    [InlineData(true, 0, "<Value>0</Value>", 0)]
    [InlineData(true, 7, "<Value>7</Value>", 7)]
    public void NullableDecimal(bool specified, int? value, string content, int? expected) =>
        Check(new Discount { Value = value, ValueSpecified = specified }, $"<Discount xmlns:i='{XmlSchemaInstance}'>{content}</Discount>", copy =>
        {
            Assert.Equal(specified, copy.ValueSpecified);
            Assert.Equal((decimal?)expected, copy.Value);
        });

    /// <summary>Struct assignment preserves both independent flags, including false and empty values.</summary>
    [Theory]
    [InlineData(false, false, "<Options/>")]
    [InlineData(true, false, "<Options label=''/>")]
    [InlineData(false, true, "<Options><Enabled>false</Enabled></Options>")]
    [InlineData(true, true, "<Options label=''><Enabled>false</Enabled></Options>")]
    public void IndependentFlags(bool label, bool enabled, string xml) =>
        Check(new Options { Name = "", NameSpecified = label, EnabledSpecified = enabled }, xml, copy =>
        {
            Assert.Equal(label, copy.NameSpecified);
            Assert.Equal(label ? "" : null, copy.Name);
            Assert.Equal(enabled, copy.EnabledSpecified);
            Assert.False(copy.Enabled);
        });

    /// <summary>The child and parent each honor their own presence rule.</summary>
    [Fact]
    public void NestedFlagsAreIndependent()
    {
        var order = new OptionalOrder { FirstOrder = "A", FirstOrderSpecified = true };
        Check(new Shipment { Order = order }, "<Shipment/>", copy =>
        {
            Assert.False(copy.OrderSpecified);
            Assert.False(Assert.IsType<OptionalOrder>(copy.Order).FirstOrderSpecified);
        });
        Check(new Shipment { Order = null, OrderSpecified = true },
            $"<Shipment xmlns:i='{XmlSchemaInstance}'><Order i:nil='true'/></Shipment>", copy =>
            {
                Assert.True(copy.OrderSpecified);
                Assert.Null(copy.Order);
            });
        Check(new Shipment { Order = order, OrderSpecified = true }, "<Shipment><Order><FirstOrder>A</FirstOrder></Order></Shipment>", copy =>
        {
            Assert.True(copy.OrderSpecified);
            Assert.True(Assert.IsType<OptionalOrder>(copy.Order).FirstOrderSpecified);
            Assert.Equal("A", copy.Order.FirstOrder);
        });
    }

    /// <summary>Nil, empty and populated wrappers all mark the collection as present.</summary>
    [Theory]
    [InlineData(false, 1, "")]
    [InlineData(true, -1, "<Values i:nil='true'/>")]
    [InlineData(true, 0, "<Values/>")]
    [InlineData(true, 1, "<Values><int>3</int></Values>")]
    public void WrappedArray(bool specified, int count, string content)
    {
        int[]? values = count switch { -1 => null, 0 => [], _ => [3] };
        Check(new Batch { Values = values, ValuesSpecified = specified }, $"<Batch xmlns:i='{XmlSchemaInstance}'>{content}</Batch>", copy =>
        {
            Assert.Equal(specified, copy.ValuesSpecified);
            Assert.Equal(specified ? values : null, copy.Values);
        });
    }

    /// <summary>A flat sequence supplies no presence information until the first item appears.</summary>
    [Theory]
    [InlineData(false, false, "")]
    [InlineData(true, true, "")]
    [InlineData(true, false, "<label i:nil='true'/><label>next</label>")]
    public void FlatList(bool specified, bool empty, string content)
    {
        var labels = new Labels { ValuesSpecified = specified, Values = empty ? [] : [null, "next"] };
        Check(labels, $"<Labels xmlns:i='{XmlSchemaInstance}'>{content}</Labels>", copy =>
        {
            Assert.Equal(specified && !empty, copy.ValuesSpecified);
            Assert.Equal(specified ? labels.Values : [], copy.Values);
        });
    }

    /// <summary>Inherited flags gate a base enum attribute and a derived scalar element.</summary>
    [Theory]
    [InlineData(false, "<Versioned/>")]
    [InlineData(true, "<Versioned Status='done'><Revision>3</Revision></Versioned>")]
    public void InheritedFlags(bool specified, string xml) =>
        Check(new Versioned { Status = State.Done, StatusSpecified = specified, Revision = 3, RevisionSpecified = specified }, xml, copy =>
        {
            Assert.Equal(specified, copy.StatusSpecified);
            Assert.Equal(specified, copy.RevisionSpecified);
            Assert.Equal(specified ? State.Done : State.New, copy.Status);
            Assert.Equal(specified ? 3 : 0, copy.Revision);
        });

    /// <summary>Named choices use the owning member's flag for every subtype.</summary>
    [Theory]
    [InlineData(false, "<Choice/>")]
    [InlineData(true, "<Choice><version><Revision>2</Revision></version></Choice>")]
    public void ChoiceUsesOneFlag(bool specified, string xml)
    {
        var item = new Versioned { Revision = 2, RevisionSpecified = true };
        Check(new Choice { Item = item, ItemSpecified = specified }, xml, copy =>
        {
            Assert.Equal(specified, copy.ItemSpecified);
            if (specified)
            {
                Assert.True(Assert.IsType<Versioned>(copy.Item).RevisionSpecified);
            }
            else
            {
                Assert.Null(copy.Item);
            }
        });
    }

    /// <summary>Absence never resets a flag initialized by the model.</summary>
    [Fact]
    public void MissingElementKeepsInitializer() =>
        Check(new Initialized { ValueSpecified = false }, "<Initialized/>", copy =>
        {
            Assert.True(copy.ValueSpecified);
            Assert.Equal(42, copy.Value);
        });

    /// <summary>Read-only companions gate output before evaluating a getter and never block input.</summary>
    [Fact]
    public void ReadOnlyCompanions()
    {
        Check(new Computed(), "<Computed/>", copy => Assert.False(copy.ValueSpecified));
        Check(new Computed { Stored = 4 }, "<Computed><Value>4</Value></Computed>", copy => Assert.Equal(4, copy.Stored));
    }

    /// <summary>Only public fields and properties participate in the convention.</summary>
    [Fact]
    public void PrivateNamesakeIsIgnored() =>
        Check(new PrivateFlag { Value = 7 }, "<PrivateFlag><Value>7</Value></PrivateFlag>", copy => Assert.Equal(7, copy.Value));

    /// <summary>The companion itself remains an ordinary member unless ignored.</summary>
    [Theory]
    [InlineData(false, "<Visible><ValueSpecified>false</ValueSpecified></Visible>")]
    [InlineData(true, "<Visible><Value>2</Value><ValueSpecified>true</ValueSpecified></Visible>")]
    public void VisibleFlagIsMapped(bool specified, string xml) =>
        Check(new Visible { Value = 2, ValueSpecified = specified }, xml, copy =>
        {
            Assert.Equal(specified, copy.ValueSpecified);
            Assert.Equal(specified ? 2 : 0, copy.Value);
        });

    /// <summary>Explicit flag input and implicit presence are applied in document order.</summary>
    [Theory]
    [InlineData("<Value>7</Value><ValueSpecified>false</ValueSpecified>", false)]
    [InlineData("<ValueSpecified>false</ValueSpecified><Value>7</Value>", true)]
    public void VisibleFlagFollowsDocumentOrder(string content, bool expected) =>
        CheckRead<Visible>($"<Visible>{content}</Visible>", copy => Assert.Equal(expected, copy.ValueSpecified));

    /// <summary>Text can be suppressed but has no named child to set its flag on input.</summary>
    [Theory]
    [InlineData(false, "<Caption/>", "initial")]
    [InlineData(true, "<Caption>abc</Caption>", "abc")]
    public void TextFlagControlsOutputOnly(bool specified, string xml, string expected) =>
        Check(new Caption { Value = "abc", ValueSpecified = specified }, xml, copy =>
        {
            Assert.Equal(expected, copy.Value);
            Assert.False(copy.ValueSpecified);
        });

    /// <summary>Missing text leaves the initializer intact, while even an empty CDATA section is text.</summary>
    [Theory]
    [InlineData("", "initial")]
    [InlineData("<!--empty-->", "initial")]
    [InlineData("  ", "initial")]
    [InlineData("<![CDATA[]]>", "")]
    [InlineData("<![CDATA[abc]]>", "abc")]
    public void TextNodePresence(string content, string expected) =>
        CheckRead<Caption>($"<Caption>{content}</Caption>", copy =>
        {
            Assert.Equal(expected, copy.Value);
            Assert.False(copy.ValueSpecified);
        });

    /// <summary>The reference rejects a companion of the wrong type during mapping.</summary>
    [Fact]
    public void NonBooleanFlagIsInvalid() =>
        Assert.Throws<InvalidOperationException>(() => new XmlSerializer(typeof(Invalid)));

    /// <summary>Registered dynamic calls share the generated presence rules in both directions.</summary>
    [Fact]
    public void RegisteredDynamicCallsHonorFlags()
    {
        using var buffer = new MemoryStream();
        FastDynamicXmlSerializer.Serialize(buffer, new OptionalOrder { FirstOrder = "hidden" });
        Assert.False(Read<OptionalOrder>(Encoding.UTF8.GetString(buffer.ToArray())).FirstOrderSpecified);
        buffer.SetLength(0);
        new XmlSerializer(typeof(OptionalOrder)).Serialize(buffer, new OptionalOrder { FirstOrder = "", FirstOrderSpecified = true });
        buffer.Position = 0;
        Assert.True(FastDynamicXmlSerializer.Deserialize<OptionalOrder>(buffer).FirstOrderSpecified);
    }

    /// <summary>Checks both writers independently since deserialization can change a companion's value.</summary>
    private static void Check<T>(T value, string xml, Action<T> inspect)
    {
        inspect(MappingFixture.Verify(value, xml));
        using var buffer = new MemoryStream();
        new XmlSerializer(typeof(T)).Serialize(buffer, value);
        buffer.Position = 0;
        inspect(FastStaticXmlSerializer.Deserialize<T>(buffer));
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, value, new FastXmlSerializerOptions { PrettyPrint = false, WriteXmlDeclaration = false });
        buffer.Position = 0;
        AssertElement(XElement.Parse(xml), XElement.Load(buffer));
        inspect(Read<T>(Encoding.UTF8.GetString(buffer.ToArray())));
    }

    /// <summary>Exercises inputs that cannot be reproduced by serializing the resulting object.</summary>
    private static void CheckRead<T>(string xml, Action<T> inspect)
    {
        inspect(Read<T>(xml));
        inspect(GeneratedMappingFixture.Decode<T>(xml));
    }
}
