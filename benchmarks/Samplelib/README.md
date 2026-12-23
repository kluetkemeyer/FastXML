# Samplelib XML fixtures

These are the 24 XML files and one XML Schema document from [Samplelib's XML collection](https://samplelib.com/sample-xml.html), retrieved on 2026-12-23. Original downloads use `https://samplelib.com/xml/` followed by the filename. Samplelib permits reuse and modification under its [license](https://samplelib.com/license.html) and provides the files as is. See also its [terms](https://samplelib.com/terms.html).

The [manifest](SHA256SUMS) records SHA-256 checksums of the original bytes. Preserve the encodings, line endings and byte order marks. The five large files contain synthetic records. The SOAP examples also contain synthetic data.

The [offline benchmark](../../docs/samplelib-benchmarks.md) checks all 25 files. The three `sample-malformed-*` inputs must fail to parse. The remaining 22 documents include the XSD, an instance that violates its schema and a document with internal entities. The runner keeps DTD processing and external resolution disabled. Replacing the entity fixture requires reviewing its fixed text mapping in [SampleDocument.cs](../FastXml.Benchmarks/SampleDocument.cs).
