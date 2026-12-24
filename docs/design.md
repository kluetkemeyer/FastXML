# Design constraints

The writer and serializer entry points have executable contracts. Both generators support the mapping profile below.

## Boundaries

| Project | Owns | Dependency boundary |
| --- | --- | --- |
| FastXml.Writer | UTF-8 output and optional structural checks | No serializer dependency |
| FastXml.Static | Static lookup, registration and shared serializer contracts | Writer only |
| FastXml.SourceGenerator | Compiler-time generation and diagnostics | Compiler host, no runtime reference from consumers |
| FastXml.RuntimeGenerator | Runtime mapping, generation and emission | Static contracts, no dependency on the dynamic facade |
| FastXml.Dynamic | Dispatch and concurrency-safe caching | Runtime generator and static contracts |

The runtime targets .NET 10 initially. The source generator targets .NET Standard 2.0 for compiler hosting. Connect it as an analyzer. Keep it out of the application's runtime dependency graph. Project boundaries do not determine package IDs. The writer and static projects enable AOT compatibility analysis. The smoke consumer references the static path only.

The public entry points in `FastXml` are `FastXmlWriter`, `FastStaticXmlSerializer` and `FastDynamicXmlSerializer`. The two serializer classes have distinct names so a consumer can reference both assemblies.

## NuGet package boundaries

The preview uses four package IDs and keeps the existing assembly names.

| Package | Contents | Exact dependency |
| --- | --- | --- |
| FastXml.Writer | FastXml.Writer.dll | None |
| FastXml.Core | FastXml.Static.dll with the registry and generated-code contracts | FastXml.Writer |
| FastXml.Static | FastXml.SourceGenerator.dll under analyzers/dotnet/cs | FastXml.Core |
| FastXml.Dynamic | FastXml.Dynamic.dll and FastXml.RuntimeGenerator.dll | FastXml.Core |

Reference FastXml.Static directly in every C# project that generates serializers. Both entry points
share the same runtime registry when installed together. Dynamic-only projects avoid the compiler plugin.
Roslyn stays in the compiler host. The [runtime API snapshot](../eng/packages/PublicApi.txt) includes
the protected surface used by generated serializers. Review changes to generated calls alongside this snapshot.

All four packages share a SemVer version and pin internal dependencies for the preview. Increment the
prerelease number for each distributed build. Review compatibility before 1.0 and reserve breaking changes
after 1.0 for major versions. Packaging changes neither XML behavior nor runtime allocations.

## UTF-8 writer

The [writer signatures](../src/FastXml.Writer/FastXmlWriter.cs) and [tests](../tests/FastXml.Tests/Writer) define the contract. The writer is a synchronous disposable ref struct. Construct it with a writable stream and pass it by reference to helpers. Zero-initialized and explicitly constructed options behave identically.

| Option | Default | Behavior |
| --- | --- | --- |
| SafeWrite | false | Track nesting, a single root, matching end tags, unique attributes and attribute placement. Reject raw markup in this mode. |
| ValidateNames | true | Check element and attribute names against the XML 1.0 Name production, including explicit end names. Independent of SafeWrite. |
| PrettyPrint | true | Use the supplied indentation level. Inline (-1) suppresses leading whitespace. Compact mode ignores depth. |
| WriteXmlDeclaration | true | Emit the XML 1.0 declaration with utf-8 encoding, without a BOM. |
| IndentSize | 2 | Nonnegative count of characters per level. Zero retains line breaks. |
| IndentCharacter | space | Space or tab. |
| NewLine | LF | LF, CRLF or CR between formatted nodes, never a trailing newline. |

Use XML 1.0 character rules. Reject invalid encodings, tokens and formatting settings with argument exceptions. Escape text and attributes in both modes. Keep significant whitespace intact across parsing. A pending start tag accepts attributes and becomes a short empty tag on immediate close. SafeWrite must check the supplied name before emitting even a short tag. Invalid structural operations throw InvalidOperationException. After an error, dispose the writer and discard the partial output.

The caller owns the writable stream and any supplied nonempty scratch buffer. Flush forwards buffered data and flushes the stream. Complete validates the final state in safe mode, drains output and ends writing. Dispose drains remaining output without repairing open elements or closing the stream. It tolerates repeat calls. Later writes throw ObjectDisposedException. Failed stream writes are never retried during disposal because a prefix may already have reached the destination.

Keep `ValidateNames` enabled for dynamic names. A generated serializer can set it to false after verifying every element and attribute name and its encoding during generation. The caller then guarantees nonempty, valid XML names in the supplied encoding. Untrusted input can inject markup or corrupt the document even with SafeWrite enabled. Processing instruction targets always undergo name and reserved-target checks.

