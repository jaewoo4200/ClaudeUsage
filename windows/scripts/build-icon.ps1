[CmdletBinding()]
param(
    [string]$OutputPath,
    [string]$LogoPath,
    [string]$SourcePath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$windowsRoot = Split-Path -Parent $PSScriptRoot
$assetDirectory = Join-Path $windowsRoot "src\ClaudeUsage.Windows\Assets"
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $assetDirectory "App.ico"
}
if ([string]::IsNullOrWhiteSpace($LogoPath)) {
    $LogoPath = Join-Path $assetDirectory "AppLogo.png"
}
if ([string]::IsNullOrWhiteSpace($SourcePath)) {
    $SourcePath = Join-Path (Split-Path -Parent $windowsRoot) "docs\assets\app-icon.png"
}

# The macOS artwork is 512 x 512 with a wide margin for its shadow. Windows icons fill their frame.
$tile = [System.Drawing.Rectangle]::new(48, 48, 416, 416)
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$logoSize = 256
$frames = [System.Collections.Generic.List[byte[]]]::new()

function New-ScaledBitmap {
    param(
        [Parameter(Mandatory)] [System.Drawing.Image]$Image,
        [Parameter(Mandatory)] [System.Drawing.Rectangle]$Region,
        [Parameter(Mandatory)] [int]$Size
    )

    $scaled = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $canvas = [System.Drawing.Graphics]::FromImage($scaled)
    $attributes = [System.Drawing.Imaging.ImageAttributes]::new()
    try {
        $canvas.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
        $canvas.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $canvas.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        # Without this the outermost pixels are blended with transparent black.
        $attributes.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)
        $canvas.DrawImage(
            $Image,
            [System.Drawing.Rectangle]::new(0, 0, $Size, $Size),
            $Region.X, $Region.Y, $Region.Width, $Region.Height,
            [System.Drawing.GraphicsUnit]::Pixel,
            $attributes)
    }
    finally {
        $attributes.Dispose()
        $canvas.Dispose()
    }
    return $scaled
}

$source = [System.Drawing.Image]::FromFile([System.IO.Path]::GetFullPath($SourcePath))
try {
    foreach ($size in $sizes) {
        $bitmap = New-ScaledBitmap -Image $source -Region $tile -Size $size
        try {
            $stream = [System.IO.MemoryStream]::new()
            $frameWriter = [System.IO.BinaryWriter]::new($stream)
            try {
                $pixelBytes = $size * $size * 4
                $maskStride = [Math]::Floor(($size + 31) / 32) * 4
                $maskBytes = $maskStride * $size

                $frameWriter.Write([int32]40)
                $frameWriter.Write([int32]$size)
                $frameWriter.Write([int32]($size * 2))
                $frameWriter.Write([uint16]1)
                $frameWriter.Write([uint16]32)
                $frameWriter.Write([uint32]0)
                $frameWriter.Write([uint32]$pixelBytes)
                $frameWriter.Write([int32]0)
                $frameWriter.Write([int32]0)
                $frameWriter.Write([uint32]0)
                $frameWriter.Write([uint32]0)

                for ($y = $size - 1; $y -ge 0; $y--) {
                    for ($x = 0; $x -lt $size; $x++) {
                        $color = $bitmap.GetPixel($x, $y)
                        $frameWriter.Write([byte]$color.B)
                        $frameWriter.Write([byte]$color.G)
                        $frameWriter.Write([byte]$color.R)
                        $frameWriter.Write([byte]$color.A)
                    }
                }

                $frameWriter.Write([byte[]]::new($maskBytes))
                $frameWriter.Flush()
                $frames.Add($stream.ToArray())
            }
            finally {
                $frameWriter.Dispose()
                $stream.Dispose()
            }
        }
        finally {
            $bitmap.Dispose()
        }
    }

    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $LogoPath) | Out-Null
    $whole = [System.Drawing.Rectangle]::new(0, 0, $source.Width, $source.Height)
    $logo = New-ScaledBitmap -Image $source -Region $whole -Size $logoSize
    try {
        $logo.Save($LogoPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $logo.Dispose()
    }
}
finally {
    $source.Dispose()
}

$directory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Force -Path $directory | Out-Null
$file = [System.IO.File]::Open($OutputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$writer = [System.IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)

    $offset = 6 + (16 * $frames.Count)
    for ($index = 0; $index -lt $frames.Count; $index++) {
        $size = $sizes[$index]
        $writer.Write([byte]($(if ($size -eq 256) { 0 } else { $size })))
        $writer.Write([byte]($(if ($size -eq 256) { 0 } else { $size })))
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$index].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$index].Length
    }

    foreach ($frame in $frames) {
        $writer.Write($frame)
    }
}
finally {
    $writer.Dispose()
    $file.Dispose()
}

Write-Output $OutputPath, $LogoPath
