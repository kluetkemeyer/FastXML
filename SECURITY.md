# Security policy

This repository is public. Report vulnerabilities through [private reporting](https://github.com/kluetkemeyer/FastXML/security/advisories/new). Provide a minimal synthetic reproduction and the affected revision. Keep exploit details, private data and credentials out of issues, pull requests and CI output.

## Before committing

- Never put real customer XML, private URLs, production traces, personal data, credentials, signing files or access tokens in this tree, fixtures, Git metadata or artifacts. Use synthetic XML and reserved example domains. Keep credentials outside the checkout.
- Review your [GitHub no-reply address](https://github.com/settings/emails) and configure it with `git config --local user.email "<your-github-noreply-address>"`. Check the author and committer before committing. Hooks require the GitHub no-reply domain.
- Run `pwsh ./eng/setup.ps1` in each clone. Hooks reject direct main changes, block risky paths, scan staged patches and commit messages, and scan reachable history before push. Never use `--no-verify`, forced additions of ignored files or scanner exemptions to bypass a finding.
- Review the entire staged diff, filenames, binary contents and metadata. Hooks can be bypassed and patterns cannot recognize every sensitive value. [GitHub push protection](https://docs.github.com/en/code-security/concepts/secret-security/push-protection) and secret scanning complement local checks. CI runs after upload and cannot prevent disclosure.

## Incident response

Stop pushing. Revoke or rotate any exposed credential immediately. Notify maintainers privately without copying the value. Review access and logs, remove the data from pending changes, and coordinate any remote history cleanup with the owner. Check forks, artifacts and caches and repeat scans. Deleting a file in a later commit leaves the original data reachable.

## Library security requirements

Treat XML and generator input as untrusted. Prohibit DTD processing, external resolution and unbounded expansion. Specify depth, size and resource limits before accepting input. Never insert unescaped metadata into generated source. Define buffer ownership and clear sensitive pooled data before return. Diagnostics must avoid echoing payloads. SafeWrite is structural validation, never a substitute for escaping or safe deserialization.
