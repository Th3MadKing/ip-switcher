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

    # Everything sits on a 64 x 64 grid, centred on (32, 32).
    #   body outline   12..52 (40 x 40, corner radius 6), stroke 3 -> inner edge 13.5..50.5
    #   opening outline 21..43 (22 x 22), stroke 3 -> outer edge 19.5..44.5, inner 22.5..41.5
    #   shoulder at y = 33: wide contact section 9 high (22.5..31.5), neck 7 high (34.5..41.5)
    #   clear space between body and opening: 6 units on all four sides
    #   contacts: 8 x 1.25 wide, 1.0 gaps and 1.0 side margins: 8*1.25 + 7*1.0 + 2*1.0 = 19
    # Below 32 px the jack is drawn as filled shapes instead of strokes so the
    # silhouette survives.
    # GDI+ also has int overloads (DrawLine, FillEllipse, FillRectangle) that PowerShell
    # picks for double arguments and rounds to whole units; GDI+ coordinates are [single].
    $stroke = [single]3.0

    $tile = New-RoundedPath 4 4 56 56 14
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.RectangleF 0, 0, 64, 64),
        [System.Drawing.ColorTranslator]::FromHtml('#2E333A'),
        [System.Drawing.ColorTranslator]::FromHtml('#1A1D21'), 45)
    $g.FillPath($grad, $tile)

    $line = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#CDD5DF')), $stroke
    $line.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $cavityPoints = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF 21, 21),
        (New-Object System.Drawing.PointF 43, 21),
        (New-Object System.Drawing.PointF 43, 33),
        (New-Object System.Drawing.PointF 38, 33),
        (New-Object System.Drawing.PointF 38, 43),
        (New-Object System.Drawing.PointF 26, 43),
        (New-Object System.Drawing.PointF 26, 33),
        (New-Object System.Drawing.PointF 21, 33))

    # At 16 px the opening is widened a little so the keyhole silhouette survives.
    if ($size -le 16) {
        $scaled = @()
        foreach ($p in $cavityPoints) {
            $scaled += New-Object System.Drawing.PointF ([single](32 + ($p.X - 32) * 1.12)), ([single](32 + ($p.Y - 32) * 1.12))
        }
        $cavityPoints = [System.Drawing.PointF[]]$scaled
    }

    if ($size -le 32) {
        $face = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#CDD5DF'))
        $g.FillPath($face, (New-RoundedPath 12 12 40 40 6))
        $face.Dispose()
        $hole = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#10141A'))
        $g.FillPolygon($hole, $cavityPoints)
        $hole.Dispose()
    } else {
        $g.DrawPath($line, (New-RoundedPath 12 12 40 40 6))
        $cavity = New-Object System.Drawing.Drawing2D.GraphicsPath
        $cavity.AddPolygon($cavityPoints)
        $g.DrawPath($line, $cavity)
        $cavity.Dispose()
    }

    $goldColor = [System.Drawing.ColorTranslator]::FromHtml('#F0C052')
    if ($size -le 16) {
        # no contacts at this size; the keyed opening carries the shape
    } elseif ($size -le 32) {
        # one clean bar at tray/list sizes: eight 1.25-unit contacts would blur together
        $goldBrush = New-Object System.Drawing.SolidBrush $goldColor
        $g.FillRectangle($goldBrush, [single]22.5, [single]22.5, [single]19.0, [single]4.25)
        $goldBrush.Dispose()
    } else {
        $gold = New-Object System.Drawing.Pen $goldColor, ([single]1.25)
        $gold.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $gold.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        # centres 24.125 + 2.25 * i (i = 0..7) -> 24.125 .. 39.875, symmetric about 32;
        # round caps of radius 0.625: top 22.3 (0.2 into the top wall), bottom 26.75
        for ($i = 0; $i -lt 8; $i++) {
            $x = [single](24.125 + 2.25 * $i)
            $g.DrawLine($gold, $x, [single]22.925, $x, [single]26.125)
        }
        $gold.Dispose()
    }

    if ($size -gt 16) {
        $led = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 88, 214, 141))
        # top-right pocket: 1.0 clear of the body corner arc and the opening corner
        $r = if ($size -le 32) { [single]2.4 } else { [single]2.0 }
        $g.FillEllipse($led, [single](45.9 - $r), [single](16.5 - $r), [single]($r * 2), [single]($r * 2))
        $led.Dispose()
    }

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
