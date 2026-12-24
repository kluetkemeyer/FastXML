#Requires -Version 7.2
param(
    [Parameter(Mandatory)][string]$Feed,
    [Parameter(Mandatory)][string]$Version,
    [switch]$Upload
)
$ErrorActionPreference = 'Stop'
if ($Version -cnotmatch '\A(?:0|[1-9][0-9]{0,3})(?:\.(?:0|[1-9][0-9]{0,3})){2}(?:-(preview|rc)\.[1-9][0-9]{0,3})?\z') {
    throw 'Invalid FastXML version'
}
$group = 'fastxml-' + $Version.Replace('.', '-')
# Resolve all pairs before the first network call or working directory change.
$files = foreach ($part in 'Writer','Core','Static','Dynamic') {
    $base = Join-Path $Feed "FastXml.$part.$Version"
    if (!(Test-Path -LiteralPath "$base.nupkg" -PathType Leaf) -or
        !(Test-Path -LiteralPath "$base.snupkg" -PathType Leaf)) {
        throw "Incomplete package pair for $part"
    }
    (Get-Item -LiteralPath "$base.nupkg").FullName
}
if ($Upload -and ($env:GITHUB_EVENT_NAME -ne 'workflow_dispatch' -or
    $env:GITHUB_REF -ne 'refs/heads/main' -or $env:GITHUB_REPOSITORY -ne 'kluetkemeyer/FastXML' -or
    !$env:NUGET_API_KEY)) { throw 'Staging requires an approved main run and temporary credential.' }

# The nested SDK pin applies only to staging. The CLI discovers sibling .snupkg files
# and reads the temporary key from the environment, keeping it off the command line.
Push-Location "$PSScriptRoot/../staging"
try {
    foreach ($file in $files) {
        $command = @('package','stage','push',$file,'--source','https://api.nuget.org/v3/index.json','--group',$group)
        if (!$Upload) {
            $command -join ' '
            continue
        }
        & dotnet @command
        if ($LASTEXITCODE) { throw "Staging failed for $file. Inspect group $group before retrying." }
    }
} finally { Pop-Location }
if ($Upload) {
    "Review all four packages and symbols in [$group](https://www.nuget.org/account/Packages) before promotion." >> $env:GITHUB_STEP_SUMMARY
    "After promoting $Version, run Finalize NuGet release with staging run ID $env:GITHUB_RUN_ID." >> $env:GITHUB_STEP_SUMMARY
}
