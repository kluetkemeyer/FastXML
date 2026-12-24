# FastXML

FastXML provides a UTF-8 XML writer and two serializer entry points for .NET. Applications can register models at build time for Native AOT or use runtime generation on a JIT runtime.

**Project status** — [FastXmlWriter](src/FastXml.Writer/FastXmlWriter.cs) accepts strings and UTF-8 spans, escapes XML content and offers optional structural validation through [SafeWrite](src/FastXml.Writer/FastXmlWriterOptions.cs). [Both serializers](docs/design.md#serialization) support public classes and mutable structs, nested models, arrays, lists, explicit subtypes, namespaces and ordered elements. The [local NuGet preview](docs/quality.md#nuget-packages) is available for testing. Publication is pending.

## Static serialization

Install the single `FastXml.Static` package from the local feed. It includes the source generator. With project references, add FastXml.SourceGenerator as an analyzer as shown in the [Native AOT project](tests/FastXml.AotSmoke/FastXml.AotSmoke.csproj). Mark each supported root once in the consuming assembly. The [Book fixture](tests/Fixtures/Book.cs) uses a named root, an attribute, elements and an ignored property. The [BookShelf fixture](tests/Fixtures/BookShelf.cs) adds a nested book, a wrapped list and repeated section numbers. Only document roots need a marker. The [native catalog](tests/FastXml.AotSmoke/Catalog.cs) demonstrates an abstract root with XmlInclude and a mixed collection with XmlArrayItem. The [position fixture](tests/FastXml.AotSmoke/Position.cs) combines a struct root, qualified attributes and ordered elements.

```csharp
using FastXml;

[assembly: FastXmlSerializable(typeof(Book))]

using var stream = new MemoryStream();
FastStaticXmlSerializer.Serialize(stream, new Book { Id = 42, Title = "A & B" });
stream.Position = 0;
Book copy = FastStaticXmlSerializer.Deserialize<Book>(stream);
```

## Dynamic serialization

Reference FastXml.Dynamic to use a model such as the [unregistered Book](tests/FastXml.Dynamic.Tests/Fixtures/Book.cs) without an assembly marker. Both operations check the declared root type for a static registration first. On a miss, the first call builds and caches a reader and writer together. The caller retains stream ownership.

```csharp
using FastXml;

using var stream = new MemoryStream();
FastDynamicXmlSerializer.Serialize(stream, new Book { Id = 42, Title = "A & B" });
stream.Position = 0;
Book copy = FastDynamicXmlSerializer.Deserialize<Book>(stream);
```

Runtime generation requires dynamic code and preserved model metadata. Use the static path for trimmed and Native AOT applications. See [runtime generation and caching](docs/design.md#runtime-generation-and-caching) for failure and lifetime rules.

The [performance report](docs/performance.md) compares static generation, runtime generation, registered dispatch and .NET XmlSerializer. It also measures first use and self-contained JIT versus Native AOT deployment.

## Choosing a writer

For applications that already have UTF-8 data, FastXmlWriter can reduce both write time and managed allocations. Generating the compact 50 MB book catalog without a declaration took 63.38 ms with name validation and 42.99 ms with prevalidated names, compared with 71.85 ms for `System.Xml.XmlWriter` using typed IDs. For string inputs the framework writer was faster than the default FastXml string path in this case. See the [runtime charts](docs/writer-comparison.md) and [synthetic benchmarks](docs/writer-benchmarks.md).

`ValidateNames` defaults to true. Only set it to false when every element and attribute name is already verified, for example during serializer generation. `SafeWrite` independently checks document structure. See the [writer contract](docs/design.md#utf-8-writer).

The [offline Samplelib comparison](docs/samplelib-benchmarks.md) covers 22 XML documents up to 30 MB, including namespaces, mixed content and deep nesting. All inputs are in the repository.

The [50 MB book catalog benchmark](docs/book-catalog-benchmarks.md) generates each book in a loop and measures the cost of formatting sequential integer IDs with both writers.

## Start here

Use Git with SHA-256 repository support, PowerShell 7.2+ and the exact .NET SDK in [global.json](global.json). Run these commands from the repository root after reviewing the scripts.

```powershell
pwsh -NoProfile -File ./eng/setup.ps1
pwsh -NoProfile -File ./eng/verify.ps1
```

Setup installs a checksum-verified Gitleaks binary under the ignored `.tools/` directory, enables hooks in this clone and scans history. Configure a [GitHub no-reply address](https://github.com/settings/emails) before making a commit. Verification restores locked packages from nuget.org, builds [FastXml.slnx](FastXml.slnx) in Release, checks formatting and runs the tests.

## Components

| Component | Responsibility |
| --- | --- |
| FastXml.Writer | Write UTF-8 to a stream with explicit end tags and optional SafeWrite checks |
| FastXml.RuntimeGenerator | Generate type-specific readers and writers at runtime |
| FastXml.Static + FastXml.SourceGenerator | Generate and register serializers during compilation for Native AOT |
| FastXml.Dynamic | Prefer registered serializers and cache generated fallbacks safely across threads |

See the [design](docs/design.md), [work plan](docs/roadmap.md) and [test and measurement plan](docs/quality.md). For changes read [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md). Licensed under [MIT](LICENSE).
