# Coast and field marks use different proportions and back-face letter masks.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$base = Join-Path $PSScriptRoot '../..'
$temp = New-Item -ItemType Directory -Path (Join-Path $base 'shots/inspect/rrsea') -Force
function New-RiverStandard($key, $glyph, $ground, $trim, $ink, $sea) {
    $w = if ($sea) { 768 } else { 512 }
    $x = if ($sea) { 322.56 } else { 256 }
    $im = [Drawing.Bitmap]::new($w,448)
    $g = [Drawing.Graphics]::FromImage($im)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $field = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($ground))
    $edge = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($trim))
    $letter = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($ink))
    $pen = [Drawing.Pen]::new($edge,6)
    $word = [Drawing.Drawing2D.GraphicsPath]::new()
    $font = [Drawing.FontFamily]::new('KaiTi')
    try {
        if ($sea) {
            $g.FillRectangle($edge,0,0,634,448)
            $g.FillRectangle($field,17,17,600,414)
            $step = if ($key -eq 'rc') { 112 } else { 224 }
            for ($y=0; $y -lt 448; $y+=$step) {
                $mid = $y + $step / 2
                $g.FillPolygon($edge,[Drawing.Point[]]@("633,$y","768,$mid","633,$($y+$step)"))
                $g.FillPolygon($field,[Drawing.Point[]]@("616,$($y+17)","732,$mid","616,$($y+$step-17)"))
            }
            $size = 325
            $dest = Join-Path $base "data/sea/tex/${key}E.png"
        } else {
            $g.FillRectangle($edge,0,0,512,448)
            $g.FillRectangle($field,20,20,472,408)
            $size = 250
            $dest = Join-Path $temp.FullName "$key.png"
        }
        $g.TranslateTransform($x,224)
        $offset = if ($sea) { 232 } else { 187 }
        foreach ($side in -1,1) {
            $p = $offset * $side
            $g.FillPolygon($edge,[Drawing.Point[]]@("$p,-36","$($p+20),0","$p,36","$($p-20),0"))
            $g.FillEllipse($field,($p-7),-7,14,14)
            foreach ($end in -1,1) {
                $g.DrawLines($pen,[Drawing.Point[]]@("$p,$(43*$end)","$p,$(132*$end)",
                    "$($p-23*$side),$(155*$end)","$($p-47*$side),$(155*$end)"))
            }
        }
        $word.AddString($glyph,$font,1,350,[Drawing.Point]::new(0,0),[Drawing.StringFormat]::GenericTypographic)
        $r = $word.GetBounds()
        $scale = $size / [Math]::Max($r.Width,$r.Height)
        $g.ScaleTransform($scale,$scale)
        $g.TranslateTransform((-$r.X-$r.Width/2),(-$r.Y-$r.Height/2))
        $g.FillPath($letter,$word)
        $im.Save($dest,[Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $g.Dispose()
        $field.Dispose()
        $edge.Dispose()
        $letter.Dispose()
        $pen.Dispose()
        $font.Dispose()
        $word.Dispose()
        $im.Dispose()
    }
}
foreach ($sea in $true,$false) {
    New-RiverStandard 'rc' ([string][char]0x695A) '#881e23' '#d9a952' '#ffe5a2' $sea
    New-RiverStandard 'rh' ([string][char]0x6F22) '#1e1b20' '#ce3a23' '#f9e4bd' $sea
}
& dotnet (Join-Path $base 'bench/bin/Release/net10.0/Bench.dll') searr flags
if ($LASTEXITCODE -ne 0) { throw 'Cannot pack land standards' }
