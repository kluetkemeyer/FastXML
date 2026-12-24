# FastXML for .NET 10

Install **FastXml.Static** for compile-time generation with the .NET 10 SDK.
The C# generator is included. Mark each document root in the project that builds the serializer.

```csharp
using FastXml;

[assembly: FastXmlSerializable(typeof(Book))]

using var stream = new MemoryStream();
FastStaticXmlSerializer.Serialize(stream, new Book { Id = 42 });
stream.Position = 0;
Book copy = FastStaticXmlSerializer.Deserialize<Book>(stream);

public sealed class Book
{
    public int Id { get; set; }
}
```

For JIT applications install **FastXml.Dynamic**, remove the assembly marker and use
`FastDynamicXmlSerializer` instead. Dynamic generation requires preserved metadata and dynamic code.
Choose the static package for trimming and Native AOT.

**FastXml.Core** supplies the shared contracts and registry automatically.
Install **FastXml.Writer** alone for low-level UTF-8 output.

See the [mapping contract](https://github.com/kluetkemeyer/FastXML/blob/main/docs/mapping-contract.md)
for supported attributes, input limits and behavior. MIT licensed.
