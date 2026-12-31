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
    $k=New-Section ua_ran za_ran '游骑兵突击班' '游骑兵' 'M240B 和两挺班用机枪提供持续火力，携带较多手榴弹。' 650 'm240b m249 m249 m4gl m4gl m4car m4car m4car m4car m4car' 2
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
