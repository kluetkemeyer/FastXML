# Generating a 50 MB book catalog

The [BenchmarkDotNet workload](../benchmarks/FastXml.Benchmarks/BookCatalogBenchmarks.cs) writes a complete XML document in a loop. Each iteration writes the following book under a single `<catalog>` root. Only the integer ID changes, starting at 1. Every writer formats the ID during the measurement.

```xml
  <book id="1" category="Science Fiction">
    <title>Stars Beyond Reach</title>
    <author>Elena Vance</author>
    <year>2023</year>
    <price currency="USD">18.50</price>
  </book>
```

## Document size

The first whole book that brings the document to at least 50,000,000 bytes ends the loop. Before timing, the benchmark counts the UTF-8 bytes for the root, optional declaration and line breaks. Each compact book adds 159 bytes plus the number of decimal digits in its ID. Indentation adds six LFs and twenty spaces per book. All outputs omit the BOM and trailing newline.

| Layout | Books | Bytes without declaration | Bytes with declaration |
| --- | ---: | ---: | ---: |
| Compact | 303,704 | 50,000,074 | 50,000,112 |
| Indented | 262,362 | 50,000,057 | 50,000,096 |

Compare writers within one layout. Indented documents contain about 14% fewer books at the same target size.

## Results

For compact output without a declaration, the optimized UTF-8 path took **60.09 ms** with name validation and **44.53 ms** with trusted names. The [previous writer](writer-comparison.md#generated-50-mb-book-catalog) took 99.86 ms. The two framework paths took 71.85 ms with typed IDs and 69.07 ms with buffered IDs. With string input the checked FastXml path took 75.01 ms. Small differences between paths can be within measurement uncertainty.

The table reports mean milliseconds per complete catalog. `Trusted` means `ValidateNames = false` for prevalidated element and attribute names. `Safe` enables structural checks independently. The [full CSV](book-catalog-benchmarks.csv) includes output size, book count, timing variability, throughput, managed allocations and collection counts for all 40 cases.

| Writer | Compact, no declaration | Compact, declaration | Indented, no declaration | Indented, declaration |
| --- | ---: | ---: | ---: | ---: |
| `DotNet` | 71.85 | 73.06 | 86.26 | 75.23 |
| `DotNetBufferedIds` | 69.07 | 69.71 | 79.32 | 73.43 |
| `FastStrings` | 75.01 | 75.75 | 70.62 | 69.49 |
| `FastStringsTrusted` | 71.25 | 69.71 | 62.53 | 62.10 |
| `FastUtf8` | 60.09 | 65.27 | 65.56 | 60.05 |
| `FastUtf8Trusted` | 44.53 | 48.29 | 43.32 | 45.64 |
| `SafeStrings` | 95.24 | 102.42 | 86.84 | 87.30 |
| `SafeStringsTrusted` | 89.56 | 94.27 | 86.37 | 81.50 |
| `SafeUtf8` | 79.91 | 78.49 | 72.49 | 72.15 |
| `SafeUtf8Trusted` | 59.08 | 64.74 | 55.62 | 54.05 |

Managed bytes per catalog exclude the 50 MB destination. The declaration and name validation settings did not change allocations in this run.

| Writer | Compact | Indented |
| --- | ---: | ---: |
| `DotNet` | 11,345,928 | 9,692,304 |
| `DotNetBufferedIds` | 7,328 | 7,384 |
| `FastStrings` | 0 | 0 |
| `FastStringsTrusted` | 0 | 0 |
| `FastUtf8` | 0 | 0 |
| `FastUtf8Trusted` | 0 | 0 |
| `SafeStrings` | 472 | 472 |
| `SafeStringsTrusted` | 472 | 472 |
| `SafeUtf8` | 472 | 472 |
| `SafeUtf8Trusted` | 472 | 472 |

## What is timed

- `DotNet` uses `System.Xml.XmlWriter.WriteValue(int)` inside the ID attribute. `DotNetBufferedIds` uses the same writer with invariant `int.TryFormat` into a reusable ten-character array followed by `WriteChars`. Both reuse their writer settings.
- `FastStrings` and `SafeStrings` use strings for the fixed fields. `FastUtf8` and `SafeUtf8` use UTF-8 literals. All eight FastXml paths pass the ID as an integer to `WriteAttribute` and supply a 4096-byte stack buffer. The four safe variants check document structure.
- Each operation resets a preallocated `MemoryStream`, constructs the writer, writes every element and attribute, completes the document and disposes the writer. There is no source file, prepared event list, object graph or prebuilt XML fragment in the write loop.
- Setup checks the calculated length against the framework output. An independent `XmlReader` checks each ID, field and closing tag through the end of the document. The other nine methods must match those bytes exactly. Validation, buffer allocation and file I/O are outside the timed interval.

## Reproduction

Run from the root of a clean checkout with the SDK in [global.json](../global.json). BenchmarkDotNet must find just one copy of the benchmark project in the solution tree.

```sh
dotnet restore FastXml.slnx --locked-mode --configfile NuGet.Config
dotnet run -c Release --no-restore --project benchmarks/FastXml.Benchmarks -- --filter '*BookCatalogBenchmarks*' --job Short --iterationCount 5 --invocationCount 2 --unrollFactor 1 --memory --exporters json --artifacts artifacts/after-book
```

The reports are in `artifacts/after-book/results/`. Expect 40 completed cases. Each case logs its verified book count and byte length. For a correctness check alone, replace the options after the filter pattern with `--job Dry`.

Measured on 2026-12-23 from commit `4c5be7a` with BenchmarkDotNet 0.15.8, .NET SDK 10.0.402, .NET 10.0.13 x64 RyuJIT, concurrent workstation GC, Windows 11 and an Intel Core i9-12900K. Each case used one launch, three warmup iterations and five measurement iterations with two documents per iteration. The CSV reports BenchmarkDotNet's retained sample count, standard deviation and half-width of its 99.9% confidence interval. Relative time is the ratio of means to `DotNet` for the same settings. Throughput uses the actual output size divided by the unrounded mean time.

## Longer iteration check

BenchmarkDotNet flagged minimum iterations of 86–91 ms for `FastUtf8Trusted`, below its recommended 100 ms. The main table keeps the same two-document procedure for all methods. A separate run used `--filter '*BookCatalogBenchmarks.FastUtf8Trusted*'` and `--invocationCount 4` with the other settings unchanged.

| Layout | Declaration | Mean (ms) | Error (ms) | Standard deviation (ms) | Retained iterations |
| --- | --- | ---: | ---: | ---: | ---: |
| Compact | Off | 51.73 | 26.85 | 6.97 | 5 |
| Compact | On | 49.60 | 22.41 | 5.82 | 5 |
| Indented | Off | 46.49 | 9.28 | 1.44 | 4 |
| Indented | On | 43.30 | 1.61 | 0.25 | 4 |

The compact mean without a declaration moved from 44.53 to 51.73 ms and had a much wider confidence interval on repeat. The benefit of skipping checks depends on workload and run conditions. Avoid treating the point estimates as a fixed speedup.

These short runs measure repeated, ASCII-only book data in memory. Payloads with escaping, Unicode or stream backpressure can behave differently. See the [synthetic writer cases](writer-benchmarks.md) and [offline Samplelib results](samplelib-benchmarks.md) for other input shapes.
