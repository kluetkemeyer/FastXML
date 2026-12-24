# Test and performance plan

This document defines acceptance cases. Verification runs the writer tests against FastXmlWriter, the [serializer API tests](../tests/FastXml.Tests/Serialization) against the registered dispatch paths and the [mapping examples](../tests/FastXml.Tests/Mapping) against the .NET reference serializer.

## Mapping examples

The [contract](mapping-contract.md) distinguishes reference behavior from FastXML acceptance criteria. Run the reference suite with `dotnet test tests/FastXml.Tests -c Release --filter FullyQualifiedName~Mapping`.

| Test group | Focus |
| --- | --- |
| MemberMappingTests | Discovery, root and type names, roles, namespaces and order |
| ScalarMappingTests | Closed scalar types, culture, boundaries and lexical forms |
| PresenceMappingTests | Missing, empty, zero, nil and initialized values |
| CollectionMappingTests | Flat and wrapped sequences, nested generics and a namespaced order |
| InheritanceMappingTests | Base members, overrides, abstract roots, named choices and heterogeneous arrays |
| InvalidMappingTests | One invalid declaration per model, finite recursion and instance cycles |
| InputMappingTests | Conversion failures, invalid documents, unknown content and duplicate singletons |

The [generated member tests](../tests/FastXml.Tests/Serialization/GeneratedMemberTests.cs) cross-read public struct fields, nested values, namespace resets, same-name alternatives and inherited order. The [diagnostic tests](../tests/FastXml.Tests/Serialization/GeneratorDiagnosticTests.cs) compile invalid declarations and require FXM001 with a source location.

The [generator model tests](../tests/FastXml.Tests/Serialization/GeneratorModelTests.cs) compile and load synthetic consumers for partial, nested, polymorphic, recursive and generic models. [CrossRead](../tests/FastXml.Tests/Serialization/GeneratedMappingFixture.cs) checks FastXML output with the .NET XmlSerializer and reads .NET output with FastStaticXmlSerializer. It compares both writers against independent XML and exercises the generated reader with one-byte reads.

The [incremental tests](../tests/FastXml.Tests/Serialization/GeneratorIncrementalTests.cs) reuse one Roslyn driver across edits to members, referenced types and assembly markers. They verify cached output for identical input, stable source for an independent root, and recovery after an invalid edit. The generator observes the whole compilation, so unchanged source after an edit does not imply per-root caching.

## Correctness matrix

The [dynamic contract suite](../tests/FastXml.Dynamic.Tests) replays the mapping reference and generated serializer cases through the dynamic entry point, including invalid runtime metadata. Its separate test assembly has no source-generator reference or registration markers, so even framework model types exercise runtime generation. Run it with `dotnet test tests/FastXml.Dynamic.Tests -c Release`. The normal verification script includes this suite. Cache tests require one attempt per cold root, zero for registered roots, reuse after success or failure, and collectible model unloading. Source-generator diagnostics, source stability and incremental compilation remain covered by the static suite.

The [Specified tests](../tests/FastXml.Tests/Serialization/SpecifiedTests.cs) compare both writers with independent XML and inspect the deserialized flags in both directions. The [small models](../tests/FastXml.Tests/Mapping/SpecifiedModels.cs) isolate member roles, missing values, nil, collections, inheritance, setter order and read-only flags. The generator tests compile the public field pattern used by schema tools. The native position check exercises both a supplied row and a suppressed row.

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

Run `pwsh ./eng/aot.ps1` with a native toolchain. The [smoke consumer](../tests/FastXml.AotSmoke/Program.cs) relies on generated registration of [Book](../tests/Fixtures/Book.cs), checks exact bytes and deserialized fields for two documents and rejects an unknown type. It also round-trips a [shelf](../tests/Fixtures/BookShelf.cs) with a featured book, two list entries and a flat array. The [catalog](../tests/FastXml.AotSmoke/Catalog.cs) checks an abstract publication, two different named collection alternatives, an enum token, a nullable number and a Base64 payload in the same native process. The [position fixture](../tests/FastXml.AotSmoke/Position.cs) checks mutable struct assignment with reversed declaration order and three qualified names. The script requires a native process. Its FastXml runtime dependencies are FastXml.Static and FastXml.Writer. The source generator is an analyzer reference.

The normal solution restore uses `packages.lock.json`. The executable scopes native publishing to `FastXmlSmokeRid` and uses separate `packages.aot.<rid>.lock.json` files for win-x64 and linux-x64. For an intentional toolchain update, review the native pack version in Directory.Packages.props, run `dotnet restore tests/FastXml.AotSmoke -p:FastXmlSmokeRid=<rid> --configfile NuGet.Config` for each RID and inspect both lock diffs. CI runs the Linux executable.

## NuGet packages

