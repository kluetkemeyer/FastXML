using System.Xml.Serialization;
using Xunit;
using static FastXml.Tests.Mapping.CollectionMappingTests;
using static FastXml.Tests.Mapping.InheritanceMappingTests;
using static FastXml.Tests.Mapping.MappingFixture;
using static FastXml.Tests.Mapping.MemberMappingTests;
using static FastXml.Tests.Mapping.PresenceMappingTests;
using static FastXml.Tests.Serialization.GeneratedCollectionTests;
using static FastXml.Tests.Serialization.GeneratedMappingFixture;
using static FastXml.Tests.Serialization.GeneratedPresenceTests;

[assembly: FastXml.FastXmlSerializable(typeof(Message))]
[assembly: FastXml.FastXmlSerializable(typeof(Tag))]
[assembly: FastXml.FastXmlSerializable(typeof(RequiredRoot))]
[assembly: FastXml.FastXmlSerializable(typeof(FlatValues))]
[assembly: FastXml.FastXmlSerializable(typeof(Entries))]

namespace FastXml.Tests.Serialization;

/// <summary>Exercises missing, empty and nil positions through the generated serializers.</summary>
public sealed class GeneratedPresenceTests
{
    /// <summary>A null root and a document containing a null member have different wire shapes.</summary>
    [Fact]
    public void NullRootRoundTrips()
    {
        Assert.Null(CrossRead<Message?>(null, $"""<Message xmlns:i="{XmlSchemaInstance}" i:nil="true"/>"""));
    }

    /// <summary>A nil abstract root needs no discriminator or concrete instance.</summary>
    [Fact]
    public void NilAbstractRootRequiresNoSubtype()
    {
        Assert.Null(CrossRead<Shape?>(null, $"""<shape xmlns:i="{XmlSchemaInstance}" i:nil="true"/>"""));
    }

