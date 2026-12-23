# FastXmlWriter and System.Xml.XmlWriter on .NET 10

For frequent small documents, consider **FastXmlWriter** when you can supply a scratch buffer. The compact scalar took 58.62 ns with pre-encoded input and 74.28 ns with strings, compared with 429.17 ns for `System.Xml.XmlWriter`. The framework scalar result varied substantially, with a 99.9% confidence interval half-width of 325.97 ns.

For the compact **256-item catalog**, the framework writer took 46.32 µs. FastXml with UTF-8 literals took 41.21 µs with name checks and 34.74 µs with names checked in advance. With strings and name checks it took 58.25 µs. Choose the comparison that matches your input and required structural guarantees. The large catalog also adds nesting, so these results cannot establish an item count at which the faster writer changes.

See the [runtime charts](writer-comparison.md) for compact output without a declaration, the [offline Samplelib results](samplelib-benchmarks.md) for 22 XML structures and the [50 MB catalog](book-catalog-benchmarks.md) for direct generation with sequential IDs.

## Time per document

Mean elapsed time in nanoseconds, including construction and disposal. Each FastXml cell shows **names checked / names trusted**. The first uses default name validation. Methods with the `Trusted` suffix set `ValidateNames = false` because all names are known literals. All seven methods produce identical bytes for each row.

| Document | Layout | .NET XmlWriter | Strings | UTF-8 | SafeWrite UTF-8 |
| --- | --- | ---: | ---: | ---: | ---: |
| Scalar | Compact | 429.17 | 74.28 / 69.25 | 58.62 / 54.54 | 89.26 / 86.12 |
| Scalar | Indented | 372.17 | 77.00 / 71.28 | 58.09 / 57.91 | 90.51 / 81.57 |
| 8 items | Compact | 1428.95 | 1051.82 / 989.61 | 818.79 / 671.25 | 957.62 / 814.89 |
| 8 items | Indented | 1520.02 | 1139.86 / 1060.69 | 888.98 / 756.99 | 1042.60 / 904.24 |
| 256 items | Compact | 46315.61 | 58253.89 / 54359.80 | 41212.05 / 34738.03 | 47447.19 / 40097.07 |
| 256 items | Indented | 61832.92 | 65252.15 / 57826.06 | 48133.09 / 41097.84 | 52919.83 / 46731.87 |

## Managed allocations per document

Values in bytes exclude the preallocated destination. Both name settings produced the same allocation counts. FastXml uses 4096 bytes of stack space. Constructors that supply their own buffer allocate a 4096-byte array and were outside this comparison.

| Document | Layout | .NET XmlWriter | Strings | UTF-8 | SafeWrite UTF-8 |
| --- | --- | ---: | ---: | ---: | ---: |
| Scalar | Compact | 7328 | 0 | 0 | 392 |
| Scalar | Indented | 7384 | 0 | 0 | 392 |
| 8 items | Compact | 7328 | 0 | 0 | 472 |
| 8 items | Indented | 7384 | 0 | 0 | 472 |
| 256 items | Compact | 7328 | 0 | 0 | 472 |
| 256 items | Indented | 7384 | 0 | 0 | 472 |

Use SafeWrite to reject mismatched end tags, multiple roots and duplicate attribute names. With structural checks off the caller controls root count and nesting. Both modes escape text, validate XML characters and require caller-managed namespace bindings. See the [writer contract](design.md#utf-8-writer) before trusting names.

## What the benchmark measures

The [benchmark source](../benchmarks/FastXml.Benchmarks/WriterBenchmarks.cs) compares seven synchronous writer methods. `DotNet` uses `System.Xml.XmlWriter.Create` with reusable settings and framework validation. `FastStrings` uses strings. `FastUtf8` and `SafeUtf8` use UTF-8 literals, so their times exclude converting application strings into bytes. Only the two `SafeUtf8` variants enable FastXml structural checks. This comparison covers XML output only. Object serialization and deserialization remain unmeasured.

- **Scalar** writes `<message>Hello</message>` with the XML declaration.
- **8 items** writes a catalog with an attribute and a name per item, including Unicode and characters that require escaping.
- **256 items** adds a nested details element with a unit and a note to each item.

Every operation resets a reused 128 KiB `MemoryStream` and writes one complete UTF-8 document with a declaration and no BOM. Indented output uses LF and two spaces per level. Setup parses the framework output with `XElement` and checks each FastXml result byte for byte before timing. Stream growth, file or network I/O and process startup are outside the measurement.

## Measurement record

Measured on 2026-12-23 with BenchmarkDotNet 0.15.8, Windows 11 x64 (10.0.26300.10253), Intel Core i9-12900K (16 cores, 24 logical processors), .NET SDK 10.0.402, .NET 10.0.13, x64 RyuJIT and concurrent workstation GC.

The [42 measurements at `4c5be7a`](writer-benchmarks.csv) include the mean, half-width of the 99.9% confidence interval, standard deviation, retained iterations, allocations and GC collections per 1000 operations. Relative time divides each mean by the matching framework mean. Documents per second equal 1,000,000,000 divided by the unrounded mean in nanoseconds.

Each case used one launch, three warmup iterations and five measured iterations targeting 250 ms each. An initial run with three 125 ms iterations showed large uncertainty on the nested catalog. The entire table and CSV use the longer rerun. BenchmarkDotNet still flagged a 44.26 ms minimum iteration for `FastStringsTrusted`, below its 100 ms recommendation. These short measurements are exploratory. Repeat on representative hardware before relying on small differences or setting thresholds.

## Reproduce the comparison

Use a clean checkout with the SDK in [global.json](../global.json). Run the following commands at the repository root. Keep other copies of the benchmark project outside that directory so BenchmarkDotNet can identify the project unambiguously.

```sh
dotnet restore FastXml.slnx --locked-mode --configfile NuGet.Config
dotnet run -c Release --no-restore --project benchmarks/FastXml.Benchmarks -- --filter '*WriterBenchmarks*' --job Short --iterationCount 5 --iterationTime 250 --memory --exporters json --artifacts artifacts/writer-final
```

Expect 42 executed benchmarks and reports under `artifacts/writer-final/results/`. For a quick byte comparison, replace `--job Short --iterationCount 5 --iterationTime 250` with `--job Dry`. For a longer measurement, omit the job and iteration options and follow the [measurement plan](quality.md#measurements).
