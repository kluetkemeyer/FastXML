# FastXml runtime before and after the writer changes

All comparisons use **compact output without an XML declaration**. Times include constructing the writer, writing one complete document to a reused memory stream and disposing the writer. Lower is faster.

## Samplelib record sets

At 30 MB with UTF-8 input and SafeWrite off, the previous writer took **175.05 ms**. The new writer took **93.04 ms** with name checks and **66.89 ms** with trusted names. The .NET baseline took **106.75 ms**. With strings and the same settings, .NET was faster than either new FastXml variant. Use the chart that matches the representation already available to your application.

- **Previous FastXml** uses the original name validation at `759f8ea`.
- **New · names checked** uses the optimized writer at `4c5be7a` with the default `ValidateNames = true`.
- **New · names trusted** uses the same writer with `ValidateNames = false`. The caller must guarantee valid, correctly encoded element and attribute names. See the [contract](design.md#utf-8-writer).
- **.NET XmlWriter** uses the framework writer with standard validation and string inputs in the new run. SafeWrite settings affect FastXml only.

Each point is the median of five warm batches. The horizontal axis uses the input file size labels. The lines connect measured points and the vertical scales vary. Labels on the right give milliseconds at 30 MB.

### UTF-8 with SafeWrite off

![UTF-8, SafeWrite off. At 30 MB, previous FastXml 175.05 ms, .NET 106.75 ms, new checked 93.04 ms and trusted 66.89 ms.](charts/fast-utf8.svg)

### Strings with SafeWrite off

![Strings, SafeWrite off. At 30 MB, previous FastXml 186.58 ms, .NET 106.75 ms, new checked 126.60 ms and trusted 114.42 ms.](charts/fast-strings.svg)

### UTF-8 with SafeWrite on

![UTF-8, SafeWrite on. At 30 MB, previous FastXml 215.06 ms, .NET 106.75 ms, new checked 117.90 ms and trusted 90.02 ms.](charts/safe-utf8.svg)

### Strings with SafeWrite on

![Strings, SafeWrite on. At 30 MB, previous FastXml 248.60 ms, .NET 106.75 ms, new checked 173.03 ms and trusted 163.95 ms.](charts/safe-strings.svg)

## Generated 50 MB book catalog

The [catalog benchmark](book-catalog-benchmarks.md) writes 303,704 books directly, including integer formatting. Each cell gives a BenchmarkDotNet **mean** in milliseconds for the same 50,000,074 output bytes. These measurements use a different workload and statistic from the charts.

| FastXml input | SafeWrite | Previous | New, checked | New, trusted | .NET typed ID | .NET buffered ID |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| UTF-8 | off | 99.86 | 60.09 | 44.53 | 71.85 | 69.07 |
| Strings | off | 106.82 | 75.01 | 71.25 | 71.85 | 69.07 |
| UTF-8 | on | 121.32 | 79.91 | 59.08 | 71.85 | 69.07 |
| Strings | on | 132.27 | 95.24 | 89.56 | 71.85 | 69.07 |

## Reproduction and limits

Use separate clean checkouts of `759f8ea` and `4c5be7a` on the same host. Run the [Samplelib commands](samplelib-benchmarks.md#reproduce-locally) in each and save the two CSV files. The [previous chart data](samplelib-previous.csv) contains the 25 matching rows from the full old run. The [new results](samplelib-benchmarks.csv) include all 792 cases. To regenerate the SVGs with the recorded data, run this from the repository root.

```powershell
pwsh ./eng/plot-writer.ps1
```

Pass `-Previous ./old.csv -Current ./new.csv -Destination ./artifacts/charts` to plot fresh runs. For the catalog, use the [catalog command](book-catalog-benchmarks.md#reproduction) at each revision and compare the compact rows without a declaration. The previous run restricted both layout parameters to false in a temporary copy. Its .NET means were 72.77 ms for typed IDs and 69.84 ms for buffered IDs.

The old and new measurements ran sequentially on the same machine on 2026-12-23. The .NET control times below show how much results can vary across processes. Host load, warmup and case order can affect both runs. The difference between the two new lines isolates the name setting more closely than a comparison across revisions.

| Samplelib input | .NET in previous run | .NET in new run |
| --- | ---: | ---: |
| 5 MB | 23.93 ms | 18.01 ms |
| 10 MB | 40.48 ms | 39.10 ms |
| 15 MB | 69.35 ms | 53.85 ms |
| 20 MB | 81.15 ms | 76.00 ms |
| 30 MB | 122.21 ms | 106.75 ms |

The charts use the full corpus runs to keep the workload order comparable. An initial compact-only run on the old revision also showed substantial variation. Treat these numbers as observations on this host.