From a clean product tree run `pwsh ./eng/pack.ps1 -Native -CheckRemote` with the pinned SDK and
native toolchain. Each run creates a fresh feed and package cache under `artifacts/packages/<run>/`.
Use the printed feed directory as a local NuGet source. For example, from a .NET 10 console project
outside the repository run `dotnet add package FastXml.Static --version 0.1.0-preview.1 --source <feed>`.

The script restores the locked solution, builds Release and checks all four MIT packages and their
portable symbol archives. It checks every tracked source checksum in the shipped PDBs. The compiler
receives an explicit Source Link map because the SDK GitHub provider rejects SHA-256 Git IDs.
`-CheckRemote` also fetches one source per assembly at HEAD and compares its checksum. Omit that
switch for local commits or synthetic PR merge revisions unavailable on GitHub.

Isolated consumers install Writer, Dynamic and Static through NuGet. They exercise output, runtime
generation and the static smoke fixtures. The API check compares runtime signatures with the reviewed
snapshot. Inspect the candidate PublicApi.txt in the run directory on a mismatch. Review attributes,
inheritance and behavior separately. The optional `-Native` switch publishes and runs the static
consumer as native code. Run both switches before release approval.

Confirm package name ownership, version, API review, CI results and performance evidence before
approving a release. Package validation also runs `eng/packages/test-staging.ps1` against the
generated feed. It checks group membership, missing symbols, delayed indexing and conflicting
public archives offline. Only the protected [Stage job](releasing.md) uploads to private staging.

## Measurements

See the [performance report](performance.md) for all measurements, raw iterations and deployment commands.

### Generated serializer

The [book](../benchmarks/FastXml.Benchmarks/BookSerializerBenchmarks.cs) and [shelf](../benchmarks/FastXml.Benchmarks/BookShelfSerializerBenchmarks.cs) benchmarks compare compact UTF-8 output and reads with a warmed framework serializer. The shelf contains eight list entries, one shared featured book and three section numbers. Setup checks exact bytes and cross-reads every writer's output. The Dynamic methods measure a registered hit. Runtime methods exercise the unregistered twins from the dynamic test suite. The [large shelf](../benchmarks/FastXml.Benchmarks/LargeShelfSerializerBenchmarks.cs) repeats 512 books with ASCII, Unicode or escape-heavy titles. Grow methods include a new expanding stream per write. The framework reader and generated reader both prohibit DTDs. FastXml additionally enforces strict member matching and scalar limits.

The [scaling shelf](../benchmarks/FastXml.Benchmarks/ScalingShelfBenchmarks.cs) uses the ASCII titles with 5,000, 50,000 and 500,000 books. Filter to reads for large-document comparisons. Setup also materializes the reference XML and multiple graphs, so allow additional memory beyond the measured read. Compare the same job on both revisions and keep the benchmark fixture identical. The [buffer tests](../tests/FastXml.Tests/Serialization/ScalarBufferTests.cs) count character pool events on the calling thread, including failures and synchronous reentry.

For each smoke model the console benchmark times 100,000 generated write/read pairs after 10,000 warmups with changing IDs, a preallocated destination and a checksum. The allocation counter covers both directions and the returned model. Add `--extended` to `--benchmark` for 300,000 warmups per model. The `--startup` option exits at entry before the smoke checks. Treat a single console run as a smoke measurement. Use matched deployment settings and multiple runs for JIT versus native comparisons.

```sh
dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --filter '*ScalingShelfBenchmarks*Read*' --job Short
dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --filter '*Book*SerializerBenchmarks*' --job Short
dotnet run -c Release --project tests/FastXml.AotSmoke -- --benchmark
pwsh ./eng/aot.ps1 -Benchmark
```

### Runtime first use

Run the [book probe](../benchmarks/FastXml.Benchmarks/BookSerializerProbe.cs) in a fresh process for each direction. Select `--framework`, `--static` or `--runtime`. The probe links both book fixtures, checks independent UTF-8 bytes and model values, then measures 100,000 calls after 10,000 warmups. The first call includes one operation, JIT work and any runtime mapping or framework construction. Timings exclude process startup, stream construction, fixture preparation and validation. Each iteration resets a preallocated stream. The allocation counter covers managed allocations on the calling thread, including returned models. Repeat each command in separate processes and treat the results as smoke measurements.

```sh
dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --runtime read
dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --runtime write
```

### Serializer dispatch probe

The [dispatch benchmarks](../benchmarks/FastXml.Benchmarks/SerializerDispatchBenchmarks.cs) isolate call overhead by comparing a direct test-double call with both registered facades. Setup validates the same eight bytes and cross-reads every output.

```sh
dotnet run -c Release --project benchmarks/FastXml.Benchmarks -- --filter '*SerializerDispatchBenchmarks*' --job Short
```

### Writer measurements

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
