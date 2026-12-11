Add-Type -AssemblyName System.Drawing

$sizes = @(16, 32, 48, 64, 256)
$images = New-Object System.Collections.ArrayList

foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $d = [Math]::Max(4, [int]($s * 0.30))
    $r = $d / 2.0
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($s - $d, 0, $d, $d, 270, 90)
    $path.AddArc($s - $d, $s - $d, $d, $d, 0, 90)
    $path.AddArc(0, $s - $d, $d, $d, 90, 90)
    $path.CloseFigure()

    $bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 26, 26, 34))
    $g.FillPath($bg, $path)

    $borderPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(150, 255, 255, 255)), ([Math]::Max(1, $s / 32))
    $g.DrawPath($borderPen, $path)

    # red record dot
    $dot = $s * 0.34
    $red = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 86, 86))
    $g.FillEllipse($red, [int]($s * 0.16), [int](($s - $dot) / 2 + $s * 0.03), [int]$dot, [int]$dot)

    # green play triangle
    $green = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 120, 228, 145))
    $pts = @(
        (New-Object System.Drawing.PointF ([single]($s * 0.56), [single]($s * 0.26))),
        (New-Object System.Drawing.PointF ([single]($s * 0.86), [single]($s * 0.50))),
        (New-Object System.Drawing.PointF ([single]($s * 0.56), [single]($s * 0.74)))
    )
    $g.FillPolygon($green, $pts)

    $g.Dispose()
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    [void]$images.Add($ms.ToArray())
}

$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter($out)
$w.Write([UInt16]0)
$w.Write([UInt16]1)
$w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $b = $images[$i]
    $dim = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$dim)
    $w.Write([byte]$dim)
    $w.Write([byte]0)
    $w.Write([byte]0)
    $w.Write([UInt16]1)
    $w.Write([UInt16]32)
    $w.Write([UInt32]$b.Length)
    $w.Write([UInt32]$offset)
    $offset += $b.Length
}
foreach ($b in $images) { $w.Write($b) }
$w.Flush()
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot "src\app.ico"), $out.ToArray())
Write-Host ("Icon written: " + (Join-Path $PSScriptRoot "src\app.ico"))
