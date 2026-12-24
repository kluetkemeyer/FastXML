# FastXML performance on Windows x64

Static FastXml wrote all five documents faster than .NET XmlSerializer and allocated **0 managed bytes** per write on the reused stream. On the 512-book shelves, .NET read fastest. Static FastXml used about 28% fewer managed bytes per read there. Runtime generation helped the small book in both directions once cached, but its first operation cost more than either alternative.

![Mean write and read times for static and runtime generation relative to .NET](charts/serializer-time.svg)

## Warm serializers

Each cell gives **mean microseconds / managed bytes per document**. Compare columns within a row. The [61 case summaries](serializer-benchmarks.csv) include throughput, error, standard deviation, median, ratios, retained counts and GC rates. The [iteration records](benchmark-iterations.csv) include all five launches per case.

- **.NET** reuses a System.Xml.Serialization.XmlSerializer with compact UTF-8 settings.
- **Static** calls the source-generated serializer through FastStaticXmlSerializer.
- **Runtime** calls FastDynamicXmlSerializer on a matching unregistered type after generation. It uses cached delegates.
- **Registered** calls FastDynamicXmlSerializer with the static root. Registration wins, so both facades use the same generated instance.

### Write to a reused stream

| Payload | .NET | Static | Runtime | Registered |
| --- | ---: | ---: | ---: | ---: |
| Book | 0.540 / 7,888 | 0.193 / 0 | 0.264 / 0 | 0.189 / 0 |
| Shelf × 8 | 2.585 / 8,144 | 1.577 / 0 | 2.454 / 0 | 1.559 / 0 |
| 512 · ASCII | 113.734 / 34,392 | 64.129 / 0 | 110.091 / 0 | 63.715 / 0 |
| 512 · Unicode | 123.911 / 34,392 | 80.742 / 0 | 130.221 / 0 | 80.180 / 0 |
| 512 · Escaped | 115.186 / 34,392 | 82.858 / 0 | 131.632 / 0 | 81.698 / 0 |

The cached runtime writer took about 3% less time than .NET on the large ASCII shelf, but about 5% more with Unicode and 14% more with heavy escaping. Its allocation advantage held across all five reused destinations.

### Read from a reused stream

| Payload | .NET | Static | Runtime | Registered |
| --- | ---: | ---: | ---: | ---: |
| Book | 1.251 / 4,440 | 0.831 / 2,960 | 0.942 / 2,960 | 0.829 / 2,960 |
| Shelf × 8 | 5.068 / 10,196 | 4.946 / 7,611 | 6.111 / 7,659 | 4.981 / 7,611 |
| 512 · ASCII | 178.828 / 136,025 | 214.761 / 97,882 | 268.589 / 97,931 | 212.714 / 97,882 |
| 512 · Unicode | 185.689 / 136,193 | 222.044 / 97,881 | 276.400 / 97,931 | 218.506 / 97,881 |
| 512 · Escaped | 204.002 / 136,025 | 236.940 / 97,881 | 297.304 / 97,931 | 238.389 / 97,881 |

