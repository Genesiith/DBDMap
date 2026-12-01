# Génère le logo de DBDMap : Assets\DBDMap.ico (16 à 256 px) et un aperçu PNG.
# Dessin : une horloge (cadran sombre, anneau rouge) avec les lettres D (blanc) et M (rouge) devant,
# et deux aiguilles à 10 h 10. Formes géométriques simples, sans police, sans dégradé.
# En petit (moins de 32 px), les aiguilles et les graduations sont retirées pour rester lisible.
# Usage : powershell -File tools\make-icon.ps1
param([string]$Out = (Join-Path $PSScriptRoot "..\src\DbdCallouts.App\Assets"))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

function Color([string]$hex) { [Drawing.ColorTranslator]::FromHtml($hex) }

function New-Logo([int]$size) {
    $bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([Drawing.Color]::Transparent)
    # Tout est dessiné sur une grille de 100 x 100.
    $k = $size / 100.0
    $g.ScaleTransform($k, $k)
    $detailed = $size -ge 32

    $face  = Color '#141417'
    $red   = Color '#D7202C'
    $white = Color '#F2EEE9'

    # Cadran : disque sombre et anneau rouge (un peu plus épais en petit).
    $ring = if ($detailed) { 6 } else { 8 }
    $g.FillEllipse((New-Object Drawing.SolidBrush $face), 6, 6, 88, 88)
    $g.DrawEllipse((New-Object Drawing.Pen $red, $ring), 6, 6, 88, 88)

    # Graduations à 12 h et 6 h.
    if ($detailed) {
        $tick = New-Object Drawing.Pen $white, 3
        $g.DrawLine($tick, 50, 10, 50, 17)
        $g.DrawLine($tick, 50, 83, 50, 90)
    }

    # D : jambage + panse en demi-cercle, avec son trou.
    $d = New-Object Drawing.Drawing2D.GraphicsPath
    $d.FillMode = 'Alternate'
    $d.AddLine(20, 30, 33, 30); $d.AddArc(13, 30, 40, 40, -90, 180); $d.AddLine(33, 70, 20, 70); $d.CloseFigure()
    $d.AddLine(28.5, 38.5, 33, 38.5); $d.AddArc(21.5, 38.5, 23, 23, -90, 180); $d.AddLine(33, 61.5, 28.5, 61.5); $d.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush $white), $d)

    # M rouge, détouré de la couleur du cadran pour le séparer proprement du D.
    $m = New-Object Drawing.Drawing2D.GraphicsPath
    $pts = @(50,70, 50,30, 58.5,30, 65,43.5, 71.5,30, 80,30, 80,70, 71.5,70, 71.5,47, 67.6,55, 62.4,55, 58.5,47, 58.5,70)
    $points = for ($i = 0; $i -lt $pts.Count; $i += 2) { [Drawing.PointF]::new($pts[$i], $pts[$i + 1]) }
    $m.AddPolygon([Drawing.PointF[]]$points)
    $knock = New-Object Drawing.Pen $face, 5
    $knock.LineJoin = 'Round'
    $g.DrawPath($knock, $m)
    $g.FillPath((New-Object Drawing.SolidBrush $red), $m)

    # Aiguilles à 10 h 10 : contour sombre puis trait clair, bouts arrondis.
    if ($detailed) {
        foreach ($pass in @(@($face, 7), @($white, 3.6))) {
            $pen = New-Object Drawing.Pen $pass[0], $pass[1]
            $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
            $g.DrawLine($pen, 50, 50, 35, 41)
            $g.DrawLine($pen, 50, 50, 69, 33)
        }
        $g.FillEllipse((New-Object Drawing.SolidBrush $white), 46.6, 46.6, 6.8, 6.8)
    }
    $g.Dispose()
    return $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $bmp = New-Logo $s
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    ,$ms.ToArray()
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

$preview = New-Logo 512
$preview.Save((Join-Path $Out "DBDMap.png"), [Drawing.Imaging.ImageFormat]::Png); $preview.Dispose()
"OK : $Out\DBDMap.ico"
