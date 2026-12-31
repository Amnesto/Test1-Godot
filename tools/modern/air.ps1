# 2001–2010 陆战。沿用仍在役的机型。改型才写独立机体、挂载、机组和碰撞数据。
function Add-AirCard($id, $from, $label, $card, $tip, $price, $type = '') {
    $k = Add-ModernKind $id $from $label $card $tip $price
    $old = $k.ac
    if ($type) {
        if ($db.AIR.Contains($type)) { throw "重复机体 $type" }
        foreach ($tab in 'AIR','AB','LAYA') {
            $db[$tab][$type] = Copy-ModernValue $db[$tab][$old]
        }
        $tables.guns.air[$type] = Copy-ModernValue $tables.guns.air[$old]
        $k.ac = $type
        $db.AIR[$type].n = $label
        if ($k.Contains('hel')) { $db.AIR[$type].doorModel = $old }
        else { $db.AIR[$type].rackModel = $old }
    }
    if ($k.Contains('an')) { $k.an = $db.AIR[$k.ac].n }
}

function Set-AirFrame($type,$length,$span,$box,$tanks,$copilot=-1) {
    $a=$db.AIR[$type]
    $a.len=$length
    $a.span=$span
    $a.seat=$box.s.Count
    $a.Remove('model')
    $db.AB[$type]=$box
    $seats=@()
    foreach($pt in $box.s) {
        $i=$seats.Count
        $role=if($i -eq 0){'P'}elseif($i -eq $copilot){'C'}else{'O'}
        $seats+=,[ordered]@{r=$role;x=$pt[0];y=($pt[1]-0.38);z=$pt[2];v=$i}
    }
    $db.LAYA[$type]=[ordered]@{S=$seats;e=$box.e;T=$tanks;q=$box;H=$false;er=0.62;cp=0;co=$copilot}
}

