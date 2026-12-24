# FastXml.Writer

Write XML directly to a stream as UTF-8 on .NET 10. The writer escapes text and attributes.
Enable SafeWrite for structural checks.

```csharp
using FastXml;

using var stream = new MemoryStream();
using var writer = new FastXmlWriter(stream, new FastXmlWriterOptions { SafeWrite = true });
writer.WriteStartElement("book");
writer.WriteAttribute("id", "42");
writer.WriteElement("title", "A & B");
writer.WriteEndElement("book");
writer.Complete();
```

Keep the stream open while writing. Avoid copying this mutable ref struct.
See the [writer design](https://github.com/kluetkemeyer/FastXML/blob/main/docs/design.md#utf-8-writer).
