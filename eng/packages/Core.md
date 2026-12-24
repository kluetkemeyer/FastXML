# FastXml.Core

Shared .NET 10 runtime for FastXML. Both serializers depend on this package for registration,
stream handling and generated-code contracts. It includes FastXml.Static.dll and depends on FastXml.Writer.

Install **FastXml.Static** directly in each project that needs the source generator or
**FastXml.Dynamic** for JIT generation. Core alone does not generate serializers.

See the [serializer examples](https://github.com/kluetkemeyer/FastXML#static-serialization).