function Add-ModernAir {
    Add-AirCard ua_uh za_uh 'UH-60L“黑鹰”' 黑鹰 '机舱载 11 人，左右各有一挺舱门机枪' 760 uh60l
    $db.AIR.uh60l.cap = 11
    Add-AirCard ua_ch za_ch 'CH-47D“支奴干”' 支奴干 '双旋翼重型运输机，尾门可装卸 33 人' 850
    Add-AirCard ua_ah za_ah 'AH-64D“长弓阿帕奇”' 长弓 '两架，每架八枚激光制导“地狱火”，带火箭和 30 毫米链炮' 1650 ah64d
    Add-AirCard ua_f16 za_f16 'F-16C 战斗机（对地挂载）' F-16C '双机，每架两枚“幼畜”空地导弹，两枚格斗弹和两枚炸弹' 1380 f16cas
    $db.AIR.f16cas.agm = @('mav',2)
    $db.AIR.f16cas.aam = @('aim9l',2)
    $db.AIR.f16cas.bomb = @(227,2)
    Add-AirCard ua_a10 za_a10 'A-10C“雷电”Ⅱ 攻击机' A-10C '30 毫米机炮、两枚空地导弹和四枚炸弹，另有两枚近距自卫弹' 1480 a10c
    $db.AIR.a10c.aam = @('aim9l',2)
    Add-AirCard ua_b52 za_b52 'B-52H“同温层堡垒”' B-52H '大范围常规轰炸，取消尾炮，返场准备时间长' 2650 b52h
    $db.AIR.b52h.gun = 0
    $db.AIR.b52h.seat = 5
    $db.AIR.b52h.bay = 1
    $db.AIR.b52h.fl = 1
    $db.LAYA.b52h.S = @($db.LAYA.b52h.S[0..4])
    foreach ($i in 2..4) {
        $db.LAYA.b52h.S[$i].r = 'O'
        $db.LAYA.b52h.S[$i].Remove('g')
        $db.LAYA.b52h.S[$i].z = 10.0 - ($i-2)*0.8
    }
    $tables.guns.air.b52h = [ordered]@{}

    # 同一机体的独立挂载。弹体、装药、可见模型与导航方式各自登记。
    $tables.ammo.bombs['254']=@(360,95,5000)
    $tables.ammo.bombs['925']=@(460,430,10000)
    function Add-GpsLoadout($id,$source,$name,$label,$price,$model,$mass,$count){
        $title="$name · $label"
        $info="每架 $count 枚 $label 制导炸弹。投放后按固定坐标修正，圈选分配给不同的可见敌军。"
        $parent=$db.KIND[$source].ac
        Add-AirCard $id $source $title $title $info $price $model
        $a=$db.AIR[$model]
        $a.model=$parent
        $a.rackModel=$db.AIR[$parent].rackModel
        $a.bomb=@($mass,$count)
        $a.bombName=$label
        $a.cep=5
        $a.Remove('agm')
    }
    Add-GpsLoadout ua_f16j ua_f16 F-16C GBU-38 1520 f16j 254 2
    Add-GpsLoadout ua_a10j ua_a10 A-10C GBU-38 1550 a10j 254 2
    Add-GpsLoadout ua_b52j ua_b52 B-52H GBU-31 2950 b52j 925 12
    $db.AIR.b52j.stk=108
    $db.KIND.ua_b52j.n=$db.AIR.b52j.ct=1
    $db.AIR.b52j.Remove('model')
    $db.AIR.b52j.external=12
    $db.KIND.ua_b52j.shop='B-52H · 12 枚'

    Add-AirCard ua_b2 ua_b52j 'B-2A“幽灵”隐身轰炸机' B-2A '飞翼轰炸机，内置 16 枚 GBU-31，圈选后分配给区内可见敌军' 3650 b2a
    $db.KIND.ua_b2.shop='B-2A · 16 枚'
    $a=$db.AIR.b2a
    $a.Remove('external')
    $a.Remove('smk')
    $a.hp=166
    $a.v=94
    $a.turn=0.18
    $a.bomb=@(925,16)
    $a.stk=139
    $a.rea=288
    $a.alt=550
    # 无垂尾。飞翼各横截面的横向距离、后缘、前缘和半厚，模型和碰撞共用。
    $wing=@(@(0,-10.45,10.45,1.28),@(4.62,-6.38,6.67,0.97),@(9.28,-10.45,2.86,0.59),@(13.9,-6.41,-0.92,0.43),@(26.06,-10.45,-9.52,0.12))
    $box=[ordered]@{h=@(2.2,-1.35,1.6);z=@(-10.45,10.45);w=@(26.06,-10.45,10.45,0,0);c=@(0,-10.45);e=@(@(4.2,0.53,-0.4),@(5.8,0.53,-0.4),@(-4.2,0.53,-0.4),@(-5.8,0.53,-0.4));s=@(@(0.56,1.48,6.48,0,0),@(-0.56,1.48,6.48,0,0));wing=$wing}
    Set-AirFrame b2a 20.9 52.12 $box @(@(8,0,-2,0.74),@(-8,0,-2,0.74),@(12,0,-3,0.58),@(-12,0,-3,0.58)) 1

    Add-AirCard ub_ch zb_ch '“支奴干”HC.2' 支奴干 '重型运输机，33 个座位，后部跳板门' 840 hc2
    Add-AirCard ub_lyn zb_lyn '“山猫”AH.7 通用直升机' 山猫 '轻型空运，一架载九人，这套运输挂载不带导弹' 580 lyn7
    $db.KIND.ub_lyn.n = 1
    $db.AIR.lyn7.Remove('msl')
    $db.AIR.lyn7.Remove('atk')
    Add-AirCard ub_ah za_ah '“阿帕奇”AH.1 武装直升机' 阿帕奇 '双机反装甲支援，携带“地狱火”、火箭弹和 30 毫米链炮' 1650 wah1
    $db.resolved.ub_ah.pilot = $db.resolved.zb_lyn.pilot
    Add-AirCard ub_har zb_har '“鹞”GR.9 攻击机' 鹞GR.9 '携带两枚千磅炸弹和两枚“幼畜”空地导弹，无机炮' 1260 har9
    $db.AIR.har9.span = 9.25
    $db.AIR.har9.gun = 0
    $db.AIR.har9.am = 0
    $db.AIR.har9.Remove('rk')
    $db.AIR.har9.bomb = @(454,2)
    $db.AIR.har9.agm = @('mav',2)
    $tables.guns.air.har9 = [ordered]@{}
    $db.AB.har9.w[0] = 4.625
    $db.LAYA.har9.q = Copy-ModernValue $db.AB.har9
    Add-AirCard ub_tor zb_tor '“狂风”GR.4 战术轰炸机' 狂风 '低空突防，每架四枚千磅炸弹，两枚格斗弹自卫' 1410 tor4
    $db.AIR.tor4.gun = 1
    $db.AIR.tor4.bomb = @(454,4)
    $db.AIR.tor4.aam = @('aim9l',2)
    $tables.guns.air.tor4.guns[0][1] = 1

    Add-AirCard ur_mi8 zr_mi8 '米-8MT 运输直升机' 米-8MT '载 24 人，带舱门机枪和 57 毫米火箭弹' 760
    Add-AirCard ur_mi24 zr_mi24 '米-24V“雌鹿”' 米-24V '每架四枚反坦克导弹、两具 80 毫米火箭巢，另可运八人' 1490 mi24v
    $db.AIR.mi24v.rk = @(4,40)
    $tables.guns.air.mi24v.rk = 'rk_80'
    Add-AirCard ur_m29 zr_m29 '米格-29 战斗机' 米格-29 '双机巡逻，有四枚近距格斗弹，也能对地投弹' 1250
    Add-AirCard ur_su25 zr_su25 '苏-25 攻击机' 苏-25 '装甲攻击机，30 毫米机炮、火箭弹和炸弹' 1200
    Add-AirCard ur_su24 zr_su24 '苏-24M 战术轰炸机' 苏-24M '每架十六枚 250 千克炸弹，适合成片目标' 1450
    Add-AirCard ur_t22 zr_t22 '图-22M3 远程轰炸机' 图-22M3 '常规轰炸，每架三十枚 250 千克炸弹，转弯半径大' 2300

    Add-AirCard uc_s70 zc_s70 'S-70C“黑鹰”' S-70C '运输型，载 14 人，没有机载武器' 800
    Add-AirCard uc_z9 zc_z9 '直-9 通用直升机' 直-9 '小型运输直升机，一次运送九人' 560
    Add-AirCard uc_z9w zc_z9 '直-9W 反坦克直升机' 直-9W '双机，每架四枚红箭-8，采用昼间瞄具，不搭载步兵' 920 z9w
    $db.KIND.uc_z9w.n = 2
    $db.AIR.z9w.Remove('cap')
    $db.AIR.z9w.atk = 1
    $db.AIR.z9w.msl = @('hj8',4)
    $db.AIR.z9w.ct = 2

    # 近距格斗弹以同时代同用途红外弹的已有模型代算，避免将宣传中的峰值当命中率。
    $db.MSL.pl8 = Copy-ModernValue $db.MSL.aim9l
    $db.MSL.pl8.n = '霹雳-8'
    $tables.guns.msl.pl8 = @(115,160,'aam')
    Add-AirCard uc_j10 zc_j7 '歼-10A 战斗机' 歼-10A '双机，每架两枚霹雳-8 格斗弹，两枚 250 千克炸弹' 1170 j10a
    $db.KIND.uc_j10.n = 2
    $a = $db.AIR.j10a
    $a.span = 9.75
    $a.len = 15.5
    $a.fl = 1
    $a.aam = @('pl8',2)
    $a.bomb = @(250,2)
    $a.rackModel = 'f16'
    $a.am = 4
    $a.gun = 1
    $a.sap = 28
    $a.v = $db.AIR.f16.v
    $a.turn = $db.AIR.m29.turn
    $a.hp = $db.AIR.f16.hp
    $tables.guns.air.j10a.guns[0] = @('am23_ap',2)
    # 新网格有鸭翼和三角翼。机身、驾驶员、发动机、燃油和机翼包围盒与模型同时更新。
    $db.AB.j10a = [ordered]@{h=@(0.81,-0.89,0.79);z=@(-7.30,8.2);w=@(4.875,-4.10,2.28,-0.03,0.10);c=@(0.95,-6.3);e=,@(0,0,-4.2);s=,@(0,0.87,3.85,0,0)}
    $layout = Copy-ModernValue $db.LAYA.f16
    $layout.S[0].y = 0.74
    $layout.S[0].z = 3.85
    $layout.e = ,@(0,0,-4.2)
    $layout.T = ,@(0,0,1.3,0.56)
    $layout.q = Copy-ModernValue $db.AB.j10a
    $db.LAYA.j10a = $layout

    Add-AirCard uc_q5 zc_q5 '强-5 攻击机' 强-5 '低空攻击，机炮、火箭和四枚炸弹' 900
    Add-AirCard uc_h6 zc_h6 '轰-6 轰炸机' 轰-6 '常规轰炸型，每架十八枚 250 千克炸弹' 2000
}

