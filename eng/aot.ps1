#Requires -Version 7.2
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."
$project = 'tests/FastXml.AotSmoke'
if (!(Test-Path "$project/Program.cs")) {
    $staticSources = Get-ChildItem src/FastXml.Static,src/FastXml.SourceGenerator -Recurse -File -Filter *.cs |
        Where-Object { $_.FullName -notmatch '[/\\](obj|bin)[/\\]' }
    if ($staticSources) { throw 'Add the Native AOT smoke program with the first static serializer changes.' }
    Write-Host 'Scaffold only. No executable AOT scenario yet.'
    exit 0
}
$rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
$output = "artifacts/aot/$rid"
dotnet publish $project -c Release -r $rid -p:PublishAot=true -p:TrimmerSingleWarn=false -p:IlcTreatWarningsAsErrors=true -p:RestoreLockedMode=true -o $output
if ($LASTEXITCODE) { throw 'Native AOT publish failed' }
& "./$output/FastXml.AotSmoke"
if ($LASTEXITCODE) { throw 'Native AOT smoke test failed' }
