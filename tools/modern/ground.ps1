# 建制以班组为单位。不同弹药分键，借用外形不共享武器数据。
function Add-ModernGround {
    $tables.kinds.rules+=,@('gen=Modern00 cls=inf,gen,art','arm=pasgt mel=bayo')
    $tables.kinds.rules+=,@('gen=Modern00 cls=veh','arm=cvc mel=butt')
    $tables.kinds.rules+=,@('gen=Modern00 cls=air','arm=cvc mel=-')
    $tables.kinds.rules+=,@('nat=ua,ub cls=inf,gen,art','arm=plate00')
    $tables.kinds.rules+=,@('nat=uc id~^uc_(reserve|77|82|122|107)$','arm=hStl')
    # 躯干插板仅占正侧投影的一部分，沿用全游戏覆盖判定。
    $tables.armour.mats.plate00=@(4,5,12,13,28,0.15)
    $vest=Copy-ModernValue $tables.armour.sets.pasgt
    $vest.n='带硬质插板的防护背心、芳纶盔'
    $vest.thorax=@('plate00',0.63,0.48)
    $tables.armour.sets.plate00=$vest
    function New-HandWeapon($key,$from,$name,$ammo,$mesh){
        $w=Copy-ModernValue $db.ARM[$from]
        $w.n=$name
        $w.key=$key
        $db.ARM[$key]=$w
        $arms.ALIAS[$key]=if($mesh){$mesh}else{$from}
        $p=Copy-ModernValue $tables.weapons.arm[$from]
        if ($ammo){$p.a=$ammo}
        $tables.weapons.arm[$key]=$p
        return $w
    }
    # 不复用英军 80 年代同名的防空导弹 jvl。
    $m=Copy-ModernValue $db.MSL.drg
    $m.n='FGM-148“标枪”反坦克导弹'
    $m.ca=127
    $m.r=@(150,2000)
    $m.v=145
    $m.pen=620
    $m.g='fnf'
    $m.top=1
    $m.sg=0.42
    $m.f=0.09
    $db.MSL.fgm148=$m
    $tables.guns.msl.fgm148=@(11.8,127,'msl_s')
    $w=New-HandWeapon fgm148 drg $m.n
    $w.r=$m.r[1]
    $w.c=16
    $w.ml=14
    $w.heat=$m.pen
    $w.v=$m.v
    $w.msl=$tables.weapons.arm.fgm148.msl='fgm148'
    $m=Copy-ModernValue $db.MSL.kon
    $m.n='9M133“短号”'
    $m.g='saclos'
    $m.ca=152
    $m.r=@(100,2000)
    $m.v=240
    $m.pen=800
    $m.sg=0.52
    $m.f=0.1
    $db.MSL.kornet=$m
    $tables.guns.msl.kornet=@(26,152,'msl_m')
    $w=New-HandWeapon star jvl '“星光”防空导弹' $null blp
    $w.aam=$tables.weapons.arm.star.msl='hvm'
    $w=New-HandWeapon m4car m162 'M4 卡宾枪' m855car
    $w.c=1.15
    $w.r=380
    $w.mv=0.46
    $w=New-HandWeapon m4gl m203 'M4 卡宾枪与 M203 榴弹发射器' m855car
    $w.r=380
    # 消声型保留正常弹药和点射节奏，声音与枪口特效分开处理。
    $db.BURST.m4sd=$db.BURST.m16
    $w=New-HandWeapon m4sd m4car 'M4A1 消声卡宾枪' $null m0_m4sd
    $w.snd='m4sd'
    $tables.weapons.arm.m4sd.nz=0.38
    $w=New-HandWeapon m4sg m4gl 'M4A1 消声卡宾枪与 M203' $null m0_m4sg
    $w.snd='m4sd'
    $tables.weapons.arm.m4sg.nz=0.38
    $w=New-HandWeapon m16a4 m162 'M16A4 步枪' $null m0_m16a4
    $w=New-HandWeapon m16gl m203 'M16A4 步枪与 M203' $null m0_m16gl
    $w=New-HandWeapon m240b m60 'M240B 通用机枪' $null l7
    $tables.weapons.arm.m240b.rpm=700
    $w=New-HandWeapon l85a2 l85 'L85A2 步枪'
    $w.Remove('jam')
    $w=New-HandWeapon l110 m249 'L110 短管轻机枪' m855car
    $w=New-HandWeapon ak74m ak74 'AK-74M 突击步枪'
    $w=New-HandWeapon akgp a74g 'AK-74M 与 GP-25 榴弹发射器'
    $w=New-HandWeapon qbz95 t81 '95 式自动步枪' dbp87 l85
    $w.r=410
    $w.L=148
    $w.p=0.42
    $w=New-HandWeapon qbb95 t81l '95 式班用机枪' dbp87 l86
    $w.r=460
    $w.ml=4.4
    $w=New-HandWeapon qbu88 svd '88 式狙击步枪' dbp88 l85
    $w.r=650
    $w.L=350
    $a=Copy-ModernValue $tables.ammo.rows.m855
    $a.n='5.56 毫米 M855（短枪管）'
    $a.v=880
    $tables.ammo.rows.m855car=$a
    $a=Copy-ModernValue $tables.ammo.rows.m855
    $a.n='5.8 毫米普通弹'
    $a.d=$a.dc=6
    $a.m=0.00415
    $a.v=920
    $tables.ammo.rows.dbp87=$a
    $a=Copy-ModernValue $a
    $a.n='5.8 毫米重弹'
    $a.m=0.005
    $a.v=865
    $tables.ammo.rows.dbp88=$a
    function New-Section($id,$base,$title,$cd,$tip,$price,$list,$nv=0) {
        $k=Add-ModernKind $id $base $title $cd $tip $price
        $k.sq=$db.resolved[$id].arms=$list.Split(' ')
        $k.n=$k.sq.Length
        if ($nv){$k.nv=$nv}
        return $k
    }
    function New-Crew($id,$base,$tip,$price) {
        $old=$db.KIND[$base]
        $k=Add-ModernKind $id $base $old.label ($old.cd ?? $old.label) $tip $price
    }
    $k=New-Section ua_rif za_rif '机械化步兵班' '机步班' '两组 M4、M203 和 M249，另配轻型火箭筒。' 480 'm249 m249 m4gl m4gl m4car m4car m4car m4car m4car' 2
    $k=New-Section ua_ran za_ran '游骑兵突击班' '游骑兵' '战术盔、插板背心与消声 M4A1。M240B、M249 提供持续火力。' 650 'm4sd m240b m249 m249 m4sd m4sd m4sd m4sd m4sg m4sg' 2
    $k.model=$db.resolved.ua_ran.model='ua_ran'
    $k=New-Section ua_mar za_rif '海军陆战队步兵班' '海军陆战队' '班长带三个四人火力组，配 M16A4、三挺 M249 和三具 M203。' 635 'm16a4 m249 m16a4 m16a4 m249 m16a4 m16a4 m249 m16a4 m16a4 m16gl m16gl m16gl' 2
    $k.rg=3
    $k.mor=103
    $k.model=$db.resolved.ua_mar.model='ua_mar'
    $k=New-Section ua_jav za_drg 'FGM-148“标枪”反坦克组' '标枪反坦克' '热像瞄准，发射后自行跟踪。攻顶弹道需要上方净空。' 660 'fgm148 m4car m4car' 3
    $k.range=2000
    $k=New-Section ua_snp za_snp 'M24 狙击组' '狙击组' '狙击手配一名持 M4 的观察手。' 265 'm24 m4car' 2
    $k=New-Section ua_stn za_stn '“毒刺”防空组' '毒刺' '便携式红外防空导弹，主要对付低空目标。' 430 'stn m4car m4car' 2
    New-Crew ua_m2 za_m2 '三脚架重机枪，可压制步兵和轻型车辆。' 460
    New-Crew ua_mk19 za_mk19 '弹链供弹，连续发射 40 毫米榴弹。' 560
    New-Crew ua_81 za_81 '高弹道适合越过低矮障碍。' 460
    New-Crew ua_tow za_tow '架设式线导反坦克武器，飞行中需要射手持续瞄准。' 620
    New-Crew ua_155 za_155 '牵引式榴弹炮，转移较慢，适合支援攻坚。' 980
    $k=New-Section ua_hq za_hq '战斗群指挥组' '指挥组' '负责联络和指挥。' 0 'pst pst m4car m4car m4car m4gl' 2

    $k=New-Section ub_rif zb_rif '装甲步兵班' '装甲步兵' '八人班，两挺 L110 短管轻机枪，配 L85A2。' 440 'l110 l110 l85a2 l85a2 l85a2 l85a2 l85a2 l85a2' 2
    $k=New-Section ub_par zb_par '伞兵突击班' '伞兵' '一挺通用机枪与一挺轻机枪，配轻型反装甲武器。' 620 'l7 l110 l85a2 l85a2 l85a2 l85a2 l85a2 l85a2' 2
    $k=New-Section ub_jav za_drg 'FGM-148“标枪”反坦克组' '标枪反坦克' '红外成像制导，采用攻顶弹道。' 660 'fgm148 l85a2 l85a2' 3
    $k.range=2000
    $k.model=$db.resolved.ub_jav.model='zb_rif'
    $k=New-Section ub_snp zb_snp 'L96 狙击组' '狙击组' '栓动步枪，远距离支援步兵。' 270 'l96 l85a2' 2
    $k=New-Section ub_star zb_blp '“星光”防空组' '星光防空' '高速防空导弹，飞行中需要保持跟踪。' 460 'star l85a2 l85a2' 2
    New-Crew ub_gpm zb_gpm '通用机枪装在三脚架上，提供持续火力。' 440
    New-Crew ub_81 zb_81 '轻便的步兵营曲射支援武器。' 470
    New-Crew ub_118 zb_118 '可牵引的轻型榴弹炮。' 800
    $k=New-Section ub_hq zb_hq '战斗群指挥组' '指挥组' '负责联络和指挥。' 0 'pst pst l85a2 l85a2 l85a2 l85a2' 2

    $k=New-Section ur_rif zr_rif '摩托化步兵班' '摩步班' 'AK-74M 步枪、枪挂榴弹发射器、班用机枪和 RPG-7。' 400 'rpk7 rpg7 akgp ak74m ak74m ak74m ak74m ak74m ak74m'
    $k=New-Section ur_vdv zr_vdv '空降突击班' '空降兵' 'PKM 通用机枪与 RPK-74 配合，携带一具 RPG-7。' 550 'rpk7 pkm rpg7 akgp a74s a74s a74s a74s a74s' 2
    $k=New-Section ur_snp zr_snp 'SVD 精确射手组' '精确射手' '半自动步枪，掩护步兵前进。' 220 'svd ak74m' 2
    $k=New-Section ur_igl zr_igl '“针”防空组' '针式防空' '两名射手配一名观察手，红外制导。' 390 'igl igl ak74m'
    New-Crew ur_nsv zr_nsv '12.7 毫米重机枪，能对付轻型车辆。' 445
    New-Crew ur_ags zr_ags '30 毫米自动榴弹发射器，覆盖野外目标。' 550
    New-Crew ur_82 zr_82 '步兵使用的 82 毫米迫击炮。' 430
    New-Crew ur_kon zr_kon '线导反坦克导弹，射手持续跟踪。' 550
    $k=Add-ModernKind ur_kor zr_kon '9M133“短号”反坦克组' '短号' '采用半自动瞄准线制导，需持续跟踪。选用早期型号。' 670
    $k.msl='kornet'
    $k.nv=2
    $k.range=$db.MSL.kornet.r[1]
    $k.near=$db.MSL.kornet.r[0]
    $k.pen[0]=$db.MSL.kornet.pen
    $k.reload=13
    New-Crew ur_d30 zr_d30 '牵引式 122 毫米榴弹炮，负责远距离支援。' 860
    $k=New-Section ur_hq zr_hq '战斗群指挥组' '指挥组' '负责联络和指挥。' 0 'pst pst ak74m ak74m ak74m akgp' 2

    $k=New-Section uc_rif zc_rif '机械化步兵班' '机步班' '95 式步枪和班用机枪，配一具 69 式火箭筒。' 405 'qbb95 t69r qbz95 qbz95 qbz95 qbz95 qbz95 qbz95 qbz95'
    $k=New-Section uc_rec zc_rec '侦察步兵班' '侦察兵' '配微光瞄具和一名精确射手，适合山地。' 535 'qbb95 qbu88 qbz95 qbz95 qbz95 qbz95 qbz95 qbz95' 2
    $k=New-Section uc_reserve zc_rif '预备役步兵班' '预备役' '保留 81 式步枪和班用机枪的步兵班。' 350 't81l t69r t81 t81 t81 t81 t81 t81 t81 t81 t81'
    $k.acc=0.92
    $k.mor=78
    $k=New-Section uc_rpg zc_rpg '69 式火箭筒组' '火箭筒' '两具火箭筒，近距离对付轻型装甲目标。' 300 't69r t69r t81 t81'
    $k=New-Section uc_snp zc_snp '88 式狙击组' '狙击组' '5.8 毫米半自动狙击步枪，配一名观察手。' 225 'qbu88 qbz95' 2
    $k=New-Section uc_hn5 zc_hn5 '“红缨-5”防空组' '红缨-5' '旧式红外导弹，只能从尾后接敌。' 310 'hn5 hn5 t81'
    New-Crew uc_77 zc_77 '12.7 毫米重机枪，三脚架射击。' 430
    New-Crew uc_82 zc_82 '步兵近距离曲射支援。' 420
    New-Crew uc_h8 zc_h8 '早期红箭-8，采用半自动线导。' 590
    New-Crew uc_122 zc_122 '牵引式榴弹炮，为地面部队提供火力支援。' 840
    New-Crew uc_107 zc_107 '十二管齐射，覆盖范围大，装填时间长。' 510
    $k=New-Section uc_hq zc_hq '战斗群指挥组' '指挥组' '负责联络和指挥。' 0 'pst pst qbz95 qbz95 qbz95 qbz95' 2
    $tables.weapons.arm.pst.by.ur='p9mk'
    $tables.weapons.arm.pst.by.uc='p762'
}

