using System.Text;
using System.Xml.Linq;
using System.Xml.Serialization;
using FastXml.Dynamic.Tests.Mapping;
using static FastXml.Dynamic.Tests.Mapping.MappingFixture;

namespace FastXml.Dynamic.Tests.Serialization;

/// <summary>Checks runtime-generated models against independent XML and the framework serializer.</summary>
internal static class RuntimeMappingFixture
{
    private static readonly FastXmlSerializerOptions _compact = new() { PrettyPrint = false, WriteXmlDeclaration = false };

    /// <summary>Verifies runtime-generated output with the .NET reader and consumes independent golden XML.</summary>
    internal static T CrossRead<T>(T model, string expected, string? afterRead = null)
    {
        using var buffer = new MemoryStream();
        FastDynamicXmlSerializer.Serialize(buffer, model, _compact);
        string actual = Encoding.UTF8.GetString(buffer.ToArray());
        var golden = XElement.Parse(expected);
        MappingFixture.AssertElement(golden, XElement.Parse(actual));
        var copy = MappingFixture.Read<T>(actual);
        var roundTrip = afterRead is null ? golden : XElement.Parse(afterRead);
        buffer.SetLength(0);
        new XmlSerializer(typeof(T)).Serialize(buffer, copy);
        MappingFixture.AssertElement(roundTrip, XElement.Parse(Encoding.UTF8.GetString(buffer.ToArray())));
        buffer.Position = 0;
        var fromReference = FastDynamicXmlSerializer.Deserialize<T>(buffer);
        buffer.SetLength(0);
        FastDynamicXmlSerializer.Serialize(buffer, fromReference, _compact);
        MappingFixture.AssertElement(roundTrip, XElement.Parse(Encoding.UTF8.GetString(buffer.ToArray())));
        return Decode<T>(expected);
    }

    /// <summary>Exercises the runtime-generated reader with one byte per read.</summary>
    internal static T Decode<T>(string xml)
    {
        using var stream = new ShortReadStream(Encoding.UTF8.GetBytes(xml));
        return FastDynamicXmlSerializer.Deserialize<T>(stream);
    }
}
