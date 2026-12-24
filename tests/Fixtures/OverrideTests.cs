using System.Xml.Linq;
using System.Xml.Serialization;
using Xunit;

namespace FastXml.Fixtures;

/// <summary>Compares virtual member dispatch with the framework serializer.</summary>
public sealed class OverrideTests
{
    /// <summary>Both the attribute and the ordinary element retain one slot.</summary>
    [Fact]
    public void RepeatedAttributeUsesDerivedSetter()
    {
        var copy = GraphFixture.CrossRead(new Derived { Code = "A", Id = 7 },
            """<Derived code="A"><Id>7</Id></Derived>""");
        Assert.Equal("A", copy.Code);
        Assert.Equal(1, copy.Assignments);
        Assert.Equal(7, copy.Id);
    }

    /// <summary>Nested text and its companion attribute survive both cross-reads.</summary>
    [Fact]
    public void RepeatedTextUsesDerivedSetter()
    {
        const string expected = """<Envelope><Item lang="en">A&amp;B</Item></Envelope>""";
        // .NET 10.0.13 rejects repeated XmlText during reflection. Use the same wire contract
        // without the override for the framework side of the cross-read.
        var reference = new XmlSerializer(typeof(ReferenceEnvelope));
        using var buffer = new MemoryStream();
        GraphSerializer.Serialize(buffer, new Envelope { Item = new Label { Language = "en", Value = "A&B" } });
        buffer.Position = 0;
        var actual = XElement.Load(buffer);
        Assert.True(XNode.DeepEquals(XElement.Parse(expected), actual));
        using var reader = actual.CreateReader();
        var model = Assert.IsType<ReferenceEnvelope>(reference.Deserialize(reader));
        Assert.Equal("en", model.Item.Language);
        Assert.Equal("A&B", model.Item.Value);
        buffer.SetLength(0);
        reference.Serialize(buffer, model);
        buffer.Position = 0;
        var copy = GraphSerializer.Deserialize<Envelope>(buffer);
        Assert.Equal("en", copy.Item.Language);
        Assert.Equal("A&B", copy.Item.Value);
        Assert.Equal(1, copy.Item.Assignments);
    }

    /// <summary>Declares an attribute and an ordinary element.</summary>
    public class Base
    {
        /// <summary>Gets or sets the attribute value.</summary>
        [XmlAttribute("code")]
        public virtual string? Code { get; set; }

        /// <summary>Gets or sets the element value.</summary>
        public virtual int Id { get; set; }
    }

    /// <summary>Repeats the attribute and overrides the ordinary property.</summary>
    public sealed class Derived : Base
    {
        /// <summary>Gets the number of derived setter calls.</summary>
        [XmlIgnore]
        public int Assignments { get; private set; }

        /// <summary>Gets or sets the code through the derived setter.</summary>
        [XmlAttribute("code")]
        public override string? Code
        {
            get => base.Code;
            set
            {
                Assignments++;
                base.Code = value;
            }
        }

        /// <summary>Gets or sets the overridden element.</summary>
        public override int Id { get; set; }
    }

    /// <summary>Provides the same XML shape for framework versions with the XmlText regression.</summary>
    [XmlRoot("Envelope")]
    public sealed class ReferenceEnvelope
    {
        /// <summary>Gets or sets the nested reference value.</summary>
        public Content Item { get; set; } = new();
    }

    /// <summary>Declares a virtual text slot.</summary>
    public class Content
    {
        /// <summary>Gets or sets the language.</summary>
        [XmlAttribute("lang")]
        public string? Language { get; set; }

        /// <summary>Gets or sets the text.</summary>
        [XmlText]
        public virtual string? Value { get; set; }
    }

    /// <summary>Combines inherited text with a language attribute.</summary>
    public sealed class Label : Content
    {
        /// <summary>Gets the number of derived setter calls.</summary>
        [XmlIgnore]
        public int Assignments { get; private set; }

        /// <summary>Gets or sets the text through the derived setter.</summary>
        [XmlText]
        public override string? Value
        {
            get => base.Value;
            set
            {
                Assignments++;
                base.Value = value;
            }
        }
    }

    /// <summary>Contains a derived text model.</summary>
    public sealed class Envelope
    {
        /// <summary>Gets or sets the nested label.</summary>
        public Label Item { get; set; } = new();
    }
}
