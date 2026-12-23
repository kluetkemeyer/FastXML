using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using Xunit;

namespace FastXml.Dynamic.Tests.Mapping;

/// <summary>Checks each direction against an independent, compact XML example.</summary>
internal static class MappingFixture
{
    internal const string XmlSchemaInstance = "http://www.w3.org/2001/XMLSchema-instance";
    private static readonly XName _typeName = XNamespace.Get(XmlSchemaInstance) + "type";

    /// <summary>Checks the emitted tree and returns the model read from the hand-written input.</summary>
    internal static T Verify<T>(T value, string xml)
    {
        using var output = new MemoryStream();
        using (var writer = XmlWriter.Create(output))
        {
            new XmlSerializer(typeof(T)).Serialize(writer, value);
        }
        output.Position = 0;
        var expected = XElement.Parse(xml, LoadOptions.PreserveWhitespace);
        var actual = XElement.Load(output, LoadOptions.PreserveWhitespace);
        AssertElement(expected, actual);
        return Read<T>(xml);
    }

    /// <summary>Reads an independent fixture without seeking or assuming full buffer reads.</summary>
    internal static T Read<T>(string xml, XmlDeserializationEvents events = default)
    {
        using var input = new ShortReadStream(Encoding.UTF8.GetBytes(xml));
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 65536,
        });
        var result = new XmlSerializer(typeof(T)).Deserialize(reader, events);
        Assert.True(input.CanRead);
        return (T)result!;
    }

    /// <summary>Compares expanded names, unordered attributes, ordered children and exact leaf text.</summary>
    internal static void AssertElement(XElement expected, XElement actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        var attributes = expected.Attributes().Where(a => !a.IsNamespaceDeclaration).ToArray();
        Assert.Equal(attributes.Length, actual.Attributes().Count(a => !a.IsNamespaceDeclaration));
        foreach (var attribute in attributes)
        {
            var value = actual.Attribute(attribute.Name);
            Assert.NotNull(value);
            if (attribute.Name == _typeName)
            {
                Assert.Equal(ResolveType(expected, attribute.Value), ResolveType(actual, value.Value));
            }
            else
            {
                Assert.Equal(attribute.Value, value.Value);
            }
        }

        Assert.Equal(expected.Elements().Select(e => e.Name), actual.Elements().Select(e => e.Name));
        if (!expected.HasElements)
        {
            Assert.Equal(expected.Value, actual.Value);
            return;
        }

        Assert.Empty(actual.Nodes().OfType<XText>());
        foreach (var (child, emitted) in expected.Elements().Zip(actual.Elements()))
        {
            AssertElement(child, emitted);
        }
    }

    /// <summary>Resolves the QName in xsi:type using its own document's namespace bindings.</summary>
    private static XName ResolveType(XElement element, string name)
    {
        var parts = name.Split(':');
        if (parts.Length == 1)
        {
            return element.GetDefaultNamespace() + name;
        }

        Assert.Equal(2, parts.Length);
        var ns = element.GetNamespaceOfPrefix(parts[0]);
        Assert.NotNull(ns);
        return ns + parts[1];
    }

    /// <summary>Exposes a forward-only view of the synthetic UTF-8 input.</summary>
    internal sealed class ShortReadStream : MemoryStream
    {
        /// <summary>Wraps the supplied bytes as read-only data.</summary>
        internal ShortReadStream(byte[] bytes) : base(bytes, writable: false)
        {
        }

        /// <inheritdoc />
        public override bool CanSeek => false;

        /// <inheritdoc />
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));

        /// <inheritdoc />
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 1)]);
    }
}
