# Offline XML writer comparison with Samplelib

The [local Samplelib corpus](../benchmarks/Samplelib/README.md) exercises the writers with real XML file formats and synthetic data. The [full results](samplelib-benchmarks.csv) cover 440 cases across 22 documents. Each document runs through five writer paths with indentation and the XML declaration independently enabled and disabled.

**For the five large record sets, System.Xml.XmlWriter had the lowest median time in all 20 layout and declaration combinations.** For example, compact output with the declaration for the 30 MB input took 112.43 ms with the framework writer and 137.13 ms with pre-encoded FastXml. The latter saved 7328 B of managed allocation per document. For these large outputs the difference in allocation is small relative to the output itself.

On smaller inputs results varied by structure. For example, on the compact UTF-16 sample with a declaration, pre-encoded FastXml took 1.072 µs and the framework writer took 1.746 µs. This is a useful comparison when UTF-8 data is already available. If the application holds strings, compare the string columns instead. The preparation step pays the cost of decoding the input and pre-encoding UTF-8 outside the timer.

## Reproduce locally

From the repository root, use the SDK in [global.json](../global.json). All fixtures ship with the checkout. After a locked restore and Release build, the benchmark needs no network access.

```sh
dotnet restore FastXml.slnx --locked-mode --configfile NuGet.Config
dotnet build benchmarks/FastXml.Benchmarks -c Release --no-restore
dotnet run -c Release --no-build --project benchmarks/FastXml.Benchmarks -- --samplelib --check
dotnet run -c Release --no-build --project benchmarks/FastXml.Benchmarks -- --samplelib > samplelib-results.csv
```

The optional `--check` run validates the entire matrix without timing. The measured run repeats validation and writes CSV to standard output. Progress goes to standard error. Expect 22 verified documents, three rejected controls and 440 data rows. Check the process exit code before using a report. A 64-bit process is recommended because the 30 MB input expands to millions of prepared operations in memory.

## Large files

Median milliseconds per document **with** the UTF-8 declaration. Sizes are Samplelib's input labels. The CSV gives the actual output bytes for each layout.

| Input | Layout | .NET XmlWriter | FastXml strings | FastXml UTF-8 | SafeWrite strings | SafeWrite UTF-8 |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 5 MB | Compact | 18.90 | 31.48 | 23.29 | 40.52 | 26.18 |
| 5 MB | Indented | 22.20 | 35.58 | 25.76 | 45.52 | 29.91 |
| 10 MB | Compact | 37.30 | 61.09 | 44.33 | 80.69 | 52.56 |
| 10 MB | Indented | 44.55 | 71.27 | 51.60 | 92.86 | 60.22 |
| 15 MB | Compact | 57.95 | 91.43 | 65.03 | 122.95 | 78.65 |
| 15 MB | Indented | 66.46 | 107.15 | 77.85 | 137.21 | 90.67 |
| 20 MB | Compact | 74.43 | 121.22 | 87.23 | 160.85 | 105.25 |
| 20 MB | Indented | 89.83 | 141.96 | 103.76 | 185.68 | 120.77 |
| 30 MB | Compact | 112.43 | 184.00 | 137.13 | 241.03 | 158.29 |
| 30 MB | Indented | 132.99 | 213.41 | 154.16 | 275.70 | 179.95 |

## Other files

Median microseconds per document for compact output **with** the declaration.

