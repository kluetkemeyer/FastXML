# Offline XML writer comparison with Samplelib

The [local Samplelib corpus](../benchmarks/Samplelib/README.md) exercises the writers with real XML file formats and synthetic data. The [full results](samplelib-benchmarks.csv) cover 792 cases across 22 documents. Each document runs through nine writer paths with indentation and the XML declaration independently enabled and disabled.

Pre-encoded FastXml with name checks took less time than `System.Xml.XmlWriter` in all 20 large-file configurations in this run. For compact 30 MB output without a declaration, the median fell from 93.04 ms with name validation to 66.89 ms with prevalidated names. The framework writer took 106.75 ms. With string input FastXml took 126.60 ms and 114.42 ms respectively, so the input representation matters. Converting strings to UTF-8 ahead of time is outside this measurement.

See the [runtime charts](writer-comparison.md) for a comparison with the previous implementation. Use the string results for applications that already hold strings.

## Reproduce locally

From the repository root, use the SDK in [global.json](../global.json). All fixtures ship with the checkout. After a locked restore and Release build, the benchmark needs no network access.

```sh
dotnet restore FastXml.slnx --locked-mode --configfile NuGet.Config
dotnet build benchmarks/FastXml.Benchmarks -c Release --no-restore
dotnet run -c Release --no-build --project benchmarks/FastXml.Benchmarks -- --samplelib --check
dotnet run -c Release --no-build --project benchmarks/FastXml.Benchmarks -- --samplelib > samplelib-results.csv
```

The optional `--check` run validates the entire matrix without timing. The measured run repeats validation and writes CSV to standard output. Progress goes to standard error. Expect 22 verified documents, three rejected controls and 792 data rows. Check the process exit code before using a report. A 64-bit process is recommended because the 30 MB input expands to millions of prepared operations in memory.

## Large files

Median milliseconds per document without the XML declaration. Each FastXml cell shows **names checked / names trusted**. Both Safe columns enable structural checks. Input sizes use the Samplelib labels. The CSV records output bytes and both declaration settings.

| Input | Layout | .NET | Strings | UTF-8 | Safe strings | Safe UTF-8 |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 5 MB | Compact | 18.01 | 21.64 / 18.95 | 15.60 / 11.16 | 29.36 / 27.27 | 19.70 / 15.08 |
| 5 MB | Indented | 23.04 | 24.32 / 20.72 | 18.66 / 13.80 | 31.64 / 29.15 | 22.56 / 17.78 |
| 10 MB | Compact | 39.10 | 43.88 / 41.07 | 31.59 / 22.89 | 61.21 / 56.56 | 40.77 / 30.94 |
| 10 MB | Indented | 45.90 | 49.03 / 41.90 | 37.23 / 27.38 | 64.80 / 60.32 | 44.74 / 35.38 |
| 15 MB | Compact | 53.85 | 64.03 / 57.82 | 48.47 / 33.64 | 89.65 / 81.99 | 62.81 / 45.41 |
| 15 MB | Indented | 68.70 | 70.85 / 62.22 | 56.23 / 40.72 | 93.81 / 87.63 | 67.22 / 52.90 |
| 20 MB | Compact | 76.00 | 84.80 / 76.90 | 62.28 / 46.23 | 115.60 / 111.15 | 79.10 / 61.29 |
| 20 MB | Indented | 92.04 | 96.78 / 82.20 | 74.20 / 55.34 | 126.26 / 116.47 | 92.02 / 70.50 |
| 30 MB | Compact | 106.75 | 126.60 / 114.42 | 93.04 / 66.89 | 173.03 / 163.95 | 117.90 / 90.02 |
| 30 MB | Indented | 135.00 | 141.05 / 122.35 | 111.21 / 82.46 | 184.59 / 176.66 | 132.76 / 104.54 |

## Other files

Median microseconds per compact document without a declaration. Each FastXml cell again shows **names checked / names trusted**.

