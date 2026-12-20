# Generates assets/DeepDim.ico: white half-filled circle on a dark rounded square,
# at 16/24/32/48/64/256 px, PNG-compressed entries (Vista+ ICO format).
# Run with Windows PowerShell or pwsh on Windows:  .\tools\New-Icon.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$out = Join-Path $PSScriptRoot '..\assets\DeepDim.ico'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null

function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    # rounded dark tile
    $r = [Math]::Max(2, $size * 0.22)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2; $w = $size - 1
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($w - $d, 0, $d, $d, 270, 90)
    $path.AddArc($w - $d, $w - $d, $d, $d, 0, 90)
    $path.AddArc(0, $w - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $tile = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 30, 30, 34))
    $g.FillPath($tile, $path)

    # half-filled circle
    $m = $size * 0.2; $c = $size - 2 * $m
    $penW = [Math]::Max(1.2, $size * 0.075)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), $penW
    $g.DrawEllipse($pen, $m, $m, $c, $c)
    $pie = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pie.AddPie($m, $m, $c, $c, 90, 180)
    $g.FillPath([System.Drawing.Brushes]::White, $pie)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    [byte[]]$bytes = $ms.ToArray()
    $images.Add($bytes)
}

$sizes = 16, 24, 32, 48, 64, 256
# Typed list: PowerShell pipelines would otherwise unroll/rewrap the byte arrays
$images = New-Object 'System.Collections.Generic.List[byte[]]'
foreach ($s in $sizes) { New-IconPng $s }

$fs = [System.IO.File]::Create($out)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $images[$i].Length
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$len); $bw.Write([uint32]$offset)
    $offset += $len
}
foreach ($img in $images) { $bw.Write($img) }
$bw.Dispose()
Write-Host "Wrote $((Resolve-Path $out).Path)"