Both readers prohibit DTDs and external resolution and limit documents to 64 Mi characters. FastXml also enforces its [mapping and scalar limits](design.md#generated-mapping-profile). Timings include constructing the reader and returning a new graph.

### Write to a new expanding stream

| Payload | .NET | Static | Runtime |
| --- | ---: | ---: | ---: |
| Book | 0.558 / 8,232 | 0.212 / 344 | 0.290 / 344 |
| Shelf × 8 | 2.636 / 9,208 | 1.653 / 1,064 | 2.530 / 1,064 |
| 512 · ASCII | 146.854 / 225,050 | 69.595 / 127,136 | 118.191 / 127,136 |
| 512 · Unicode | 160.468 / 225,026 | 88.182 / 127,096 | 138.743 / 127,096 |
| 512 · Escaped | 152.894 / 225,098 | 88.559 / 127,136 | 139.632 / 127,136 |

These operations include creating, growing and disposing a MemoryStream. The destination alone changes the book result from 0 to 344 managed bytes for FastXml. Different write chunk sizes can trigger different capacity increases.

### Correctness and dispatch

The [book](../benchmarks/FastXml.Benchmarks/BookSerializerBenchmarks.cs) uses a fixed 96-byte UTF-8 reference with a decimal, Boolean, escaped ampersand and satellite emoji. The [shelf](../benchmarks/FastXml.Benchmarks/BookShelfSerializerBenchmarks.cs) has eight list entries, the fourth book shared as the featured object, and three section numbers (975 bytes). The [large variants](../benchmarks/FastXml.Benchmarks/LargeShelfSerializerBenchmarks.cs) repeat 512 entries with ASCII (51,837 bytes), Unicode (55,941) or escaped text (62,610). Text changes output length as well as encoding cost.

Setup verifies the reference structure, compares each output byte for byte and checks every mapped value through all four readers. It also checks each growing stream against the same bytes. Reused buffers reach capacity in setup. Timed calls include resetting the position or length. All results exclude file and network I/O.

The [eight-byte dispatch control](../benchmarks/FastXml.Benchmarks/SerializerDispatchBenchmarks.cs) uses a fixed test double. All paths allocated 0 B. These tiny mean times in ns isolate facade calls without XML mapping.

| Operation | Direct | Static | Registered dynamic |
| --- | ---: | ---: | ---: |
| Write | 4.29 | 4.74 | 4.51 |
| Read | 4.56 | 5.13 | 4.95 |

## First use

![Median time to write or read the first book](charts/serializer-cold.svg)

| Path | First write (ms) | Bytes | First read (ms) | Bytes |
| --- | ---: | ---: | ---: | ---: |
| .NET | 51.57 (50.76–52.86) | 331,560 | 56.52 (55.38–57.95) | 326,064 |
| Static | 17.31 (16.98–17.51) | 560 | 18.23 (17.94–18.69) | 14,200 |
| Runtime | 84.70 (83.56–85.49) | 135,288 | 86.54 (85.31–87.69) | 149,104 |

Each entry reports a **median (25th–75th percentile)** over 31 fresh processes per direction. Bytes are median managed allocations on the calling thread. The [probe](../benchmarks/FastXml.Benchmarks/BookSerializerProbe.cs) prepares the book, stream, settings and delegate before timing. The first call includes JIT work reached by that call, framework construction or runtime mapping and compilation where applicable. Static module registration can occur before timing. All outputs and read values are checked outside timing.

The [process records](serializer-probes.csv) also include 10,000 warmups and a 100,000-call batch in each process. Use BenchmarkDotNet above for sustained per-direction performance. Short batches can still include tiered compilation and run under a different power plan.

## Static JIT and Native AOT

| Profile | Launch to exit (ms) | Executable bytes | Total bytes | Files |
| --- | ---: | ---: | ---: | ---: |
| JIT | 91.80 (89.10–94.98) | 162,816 | 80,706,813 | 196 |
| Native AOT | 19.67 (18.74–20.43) | 5,817,344 | 5,882,993 | 4 |

Launch timing wraps process creation through exit with `--startup`, including runtime initialization and shutdown. It excludes XML work. Profile order reverses between rounds. Processes are fresh and OS file caches are left intact. The JIT executable is a small host with separate runtime files. Compare total deployment bytes, including XML documentation and excluding PDB files.

![Median round-trip time after short and extended warmup](charts/deployment-time.svg)

| Model | Warmups | JIT µs | B/pair | Pairs/s | AOT µs | B/pair | Pairs/s |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Book | 10,000 | 11.89 (11.51–12.04) | 2,945 | 84,112 | 3.51 (3.45–3.53) | 2,944 | 284,965 |
| Book | 300,000 | 2.59 (2.55–2.64) | 3,019 | 385,682 | 3.46 (3.42–3.49) | 2,944 | 288,635 |
| BookShelf | 10,000 | 9.42 (9.09–9.58) | 4,771 | 106,157 | 9.79 (9.69–9.88) | 4,766 | 102,122 |
| BookShelf | 300,000 | 6.79 (6.74–6.85) | 4,766 | 147,337 | 9.78 (9.71–9.86) | 4,766 | 102,209 |

Each cell in µs reports the median (25th–75th percentile) of 31 process averages. Throughput is the reciprocal of the median. Each process runs [smoke checks](../tests/FastXml.AotSmoke/Program.cs), then times 100,000 write/read pairs per model with changing IDs, a reused buffer and an ID checksum. The book runs first, followed by a shelf with two entries, a shared featured book and three section numbers. Each warmup length gets a new process. The shelf can benefit from earlier book work. This workload differs from the eight-entry serializer comparison.

**Warmup changes the ranking.** After 10,000 warmups Native AOT led on the book. After 300,000, JIT took 25% less time per book and 31% less per shelf than AOT. The short run does not establish sustained JIT throughput. This experiment varies warmup length without isolating tiering, GC or CPU frequency effects. Native AOT reduced median launch-to-exit time by 79% and deployment bytes by 93%. The first recorded JIT launch took 878 ms and remains in the raw data.

Both win-x64 Release deployments use the same static-only consumer and .NET 10.0.14 packs. The JIT publish is self-contained, untrimmed, with default tiering. Native AOT uses trimming and has no JIT. Both use default globalization, workstation GC and separate debug symbols. The native run requires dynamic code support to be absent. Runtime generation depends on dynamic code and preserved metadata and is excluded from this deployment comparison.

## Writer results

| Workload | .NET XmlWriter | FastXml strings | FastXml UTF-8 | UTF-8 trusted |
| --- | ---: | ---: | ---: | ---: |
| [Scalar](writer-benchmarks.md), ns | 277.30 | 72.56 | 55.46 | 51.71 |
| [256 items](writer-benchmarks.md), µs | 43.74 | 57.03 | 41.02 | 35.04 |
| [50 MB catalog](book-catalog-benchmarks.md), ms | 71.85 | 74.98 | 63.38 | 42.99 |
| [30 MB Samplelib](samplelib-benchmarks.md), ms | 107.42 | 129.50 | 87.23 | 66.55 |

Compact layout with SafeWrite off. The first two include a declaration. Catalog and Samplelib omit it. UTF-8 encoding of literals or prepared events is outside timing. Only trust prevalidated names. See the [Samplelib charts](writer-comparison.md) for all large sizes and SafeWrite. The catalog formats typed IDs during generation. Using buffered IDs reduced .NET allocations from 11,345,928 to 7,328 B per compact catalog.

## Reproduction

Measured on 2026-12-24 with product sources at `e13fcbc` and the benchmark harness in this revision. Windows 11 x64 (10.0.26300.10253), Intel Core i9-12900K, 16 physical cores, 24 logical processors, SDK 10.0.402. Framework-dependent runs used .NET 10.0.13 x64 RyuJIT. BenchmarkDotNet 0.15.8 reported concurrent workstation GC and selected High performance. Standalone probes and Samplelib used the original Power saver plan. Suites ran sequentially. This is one machine with no CPU affinity or thermal control.

Use a clean checkout with only one benchmark project under the solution root. Start in the repository root with PowerShell 7, Python 3.12 and the Windows Native AOT toolchain.

```powershell
pwsh ./eng/verify.ps1
$project = 'benchmarks/FastXml.Benchmarks'
dotnet run -c Release --no-build --project $project -- --filter '*WriterBenchmarks*' '*BookCatalogBenchmarks*' --launchCount 3 --warmupCount 5 --iterationCount 12 --exporters json
dotnet run -c Release --no-build --project $project -- --filter '*Serializer*' --launchCount 5 --warmupCount 6 --iterationCount 15 --exporters json
foreach ($i in 1..7) {
    dotnet benchmarks/FastXml.Benchmarks/bin/Release/net10.0/FastXml.Benchmarks.dll --samplelib > "artifacts/sample$i.csv"
    if ($LASTEXITCODE) { throw 'Corpus validation failed' }
}
```

Expect 42 [writer](writer-benchmarks.csv), 40 [catalog](book-catalog-benchmarks.csv) and 61 [serializer and dispatch](serializer-benchmarks.csv) cases. The [corpus CSV](samplelib-benchmarks.csv) has 792 cases with seven process medians, each based on five batches. Each pass validated 22 documents and rejected three malformed controls.

The BenchmarkDotNet summaries use the JSON Statistics mean, standard deviation, median and 99.9% confidence interval half-width (Error). Ratios divide means by the matching .NET or direct control. Operations/s use the reciprocal mean in seconds. GC counts are per 1,000 operations. [Raw iterations](benchmark-iterations.csv) store Workload/Actual elapsed nanoseconds per launch before overhead correction and filtering. Divide by the operations column for raw per-operation time. Writer runs have 12 samples per launch and leave columns 13–15 empty. BenchmarkDotNet flagged multimodal distributions in some writer and large shelf cases. Avoid interpreting small differences as stable regression thresholds.

Publish into new directories. First restore and publish using the locked native RID profile. Reuse those exact restored assets for the self-contained JIT publish with AOT disabled. Keep this order so a normal solution restore does not replace the RID assets.

```powershell
dotnet publish tests/FastXml.AotSmoke -c Release -p:FastXmlSmokeRid=win-x64 -p:TrimmerSingleWarn=false -p:IlcTreatWarningsAsErrors=true -p:RestoreLockedMode=true -o artifacts/comparison/aot
dotnet publish tests/FastXml.AotSmoke -c Release -p:FastXmlSmokeRid=win-x64 -p:PublishAot=false -p:SelfContained=true --no-restore -o artifacts/comparison/jit
python ./eng/measure-probes.py artifacts/comparison 31
foreach ($profile in 'jit','aot') {
    Get-ChildItem "artifacts/comparison/$profile" -Recurse -File -Exclude *.pdb | Measure-Object Length -Sum
}
```

The [probe runner](../eng/measure-probes.py) requires a fresh output CSV and records startup, pair timings and book probes in `artifacts/comparison/probes.csv`. Use inclusive quartiles and medians across rounds. The allocation counter covers only the calling thread and excludes unmanaged memory, working set and stack space.
