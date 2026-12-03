# Dessine l'icône d'Everything et l'écrit dans icone.ico, en plusieurs tailles.
# Même famille que Download, Compress, Convert et Clean Everything : carré graphite, filet d'un pixel, signe blanc à
# angles vifs, un seul ambre. Le signe : une boîte à outils, poignée, couvercle et caisse blancs, fermoir ambre.
# À relancer seulement si on veut changer le dessin.  pwsh -File creer-icone.ps1 [-Apercu fichier.png]
param([string]$Apercu)
Add-Type -AssemblyName System.Drawing

$graphite = [System.Drawing.Color]::FromArgb(255, 20, 20, 20)
$ambre = [System.Drawing.Color]::FromArgb(255, 255, 176, 0)

# Le dessin en 16 pixels, sans lissage (un trait réduit bave à cette taille) : chaque pixel prend la couleur
# majoritaire du carré de 4 × 4 qui lui correspond dans le dessin en 64. La fente du couvercle disparaît, la boîte
# reste lisible.
function New-ImagePng16 {
    $grand = [System.Drawing.Bitmap]::FromStream([System.IO.MemoryStream]::new((New-ImagePng 64 -SansFentes)))
    $image = [System.Drawing.Bitmap]::new(16, 16)
    for ($y = 0; $y -lt 16; $y++) {
        for ($x = 0; $x -lt 16; $x++) {
            $blancs = 0; $ors = 0
            for ($dy = 0; $dy -lt 4; $dy++) {
                for ($dx = 0; $dx -lt 4; $dx++) {
                    $p = $grand.GetPixel(4 * $x + $dx, 4 * $y + $dy)
                    if ($p.R -gt 200 -and $p.G -gt 200 -and $p.B -gt 200) { $blancs++ }
                    elseif ($p.R -gt 200 -and $p.B -lt 100) { $ors++ }
                }
            }
            $couleur = if ($blancs -ge 7) { [System.Drawing.Color]::White } elseif ($ors -ge 7) { $ambre } else { $graphite }
            $image.SetPixel($x, $y, $couleur)
        }
    }
    $grand.Dispose()
    $flux = [System.IO.MemoryStream]::new()
    $image.Save($flux, [System.Drawing.Imaging.ImageFormat]::Png)
    $image.Dispose()
    return , $flux.ToArray()
}

function New-ImagePng([int]$taille, [switch]$Brut, [switch]$SansFentes) {
    if ($taille -eq 16 -and -not $Brut) { return , (New-ImagePng16) }
    $image = [System.Drawing.Bitmap]::new($taille, $taille)
    $g = [System.Drawing.Graphics]::FromImage($image)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $u = $taille / 64.0   # grille de 64

    $rayon = 3 * $u
    $bord = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $c = $taille - 2 * $rayon
    $bord.AddArc(0, 0, 2 * $rayon, 2 * $rayon, 180, 90)
    $bord.AddArc($c, 0, 2 * $rayon, 2 * $rayon, 270, 90)
    $bord.AddArc($c, $c, 2 * $rayon, 2 * $rayon, 0, 90)
    $bord.AddArc(0, $c, 2 * $rayon, 2 * $rayon, 90, 90)
    $bord.CloseFigure()
    $g.FillPath([System.Drawing.SolidBrush]::new($graphite), $bord)
    $g.DrawPath([System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 58, 58, 58), 1), $bord)

    function Forme($pinceau, [double[]]$points) {
        $p = for ($i = 0; $i -lt $points.Count; $i += 2) { [System.Drawing.PointF]::new($points[$i] * $u, $points[$i + 1] * $u) }
        $g.FillPolygon($pinceau, [System.Drawing.PointF[]]$p)
    }
    function Rect($pinceau, [double]$x1, [double]$y1, [double]$x2, [double]$y2) { Forme $pinceau @($x1,$y1, $x2,$y1, $x2,$y2, $x1,$y2) }
    $blanc = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::White)
    $or = [System.Drawing.SolidBrush]::new($ambre)
    $fond = [System.Drawing.SolidBrush]::new($graphite)
    # Une caisse à outils de métal : longue poignée sur deux montants, couvercle aux flancs en pente, un fermoir au milieu.
    Rect $blanc 20 11 44 16                     # la poignée
    Rect $blanc 20 11 25 23                     # ses deux montants
    Rect $blanc 39 11 44 23
    Forme $blanc @(13,23, 51,23, 58,33, 6,33)      # le couvercle
    Rect $blanc 6 35 58 53                      # la caisse
    Rect $fond 26 28 38 41                      # l'ombre du fermoir, pour le détacher du blanc
    Rect $or 28 30 36 39                        # le fermoir
    $g.Dispose()
    $flux = [System.IO.MemoryStream]::new()
    $image.Save($flux, [System.Drawing.Imaging.ImageFormat]::Png)
    $image.Dispose()
    return , $flux.ToArray()
}

if ($Apercu) {
    $planche = [System.Drawing.Bitmap]::new(520, 280)
    $g = [System.Drawing.Graphics]::FromImage($planche)
    $g.Clear([System.Drawing.Color]::FromArgb(255, 60, 60, 60))
    $x = 12
    foreach ($t in 256, 64, 48, 32, 24, 16) {
        $img = [System.Drawing.Image]::FromStream([System.IO.MemoryStream]::new((New-ImagePng $t)))
        $g.DrawImage($img, $x, 12, $t, $t); $x += $t + 12; $img.Dispose()
    }
    # Le 16 et le 32 grossis, pour juger les pixels
    foreach ($t in 16, 32) {
        $img = [System.Drawing.Image]::FromStream([System.IO.MemoryStream]::new((New-ImagePng $t)))
        $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'
        $g.DrawImage($img, ($(if ($t -eq 16) { 280 } else { 400 })), 120, 112, 112); $img.Dispose()
    }
    $g.Dispose(); $planche.Save($Apercu, [System.Drawing.Imaging.ImageFormat]::Png); $planche.Dispose()
    "Aperçu écrit : $Apercu"
    return
}

$tailles = 16, 24, 32, 48, 64, 256
$images = foreach ($t in $tailles) { , (New-ImagePng $t) }
$sortie = [System.IO.MemoryStream]::new()
$w = [System.IO.BinaryWriter]::new($sortie)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$tailles.Count)
$position = 6 + 16 * $tailles.Count
for ($i = 0; $i -lt $tailles.Count; $i++) {
    $octet = if ($tailles[$i] -ge 256) { 0 } else { $tailles[$i] }
    $w.Write([byte]$octet); $w.Write([byte]$octet); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$position)
    $position += $images[$i].Length
}
foreach ($image in $images) { $w.Write($image) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'icone.ico'), $sortie.ToArray())
"icone.ico écrit, $($sortie.Length) octets"
