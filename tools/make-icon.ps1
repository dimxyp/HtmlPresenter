<#
.SYNOPSIS
    Draws the HTML Presenter icon in every size Windows uses and writes src\HtmlPresenter\app.ico.

.DESCRIPTION
    A black rounded square with a blue presentation screen and a white speaker-notes card.
    -Preview also saves a 256 px PNG next to the icon for a quick look.
#>
[CmdletBinding()]
param([switch]$Preview)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$output = Join-Path $PSScriptRoot '..\src\HtmlPresenter\app.ico'
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256

function New-RoundedRectangle([float]$X, [float]$Y, [float]$Width, [float]$Height, [float]$Radius) {
    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $diameter = $Radius * 2
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90)
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    $path
}

function New-Gradient([float]$Top, [float]$Bottom, [Drawing.Color]$From, [Drawing.Color]$To) {
    New-Object Drawing.Drawing2D.LinearGradientBrush ((New-Object Drawing.PointF 0, $Top), (New-Object Drawing.PointF 0, $Bottom), $From, $To)
}

# Drawn on a 256 x 256 grid and scaled, so every size has the same shapes.
function New-IconBitmap([int]$Size) {
    $bitmap = New-Object Drawing.Bitmap $Size, $Size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.ScaleTransform($Size / 256, $Size / 256)

    $tile = New-RoundedRectangle 6 6 244 244 54
    $g.FillPath((New-Gradient 6 250 ([Drawing.Color]::FromArgb(40, 40, 44)) ([Drawing.Color]::FromArgb(4, 4, 6))), $tile)
    $g.DrawPath((New-Object Drawing.Pen ([Drawing.Color]::FromArgb(78, 78, 86)), 4), $tile)

    $stand = [Drawing.Color]::FromArgb(150, 160, 175)
    $g.FillRectangle((New-Object Drawing.SolidBrush $stand), 112, 168, 22, 30)
    $g.FillPath((New-Object Drawing.SolidBrush $stand), (New-RoundedRectangle 76 192 94 16 8))

    $screen = New-RoundedRectangle 30 46 186 128 16
    $g.FillPath((New-Gradient 46 174 ([Drawing.Color]::FromArgb(92, 190, 255)) ([Drawing.Color]::FromArgb(0, 102, 204))), $screen)
    $white = New-Object Drawing.SolidBrush ([Drawing.Color]::White)
    $g.FillPath($white, (New-RoundedRectangle 52 70 98 18 9))
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(170, 255, 255, 255))), (New-RoundedRectangle 52 100 66 13 6.5))

    $card = New-RoundedRectangle 146 122 88 106 14
    $g.DrawPath((New-Object Drawing.Pen ([Drawing.Color]::FromArgb(10, 10, 12)), 14), $card)
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(246, 246, 248))), $card)
    $line = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(40, 44, 52))
    foreach ($top in 146, 170, 194) {
        $width = if ($top -eq 194) { 36 } else { 56 }
        $g.FillPath($line, (New-RoundedRectangle 162 $top $width 11 5.5))
    }

    $g.Dispose()
    $bitmap
}

$frames = foreach ($size in $sizes) {
    $bitmap = New-IconBitmap $size
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    if ($Preview -and $size -eq 256) { $bitmap.Save([IO.Path]::ChangeExtension([IO.Path]::GetFullPath($output), '.png'), [Drawing.Imaging.ImageFormat]::Png) }
    $bitmap.Dispose()
    , @($size, $stream.ToArray())
}

# ICO file: header, one directory entry per size, then the PNG images.
$file = New-Object IO.MemoryStream
$writer = New-Object IO.BinaryWriter $file
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($frame in $frames) {
    $dimension = [byte]($frame[0] % 256)
    $writer.Write($dimension)
    $writer.Write($dimension)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$frame[1].Length)
    $writer.Write([uint32]$offset)
    $offset += $frame[1].Length
}
foreach ($frame in $frames) { $writer.Write([byte[]]$frame[1]) }
$writer.Flush()
[IO.File]::WriteAllBytes([IO.Path]::GetFullPath($output), $file.ToArray())
Write-Host "Wrote $([IO.Path]::GetFullPath($output)) ($($sizes -join ', ') px)"
