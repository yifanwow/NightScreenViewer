# Builds the Stream Deck plugin package (streamdeck\dist\).
# Keep this file ASCII: Windows PowerShell 5.1 misreads UTF-8 without BOM.
$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
$id = 'com.yifanovo.nightscreenviewer'
$dist = Join-Path $root 'dist'
$out = Join-Path $dist "$id.sdPlugin"
New-Item -ItemType Directory -Force "$out\images", "$out\layouts" | Out-Null

& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /r:System.Web.Extensions.dll "/out:$out\NsvPlugin.exe" "$root\plugin\NsvPlugin.cs"
if ($LASTEXITCODE) { throw 'NsvPlugin build failed' }
Copy-Item "$root\plugin\manifest.json" $out -Force
Copy-Item "$root\plugin\layouts\*.json" "$out\layouts" -Force

# Icons: warm white line art on transparent, drawn on a 1000 x 1000 canvas.
# On = large and solid, off = smaller and dimmed.
Add-Type -AssemblyName System.Drawing
function Add-Line($p, $x1, $y1, $x2, $y2) { $p.StartFigure(); $p.AddLine([single]$x1, [single]$y1, [single]$x2, [single]$y2) }
function Add-Screen($p, $x, $y, $w, $h, $d) {
    $p.StartFigure()
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
}
# Dim: a screen covered with diagonal shading
function Add-Dim($p) {
    Add-Screen $p 110 190 780 540 130
    Add-Line $p 340 850 660 850
    Add-Line $p 270 480 420 330
    Add-Line $p 330 590 590 330
    Add-Line $p 500 590 730 360
    Add-Line $p 670 590 730 530
}
# Mirror: two triangles facing a dashed axis
function Add-Mirror($p) {
    foreach ($y in 150, 330, 510, 690) { Add-Line $p 500 $y 500 ($y + 90) }
    $p.StartFigure(); $p.AddLines([System.Drawing.Point[]]@('370,260', '370,740', '100,740') ); $p.CloseFigure()
    $p.StartFigure(); $p.AddLines([System.Drawing.Point[]]@('630,260', '630,740', '900,740') ); $p.CloseFigure()
}
# Theater: a playing screen with its light spreading sideways
function Add-Theater($p) {
    Add-Screen $p 220 290 560 420 110
    $p.StartFigure(); $p.AddLines([System.Drawing.Point[]]@('435,400', '435,600', '605,500')); $p.CloseFigure()
    foreach ($y in 400, 600) { Add-Line $p 40 $y 100 $y; Add-Line $p 900 $y 960 $y }
    Add-Line $p 0 500 100 500; Add-Line $p 900 500 1000 500
}
# Each part: draw function, center x, center y, scale, line width, alpha
function Save-Parts($file, $px, $parts) {
    $bmp = New-Object System.Drawing.Bitmap $px, $px
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($px / 1000, $px / 1000)
    foreach ($part in $parts) {
        $draw, $cx, $cy, $fit, $width, $alpha = $part
        $saved = $g.Save()
        $g.TranslateTransform($cx - 500 * $fit, $cy - 500 * $fit); $g.ScaleTransform($fit, $fit)
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        & $draw $path
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb($alpha, 255, 254, 249)), $width
        $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
        $g.DrawPath($pen, $path)
        $pen.Dispose(); $path.Dispose(); $g.Restore($saved)
    }
    $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}
function Save-Icon($file, $px, $draw, $fit, $width, $alpha) {
    Save-Parts $file $px (, @($draw, 500, 500, $fit, $width, $alpha))
}
foreach ($k in 1, 2) {
    $suffix = if ($k -eq 2) { '@2x' } else { '' }
    foreach ($m in 'dim', 'mirror', 'theater') {
        $draw = "Add-$m"
        Save-Icon "$out\images\$m-on$suffix.png" (72 * $k) $draw 0.64 56 255
        Save-Icon "$out\images\$m-off$suffix.png" (72 * $k) $draw 0.50 50 110
        Save-Icon "$out\images\$m-list$suffix.png" (20 * $k) $draw 0.92 76 255
    }
    # Theater and mirror on one key: the active one is large
    $px = 72 * $k
    Save-Parts "$out\images\glow-off$suffix.png" $px @(@('Add-Theater', 350, 360, 0.36, 66, 110), @('Add-Mirror', 670, 650, 0.32, 70, 110))
    Save-Parts "$out\images\glow-theater$suffix.png" $px @(@('Add-Theater', 420, 400, 0.56, 58, 255), @('Add-Mirror', 750, 740, 0.24, 80, 110))
    Save-Parts "$out\images\glow-mirror$suffix.png" $px @(@('Add-Theater', 260, 260, 0.27, 76, 110), @('Add-Mirror', 580, 600, 0.52, 60, 255))
    Save-Icon "$out\images\plugin$suffix.png" (256 * $k) 'Add-Dim' 0.8 60 255
}

# Zip by hand: Compress-Archive on 5.1 writes backslash paths.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$pkg = Join-Path $dist "$id.streamDeckPlugin"
if (Test-Path $pkg) { Remove-Item $pkg }
$zip = [System.IO.Compression.ZipFile]::Open($pkg, 'Create')
Get-ChildItem $out -Recurse -File | ForEach-Object {
    $entry = $_.FullName.Substring($dist.Length + 1).Replace('\', '/')
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $entry) | Out-Null
}
$zip.Dispose()
"Built $pkg"
