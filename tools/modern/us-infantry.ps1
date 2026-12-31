# 在两个年代的基础步兵与武器齐备后调用。保留兵种键、人数、榴弹手和班用机枪。
function Add-USInfantry {
    function Add-USRifle($key,$name,$from,$ammo,$range) {
        $w=Copy-ModernValue $db.ARM[$from]
        $w.key=$key
        $w.n=$name
        $w.r=$range
        $db.ARM[$key]=$w
        $arms.ALIAS[$key]="m0_$key"
        $tables.weapons.arm[$key]=[ordered]@{a=$ammo}
        return $w
    }
    $w=Add-USRifle mk12 'Mk 12 精确射手步枪' m110 m855 650
    $w.L=395

    # 班用 M72A3 是随班携带的一次性副武器。由小队向仍在作战的士兵分配，保留主武器。
    function Set-USSquad($id,$slot,$rifle,$tip) {
        $k=$db.KIND[$id]
        $k.sq[$slot]=$rifle
        $db.resolved[$id].arms=$k.sq
        $k.range=$db.ARM[$rifle].r
        $k.fst=2
        $k.tip=$tip+'另配两具 M72A3 反坦克火箭筒。'
    }
    Set-USSquad ua_ran 4 mk12 '战术盔与插板背心，消声 M4A1、一支 Mk 12 精确射手步枪、一挺 M240B 和两挺 M249。'
    Set-USSquad ua_mar 3 mk12 '班长带三个火力组，配 M16A4、一支 Mk 12 精确射手步枪、三挺 M249 和三具 M203。'
    Set-USSquad ya_ran 4 m110 '消声 M4A1 配夜视装备，班内一支 M110 精确射手步枪、一挺 M240B 和两挺 M249。'
    Set-USSquad ya_mar 3 m110 '三个火力组，配消声 M27、一支 M110 精确射手步枪和三具独立榴弹发射器。'
    Set-USSquad ya_ng  3 m110 '第 101 空中突击师换装班，配 M7、两挺 M250 和一支 M110 精确射手步枪。'

    function Set-USSniper($id,$key,$name,$spotter,$carbine) {
        $w=Add-USRifle $key "$name 反器材步枪" m24 m2ap 1100
        $w.mag=10
        $w.c=4
        $w.snd='atr'
        # ap 让射手按重型步枪选择目标，穿透仍由共用的 .50 M2 穿甲弹结算。
        $w.ap=12
        $p=$tables.weapons.arm[$key]
        $p.sm=$tables.weapons.armDef.snp.sm
        $p.er=$tables.weapons.armDef.snp.er
        $k=$db.KIND[$id]
        $k.label="$name 反器材狙击组"
        $k.cd='反器材组'
        $k.shop="$name 反器材组"
        $k.tip="两人组。射手使用 $name 反器材步枪与 .50 穿甲弹，可对付轻型车辆。观察手携 $carbine。"
        $k.sq=$db.resolved[$id].arms=@($key,$spotter)
        $k.arm=$key
        $k.range=$w.r
        $k.foeV=1
        $db.NAT[$k.nat].names[$id]=@(1..12|ForEach-Object {"第 $_ 组 · 反器材组"})
    }
    Set-USSniper ua_snp m82a1 M82A1 m4car M4
    Set-USSniper ya_snp m107 M107 m4a1 M4A1
}
