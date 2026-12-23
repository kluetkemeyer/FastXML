#Requires -Version 7.2
param([switch]$NoRestore)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."
function Invoke-FastXmlDotNet {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet $($args[0]) failed" }
}
if (!$NoRestore) {
    Invoke-FastXmlDotNet restore FastXml.slnx --locked-mode --configfile NuGet.Config
}
Invoke-FastXmlDotNet build FastXml.slnx -c Release --no-restore
Invoke-FastXmlDotNet format FastXml.slnx --verify-no-changes --no-restore

# An empty scaffold is valid only until the first product source lands.
$files = Get-ChildItem src,tests/FastXml.Tests -Recurse -File -Filter *.cs |
    Where-Object { $_.FullName -notmatch '[/\\](obj|bin)[/\\]' }
if (!$files) {
    Write-Host 'Scaffold only. No C# sources or product tests yet.'
    exit 0
}
$results = Join-Path $PWD "artifacts/tests/$([guid]::NewGuid())"
Invoke-FastXmlDotNet test tests/FastXml.Tests -c Release --no-build --results-directory $results --logger 'trx;LogFileName=tests.trx'
[xml]$report = Get-Content -Raw -LiteralPath "$results/tests.trx"
if ([int]$report.TestRun.ResultSummary.Counters.passed -lt 1) {
    throw 'At least one passing test is required once implementation starts.'
}
Invoke-FastXmlDotNet test tests/FastXml.Dynamic.Tests -c Release --no-build --results-directory $results --logger 'trx;LogFileName=dynamic-tests.trx'
