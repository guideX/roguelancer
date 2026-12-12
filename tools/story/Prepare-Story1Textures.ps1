<#
.SYNOPSIS
    Reproducible STORY1 texture preparation for the Liberty Navy detention facility.

.DESCRIPTION
    Reads the owner's original source textures from NEWASSETS (never modified),
    downsamples them to 1024x1024 with high-quality bicubic filtering, and writes
    JPEG (quality 92) copies into Content/STORY/Detention/Textures. The resulting
    files are the only STORY1 textures referenced by Content/Content.mgcb.

    The 4096x4096 originals would otherwise build to ~85 MB uncompressed XNBs each.

    Usage (from the repository root):
        pwsh -File tools/story/Prepare-Story1Textures.ps1 -SourceRoot D:\dev\roguelancer\NEWASSETS

    The script prints SHA-256 hashes of every source and output so the result
    can be compared against docs/story/STORY1_ASSET_INVENTORY.md.
#>
param(
    [string]$SourceRoot = 'D:\dev\roguelancer\NEWASSETS',
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path,
    [int]$Size = 1024,
    [long]$JpegQuality = 92
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Output name -> source path relative to $SourceRoot.
$map = [ordered]@{
    'detention_wall_grey.jpg'     = 'Sci-Fi_07_Free\Metal_Grey_D_02.jpg'
    'detention_floor_dark.jpg'    = 'Sci-Fi_07_Free\Metal_Grey_D_03.jpg'
    'detention_navy_blue.jpg'     = 'Sci-Fi_07_Free\Metal_blue_D_01.jpg'
    'detention_security_red.jpg'  = 'Sci-Fi_07_Free\Metal_Red_D_01.jpg'
    'detention_sand_panel.jpg'    = 'Sci-Fi_07_Free\Metal_Sand_D_01.jpg'
    'detention_rust.jpg'          = 'Sci-Fi_07_Free\Rust_D_01.jpg'
}

$outputDirectory = Join-Path $RepositoryRoot 'Content\STORY\Detention\Textures'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$jpegCodec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }
$encoderParameters = New-Object System.Drawing.Imaging.EncoderParameters 1
$encoderParameters.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality, $JpegQuality)

foreach ($entry in $map.GetEnumerator()) {
    $sourcePath = Join-Path $SourceRoot $entry.Value
    if (-not (Test-Path $sourcePath)) { throw "Missing STORY1 source texture: $sourcePath" }
    $destinationPath = Join-Path $outputDirectory $entry.Key

    $source = [System.Drawing.Image]::FromFile($sourcePath)
    try {
        $bitmap = New-Object System.Drawing.Bitmap $Size, $Size
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
            # Wrap-mode tiling at the edges keeps the downsampled texture seamless.
            $attributes = New-Object System.Drawing.Imaging.ImageAttributes
            $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
            $graphics.DrawImage($source, (New-Object System.Drawing.Rectangle 0, 0, $Size, $Size), 0, 0, $source.Width, $source.Height, [System.Drawing.GraphicsUnit]::Pixel, $attributes)
            $bitmap.Save($destinationPath, $jpegCodec, $encoderParameters)
        }
        finally {
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
    finally {
        $source.Dispose()
    }

    $sourceHash = (Get-FileHash -Algorithm SHA256 $sourcePath).Hash
    $outputHash = (Get-FileHash -Algorithm SHA256 $destinationPath).Hash
    Write-Output ("{0} <- {1}`n    source sha256={2}`n    output sha256={3} bytes={4}" -f $entry.Key, $entry.Value, $sourceHash, $outputHash, (Get-Item $destinationPath).Length)
}
