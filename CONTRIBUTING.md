# Contributing to FastXML

## Work in small pull requests

Follow [setup](README.md#start-here) and [security](SECURITY.md) first. Use a clear English topic name such as `feat/writer-end-tags`, `fix/invalid-utf8`, `test/registry-race`, `perf/escape-text`, `docs/xml-contract` or `chore/sdk-update`. Keep main releasable. Avoid long-lived integration branches.

```sh
git fetch origin
git switch -c feat/writer-end-tags origin/main
# Make a focused change and review the exact paths to stage.
git status -sb
git diff
pwsh ./eng/verify.ps1
# Stage reviewed files by name before inspecting the index.
git diff --cached --check
git diff --cached
pwsh ./eng/guard.ps1 Staged
```

Stage files explicitly with `git add -- <paths>`. Commit with an imperative Conventional Commit subject, e.g. `test: cover mismatched end tags`. Push the topic branch with `git push -u origin HEAD` and open a PR against main. If main moves, merge origin/main into the branch and rerun checks. Never include machine paths, private e-mail addresses or real payloads in metadata or logs.

CI runs on pull requests targeting main and on pushes to main. For checks on a topic branch, open a draft PR or run CI manually from the Actions tab.

Main requires a current branch, resolved conversations and successful **Secret scan**, **Verify (ubuntu-latest)** and **Verify (windows-latest)** checks. Request independent review when available, especially for pooled memory, generated code, dependencies and workflow permissions. Solo maintenance allows zero mandatory approvals. Prefer squash merge with a valid subject, then remove the topic branch.

## C# conventions

Follow the [Microsoft C# conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions) and .editorconfig. Use English, file-scoped namespaces, explicit accessibility, braces, four spaces, nullable annotations and one primary type per matching file. Use PascalCase for types, methods and properties, camelCase for locals and parameters, and _camelCase for private fields. Use FastXml-prefixed public types in `FastXml`. Keep implementation details internal.

Group by responsibility, then order constants and fields, constructors, properties, public methods, internal methods, private helpers and nested types. Keep overloads together. Sort imports with System first. Document every method and constructor with XML comments, including non-public code, generated methods and tests. Describe parameter ownership, return values, invalid input and exceptions as applicable. Explain subtle buffer lifetimes, escaping, concurrency and performance choices inline. Review private documentation manually. Compiler warnings enforce the public documentation baseline.

Run `dotnet format FastXml.slnx --no-restore` after restoring to apply formatting. Treat warnings as errors. A narrow suppression needs an explanation, review and a regression test. Avoid unsafe code without a measured need and a documented safety argument.

## Verification and releases

- Use `dotnet test tests/FastXml.Tests -c Release --filter FullyQualifiedName~Name` for focused iterations once tests exist. Follow the [quality plan](docs/quality.md) before review.
- Keep package versions in Directory.Packages.props. For intentional updates edit the version, run `dotnet restore FastXml.slnx --force-evaluate --configfile NuGet.Config`, review the complete lock diff and rerun verification. Update the exact SDK and implicit ILLink locks together.
- Dependabot checks Actions and NuGet weekly once configured on main. Pin actions to reviewed commit IDs. Review the release source and hashes when changing the Gitleaks installer. CI has read-only repository access. Do not run untrusted changes with secrets.
- Use the [local packaging checks](docs/quality.md#nuget-packages) for previews. Ordinary solution builds do not pack products. A separate release decision must confirm package IDs, SemVer, API compatibility, license, readme, symbols, SourceLink, package contents, consumer installation, Native AOT and performance evidence. Run the remote source check from the exact published Git revision before shipping.
- Follow the [release checklist](docs/releasing.md) for a manual dry run, protected staging upload, group promotion on NuGet.org and separate verification. Use staging-only Trusted Publishing with short-lived credentials. No push or PR workflow may publish packages.
