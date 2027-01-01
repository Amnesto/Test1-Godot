param([string]$Bench = (Join-Path $PSScriptRoot '../../bench/bin/Release/net10.0/Bench.dll'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$base = Join-Path $PSScriptRoot '../..'
$temp = New-Item -ItemType Directory -Path (Join-Path $base 'shots/inspect/resea') -Force

function New-KingdomStandard($key, $glyph, $ground, $trim, $tips, $sea) {
    $width = if ($sea) { 768 } else { 512 }
    $im = [Drawing.Bitmap]::new($width,448)
    $g = [Drawing.Graphics]::FromImage($im)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $field = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($ground))
    $edge = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($trim))
    $letter = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#ffedc4'))
    $pen = [Drawing.Pen]::new($edge,7)
    $word = [Drawing.Drawing2D.GraphicsPath]::new()
    $font = [Drawing.FontFamily]::new('KaiTi')
    try {
        if ($sea) {
            $x = 322.56
            $size = 311
            $dest = Join-Path $base "data/sea/tex/${key}E.png"
            $g.FillRectangle($edge,0,0,638,448)
            $g.FillRectangle($field,16,16,606,416)
            for($i=0; $i -lt $tips; $i++) {
                $lo = [int](448*$i/$tips)
                $hi = [int](448*($i+1)/$tips)
                $mid = [int](($lo+$hi)/2)
                $g.FillPolygon($edge,[Drawing.Point[]]@("637,$lo","768,$mid","637,$hi"))
                $g.FillPolygon($field,[Drawing.Point[]]@("621,$($lo+16)","722,$mid","621,$($hi-16)"))
            }
        } else {
            $x = 256
            $size = 254
            $dest = Join-Path $temp.FullName "$key.png"
            $g.FillRectangle($edge,0,0,512,448)
            $g.FillRectangle($field,17,17,478,414)
        }
        $g.TranslateTransform($x,224)
        # All four corners mirror about the centre used by the cloth shaders.
        $offset = if ($sea) { 241 } else { 199 }
        foreach($sx in -1,1) {
            foreach($sy in -1,1) {
                $state = $g.Save()
                $g.ScaleTransform($sx,$sy)
                $g.TranslateTransform($offset,164)
                $g.DrawLines($pen,[Drawing.Point[]]@('-84,0','-31,0','-31,-31','0,-31','0,-90'))
                $g.FillPolygon($edge,[Drawing.Point[]]@('-19,-10','-10,-20','0,-10','-10,0'))
                $g.Restore($state)
            }
            for($j=0; $j -lt $tips; $j++) {
                $u = $sx * $offset
                $z = 30 * $j - 15 * ($tips-1)
                $g.FillPolygon($edge,[Drawing.Point[]]@("$u,$($z-10)","$($u+12),$z","$u,$($z+10)","$($u-12),$z"))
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
    New-KingdomStandard 'rw' ([string][char]0x9B4F) '#203f6d' '#c1ccdb' 2 $sea
    New-KingdomStandard 'rl' ([string][char]0x8700) '#8f232f' '#dbad57' 3 $sea
    New-KingdomStandard 'rd' ([string][char]0x5433) '#1d5f4e' '#ddc893' 4 $sea
}
& dotnet $Bench seare flags
if ($LASTEXITCODE -ne 0) { throw 'Cannot pack land standards' }
