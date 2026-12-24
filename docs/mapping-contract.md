# XML mapping and input contract

Roadmap item 04 defines the target behavior for both FastXML generators. The [reference examples](../tests/FastXml.Tests/Mapping) exercise the .NET 10 serializer. The [member tests](../tests/FastXml.Tests/Serialization/GeneratedMemberTests.cs), [scalar tests](../tests/FastXml.Tests/Serialization/GeneratedScalarTests.cs), [nested object and collection tests](../tests/FastXml.Tests/Serialization/GeneratedCollectionTests.cs) and [inheritance tests](../tests/FastXml.Tests/Serialization/GeneratedInheritanceTests.cs) cover the [generated mapping profile](design.md#generated-mapping-profile) of item 05. The examples use synthetic data.

## Mapping a model

Resolve each closed root type once. Read `System.Xml.Serialization` metadata from Roslyn symbols at build time or from the declared CLR type at runtime. Both paths must agree on the following information before generating any code.

| Scope | Decisions |
| --- | --- |
| Document | Declared type, root expanded name and nil policy |
| Type | XML type expanded name, base type, construction plan and permitted concrete subtypes |
| Member | Declaring type, accessors, XML role, expanded name, position, cardinality, value conversion and presence policy |
| Collection | Wrapped or flat shape, item names, item types and nil policy for wrapper and items separately |

This is a behavioral contract. Share the examples, diagnostic categories and expected results across generators. Keep Roslyn symbols, reflection handles and runtime generation out of static consumers. The framework serializer is a test oracle only.

### Discovery and ordering

- Support public concrete classes with a public parameterless constructor, mutable structs and closed generic compositions of supported types. An abstract class can be a declared type when a concrete choice is available.
- Map public mutable instance fields and public non-indexed properties with public getters and setters. Skip static members, constants, indexers, readonly fields and computed getter-only scalars. Reject an explicit mapping on an inaccessible member, init-only setters, required members and getter-only collections in this profile. Apply `XmlIgnore` before discovery.
- Traverse the base class first. Per declaring type, visit fields in declaration order, then properties in declaration order. Use the corresponding metadata order at runtime. Write attributes before content. An ordinary unannotated virtual property and its unannotated override share one slot. Reject hiding of mapped members with `new`.
- Repeat `XmlText` or `XmlAttribute` on each override of a property with that role. The attribute's local name and namespace URI must match the base mapping. The inherited slot invokes the derived accessors once. Dropping the annotation, changing the role or renaming the attribute fails with FXM001 at the override or a runtime mapping error before stream access. Consumers that previously relied on implicit inheritance of these annotations must repeat them.
- An explicit `Order` on any element or array requires a unique nonnegative order on every element or array in that declaring type and its hierarchy. Preserve base-before-derived order and sort by order within each level. All alternatives for one member use the same position. Require that sequence on read. Without explicit order, accept members in any order.
- Use the XML type name as fallback root name and the CLR member name as fallback child or attribute name. For ordinary types the default XML type name is the CLR short name. Require explicit root or type names when a generic type would need a synthesized document or polymorphic type name. A nested object's own root declaration never renames its containing member.

### Supported metadata

Each row applies in both directions. An expanded name consists of the namespace URI and case-sensitive local name. Validate names as XML 1.0 NCNames. Preserve significant text, including whitespace. Prefix choice, namespace declaration placement, attribute order and empty-tag spelling have no semantic effect.

| Attribute | Supported settings | Write and read rule |
| --- | --- | --- |
| `XmlRoot` | `ElementName`, `Namespace`, `IsNullable` | Name of the single document element. Reject a different root. |
| `XmlType` | `TypeName`, `Namespace` | Identity for type lookup, including qualified `xsi:type` values. |
| `XmlElement` | `ElementName`, `Namespace`, `Type`, `Order`, `IsNullable` | One child for a singleton or repeated children for a flat sequence. Multiple declarations select distinct concrete types by name. |
| `XmlAttribute` | `AttributeName`, `Namespace` | One scalar or enum attribute. No complex values or collections. |
| `XmlIgnore` | Marker | Exclude the member's own XML slot. A presence flag can still control another member. |
| `XmlArray` | `ElementName`, `Namespace`, `Order`, `IsNullable` | One collection wrapper containing ordered items. |
| `XmlArrayItem` | `ElementName`, `Namespace`, `Type`, `IsNullable` | Select the name and concrete type of each direct item. |
| `XmlText` | Marker | One scalar text slot alongside optional attributes. Reject child elements and multiple text slots. |
| `XmlEnum` | `Name` | Replace one enum token in both directions. Require unique values and names. |
| `XmlInclude` | `Type` | Admit an assignable concrete subtype for polymorphic XML type dispatch. |

The default root namespace is empty. The containing XML type namespace defaults to the namespace of the element introducing that type. Child elements inherit the containing type namespace unless explicitly overridden. An array item defaults to the wrapper namespace. Unqualified attributes always have the empty namespace. An explicit empty namespace resets the default. Resolve `xsi:type` as a QName in the element's own namespace context. Use separate lookup tables for attributes and children. Reject duplicate expanded names within either table, including those inherited from a base type.

Reject conflicting roles, unsupported serialization metadata and unsupported options such as explicit `DataType` or `Form`. Other deferred features include mixed content, dictionaries, open generics, flags enums, `IXmlSerializable`, wildcards, `DefaultValue` and `ShouldSerializeX`. Diagnose such mappings before use. Never silently drop a declared mapping or delegate to the framework serializer.

### Optional members with XSpecified

For a mapped CLR member `X`, look up a public instance Boolean field or readable property named `XSpecified` on its declaring type or a base type. Match the exact CLR name even when the XML name differs. Apply `XmlIgnore` to the companion to keep it out of the XML. Without it, an otherwise mappable companion also has its own XML slot and assignments follow document order.

- On write, check the flag before reading the value. False omits the entire member, including any nil marker or collection wrapper. True applies the normal value and null rules.
- On read, leave both initializers untouched when the member is absent. Set a writable flag to true for a present element (including empty or permitted nil), attribute or wrapper. For flat collections each item signals presence. Mark elements before assigning the value and attributes after assigning it.
- Readonly fields and getter-only properties control output only. An `XmlText` member also uses its flag only on write. With no text node, the reader retains the text initializer.
- Ignore non-public namesakes. Diagnose a matching public member with an invalid type, a static declaration, an inaccessible getter or a non-public or init-only setter.

## Values and presence

Use invariant XML lexical forms in every culture. Parse complete values with range checks. XML whitespace surrounding numeric and boolean input is allowed. Reject invalid syntax, overflow, unknown enum names and empty numeric content.

| CLR value | Output and accepted input |
| --- | --- |
| `string` | Escaped character data, restored after XML character and line-ending processing. Preserve empty and whitespace-only strings. |
| Signed and unsigned 8/16/32/64-bit integers | Decimal digits with a leading minus for negative values. Accept an optional sign on input within range. |
| `decimal` | Decimal point, no grouping or exponent. Preserve scale on output. |
| `float`, `double` | Round-trip precision, optional exponent, `INF`, `-INF`, `NaN`. |
| `bool` | Write `true` or `false`. Also read `1` and `0`. |
| `DateTime` | XML dateTime with up to seven fractional digits. Preserve UTC with `Z`, unspecified without a zone and local time with an offset. Use round-trip kind conversion on read. |
| `DateTimeOffset` | XML dateTime with explicit offset or UTC designator. Preserve the offset. |
| `Guid` | Hyphenated D format, lowercase output, case-insensitive hexadecimal input. |
| `byte[]` | Base64 scalar. Accept XML whitespace between Base64 characters. |
| Enum | Exact member name or configured token. Reject unnamed values. |

| Case | Write | Read |
| --- | --- | --- |
| Absent optional member | Omit a null attribute or non-nillable reference element | Leave the constructor or initializer value untouched |
| Empty string | Empty element or empty attribute | Assign the empty string |
| Nillable reference | Emit `xsi:nil="true"` for null | Assign null even when initialized |
| `Nullable<T>` element | Emit nil for null and the scalar for a value | Accept nil or a valid value, including zero |
| Non-nullable value | Emit the value, including its default | Reject nil |
| Wrapped collection | Omit null by default, emit nil if nillable, emit an empty wrapper for zero items | Distinguish missing, nil and empty. Replace an existing collection when present. |
| Flat collection | Emit one element per item. Null and empty both emit zero items. | No items leave the initial value intact. Otherwise populate in encounter order. |

Here `xsi` denotes `http://www.w3.org/2001/XMLSchema-instance`. Reference roots default to nillable, reference members default to omission. A null non-nillable root is an error. Reference array items default to nillable in wrapped sequences. Reject a null item when its mapping prevents preserving its position. Reject `IsNullable = false` on nullable numbers and `IsNullable = true` on non-nullable values. A true nil marker forbids child elements and text. Nullable reference annotations alone do not control the wire format.

Support one-dimensional arrays and `List<T>`. The default wrapper is the member name. Default item names use the XML type name, including primitive aliases such as `int` and `string`. Preserve duplicates. Nested closed containers can use explicit flat item names at each level.

## Inheritance and recursive data

1. A concrete declared type writes inherited and local members once. A more specific runtime type must be explicitly permitted. Never truncate derived state.
2. Select an exact member-local `XmlElement(Type=...)` or `XmlArrayItem(Type=...)` alternative by runtime type on write and expanded element name on read. This admits a type only at that site.
3. Otherwise use the declared element name and an included subtype's XML type as `xsi:type`. Reject unknown, ambiguous, abstract or incompatible selections. Resolve through the declared allowlist only. Never load a CLR type named by the input.
4. For this profile require the same XML type namespace on the base and included type for root dispatch. The reference test for `Symbol` and `Dot` records a .NET 10 write failure when only the subtype declares a namespace. Diagnose this combination during mapping. The `Shape` and `Circle` example uses a shared type namespace and an unqualified document root.
5. Resolve recursive definitions by type identity. A finite chain is valid. Detect cycles by reference identity on the active write path. Serialize repeated references in separate branches independently. XML carries no object identity.

## Input and failure policy

The following defaults are FastXML design decisions. The framework fixtures characterize reference behavior and cannot certify enforcement of FastXML limits.

- Consume a single XML 1.0 document from the current stream position through EOF. Accept UTF-8 with or without a BOM and UTF-16 with a matching BOM. Reject malformed encodings, conflicting declarations and truncated input. Leave caller streams open on success and failure. Support non-seekable streams and one-byte reads.
- Read incrementally without building a document tree. Prohibit DTD processing and external resolution. Never follow schema hints. Count skipped content against the same limits.
- Start with configurable positive limits of 64 Mi decoded characters per document, 128 nested elements including the root, 256 non-namespace attributes per element, 4 Mi characters per scalar and 1,000,000 items per collection. Count characters as UTF-16 code units. Allow the exact limit and reject the next unit before growing the corresponding buffer or collection. Check the same nesting limit on write.
- Reject duplicate singleton elements and duplicate wrappers. Reject unknown elements and attributes by default. An explicit skip mode may ignore unknown attributes and whole unknown subtrees. A malformed known value, unknown subtype or duplicate singleton always fails. Namespace declarations are infrastructure. The reference reports a repeated singleton as unknown and retains the first value. FastXML deliberately rejects this ambiguity.
- Mapping errors identify the declaring type, member, offending metadata and corrective action. The build generator reports a diagnostic at the declaration. Runtime generation fails before touching a stream. Use equivalent categories for unsupported shapes, conflicting roles, duplicate names, invalid ordering, invalid nil policy and ambiguous subtype choices.
- Input failures identify the expected model path, category and available line and column. Exclude payload values, input-derived names and raw parser messages from diagnostics. Return no partial model. On write failure discard partial output. Never repair it or retry a failed stream write.

## Acceptance

Run `dotnet test tests/FastXml.Tests -c Release --filter FullyQualifiedName~Mapping`. [The fixture](../tests/FastXml.Tests/Mapping/MappingFixture.cs) compares emitted XML with hand-written examples and reads those examples independently, one byte at a time. Individual assertions check values, concrete types and initializer effects. Reference exception types in negative tests describe the oracle only.

For each generator, replay the supported examples with the same model types and XML. Cross-read reference and generated output, including static versus runtime. Verify stricter FastXML decisions separately. Exercise each resource limit below, at and above its boundary, trailing content, invalid bytes, skipped subtrees, cycles, stream cleanup and redacted errors. Run the static subset in a trimmed Native AOT consumer. See the [quality plan](quality.md).

The [dynamic contract suite](../tests/FastXml.Dynamic.Tests) replays these examples with unregistered model types. Its negative input tests require the FastXML failure policy, including rejection of unknown content and duplicate singletons. Invalid declarations must fail in both runtime operations before accessing the caller's stream.