# 2020 年代采用按任务选择的班组。m0 的同型支援武器直接继承原弹药表。
function Add-ModernGround20 {
    $tables.kinds.rules+=,@('gen=Modern20 cls=inf,gen,art','arm=plate00 mel=bayo')
    $tables.kinds.rules+=,@('gen=Modern20 cls=veh','arm=cvc mel=butt')
    $tables.kinds.rules+=,@('gen=Modern20 cls=air','arm=cvc mel=-')
    $tables.kinds.rules+=,@('id~^y[cr]_reserve$','arm=pasgt')
    $tables.weapons.arm.pst.by.yr='p9mk'
    $tables.weapons.arm.pst.by.yc='p762'

    function Add-Rifle20($key,$from,$name,$ammo,$mesh=$key) {
        $w=Copy-ModernValue $db.ARM[$from]
        $w.n=$name
        $w.key=$key
        $db.ARM[$key]=$w
        $arms.ALIAS[$key]="m0_$mesh"
        $p=Copy-ModernValue $tables.weapons.arm[$from]
        if($ammo){$p.a=$ammo}
        $tables.weapons.arm[$key]=$p
        return $w
    }
    $a=Copy-ModernValue $tables.ammo.rows.m855car
    $a.n='5.56 毫米 M855A1'
    $a.v=900
    $tables.ammo.rows.m855a1=$a
    $a=Copy-ModernValue $tables.ammo.rows.m80
    $a.n='6.8 毫米普通弹'
    $a.m=0.0087
    $a.d=$a.dc=7.04
    $a.v=900
    $tables.ammo.rows.gp68=$a
    $w=Add-Rifle20 m4a1 m4car 'M4A1 卡宾枪' m855a1 m4car
    $w.L=170
    $w=Add-Rifle20 m4a1sd m4sd 'M4A1 消声卡宾枪' m855a1 m4sd
    $w.L=180
    $w=Add-Rifle20 m27 m4a1sd 'M27 步兵自动步枪（消声）' m855a1
    $w.r=480
    $w.c=1.05
    $w=Add-Rifle20 m7 m4a1sd 'M7 6.8 毫米步枪（消声）' gp68
    $w.r=540
    $w.L=210
    $w.mag=7
    $w.c=1.34
    $db.BURST.m250sd=$db.BURST.saw
    $w=Add-Rifle20 m250 m249 'M250 6.8 毫米机枪（消声）' gp68
    $w.r=620
    $w.L=220
    $w.snd='m250sd'
    $tables.weapons.arm.m250.rpm=750
    $tables.weapons.arm.m250.nz=0.55
    $w=Add-Rifle20 m110 svd 'M110 半自动狙击步枪' m118
    $w.r=780
    $w.mag=20
    $w.L=485
    $w=Add-Rifle20 l85a3 l85a2 'L85A3 步枪' m855
    $w.L=195
    $w=Add-Rifle20 l129 svd 'L129A1 精确射手步枪' m80
    $w.r=660
    $w.mag=20
    $w.L=380
    $w=Add-Rifle20 ak12 ak74m 'AK-12 突击步枪' c545
    $w.L=155
    $w=Add-Rifle20 qbz191 qbz95 '191 式自动步枪' dbp87
    $w.L=168
    $w=Add-Rifle20 qbu191 qbu88 '191 式精准步枪' dbp88
    $w.L=370
    $w.r=690
    $w.mag=20

    # 红缨-6 的红外寻的套用同类制导逻辑，旧红缨-5 的尾追限制不沿用。
    $m=Copy-ModernValue $db.MSL.igl
    $m.n='红缨-6'
    $db.MSL.hn6=$m
    $tables.guns.msl.hn6=@(10.8,72,'sam_s')
    $w=Add-Rifle20 hn6 hn5 '红缨-6 防空导弹'
    $w.aam=$tables.weapons.arm.hn6.msl='hn6'
    $arms.ALIAS.hn6='igl'

    function Add-Section20($id,$base,$title,$cd,$tip,$price,$list,$nv=2,$model='rif') {
        $k=Add-ModernKind $id $base $title $cd $tip $price
        $k.sq=$db.resolved[$id].arms=$list.Split(' ')
        $k.n=$k.sq.Length
        $k.nv=$nv
        $k.model=$db.resolved[$id].model=$id.Substring(0,3)+$model
        return $k
    }
    function Add-Crew20($prefix,$suffix,$nv=1) {
        $old='u'+$prefix[1]+'_'+$suffix
        $id=$prefix+'_'+$suffix
        $base=$db.KIND[$old]
        $k=Add-ModernKind $id $old $base.label $base.cd $base.tip $base.cost
        $k.model=$db.resolved[$id].model=$prefix+'_rif'
        $k.nv=$nv
        if ($k.lob -and !$k.mo -and !$k.rk) {$k.range=2400}
    }
    $k=Add-Section20 ya_rif ua_rif '机械化步兵班' '机步班' '九人编制，M4A1 和 M249 分成两个火力组，另带两具榴弹发射器。' 515 'm4a1 m249 m4a1 m4a1 m249 m4a1 m4a1 m4a1 m4a1'
    $k=Add-Section20 ya_ng ua_rif '空中突击步兵班' '新装步兵' '第 101 空中突击师的换装编组，采用 6.8 毫米 M7 和 M250。' 680 'm7 m250 m7 m7 m250 m7 m7 m7 m7'
    $k.range=620
    $k.shop='空中突击班 · M7'
    $k=Add-Section20 ya_mar ua_mar '海军陆战队步兵班' '海军陆战队' '三个火力组，统一使用带消声器和瞄具的 M27，另配独立榴弹发射器。' 710 'm27 m27 m27 m27 m27 m27 m27 m27 m27 m27 m27 m27 m27' 2 mar
    $k.range=480
    $k=Add-Section20 ya_ran ua_ran '游骑兵突击班' '游骑兵' '消声 M4A1 配夜视装备，班内两挺 M249 和一挺 M240B。' 685 'm4a1sd m240b m249 m249 m4a1sd m4a1sd m4a1sd m4a1sd m4a1sd m4a1sd' 2 ran
    $k=Add-Section20 ya_jav ua_jav 'FGM-148“标枪”反坦克组' '标枪反坦克' '热像瞄准，发射后自主跟踪，攻顶需要上方净空。' 660 'fgm148 m4a1 m4a1' 3
    $k=Add-Section20 ya_snp ua_snp 'M110 狙击组' '狙击组' '半自动狙击步枪，配一名持 M4A1 的观察手。' 300 'm110 m4a1' 3
    $k.range=780
    $k=Add-Section20 ya_stn ua_stn '“毒刺”防空组' '毒刺' '一名红外防空导弹射手配两名警戒步兵。' 440 'stn m4a1 m4a1'
    foreach($s in 'm2','mk19','81','tow','155'){Add-Crew20 ya $s 2}
    $db.KIND.ya_155.label='M777A2 155 毫米榴弹炮'
    $db.KIND.ya_155.shop='M777A2 榴弹炮'
    $db.KIND.ya_155.cd='M777A2'
    $db.KIND.ya_155.tip='轻型牵引榴弹炮，使用常规 155 毫米榴弹。'
    $db.KIND.ya_155.reload=10
    $tables.guns.guns.hm777=Copy-ModernValue $tables.guns.guns.hm198
    $tables.guns.guns.hm777.n='155 毫米榴弹炮 M777A2'
    $tables.guns.art.ya_155='hm777'
    $k=Add-Section20 ya_hq ua_hq '战斗群指挥组' '指挥组' '负责联络与指挥。' 0 'pst pst m4a1 m4a1 m4a1 m4a1'

    $k=Add-Section20 yb_rif ub_rif '装甲步兵班' '装甲步兵' '八人编制，配 L85A3 步枪、L129A1 精确射手步枪和 L7 通用机枪。' 500 'l85a3 l7 l129 l85a3 l85a3 l85a3 l85a3 l85a3'
    $k.range=540
    $k=Add-Section20 yb_par ub_par '伞兵突击班' '伞兵' 'L85A3、两挺通用机枪和轻型反装甲武器。' 650 'l85a3 l7 l7 l85a3 l85a3 l85a3 l85a3 l85a3'
    $k.range=540
    $k=Add-Section20 yb_jav ub_jav 'FGM-148“标枪”反坦克组' '标枪反坦克' '热像瞄准，发射后独立跟踪。' 660 'fgm148 l85a3 l85a3' 3
    $k=Add-Section20 yb_snp ub_snp 'L129A1 精确射手组' '精确射手' '7.62 毫米半自动步枪，支援步兵班。' 255 'l129 l85a3'
    $k.range=660
    $k=Add-Section20 yb_star ub_star '“星光”防空组' '星光防空' '高速防空导弹，射手需保持跟踪。' 470 'star l85a3 l85a3'
    foreach($s in 'gpm','81','118'){Add-Crew20 yb $s 2}
    $k=Add-Section20 yb_hq ub_hq '战斗群指挥组' '指挥组' '负责联络与指挥。' 0 'pst pst l85a3 l85a3 l85a3 l85a3'

    $k=Add-Section20 yr_rif ur_rif '摩托化步兵班' '摩步班' 'AK-12 与 AK-74M 混装，另配 PKM 机枪和 RPG-7。' 445 'ak12 pkm rpg7 ak74m ak12 ak12 ak74m ak74m akgp' 1
    $k.range=520
    $k=Add-Section20 yr_vdv ur_vdv '空降突击班' '空降兵' 'AK-12、PKM、RPK-74 和 RPG-7，班内保留枪挂榴弹发射器。' 570 'ak12 pkm rpk7 rpg7 ak12 ak12 ak12 ak12 akgp'
    $k=Add-Section20 yr_reserve ur_rif '动员步兵班' '动员兵' '保留 AK-74M 与 RPK-74，夜视装备较少。' 375 'ak74m rpk7 rpg7 ak74m ak74m ak74m ak74m ak74m akgp' 0
    $k=Add-Section20 yr_snp ur_snp 'SVD 精确射手组' '精确射手' '半自动精确射手步枪，一名观察手携 AK-74M。' 235 'svd ak74m'
    $k=Add-Section20 yr_igl ur_igl '“针”防空组' '针式防空' '两名射手与一名警戒步兵，红外制导。' 395 'igl igl ak74m' 1
    foreach($s in 'nsv','ags','82','d30'){Add-Crew20 yr $s}
    Add-Crew20 yr kor 2
    $k=Add-Section20 yr_hq ur_hq '战斗群指挥组' '指挥组' '负责联络与指挥。' 0 'pst pst ak74m ak74m ak74m akgp'

    $k=Add-Section20 yc_rif uc_rif '合成旅步兵班' '步兵班' '191 式步枪、95 式班用机枪与一具火箭筒。' 450 'qbz191 qbb95 t69r qbz191 qbz191 qbz191 qbz191 qbz191 qbz191' 1
    $k=Add-Section20 yc_rec uc_rec '侦察步兵班' '侦察兵' '配 191 式精准步枪、自动步枪及夜视装备。' 555 'qbz191 qbb95 qbu191 qbz191 qbz191 qbz191 qbz191 qbz191'
    $k=Add-Section20 yc_reserve uc_rif '后备步兵班' '后备班' '95 式步枪和班用机枪，保留 69 式火箭筒。' 390 'qbz95 qbb95 t69r qbz95 qbz95 qbz95 qbz95 qbz95 qbz95' 0
    $k=Add-Section20 yc_rpg uc_rpg '69 式火箭筒组' '火箭筒' '两具火箭筒，适合对付轻型车辆。' 300 't69r t69r qbz95 qbz95' 1
    $k=Add-Section20 yc_snp uc_snp '191 式精准射手组' '精准射手' '一名半自动步枪射手，一名观察手。' 250 'qbu191 qbz191'
    $k.range=690
    $k=Add-Section20 yc_hn6 uc_hn5 '“红缨-6”防空组' '红缨-6' '两名红外防空导弹射手与一名警戒步兵。' 390 'hn6 hn6 qbz191' 1
    foreach($s in '77','82','122','107'){Add-Crew20 yc $s}
    Add-Crew20 yc h8 2
    $db.KIND.yc_h8.tip='线导反坦克导弹，射手需保持跟踪。'
    $k=Add-Section20 yc_hq uc_hq '战斗群指挥组' '指挥组' '负责联络与指挥。' 0 'pst pst qbz191 qbz191 qbz191 qbz191'

    # 乌克兰和伊朗均以苏式支援武器为起点，外援和仿制型分开配表。
    $tables.weapons.arm.pst.by.yk='p9mk'
    $tables.weapons.arm.pst.by.yp='p9mk'
    $tables.kinds.rules+=,@('id~^yp_(reserve|rif|81|107|d30|gpm)$','arm=pasgt')
    function Add-Detachment20($id,$old,$title,$short,$tip,$price,$nv=1) {
        $g=Add-ModernKind $id $old $title $short $tip $price
        $g.model=$db.resolved[$id].model=$id.Substring(0,3)+'rif'
        $g.shop=$short
        $g.nv=$nv
        return $g
    }
    $k=Add-Section20 yk_rif ur_rif '机械化步兵班' '机步班' '配 AK-74、PKM 通用机枪、RPG-7 与一具枪挂榴弹发射器。' 450 'ak74 pkm rpg7 ak74 ak74 ak74 ak74 ak74 a74g'
    $k.range=520
    $k=Add-Section20 yk_par ur_vdv '空中突击班' '空中突击班' '配外援 M4、M249 和 M240B，保留一具 RPG-7。' 610 'm4a1 m249 m240b rpg7 m4a1 m4a1 m4a1 m4a1 m4a1'
    $k.rg=0
    $k=Add-Section20 yk_reserve ur_rif '国土防卫步兵班' '国土防卫班' '九人编制，配 AKM、RPK 和 RPG-7。' 365 'akm rpk rpg7 akm akm akm akm akm akm' 1
    $k.rg=0
    $k=Add-Section20 yk_snp ur_snp 'SVD 精确射手组' '精确射手' '配一名持 AK-74 的观察手。' 235 'svd ak74'
    $k=Add-Section20 yk_jav ua_jav 'FGM-148“标枪”反坦克组' '标枪反坦克' '外援反坦克导弹，热像瞄准，攻顶需要上方净空。' 660 'fgm148 ak74 ak74' 3
    $k.shop='FGM-148 标枪'
    $k=Add-Section20 yk_stn ua_stn '“毒刺”防空组' '毒刺' '红外制导，配两名持 AK-74 的警戒步兵。' 440 'stn ak74 ak74'
    $k=Add-Detachment20 yk_nsv yr_nsv 'NSV 12.7 毫米重机枪' 'NSV 重机枪' '三脚架架设，能够压制轻型车辆。' 445
    $k=Add-Detachment20 yk_ags yr_ags 'AGS-17 自动榴弹发射器' 'AGS-17 榴弹机枪' '连续发射 30 毫米榴弹。' 550
    $k=Add-Detachment20 yk_82 yr_82 '2B14 82 毫米迫击炮' '2B14 迫击炮' '越过掩体，为步兵提供曲射支援。' 430
    $k=Add-Detachment20 yk_d30 yr_d30 'D-30 122 毫米榴弹炮' 'D-30 榴弹炮' '苏式牵引火炮，发射 122 毫米榴弹。' 860
    $k=Add-Detachment20 yk_155 ya_155 'M777 155 毫米榴弹炮' 'M777 榴弹炮' '外援轻型牵引榴弹炮，使用常规 155 毫米榴弹。' 980 2
    $k=Add-Section20 yk_hq ur_hq '战斗群指挥组' '指挥组' '负责联络与指挥。' 0 'pst pst ak74 ak74 ak74 ak74'

    $w=Add-Rifle20 g3a6 slr 'G3A6 自动步枪' m80
    $w.c=1.8
    $w=Add-Rifle20 kl762 t56 'KL-7.62 自动步枪' $null
    $arms.ALIAS.kl762='t56'
    $m=Copy-ModernValue $db.MSL.igl
    $m.n='米萨格-2'
    $db.MSL.misagh2=$m
    $tables.guns.msl.misagh2=Copy-ModernValue $tables.guns.msl.igl
    $w=Add-Rifle20 misagh2 igl '米萨格-2 防空导弹' $null
    $w.aam=$tables.weapons.arm.misagh2.msl='misagh2'
    $arms.ALIAS.misagh2='igl'
    $m=Copy-ModernValue $db.MSL.tow
    $m.n='图凡反坦克导弹'
    $db.MSL.toophan=$m
    $tables.guns.msl.toophan=Copy-ModernValue $tables.guns.msl.tow
    $k=Add-Section20 yp_rif ur_rif '陆军步兵班' '陆军步兵' '配 7.62 毫米 G3A6、PKM 通用机枪与 RPG-7。' 405 'g3a6 pkm rpg7 g3a6 g3a6 g3a6 g3a6 g3a6 g3a6' 1
    $k.rg=0
    $k.fst=0
    $k=Add-Section20 yp_rec ur_vdv '突击队步兵班' '突击队' '携带 KL-7.62 步枪、两挺 PKM 和一具 RPG-7。' 535 'kl762 pkm pkm rpg7 kl762 kl762 kl762 kl762'
    $k.rg=0
    $k.fst=0
    $k=Add-Section20 yp_reserve ur_rif '后备步兵班' '后备步兵' '配 KL-7.62 步枪和 RPK 机枪，缺少重型反装甲武器。' 325 'kl762 rpk kl762 kl762 kl762 kl762 kl762 kl762 kl762 kl762' 0
    $k.rg=0
    $k.fst=0
    $k=Add-Section20 yp_snp ur_snp 'SVD 精确射手组' '精确射手' '半自动精确射手步枪，配一名观察手。' 225 'svd g3a6' 1
    $k=Add-Section20 yp_sam ur_igl '米萨格-2 防空组' '米萨格-2' '红外制导，配一名持步枪的警戒兵。' 390 'misagh2 misagh2 kl762' 1
    $k=Add-Detachment20 yp_gpm yb_gpm 'MG3 通用机枪（三脚架）' 'MG3 机枪组' '架设式机枪，弹链供弹。' 440
    $k=Add-Detachment20 yp_81 ya_81 '81 毫米迫击炮' '81 迫击炮' '轻型步兵曲射支援。' 450
    $k=Add-Detachment20 yp_tow ya_tow '图凡反坦克导弹组' '图凡反坦克' '早期线导型号，瞄准过程中需持续跟踪。' 515
    $k.msl='toophan'
    $k.pen[0]=$m.pen
    $k.R=$m.R
    $k.kg=$k.ph[0]=$m.kg
    $k=Add-Detachment20 yp_d30 yr_d30 'D-30 122 毫米榴弹炮' 'D-30 榴弹炮' '牵引式火炮，发射常规 122 毫米榴弹。' 860
    $k=Add-Detachment20 yp_107 uc_107 '107 毫米多管火箭炮' '107 火箭炮' '十二管齐射，覆盖范围大，装填时间长。' 510
    $k=Add-Section20 yp_hq ur_hq '战斗群指挥组' '指挥组' '负责联络与指挥。' 0 'pst pst g3a6 g3a6 g3a6 g3a6' 1
}
