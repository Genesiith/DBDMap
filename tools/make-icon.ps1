# Génère le logo de DBDMap (monogramme D-M, rouge et noir) à partir des images de référence
# de tools\logo, en 1024 px :
#   DBDMap.png        lettres noires, pour les fonds clairs
#   DBDMap-light.png  le même avec les lettres en blanc cassé, pour les fonds sombres
# Sorties dans src\DbdCallouts.App\Assets :
#   DBDMap.ico        16 à 256 px, lettres claires (exe, zone de notification, explorateur)
#   DBDMap.png        512 px, lettres noires (README sur fond clair)
#   DBDMap-light.png  512 px, lettres claires (fenêtres de l'appli, README sur fond sombre)
# Usage : powershell -File tools\make-icon.ps1
param([string]$Out = (Join-Path $PSScriptRoot "..\src\DbdCallouts.App\Assets"))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

$full = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot "logo\DBDMap.png"))
$light = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot "logo\DBDMap-light.png"))

function Resize-Once([Drawing.Image]$src, [int]$size) {
    $bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.Clear([Drawing.Color]::Transparent)
    $g.CompositingMode = 'SourceCopy'; $g.CompositingQuality = 'HighQuality'
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.SmoothingMode = 'HighQuality'
    $attr = New-Object Drawing.Imaging.ImageAttributes
    $attr.SetWrapMode('TileFlipXY')
    $g.DrawImage($src, (New-Object Drawing.Rectangle 0, 0, $size, $size), 0, 0, $src.Width, $src.Height, 'Pixel', $attr)
    $g.Dispose()
    return $bmp
}

# Réduction par moitiés successives : plus net qu'un seul grand saut (1024 vers 16).
function Resize([Drawing.Image]$src, [int]$size) {
    $cur = $src
    while ($cur.Width / 2 -ge $size) {
        $next = Resize-Once $cur ([int]($cur.Width / 2))
        if (-not [object]::ReferenceEquals($cur, $src)) { $cur.Dispose() }
        $cur = $next
    }
    if ($cur.Width -eq $size) { return $cur }
    $last = Resize-Once $cur $size
    if (-not [object]::ReferenceEquals($cur, $src)) { $cur.Dispose() }
    return $last
}

function To-Png([Drawing.Image]$img) {
    $ms = New-Object IO.MemoryStream
    $img.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    return ,$ms.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $bmp = Resize $light $s
    ,(To-Png $bmp)
    $bmp.Dispose()
}

# ICO avec des images PNG (format accepté par Windows Vista et plus).
$ico = New-Object IO.MemoryStream
$bw = New-Object IO.BinaryWriter $ico
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$pngs[$i].Length); $bw.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
[IO.File]::WriteAllBytes((Join-Path $Out "DBDMap.ico"), $ico.ToArray())

$big = Resize $full 512
$big.Save((Join-Path $Out "DBDMap.png"), [Drawing.Imaging.ImageFormat]::Png); $big.Dispose()
$big = Resize $light 512
$big.Save((Join-Path $Out "DBDMap-light.png"), [Drawing.Imaging.ImageFormat]::Png); $big.Dispose()

$full.Dispose(); $light.Dispose()
"OK : $Out\DBDMap.ico"
