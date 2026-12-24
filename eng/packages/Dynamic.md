# FastXml.Dynamic

Serialize models on .NET 10 JIT runtimes. FastXML checks static registrations before generating
and caching a serializer for the declared root.

```csharp
using FastXml;

using var stream = new MemoryStream();
FastDynamicXmlSerializer.Serialize(stream, new Book { Id = 42 });
stream.Position = 0;
Book copy = FastDynamicXmlSerializer.Deserialize<Book>(stream);

public sealed class Book
{
    public int Id { get; set; }
}
```

Runtime generation requires dynamic code and preserved metadata. Use FastXml.Static for Native AOT.
Check [supported mappings](https://github.com/kluetkemeyer/FastXML/blob/main/docs/mapping-contract.md).
