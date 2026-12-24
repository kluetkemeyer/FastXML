#Requires -Version 7.2
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Feed,
    [string]$DownloadDirectory = $env:RUNNER_TEMP
)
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

# Indexing is independent for each package after manual group promotion.
function Test-IndexedPackage($package) {
    $id = $package.Id.ToLowerInvariant()
    $url = "https://api.nuget.org/v3-flatcontainer/$id/$Version/$id.$Version.nupkg"
    $download = Join-Path $DownloadDirectory "$id.$Version.nupkg"
    $result = Invoke-WebRequest $url -OutFile $download -PassThru -SkipHttpErrorCheck
    if ($result.StatusCode -eq 404) { return $false }
    if ($result.StatusCode -ne 200) { throw "NuGet lookup failed for $id" }
    if (Compare-Object (Get-ArchiveContents $package.File) (Get-ArchiveContents $download) -CaseSensitive) {
        throw "$id $Version already exists with different contents"
    }
    return $true
}

# One shared deadline bounds the wait even if several dependencies are still indexing.
$remaining = foreach ($part in 'Writer','Core','Static','Dynamic') {
    $id = "FastXml.$part"
    @{ Id = $id; File = Join-Path $Feed "$id.$Version.nupkg" }
}
$deadline = [DateTime]::UtcNow.AddMinutes(60)
while ($remaining) {
    $remaining = @($remaining | Where-Object { !(Test-IndexedPackage $_) })
    if (!$remaining) { break }
    Write-Host "Waiting for $($remaining.Id -join ', ')"
    if ([DateTime]::UtcNow -ge $deadline) { throw 'Indexing timed out. Check promotion and retry verification.' }
    Start-Sleep -Seconds 30
}
