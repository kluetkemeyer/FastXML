# FastXmlWriter and System.Xml.XmlWriter on .NET 10

For frequent small UTF-8 documents, consider **FastXmlWriter** when you can supply a scratch buffer and control the XML structure. In this run the compact scalar took 62 ns with pre-encoded input and 81 ns with strings, compared with 343 ns for `System.Xml.XmlWriter`. Both unchecked FastXml paths measured 0 B of managed allocation per document.

For the **256-item catalog**, the framework writer had the lowest mean time in both formats. If throughput on large documents matters most, start with `System.Xml.XmlWriter` and measure your own payload. The large catalog also adds nesting, so these results cannot establish an item count at which the faster writer changes.

See the [offline Samplelib results](samplelib-benchmarks.md) for additional XML structures and files up to 30 MB, or the [50 MB book catalog](book-catalog-benchmarks.md) for direct generation with sequential IDs.

## Time per document

Mean elapsed time in nanoseconds, including construction and disposal. Lower is faster. Each row represents the same output bytes across all four methods.

| Document | Layout | .NET XmlWriter | FastXml strings | FastXml UTF-8 | SafeWrite UTF-8 |
| --- | --- | ---: | ---: | ---: | ---: |
| Scalar | Compact | 342.72 | 81.21 | 61.70 | 96.04 |
| Scalar | Indented | 396.54 | 80.93 | 67.02 | 103.03 |
| 8 items | Compact | 1298.75 | 1201.68 | 948.20 | 1075.30 |
| 8 items | Indented | 1617.44 | 1264.99 | 1088.99 | 1207.42 |
| 256 items | Compact | 45731.78 | 71151.25 | 54557.47 | 84158.41 |
| 256 items | Indented | 60288.60 | 77934.17 | 62918.46 | 72522.98 |

## Managed allocations per document

Values in bytes exclude the preallocated destination. The FastXml paths use 4096 bytes of stack space for scratch storage. The constructors that provide their own buffer allocate a 4096-byte array and were outside this comparison.

| Document | Layout | .NET XmlWriter | FastXml strings | FastXml UTF-8 | SafeWrite UTF-8 |
| --- | --- | ---: | ---: | ---: | ---: |
| Scalar | Compact | 7328 | 0 | 0 | 392 |
| Scalar | Indented | 7384 | 0 | 0 | 392 |
| Both catalogs | Compact | 7328 | 0 | 0 | 472 |
| Both catalogs | Indented | 7384 | 0 | 0 | 472 |

**When to enable SafeWrite.** Use it when the writer should reject mismatched end tags, multiple roots and duplicate attribute names. For the compact eight-item catalog, those checks took the mean from 948 ns to 1075 ns and added 472 B. Both FastXml modes escape text and validate XML characters. Unchecked callers must ensure correct nesting and root count. Both modes require explicit closing names and caller-managed namespace bindings. See the [writer contract](design.md#utf-8-writer) for details.

## What the benchmark measures

The [benchmark source](../benchmarks/FastXml.Benchmarks/WriterBenchmarks.cs) compares four synchronous writer methods. `DotNet` uses `System.Xml.XmlWriter.Create` with reusable settings and framework validation. `FastStrings` uses strings. `FastUtf8` and `SafeUtf8` use UTF-8 literals, so their times exclude converting application strings into bytes. Only `SafeUtf8` enables FastXml structural checks. This comparison covers XML output only. Object serialization and deserialization remain unmeasured.

- **Scalar** writes `<message>Hello</message>` with the XML declaration.
- **8 items** writes a catalog with an attribute and a name per item, including Unicode and characters that require escaping.
- **256 items** adds a nested details element with a unit and a note to each item.

Every operation resets a reused 128 KiB `MemoryStream` and writes one complete UTF-8 document with a declaration and no BOM. Indented output uses LF and two spaces per level. Setup parses the framework output with `XElement` and checks each FastXml result byte for byte before timing. Stream growth, file or network I/O and process startup are outside the measurement.

## Measurement record

Measured on 2026-12-23 with BenchmarkDotNet 0.15.8, Windows 11 x64 (10.0.26300.10253), Intel Core i9-12900K (16 cores, 24 logical processors), .NET SDK 10.0.402, .NET 10.0.13, x64 RyuJIT and concurrent workstation GC.

The first run covered all 24 cases at `fbe0631`. A follow-up fixed string name allocations at buffer boundaries. The tables use all six `FastStrings` results from the repeat at `fc595b9` and the other 18 results from the first run. The two large string cases went from 560 B compact and 336 B indented to 0 B each.

The [24 measurements in CSV format](writer-benchmarks.csv) include the source commit, mean, error (half the 99.9% confidence interval), standard deviation, allocations and GC collections per 1000 operations. Relative time divides each mean by the matching framework mean. Values below 1 indicate less time. Documents per second equal 1,000,000,000 divided by the unrounded mean in nanoseconds.

Each ShortRun case used one launch, three warmups and three measured iterations. Treat the results as exploratory. For example, the compact 256-item SafeWrite result had an error margin of 125 µs around an 84 µs mean. Repeat the comparisons on representative hardware before relying on small differences or setting thresholds.

## Reproduce the comparison

Use a clean checkout with the SDK in [global.json](../global.json). Run the following commands at the repository root. Keep other copies of the benchmark project outside that directory so BenchmarkDotNet can identify the project unambiguously.

```sh
dotnet restore FastXml.slnx --locked-mode --configfile NuGet.Config
dotnet run -c Release --no-restore --project benchmarks/FastXml.Benchmarks -- --filter '*WriterBenchmarks*' --job Short --memory --exporters json --artifacts artifacts/writer-bdn
```

Expect 24 executed benchmarks and reports under `artifacts/writer-bdn/results/`. To reproduce the historical runs, use the commands above at `fbe0631`. In a clean checkout of `fc595b9`, repeat the restore and run the string cases separately.

```sh
dotnet run -c Release --no-restore --project benchmarks/FastXml.Benchmarks -- --filter '*WriterBenchmarks.FastStrings*' --job Short --memory --exporters json --artifacts artifacts/writer-strings
```

For a quick byte comparison, replace `--job Short` with `--job Dry`. For a longer measurement, omit the job option and follow the [measurement plan](quality.md#measurements).
