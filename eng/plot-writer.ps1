#Requires -Version 7.2
# Redraw the compact Samplelib charts from the recorded medians. No chart library is required.
[CmdletBinding()]
param(
    [string]$Previous = "$PSScriptRoot/../docs/samplelib-previous.csv",
    [string]$Current = "$PSScriptRoot/../docs/samplelib-benchmarks.csv",
    [string]$Destination = "$PSScriptRoot/../docs/charts"
)
$ErrorActionPreference = 'Stop'
$invariant = [Globalization.CultureInfo]::InvariantCulture
$sizes = 5, 10, 15, 20, 30
$old = Import-Csv $Previous
$new = Import-Csv $Current
New-Item -ItemType Directory -Force -Path $Destination | Out-Null

# Require exactly one warm median per input size. A missing point must never look like a zero.
function Get-WriterMedians($Rows, $Method) {
    $cases = $Rows | Where-Object {
        $_.Method -eq $Method -and $_.PrettyPrint -eq 'False' -and $_.Declaration -eq 'False'
    }
    foreach ($size in $sizes) {
        $row = @($cases | Where-Object File -eq "sample-${size}mb.xml")
        if ($row.Count -ne 1) { throw "Expected one $Method measurement for $size MB." }
        $ms = [double]::Parse($row[0].MedianUs, $invariant) / 1000
        if (!($ms -gt 0) -or ![double]::IsFinite($ms)) { throw "Invalid $Method measurement." }
        $ms
    }
}

# Place direct labels in time order and keep a gap even for near-identical results.
function Write-WriterChart($Method, $Title, $File) {
    $series = @(
        @{ Name = 'Previous FastXml'; Color = '#b45309'; Dash = '5 5'; Values = Get-WriterMedians $old $Method }
        @{ Name = '.NET XmlWriter'; Color = '#34445a'; Dash = '12 5'; Values = Get-WriterMedians $new 'DotNet' }
        @{ Name = 'New · names checked'; Color = '#304ec4'; Dash = 'none'; Values = Get-WriterMedians $new $Method }
        @{ Name = 'New · names trusted'; Color = '#007766'; Dash = 'none'; Values = Get-WriterMedians $new "${Method}Trusted" }
    )
    $peak = ($series | ForEach-Object { $_.Values } | Measure-Object -Maximum).Maximum
    $step = [math]::Ceiling($peak / 50) * 10
    $svg = [Collections.Generic.List[string]]::new()
    $svg.Add(@"
<svg xmlns="http://www.w3.org/2000/svg" width="960" height="510" viewBox="0 0 960 510" role="img" aria-labelledby="title description">
<title id="title">$Title</title>
<desc id="description">Median milliseconds for compact Samplelib output without a declaration. Lower is faster. Labels show the time at 30 MB.</desc>
<rect width="960" height="510" rx="14" fill="#ffffff"/>
<g font-family="Segoe UI, Arial, sans-serif" font-size="16" fill="#34445a">
<text x="36" y="40" font-weight="700" font-size="24" fill="#152746">$Title</text>
<text x="36" y="68">Compact XML without declaration · Median time in ms · Lower is faster</text>
<text x="937" y="68" text-anchor="end" font-weight="600">At 30 MB (ms)</text>
"@)
    for ($tick = 0; $tick -le 5; $tick++) {
        $y = 440 - 66 * $tick
        $svg.Add("<path d='M72 $y H642' stroke='#dae1ec'/><text x='60' y='$($y + 6)' text-anchor='end'>$($tick * $step)</text>")
    }
    foreach ($size in $sizes) {
        $x = 72 + 19 * $size
        $svg.Add("<text x='$x' y='465' text-anchor='middle'>$size</text>")
    }
    $svg.Add("<text x='357' y='494' text-anchor='middle'>Samplelib input size (MB)</text>")
    $lastLabel = 56
    foreach ($line in ($series | Sort-Object { $_.Values[-1] } -Descending)) {
        $color = $line.Color
        $points = for ($i = 0; $i -lt $sizes.Count; $i++) {
            $x = 72 + 19 * $sizes[$i]
            $y = 440 - [int](66 * $line.Values[$i] / $step)
            "$x,$y"
        }
        $coordinates = $points -join ' '
        $svg.Add("<polyline points='$coordinates' fill='none' stroke='$color' stroke-width='3.5' stroke-dasharray='$($line.Dash)'/>")
        foreach ($point in $points) {
            $x, $y = $point.Split(',')
            $svg.Add("<circle cx='$x' cy='$y' r='4' fill='white' stroke='$color' stroke-width='2.5'/>")
        }
        $label = [math]::Max([int]$y, [int]($lastLabel + 46))
        $lastLabel = $label
        $time = $line.Values[-1].ToString('F2', $invariant)
        $svg.Add("<path d='M650 $y L675 $label H686' stroke='$color' fill='none'/>")
        $svg.Add("<g fill='$color' font-weight='600'><text x='696' y='$($label + 5)'>$($line.Name)</text><text x='937' y='$($label + 5)' text-anchor='end'>$time</text></g>")
    }
    $svg.Add('</g></svg>')
    [IO.File]::WriteAllText((Join-Path $Destination $File), ($svg -join "`n").Replace("`r", '') + "`n")
}

Write-WriterChart FastUtf8 'UTF-8 input · SafeWrite off' 'fast-utf8.svg'
Write-WriterChart FastStrings 'String input · SafeWrite off' 'fast-strings.svg'
Write-WriterChart SafeUtf8 'UTF-8 input · SafeWrite on' 'safe-utf8.svg'
Write-WriterChart SafeStrings 'String input · SafeWrite on' 'safe-strings.svg'
