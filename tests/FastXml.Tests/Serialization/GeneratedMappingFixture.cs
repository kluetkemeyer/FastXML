using System.Text;
using System.Xml.Linq;
using System.Xml.Serialization;
using FastXml.Tests.Mapping;
using static FastXml.Tests.Mapping.MappingFixture;

namespace FastXml.Tests.Serialization;

/// <summary>Checks generated models against independent XML and the framework serializer.</summary>
internal static class GeneratedMappingFixture
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Verifies generated output with the .NET reader and consumes independent golden XML.</summary>
    internal static T CrossRead<T>(T model, string expected)
    {
        using var buffer = new MemoryStream();
        FastStaticXmlSerializer.Serialize(buffer, model, _compact);
        string actual = Encoding.UTF8.GetString(buffer.ToArray());
        var golden = XElement.Parse(expected);
        MappingFixture.AssertElement(golden, XElement.Parse(actual));
        var copy = MappingFixture.Read<T>(actual);
        buffer.SetLength(0);
        new XmlSerializer(typeof(T)).Serialize(buffer, copy);
        MappingFixture.AssertElement(golden, XElement.Parse(Encoding.UTF8.GetString(buffer.ToArray())));
        buffer.Position = 0;
        var fromReference = FastStaticXmlSerializer.Deserialize<T>(buffer);
        buffer.SetLength(0);
        FastStaticXmlSerializer.Serialize(buffer, fromReference, _compact);
        MappingFixture.AssertElement(golden, XElement.Parse(Encoding.UTF8.GetString(buffer.ToArray())));
        return Decode<T>(expected);
    }

    /// <summary>Exercises the generated reader with one byte per read.</summary>
    internal static T Decode<T>(string xml)
    {
        using var stream = new ShortReadStream(Encoding.UTF8.GetBytes(xml));
        return FastStaticXmlSerializer.Deserialize<T>(stream);
    }
}