Both modes require a pending tag for attributes and reject malformed character data. SafeWrite compares qualified names literally, including any prefix. Namespace binding and uniqueness by expanded name remain the caller's responsibility. In unchecked mode the caller controls root count and nesting, including the names supplied for closing tags. Only pass trusted markup to WriteRaw.

### Storage and formatting

- The caller-buffer path supports even a one-byte buffer. Larger runs can bypass it. Without a supplied buffer the writer allocates 4096 bytes of scratch storage. Writer-lifetime buffers stay outside the pool so an accidental struct copy cannot return them twice. Copies still share mutable storage and are unsupported.
- SafeWrite adds a managed UTF-8 buffer and offsets for the open path and the pending attribute list. Closing a tag or finishing its attributes reclaims the corresponding suffix. Capacity grows with peak demand and disposal drops the writer's reference. Stack usage is independent of depth. The unchecked path retains no names.
- The name scanner accepts ASCII letters directly and applies XML scalar rules to the remaining characters. A shared `SearchValues<byte>` table is initialized once for printable ASCII content safe in both text and attributes. Other runs use the full character and escaping checks. Single markup bytes go directly into the scratch buffer.
- Strings are encoded in bounded chunks. Generic values use invariant UTF-8 formatting, round-trip date and time formats and XML infinity spellings. Values above 128 bytes use temporary pooled storage cleared and returned within the call. A formatter that cannot fit in 16 MiB causes an argument exception. The allocation test covers warmed unchecked lifetimes with caller storage and a preallocated destination.

- Optimize for sequential writes to a caller-supplied Stream. Compatibility with System.Xml.XmlWriter is optional. No encoding selector. Offer string and UTF-8 ReadOnlySpan<byte> overloads for text, including names and values. Avoid intermediate strings, transcoding already encoded content, boxing and per-write allocations.
- In the default path the caller supplies the name again at each end tag. Do not retain open element names or a tree. Callers own nesting correctness. Always distinguish escaped text, attribute values and markup. Define malformed UTF-8, surrogate and illegal XML character behavior before exposing the API.
- Target zero managed allocations beyond destination storage for ordinary unchecked writes. Measure construction, first write and steady-state separately. No hidden amortization of per-document allocations. Document scratch-buffer limits, stream ownership, flushing and behavior after a failed write.
- SafeWrite is optional. Track the open path and validate the supplied end name before emitting it. Reject mismatches, underflow and unfinished documents with documented exceptions. Define whether failures allow recovery. Validate names, attribute phase and root count to the extent claimed by the contract.
- Bound stack use. Consider pooled buffers for deep paths, with explicit ownership, clearing and release on all exit paths. Never retain a caller's span after a call. Separate cold pool cost from repeated calls. Generated serializers may disable SafeWrite once tests and generation invariants demonstrate balanced output.

## Serialization

Both static classes expose `void Serialize<T>(Stream stream, T value, FastXmlSerializerOptions options = default)` and `T Deserialize<T>(Stream stream)`. The caller owns the stream. The declared type selects the serializer. Both entry points reject a null stream before resolution.

`FastXml.Static` owns the immutable options. Zero initialization forwards the writer's defaults for `PrettyPrint`, `WriteXmlDeclaration`, `IndentSize`, `IndentCharacter` and `NewLine`. Validation and structural checks remain library decisions. The assembly-level `FastXmlSerializableAttribute` selects a root for the analyzer. A module initializer registers the generated serializer when the consuming module loads.

The `FastXml.Generation` namespace exposes `IFastXmlSerializer<T>` and `FastXmlSerializerRegistry.Register<T>` to code in consuming assemblies. Registration publishes one thread-safe instance per closed type. A competing registration throws `FastXmlSerializationException` and preserves the first instance. Each call checks the slot again, so later registration takes precedence on subsequent calls. The static facade rejects missing entries with the same exception type. The dynamic facade resolves missing entries through its own cache.

### Generated mapping profile

The [source generator](../src/FastXml.SourceGenerator) reads assembly markers and discovers reachable public classes and mutable structs. Concrete classes require a public parameterless constructor. Abstract declarations require a concrete choice. Each root has its own graph. The generator assigns an index before visiting a model's members so repeated and recursive references share a mapping. Only marked roots register. Declare each root in one assembly only. The [shared mapping source](../src/FastXml.Shared/Mapping) keeps names, roles, collection shapes and conversions independent of compiler symbols. FXM001 reports invalid declarations and duplicate registrations.

