# Draws the icons and the installer picture:
#   IMG\logo\app.ico          program, shortcuts and installer
#   IMG\logo\tray-dark.ico    tray icon for dark taskbars, tray-light.ico for light ones
#   build\installerSidebar.bmp picture on the last page of the installer
# Every size is drawn on its own, so the wings stay crisp instead of being scaled down from 256 px.
# Keep this file ASCII: Windows PowerShell 5.1 misreads UTF-8 without BOM.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\IMG\logo'
$color = { param($hex) [System.Drawing.ColorTranslator]::FromHtml($hex) }

# The wings of logo2.png, in its 500 x 500 coordinates
$wings = @('340,19', '240,232', '270,342'), @('430,122', '407,267', '280,342'),
    @('160,342', '113,441', '262,350'), @('272,355', '281,391', '184,480')
$left = 113; $top = 19; $width = 317; $height = 461

function Add-Tile($g, $size) {
    $d = $size * 0.44 # corner diameter
    $shape = New-Object System.Drawing.Drawing2D.GraphicsPath
    $shape.AddArc(0, 0, $d, $d, 180, 90); $shape.AddArc($size - $d, 0, $d, $d, 270, 90)
    $shape.AddArc($size - $d, $size - $d, $d, $d, 0, 90); $shape.AddArc(0, $size - $d, $d, $d, 90, 90)
    $shape.CloseFigure()
    $area = New-Object System.Drawing.RectangleF -1, -1, ($size + 2), ($size + 2)
    $fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush $area, (& $color '#5B2C9C'), (& $color '#1D1035'), 60
    $g.FillPath($fill, $shape)
    $fill.Dispose(); $shape.Dispose()
}

function New-Png($size, $from, $to, $tile = $false) {
    $scale = 8 # draw large, then average down
    $big = New-Object System.Drawing.Bitmap ($size * $scale), ($size * $scale)
    $g = [System.Drawing.Graphics]::FromImage($big)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    # Outline in icon pixels: without it the wing tips fade away
    $line = [Math]::Max(0.8, $size * 0.042)
    # On a tile the logo leaves a margin, except that small icons need every pixel
    $inner = if (-not $tile) { $size } elseif ($size -le 24) { $size * 0.84 } else { $size * 0.74 }
    # The logo is narrow. Small icons are drawn wider, so there is a visible gap between the wings
    $stretch = if ($size -le 20) { 1.3 } elseif ($size -le 28) { 1.15 } else { 1 }
    $fit = ($inner - $line) / $height
    $g.ScaleTransform($scale, $scale)
    if ($tile) { Add-Tile $g $size }
    $g.TranslateTransform(($size - $width * $fit * $stretch) / 2, ($size - $inner + $line) / 2)
    $g.ScaleTransform($fit * $stretch, $fit)
    $g.TranslateTransform(-$left, -$top)
    $area = New-Object System.Drawing.RectangleF ($left - 40), ($top - 40), ($width + 80), ($height + 80)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $area, $from, $to, 90
    $pen = New-Object System.Drawing.Pen $brush, ($line / $fit)
    $pen.LineJoin = 'Round'
    foreach ($wing in $wings) {
        $points = [System.Drawing.Point[]]$wing
        $g.FillPolygon($brush, $points); $g.DrawPolygon($pen, $points)
    }
    $small = New-Object System.Drawing.Bitmap $size, $size
    $s = [System.Drawing.Graphics]::FromImage($small)
    $s.InterpolationMode = 'HighQualityBicubic'; $s.PixelOffsetMode = 'HighQuality'; $s.CompositingMode = 'SourceCopy'
    $wrap = New-Object System.Drawing.Imaging.ImageAttributes
    $wrap.SetWrapMode('TileFlipXY')
    $s.DrawImage($big, (New-Object System.Drawing.Rectangle 0, 0, $size, $size), 0, 0, $big.Width, $big.Height, 'Pixel', $wrap)
    $stream = New-Object System.IO.MemoryStream
    $small.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $wrap.Dispose(); $s.Dispose(); $small.Dispose(); $pen.Dispose(); $brush.Dispose(); $g.Dispose(); $big.Dispose()
    , $stream.ToArray()
}

function Save-Icon($name, $from, $to, $sizes, $tile) {
    $images = foreach ($size in $sizes) { , (New-Png $size $from $to $tile) }
    $writer = New-Object System.IO.BinaryWriter ([System.IO.File]::Create((Join-Path $out $name)))
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $side = [byte]($sizes[$i] % 256) # 0 means 256
        $writer.Write($side); $writer.Write($side); $writer.Write([uint16]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image) }
    $writer.Dispose()
}

$small = 16, 20, 24, 28, 32, 40, 48, 64 # 100% to 400% display scaling
Save-Icon 'tray-dark.ico' (& $color '#F1DEFF') (& $color '#C48BFF') $small $false
Save-Icon 'tray-light.ico' (& $color '#5A1FA8') (& $color '#8A2BC2') $small $false
Save-Icon 'app.ico' (& $color '#FBF3FF') (& $color '#C791FF') ($small + 96, 128, 256) $true

# Installer picture, twice the 164 x 314 it is shown at so it stays sharp on scaled displays
$picture = New-Object System.Drawing.Bitmap 328, 628, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
$g = [System.Drawing.Graphics]::FromImage($picture)
$area = New-Object System.Drawing.Rectangle 0, 0, 328, 628
$fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush $area, (& $color '#4A2484'), (& $color '#100D18'), 75
$g.FillRectangle($fill, $area)
$logo = [System.Drawing.Image]::FromStream((New-Object System.IO.MemoryStream (, (New-Png 220 (& $color '#FBF3FF') (& $color '#B26EFF')))))
$g.DrawImage($logo, 54, 190, 220, 220)
$build = Join-Path $PSScriptRoot '..\build'
New-Item -ItemType Directory -Force $build | Out-Null
$picture.Save((Join-Path $build 'installerSidebar.bmp'), [System.Drawing.Imaging.ImageFormat]::Bmp)
$logo.Dispose(); $fill.Dispose(); $g.Dispose(); $picture.Dispose()
"Built $out"
