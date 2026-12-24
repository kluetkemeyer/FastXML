global using BinaryFixture = FastXml.Tests.Serialization.GeneratedMappingFixture;
global using BinaryReference = FastXml.Tests.Mapping.MappingFixture;
global using BinarySerializer = FastXml.FastStaticXmlSerializer;

[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.BinaryTextTests.AttributePayload))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.BinaryTextTests.BinaryText))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.BinaryTextTests.BinaryElement))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.BinaryTextTests.TextValue))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.BinaryTextTests.FormattedValue))]
