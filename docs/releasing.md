# Releasing FastXML

## One-time setup

1. Register an [individual NuGet account](https://learn.microsoft.com/en-us/nuget/nuget-org/individual-accounts) with two-factor authentication. Confirm ownership of the package IDs before choosing the first public version.
2. In GitHub Settings → Environments, protect `nuget-production` with the maintainer as a required reviewer. Allow only the branch `main` and disable administrator bypass. A sole maintainer needs self-review enabled. Store the NuGet profile name as the environment variable `NUGET_USER`.
3. On NuGet.org create a [Trusted Publishing policy](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) for the intended package owner. Use GitHub owner `kluetkemeyer`, repository `FastXML`, workflow file `release.yml` and environment `nuget-production`. Limit the scope to `FastXml.*` and **staging only**. Never store a permanent API key. Finish any earlier direct release before switching the policy.
4. Review the workflow changes through a PR. The root SDK builds and tests .NET 10 packages. The [staging SDK](../eng/staging/global.json) provides `dotnet package stage push` with automatic symbol discovery.

## Prepare a staging group

- [ ] Review the [public API](../eng/packages/PublicApi.txt), mappings, license, individual package READMEs and package IDs. Update the [changelog](../CHANGELOG.md) in a reviewed PR. Review the latest benchmarks, secret scan and CI results.
- [ ] Open **Actions → NuGet release → Run workflow** on main. Enter a version such as `0.1.0-preview.2` and select **Dry run**. Use three numeric components from 0 to 9999, optionally followed by `-preview.N` or `-rc.N` with N from 1 to 9999. Omit leading zeros.
- [ ] Inspect the four packages, matching symbol archives and SHA256SUMS in the Linux artifact. Windows tests the same version independently. Review [package verification](quality.md#nuget-packages) and Linux Native AOT output.
- [ ] Start **Stage** with that version. This run performs fresh validation. Review its original commit and artifact before approving the protected GitHub environment. Only this job may request a temporary credential. The CLI stages all four pairs in one version-specific group, for example `fastxml-0-1-0-preview-2`. Record the run ID from the Actions URL. A successful upload means validation can begin.
- [ ] In [NuGet Packages](https://www.nuget.org/account/Packages), open **Staging Groups**. Confirm that Writer, Core, Static and Dynamic each have the intended version and matching symbols. Wait until all eight entries are ready. Investigate missing, failed or unexpected entries before continuing. Staged packages cannot be restored privately.
- [ ] When ready to make this version public, sign in with a 2FA-enabled account and choose **Promote group** on NuGet.org. [Group promotion](https://devblogs.microsoft.com/dotnet/nuget-staged-publishing/) starts distribution for each package independently. Check the outcome for each package and symbol archive.

## Verify and tag

Run **Actions → Finalize NuGet release** on main within the original artifact's 14-day retention period.
Enter the successful Stage run ID. The workflow derives the version and revision from that run, checks
the manifest and waits up to 60 minutes in total for the four public packages. It compares all entries
except the NuGet repository signature and tests installation from nuget.org. Check symbol status on
NuGet.org separately. Keep the GitHub release checkbox selected for a tag and generated notes at the
original staged revision. Clear it to verify only. Versions with a suffix become GitHub prereleases.

Normal merges can advance main during staging and review. Both workflows require that the selected
revision remains in main's history. Neither workflow rebuilds artifacts after upload. The finalizer
requires exactly one retained artifact from a successful Stage run. A dry run cannot be finalized.

## Recovery

If a stage upload fails, inspect the private group before retrying. Resolve partial or conflicting
staged entries on NuGet.org before using **Re-run failed jobs**. Never promote an incomplete group.
If promotion or indexing is incomplete, investigate in NuGet.org and retry verification using the
original run ID. If an artifact expired or any public package differs, stop and review the published
subset. Use a new version for corrections. A failed verification or GitHub release cannot roll back
public packages. Do not mix an earlier direct publication and a staged build with the same version.
