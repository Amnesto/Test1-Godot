# 2001–2010 陆战。沿用仍在役的机型。改型才写独立机体、挂载、机组和碰撞数据。
function Add-ModernAir {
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
        $info="每架 $count 枚 $label 制导炸弹。投放后按固定坐标修正，不能追踪移动车辆。"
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
    Add-GpsLoadout ua_b52j ua_b52 B-52H GBU-31 2950 b52j 925 4
    $db.AIR.b52j.stk=48
    $db.KIND.ua_b52j.n=$db.AIR.b52j.ct=1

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
