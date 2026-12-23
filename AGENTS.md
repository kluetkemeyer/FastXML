# Working on FastXML

Read [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md) and the relevant sections of [docs/roadmap.md](docs/roadmap.md), [docs/design.md](docs/design.md) and [docs/quality.md](docs/quality.md) before editing. More specific user instructions determine the requested scope.

1. Inspect `git status -sb`, the target branch and existing changes. Preserve unrelated work. Use a short-lived topic branch from current main. Never push to main, force-push, bypass hooks or rewrite shared history.
2. Select one requested roadmap item. Record assumptions, acceptance cases and non-goals in the PR. A planned item grants no permission to implement it. Keep the foundation free of product code, sample implementations and placeholder tests.
3. Check `git config --get core.hooksPath` and your GitHub no-reply identity. Review and run `pwsh ./eng/setup.ps1` for a fresh clone. Never read or print secrets to debug a build. Use synthetic data only.
4. For feature work, reproduce the case in a failing test, implement the smallest change and rerun targeted tests. Keep the static dependency graph free of runtime generation. Record public API, XML contract or allocation changes in the design and tests.
5. Write English code, comments, XML documentation, tests, diagnostics and repository documents. Document every method, including private and test methods. Explain non-obvious invariants inline. Follow .editorconfig and the contribution guide.
6. Run `pwsh ./eng/verify.ps1` and the relevant AOT and benchmark checks. Distinguish skipped checks from executed checks. Do not silence diagnostics, relax CI, regenerate baselines or change locks to hide failures.
7. Stage explicit paths, inspect `git diff --cached`, run `git diff --cached --check` and `pwsh ./eng/guard.ps1 Staged`. Stop on sensitive data. Report changed files, checks, limitations and the next open decision. Never publish packages, tags or releases without a separate request.
