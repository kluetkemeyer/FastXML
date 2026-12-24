#Requires -Version 7.2
param([string]$Work, [string]$Version, [switch]$Native, [switch]$PublicFeed)
$ErrorActionPreference = 'Stop'

# Keep preview versions out of the user's package cache. Use only nuget.org after publication.
if ($PublicFeed) {
    Copy-Item ./NuGet.Config "$Work/NuGet.Config"
} else {
@'
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="./feed" />
    <add key="sdk" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="FastXml.*" /></packageSource>
    <packageSource key="sdk"><package pattern="Microsoft.*" /><package pattern="runtime.*" /></packageSource>
  </packageSourceMapping>
</configuration>
'@ | Set-Content "$Work/NuGet.Config"
}

foreach ($name in 'Writer','Dynamic','Static') {
    $dir = (New-Item -ItemType Directory "$Work/$name").FullName
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <RestorePackagesPath>../cache</RestorePackagesPath>
    <RestoreConfigFile>$([Security.SecurityElement]::Escape($Work))/NuGet.Config</RestoreConfigFile>
    <RuntimeFrameworkVersion Condition="'`$(PublishAot)' == 'true'">`$(FastXmlNativePackVersion)</RuntimeFrameworkVersion>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="FastXml.$name" Version="[$Version]" />
  </ItemGroup>
</Project>
"@ | Set-Content "$dir/Consumer.csproj"
    switch ($name) {
        Writer {
            @'
using FastXml;
using var stream = new MemoryStream();
using var writer = new FastXmlWriter(stream);
writer.WriteEmptyElement("book");
writer.Complete();
if (stream.Length == 0) { throw new InvalidOperationException(); }
'@ | Set-Content "$dir/Program.cs"
        }
        Dynamic {
            Copy-Item tests/FastXml.Dynamic.Tests/Fixtures/Book.cs $dir
            @'
using FastXml;
using FastXml.Dynamic.Tests.Fixtures;
using var stream = new MemoryStream();
FastDynamicXmlSerializer.Serialize(stream, new Book { Id = 42 });
stream.Position = 0;
if (FastDynamicXmlSerializer.Deserialize<Book>(stream).Id != 42) { throw new InvalidOperationException(); }
'@ | Set-Content "$dir/Program.cs"
        }
        Static {
            Copy-Item tests/FastXml.AotSmoke/*.cs, tests/Fixtures/Book.cs, tests/Fixtures/BookShelf.cs $dir
        }
    }
    dotnet run --project $dir -c Release
    if ($LASTEXITCODE) { throw "$name consumer failed" }
    $assets = Get-Content "$dir/obj/project.assets.json" -Raw
    if (($assets.Contains('FastXml.SourceGenerator.dll')) -ne ($name -eq 'Static')) {
        throw "Unexpected analyzer graph in $name"
    }
    if (Get-ChildItem "$dir/bin" -Recurse -Include FastXml.SourceGenerator.dll,Microsoft.CodeAnalysis*.dll) {
        throw "Compiler assemblies leaked into $name"
    }
}
# The dynamic consumer pulls in every runtime assembly, including shared static contracts.
& "$PSScriptRoot/api.ps1" "$Work/Dynamic/bin/Release/net10.0" | Set-Content "$Work/PublicApi.txt"
if (Compare-Object (Get-Content "$PSScriptRoot/PublicApi.txt") (Get-Content "$Work/PublicApi.txt") -CaseSensitive) {
    throw "Review runtime API changes in $Work/PublicApi.txt"
}
if ($Native) {
    $rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
    dotnet publish "$Work/Static" -c Release -r $rid "-p:PublishAot=true" `
        "-p:TrimmerSingleWarn=false" "-p:IlcTreatWarningsAsErrors=true" -o "$Work/native"
    if ($LASTEXITCODE) { throw 'Packaged Native AOT publish failed' }
    & "$Work/native/Consumer" --require-native
    if ($LASTEXITCODE) { throw 'Packaged Native AOT consumer failed' }
}