| Input | .NET | Strings | UTF-8 | Safe strings | Safe UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: |
| `sample-bom.xml` | 6.888 | 2.846 / 2.301 | 2.737 / 2.133 | 3.207 / 2.780 | 2.987 / 2.555 |
| `sample-latin1.xml` | 7.646 | 9.033 / 6.165 | 6.381 / 3.087 | 10.168 / 7.758 | 7.098 / 4.064 |
| `sample-soap-request.xml` | 8.818 | 3.222 / 0.722 | 3.790 / 0.422 | 4.693 / 2.054 | 4.427 / 1.079 |
| `sample-soap-response.xml` | 8.903 | 3.499 / 1.655 | 3.937 / 1.037 | 4.303 / 1.750 | 8.018 / 1.046 |
| `sample-empty-elements.xml` | 2.554 | 1.999 / 1.413 | 1.573 / 0.805 | 3.577 / 2.906 | 2.572 / 1.851 |
| `sample-invalid-schema.xml` | 2.431 | 1.511 / 1.373 | 1.097 / 0.705 | 2.190 / 2.483 | 1.522 / 1.135 |
| `sample-simple.xml` | 2.499 | 2.033 / 1.886 | 1.498 / 1.055 | 2.937 / 2.810 | 1.982 / 1.526 |
| `sample-soap-fault.xml` | 1.982 | 1.152 / 0.903 | 0.917 / 0.510 | 1.730 / 1.468 | 1.247 / 0.862 |
| `sample-utf16.xml` | 1.767 | 1.106 / 1.011 | 0.860 / 0.647 | 1.692 / 1.556 | 1.202 / 0.988 |
| `sample-with-schema.xml` | 2.787 | 1.848 / 1.673 | 1.380 / 1.008 | 2.669 / 2.480 | 1.850 / 1.408 |
| `sample-entities.xml` | 1.998 | 1.815 / 1.595 | 1.503 / 1.192 | 2.320 / 2.082 | 1.790 / 1.498 |
| `sample-namespaces.xml` | 2.971 | 1.883 / 1.577 | 1.416 / 0.891 | 2.655 / 2.937 | 1.921 / 1.463 |
| `sample-cdata.xml` | 6.911 | 2.560 / 2.337 | 2.147 / 1.782 | 3.299 / 3.148 | 2.548 / 2.289 |
| `sample-mixed-content.xml` | 2.894 | 3.098 / 2.919 | 2.510 / 2.135 | 4.027 / 3.739 | 2.868 / 2.499 |
| `sample.xsd` | 3.472 | 2.640 / 2.209 | 1.933 / 1.121 | 3.890 / 3.513 | 2.586 / 1.823 |
| `sample-utf8.xml` | 5.249 | 5.142 / 4.483 | 3.762 / 2.901 | 6.829 / 6.313 | 4.717 / 3.783 |
| `sample-deep-nested.xml` | 42.011 | 24.330 / 21.284 | 17.188 / 11.842 | 35.807 / 33.647 | 23.209 / 18.998 |

## What is compared

The [runner](../benchmarks/FastXml.Benchmarks/SamplelibBenchmarks.cs) reads the [checksum manifest](../benchmarks/Samplelib/SHA256SUMS) and processes one file at a time. The three malformed XML controls must fail to parse. The schema document and the instance that violates its schema are both well-formed XML, so both participate. No schema validation runs.

[Input preparation](../benchmarks/FastXml.Benchmarks/SampleDocument.cs) uses a bounded XML reader with DTD processing prohibited and external resolution disabled. Only the exact checksum-pinned entity example receives a fixed mapping of its known references to literal text before parsing. The regenerated document contains the resulting text without a DTD.

The writers regenerate the parsed events as UTF-8 without a BOM. Empty tags are normalized and layout-only line breaks are discarded. The comparison preserves qualified names, namespace declarations, attribute values, text, CDATA, space-only leaf text and significant whitespace in mixed content. Original encodings and lexical details such as spacing before `/>` may differ. The runner parses the framework output and the first FastXml output back into events, compares both to the source, then checks the other seven FastXml outputs against the first byte for byte.

## How to read the measurements

Measured on 2026-12-23 at `4c5be7a` with .NET 10.0.13, SDK 10.0.402, Windows 11 x64 and an Intel Core i9-12900K. The [synthetic BenchmarkDotNet suite](writer-benchmarks.md) runs separately. The corpus uses an opt-in, single-process loop to reuse the prepared document across 36 cases and keep large files out of the default benchmark run.

- Each timed operation resets a reused memory stream, constructs the writer, replays all events, finishes the document and disposes the writer. FastXml gets a 4096-byte stack buffer. The framework writer uses reusable settings. Indentation uses two spaces and LF.
- Validation and one warmup batch precede five measured batches. The batch size is 256 KiB divided by the output length, rounded down and limited to 1–512 documents. The CSV reports the median of the five per-document averages in microseconds. Throughput divides output MiB by that median in seconds.
- Managed bytes per document use the current thread's allocation counter averaged over all five batches. All four FastXml paths with SafeWrite off measured 0 B across this corpus. SafeWrite used 472 B on the large record sets. Parsing, preparing the operations, growing the stream and verifying output consume additional memory outside the timed section.
- These are exploratory measurements. Fixed case order, runtime warmup, garbage collection and host load can affect results, especially on tiny inputs. Repeat on the deployment hardware before choosing a writer.
