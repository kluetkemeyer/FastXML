# FastXML

FastXML is a planned UTF-8 XML writer and serializer library for .NET. The design separates a Native AOT path with build-time registration from an optional runtime generator.

**Project status** — infrastructure and specifications only. There are no public APIs, working serializers, benchmark results or published packages yet.

## Start here

Use Git with SHA-256 repository support, PowerShell 7.2+ and the exact .NET SDK in [global.json](global.json). Run these commands from the repository root after reviewing the scripts.

```powershell
pwsh -NoProfile -File ./eng/setup.ps1
pwsh -NoProfile -File ./eng/verify.ps1
```

Setup installs a checksum-verified Gitleaks binary under the ignored `.tools/` directory, enables hooks in this clone and scans history. Configure a [GitHub no-reply address](https://github.com/settings/emails) before making a commit. Verification restores locked packages from nuget.org, builds [FastXml.slnx](FastXml.slnx) in Release and checks formatting. The first product sources activate the test requirement.

## Planned components

| Component | Responsibility |
| --- | --- |
| FastXml.Writer | Write UTF-8 to a stream with explicit end tags and optional SafeWrite checks |
| FastXml.RuntimeGenerator | Generate type-specific readers and writers at runtime |
| FastXml.Static + FastXml.SourceGenerator | Generate and register serializers during compilation for Native AOT |
| FastXml.Dynamic | Prefer registered serializers and cache generated fallbacks safely across threads |

See the [design](docs/design.md), [work plan](docs/roadmap.md) and [test and measurement plan](docs/quality.md). For changes read [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md). Licensed under [MIT](LICENSE).
