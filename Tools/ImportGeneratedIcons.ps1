# Mechanical size conversion only. Original generated artwork and alpha remain in Artwork/v2/source.
param([int]$Size = 256)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$source = Join-Path $root 'Artwork/v2/source'
$destination = Join-Path $root 'Client/Assets/Icons'
foreach ($index in 0..26) {
    $name = 'perk-{0:00}.png' -f $index
    if (!(Test-Path -LiteralPath (Join-Path $source $name))) { throw "Missing generated artwork: $name" }
}
foreach ($index in 0..26) {
    $name = 'perk-{0:00}.png' -f $index
    $original = [System.Drawing.Image]::FromFile((Join-Path $source $name))
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.DrawImage($original, [System.Drawing.Rectangle]::new(0, 0, $Size, $Size))
        $bitmap.Save((Join-Path $destination $name), [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose(); $original.Dispose() }
}
Write-Output "Imported 27 generated icons at ${Size}x${Size}, preserving transparent backgrounds."
