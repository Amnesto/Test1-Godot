param([string]$Bench = (Join-Path $PSScriptRoot '../../../bench/bin/Release/net10.0/Bench.dll'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$base = Join-Path $PSScriptRoot '../../..'
$temp = New-Item -ItemType Directory -Path (Join-Path $base 'shots/inspect/navextra') -Force
function Add-Inscription($g, $brush, $word, $x, $w) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    $font = [Drawing.FontFamily]::new('Arial')
    $state = $g.Save()
    try {
        $path.AddString($word, $font, 1, 180, [Drawing.Point]::new(0,0), [Drawing.StringFormat]::GenericTypographic)
        $r = $path.GetBounds()
        $g.TranslateTransform($x, 224)
        $g.ScaleTransform(($w/$r.Width),(94/$r.Height))
        $g.TranslateTransform((-$r.X-$r.Width/2),(-$r.Y-$r.Height/2))
        $g.FillPath($brush, $path)
    } finally { $g.Restore($state); $path.Dispose(); $font.Dispose() }
}
foreach ($k in 'vf','zf','uf','zi','uq','ziE','uqE') {
    $sea = $k.EndsWith('E')
    $w = if ($sea) {768} else {512}
    $im = [Drawing.Bitmap]::new($w,448)
    $g = [Drawing.Graphics]::FromImage($im)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $green = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#087340'))
    $red = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#ce2031'))
    $blue = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#092c66'))
    try {
        $g.Clear([Drawing.Color]::White)
        if ($k.EndsWith('f')) {
            $g.FillRectangle($blue,0,0,171,448)
            $g.FillRectangle($red,341,0,171,448)
        } else {
            $g.FillRectangle($red,0,0,$w,149)
            $g.FillRectangle([Drawing.Brushes]::Black,0,299,$w,149)
            foreach ($x in .15,.5,.85) {
                $size = if ($sea) {63} else {53}
                $points = foreach ($i in 0..9) {
                    $a = [Math]::PI*$i/5
                    $r = if ($i%2) {.382*$size} else {$size}
                    [Drawing.PointF]::new(($w*$x+$r*[Math]::Sin($a)),(230-$r*[Math]::Cos($a)))
                }
                $g.FillPolygon($green,[Drawing.PointF[]]$points)
            }
            if ($k.StartsWith('uq')) {
                # 1991-2004 三星间的两组字，按阿拉伯文从右向左读。
                Add-Inscription $g $green 'الله' ($w*.675) ($w*.15)
                Add-Inscription $g $green 'أكبر' ($w*.325) ($w*.16)
            }
        }
        $folder = if ($sea) {Join-Path $base 'data/sea/tex'} else {$temp.FullName}
        $im.Save((Join-Path $folder "$k.png"), [Drawing.Imaging.ImageFormat]::Png)
    } finally {foreach ($obj in $g,$im,$red,$blue,$green) {$obj.Dispose()}}
}
& dotnet $Bench seaextra flags
if ($LASTEXITCODE -ne 0) {throw 'Cannot pack land flags'}
