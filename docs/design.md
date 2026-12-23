# Design constraints

These are requirements for future changes. API spellings other than the required names and entry points remain proposals. No serializer exists in the scaffold.

## Boundaries

| Project | Owns | Dependency boundary |
| --- | --- | --- |
| FastXml.Writer | UTF-8 output and optional structural checks | No serializer dependency |
| FastXml.Static | Static lookup, registration and shared serializer contracts | Writer only |
| FastXml.SourceGenerator | Compiler-time generation and diagnostics | Compiler host, no runtime reference from consumers |
| FastXml.RuntimeGenerator | Runtime mapping, generation and emission | Static contracts, no dependency on the dynamic facade |
| FastXml.Dynamic | Dispatch and concurrency-safe caching | Runtime generator and static contracts |

The runtime targets .NET 10 initially. The source generator targets .NET Standard 2.0 for compiler hosting. Connect it as an analyzer when implemented. Keep it out of the application's runtime dependency graph. Project boundaries do not determine package IDs. The writer and static projects enable AOT compatibility analysis. The smoke consumer references the static path only.

Use the namespace `FastXml` for public entry points. Names include `FastXmlWriter` and `FastXmlSerializer`. Keep static-only access distinct from the facade that can emit code. Avoid ambiguous public types across assemblies.

## UTF-8 writer

The [writer signatures](../src/FastXml.Writer/FastXmlWriter.cs) and [tests](../tests/FastXml.Tests/Writer) specify a proposed contract. The writer is a synchronous disposable ref struct. Pass it by reference to helpers. Only its settings have working defaults. Both zero-initialized and explicitly constructed options must behave identically.

| Option | Default | Proposed contract |
| --- | --- | --- |
| SafeWrite | false | Track nesting, a single root, valid names, unique attributes and attribute placement. Reject raw markup in this mode. |
| PrettyPrint | true | Use the supplied indentation level. Inline (-1) suppresses leading whitespace. Compact mode ignores depth. |
| WriteXmlDeclaration | true | Emit the XML 1.0 declaration with utf-8 encoding, without a BOM. |
| IndentSize | 2 | Nonnegative count of characters per level. Zero retains line breaks. |
| IndentCharacter | space | Space or tab. |
| NewLine | LF | LF, CRLF or CR between formatted nodes, never a trailing newline. |

Use XML 1.0 character rules. Reject invalid encodings, tokens and formatting settings with argument exceptions. Escape text and attributes in both modes. Keep significant whitespace intact across parsing. A pending start tag accepts attributes and becomes a short empty tag on immediate close. SafeWrite must check the supplied name before emitting even a short tag. Invalid structural operations throw InvalidOperationException. After an error, dispose the writer and discard the partial output.

The caller owns the writable stream and any supplied nonempty scratch buffer. Flush forwards buffered data and flushes the stream. Complete validates the final state in safe mode and ends writing. Dispose drains remaining output without repairing open elements or closing the stream. It must tolerate repeat calls. Later writes throw ObjectDisposedException. A pool ownership strategy for accidental struct copies remains open until implementation.

- Optimize for sequential writes to a caller-supplied Stream. Compatibility with System.Xml.XmlWriter is optional. No encoding selector. Offer string and UTF-8 ReadOnlySpan<byte> overloads for text, including names and values. Avoid intermediate strings, transcoding already encoded content, boxing and per-write allocations.
- In the default path the caller supplies the name again at each end tag. Do not retain open element names or a tree. Callers own nesting correctness. Always distinguish escaped text, attribute values and markup. Define malformed UTF-8, surrogate and illegal XML character behavior before exposing the API.
- Target zero managed allocations beyond destination storage for ordinary unchecked writes. Measure construction, first write and steady-state separately. No hidden amortization of per-document allocations. Document scratch-buffer limits, stream ownership, flushing and behavior after a failed write.
- SafeWrite is optional. Track the open path and validate the supplied end name before emitting it. Reject mismatches, underflow and unfinished documents with documented exceptions. Define whether failures allow recovery. Validate names, attribute phase and root count to the extent claimed by the contract.
- Bound stack use. Consider pooled buffers for deep paths, with explicit ownership, clearing and release on all exit paths. Never retain a caller's span after a call. Separate cold pool cost from repeated calls. Generated serializers may disable SafeWrite once tests and generation invariants demonstrate balanced output.

## Serialization

Use metadata from `System.Xml.Serialization`. Product code and generated code must never delegate to `System.Xml.Serialization.XmlSerializer`. That implementation is allowed as a test oracle and benchmark baseline. Share a documented mapping contract between build-time symbols and runtime reflection. Decide how mappings are shared before introducing a shared assembly.

Track support per attribute and direction. Start with XmlRoot, XmlType, XmlElement, XmlAttribute and XmlIgnore. Plan coverage for XmlArray, XmlArrayItem, XmlText, XmlEnum, XmlInclude, namespaces, nullability, ordering and derived types. Unsupported or conflicting contracts need actionable diagnostics and tests. Never silently discard data.

- **Build time** — Select types explicitly using assembly or type markers. Generate deterministic serializers, deserializers and registration in the consumer assembly. Diagnose duplicates and inaccessible or invalid members. Resolve registered T through a central typed API. Unknown T fails clearly. No runtime emission, scanning assemblies or reflection fallback on the static path. Verify a trimmed Native AOT consumer from a clean publish.
- **Runtime generation** — Given T, inspect the mapping once, generate optimized read and write code, and emit the implementation. Keep reflection and code generation off the steady-state path. Explicitly mark APIs that require dynamic code or unreferenced members. Decide on emission technology after a focused prototype is authorized.
- **Dynamic dispatch** — Both `Serialize<T>(Stream stream, T value)` and `Deserialize<T>(Stream stream)` resolve the static registration first. Create an instance from it when available. Otherwise reuse an existing generated implementation or generate and atomically publish one per type. Concurrent first use must perform generation once. Keep stream and request state isolated. Specify failure caching, retry, recursion and collectible assembly lifetime before implementation. Define registration freeze or late-registration precedence.
- **Read path** — Select a safe streaming reader independently of the writer. Specify namespace resolution, missing and unknown members, encoding, nulls, error locations, resource limits and stream ownership. Apply [security requirements](../SECURITY.md). Include short reads and non-seekable streams.

Record each cross-cutting decision with its context, alternatives, consequences and a verification case before freezing a public API.
