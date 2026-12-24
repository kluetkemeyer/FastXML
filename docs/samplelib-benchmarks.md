# Offline XML writer comparison with Samplelib

The [local Samplelib corpus](../benchmarks/Samplelib/README.md) exercises the writers with real XML file formats and synthetic data. The [full results](samplelib-benchmarks.csv) cover 792 cases across 22 documents. Each document runs through nine writer paths with indentation and the XML declaration independently enabled and disabled.

Each value is the median of seven independent process medians. The CSV includes all seven times per case and the observed range. Compare the same input form across writers. UTF-8 preparation happens outside the measured region.

See the [runtime charts](writer-comparison.md) and [full measurement record](performance.md#reproduction).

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
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 5 MB | Compact | 18.33 | 21.50 / 18.97 | 14.46 / 11.35 | 29.26 / 27.67 | 18.89 / 16.24 |
| 5 MB | Indented | 21.23 | 24.51 / 20.62 | 16.93 / 13.63 | 31.89 / 29.68 | 21.84 / 18.39 |
| 10 MB | Compact | 36.22 | 43.47 / 38.25 | 29.96 / 21.97 | 60.32 / 56.55 | 36.92 / 32.68 |
| 10 MB | Indented | 42.35 | 49.12 / 40.16 | 34.25 / 27.72 | 64.54 / 60.56 | 41.47 / 36.87 |
| 15 MB | Compact | 54.96 | 64.81 / 57.08 | 44.31 / 33.40 | 88.68 / 84.43 | 55.05 / 49.36 |
| 15 MB | Indented | 63.51 | 73.40 / 60.40 | 52.70 / 40.94 | 97.78 / 89.41 | 62.45 / 54.72 |
| 20 MB | Compact | 73.00 | 87.06 / 77.36 | 58.43 / 44.62 | 116.12 / 111.36 | 73.72 / 65.34 |
| 20 MB | Indented | 84.17 | 98.98 / 82.09 | 67.53 / 56.77 | 126.75 / 119.43 | 84.05 / 72.13 |
| 30 MB | Compact | 107.42 | 129.50 / 116.16 | 87.23 / 66.55 | 172.48 / 168.30 | 110.72 / 97.71 |
| 30 MB | Indented | 129.82 | 140.52 / 120.45 | 102.00 / 84.23 | 193.34 / 175.96 | 121.90 / 108.73 |

## Other files

Microseconds per compact document without a declaration. Each pair shows checked and trusted names.

| File | .NET | Strings | UTF-8 | Safe strings | Safe UTF-8 |
| --- | ---: | ---: | ---: | ---: | ---: |
| `sample-bom.xml` | 6.619 | 2.765 / 2.232 | 2.729 / 2.144 | 3.252 / 2.738 | 3.038 / 2.689 |
| `sample-cdata.xml` | 6.825 | 2.527 / 2.244 | 1.967 / 1.671 | 3.241 / 2.979 | 2.496 / 2.217 |
| `sample-deep-nested.xml` | 39.354 | 22.975 / 20.400 | 16.021 / 11.614 | 34.509 / 32.830 | 22.589 / 20.204 |
| `sample-empty-elements.xml` | 9.883 | 2.102 / 1.374 | 1.508 / 0.788 | 3.353 / 2.728 | 2.226 / 1.834 |
| `sample-entities.xml` | 1.923 | 1.900 / 1.564 | 1.399 / 1.172 | 2.333 / 2.111 | 1.740 / 1.500 |
| `sample-invalid-schema.xml` | 2.321 | 1.506 / 1.256 | 1.063 / 0.727 | 2.248 / 1.937 | 1.488 / 1.148 |
| `sample-latin1.xml` | 7.755 | 10.811 / 6.123 | 7.778 / 5.129 | 16.977 / 8.088 | 10.760 / 5.364 |
| `sample-mixed-content.xml` | 2.780 | 3.357 / 2.936 | 2.416 / 2.115 | 3.965 / 3.960 | 2.899 / 2.539 |
| `sample-namespaces.xml` | 3.039 | 1.988 / 1.524 | 1.492 / 0.887 | 2.802 / 2.394 | 1.924 / 1.350 |
| `sample-simple.xml` | 2.539 | 2.139 / 2.860 | 1.454 / 1.356 | 3.214 / 4.573 | 2.974 / 2.825 |
| `sample-soap-fault.xml` | 2.197 | 1.525 / 0.932 | 1.038 / 0.539 | 2.048 / 1.489 | 1.431 / 0.913 |
| `sample-soap-request.xml` | 8.495 | 2.153 / 0.794 | 1.464 / 0.520 | 3.285 / 1.468 | 2.102 / 0.816 |
| `sample-soap-response.xml` | 8.807 | 1.660 / 1.047 | 1.276 / 0.705 | 3.799 / 1.752 | 2.567 / 1.109 |
| `sample-utf16.xml` | 1.750 | 1.153 / 0.962 | 0.797 / 0.657 | 1.627 / 1.557 | 1.180 / 0.986 |
| `sample-utf8.xml` | 5.643 | 5.317 / 4.371 | 3.566 / 2.874 | 6.910 / 6.187 | 4.516 / 4.028 |
| `sample-with-schema.xml` | 2.841 | 2.395 / 1.688 | 1.619 / 0.904 | 3.486 / 2.397 | 1.892 / 1.432 |
| `sample.xsd` | 3.777 | 2.695 / 2.252 | 1.988 / 1.140 | 4.068 / 3.412 | 2.664 / 1.823 |

## What is compared

The [runner](../benchmarks/FastXml.Benchmarks/SamplelibBenchmarks.cs) reads the [checksum manifest](../benchmarks/Samplelib/SHA256SUMS) and processes one file at a time. The three malformed XML controls must fail to parse. The schema document and the instance that violates its schema are both well-formed XML, so both participate. No schema validation runs.

[Input preparation](../benchmarks/FastXml.Benchmarks/SampleDocument.cs) uses a bounded XML reader with DTD processing prohibited and external resolution disabled. Only the exact checksum-pinned entity example receives a fixed mapping of its known references to literal text before parsing. The regenerated document contains the resulting text without a DTD.

The writers regenerate the parsed events as UTF-8 without a BOM. Empty tags are normalized and layout-only line breaks are discarded. The comparison preserves qualified names, namespace declarations, attribute values, text, CDATA, space-only leaf text and significant whitespace in mixed content. Original encodings and lexical details such as spacing before `/>` may differ. The runner parses the framework output and the first FastXml output back into events, compares both to the source, then checks the other seven FastXml outputs against the first byte for byte.

## How to read the measurements

Measured on 2026-12-24 using product sources at `e13fcbc`, .NET 10.0.13, SDK 10.0.402, Windows 11 x64 and an Intel Core i9-12900K. The [synthetic BenchmarkDotNet suite](writer-benchmarks.md) runs separately. The corpus uses an opt-in, single-process loop to reuse the prepared document across 36 cases and keep large files out of the default benchmark run.

- Each timed operation resets a reused memory stream, constructs the writer, replays all events, finishes the document and disposes the writer. FastXml gets a 4096-byte stack buffer. The framework writer uses reusable settings. Indentation uses two spaces and LF.
- Validation and one warmup batch precede five measured batches. The batch size is 256 KiB divided by the output length, rounded down and limited to 1–512 documents. Each process reports the median of five per-document averages in microseconds. Repeat the command seven times and take the median across processes for time and allocation. Throughput divides output MiB by that median in seconds.
- Managed bytes per document use the current thread's allocation counter averaged over all five batches. Parsing, preparing the operations, growing the stream and verifying output consume additional memory outside the timed section.
- These are exploratory measurements. Fixed case order, runtime warmup, garbage collection and host load can affect results, especially on tiny inputs. Repeat on the deployment hardware before choosing a writer.
