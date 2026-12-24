#Requires -Version 7.2
param([Parameter(Mandatory)][string]$Feed, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'

# Exercise the exact command plan with real artifacts and no publishing credential.
$plan = & "$PSScriptRoot/stage.ps1" -Feed $Feed -Version $Version
if ($plan.Count -ne 4) { throw 'Expected four package pairs' }
$group = 'fastxml-' + ($Version -replace '\.', '-')
foreach ($part in 'Writer','Core','Static','Dynamic') {
    $file = (Get-Item "$Feed/FastXml.$part.$Version.nupkg").FullName
    $expected = "package stage push $file --source https://api.nuget.org/v3/index.json --group $group"
    if ($expected -cnotin $plan) { throw "Incorrect staging command for $part" }
}

# Omit the last symbol archive. The entire batch must fail preflight.
$temp = (New-Item -ItemType Directory -Path "$Feed/../incomplete-$([guid]::NewGuid())").FullName
Get-ChildItem "$Feed/*pkg" -Exclude "FastXml.Dynamic.$Version.snupkg" | Copy-Item -Destination $temp
try {
    & "$PSScriptRoot/stage.ps1" -Feed $temp -Version $Version
    throw 'Missing symbols accepted'
} catch {
    if ($_ -notlike '*Incomplete package pair for Dynamic*') { throw }
}

# Exercise delayed indexing and reject a substituted public archive without network access.
$attempts = @{}
function Invoke-WebRequest($Uri, $OutFile, [switch]$PassThru, [switch]$SkipHttpErrorCheck) {
    $part = ('Writer','Core','Static','Dynamic' | Where-Object { $Uri -like "*/fastxml.$_/*" })
    if (!$part) { throw 'Unexpected package lookup' }
    $attempts[$part]++
    if ($part -eq 'Core' -and $attempts[$part] -eq 1) { return @{ StatusCode = 404 } }
    if ($substitute) { $part = 'Writer' }
    Copy-Item -LiteralPath "$Feed/FastXml.$part.$Version.nupkg" -Destination $OutFile -Force
    return @{ StatusCode = 200 }
}

# Bound the simulated wait to a single retry.
function Start-Sleep($Seconds) {
    if ($Seconds -ne 30 -or $attempts.Core -ne 1) { throw 'Unexpected retry' }
}
$substitute = $false
& "$PSScriptRoot/verify-public.ps1" -Feed $Feed -Version $Version -DownloadDirectory $temp
if ($attempts.Count -ne 4 -or $attempts.Core -ne 2 -or $attempts.Writer -ne 1) {
    throw 'Unexpected index requests'
}
$substitute = $true
try {
    & "$PSScriptRoot/verify-public.ps1" -Feed $Feed -Version $Version -DownloadDirectory $temp
    throw 'Unexpected archive accepted'
} catch {
    if ($_ -notlike '*different contents*') { throw }
}
Write-Host "Verified staging plan for $group"
