# Génère le logo de DBDMap : Assets\DBDMap.ico (16 à 256 px) et un aperçu PNG.
# Dessin volontairement simple et plat : une carte pliée en trois, rouge, sur un carré noir arrondi.
# Pas de dégradé, pas d'effet : lisible même en 16 px.
# Usage : powershell -File tools\make-icon.ps1
param([string]$Out = (Join-Path $PSScriptRoot "..\src\DbdCallouts.App\Assets"))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Out | Out-Null

function New-Logo([int]$size) {
    $bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([Drawing.Color]::Transparent)
    $k = $size / 256.0
    $g.ScaleTransform($k, $k)

    # Fond : carré arrondi noir
    $r = 52; $pad = 4; $w = 256 - 2 * $pad
    $bg = New-Object Drawing.Drawing2D.GraphicsPath
    $bg.AddArc($pad, $pad, 2*$r, 2*$r, 180, 90); $bg.AddArc($pad+$w-2*$r, $pad, 2*$r, 2*$r, 270, 90)
    $bg.AddArc($pad+$w-2*$r, $pad+$w-2*$r, 2*$r, 2*$r, 0, 90); $bg.AddArc($pad, $pad+$w-2*$r, 2*$r, 2*$r, 90, 90); $bg.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 0x16, 0x16, 0x19))), $bg)

    # Carte pliée : trois volets en zigzag, celui du milieu plus sombre (le pli).
    $red  = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 0xD7, 0x20, 0x2C))
    $dark = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 0x8E, 0x10, 0x1A))
    $top = 62; $bottom = 194; $step = 18
    $x0 = 50; $x1 = 102; $x2 = 154; $x3 = 206
    $panels = @(
        @($red,  @(($x0, ($top+$step)), ($x1, $top), ($x1, $bottom), ($x0, ($bottom+$step)))),
        @($dark, @(($x1, $top), ($x2, ($top+$step)), ($x2, ($bottom+$step)), ($x1, $bottom))),
        @($red,  @(($x2, ($top+$step)), ($x3, $top), ($x3, $bottom), ($x2, ($bottom+$step))))
    )
    foreach ($p in $panels) {
        $pts = [Drawing.PointF[]]($p[1] | ForEach-Object { [Drawing.PointF]::new($_[0], $_[1]) })
        $g.FillPolygon($p[0], $pts)
    }

    # Quatre griffures (dessin original, pas l'emblème du jeu) : traits effilés, légèrement penchés et courbés.
    # Trop fines pour être lisibles en très petit : seulement à partir de 24 px.
    if ($size -ge 24) {
        $claw = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 0xF4, 0xF0, 0xEA))
        # (x du haut, y du haut, x du bas, y du bas, demi-épaisseur)
        $strokes = @(
            @(96, 92, 80, 182, 6.5),
            @(119, 80, 101, 196, 7.5),
            @(142, 80, 124, 196, 7.5),
            @(165, 92, 149, 182, 6.5)
        )
        foreach ($s in $strokes) {
            $x1 = $s[0]; $y1 = $s[1]; $x2 = $s[2]; $y2 = $s[3]; $t = $s[4]
            $mx = ($x1 + $x2) / 2 + 3; $my = ($y1 + $y2) / 2   # milieu décalé : petite courbe
            $path = New-Object Drawing.Drawing2D.GraphicsPath
            $path.AddBezier([float]$x1, [float]$y1, [float]($mx + $t), [float]($my - 30), [float]($mx + $t), [float]($my + 30), [float]$x2, [float]$y2)
            $path.AddBezier([float]$x2, [float]$y2, [float]($mx - $t), [float]($my + 30), [float]($mx - $t), [float]($my - 30), [float]$x1, [float]$y1)
            $path.CloseFigure()
            $g.FillPath($claw, $path)
        }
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
