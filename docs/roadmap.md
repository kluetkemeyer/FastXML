# Work plan

The foundation contains tooling and specifications only. Each future item needs an explicit scope, tests from the [quality plan](quality.md) and review against the [design](design.md). Split large items into independently verifiable pull requests.

| Item | Depends on | Completion evidence |
| --- | --- | --- |
| 01 · Writer contract | Foundation | Decide XML version, escaping, invalid input, ownership, failure semantics and allocation measurement boundaries. Review API surface. |
| 02 · UTF-8 writer | 01 | Explicit close names, both input forms, byte tests, independent parse and allocation evidence vs .NET. |
| 03 · SafeWrite | 02 | Structural failure matrix, bounded storage, cleanup and measured incremental cost. |
| 04 · [Mapping and input contract](mapping-contract.md) | Foundation | Attribute support table, reader security limits, streaming behavior, diagnostics and [reference fixtures](../tests/FastXml.Tests/Mapping). |
| 05 · Static generation | 02, 04 | Explicit registration, generated read/write round trips, unknown-type rejection, native smoke execution with no dynamic reference. |
| 06 · Runtime generation | 02, 04 | Per-type generated readers and writers, differential results and isolated cold cost. |
| 07 · Dynamic facade | 05, 06 | Registration precedence, contention tests, warm cache reuse and documented failure policy. |
| 08 · [Performance report](performance.md) | 03, 07 | Reproducible .NET comparison, static JIT vs AOT timing, allocations and deployment sizes. |
| 09 · Package readiness | 08 | Approved package split, public API baseline, source navigation, consumer install tests, versioning and separate release approval. |

For a new item, use the GitHub work-item template. Link its PR, record decisions in the design, and update completion evidence only when the checks have actually run.
