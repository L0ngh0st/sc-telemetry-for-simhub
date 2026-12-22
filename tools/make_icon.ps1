# make_icon.ps1 - draws the plugin's logo as a Windows icon, bridge/SC-Telemetry-Bridge.ico.
# Same shapes and colours as plugin/Logo.cs, docs/images/logo.svg and bridge/bridge_app.py (draw_logo):
# change all four together.
# The words "for SimHub" are left out: they cannot be read at icon size.
# Run:  pwsh tools/make_icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$root = Split-Path $PSScriptRoot -Parent

$teal  = [Windows.Media.Color]::FromRgb(0x2E, 0xC4, 0xB6)
$white = [Windows.Media.Color]::FromRgb(0xF2, 0xF6, 0xF8)
$plate = [Windows.Media.Color]::FromRgb(0x0B, 0x11, 0x16)
$ring  = [Windows.Media.Geometry]::Parse('M157.4,24.0A92,92 0 0 1 139.1,198.0 M100.9,198.0A92,92 0 0 1 82.6,24.0')
$spear = [Windows.Media.Geometry]::Parse('M 120,10 135,84 105,84 Z')
$tee   = [Windows.Media.Geometry]::Parse('M 46,94 194,94 138,118 120,194 102,118 Z')

# The mark spans about x 28..212 and y 10..203; the square plate centres it.
$plateRect = [Windows.Rect]::new(8, -4, 224, 224)

function New-IconPng([int]$size) {
    # Small sizes get a thicker ring, like the plugin's menu icon, so it does not vanish.
    $ringWidth = if ($size -le 32) { 14 } else { 9 }
    $visual = [Windows.Media.DrawingVisual]::new()
    $c = $visual.RenderOpen()
    $scale = $size / $plateRect.Width
    $c.PushTransform([Windows.Media.MatrixTransform]::new($scale, 0, 0, $scale, -$plateRect.X * $scale, -$plateRect.Y * $scale))
    $c.DrawRoundedRectangle([Windows.Media.SolidColorBrush]::new($plate), $null, $plateRect, 36, 36)
    $c.DrawGeometry($null, [Windows.Media.Pen]::new([Windows.Media.SolidColorBrush]::new($teal), $ringWidth), $ring)
    $c.DrawGeometry([Windows.Media.SolidColorBrush]::new($teal), $null, $spear)
    $c.DrawGeometry([Windows.Media.SolidColorBrush]::new($white), $null, $tee)
    $c.Pop(); $c.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    return ,$stream.ToArray()
}

# An .ico file: a header, one directory entry per size, then each image as PNG.
$sizes = 16, 24, 32, 48, 64, 128, 256
$images = foreach ($s in $sizes) { ,(New-IconPng $s) }
$out = [IO.MemoryStream]::new()
$w = [IO.BinaryWriter]::new($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i] % 256   # 256 is written as 0
    $w.Write([byte]$s); $w.Write([byte]$s); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($img in $images) { $w.Write($img) }
$w.Flush()
[IO.File]::WriteAllBytes("$root/bridge/SC-Telemetry-Bridge.ico", $out.ToArray())
Write-Host "Wrote $root/bridge/SC-Telemetry-Bridge.ico ($($sizes -join ', ') px)"
