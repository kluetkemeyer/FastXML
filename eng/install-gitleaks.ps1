#Requires -Version 7.2
$ErrorActionPreference = 'Stop'
$version = '8.30.1'
$hashes = @{
    windows_x64 = 'd29144deff3a68aa93ced33dddf84b7fdc26070add4aa0f4513094c8332afc4e'
    windows_arm64 = 'b95f5e4f5c425cedca7ee203d9afd29597e692c4924a12ed42f970537c72cc0f'
    linux_x64 = '551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb'
    linux_arm64 = 'e4a487ee7ccd7d3a7f7ec08657610aa3606637dab924210b3aee62570fb4b080'
    darwin_x64 = 'dfe101a4db2255fc85120ac7f3d25e4342c3c20cf749f2c20a18081af1952709'
    darwin_arm64 = 'b40ab0ae55c505963e365f271a8d3846efbc170aa17f2607f13df610a9aeb6a5'
}
$os = if ($IsWindows) { 'windows' } elseif ($IsLinux) { 'linux' } else { 'darwin' }
$arch = [System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString().ToLowerInvariant()
$platform = "${os}_$arch"
if (!$hashes.ContainsKey($platform)) { throw "Unsupported platform: $platform" }
$extension = if ($IsWindows) { 'zip' } else { 'tar.gz' }
$name = "gitleaks_${version}_$platform.$extension"
$directory = Join-Path $PSScriptRoot '../.tools'
New-Item -ItemType Directory -Force -Path $directory | Out-Null
$archive = Join-Path $directory $name
Invoke-WebRequest "https://github.com/gitleaks/gitleaks/releases/download/v$version/$name" -OutFile $archive
if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $hashes[$platform]) {
    throw 'Gitleaks archive checksum mismatch'
}
if ($IsWindows) {
    Expand-Archive -LiteralPath $archive -DestinationPath $directory -Force
} else {
    tar -xzf $archive -C $directory gitleaks
    if ($LASTEXITCODE) { throw 'Gitleaks extraction failed' }
}
& "$directory/gitleaks" version
if ($LASTEXITCODE) { throw 'Gitleaks installation failed' }
