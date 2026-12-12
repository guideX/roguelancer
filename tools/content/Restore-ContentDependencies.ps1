<#
.SYNOPSIS
  Restores (or verifies) content sources that Roguelancer deliberately keeps out of git.

.DESCRIPTION
  Reads tools/content/content-dependencies.json. For each entry it checks the file
  in this checkout against the recorded size and SHA-256. Missing files are copied
  from -Source (the owner's main checkout by default) only when the source copy has
  the recorded hash. Optional STATION2 textures that are byte-identical members of
  the committed p_79_spaceStation_sf.zip are extracted from that zip instead.
  Existing files are never overwritten. Nothing is fetched from the network.

.PARAMETER Source        Folder holding the original files (default: manifest defaultSource).
.PARAMETER IncludeOptional  Also restore entries that the content build does not reference.
.PARAMETER VerifyOnly    Report status only; copy nothing. Exit code 1 if a required file is missing or wrong.

.EXAMPLE
  powershell -File tools/content/Restore-ContentDependencies.ps1 -VerifyOnly
  powershell -File tools/content/Restore-ContentDependencies.ps1 -Source D:\dev\roguelancer
#>
[CmdletBinding()]
param(
    [string]$Source,
    [switch]$IncludeOptional,
    [switch]$VerifyOnly
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'content-dependencies.json') | ConvertFrom-Json
if (-not $Source) { $Source = $manifest.defaultSource }

function Get-Sha([string]$path) { (Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash.ToUpperInvariant() }

$zipMembers = @{
    'Content/STATIONS/STATION2/textures/station_1_albedo.jpeg'    = 'station_1_albedo.jpg'
    'Content/STATIONS/STATION2/textures/station_1_metallic.jpeg'  = 'station_1_metallic.jpg'
    'Content/STATIONS/STATION2/textures/station_1_roughness.jpeg' = 'station_1_roughness.jpg'
}
$zipPath = Join-Path $repo 'Content/STATIONS/STATION2/source/p_79_spaceStation_sf.zip'

$failures = 0
foreach ($entry in $manifest.files) {
    $target = Join-Path $repo $entry.path
    $kind = if ($entry.required) { 'required' } else { 'optional' }
    if (Test-Path -LiteralPath $target) {
        $ok = ((Get-Item -LiteralPath $target).Length -eq $entry.bytes) -and ((Get-Sha $target) -eq $entry.sha256.ToUpperInvariant())
        if ($ok) { Write-Host "OK       [$kind] $($entry.path)" }
        else { Write-Host "MISMATCH [$kind] $($entry.path) (left untouched)"; if ($entry.required) { $failures++ } }
        continue
    }
    if (-not $entry.required -and -not $IncludeOptional) { Write-Host "SKIP     [$kind] $($entry.path) (not used by the content build)"; continue }
    if ($VerifyOnly) { Write-Host "MISSING  [$kind] $($entry.path)"; if ($entry.required) { $failures++ }; continue }

    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    if ($zipMembers.ContainsKey($entry.path) -and (Test-Path -LiteralPath $zipPath)) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
        try {
            $member = $zip.Entries | Where-Object { $_.Name -eq $zipMembers[$entry.path] } | Select-Object -First 1
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($member, $target, $false)
        } finally { $zip.Dispose() }
        $from = 'committed zip'
    } else {
        $origin = Join-Path $Source $entry.path
        if (-not (Test-Path -LiteralPath $origin)) { Write-Host "MISSING  [$kind] $($entry.path) (not in $Source)"; if ($entry.required) { $failures++ }; continue }
        if ((Get-Sha $origin) -ne $entry.sha256.ToUpperInvariant()) { Write-Host "REFUSED  [$kind] $($entry.path) (source hash differs from manifest)"; if ($entry.required) { $failures++ }; continue }
        Copy-Item -LiteralPath $origin -Destination $target
        $from = $Source
    }
    if ((Get-Sha $target) -eq $entry.sha256.ToUpperInvariant()) { Write-Host "RESTORED [$kind] $($entry.path) from $from" }
    else { Write-Host "FAILED   [$kind] $($entry.path) (hash differs after restore)"; Remove-Item -LiteralPath $target; if ($entry.required) { $failures++ } }
}
if ($failures -gt 0) { Write-Host "$failures required content file(s) missing or invalid."; exit 1 }
Write-Host 'All required external content is present and verified.'
