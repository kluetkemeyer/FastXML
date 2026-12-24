# FastXmlWriter and System.Xml.XmlWriter on .NET 10

For the compact scalar, pre-encoded FastXml took 55.46 ns versus 277.30 ns for the framework writer. The gap narrowed with nesting. For 256 items, checked UTF-8 took 41.02 µs versus 43.74 µs for the framework, while checked strings took 57.03 µs.

## Time per document

Means in nanoseconds. FastXml cells show **checked / trusted** names. Choose trusted only when every name has already been validated.

| Document | Layout | .NET | Strings | UTF-8 | Safe UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Scalar | Compact | 277.30 | 72.56 / 68.12 | 55.46 / 51.71 | 72.29 / 68.45 |
| Scalar | Indented | 286.59 | 74.34 / 68.85 | 57.93 / 52.34 | 73.91 / 68.33 |
| 8 items | Compact | 1101.78 | 1002.57 / 947.47 | 763.56 / 659.82 | 900.42 / 786.67 |
| 8 items | Indented | 1262.94 | 1093.35 / 1018.27 | 862.92 / 759.07 | 1010.18 / 923.48 |
| 256 items | Compact | 43735.14 | 57034.25 / 54442.55 | 41016.45 / 35040.10 | 45625.21 / 39577.53 |
| 256 items | Indented | 58270.37 | 62216.57 / 57402.66 | 47376.73 / 40489.77 | 52625.44 / 45685.31 |

## Managed allocations per document

Values in bytes exclude the preallocated destination. Both name settings produced the same allocation counts. FastXml uses 4096 bytes of stack space. Constructors that supply their own buffer allocate a 4096-byte array and were outside this comparison.

| Document | Layout | .NET | Strings | UTF-8 | Safe UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Scalar | Compact | 7328 | 0 | 0 | 392 |
| Scalar | Indented | 7384 | 0 | 0 | 392 |
| 8 items | Compact | 7328 | 0 | 0 | 472 |
| 8 items | Indented | 7384 | 0 | 0 | 472 |
| 256 items | Compact | 7328 | 0 | 0 | 472 |
| 256 items | Indented | 7384 | 0 | 0 | 472 |

Use SafeWrite to reject mismatched end tags, multiple roots and duplicate attribute names. With structural checks off the caller controls root count and nesting. Both modes escape text, validate XML characters and require caller-managed namespace bindings. See the [writer contract](design.md#utf-8-writer) before trusting names.

## What the benchmark measures

The [benchmark source](../benchmarks/FastXml.Benchmarks/WriterBenchmarks.cs) compares seven synchronous writer methods. `DotNet` uses `System.Xml.XmlWriter.Create` with reusable settings and framework validation. `FastStrings` uses strings. `FastUtf8` and `SafeUtf8` use UTF-8 literals, so their times exclude converting application strings into bytes. Only the two `SafeUtf8` variants enable FastXml structural checks. This comparison covers XML output only. See the [serializer results](performance.md) for object mapping.

- **Scalar** writes `<message>Hello</message>` with the XML declaration.
- **8 items** writes a catalog with an attribute and a name per item, including Unicode and characters that require escaping.
- **256 items** adds a nested details element with a unit and a note to each item.

Every operation resets a reused 128 KiB `MemoryStream` and writes one complete UTF-8 document with a declaration and no BOM. Indented output uses LF and two spaces per level. Setup parses the framework output with `XElement` and checks each FastXml result byte for byte before timing. Stream growth, file or network I/O and process startup are outside the measurement.

## Reproduction

See the [measurement record and commands](performance.md#reproduction), [case statistics](writer-benchmarks.csv) and [raw iterations](benchmark-iterations.csv). Each case used three launches, five warmup iterations and twelve measured iterations per launch. Compare timings within one layout and declaration setting.
