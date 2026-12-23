#Requires -Version 7.2
param(
    [Parameter(Mandatory)][ValidateSet('Staged', 'History', 'Message')][string]$Mode,
    [string]$MessageFile
)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."
$scanner = if ($IsWindows) { '.tools/gitleaks.exe' } else { '.tools/gitleaks' }
if (!(Test-Path -LiteralPath $scanner)) { throw 'Run pwsh ./eng/setup.ps1 first.' }
$options = @('--redact', '--no-banner', '--ignore-gitleaks-allow')
if ($Mode -eq 'Message') {
    Get-Content -Raw -LiteralPath $MessageFile | & $scanner stdin @options
} else {
    $paths = if ($Mode -eq 'Staged') {
        git -c core.quotepath=false diff --cached --name-only --diff-filter=ACMRT
    } else {
        git -c core.quotepath=false ls-files
    }
    if ($LASTEXITCODE) { throw 'Could not enumerate Git paths' }
    $blocked = '(^|/)(\.env[^/]*|\.aws|\.ssh|\.azure|\.tools|\.netrc|\.npmrc|id_rsa[^/]*|id_ed25519[^/]*|secrets?([./]|$)|appsettings[^/]*\.json|[^/]*\.(private|local|secrets)\.|[^/]*\.(env|pfx|p12|pem|key|snk|kdbx|jks|crt|cer|der|pubxml|publishsettings|log|binlog|dmp|dump|zip|gz|nupkg|snupkg|exe|dll|pdb)$)'
    if ($paths -match $blocked -or $paths -match '^"') {
        throw 'Sensitive, binary or ambiguous path detected. Review the Git index.'
    }
    if ($Mode -eq 'Staged') {
        & $scanner git --staged @options .
    } else {
        & $scanner git --log-opts='--all --full-history' @options .
    }
}
if ($LASTEXITCODE) { throw 'Secret scan failed. Resolve findings before proceeding.' }
