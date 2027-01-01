param([string]$Bench = (Join-Path $PSScriptRoot '../../bench/bin/Release/net10.0/Bench.dll'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$base = Join-Path $PSScriptRoot '../..'
$temp = New-Item -ItemType Directory -Path (Join-Path $base 'shots/inspect/medsea') -Force

function Add-MedievalMark($key, $g, $field, $gold, $ivory) {
    # Keep the entire design inside the 0.285 half-width used on land.
    switch ($key) {
        'eb' {
            $g.FillRectangle($gold,-22,-123,44,217)
            $g.FillRectangle($gold,-113,-63,226,44)
            $g.FillRectangle($gold,-41,-136,82,23)
            $g.FillRectangle($gold,-119,-83,22,84)
            $g.FillRectangle($gold,97,-83,22,84)
            $g.FillRectangle($gold,-53,83,106,21)
            $g.FillRectangle($gold,-81,104,162,21)
            $g.FillRectangle($gold,-108,125,216,21)
            $g.FillEllipse($field,-31,-72,62,62)
            $g.FillEllipse($ivory,-22,-63,44,44)
            foreach ($x in -68,68) {
                $g.FillPolygon($gold,[Drawing.Point[]]@("$x,4","$($x+14),24","$x,44","$($x-14),24"))
            }
        }
        'et' {
            foreach ($sx in -1,1) {
                $state = $g.Save()
                $g.ScaleTransform($sx,1)
                $g.FillPolygon($gold,[Drawing.Point[]]@('-1,-84','50,-81','119,-148','104,-42','139,1','105,-5','129,42','95,30','104,81','66,64','55,113','-1,152'))
                $g.FillPolygon($field,[Drawing.Point[]]@('61,-63','102,-111','89,-33'))
                $g.FillPolygon($field,[Drawing.Point[]]@('0,115','26,62','92,4','67,74','54,51','34,102'))
                $g.FillPolygon($field,[Drawing.Point[]]@('11,4','85,-34','63,8','29,25'))
                $g.FillPolygon($ivory,[Drawing.Point[]]@('28,4','62,-9','47,9'))
                $g.Restore($state)
            }
            $g.FillPolygon($field,[Drawing.Point[]]@('-29,83','29,83','20,105','0,117','-20,105'))
        }
        'hj' {
            $word = [Drawing.Drawing2D.GraphicsPath]::new()
            $font = [Drawing.FontFamily]::new('KaiTi')
            try {
                $word.AddString(([string][char]0x91d1),$font,1,350,[Drawing.Point]::new(0,0),[Drawing.StringFormat]::GenericTypographic)
                $r = $word.GetBounds()
                $s = 266 / [Math]::Max($r.Width,$r.Height)
                $g.ScaleTransform($s,$s)
                $g.TranslateTransform((-$r.X-$r.Width/2),(-$r.Y-$r.Height/2))
                $g.FillPath($ivory,$word)
            } finally {
                $word.Dispose()
                $font.Dispose()
            }
        }
        'hk' {
            $g.FillPolygon($ivory,[Drawing.Point[]]@('0,-127','-68,-9','68,-9'))
            $g.FillPolygon($ivory,[Drawing.Point[]]@('-70,-6','-138,112','-2,112'))
            $g.FillPolygon($ivory,[Drawing.Point[]]@('70,-6','2,112','138,112'))
        }
        'lt' {
            foreach ($p in @('0,-70','-70,55','70,55')) {
                $a = [Drawing.Point]$p
                $g.FillEllipse($gold,($a.X-60),($a.Y-60),120,120)
                $g.FillEllipse($field,($a.X-36),($a.Y-36),72,72)
            }
        }
        'lv' {
            # Frontal winged lion with halo and open book.
            $g.FillEllipse($gold,-68,-138,136,136)
            $g.FillEllipse($field,-60,-130,120,120)
            foreach ($sx in -1,1) {
                $state = $g.Save()
                $g.ScaleTransform($sx,1)
                $g.FillPolygon($gold,[Drawing.Point[]]@('39,39','69,-47','138,-118','132,-78','91,-28','135,-61','126,-26','87,4','127,-13','114,18','86,27','114,28','93,51','55,67'))
                $g.FillPolygon($field,[Drawing.Point[]]@('-1,-107','53,-93','72,-44','61,-9','76,34','44,29','47,52','-1,75'))
                $g.FillPolygon($gold,[Drawing.Point[]]@('-1,-100','32,-94','58,-77','61,-31','54,-10','65,24','35,16','42,40','21,33','-1,58'))
                $g.FillEllipse($gold,29,-89,31,33)
                $g.FillEllipse($field,35,-82,16,17)
                $g.FillPolygon($field,[Drawing.Point[]]@('5,-56','34,-65','28,-49','15,-44'))
                $g.FillEllipse($ivory,16,-56,7,7)
                $g.FillPolygon($field,[Drawing.Point[]]@('42,-49','32,-38','41,-4','23,20','-1,34','-1,16','15,13','30,-5','23,-32'))
                $g.FillEllipse($field,0,-30,30,33)
                $g.FillEllipse($ivory,1,-27,27,23)
                $g.FillPolygon($ivory,[Drawing.Point[]]@('4,76','40,64','88,67','88,130','37,127','4,138'))
                $g.FillEllipse($gold,78,62,28,40)
                $g.FillRectangle($field,18,86,50,6)
                $g.FillRectangle($field,18,103,40,6)
                $g.Restore($state)
            }
            $g.FillRectangle($gold,-4,-98,8,66)
            $g.FillRectangle($gold,-4,6,8,10)
            $g.FillRectangle($gold,-4,34,8,17)
            $g.FillPolygon($field,[Drawing.Point[]]@('-14,-35','14,-35','11,-24','0,-18','-11,-24'))
        }
    }
}

function New-MedievalStandard($key, $ground, $trim, $mark, $ribbons, $sea) {
    $width = if ($sea) {768} else {512}
    $im = [Drawing.Bitmap]::new($width,448)
    $g = [Drawing.Graphics]::FromImage($im)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $field = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($ground))
    $gold = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($trim))
    $ivory = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($mark))
    $outline = [Drawing.Pen]::new($gold,6)
    try {
        if ($sea) {
            $x = 322.56
            $w = 645
            $dest = Join-Path $base "data/sea/tex/${key}E.png"
            for ($i=0; $i -lt $ribbons; $i++) {
                $a = [int](448*$i/$ribbons)
                $b = [int](448*($i+1)/$ribbons)
                $m = [int](($a+$b)/2)
                if ($key -eq 'lv') {
                    $g.FillPolygon($gold,[Drawing.Point[]]@("643,$a","768,$a","737,$m","768,$($b-6)","643,$($b-6)"))
                    $g.FillPolygon($field,[Drawing.Point[]]@("644,$($a+9)","748,$($a+9)","720,$m","748,$($b-15)","644,$($b-15)"))
                } else {
                    $g.FillPolygon($gold,[Drawing.Point[]]@("643,$a","768,$m","643,$b"))
                    $g.FillPolygon($field,[Drawing.Point[]]@("644,$($a+15)","735,$m","644,$($b-15)"))
                }
            }
        } else {
            $x = 256
            $w = 512
            $dest = Join-Path $temp.FullName "$key.png"
        }
        $g.FillRectangle($gold,0,0,$w,448)
        $g.FillRectangle($field,16,16,($w-32),416)
        $g.TranslateTransform($x,224)
        foreach ($sx in -1,1) {
            foreach ($sy in -1,1) {
                $state = $g.Save()
                $g.ScaleTransform($sx,$sy)
                $g.TranslateTransform(($x-53),171)
                $g.DrawLines($outline,[Drawing.Point[]]@('-83,0','-27,0','0,-27','0,-83'))
                $g.FillPolygon($gold,[Drawing.Point[]]@('-10,-1','0,-11','10,-1','0,9'))
                $g.Restore($state)
            }
        }
        if ($sea) { $g.ScaleTransform(1.22,1.22) }
        Add-MedievalMark $key $g $field $gold $ivory
        $im.Save($dest,[Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $outline.Dispose()
        $ivory.Dispose()
        $gold.Dispose()
        $field.Dispose()
        $g.Dispose()
        $im.Dispose()
    }
}
New-MedievalStandard 'et' '#1c7091' '#ffdc83' '#fff7d8' 0 $false
New-MedievalStandard 'lt' '#185e63' '#f4d482' '#fff6d5' 0 $false
foreach ($sea in $false,$true) {
    New-MedievalStandard 'eb' '#5e2c6c' '#ebbd57' '#fff7d8' 2 $sea
    New-MedievalStandard 'hj' '#e3af44' '#82451f' '#3e2317' 3 $sea
    New-MedievalStandard 'hk' '#213967' '#c3b888' '#fff8df' 1 $sea
    New-MedievalStandard 'lv' '#9f2128' '#f2bf54' '#fff1c3' 6 $sea
}
& dotnet $Bench seamed flags
if ($LASTEXITCODE -ne 0) { throw 'Cannot pack land standards' }