# 2020–2026。保持原有武器族的弹道。只建模本场编组携带的挂载，近距红外弹按同一套拦截假设处理。
function Add-Air2020 {
    foreach($row in @(@('aim9x','AIM-9X“响尾蛇”',84,127),@('asraam','ASRAAM',88,166),@('pl10','霹雳-10',105,160))){
        $db.MSL[$row[0]]=Copy-ModernValue $db.MSL.aim9l
        $db.MSL[$row[0]].n=$row[1]
        $tables.guns.msl[$row[0]]=@($row[2],$row[3],'aam')
    }
    function Same-Air($id,$from,$type='') {
        $src=$db.KIND[$from]
        Add-AirCard $id $from $src.label $src.cd $src.tip $src.cost $type
        if ($type) {
            $old=$db.AIR[$src.ac]
            $a=$db.AIR[$type]
            $a.model=if($old.model){$old.model}else{$src.ac}
            foreach($k in 'doorModel','rackModel'){if($old.Contains($k)){$a[$k]=$old[$k]}}
        }
    }
    function New-Lift($id,$from,$label,$cd,$tip,$cost,$type) {
        Add-AirCard $id $from $label $cd $tip $cost $type
        $key=$db.KIND[$from].ac
        $a=$db.AIR[$type]
        $a.model=$key
        $a.doorModel=if($db.AIR[$key].doorModel){$db.AIR[$key].doorModel}else{$key}
        $a.nv=3
        $a.fl=1
        $db.KIND[$id].shop=$cd
    }
    New-Lift ya_uh ua_uh 'UH-60M“黑鹰”' 'UH-60M 黑鹰' '载 11 人，两侧舱门机枪，夜间运输' 810 uh60m
    New-Lift ya_ch ua_ch 'CH-47F“支奴干”' 'CH-47F 支奴干' '带跳板门，本场运输编组可载 33 人' 880 ch47f
    New-Lift ya_ah ua_ah 'AH-64E“阿帕奇”' 'AH-64E' '双机，每架八枚“地狱火”、火箭弹和 30 毫米链炮' 1730 ah64e
    Same-Air ya_f16j ua_f16j f16jx
    Same-Air ya_a10j ua_a10j a10jx
    foreach($key in 'f16jx','a10jx'){$db.AIR[$key].aam=@('aim9x',2)}
    Same-Air ya_b52j ua_b52j b52jx
    $db.AIR.b52jx.bomb=@(925,20)
    $db.AIR.b52jx.stk=178
    $db.KIND.ya_b52j.tip='翼下 12 枚，内置 8 枚 GBU-31。圈选分配给区内可见敌军。'
    $db.KIND.ya_b52j.shop='B-52H · 20 枚'
    $db.KIND.ya_b52j.cost=3300
    Same-Air ya_b2 ua_b2
    Add-AirCard ya_b2m ua_b2 'B-2A · GBU-57' 'B-2A · GBU-57' '单机，两枚 GBU-57 重型钻地弹。按地表与建筑碰撞结算，不模拟地下工事。' 3700 b2m
    $db.KIND.ya_b2m.shop='B-2A · GBU-57'
    $a=$db.AIR.b2m
    $a.model='b2a'
    $a.bomb=@(13600,2)
    $a.bombName='GBU-57'
    $a.stk=43
    # 游戏内按重型航弹分档，沿用通用破片上限。未建模地下介质，不能推算现实破坏范围。
    $tables.ammo.bombs['13600']=@(800,2000,10000)
    Add-AirCard ya_f35 ua_f16j 'F-35A“闪电”Ⅱ' F-35A '双机，每架两枚 GBU-31，配 25 毫米机炮和近距自卫弹' 2140 f35a
    $db.KIND.ya_f35.shop='F-35A · GBU-31'
    $a=$db.AIR.f35a
    $a.bay=1
    $a.bomb=@(925,2)
    $a.bombName='GBU-31'
    $a.aam=@('aim9x',2)
    $a.ca=25
    $a.gun=1
    $a.am=3.3
    $a.v=125
    $a.hp=57
    $a.turn=0.60
    $tables.guns.airRpm.ac25_ap=3300
    $tables.guns.air.f35a.guns[0]=@('ac25_ap',1)
    $box=[ordered]@{h=@(1.17,-0.85,0.95);z=@(-7.7,8);w=@(5.35,-3.6,2.7,0.17,0.25);c=@(3.6,-5.5);e=,@(0,0,-4.7);s=,@(0,1.16,4.23,0,0)}
    Set-AirFrame f35a 15.7 10.7 $box @(@(1.4,0,-0.85,0.52),@(-1.4,0,-0.85,0.52))

    New-Lift yb_ch ub_ch '“支奴干”HC.6' '支奴干 HC.6' '本场载 33 人，机尾带跳板门' 880 hc6
    Same-Air yb_ah ya_ah
    $db.resolved.yb_ah.pilot=$db.resolved.ub_ah.pilot
    Add-AirCard yb_ty ub_tor '“台风”FGR4' '台风' '双机，每架四枚铺路 IV，两枚 ASRAAM 和 27 毫米机炮' 1850 ty4
    $db.KIND.yb_ty.shop='台风 · 铺路 IV'
    $a=$db.AIR.ty4
    foreach($k in 'bm','low','stk','alt'){$a.Remove($k)}
    $a.rackModel='f16'
    $a.aam=@('asraam',2)
    $a.ca=27
    $a.am=5
    $a.v=129
    $a.turn=0.65
    $a.hp=58
    $a.bomb=@(227,4)
    $a.bombName='铺路 IV'
    $a.cep=5
    $box=[ordered]@{h=@(0.93,-0.91,0.8);z=@(-7.67,8.29);w=@(5.475,-5.5,1.83,0.05,0.12);c=@(1.33,-6.15);e=@(@(-0.56,0,-4.3),@(0.56,0,-4.3));s=,@(0,1.08,4.43,0,0)}
    Set-AirFrame ty4 15.96 10.95 $box @(@(1.62,0,-1.14,0.53),@(-1.62,0,-1.14,0.53))
    Add-AirCard yb_f35 ya_f35 'F-35B“闪电”Ⅱ' F-35B '双机，每架两枚铺路 IV，带 ASRAAM 自卫，不挂机炮吊舱' 1970 f35b
    $db.KIND.yb_f35.shop='F-35B · 铺路 IV'
    $db.resolved.yb_f35.pilot=$db.resolved.ub_har.pilot
    $a=$db.AIR.f35b
    $a.bomb=@(227,2)
    $a.bombName='铺路 IV'
    $a.aam=@('asraam',2)
    $a.am=$a.gun=0
    $a.turn=0.57
    $tables.guns.air.f35b=[ordered]@{}

    Same-Air yr_mi8 ur_mi8
    Same-Air yr_mi24 ur_mi24
    Same-Air yr_m29 ur_m29
    Same-Air yr_su25 ur_su25
    Same-Air yr_t22 ur_t22
    Add-AirCard yr_su34 ur_su24 '苏-34 战术轰炸机' 苏-34 '双机，每架四枚 FAB-500 加装滑翔修正组件，按坐标攻击' 1890 su34
    $db.KIND.yr_su34.shop='苏-34 · FAB-500'
    $a=$db.AIR.su34
    $a.v=119
    $a.hp=99
    $a.alt=345
    $a.stk=71
    $a.bomb=@(500,4)
    $a.bombName='FAB-500 / UMPK'
    $a.cep=16
    $a.gun=1
    $a.ca=30
    $tables.guns.air.su34.guns[0]=@('gsh30_ap',1)
    $box=[ordered]@{h=@(1.68,-0.93,1.13);z=@(-11.4,11.94);w=@(7.35,-5.95,2.54,0.13,0.2);c=@(4.9,-7.26);e=@(@(-1.56,-0.24,-5.44),@(1.56,-0.24,-5.44));s=@(@(0.56,1.33,6.43,0,0),@(-0.56,1.33,6.43,0,0))}
    Set-AirFrame su34 23.34 14.7 $box @(@(-2.45,0,-2.9,0.63),@(2.45,0,-2.9,0.63)) 1

    Same-Air yc_z9 uc_z9
    Same-Air yc_z9w uc_z9w
    Same-Air yc_j10 uc_j10
    Same-Air yc_h6 uc_h6
    Add-AirCard yc_j16 uc_j10 '歼-16 多用途战斗机' 歼-16 '双机，每架两枚霹雳-10 和四枚 250 千克常规炸弹' 1520 j16
    $db.KIND.yc_j16.shop='歼-16 · 对地'
    $a=$db.AIR.j16
    $a.hp=74
    $a.v=127
    $a.turn=0.55
    $a.aam=@('pl10',2)
    $a.bomb=@(250,4)
    $a.ca=30
    $tables.guns.air.j16.guns[0]=@('gsh30_ap',1)
    $box=[ordered]@{h=@(1.23,-0.93,0.92);z=@(-10.8,11.14);w=@(7.35,-5.95,2.54,0.13,0.2);c=@(4.9,-7.26);e=@(@(-1.56,-0.24,-5.44),@(1.56,-0.24,-5.44));s=@(@(0,1.22,6.36,0,0),@(0,1.37,4.85,0,0))}
    Set-AirFrame j16 21.94 14.7 $box @(@(-2.45,0,-2.9,0.63),@(2.45,0,-2.9,0.63))
    Add-RegionalAir
}

