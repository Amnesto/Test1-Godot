# Windows 下重画游戏用识别旗。魏军沿用中文字号旗版式，三种纹章按各队的漆色绘制。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$target = Join-Path $PSScriptRoot '../../data/sea/tex'
function New-FleetMark($key, $bg, $trim, $emblem) {
    $im = [Drawing.Bitmap]::new(768,448)
    $g = [Drawing.Graphics]::FromImage($im)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $cloth = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($bg))
    $edge = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($trim))
    $ivory = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#f1dfb9'))
    $pen = [Drawing.Pen]::new($ivory,16)
    try {
        if ($key -eq 'gvE') {
            $p = [Drawing.Point[]]@('0,0','629,0','767,56','629,112','767,168','629,224','767,280','629,336','767,392','629,447','0,447')
            $g.FillPolygon($edge, $p)
            $g.FillRectangle($cloth,16,16,598,416)
            foreach ($i in 0..3) {
                $y = 16+104*$i
                $g.FillPolygon($cloth, [Drawing.Point[]]@("612,$y","725,$($y+52)","612,$($y+104)"))
            }
        } else {
            $g.FillPolygon($edge,[Drawing.Point[]]@('0,0','767,0','650,224','767,447','0,447'))
            $g.FillPolygon($cloth,[Drawing.Point[]]@('18,20','728,20','618,224','728,427','18,427'))
        }
        & $emblem
        $im.Save((Join-Path $target "$key.png"),[Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $g.Dispose()
        $pen.Dispose()
        $cloth.Dispose()
        $edge.Dispose()
        $ivory.Dispose()
        $im.Dispose()
    }
}
New-FleetMark 'gvE' '#945423' '#271b14' {
    $letters = [Drawing.Drawing2D.GraphicsPath]::new()
    $letters.AddString('魏',[Drawing.FontFamily]::new('KaiTi'),1,314,[Drawing.Point]::new(0,0),[Drawing.StringFormat]::GenericTypographic)
    $r = $letters.GetBounds()
    $g.TranslateTransform((323-$r.X-$r.Width/2), (224-$r.Y-$r.Height/2))
    $g.FillPath($ivory,$letters)
    $letters.Dispose()
}
New-FleetMark 'gsR' '#95271c' '#d1a445' {
    $g.FillPolygon($ivory,[Drawing.Point[]]@('134,365','285,76','349,76','504,365','421,365','317,152','217,365'))
}
New-FleetMark 'gtR' '#1c544c' '#c0944e' {
    $g.FillEllipse($ivory,165,55,310,338)
    $g.FillEllipse($edge,182,72,276,304)
    $g.FillEllipse($cloth,108,161,126,126)
    $g.FillEllipse($cloth,406,161,126,126)
    $g.FillEllipse($cloth,266,170,108,108)
    $g.FillEllipse($ivory,287,191,66,66)
}
New-FleetMark 'gmR' '#ad561d' '#63321a' {
    $g.TranslateTransform(320,224)
    $g.DrawEllipse($pen,-158,-158,316,316)
    $g.DrawEllipse($pen,-132,-132,264,264)
    foreach ($i in 1..8) { $g.DrawLine($pen,-132,0,132,0); $g.RotateTransform(22.5) }
    $g.FillEllipse($ivory,-43,-43,86,86)
    $g.FillEllipse($cloth,-24,-24,48,48)
}
