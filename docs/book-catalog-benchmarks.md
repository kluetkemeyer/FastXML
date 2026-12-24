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

For compact XML without a declaration, checked UTF-8 took 63.38 ms and trusted UTF-8 took 42.99 ms. Checked strings took 74.98 ms against 71.85 ms for framework typed IDs. The buffered ID control shows how much memory the framework can save when formatting integers into reusable storage.

Mean milliseconds per catalog. Each FastXml cell shows **checked / trusted** names.

| Layout | Declaration | .NET | .NET buffered IDs | Strings | UTF-8 | Safe strings | Safe UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact | Off | 71.85 | 67.66 | 74.98 / 67.82 | 63.38 / 42.99 | 95.38 / 89.33 | 75.92 / 56.70 |
| Indented | Off | 73.52 | 71.17 | 67.76 / 60.18 | 56.79 / 42.29 | 84.09 / 80.69 | 68.98 / 52.49 |
| Compact | On | 69.74 | 66.50 | 72.52 / 68.02 | 59.37 / 45.43 | 94.02 / 90.87 | 72.75 / 56.95 |
| Indented | On | 73.57 | 70.50 | 67.88 / 61.19 | 56.75 / 42.53 | 85.81 / 81.52 | 67.86 / 52.98 |

### Managed bytes per catalog

Both name settings gave the same allocation counts.

| Layout | Declaration | .NET | .NET buffered IDs | Strings | UTF-8 | Safe strings | Safe UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Compact | Off | 11345928 | 7328 | 0 | 0 | 472 | 472 |
| Indented | Off | 9692304 | 7384 | 0 | 0 | 472 | 472 |
| Compact | On | 11345928 | 7328 | 0 | 0 | 472 | 472 |
| Indented | On | 9692304 | 7384 | 0 | 0 | 472 | 472 |

## What is timed

- `DotNet` uses `System.Xml.XmlWriter.WriteValue(int)` inside the ID attribute. `DotNetBufferedIds` uses the same writer with invariant `int.TryFormat` into a reusable ten-character array followed by `WriteChars`. Both reuse their writer settings.
- `FastStrings` and `SafeStrings` use strings for the fixed fields. `FastUtf8` and `SafeUtf8` use UTF-8 literals. All eight FastXml paths pass the ID as an integer to `WriteAttribute` and supply a 4096-byte stack buffer. The four safe variants check document structure.
- Each operation resets a preallocated `MemoryStream`, constructs the writer, writes every element and attribute, completes the document and disposes the writer. There is no source file, prepared event list, object graph or prebuilt XML fragment in the write loop.
- Setup checks the calculated length against the framework output. An independent `XmlReader` checks each ID, field and closing tag through the end of the document. The other nine methods must match those bytes exactly. Validation, buffer allocation and file I/O are outside the timed interval.

## Reproduction

See the [measurement record and commands](performance.md#reproduction), [case statistics](book-catalog-benchmarks.csv) and [raw iterations](benchmark-iterations.csv). Each case used three launches, five warmup iterations and twelve measured iterations per launch. Compare timings within one layout and declaration setting.