    /// <summary>A forbidden null fails before any output is written.</summary>
    [Fact]
    public void RequiredRootRejectsNullOnWrite()
    {
        using var buffer = new MemoryStream();
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize<RequiredRoot?>(buffer, null));
        Assert.Equal(0, buffer.Length);
        Assert.True(buffer.CanWrite);
    }

    /// <summary>Only a non-nil instance is legal for this reference root.</summary>
    [Fact]
    public void RequiredRootRejectsNilOnRead()
    {
        Assert.NotNull(Decode<RequiredRoot>($"<RequiredRoot xmlns:i='{XmlSchemaInstance}' i:nil='false'/>"));
        Assert.Throws<FastXmlSerializationException>(() => Decode<RequiredRoot>($"<RequiredRoot xmlns:i='{XmlSchemaInstance}' i:nil='1'/>"));
    }

    /// <summary>Explicit nil clears the initializer in both serializers.</summary>
    [Fact]
    public void NilTextClearsInitializer()
    {
        var result = CrossRead(new Message { Value = null },
            $"""<Message xmlns:i="{XmlSchemaInstance}"><Value i:nil="true"/></Message>""");
        Assert.Null(result.Value);
    }

    /// <summary>Omission retains the initial text while an empty element clears it to an empty string.</summary>
    [Theory]
    [InlineData("<Message/>", "initial")]
    [InlineData("<Message><Value/></Message>", "")]
    [InlineData("<Message><Value> </Value></Message>", " ")]
    [InlineData("<Message><Value>null</Value></Message>", "null")]
    public void TextPresenceIsSignificant(string xml, string expected) =>
        Assert.Equal(expected, Decode<Message>(xml).Value);

    /// <summary>Both true spellings consume a full end tag using a locally declared prefix.</summary>
    [Theory]
    [InlineData("true")]
    [InlineData("1")]
    public void TrueMarkerClearsText(string marker) =>
        Assert.Null(Decode<Message>($"<Message><Value xmlns:other='{XmlSchemaInstance}' other:nil='{marker}'></Value></Message>").Value);

    /// <summary>A false marker leaves the root, string and numeric values readable.</summary>
    [Theory]
    [InlineData("false")]
    [InlineData("0")]
    public void FalseMarkerKeepsContent(string marker)
    {
        string xml = $"<Message xmlns:i='{XmlSchemaInstance}' i:nil='{marker}'><Value i:nil='{marker}'>x</Value></Message>";
        Assert.Equal("x", Decode<Message>(xml).Value);
        Assert.Equal(0, Decode<Score>($"<Score xmlns:i='{XmlSchemaInstance}'><Value i:nil='{marker}'>0</Value></Score>").Value);
    }

    /// <summary>Only a valid schema-instance marker can clear a value, and nil cannot hide content or duplicates.</summary>
    [Theory]
    [InlineData("<Value nil='true'/>")]
    [InlineData("<Value xmlns:i='urn:other' i:nil='true'/>")]
    [InlineData("<Value i:nil=''/>")]
    [InlineData("<Value i:nil='True'/>")]
    [InlineData("<Value i:nil='2'/>")]
    [InlineData("<Value i:nil='true'>text</Value>")]
    [InlineData("<Value i:nil='true'><![CDATA[text]]></Value>")]
    [InlineData("<Value i:nil='true'><child/></Value>")]
    [InlineData("<Value i:nil='true' extra='x'/>")]
    [InlineData("<Value i:nil='true'/><Value>again</Value>")]
    public void InvalidNilTextFails(string content) =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Message>($"<Message xmlns:i='{XmlSchemaInstance}'>{content}</Message>"));

    /// <summary>Non-nillable reference elements reject explicit nil even when the CLR member allows null.</summary>
    [Fact]
    public void NonNillableReferenceRejectsNil() =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Note>($"<Note xmlns:i='{XmlSchemaInstance}'><Value i:nil='true'/></Note>"));

    /// <summary>A non-nullable integer cannot silently become zero.</summary>
    [Fact]
    public void NonNullableNumberRejectsNil() =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Pair>($"<Pair xmlns:i='{XmlSchemaInstance}'><First i:nil='1'/></Pair>"));

    /// <summary>An empty numeric token is invalid even for a nullable number.</summary>
    [Fact]
    public void EmptyNullableNumberFails() =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Score>("<Score><Value/></Score>"));

    /// <summary>A null attribute disappears while an empty attribute remains present.</summary>
    [Fact]
    public void OptionalAttributeDistinguishesNullAndEmpty()
    {
        Assert.Null(CrossRead(new Tag { Code = null }, "<Tag/>").Code);
        Assert.Equal("", CrossRead(new Tag { Code = "" }, """<Tag Code=""/>""").Code);
    }

    /// <summary>Explicit false preserves the contents of a nillable child object.</summary>
    [Fact]
    public void NonNilObjectKeepsNestedValues()
    {
        var value = new OptionalLine { Item = new Line { Cost = new Amount { Currency = "EUR", Value = 2m } } };
        var result = CrossRead(value, """<OptionalLine><Item><Cost currency="EUR">2</Cost></Item></OptionalLine>""");
        Assert.Equal(2m, result.Item?.Cost?.Value);
        var empty = Decode<OptionalLine>($"<OptionalLine xmlns:i='{XmlSchemaInstance}'><Item i:nil='0'/></OptionalLine>");
        Assert.NotNull(empty.Item);
        Assert.Null(empty.Item.Cost);
    }

    /// <summary>An empty wrapper replaces the initialized array, unlike omission and explicit nil.</summary>
    [Theory]
    [InlineData("<Items/>")]
    [InlineData("<Items i:nil='false'></Items>")]
    public void EmptyWrapperReplacesInitializer(string wrapper)
    {
        var result = Decode<Batch>($"<Batch xmlns:i='{XmlSchemaInstance}'>{wrapper}</Batch>");
        Assert.Empty(Assert.IsType<int[]>(result.Items));
    }

    /// <summary>Nil consumes the wrapper's only allowed position and forbids item content.</summary>
    [Theory]
    [InlineData("<Items i:nil='true'><int>1</int></Items>")]
    [InlineData("<Items i:nil='1'/><Items/>")]
    [InlineData("<Items><int i:nil='true'/></Items>")]
    public void InvalidNilInArrayFails(string wrapper) =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Batch>($"<Batch xmlns:i='{XmlSchemaInstance}'>{wrapper}</Batch>"));

    /// <summary>Default wrappers allow omission but reject a nil marker.</summary>
    [Fact]
    public void NonNillableWrapperRejectsNil() =>
        Assert.Throws<FastXmlSerializationException>(() => Decode<Numbers>($"<Numbers xmlns:i='{XmlSchemaInstance}'><Values i:nil='true'/></Numbers>"));

    /// <summary>Flat sequences have no wrapper to distinguish a null collection from an empty collection.</summary>
    [Fact]
    public void MissingFlatSequenceHasNoItems()
    {
        Assert.Null(CrossRead(new FlatValues { Items = null }, "<FlatValues/>").Items);
        Assert.Null(CrossRead(new FlatValues { Items = [] }, "<FlatValues/>").Items);
    }

    /// <summary>Namespaced flat items retain nulls at both ends and an empty string in the middle.</summary>
    [Fact]
    public void FlatNilItemsKeepNamespaceAndPosition()
    {
        var result = CrossRead(new FlatValues { Items = [null, "", "a", null] },
            $"""<FlatValues xmlns:i="{XmlSchemaInstance}" xmlns:v="urn:values"><v:item i:nil="true"/><v:item/><v:item>a</v:item><v:item i:nil="true"/></FlatValues>""");
        Assert.NotNull(result.Items);
        Assert.Collection(result.Items, Assert.Null, item => Assert.Equal("", item), item => Assert.Equal("a", item), Assert.Null);
    }

    /// <summary>A null flat item cannot be silently dropped when the item name forbids nil.</summary>
    [Fact]
    public void NonNillableFlatItemsRejectNull()
    {
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, new Tags { Values = [null!] }));
        Assert.Throws<FastXmlSerializationException>(() => Decode<Tags>($"<Tags xmlns:i='{XmlSchemaInstance}'><tag i:nil='true'/></Tags>"));
    }

    /// <summary>The wrapper's nil policy is independent of the default nil policy of reference items.</summary>
    [Fact]
    public void QualifiedWrapperCanBeNil()
    {
        var result = CrossRead(new Entries { Items = null },
            $"""<Entries xmlns:i="{XmlSchemaInstance}"><items xmlns="urn:entries" i:nil="true"/></Entries>""");
        Assert.Null(result.Items);
    }

    /// <summary>A nil object, an empty object and a populated object occupy distinct slots.</summary>
    [Fact]
    public void WrappedObjectItemsKeepTheirPositions()
    {
        var value = new Entries { Items = [null, new Line(), new Line { Cost = new Amount { Value = 3m } }] };
        var result = CrossRead(value, $"""
            <Entries xmlns:i="{XmlSchemaInstance}">
              <items xmlns="urn:entries">
                <entry i:nil="true"/><entry/><entry><Cost>3</Cost></entry>
              </items>
            </Entries>
            """);
        Assert.NotNull(result.Items);
        Assert.Collection(result.Items, Assert.Null, item => Assert.Null(Assert.IsType<Line>(item).Cost),
            item => Assert.Equal(3m, item?.Cost?.Value));
    }

    /// <summary>A wrapped list uses the item's namespace and XML nil policy regardless of CLR annotations.</summary>
    [Fact]
    public void ListPreservesNilBetweenQualifiedItems()
    {
        var order = new Order { Id = 1, Lines = [new Line(), null!, new Line()] };
        var result = CrossRead(order, $"""
            <order xmlns="urn:orders" xmlns:l="urn:lines" xmlns:i="{XmlSchemaInstance}" id="1">
              <lines><l:line/><l:line i:nil="true"/><l:line/></lines>
            </order>
            """);
        Assert.Collection(result.Lines, Assert.NotNull, Assert.Null, Assert.NotNull);
    }

    /// <summary>A nil item with a separate closing tag leaves the reader on the following item.</summary>
    [Fact]
    public void ExplicitNilEndTagPreservesFollowingItem()
    {
        var slots = Decode<Slots>($"<Slots xmlns:i='{XmlSchemaInstance}'><Values><slot i:nil='1'></slot><slot>x</slot></Values></Slots>");
        Assert.Collection(slots.Values, Assert.Null, value => Assert.Equal("x", value));
    }

    /// <summary>Null cannot identify one of multiple polymorphic item names.</summary>
    [Fact]
    public void NullCannotSelectAnItemType() =>
        Assert.Throws<FastXmlSerializationException>(() => FastStaticXmlSerializer.Serialize(Stream.Null, new Gallery { Items = [null!] }));

    /// <summary>A reference root that requires an instance.</summary>
    [XmlRoot(IsNullable = false)]
    public sealed class RequiredRoot;

    /// <summary>Optional flat items with a namespace distinct from the root.</summary>
    public sealed class FlatValues
    {
        /// <summary>Gets or sets the repeated values.</summary>
        [XmlElement("item", Namespace = "urn:values", IsNullable = true)]
        public string?[]? Items { get; set; }
    }

    /// <summary>A nillable wrapper with individually nillable object items.</summary>
    public sealed class Entries
    {
        /// <summary>Gets or sets the wrapped entries.</summary>
        [XmlArray("items", Namespace = "urn:entries", IsNullable = true)]
        [XmlArrayItem("entry")]
        public Line?[]? Items { get; set; }
    }
}
