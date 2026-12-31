#requires -version 7.5
# 在仓库根目录执行。-Base 指未加入 m0 的数据根目录，包含 data/db、data/proc、phys。
# 写完运行 bench physdbtest fit 和 bench moderntest。只扩充原表，新版不依赖生成器。
param([string]$Base = '.', [switch]$GroundOnly)
$ErrorActionPreference = 'Stop'
function Copy-ModernValue($v) {
    return ,(ConvertTo-Json -InputObject $v -Depth 80 -Compress | ConvertFrom-Json -DateKind String -AsHashtable -NoEnumerate)
}
function Read-ModernTable($f) {
    Get-Content -LiteralPath (Join-Path $Base $f) -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable -DateKind String
}
function Add-ModernKind($newId,$oldId,$label,$cd,$tip,$cost) {
    $nat = $newId.Substring(0,2)
    if (!$db.NAT.Contains($nat) -or !$db.KIND.Contains($oldId) -or $db.KIND.Contains($newId)) {throw "$newId / $oldId"}
    $k = Copy-ModernValue $db.KIND[$oldId]
    $resolved = Copy-ModernValue $db.resolved[$oldId]
    $k.nat=$nat
    $k.cw=$db.NAT[$nat].cw
    $k.label=$label
    $k.cd=$cd
    $k.tip=$tip
    foreach ($f in 'eras','vs','not') {$k.Remove($f)}
    if ($k.cls -ne 'gen') {
        $k.cost=$cost
        $db.NAT[$nat].kinds += $newId
        $db.NAT[$nat].names[$newId]=@(1..12|ForEach-Object {"第 $_ 组 · $cd"})
    }
    if ($k.cls -eq 'art' -and $tables.guns.art.Contains($oldId)) {$tables.guns.art[$newId]=$tables.guns.art[$oldId]}
    $db.KIND[$newId]=$k
    $db.resolved[$newId]=$resolved
    $db.order.kind+=$newId
    return $k
}
$db=Read-ModernTable 'data/db/game.json'
if($db.ERA.Contains('m0')){throw '基准已含 m0，请选原 18 年代版本。'}
$arms=Read-ModernTable 'data/proc/arm.json'
$tables=@{}
foreach($f in 'kinds','guns','weapons','ammo','armour','bursts','fit','melee') {$tables[$f]=Read-ModernTable "phys/$f.json"}
$db.ERA.m0=[ordered]@{name='21 世纪初 · 2000 年代';yr='2001–2010';ww=1;w2=1;cw=10;landOnly=1;tip='以十年后期的编制为主。热像、攻顶导弹与装甲步战车同场。四国战例均为假想，装备随年份开放。'}
$db.order.era+='m0'
$db.ERA.m2=[ordered]@{name='2020 年代';yr='2020–2026';ww=1;w2=1;cw=20;landOnly=1;tip='现代合成部队在 1.92 公里见方的战区交锋。六国推演均为假想，装备按战例限制。'}
$db.order.era+='m2'
foreach($prefix in 'u','y'){
$codes = if ($prefix -eq 'y') { 'a','b','r','c','k','p' } else { 'a','b','r','c' }
foreach($s in $codes){
    $nat="$prefix$s"
    $old=if ($s -in 'k','p') {'zr'}else{"z$s"}
    $n=Copy-ModernValue $db.NAT[$old]
    $n.kinds=@()
    $n.names=[ordered]@{}
    $n.era=if($prefix -eq 'y'){'m2'}else{'m0'}
    $n.cw=if($prefix -eq 'y'){20}else{10}
    if ($s -eq 'r') {$n.name='俄罗斯联邦武装力量';$n.short='俄罗斯'}
    if ($s -eq 'k') {
        $n.name='乌克兰武装部队';$n.short='乌克兰';$n.css='#326c9b';$n.css2='#265275';$n.rgb=@(.44,.72,1)
    }
    if ($s -eq 'p') {
        $n.name='伊朗武装部队';$n.short='伊朗';$n.css='#337760';$n.css2='#235743';$n.rgb=@(.52,.95,.7)
    }
    $n.gen=@(($nat+'_hq'),($n.short+'战斗群指挥官'),($n.short+'先遣队指挥官'))
    $db.order.nat+=$nat
    $db.NAT[$nat]=$n
    $db.NW[$nat]=$arms.NW[$nat]=$db.NW[$old]
}
}
. "$PSScriptRoot/ground.ps1"
. "$PSScriptRoot/vehicles.ps1"
. "$PSScriptRoot/scenarios.ps1"
Add-ModernGround
Add-ModernVehicles
foreach($id in 'ua_m1','ub_ch2','ur_90','ur_72','ur_80','uc_96','uc_99'){$db.KIND[$id].mbt=1}
foreach($key in 'm4car','m4gl','fgm148','qbz95','qbb95','qbu88'){$arms.ALIAS[$key]="m0_$key"}
if (!$GroundOnly){. "$PSScriptRoot/air.ps1"; Add-ModernAir}
Add-ModernScenarios

