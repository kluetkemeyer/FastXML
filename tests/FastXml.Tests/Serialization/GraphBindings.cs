global using GraphFixture = FastXml.Tests.Serialization.GeneratedMappingFixture;
global using GraphSerializer = FastXml.FastStaticXmlSerializer;

[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.OverrideTests.Derived))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.OverrideTests.Envelope))]

[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.RecursiveGraphTests.Node))]
