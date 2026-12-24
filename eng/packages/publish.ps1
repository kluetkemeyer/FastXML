#Requires -Version 7.2
param([Parameter(Mandatory)][string]$Version, [Parameter(Mandatory)][string]$Feed)
$ErrorActionPreference = 'Stop'

# NuGet adds a repository signature. All original entries must still match the approved artifact.
function Get-ArchiveContents($path) {
    $archive = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        foreach ($entry in $archive.Entries) {
            if ($entry.FullName -ceq '.signature.p7s') { continue }
            $stream = $entry.Open()
            try { "$($entry.FullName) $((Get-FileHash -InputStream $stream).Hash)" }
            finally { $stream.Dispose() }
        }
    } finally { $archive.Dispose() }
}

# Allow a retry only for the same package bytes from the same workflow run.
function Test-IndexedPackage($package) {
    $id = $package.Id.ToLowerInvariant()
    $url = "https://api.nuget.org/v3-flatcontainer/$id/$Version/$id.$Version.nupkg"
    $download = Join-Path $env:RUNNER_TEMP "$id.$Version.nupkg"
    $result = Invoke-WebRequest $url -OutFile $download -PassThru -SkipHttpErrorCheck
    if ($result.StatusCode -eq 404) { return $false }
    if ($result.StatusCode -ne 200) { throw "NuGet lookup failed for $id" }
    if (Compare-Object (Get-ArchiveContents $package.File) (Get-ArchiveContents $download) -CaseSensitive) {
        throw "$id $Version already exists with different contents"
    }
    return $true
}

# Keep the short-lived credential out of console output and stop on any unexpected failure.
function Send-NuGetFile($path, $options) {
    dotnet nuget push $path --source https://api.nuget.org/v3/index.json --api-key $env:NUGET_API_KEY @options
    if ($LASTEXITCODE) { throw "Upload failed for $path" }
}

if ($env:GITHUB_EVENT_NAME -ne 'workflow_dispatch' -or $env:GITHUB_REF -ne 'refs/heads/main' -or
    $env:GITHUB_REPOSITORY -ne 'kluetkemeyer/FastXML' -or !$env:NUGET_API_KEY) {
    throw 'Publishing requires an approved main release and temporary credentials.'
}
$packages = foreach ($part in 'Writer','Core','Static','Dynamic') {
    $base = Join-Path $Feed "FastXml.$part.$Version"
    $package = @{ Id = "FastXml.$part"; File = "$base.nupkg"; Symbols = "$base.snupkg" }
    if (!(Test-Path $package.File) -or !(Test-Path $package.Symbols)) { throw "Incomplete package pair for $part" }
    $package.Indexed = Test-IndexedPackage $package
    $package
}
foreach ($package in $packages) {
    if (!$package.Indexed) {
        Send-NuGetFile $package.File @('--no-symbols')
        $deadline = [DateTime]::UtcNow.AddMinutes(7)
        while (!(Test-IndexedPackage $package)) {
            if ([DateTime]::UtcNow -gt $deadline) { throw "Indexing timed out for $($package.Id)" }
            Start-Sleep -Seconds 15
        }
    }
    # The symbol endpoint has no equivalent flat-container lookup.
    Send-NuGetFile $package.Symbols @('--skip-duplicate')
}
