#Requires -Version 7.2
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."
$previous = git config --get core.hooksPath
if ($previous -and $previous -ne '.githooks') {
    throw 'Existing hooks detected. Integrate .githooks manually before committing.'
}
& ./eng/install-gitleaks.ps1
git config --local core.hooksPath .githooks
if ($LASTEXITCODE) { throw 'Could not enable hooks' }
& ./eng/guard.ps1 History
