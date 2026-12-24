#Requires -Version 7.2
param([string]$Work, [string]$Version, [string]$Raw, [switch]$CheckRemote)
$ErrorActionPreference = 'Stop'

# Read the Source Link record and SHA-256 checksums from each shipped portable PDB.
function Test-PackageSymbols($entry) {
    $stream = [IO.MemoryStream]::new()
    $source = $entry.Open()
    try { $source.CopyTo($stream) } finally { $source.Dispose() }
    $stream.Position = 0
    $provider = [Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream($stream)
    try {
        $reader = $provider.GetMetadataReader()
        $mapping = foreach ($handle in $reader.CustomDebugInformation) {
            $record = $reader.GetCustomDebugInformation($handle)
            if ($reader.GetGuid($record.Kind) -eq 'CC110556-A091-4D38-9FEC-25AB9A351A6A') {
                [Text.Encoding]::UTF8.GetString($reader.GetBlobBytes($record.Value)) | ConvertFrom-Json
            }
        }
        if ($mapping.documents.'/_/*' -cne "$Raw*") { throw "Invalid Source Link in $entry" }
        $count = 0
        foreach ($handle in $reader.Documents) {
            $document = $reader.GetDocument($handle)
            $name = $reader.GetString($document.Name)
            if ($name -like '*/obj/*') { continue }
            if (!$name.StartsWith('/_/src/') -or $name.Contains('..')) { throw "Unexpected source path in $entry" }
            $path = $name.Substring(3)
            $hash = [Convert]::ToHexString($reader.GetBlobBytes($document.Hash))
            if ((Get-FileHash -LiteralPath $path).Hash -ne $hash) { throw "Source mismatch for $path" }
            if ($CheckRemote -and !$count) {
                Invoke-WebRequest "$Raw$path" -OutFile "$Work/source.cs"
                if ((Get-FileHash "$Work/source.cs").Hash -ne $hash) { throw "GitHub mismatch for $path" }
            }
            $count++
        }
        if (!$count) { throw "Missing source documents in $entry" }
        Write-Host "$entry verified against $count source files"
    } finally { $provider.Dispose() }
}

$expected = @{
    Writer = @('lib/net10.0/FastXml.Writer')
    Core = @('lib/net10.0/FastXml.Static')
    Static = @('analyzers/dotnet/cs/FastXml.SourceGenerator')
    Dynamic = @('lib/net10.0/FastXml.Dynamic','lib/net10.0/FastXml.RuntimeGenerator')
}
foreach ($name in $expected.Keys) {
    foreach ($extension in 'nupkg','snupkg') {
        $file = "FastXml.$name.$Version.$extension"
        $archive = [IO.Compression.ZipFile]::OpenRead("$Work/feed/$file")
        try {
            $paths = foreach ($asset in $expected[$name]) {
                if ($extension -eq 'snupkg') { "$asset.pdb" } else {
                    "$asset.dll"
                    if ($name -ne 'Static') { "$asset.xml" }
                }
            }
            if ($extension -eq 'nupkg') { $paths = @($paths) + 'README.md','LICENSE','icon.png' }
            $actual = $archive.Entries.FullName -notmatch '^(_rels/|package/|\[Content_Types\].xml$|FastXml\.\w+\.nuspec$)'
            if (Compare-Object @($paths) @($actual) -CaseSensitive) { throw "Unexpected contents in $file" }
            foreach ($entry in $archive.Entries) {
                if ($entry.Name.EndsWith('.pdb')) { Test-PackageSymbols $entry }
            }
        } finally { $archive.Dispose() }
    }
}
