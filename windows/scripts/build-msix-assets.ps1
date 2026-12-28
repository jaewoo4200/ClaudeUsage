[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$outputPath = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$sourcePath = Join-Path $repoRoot "docs\assets\app-icon.png"
# The part of the 512 x 512 artwork without the margin for its shadow.
$tile = [System.Drawing.Rectangle]::new(48, 48, 416, 416)

function New-ClaudeUsageLogo {
    param(
        [Parameter(Mandatory)] [System.Drawing.Image]$Source,
        [Parameter(Mandatory)] [int]$Width,
        [Parameter(Mandatory)] [int]$Height,
        [Parameter(Mandatory)] [double]$Share,
        [Parameter(Mandatory)] [string]$Path
    )

    $bitmap = [System.Drawing.Bitmap]::new(
        $Width,
        $Height,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $attributes = [System.Drawing.Imaging.ImageAttributes]::new()
    try {
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)

        $size = [int][Math]::Round([Math]::Min($Width, $Height) * $Share)
        $left = [int][Math]::Floor(($Width - $size) / 2)
        $top = [int][Math]::Floor(($Height - $size) / 2)
        $graphics.DrawImage(
            $Source,
            [System.Drawing.Rectangle]::new($left, $top, $size, $size),
            $tile.X, $tile.Y, $tile.Width, $tile.Height,
            [System.Drawing.GraphicsUnit]::Pixel,
            $attributes)
        $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $attributes.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

# Share is the part of the shorter side that the icon covers. Small logos fill their frame.
$assets = @(
    @{ Name = "StoreLogo.png"; Width = 50; Height = 50; Share = 1.0 },
    @{ Name = "Square44x44Logo.png"; Width = 44; Height = 44; Share = 1.0 },
    @{ Name = "Square150x150Logo.png"; Width = 150; Height = 150; Share = 0.66 },
    @{ Name = "Wide310x150Logo.png"; Width = 310; Height = 150; Share = 0.66 }
)

$source = [System.Drawing.Image]::FromFile($sourcePath)
try {
    foreach ($asset in $assets) {
        New-ClaudeUsageLogo `
            -Source $source `
            -Width $asset.Width `
            -Height $asset.Height `
            -Share $asset.Share `
            -Path (Join-Path $outputPath $asset.Name)
    }
}
finally {
    $source.Dispose()
}

$assets | ForEach-Object { Join-Path $outputPath $_.Name }
