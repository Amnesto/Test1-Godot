param([string]$Bench = (Join-Path $PSScriptRoot '../../bench/bin/Release/net10.0/Bench.dll'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$base = Join-Path $PSScriptRoot '../..'
$temp = New-Item -ItemType Directory -Path (Join-Path $base 'shots/inspect/powdersea') -Force
function New-FlagBrush($hex) {
    [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($hex))
}

function Add-RoyalEagle($g,$body,$crown,$double) {
    foreach ($sx in -1,1) {
        $t = $g.Save()
        $g.ScaleTransform($sx,1)
        $g.FillPolygon($body,[Drawing.Point[]]@('-1,-45','40,-27','80,-84','126,-91','107,-63','135,-65','98,-25','133,-31','88,5','122,4','86,31','48,19','31,52','50,100','20,89','0,113','-2,110'))
        $g.FillPolygon($crown,[Drawing.Point[]]@('11,29','77,55','94,49','90,65','110,81','79,74','63,82','65,66','17,51'))
        if ($double -or $sx -eq -1) {
            if (-not $double) { $g.TranslateTransform(-15,0) }
            $g.FillPolygon($body,[Drawing.Point[]]@('1,-31','11,-76','2,-86','31,-94','51,-79','31,-71','36,-29'))
            $g.FillPolygon($crown,[Drawing.Point[]]@('36,-85','60,-80','67,-63','47,-71','34,-69'))
            $g.FillPolygon($crown,[Drawing.Point[]]@('9,-95','3,-120','18,-109','28,-128','37,-109','53,-120','46,-95'))
        }
        $g.Restore($t)
    }
}

function Add-PursuitKnight($g,$silver,$gold,$blue) {
    $g.FillPolygon($silver,[Drawing.Point[]]@('-111,-24','-94,-60','-73,-77','-68,-61','-40,-39','-10,-24','72,-19','91,-5','109,-10','130,32','94,4','83,33','116,76','104,95','63,53','49,26','23,68','62,98','34,102','-2,78','-4,49','-43,41','-79,91','-96,81','-69,30','-106,23','-120,60','-133,53','-128,4','-81,5','-63,-29','-103,-14'))
    $g.FillEllipse($silver,-22,-96,39,39)
    $g.FillPolygon($silver,[Drawing.Point[]]@('-20,-64','25,-64','23,-6','-21,-8','-23,-40','-53,-90','-45,-102'))
    $g.FillPolygon($silver,[Drawing.Point[]]@('-62,-99','50,-130','32,-114','-62,-89'))
    $g.FillPolygon($gold,[Drawing.Point[]]@('-44,-119','-31,-120','-18,-79','-31,-77'))
    $g.FillPolygon($blue,[Drawing.Point[]]@('2,-60','62,-52','54,-1','22,15','0,-10'))
    $g.FillRectangle($gold,23,-54,10,54)
    $g.FillRectangle($gold,10,-43,36,9)
    $g.FillRectangle($gold,10,-26,36,9)
}

function Add-CantonWord($g,$brush,$code) {
    $word = [Drawing.Drawing2D.GraphicsPath]::new()
    $font = [Drawing.FontFamily]::new('KaiTi')
    try {
        $word.AddString(([string][char]$code),$font,1,350,[Drawing.Point]::new(0,0),[Drawing.StringFormat]::GenericTypographic)
        $r = $word.GetBounds()
        $s = 266 / [Math]::Max($r.Width,$r.Height)
        $g.ScaleTransform($s,$s)
        $g.TranslateTransform((-$r.X-$r.Width/2),(-$r.Y-$r.Height/2))
        $g.FillPath($brush,$word)
    } finally { $word.Dispose(); $font.Dispose() }
}

function New-PowderStandard($key, $ground, $trim, $sea, $tails=0) {
    $width = if ($sea) {768} else {512}
    $x = if ($sea -and $tails) {322.56} else {$width/2}
    $im = [Drawing.Bitmap]::new($width,448)
    $g = [Drawing.Graphics]::FromImage($im)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $field = New-FlagBrush $ground
    $edge = New-FlagBrush $trim
    $gold = New-FlagBrush '#f2bc45'
    $white = New-FlagBrush '#fff8e5'
    $red = New-FlagBrush '#a22c36'
    $blue = New-FlagBrush '#1c4e8d'
    $pen = [Drawing.Pen]::new($edge,6)
    try {
        if ($sea) {
            $dest = Join-Path $base "data/sea/tex/${key}E.png"
        } else {
            $dest = Join-Path $temp.FullName "$key.png"
        }
        if ($sea -and !$tails) {
            $g.FillRectangle($field,0,0,$width,448)
        } else {
            $w = [int]($x*2)
            $g.FillRectangle($edge,0,0,$w,448)
            $g.FillRectangle($field,14,14,($w-28),420)
            if ($sea) {
                for ($i = 0; $i -lt $tails; $i++) {
                    $a = [int](448*$i/$tails)
                    $b = [int](448*($i+1)/$tails)
                    $m = [int](($a+$b)/2)
                    $inset = $m
                    if ($key -eq 'ni') { $m = 448*$i; $inset = [int]($m*0.85+33.6) }
                    $g.FillPolygon($edge,[Drawing.Point[]]@("643,$a","768,$m","643,$b"))
                    $g.FillPolygon($field,[Drawing.Point[]]@("627,$($a+14)","733,$inset","627,$($b-14)"))
                }
            }
        }
        $g.TranslateTransform($x,224)
        switch ($key) {
            'pl' {
                foreach ($dx in -1,1) {
                    foreach ($dy in -1,1) {
                        $state = $g.Save()
                        $g.TranslateTransform(($dx*76),($dy*74))
                        $g.ScaleTransform(.46,.46)
                        if ($dx -eq $dy) { Add-RoyalEagle $g $white $gold $false }
                        else { Add-PursuitKnight $g $white $gold $blue }
                        $g.Restore($state)
                    }
                }
                $g.FillRectangle($edge,-3,-137,6,274)
                $g.FillRectangle($edge,-137,-3,274,6)
                $g.FillPolygon($gold,[Drawing.Point[]]@('0,-21','17,0','0,21','-17,0'))
            }
            {$_ -in 'tq','tm'} {
                foreach ($sx in -1,1) {
                    foreach ($sy in -1,1) {
                        $state = $g.Save()
                        $g.ScaleTransform($sx,$sy)
                        $g.TranslateTransform(($x-48),175)
                        $g.DrawLines($pen,[Drawing.Point[]]@('-105,0','-32,0','-32,-32','0,-32','0,-110'))
                        $g.FillPolygon($edge,[Drawing.Point[]]@('-15,-3','-4,-16','8,-3','-4,10'))
                        $g.Restore($state)
                    }
                }
                if ($sea) { $g.ScaleTransform(1.2,1.2) }
                if ($key -eq 'tq') { Add-CantonWord $g $edge 0x6e05 }
                else { Add-CantonWord $g $white 0x660e }
            }
            'sr' {
                if ($sea) {
                    $pen.Brush = $blue
                    $pen.Width = 51
                    $g.DrawLine($pen,-432,-252,432,252)
                    $g.DrawLine($pen,-432,252,432,-252)
                } else {
                    Add-RoyalEagle $g $gold $white $true
                    $g.FillPolygon($red,[Drawing.Point[]]@('-31,-26','31,-26','28,19','0,43','-28,19'))
                    $g.FillRectangle($white,-4,-17,8,42)
                    $g.FillRectangle($white,-19,-5,38,8)
                }
            }
            'ss' {
                foreach ($sx in -1,1) {
                    foreach ($sy in -1,1) {
                        $state = $g.Save()
                        $g.ScaleTransform($sx,$sy)
                        $g.ScaleTransform(($width/512),1)
                        $g.FillPolygon($red,[Drawing.Point[]]@('0,-24','73,40','73,18','108,72','145,104','145,78','185,137','252,197','252,219','218,219','171,175','108,146','139,146','86,100','27,74','54,75','0,28'))
                        $g.Restore($state)
                    }
                }
                $g.FillEllipse($gold,-100,-100,200,200)
                $g.FillEllipse($red,-90,-90,180,180)
                $g.FillRectangle($gold,-57,-17,114,77)
                foreach ($i in -1,0,1) {
                    $y = if ($i) {-41} else {-69}
                    $g.FillRectangle($gold,($i*40-16),$y,32,61)
                    $g.FillRectangle($red,($i*40-5),$y,10,11)
                    $g.FillRectangle($red,($i*40-4),($y+20),8,15)
                }
                $g.FillEllipse($red,-15,16,30,30)
                $g.FillRectangle($red,-15,30,30,32)
            }
            'no' {
                if ($sea) { $g.ScaleTransform(1.44,1.44) }
                $g.FillEllipse($white,-128,-106,212,212)
                $g.FillEllipse($field,-81,-87,174,174)
                $v = for ($j=0; $j -lt 16; $j++) {
                    $angle = [Math]::PI*$j/8
                    $r = if ($j%2) {23} else {50}
                    [Drawing.Point]::new([int](82+$r*[Math]::Cos($angle)),[int]($r*[Math]::Sin($angle)))
                }
                $g.FillPolygon($white,[Drawing.Point[]]$v)
            }
            'ni' {
                if ($sea) { $g.ScaleTransform(1.2,1.2) }
                for ($i=0; $i -lt 16; $i++) {
                    $g.FillPolygon($edge,[Drawing.Point[]]@('-12,-79','0,-138','12,-79'))
                    $g.RotateTransform(22.5)
                }
                $g.FillEllipse($edge,-69,-69,138,138)
            }
        }
        $im.Save($dest,[Drawing.Imaging.ImageFormat]::Png)
    } finally {
        foreach ($obj in $pen,$field,$edge,$gold,$white,$red,$blue,$g,$im) { $obj.Dispose() }
    }
}
foreach ($sea in $false,$true) {
    New-PowderStandard 'pl' '#96283d' '#edc067' $sea 3
    New-PowderStandard 'tq' '#efc54b' '#242435' $sea 4
    New-PowderStandard 'tm' '#ab3022' '#efc35f' $sea 3
    New-PowderStandard 'ss' '#fff7e6' '#b28437' $sea
    New-PowderStandard 'ni' '#cc5517' '#ffe4a4' $sea 2
}
New-PowderStandard 'sr' '#285c39' '#d4b65a' $false
New-PowderStandard 'sr' '#fff9ea' '#194987' $true
New-PowderStandard 'no' '#16644f' '#d8b958' $false
New-PowderStandard 'no' '#a9262e' '#fff8e5' $true
& dotnet $Bench seapowder flags
if ($LASTEXITCODE -ne 0) { throw 'Cannot pack land standards' }
