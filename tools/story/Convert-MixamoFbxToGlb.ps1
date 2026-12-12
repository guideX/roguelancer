<#
.SYNOPSIS
  Converts Mixamo FBX downloads (one character, one clip per file) into the GLB layout Roguelancer's
  story character catalog reads: Content/Characters/<Folder>/Models/<Model>.glb and .../Animations/<Clip>.glb.

.DESCRIPTION
  Uses Blender in background mode (tools/story/blender_fbx_to_glb.py). Source FBX files are read only.
  Every output is re-read and checked: same node table as the model (clips bind by node index) and a skin.
  Outputs go under Content/Characters, which is git-ignored: Mixamo characters and animations may be used in
  the game but are not redistributed through this repository (see docs/story/STORY2_CHARACTER_ASSET_INVENTORY.md).

.PARAMETER ModelFbx     FBX whose mesh/skeleton becomes the model (any clip file from the same character works).
.PARAMETER Folder       Catalog folder, e.g. Story/LibertyNavySecurityGuard or Prototype.
.PARAMETER ModelName    Output model file name, e.g. SecurityGuard.glb.
.PARAMETER Clips        Hashtable of output clip file name -> source FBX, e.g. @{ 'Idle.glb' = 'C:\dl\guard_idle.fbx' }.
.PARAMETER KeepModelAnimation  Keep the model FBX's own clip inside the model GLB (Prototype Adam convention: walk).
.PARAMETER Blender      Path to blender.exe (default: Blender 5.1 install location).

.EXAMPLE
  ./tools/story/Convert-MixamoFbxToGlb.ps1 -ModelFbx C:\dl\guard_idle.fbx -Folder Story/LibertyNavySecurityGuard `
      -ModelName SecurityGuard.glb -Clips @{ 'Idle.glb' = 'C:\dl\guard_idle.fbx' }
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$ModelFbx,
    [Parameter(Mandatory)] [string]$Folder,
    [Parameter(Mandatory)] [string]$ModelName,
    [hashtable]$Clips = @{},
    [switch]$KeepModelAnimation,
    [string]$Blender = 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe'
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script = Join-Path $PSScriptRoot 'blender_fbx_to_glb.py'
$root = Join-Path $repo (Join-Path 'Content/Characters' $Folder)
New-Item -ItemType Directory -Force -Path (Join-Path $root 'Models'), (Join-Path $root 'Animations') | Out-Null

function Convert-One([string]$source, [string]$target, [bool]$animate, [string]$clipName) {
    $args = @('--background', '--factory-startup', '--python', $script, '--', $source, $target)
    if (-not $animate) { $args += '--no-animation' }
    if ($clipName) { $args += @('--clip-name', $clipName) }
    $out = & $Blender @args 2>&1 | Out-String
    if (-not (Test-Path -LiteralPath $target)) { throw "Blender did not produce $target`n$out" }
    ($out -split "`n" | Where-Object { $_ -like '*[CONVERT]*' }) | ForEach-Object { Write-Host $_.Trim() }
}

function Get-GlbNodes([string]$path) {
    $bytes = [IO.File]::ReadAllBytes($path)
    $length = [BitConverter]::ToInt32($bytes, 12)
    $json = [Text.Encoding]::UTF8.GetString($bytes, 20, $length) | ConvertFrom-Json
    [pscustomobject]@{ Nodes = @($json.nodes | ForEach-Object { $_.name }); Skinned = [bool]$json.skins }
}

$modelOut = Join-Path $root "Models/$ModelName"
Convert-One (Resolve-Path $ModelFbx).Path $modelOut $KeepModelAnimation.IsPresent ([IO.Path]::GetFileNameWithoutExtension($ModelName))
$model = Get-GlbNodes $modelOut
if (-not $model.Skinned) { throw "$ModelName has no skin: not a rigged character" }
Write-Host "MODEL    $modelOut ($($model.Nodes.Count) nodes, skinned)"

$failures = 0
foreach ($name in $Clips.Keys) {
    $clipOut = Join-Path $root "Animations/$name"
    Convert-One (Resolve-Path $Clips[$name]).Path $clipOut $true ([IO.Path]::GetFileNameWithoutExtension($name))
    $clip = Get-GlbNodes $clipOut
    if (($clip.Nodes -join '|') -ne ($model.Nodes -join '|')) {
        Write-Host "MISMATCH $clipOut : node table differs from the model (different character or skeleton); the game will reject it"
        $failures++
    } else { Write-Host "CLIP     $clipOut (node table matches the model)" }
}
if ($failures -gt 0) { exit 1 }
Write-Host 'Done. Start the facility: the catalog picks these up automatically (F7 shows GENUINE MODEL).'
