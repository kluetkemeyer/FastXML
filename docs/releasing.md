# Releasing FastXML

## One-time setup

1. Register an [individual NuGet account](https://learn.microsoft.com/en-us/nuget/nuget-org/individual-accounts) with two-factor authentication. Confirm ownership of the package IDs before choosing the first public version.
2. In GitHub Settings → Environments, protect `nuget-production` with the maintainer as a required reviewer. Allow only the branch `main` and disable administrator bypass. A sole maintainer needs self-review enabled. Store the NuGet profile name as the environment variable `NUGET_USER`.
3. On NuGet.org create a [Trusted Publishing policy](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) for the intended package owner. Use GitHub owner `kluetkemeyer`, repository `FastXML`, workflow file `release.yml` and environment `nuget-production`. Limit the scope to `FastXml.*`. Permit new IDs for the initial publication, then restrict the policy to new versions. Never store a permanent API key.
4. Review the protected workflow files and merge through the normal PR process. Manual dispatch becomes available on the default branch.

## Release checklist

- [ ] Review the [public API](../eng/packages/PublicApi.txt), mappings, license, individual package READMEs and package IDs. Update the [changelog](../CHANGELOG.md) in a reviewed PR. Review the latest benchmarks, secret scan and CI results.
- [ ] Open **Actions → NuGet release → Run workflow** on main. Enter a version such as `0.1.0-preview.1` and select **Dry run**. Use three numeric components from 0 to 9999, optionally followed by `-preview.N` or `-rc.N` with N from 1 to 9999. Omit leading zeros.
- [ ] Inspect the four packages, matching symbol archives and SHA256SUMS in the Linux artifact. Windows tests the same version independently. Review [package verification](quality.md#nuget-packages) and Linux Native AOT output.
- [ ] When release approval is intended, start **Publish** for the same version. This run performs fresh validation. Review its commit, summaries and downloadable artifact before approving the environment. The job checks the manifest and main tip, then publishes this run's exact files. Only this job can request a NuGet credential.
- [ ] Confirm the public consumer test passes and check symbol validation in NuGet.org. With the GitHub release checkbox selected, the final job creates the tag and generated notes at the tested commit. Versions containing a suffix are marked as prereleases. With the checkbox cleared neither tag nor release is created.

## Recovery

NuGet publication is public and non-atomic. Writer precedes Core, then Static and Dynamic.
The job waits for indexing and compares package entries, excluding the NuGet repository signature.
If indexing or a symbol upload fails, check NuGet.org and use **Re-run failed jobs** on the
original run within the 14-day artifact retention window. Verify existing symbol uploads separately.
Do not rerun the build for a partial publication. If the commit is no longer main, the artifact
expired or any package differs, stop and review the published subset. Use a new version for corrections.
Unlisting leaves exact-version restores available. A failed public smoke test or GitHub release does
not roll back packages. Retry only the failed stage after investigating the failure.
