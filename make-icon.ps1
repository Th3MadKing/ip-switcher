param([string]$Out = "app.ico", [string]$PreviewDir = "")
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
Add-Type -AssemblyName System.Drawing

function New-RoundedPath([double]$x, [double]$y, [double]$w, [double]$h, [double]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.ScaleTransform(($size / 64.0), ($size / 64.0))

    # Thin lines mush together when rasterised small: below 32 px the jack is drawn as
    # filled shapes instead of strokes, so the silhouette survives.
    $stroke = 3.0
    if ($size -le 32) { $stroke = 3.6 }

    $tile = New-RoundedPath 4 4 56 56 14
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.RectangleF 0, 0, 64, 64),
        [System.Drawing.ColorTranslator]::FromHtml('#2E333A'),
        [System.Drawing.ColorTranslator]::FromHtml('#1A1D21'), 45)
    $g.FillPath($grad, $tile)

    $line = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#CDD5DF')), $stroke
    $line.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $cavityPoints = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF 21, 18),
        (New-Object System.Drawing.PointF 43, 18),
        (New-Object System.Drawing.PointF 43, 29),
        (New-Object System.Drawing.PointF 38, 29),
        (New-Object System.Drawing.PointF 38, 37),
        (New-Object System.Drawing.PointF 26, 37),
        (New-Object System.Drawing.PointF 26, 29),
        (New-Object System.Drawing.PointF 21, 29))

    # At 16 px the gold contacts read as a floppy shutter, so they are dropped there.
    if ($size -le 16) {
        $scaled = @()
        foreach ($p in $cavityPoints) {
            $scaled += New-Object System.Drawing.PointF (32 + ($p.X - 32) * 1.15), (27.5 + ($p.Y - 27.5) * 1.10)
        }
        $cavityPoints = [System.Drawing.PointF[]]$scaled
    }

    if ($size -le 32) {
        $face = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#CDD5DF'))
        $g.FillPath($face, (New-RoundedPath 12 9 40 46 4))
        $face.Dispose()
        $hole = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#10141A'))
        $g.FillPolygon($hole, $cavityPoints)
        $hole.Dispose()
    } else {
        $g.DrawPath($line, (New-RoundedPath 12 9 40 46 4))
        $cavity = New-Object System.Drawing.Drawing2D.GraphicsPath
        $cavity.AddPolygon($cavityPoints)
        $g.DrawPath($line, $cavity)
        $cavity.Dispose()
    }

    $goldBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#F0C052'))
    if ($size -le 16) {
        # no contacts at this size; the keyed opening carries the shape
    } elseif ($size -le 24) {
        $g.FillRectangle($goldBrush, 22.0, 20.5, 20.0, 4.4)
    } else {
        $gold = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#F0C052')), 1.8
        $gold.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $gold.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        foreach ($x in 22.1, 24.9, 27.7, 30.5, 33.3, 36.1, 38.9, 41.7) {
            $g.DrawLine($gold, $x, 20, $x, 24)
        }
        $gold.Dispose()
    }

    if ($size -gt 16) {
        $led = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 88, 214, 141))
        $r = if ($size -le 32) { 2.6 } else { 2.2 }
        $g.FillEllipse($led, 46 - $r, 15 - $r, $r * 2, $r * 2)
        $led.Dispose()
    }

    $goldBrush.Dispose()
    $line.Dispose()
    $grad.Dispose()
    $g.Dispose()
    return $bmp
}

function Get-DibBytes([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width
    $h = $bmp.Height
    $rect = New-Object System.Drawing.Rectangle 0, 0, $w, $h
    $data = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $stride = $data.Stride
    $pixels = New-Object byte[] ($stride * $h)
    [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $pixels, 0, $pixels.Length)
    $bmp.UnlockBits($data)

    $maskRow = [int]([Math]::Ceiling($w / 32.0) * 4)
    $mask = New-Object byte[] ($maskRow * $h)

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    $bw.Write([int]40)                      # biSize
    $bw.Write([int]$w)                      # biWidth
    $bw.Write([int]($h * 2))                # biHeight (XOR + AND)
    $bw.Write([int16]1)                     # biPlanes
    $bw.Write([int16]32)                    # biBitCount
    $bw.Write([int]0)                       # biCompression
    $bw.Write([int]($stride * $h))          # biSizeImage
    $bw.Write([int]0); $bw.Write([int]0)    # ppm
    $bw.Write([int]0); $bw.Write([int]0)    # clr used/important
    for ($row = $h - 1; $row -ge 0; $row--) {
        $bw.Write($pixels, $row * $stride, $stride)
    }
    for ($row = $h - 1; $row -ge 0; $row--) {
        $bw.Write($mask, $row * $maskRow, $maskRow)
    }
    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Dispose(); $ms.Dispose()
    return ,$bytes
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$frames = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    if ($PreviewDir) {
        New-Item -ItemType Directory -Force -Path $PreviewDir | Out-Null
        $bmp.Save((Join-Path $PreviewDir "icon-$s.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    $frames += ,(Get-DibBytes $bmp)
    $bmp.Dispose()
}

$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($ms)
$bw.Write([int16]0)          # reserved
$bw.Write([int16]1)          # type: icon
$bw.Write([int16]$frames.Count)
$offset = 6 + 16 * $frames.Count
for ($i = 0; $i -lt $frames.Count; $i++) {
    $s = $sizes[$i]
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim)
    $bw.Write([byte]$dim)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([int16]1)
    $bw.Write([int16]32)
    $bw.Write([int]$frames[$i].Length)
    $bw.Write([int]$offset)
    $offset += $frames[$i].Length
}
foreach ($f in $frames) { $bw.Write($f) }
$bw.Flush()

$path = if ([System.IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $here $Out }
[System.IO.File]::WriteAllBytes($path, $ms.ToArray())
$bw.Dispose(); $ms.Dispose()
Write-Host "Icon written: $path ($($sizes.Count) sizes)" -ForegroundColor Green
