#Requires -Version 7.2
param(
    [ValidatePattern('\A(?:0|[1-9][0-9]{0,3})(?:\.(?:0|[1-9][0-9]{0,3})){2}(?:-(?-i:preview|rc)\.[1-9][0-9]{0,3})?\z')]
    [string]$Version = '0.1.0-preview.1',
    [switch]$Native,
    [switch]$CheckRemote
)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/.."

# Fail on native errors even on hosts without PSNativeCommandUseErrorActionPreference.
function Invoke-PackageDotNet {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet $($args[0]) failed" }
}

$revision = git rev-parse HEAD
if ($LASTEXITCODE -or $revision -notmatch '^(?:[a-f0-9]{40}|[a-f0-9]{64})$') { throw 'Missing Git revision' }
$changes = git status --porcelain -- src
if ($LASTEXITCODE -or $changes) { throw 'A clean src directory is required to map sources to HEAD.' }
$repository = 'https://github.com/kluetkemeyer/FastXML'
$work = (New-Item -ItemType Directory "artifacts/packages/$([guid]::NewGuid())").FullName
$feed = "$work/feed"

# The SDK provider expects SHA-1. Supply the compiler with the full Git object ID instead.
$raw = "https://raw.githubusercontent.com/kluetkemeyer/FastXML/$revision/"
@{ documents = @{ '/_/*' = "$raw*" } } | ConvertTo-Json -Compress | Set-Content "$work/source.json"
Invoke-PackageDotNet restore FastXml.slnx --locked-mode --configfile NuGet.Config
Invoke-PackageDotNet build FastXml.slnx -c Release --no-restore "-p:ContinuousIntegrationBuild=true" `
    "-p:SourceLink=$work/source.json" "-p:Version=$version"

# Package IDs are independent of project names. Keep the analyzer out of the dynamic graph.
$packages = @(
    @{ Id='Writer'; Projects=@('Writer'); Description='Write UTF-8 XML to streams with optional structural validation.' }
    @{ Id='Core'; Projects=@('Static'); Requires='Writer'; Description='Shared FastXML serializer contracts and static registry.' }
    @{ Id='Static'; Projects=@('SourceGenerator'); Requires='Core'; Description='Generate XML serializers at compile time for .NET and Native AOT.' }
    @{ Id='Dynamic'; Projects=@('Dynamic','RuntimeGenerator'); Requires='Core'; Description='Serialize XML using cached runtime generation on JIT runtimes.' }
)
foreach ($package in $packages) {
    $id = "FastXml.$($package.Id)"
    $dependency = if ($package.Requires) {
        "<dependency id=`"FastXml.$($package.Requires)`" version=`"[$version]`" />"
    }
    if ($package.Id -ne 'Static') {
        $dependency = "<group targetFramework=`"net10.0`">$dependency</group>"
    }
    $files = foreach ($project in $package.Projects) {
        $assembly = "FastXml.$project"
        $generator = $project -eq 'SourceGenerator'
        $framework = if ($generator) { 'netstandard2.0' } else { 'net10.0' }
        $target = if ($generator) { 'analyzers/dotnet/cs' } else { 'lib/net10.0' }
        foreach ($extension in 'dll','xml','pdb') {
            if ($generator -and $extension -eq 'xml') { continue }
            "<file src=`"src/$assembly/bin/Release/$framework/$assembly.$extension`" target=`"$target`" />"
        }
    }
    @"
<package>
  <metadata>
    <id>$id</id>
    <version>$version</version>
    <authors>Kilian Lütkemeyer</authors>
    <license type="expression">MIT</license>
    <readme>README.md</readme>
    <icon>icon.png</icon>
    <releaseNotes>$repository/releases/tag/v$Version</releaseNotes>
    <projectUrl>$repository</projectUrl>
    <repository type="git" url="$repository" commit="$revision" />
    <description>$($package.Description)</description>
    <tags>xml serialization fastxml</tags>
    <dependencies>$dependency</dependencies>
  </metadata>
  <files>
    <file src="eng/packages/$($package.Id).md" target="README.md" />
    <file src="eng/packages/icon.png" target="icon.png" />
    <file src="LICENSE" target="LICENSE" />
    $($files -join [Environment]::NewLine)
  </files>
</package>
"@ | Set-Content "$work/$id.nuspec"
    Invoke-PackageDotNet pack "src/FastXml.$($package.Projects[0])" -c Release --no-build -o $feed `
        "-p:IsPackable=true" "-p:NuspecFile=$work/$id.nuspec" "-p:NuspecBasePath=$PWD" `
        --include-symbols "-p:SymbolPackageFormat=snupkg"
}
& "$PSScriptRoot/packages/inspect.ps1" -Work $work -Version $version -Raw $raw -CheckRemote:$CheckRemote
& "$PSScriptRoot/packages/test.ps1" -Work $work -Version $version -Native:$Native
Write-Host "Verified local feed: $feed"
if ($env:GITHUB_OUTPUT) {
    "feed=$feed" >> $env:GITHUB_OUTPUT
    "version=$Version" >> $env:GITHUB_OUTPUT
}
