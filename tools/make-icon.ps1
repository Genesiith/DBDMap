# Génère le logo de DBDMap à partir des deux images de référence de tools\logo :
#   DBDMap-full.png    le logo complet (rose des vents, anneau rouge, carte, repère, D-M), 1024 px
#   DBDMap-simple.png  le même sans les lignes de la carte, pour rester lisible en petit
# Sorties dans src\DbdCallouts.App\Assets :
#   DBDMap.ico        16 à 256 px (version simple jusqu'à 32 px, complète au-dessus)
#   DBDMap.png        version complète en 512 px (README)
#   DBDMap-small.png  version simple en 128 px (petit logo dans les fenêtres)
# Usage : powershell -File tools\make-icon.ps1
param([string]$Out = (Join-Path $PSScriptRoot "..\src\DbdCallouts.App\Assets"))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

$full = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot "logo\DBDMap-full.png"))
$simple = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot "logo\DBDMap-simple.png"))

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
    $src = if ($s -le 32) { $simple } else { $full }
    $bmp = Resize $src $s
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
$small = Resize $simple 128
$small.Save((Join-Path $Out "DBDMap-small.png"), [Drawing.Imaging.ImageFormat]::Png); $small.Dispose()

$full.Dispose(); $simple.Dispose()
"OK : $Out\DBDMap.ico"