# 选兵窄栏使用短标题。展开单位可以看到型号、挂载与编制说明。
$cards=@{
    ua_jav='FGM-148 标枪'; ub_jav='FGM-148 标枪'; ua_mk19='Mk 19 榴弹机枪'; ua_81='M252 迫击炮'; ua_155='M198 榴弹炮'
    ub_gpm='L7A2 机枪组'; ub_81='L16A2 迫击炮'; ub_118='L118 榴弹炮'; ur_ags='AGS-17 榴弹机枪'; ur_82='2B14 迫击炮'
    ur_kor='9M133 短号'; ur_d30='D-30A 榴弹炮'; uc_77='77 式重机枪'; uc_82='67 式迫击炮'; uc_122='83 式榴弹炮'; uc_107='63 式火箭炮'
    ua_113='史崔克输送车'; ua_m2b='M2A3 步战车'; ua_m1='M1A2 SEP 坦克'; ua_aa='复仇者防空车'; ub_432='FV432 运兵车'
    ub_war='武士步战车'; ub_scm='弯刀侦察车'; ub_ch2='挑战者 2 坦克'; ub_aa='风暴防空车'; ur_btr='BTR-80 运兵车'; ur_tun='通古斯卡防空车'
    ua_ch='CH-47D 支奴干'; ua_ah='AH-64D 长弓'; ua_f16='F-16C · 常规'; ua_a10='A-10C · 常规'; ua_b52='B-52H · 常规'
    ub_lyn='山猫 AH.7'; ub_ah='阿帕奇 AH.1'; ub_har='鹞 GR.9'; ub_tor='狂风 GR.4'; ur_mi8='米-8MT 运输机'
    ur_su24='苏-24M 轰炸机'; ur_t22='图-22M3 轰炸机'; uc_z9w='直-9W 反坦克'
}
foreach($id in $cards.Keys){if($db.KIND.Contains($id)){$db.KIND[$id].shop=$cards[$id]}}

. "$PSScriptRoot/vehicles20.ps1"
Add-ModernGround20
Add-ModernVehicles20
if (!$GroundOnly){ Add-Air2020 }
Add-Exercises20
. "$PSScriptRoot/us-infantry.ps1"
. "$PSScriptRoot/fpv.ps1"
Add-USInfantry
Add-FpvTeams

# 原有 JSON 保留排版和数值精度。大表只在末尾追加新记录。
function Add-ModernRows($f,$next){
    $src=[IO.File]::ReadAllText((Resolve-Path (Join-Path $Base $f))).Replace("`r`n","`n")
    $orig=[Text.Json.JsonDocument]::Parse($src,[Text.Json.JsonDocumentOptions]::new())
    $sep=if($src.Contains("`n")){",`n"}else{','}
    foreach($p in $orig.RootElement.EnumerateObject()){
        $raw=$p.Value.GetRawText()
        $v=$next[$p.Name]
        if($p.Name -ceq 'order' -or $p.Name -in 'SPF3','AAV','rules'){
            $out=ConvertTo-Json -InputObject $v -Depth 80 -Compress
            if($p.Name -eq 'rules'){
                $oldCount=$p.Value.GetArrayLength()
                $extra=foreach($j in $oldCount..($v.Count-1)){ConvertTo-Json -Compress -InputObject $v[$j]}
                $out=$raw.Substring(0,$raw.Length-1).TrimEnd()+",`n"+($extra -join ",`n")+"`n]"
            }
        }elseif($p.Value.ValueKind -eq 'Object'){
            $known=[System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            foreach($row in $p.Value.EnumerateObject()){[void]$known.Add($row.Name)}
            $items=@(foreach($k in $v.Keys){
                if(!$known.Contains($k)){
                    (ConvertTo-Json -InputObject $k -Compress)+':'+(ConvertTo-Json -InputObject $v[$k] -Depth 80 -Compress)
                }
            })
            if(!$items.Count){continue}
            $out=$raw.Substring(0,$raw.Length-1).TrimEnd()
            if($out -ne '{'){$out+=$sep}
            $out+=($items -join $sep)
            if($raw.Contains("`n")){$out+="`n"}
            $out+='}'
        }else{continue}
        if($raw -ceq $out){continue}
        if($src.IndexOf($raw,[StringComparison]::Ordinal) -ne $src.LastIndexOf($raw,[StringComparison]::Ordinal)){throw "重复段 $f $($p.Name)"}
        $src=$src.Replace($raw,$out)
    }
    if($f -eq 'phys/weapons.json'){
        $part=$orig.RootElement.GetProperty('arm').GetProperty('pst').GetRawText()
        $src=$src.Replace($part,(ConvertTo-Json -InputObject $next.arm.pst -Depth 10 -Compress))
    }
    $orig.Dispose()
    [void]($src|ConvertFrom-Json -AsHashtable -DateKind String)
    [IO.File]::WriteAllText((Resolve-Path $f),$src,[Text.UTF8Encoding]::new($false))
}
Add-ModernRows 'data/db/game.json' $db
Add-ModernRows 'data/proc/arm.json' $arms
foreach($k in 'kinds','ammo','guns','armour','weapons','bursts'){Add-ModernRows "phys/$k.json" $tables[$k]}
foreach($n in 'ua','ub','ur','uc','ya','yb','yr','yc','yk','yp'){"$n "+$db.NAT[$n].kinds.Count+' '+($db.NAT[$n].kinds -join ' ')}
