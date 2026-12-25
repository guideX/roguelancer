<#
.SYNOPSIS
  Builds the STORY5 on-foot combat clips from the owner's ALEX and SWAT Mixamo FBX folders.

.DESCRIPTION
  Writes skeleton-only GLBs to Content/Characters/Combat/Animations (git-ignored: Mixamo animations may be
  used in the game but are not redistributed through this public repository). The source folders are only read.
  Without these files the game still runs and combat rules are unchanged, but fighters keep their ordinary clips.

.PARAMETER SourceRoot  Folder that holds ALEX\ and SWAT\ (default: the owner's main checkout).
.PARAMETER Blender     Path to blender.exe.

.EXAMPLE
  ./tools/story/Build-CombatClips.ps1
#>
[CmdletBinding()]
param(
    [string]$SourceRoot = 'D:\dev\roguelancer',
    [string]$Blender = 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe'
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$script = Join-Path $PSScriptRoot 'blender_combat_clips.py'
$target = Join-Path $repo 'Content\Characters\Combat\Animations'
New-Item -ItemType Directory -Force -Path $target | Out-Null

$clips = [ordered]@{
    'CombatJab.glb'     = 'ALEX\Punching.fbx'
    'CombatCross.glb'   = 'ALEX\Punching2.fbx'
    'CombatHook.glb'    = 'ALEX\Hook Punch.fbx'
    'CombatKick.glb'    = 'ALEX\Kicking (1).fbx'
    'CombatHit.glb'     = 'ALEX\Receive Uppercut To The Face.fbx'
    'CombatStagger.glb' = 'ALEX\Taking Punch.fbx'
    'CombatFall.glb'    = 'ALEX\Death From Right.fbx'
    'CombatBlock.glb'   = 'SWAT\Center Block.fbx'
}
$pairs = @()
foreach ($name in $clips.Keys) {
    $source = Join-Path $SourceRoot $clips[$name]
    if (-not (Test-Path -LiteralPath $source)) { throw "Missing source clip: $source" }
    $pairs += $source, (Join-Path $target $name)
}
$out = & $Blender --background --factory-startup --python $script -- @pairs 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { throw "Blender failed:`n$out" }
foreach ($name in $clips.Keys) {
    $file = Join-Path $target $name
    if (-not (Test-Path -LiteralPath $file)) { throw "Blender did not produce $file`n$out" }
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.Substring(0, 16).ToLowerInvariant()
    Write-Host ("{0,-20} {1,8:N0} bytes  sha256 {2}...  <- {3}" -f $name, (Get-Item -LiteralPath $file).Length, $hash, $clips[$name])
}
