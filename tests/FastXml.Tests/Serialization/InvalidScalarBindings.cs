global using ScalarFixture = FastXml.Tests.Serialization.GeneratedMappingFixture;
global using ScalarMapping = FastXml.Tests.Mapping.MappingFixture;
global using ScalarModels = FastXml.Tests.Mapping.ScalarMappingTests;
global using ScalarSerializer = FastXml.FastStaticXmlSerializer;

[assembly: FastXml.FastXmlSerializable(typeof(ScalarModels.Scalar<byte>))]
[assembly: FastXml.FastXmlSerializable(typeof(ScalarModels.Scalar<string>))]
[assembly: FastXml.FastXmlSerializable(typeof(FastXml.Fixtures.InvalidScalarTests.Offsets))]
