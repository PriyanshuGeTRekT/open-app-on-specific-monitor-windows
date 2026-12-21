# Generates src\MonitorPin.ico (16-256 px) and docs\icon.png for MonitorPin using System.Drawing (no extra installs).
# Usage: powershell -ExecutionPolicy Bypass -File tools\make_icon.ps1
# Design: rose->orange rounded square, white monitor with a map pin.
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Render-Icon([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([System.Drawing.Color]::Transparent)
    $small = $s -le 32
    $m = if ($small) { 0 } else { $s * 0.06 }
    $rad = $s * 0.22
    $tile = New-RoundRect $m $m ($s - 2 * $m) ($s - 2 * $m) $rad

    if (-not $small) {
        $sh = New-RoundRect $m ($m + $s * 0.02) ($s - 2 * $m) ($s - 2 * $m) $rad
        $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(60, 0, 0, 0))), $sh)
    }
    $sky = [System.Drawing.Color]::FromArgb(0xFB, 0x71, 0x85); $vio = [System.Drawing.Color]::FromArgb(0xF9, 0x73, 0x16)
    $gb = New-Object System.Drawing.Drawing2D.LinearGradientBrush ((New-Object System.Drawing.RectangleF 0, 0, $s, $s)), $sky, $vio, 45.0
    $g.FillPath($gb, $tile)

    # soft highlight on the upper half
    $g.SetClip($tile)
    $hl = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(34, 255, 255, 255))
    $g.FillEllipse($hl, - $s * 0.3, - $s * 0.75, $s * 1.6, $s * 1.17)
    $g.ResetClip()

    $white = [System.Drawing.Brushes]::White
    $k = if ($small) { 1.1 } else { 1.0 }
    # monitor outline
    $lw = $s * 0.055 * $k
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), $lw
    $pen.LineJoin = 'Round'
    $mx = $s * 0.20; $my = $s * 0.24; $mw = $s * 0.60; $mh = $s * 0.40
    $scr = New-RoundRect $mx $my $mw $mh ($s * 0.05)
    $g.DrawPath($pen, $scr)
    # stand
    $g.FillRectangle($white, ($s * 0.5 - $s * 0.035 * $k), ($my + $mh), ($s * 0.07 * $k), ($s * 0.09))
    $base = New-RoundRect ($s * 0.33) ($my + $mh + $s * 0.08) ($s * 0.34) ($s * 0.055 * $k) ($s * 0.025)
    $g.FillPath($white, $base)
    # map pin on the screen
    $pcx = $s * 0.5; $pr = $s * 0.115 * $k; $pcy = $my + $mh * 0.42
    $pin = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pin.AddArc(($pcx - $pr), ($pcy - $pr), (2 * $pr), (2 * $pr), 150, 240)
    $pin.AddLine(($pcx + $pr * [math]::Cos([math]::PI / 6)), ($pcy + $pr * 0.5), $pcx, ($pcy + $pr * 1.85))
    $pin.CloseFigure()
    $g.FillPath($white, $pin)
    $dot = $pr * 0.42
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(0xF9, 0x73, 0x16))), ($pcx - $dot), ($pcy - $dot), (2 * $dot), (2 * $dot))
    $g.Dispose()
    return $bmp
}

function Get-DibBytes([System.Drawing.Bitmap]$b) {
    $w = $b.Width; $h = $b.Height
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    $bw.Write([int]40); $bw.Write([int]$w); $bw.Write([int]($h * 2)); $bw.Write([int16]1); $bw.Write([int16]32)
    $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0); $bw.Write([int]0)
    for ($y = $h - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $w; $x++) {
            $c = $b.GetPixel($x, $y)
            $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A)
        }
    }
    $maskRow = [int]([math]::Ceiling($w / 32.0) * 4)
    $bw.Write((New-Object byte[] ($maskRow * $h)))
    $bw.Flush()
    return $ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = @()
foreach ($n in $sizes) {
    # render large and downsample for smooth edges
    $big = Render-Icon ([math]::Max(256, $n * 4))
    $bmp = New-Object System.Drawing.Bitmap $n, $n, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
    $g.DrawImage($big, 0, 0, $n, $n); $g.Dispose(); $big.Dispose()
    if ($n -eq 256) {
        $ms = New-Object System.IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $data = $ms.ToArray()
        $bmp.Save((Join-Path $root 'docs\icon.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    } else { $data = Get-DibBytes $bmp }
    $images += , @($n, $data)
    $bmp.Dispose()
}

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $n = $img[0]; $len = $img[1].Length
    $dim = if ($n -ge 256) { 0 } else { $n }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$len); $w.Write([int]$offset)
    $offset += $len
}
foreach ($img in $images) { $w.Write([byte[]]$img[1]) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $root 'src\MonitorPin.ico'), $out.ToArray())
Write-Output "Wrote src\MonitorPin.ico and docs\icon.png"