function Add-RegionalAir {
    # 米格-29 采用 2023 年出现的改装挂载。米-24V 不套用俄方反坦克弹。
    Add-AirCard yk_mi8 ur_mi8 '米-8MT 运输直升机' 米-8MT '最多 24 名步兵，舱门机枪与火箭弹' 760 mi8u
    Add-AirCard yk_mi24 ur_mi24 '米-24V“雌鹿”' 米-24V '双侧火箭巢和机头旋转机枪，可运八人' 1190 mi24u
    $db.AIR.mi24u.doorModel='mi24'
    $db.AIR.mi24u.Remove('msl')
    Add-AirCard yk_m29 ur_m29 '米格-29 · JDAM-ER' 米格-29 '双机，每架两枚 JDAM-ER 和两枚 R-73，圈选可分配给不同目标' 1480 m29u
    $db.KIND.yk_m29.shop='米格-29 · 制导'
    $a=$db.AIR.m29u
    $a.aam=@('r73',2)
    $a.bomb=@(254,2)
    $a.bombName='JDAM-ER'
    $a.cep=5
    Add-AirCard yk_su25 ur_su25 '苏-25 攻击机' 苏-25 '对地支援，30 毫米机炮、火箭和常规炸弹' 1200 su25u
    Add-AirCard yk_su24 ur_su24 '苏-24M 战术轰炸机' 苏-24M '双机，每架十六枚 250 千克常规炸弹' 1450 su24u
    Add-AirCard yk_f16 ua_f16 'F-16AM 战斗机' F-16AM '双机巡逻，20 毫米机炮和近距响尾蛇导弹，对地仅扫射' 1310 f16am
    $a=$db.AIR.f16am
    $a.Remove('bomb')
    $a.Remove('agm')
    $a.rackModel='f16'
    $db.resolved.yk_f16.pilot=$db.resolved.ur_m29.pilot

    Add-AirCard yp_ch va_ch 'CH-47C“支奴干”' CH-47C '双旋翼重型运输机，本场运输编组 33 个座位' 800 ch47c
    Add-AirCard yp_ah va_ah1 'AH-1J“海眼镜蛇”' AH-1J '双机，每架四枚图凡反坦克弹、两具火箭巢和机首三管机炮' 1280 ah1j
    $a=$db.AIR.ah1j
    $a.Remove('run')
    $a.msl=@('toophan',4)
    $a.rk=@(4,14)
    $a.hw[0]=[ordered]@{a=0;h=1.5;nb=7;r=560;c=1;p=0.1;cn=20;y=0.79;z=4.66;n='M197 20 毫米机炮'}
    $tables.guns.air.ah1j.hw=@('ac20m_ap')
    $db.AB.ah1j.e=@(@(0.32,2.67,-1.52),@(-0.32,2.67,-1.52))
    $db.LAYA.ah1j.e=$db.AB.ah1j.e
    $db.LAYA.ah1j.q=$db.AB.ah1j
    Add-AirCard yp_f4 va_f4 'F-4E“鬼怪”Ⅱ 战斗轰炸机' F-4E '双机，20 毫米机炮、近距格斗弹和八枚常规炸弹' 1080 f4e
    Add-AirCard yp_su24 ur_su24 '苏-24MK 战术轰炸机' 苏-24MK '双机，每架八枚 500 千克常规炸弹' 1470 su24mk
    $db.AIR.su24mk.bomb=@(500,8)
    Add-AirCard yp_f14 va_f4 'F-14A“雄猫”截击机' F-14A '双机近距巡逻，20 毫米机炮和两枚格斗弹，未模拟超视距拦截' 1250 f14a
    $a=$db.AIR.f14a
    $a.Remove('bomb')
    $a.Remove('atk')
    $a.v=130
    $a.hp=72
    $a.turn=0.49
    $a.fl=1
    $a.am=6.7
    $box=[ordered]@{h=@(1.06,-0.81,0.94);z=@(-9.25,9.85);w=@(9.775,-5.24,1.84,0.15,0.22);c=@(4.91,-5.67);e=@(@(-1.57,-0.21,-4.99),@(1.57,-0.21,-4.99));s=@(@(0,1.22,5.87,0,0),@(0,1.35,4.39,0,0))}
    Set-AirFrame f14a 19.1 19.55 $box @(@(-2.45,0,-1.76,0.59),@(2.45,0,-1.76,0.59))
}
