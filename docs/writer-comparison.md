# FastXml runtime before and after the writer changes

All comparisons use **compact output without an XML declaration**. Times include constructing the writer, writing one complete document to a reused memory stream and disposing the writer. Lower is faster.

## Samplelib record sets

These charts retain the historical `759f8ea` measurements as context and show the new series on `e13fcbc`. For a controlled comparison use the three current lines within each chart. The old run used one process on December 23, 2026. The new points are medians across seven processes on December 24. Each process measured five warm batches.

The .NET baseline takes strings. UTF-8 paths exclude encoding in advance. Trusted names require caller validation. SafeWrite changes only FastXml structural checks. Scales vary by chart. Labels give milliseconds at 30 MB.

### UTF-8 with SafeWrite off

![UTF-8, SafeWrite off](charts/fast-utf8.svg)

### Strings with SafeWrite off

![Strings, SafeWrite off](charts/fast-strings.svg)

### UTF-8 with SafeWrite on

![UTF-8, SafeWrite on](charts/safe-utf8.svg)

### Strings with SafeWrite on

![Strings, SafeWrite on](charts/safe-strings.svg)


## Generated 50 MB book catalog

See the [current catalog results](book-catalog-benchmarks.md) for all layouts, including the framework control with buffered IDs. The [historical comparison](https://github.com/kluetkemeyer/FastXML/blob/e13fcbc/docs/writer-comparison.md) used shorter runs.

## Reproduction

The [previous chart data](samplelib-previous.csv) contains the 25 matching rows from the original run. The [current results](samplelib-benchmarks.csv) include all 792 cases. Regenerate the SVGs from the repository root.

```powershell
pwsh ./eng/plot-writer.ps1
```
