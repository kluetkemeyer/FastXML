#Requires -Version 7.2
param([switch]$Benchmark)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."
$project = 'tests/FastXml.AotSmoke'
$rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
$output = "artifacts/aot/$rid"
dotnet publish $project -c Release "-p:FastXmlSmokeRid=$rid" -p:TrimmerSingleWarn=false -p:IlcTreatWarningsAsErrors=true -p:RestoreLockedMode=true -o $output
if ($LASTEXITCODE) { throw 'Native AOT publish failed' }
$smokeArguments = @('--require-native')
if ($Benchmark) { $smokeArguments += '--benchmark' }
& "./$output/FastXml.AotSmoke" @smokeArguments
if ($LASTEXITCODE) { throw 'Native AOT smoke test failed' }
