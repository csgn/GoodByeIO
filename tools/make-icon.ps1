# GoodByeIO uygulama ikonunu (kalkan + tik) cok boyutlu .ico olarak uretir.
param([string]$Out = "$PSScriptRoot\..\src\GoodByeIO\app.ico")
Add-Type -AssemblyName System.Drawing
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $m = [Math]::Max(1, $s * 0.04)
    $x = $m; $y = $m; $w = $s - 2 * $m; $h = $s - 2 * $m
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddLine($x + $w * 0.5, $y, $x + $w * 0.92, $y + $h * 0.15)
    $p.AddBezier($x + $w * 0.92, $y + $h * 0.15, $x + $w * 0.95, $y + $h * 0.62, $x + $w * 0.75, $y + $h * 0.85, $x + $w * 0.5, $y + $h)
    $p.AddBezier($x + $w * 0.5, $y + $h, $x + $w * 0.25, $y + $h * 0.85, $x + $w * 0.05, $y + $h * 0.62, $x + $w * 0.08, $y + $h * 0.15)
    $p.CloseFigure()
    $rect = New-Object System.Drawing.RectangleF $x, $y, $w, $h
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(37, 99, 235)), ([System.Drawing.Color]::FromArgb(11, 18, 32)), 90.0
    $g.FillPath($br, $p)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.5, $w * 0.11))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $pts = @(
        (New-Object System.Drawing.PointF ($x + $w * 0.30), ($y + $h * 0.50)),
        (New-Object System.Drawing.PointF ($x + $w * 0.45), ($y + $h * 0.65)),
        (New-Object System.Drawing.PointF ($x + $w * 0.72), ($y + $h * 0.36)))
    $g.DrawLines($pen, $pts)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,$ms.ToArray()
    $bmp.Dispose()
}
$fs = [System.IO.File]::Create($Out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$d.Length); $bw.Write([UInt32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $bw.Write($d) }
$bw.Close()
Write-Output "icon written: $Out"
