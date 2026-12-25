$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

$outputPath = Join-Path $PSScriptRoot "app.ico"

function New-RoundedRectPath {
    param([float]$x, [float]$y, [float]$w, [float]$h, [float]$r)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-LightRecIconBitmap {
    param([int]$size)

    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$size
    $pad = $s * 0.05
    $box = $s - ($pad * 2)
    $radius = $s * 0.22

    # Base escura arredondada (estilo corporativo grafite)
    $bgPath = New-RoundedRectPath -x $pad -y $pad -w $box -h $box -r $radius
    $bgRect = New-Object System.Drawing.RectangleF($pad, $pad, $box, $box)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $bgRect,
        [System.Drawing.Color]::FromArgb(255, 42, 47, 57),
        [System.Drawing.Color]::FromArgb(255, 22, 25, 31),
        45.0
    )
    $g.FillPath($bgBrush, $bgPath)

    # Borda sutil externa
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 68, 76, 90), [Math]::Max(1.0, $s * 0.025))
    $g.DrawPath($borderPen, $bgPath)

    # Cantoneiras ciano (visiveis em tamanhos >= 32px para manter 16px limpo)
    if ($size -ge 32) {
        $m = $s * 0.19
        $len = $s * 0.13
        $cornerPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(230, 34, 195, 230), [Math]::Max(1.8, $s * 0.042))
        $cornerPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $cornerPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

        # Superior esquerdo
        $g.DrawLine($cornerPen, $m, $m + $len, $m, $m)
        $g.DrawLine($cornerPen, $m, $m, $m + $len, $m)
        # Superior direito
        $g.DrawLine($cornerPen, $s - $m - $len, $m, $s - $m, $m)
        $g.DrawLine($cornerPen, $s - $m, $m, $s - $m, $m + $len)
        # Inferior esquerdo
        $g.DrawLine($cornerPen, $m, $s - $m - $len, $m, $s - $m)
        $g.DrawLine($cornerPen, $m, $s - $m, $m + $len, $s - $m)
        # Inferior direito
        $g.DrawLine($cornerPen, $s - $m - $len, $s - $m, $s - $m, $s - $m)
        $g.DrawLine($cornerPen, $s - $m, $s - $m - $len, $s - $m, $s - $m)

        $cornerPen.Dispose()
    }

    # Anel escuro central (lente)
    $ringSize = $s * 0.58
    $ringOffset = ($s - $ringSize) / 2.0
    $ringBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 16, 18, 23))
    $g.FillEllipse($ringBrush, $ringOffset, $ringOffset, $ringSize, $ringSize)

    # Nucleo vermelho REC vibrante
    $recSize = $s * 0.42
    $recOffset = ($s - $recSize) / 2.0
    $recRect = New-Object System.Drawing.RectangleF($recOffset, $recOffset, $recSize, $recSize)
    $recBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $recRect,
        [System.Drawing.Color]::FromArgb(255, 255, 88, 88),
        [System.Drawing.Color]::FromArgb(255, 214, 38, 48),
        45.0
    )
    $g.FillEllipse($recBrush, $recRect)

    # Brilho especular discreto na lente
    if ($size -ge 24) {
        $hlSize = $recSize * 0.28
        $hlX = $recOffset + ($recSize * 0.20)
        $hlY = $recOffset + ($recSize * 0.16)
        $hlBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(140, 255, 255, 255))
        $g.FillEllipse($hlBrush, $hlX, $hlY, $hlSize, $hlSize)
        $hlBrush.Dispose()
    }

    $recBrush.Dispose()
    $ringBrush.Dispose()
    $borderPen.Dispose()
    $bgBrush.Dispose()
    $bgPath.Dispose()
    $g.Dispose()

    return $bmp
}

function Convert-BitmapToIcoEntryBytes {
    param([System.Drawing.Bitmap]$bmp, [bool]$usePng)

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    if ($usePng) {
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    else {
        $w = $bmp.Width
        $h = $bmp.Height

        # BITMAPINFOHEADER (40 bytes) para 32-bit ARGB
        $bw.Write([Int32]40)
        $bw.Write([Int32]$w)
        $bw.Write([Int32]($h * 2))
        $bw.Write([Int16]1)
        $bw.Write([Int16]32)
        $bw.Write([Int32]0)
        $bw.Write([Int32]($w * $h * 4))
        $bw.Write([Int32]0)
        $bw.Write([Int32]0)
        $bw.Write([Int32]0)
        $bw.Write([Int32]0)

        # Pixels BGRA bottom-up
        for ($y = $h - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $w; $x++) {
                $px = $bmp.GetPixel($x, $y)
                $bw.Write([Byte]$px.B)
                $bw.Write([Byte]$px.G)
                $bw.Write([Byte]$px.R)
                $bw.Write([Byte]$px.A)
            }
        }

        # AND Mask (padding de 4 bytes por linha)
        $rowStride = [int]([Math]::Ceiling($w / 32.0)) * 4
        $mask = New-Object byte[] ($rowStride * $h)
        $bw.Write($mask)
    }

    $bw.Flush()
    $bytes = $ms.ToArray()
    $bw.Dispose()
    $ms.Dispose()
    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 256)
$entries = @()

foreach ($sz in $sizes) {
    $bmp = Render-LightRecIconBitmap -size $sz
    $data = Convert-BitmapToIcoEntryBytes -bmp $bmp -usePng ($sz -ge 256)
    $bmp.Dispose()
    $entries += [PSCustomObject]@{
        Size = $sz
        Data = $data
    }
}

$fs = [System.IO.File]::Create($outputPath)
$writer = New-Object System.IO.BinaryWriter($fs)

# ICONDIR Header
$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]$entries.Count)

$offset = 6 + (16 * $entries.Count)

foreach ($entry in $entries) {
    $dim = if ($entry.Size -ge 256) { [Byte]0 } else { [Byte]$entry.Size }
    $writer.Write($dim)
    $writer.Write($dim)
    $writer.Write([Byte]0)
    $writer.Write([Byte]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]32)
    $writer.Write([UInt32]$entry.Data.Length)
    $writer.Write([UInt32]$offset)
    $offset += $entry.Data.Length
}

foreach ($entry in $entries) {
    $writer.Write($entry.Data)
}

$writer.Flush()
$writer.Dispose()
$fs.Dispose()

Write-Host "Icone gerado com sucesso: $outputPath (16, 24, 32, 48, 64 e 256 px)" -ForegroundColor Green