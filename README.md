# FastXML

FastXML provides a UTF-8 XML writer for .NET. The planned serializer design separates a Native AOT path with build-time registration from an optional runtime generator.

**Project status** — [FastXmlWriter](src/FastXml.Writer/FastXmlWriter.cs) accepts strings and UTF-8 spans, escapes XML content and offers optional structural validation through [SafeWrite](src/FastXml.Writer/FastXmlWriterOptions.cs). See the [contract tests](tests/FastXml.Tests/Writer) and [benchmarks](benchmarks/FastXml.Benchmarks/WriterBenchmarks.cs). Serializers and package publication are still planned.

## Choosing a writer

For applications that already have UTF-8 data, FastXmlWriter can reduce both write time and managed allocations. Generating the compact 50 MB book catalog without a declaration took 60.09 ms with name validation and 44.53 ms with prevalidated names, compared with 71.85 ms for `System.Xml.XmlWriter` using typed IDs. For string inputs the framework writer was faster than the default FastXml string path in this case. See the [runtime charts](docs/writer-comparison.md) and [synthetic benchmarks](docs/writer-benchmarks.md).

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

## Planned components

| Component | Responsibility |
| --- | --- |
| FastXml.Writer | Write UTF-8 to a stream with explicit end tags and optional SafeWrite checks |
| FastXml.RuntimeGenerator | Generate type-specific readers and writers at runtime |
| FastXml.Static + FastXml.SourceGenerator | Generate and register serializers during compilation for Native AOT |
| FastXml.Dynamic | Prefer registered serializers and cache generated fallbacks safely across threads |

See the [design](docs/design.md), [work plan](docs/roadmap.md) and [test and measurement plan](docs/quality.md). For changes read [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md). Licensed under [MIT](LICENSE).