| Input | .NET XmlWriter | FastXml strings | FastXml UTF-8 | SafeWrite strings | SafeWrite UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: |
| `sample-bom.xml` | 3.766 | 3.801 | 3.636 | 4.294 | 4.021 |
| `sample-latin1.xml` | 7.088 | 8.777 | 8.071 | 11.101 | 11.961 |
| `sample-soap-request.xml` | 8.288 | 2.794 | 1.482 | 3.525 | 1.756 |
| `sample-soap-response.xml` | 7.093 | 3.070 | 1.499 | 4.812 | 1.840 |
| `sample-empty-elements.xml` | 9.599 | 4.021 | 2.142 | 6.745 | 2.624 |
| `sample-invalid-schema.xml` | 2.945 | 3.619 | 1.768 | 5.389 | 2.162 |
| `sample-simple.xml` | 2.604 | 2.986 | 2.056 | 4.006 | 2.488 |
| `sample-soap-fault.xml` | 2.428 | 2.295 | 1.705 | 2.982 | 2.035 |
| `sample-utf16.xml` | 1.746 | 1.587 | 1.072 | 2.229 | 1.446 |
| `sample-with-schema.xml` | 2.884 | 3.025 | 2.227 | 4.041 | 2.700 |
| `sample-entities.xml` | 2.036 | 2.547 | 1.898 | 3.079 | 2.163 |
| `sample-namespaces.xml` | 2.896 | 3.386 | 2.531 | 4.363 | 2.892 |
| `sample-cdata.xml` | 6.977 | 3.208 | 2.423 | 4.005 | 2.855 |
| `sample-mixed-content.xml` | 3.079 | 4.053 | 2.912 | 4.973 | 3.401 |
| `sample.xsd` | 3.718 | 7.692 | 5.514 | 5.747 | 3.667 |
| `sample-utf8.xml` | 4.981 | 6.399 | 4.210 | 8.481 | 4.972 |
| `sample-deep-nested.xml` | 39.984 | 28.854 | 19.137 | 42.568 | 25.495 |

## What is compared

The [runner](../benchmarks/FastXml.Benchmarks/SamplelibBenchmarks.cs) reads the [checksum manifest](../benchmarks/Samplelib/SHA256SUMS) and processes one file at a time. The three malformed XML controls must fail to parse. The schema document and the instance that violates its schema are both well-formed XML, so both participate. No schema validation runs.

[Input preparation](../benchmarks/FastXml.Benchmarks/SampleDocument.cs) uses a bounded XML reader with DTD processing prohibited and external resolution disabled. Only the exact checksum-pinned entity example receives a fixed mapping of its known references to literal text before parsing. The regenerated document contains the resulting text without a DTD.

The writers regenerate the parsed events as UTF-8 without a BOM. Empty tags are normalized and layout-only line breaks are discarded. The comparison preserves qualified names, namespace declarations, attribute values, text, CDATA, space-only leaf text and significant whitespace in mixed content. Original encodings and lexical details such as spacing before `/>` may differ. The runner parses the framework output and the first FastXml output back into events, compares both to the source, then checks the other three FastXml outputs against the first byte for byte.

## How to read the measurements

Measured on 2026-12-23 with .NET 10.0.13, SDK 10.0.402, Windows 11 x64 and an Intel Core i9-12900K. The [synthetic BenchmarkDotNet suite](writer-benchmarks.md) runs separately. The corpus uses an opt-in, single-process loop to reuse the prepared document across 20 cases and keep large files out of the default benchmark run.

- Each timed operation resets a reused memory stream, constructs the writer, replays all events, finishes the document and disposes the writer. FastXml gets a 4096-byte stack buffer. The framework writer uses reusable settings. Indentation uses two spaces and LF.
- Validation and one warmup batch precede five measured batches. The batch size is 256 KiB divided by the output length, rounded down and limited to 1–512 documents. The CSV reports the median of the five per-document averages in microseconds. Throughput divides output MiB by that median in seconds.
- Managed bytes per document use the current thread's allocation counter averaged over all five batches. Both unchecked FastXml paths measured 0 B across this corpus. SafeWrite used 472 B on the large record sets. Parsing, preparing the operations, growing the stream and verifying output consume additional memory outside the timed section.
- These are exploratory measurements. Fixed case order, runtime warmup, garbage collection and host load can affect results, especially on tiny inputs. Repeat on the deployment hardware before choosing a writer.
