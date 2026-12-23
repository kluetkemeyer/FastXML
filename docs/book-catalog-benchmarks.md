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

Both System.Xml paths had lower mean times than FastXml in all four layouts. For the indented catalog with an XML declaration, the framework writer took 75.19 ms with typed IDs and 74.81 ms with buffered IDs. The timing difference between those two paths is small relative to measurement uncertainty. Reusing the ID buffer reduced managed allocations from 9,692,304 B to 7,384 B.

For that same document, FastXml with UTF-8 literals took 97.43 ms with 0 B allocated. Enabling SafeWrite brought the mean to 105.46 ms and added 472 B. The destination itself still holds 50 MB.

Mean time in milliseconds per complete catalog. The [full CSV](book-catalog-benchmarks.csv) includes output size, book count, timing variability, throughput, managed allocations and collection counts for all 24 cases.

| Writer | Compact, no declaration | Compact, declaration | Indented, no declaration | Indented, declaration |
| --- | ---: | ---: | ---: | ---: |
| `DotNet` | 73.69 | 71.56 | 75.39 | 75.19 |
| `DotNetBufferedIds` | 69.35 | 69.10 | 73.54 | 74.81 |
| `FastStrings` | 102.69 | 106.66 | 95.78 | 99.87 |
| `FastUtf8` | 101.31 | 98.23 | 98.95 | 97.43 |
| `SafeStrings` | 128.31 | 136.36 | 114.74 | 121.43 |
| `SafeUtf8` | 118.93 | 119.99 | 107.85 | 105.46 |

Managed bytes allocated per catalog, excluding the reused output stream. In this run the declaration setting had no effect on allocations.

| Writer | Compact | Indented |
| --- | ---: | ---: |
| `DotNet` | 11,345,928 | 9,692,304 |
| `DotNetBufferedIds` | 7,328 | 7,384 |
| `FastStrings` | 0 | 0 |
| `FastUtf8` | 0 | 0 |
| `SafeStrings` | 472 | 472 |
| `SafeUtf8` | 472 | 472 |

## What is timed

- `DotNet` uses `System.Xml.XmlWriter.WriteValue(int)` inside the ID attribute. `DotNetBufferedIds` uses the same writer with invariant `int.TryFormat` into a reusable ten-character array followed by `WriteChars`. Both reuse their writer settings.
- `FastStrings` and `SafeStrings` use strings for the fixed fields. `FastUtf8` and `SafeUtf8` use UTF-8 literals. All four pass the ID as an integer to `WriteAttribute` and supply a 4096-byte stack buffer. The two safe variants check document structure.
- Each operation resets a preallocated `MemoryStream`, constructs the writer, writes every element and attribute, completes the document and disposes the writer. There is no source file, prepared event list, object graph or prebuilt XML fragment in the write loop.
- Setup checks the calculated length against the framework output. An independent `XmlReader` checks each ID, field and closing tag through the end of the document. The other five methods must match those bytes exactly. Validation, buffer allocation and file I/O are outside the timed interval.

## Reproduction

Run from the root of a clean checkout with the SDK in [global.json](../global.json). BenchmarkDotNet must find just one copy of the benchmark project in the solution tree.

```sh
dotnet restore FastXml.slnx --locked-mode --configfile NuGet.Config
dotnet run -c Release --no-restore --project benchmarks/FastXml.Benchmarks -- --filter '*BookCatalogBenchmarks*' --job Short --iterationCount 5 --invocationCount 2 --unrollFactor 1 --memory --exporters json --artifacts artifacts/book-catalog-final
```

The reports are in `artifacts/book-catalog-final/results/`. Expect 24 completed cases. Each case logs its verified book count and byte length. For a correctness check alone, replace the options after the filter pattern with `--job Dry`.

Measured on 2026-12-23 from commit `d0d4751` with BenchmarkDotNet 0.15.8, .NET SDK 10.0.402, .NET 10.0.13 x64 RyuJIT, concurrent workstation GC, Windows 11 and an Intel Core i9-12900K. Each case used one launch, three warmup iterations and five measurement iterations with two documents per iteration. The CSV reports BenchmarkDotNet's retained sample count, standard deviation and half-width of its 99.9% confidence interval. Relative time is the ratio of means to `DotNet` for the same settings. Throughput uses the actual output size divided by the unrounded mean time.

These short runs measure repeated, ASCII-only book data in memory. Payloads with escaping, Unicode or stream backpressure can behave differently. See the [synthetic writer cases](writer-benchmarks.md) and [offline Samplelib results](samplelib-benchmarks.md) for other input shapes.
