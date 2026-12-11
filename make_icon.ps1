param(
    [string]$SourceImage = ""
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$masterSize = 1024
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$images = New-Object System.Collections.ArrayList

function New-RoundedPath([System.Drawing.RectangleF]$r, [single]$radius) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $p.AddArc($r.X, $r.Y, $d, $d, 180, 90)
    $p.AddArc($r.Right - $d, $r.Y, $d, $d, 270, 90)
    $p.AddArc($r.Right - $d, $r.Bottom - $d, $d, $d, 0, 90)
    $p.AddArc($r.X, $r.Bottom - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

$master = New-Object System.Drawing.Bitmap $masterSize, $masterSize, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($master)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$g.Clear([System.Drawing.Color]::Transparent)

if ($SourceImage -and (Test-Path $SourceImage)) {
    $src = [System.Drawing.Image]::FromFile((Resolve-Path $SourceImage))
    try {
        $side = [Math]::Min($src.Width, $src.Height)
        $sx = [int](($src.Width - $side) / 2)
        $sy = [int](($src.Height - $side) / 2)
        $dest = New-Object System.Drawing.Rectangle 0, 0, $masterSize, $masterSize
        $g.DrawImage($src, $dest, $sx, $sy, $side, $side, [System.Drawing.GraphicsUnit]::Pixel)
    }
    finally { $src.Dispose() }
} else {
    $rect = New-Object System.Drawing.RectangleF 0, 0, $masterSize, $masterSize
    $path = New-RoundedPath $rect 220
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point 0, 0),
        (New-Object System.Drawing.Point $masterSize, $masterSize),
        [System.Drawing.Color]::FromArgb(255, 34, 34, 48),
        [System.Drawing.Color]::FromArgb(255, 8, 8, 14))
    $g.FillPath($bg, $path)

    $border = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(80, 255, 255, 255)), 7
    $g.DrawPath($border, $path)

    # soft glow behind the mark
    $glow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(35, 90, 220, 255))
    $g.FillEllipse($glow, 190, 190, 644, 644)

    # T bar + stem
    $white = [System.Drawing.Color]::FromArgb(248, 248, 252)
    $bar = New-Object System.Drawing.Pen $white, 92
    $bar.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $bar.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($bar, 250, 360, 774, 360)

    $stem = New-Object System.Drawing.Pen $white, 92
    $stem.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $stem.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($stem, 512, 360, 512, 760)

    # red record dot (left)
    $red = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 245, 66, 76))
    $g.FillEllipse($red, 205, 275, 170, 170)
    $redHi = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(120, 255, 255, 255))
    $g.FillEllipse($redHi, 238, 300, 52, 38)

    # green play triangle (right)
    $green = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 86, 230, 150))
    $pts = @(
        (New-Object System.Drawing.PointF 690, 280),
        (New-Object System.Drawing.PointF 810, 360),
        (New-Object System.Drawing.PointF 690, 440)
    )
    $g.FillPolygon($green, $pts)

    # subtle bottom shine
    $shine = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(18, 255, 255, 255))
    $g.FillEllipse($shine, 140, 640, 744, 260)

    $bg.Dispose(); $border.Dispose(); $glow.Dispose(); $bar.Dispose(); $stem.Dispose()
    $red.Dispose(); $redHi.Dispose(); $green.Dispose(); $shine.Dispose(); $path.Dispose()
}

$g.Dispose()

foreach ($s in $sizes) {
    $small = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $sg = [System.Drawing.Graphics]::FromImage($small)
    $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $sg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $sg.DrawImage($master, 0, 0, $s, $s)
    $sg.Dispose()
    $ms = New-Object IO.MemoryStream
    $small.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $small.Dispose()
    [void]$images.Add($ms.ToArray())
}
$master.Dispose()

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
