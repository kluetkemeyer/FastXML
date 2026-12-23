# Test and performance plan

This document defines acceptance cases. The writer contract tests run against FastXmlWriter during verification. The Native AOT consumer remains empty.

## Correctness matrix

Use deterministic synthetic data and descriptive English names such as `MismatchedEndTagFailsBeforeEmission`. Group tests by component and behavior. Exercise simple, composite, boundary and negative cases independently. For failures assert the exception or diagnostic, output state and resource cleanup.

| Area | Cases and evidence |
| --- | --- |
| Writer bytes | Empty document policy, one element, nested siblings, mixed text, quotes, ampersands and angle brackets. Compare exact expected UTF-8 bytes from both input forms. Independently parse well-formed examples. |
| Boundaries | Empty spans, multi-byte scalars across buffer limits, combining characters, unpaired surrogates, malformed UTF-8, NUL, very long names, huge values, deep nesting and stack growth. Test just below, at and above each limit. |
| Structural mode | Matched tags, wrong case, wrong namespace, extra close, missing close, attribute after text and multiple roots. Verify explicit end names and absence of implicit repairs in unchecked mode. Check pool return after failure and disposal. |
| Streams | Non-seekable input, one-byte reads, truncated input, write failure, flush failure and disposal. Check caller ownership and cleanup. |
| Mapping | Scalars across cultures, empty vs absent vs nil, attributes, ignored properties, namespaced arrays, nested generics, inheritance and enums. Cover constructor restrictions, cycles, duplicate names, unsupported attributes and conflicting order. |
| Differential tests | Compare supported mappings with the .NET reference in both directions. Compare XML semantics where prefixes or attribute order may vary. Cross-read static, dynamic and reference output. Also assert independent golden cases to catch symmetric bugs. |
| Build generator | Type and assembly markers, duplicate registrations, partial and nested types, incremental rebuild, deterministic output, diagnostics with locations, escaped identifiers and malicious metadata. Compile generated code and run it. |
| Static registry | Successful registered round trip, predictable unregistered-type rejection, no runtime fallback. Inspect published dependencies. Run the same fixture in a trimmed native process. |
| Dynamic cache | Barrier-start parallel reads and writes for one and many types. Count generations and require one per cold type, zero for registered types. Verify warm reuse, deterministic failure policy, no cross-stream state and bounded completion. |
| Untrusted input | Malformed XML, DTD, external entities, excessive depth or size, ambiguous names, invalid encoding and unexpected EOF. Assert rejection without network or filesystem access and without data in diagnostics. |

Use fixed seeds and bounded timeouts. Never use live external entities, customer samples or production traces. A first product change must include executing tests. The CI script rejects a zero-pass run once source files appear. Replace this bootstrap condition with unconditional tests when implementation starts.

## Native AOT gate

Add tests/FastXml.AotSmoke/Program.cs with the first static or compiler-generator work. Register a representative model, round-trip it, check unknown-type failure and exit nonzero on any discrepancy. Add the build-time analyzer reference and refresh the smoke project's lock for the Linux publish RID and AOT toolchain. Verify both the solution restore and the locked publish from a clean checkout. Use a separate publish lock if runtime-specific dependencies require it. Run `pwsh ./eng/aot.ps1` on a host with the native toolchain. CI uses Linux. Do not count an analyzer-only build as an AOT result.

## Measurements

The [writer benchmark report](writer-benchmarks.md) compares all 42 cases with `System.Xml.XmlWriter` and includes the environment, measurement limits and reproduction commands. The [CSV results](writer-benchmarks.csv) include timing variability, throughput and GC counts.

The [offline Samplelib benchmark](samplelib-benchmarks.md) adds 792 writer cases and three malformed controls. Run it explicitly with `--samplelib` or use `--samplelib --check` for correctness alone.

The [50 MB catalog comparison](book-catalog-benchmarks.md) uses `--filter '*BookCatalogBenchmarks*'` to measure direct generation with sequential integer IDs. Setup checks the calculated size, parses every book and verifies byte equality across ten writer paths (40 cases).

The writer benchmark uses a scalar, an eight-item catalog and a 256-item catalog with nested details. Each runs in compact and pretty modes. All paths include writer construction, document generation and disposal on a reused, preallocated stream. FastXml uses a 4096-byte stack buffer. Compare the framework baseline with FastXml string input, UTF-8 literals and UTF-8 literals with SafeWrite. Each FastXml path runs with name validation enabled and disabled. A `Trusted` suffix identifies names checked in advance. The [runtime charts](writer-comparison.md) compare compact Samplelib output without a declaration against the previous writer. Setup validates the reference with an independent reader and checks FastXml bytes before timing.

Run all writer paths with the following command. Dry jobs validate the harness and cannot establish performance differences.

```sh
dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --filter '*WriterBenchmarks*' --job Dry
```

Implement benchmarks under benchmarks/FastXml.Benchmarks with a BenchmarkSwitcher entry point in Program.cs, MemoryDiagnoser and Release builds. Verify equivalent output and round trips before timing. Use the same XML settings, payloads, generated types, stream behavior and runtime settings for each comparison. Record deliberate differences in validation guarantees.

| Scenario | Comparisons |
| --- | --- |
| UTF-8 output | System.Xml.XmlWriter vs FastXmlWriter unchecked and SafeWrite, string vs pre-encoded spans |
| Serialization and deserialization | System.Xml.Serialization.XmlSerializer vs generated static and runtime paths, registered dispatch vs cache hits |
| Cold path | First use including mapping and generation, then repeated operations with the same type |
| Deployment | Same static consumer and workload under self-contained JIT and Native AOT, same RID and release profile |

Use tiny scalar, medium nested and large repeated documents with ASCII, Unicode and escape-heavy variants. Preallocate and reset the destination outside steady-state measurements. Include an end-to-end case with stream growth. Report mean, error, standard deviation, throughput, bytes allocated per operation, collections and ratios. Include a focused allocation regression test for the unchecked writer. Measure first use in fresh processes.

For deployment comparisons publish the same executable twice with PublishAot false and true into separate clean directories. Record SDK, runtime, CPU, OS, RID, commit, GC, trimming, globalization, symbols and tiered compilation. Report process startup, warmed throughput, allocations, executable bytes and total deployable bytes excluding debug symbols. Document unsupported combinations. Keep runtime emission out of the native executable.

Run `dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --filter '*' --memory --exporters json` or dispatch the Benchmarks workflow after it reaches main. Use clean dedicated hardware and repeated runs for decisions. Hosted runner results are exploratory. Attach sanitized summaries and raw results separately. Set numerical regression thresholds only after measuring variance.