- Map writable public properties and mutable fields. Plain base members precede derived ones and overrides reuse their slot. Honor XmlIgnore, XmlRoot, XmlType names, XmlElement and XmlAttribute. A single scalar XmlText can coexist with attributes. Supported scalars are string, bool, decimal, signed and unsigned 8/16/32/64-bit integers, float, double, Guid, DateTime, DateTimeOffset, byte arrays as Base64 and non-flags enums. XmlEnum supplies explicit tokens. Nullable scalar elements and items preserve zero and nil independently. DateTimeOffset requires a zone designator.
- A mutable struct may be a root, a nested value, a nullable member or a collection item. Struct roots reject nil. Generated assignment and child readers receive the same model by reference so changes to a value type survive each call. The active reference path tracks classes only.
- An explicit Order on XmlElement or XmlArray applies to every element and array in the hierarchy. Require unique nonnegative positions and one shared position for all alternatives of a member. Sort each declaring level separately, base first. The reader permits omitted positions and contiguous repeated items, and rejects a return to a previous position. Attributes are independent of this sequence.
- XmlInclude admits concrete descendants on the declaring model. Use the same XML type namespace for the declaration and its included types. Keep the declared element name and send the XML type identity in xsi:type. Resolve its QName in the current element's scope before constructing an object. Reject unknown names and abstract values without a discriminator. The generated allowlist uses exact CLR types on write and never loads runtime types from input.
- XmlElement and XmlArrayItem can bind distinct expanded names to concrete alternatives for one member. All alternatives share the same singleton or sequence slot. Local choices cannot authorize a root or a different member. A named choice rejects a second discriminator. A null item with multiple possible names fails on write because it has no runtime type to select a name.
- A nested object takes its name from the member or item. Closed generic roots and wrapped generic items need explicit XML names. To bound expanding generic declarations the generator checks up to 128 type levels and 512 type nodes per nested model expression.
- One-dimensional arrays and List<T> use a wrapper by default. XmlArray and XmlArrayItem configure the wrapper and item separately. XmlElement produces repeated siblings. Children inherit the enclosing element's namespace unless XmlRoot, XmlType, XmlElement, XmlArray or XmlArrayItem sets a binding. An explicit empty namespace resets the default. Match node kind, local name and namespace URI independently of prefixes. The generator checks collisions in every reachable namespace context. Attributes default to no namespace and receive a dedicated prefix when qualified. Reserve namespace declarations and the schema-instance nil and type markers for the serializer.
- Missing members retain their initializers. An empty wrapper creates an empty collection. Omit null references unless the position allows an explicit xsi:nil. Reject null items at non-nillable positions to preserve indices. Repeated references are serialized by value. An active reference cycle fails.
- The [XSpecified convention](mapping-contract.md#optional-members-with-xspecified) is resolved at generation time. The shared mapping records whether each member has no flag, a read-only flag or a writable flag. Generated code accesses the Boolean directly before writing the member and updates writable flags on input. This adds no reflection, per-call lookup or extra presence storage to the static path.
- Generated classes derive from `FastXml.Generation.FastXmlObjectSerializer<T>`. Its protected hooks supply namespace, text and repetition rules, read nested objects and validate container boundaries. Generated code constructs models directly and assigns typed values. Reads use a local list for each present sequence and materialize an array once at completion. Flat items can be interleaved with other members when no explicit order applies.
- Each write uses 4096 bytes of stack scratch storage. A graph with an edge to the current or an earlier mapping also allocates a reference-identity set for the active path. Both directions allow 128 nested elements including wrappers and up to 1,000,000 items per collection.
- Reads use XmlReader with DTDs prohibited, external resolution disabled and a 64 Mi character document limit. Allow 256 non-namespace attributes per object and 4 Mi characters per scalar. Text accumulation checks the limit across chunks and clears rented buffers. Each synchronous Deserialize rents one 128-character scratch buffer. A thread-local pair associates it with the active XmlReader across model types without changing generated method signatures. A reentrant read saves the previous pair and restores it in finally before returning its own buffer with clearing enabled. This scope cannot span an asynchronous suspension. Protected scalar calls on another reader rent separately. Boolean, integer and decimal elements parse directly from a span for short values. Longer values can require a StringBuilder and a final string. Base64 and date conversions use intermediate strings. XmlReader materializes attribute values before their length check. Unknown members and duplicate singletons fail.
- Flags enums, dictionaries, multidimensional arrays, readonly or ref-like structs and direct collections of collections remain outside this profile. The [mapping contract](mapping-contract.md) describes the target behavior.

Both generators validate overrides while walking the hierarchy. For a virtual attribute they compare the resolved local name and namespace URI, treating omitted and empty attribute namespaces as unqualified. For virtual text they require the same text role. Consumers must now repeat these annotations on overrides. The original slot retains its position and dispatches to the derived accessors. This leaves generated read and write code, runtime bindings and the public API unchanged.

The [contract tests](../tests/FastXml.Tests/Serialization/SerializerContractTests.cs) cover forwarding, registration, failures and concurrent reuse. A [fixed test double](../tests/Fixtures/DispatchProbeSerializer.cs) exercises both endpoints without implementing a general XML mapper.

### Recursive writes

Each recursive object edge opens at least one XML element. The root counts as one, a flat item adds one and a wrapped item adds two. Subtype dispatch reuses the current element and resolves the exact runtime type before writing members. A separate object depth counter would duplicate the XML bound for supported recursive mappings. Both readers and writers currently enforce a fixed 128 elements. Exposing the configurable limit described in the mapping contract requires a separate options design covering both directions and safe upper bounds.

On write failure, generated code uses the protected `PrependWriteMember` helper to record CLR member names as the exception unwinds. The message includes the mapped root and member path, without values or collection indices. Path storage is allocated only on failure. This does not change the XML format or preserve object identity.

### Runtime generation and caching

The [runtime generator](../src/FastXml.RuntimeGenerator) reads CLR metadata once per closed root graph. It uses CustomAttributeData to distinguish omitted settings from explicit false, empty or negative values without executing attribute constructors. It queues each reachable type before following its edges. A recursive declaration refers back to a graph index and never re-enters the root cache. Shared mapping records and the namespace-conflict validator compile into both generators. CLR handles are confined to the runtime binding step.

The generator compiles expression trees for constructors, typed getters, by-reference setters and presence flags. It specializes reader and writer operations by closing generic slots over the model and member or item types. This works with in-memory assemblies, avoids a runtime C# compiler dependency and keeps XML metadata out of executable source. Handwritten IL could fuse more operations but would require separate stack and by-reference validation. The chosen design pays delegate and slot dispatch overhead. Warm calls use typed delegates without member discovery or reflective invocation. For up to four slots without named choices or text, the reader compares node kind, local name and namespace directly against the slots. Larger or more complex mappings retain the expanded-name dictionary to bound the search. The public dynamic methods carry RequiresDynamicCode and RequiresUnreferencedCode because JIT specialization and intact model metadata are required.

Each closed root owns one `Lazy<IFastXmlSerializer<T>>` with execution and publication synchronization. Concurrent readers and writers share one generation attempt, including its failure. Invalid declarations raise FastXmlSerializationException before stream access. A generation failure stays cached for the lifetime of the closed type. An explicit registration supersedes either outcome on the next lookup. A call that already selected the fallback can finish with it. Document errors leave the cache intact. Runtime entries never populate the static registry. Generic storage avoids a global dictionary retaining collectible types. Separate roots may each compile their own copy of a shared child.

The reader and writer reuse FastXmlObjectSerializer for stream handling and limits. Per-call state includes the active reference path when needed and local builders for present sequences. Flat collections share a per-object array of builder references allocated on first use. Enum lookup and nested struct dispatch may box values. Scalar reads use the same bounded buffers as the static path. See the [runtime probe](quality.md#runtime-first-use) for allocation boundaries.

The [runtime contract suite](../tests/FastXml.Dynamic.Tests) exercises models without assembly markers or a source-generator reference. It replays the static mapping cases against independent XML and the framework serializer. The [cache tests](../tests/FastXml.Dynamic.Tests/Serialization/RuntimeCacheTests.cs) count generation attempts, exercise concurrent stream isolation and late registration, and unload a collectible model assembly.

Use metadata from `System.Xml.Serialization`. Product code and generated code must never delegate to `System.Xml.Serialization.XmlSerializer`. That implementation is allowed as a test oracle and benchmark baseline. Share a documented mapping contract between build-time symbols and runtime reflection. Decide how mappings are shared before introducing a shared assembly.

The [mapping and input contract](mapping-contract.md) specifies member discovery, attribute support in both directions, conversions, presence, inheritance, input limits and diagnostics. Both generators must satisfy the same [mapping examples](../tests/FastXml.Tests/Mapping). Their mapping representations can stay internal to each generator.

- **Build time** — Select types explicitly using assembly or type markers. Generate deterministic serializers, deserializers and registration in the consumer assembly. Diagnose duplicates and inaccessible or invalid members. Resolve registered T through a central typed API. Unknown T fails clearly. No runtime emission, scanning assemblies or reflection fallback on the static path. Verify a trimmed Native AOT consumer from a clean publish.
- **Read path** — Select a streaming reader independently of the writer. Enforce the [input and failure policy](mapping-contract.md#input-and-failure-policy) and [security requirements](../SECURITY.md), including short reads and non-seekable streams.

Record each cross-cutting decision with its context, alternatives, consequences and a verification case before freezing a public API.
