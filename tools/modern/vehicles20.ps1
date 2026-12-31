# 先创建 2000 年代，再从已选用的车组、弹药与底盘派生 2020 年代。
function Add-ModernVehicles20 {
    function Set-Cupola($key,$box) {
        $db.BOX[$key].u[0]=$box
        $db.LAY[$key].U=Copy-ModernValue $db.BOX[$key].u
    }
    function Set-TankRound($key,$gun,$reload) {
        $w=$db.VEH[$key].w[0]
        $w.g=$gun
        $w.c=$reload
        $w.ap=Copy-ModernValue $db.GUN[$gun].ap
    }

    Add-VehicleVariant ya_113 ua_113 strdv '“史崔克”双 V 型底盘步兵输送车' '史崔克 DVH A1' '八轮底盘，动力和悬挂加强。车长操作遥控重机枪，后跳板搭载 9 名步兵。' 590 m1126 @{
        wt=21.2;v=16.9;turn=0.65;arm=@(27,22,13);stab=2;fc=0.72
    }
    Add-VehicleVariant ya_m2a3 ua_m2b m2a3 'M2A3“布雷德利”步兵战车' 'M2A3' '保留较早底盘，搭载 7 人。25 毫米机关炮和“陶”2 导弹。' 1060
    Add-VehicleVariant ya_m2b ua_m2b m2a4 'M2A4“布雷德利”步兵战车' 'M2A4' '加强悬挂与动力，侧裙加装防护模块。搭载 7 人，配 25 毫米炮和“陶”2A 导弹。' 1260 m2a3 @{
        wt=34.5;arm=@(54,41,16);ah=@(86,128,16);v=12.7;turn=0.82;fc=0.46
    }
    $db.MSL.tow2a=Copy-ModernValue $db.MSL.tow2
    $db.MSL.tow2a.n='“陶”2A'
    $db.MSL.tow2a.pen=870
    $db.MSL.tow2a.r[1]=2100
    $tables.guns.msl.tow2a=Copy-ModernValue $tables.guns.msl.tow2
    $db.VEH.m2a4.w[2].m='tow2a'; $db.VEH.m2a4.w[2].r=2100
    $db.VEH.m2a4.w[0].r=1300
    Add-VehicleVariant ya_m1v2 ua_m1 m1v2 'M1A2 SEP v2“艾布拉姆斯”主战坦克' 'M1A2 SEP v2' '四人车组，120 毫米滑膛炮、车长独立热像仪和遥控武器站。' 2380 m1sep @{
        wt=64.6;arm=@(655,96,45);ah=@(946,275,50);fc=0.34;v=11.9
    }
    $db.VEH.m1v2.w[0].r=2200
    Add-VehicleVariant ya_m1 ua_m1 m1v3 'M1A2 SEP v3“艾布拉姆斯”主战坦克' 'M1A2 SEP v3' '升级装甲与弹药，配低矮型遥控武器站，炮塔尾舱带泄压板。' 2650 m1sep @{
        wt=66.8;arm=@(698,103,46);ah=@(1010,299,52);fc=0.32;v=11.6;turn=0.71
    }
    Set-TankWeapon m1v3 m256v3 m256sep '120 毫米 M256（新一代脱壳弹）' 5.6 740 1550 5.3
    $db.VEH.m1v3.w[0].r=2350
    Add-VehicleVariant ya_aa ua_aa aveng 'AN/TWQ-1“复仇者”防空车' '复仇者' '八枚待发“毒刺”导弹，轮式底盘，车体防护薄弱。' 820

    Add-VehicleVariant yb_432 ub_432 bulldog 'FV432 Mk 3“斗牛犬”装甲运兵车' '斗牛犬' '改进动力，车身采用附加防护。车顶机枪提供掩护，可搭载 10 人。' 525 f432 @{
        wt=18;arm=@(31,23,13);ah=@(64,78,14);nv=2;v=11.9
    }
    $db.VEH.bulldog.w[0].tur=1
    Add-VehicleVariant yb_war ub_war warup 'FV510“武士”加装甲步兵战车' '武士' '附加装甲和热像瞄具。保留 30 毫米拉登炮，停稳后短点射。搭载 7 人。' 940 war @{
        wt=29;arm=@(47,38,16);ah=@(66,86,17);nv=3;v=11.8;turn=0.75;fc=0.72
    }
    $db.VEH.warup.w[0].r=1350
    Add-VehicleVariant yb_ch2 ub_ch2 ch2tes '“挑战者”2 TES 主战坦克' '挑战者 2 TES' '附加侧甲和尾部格栅增加车重。120 毫米线膛炮，配穿甲弹和碎甲弹。' 2300 ch2 @{
        wt=74;arm=@(625,119,48);ah=@(965,365,71);fc=0.41;v=9.5;vr=5.7;turn=0.58
    }
    $db.VEH.ch2tes.w[0].r=2150
    Add-VehicleVariant yb_aa ub_aa strmr '“风暴”自行防空导弹车' '风暴 HVM' '八枚待发“星光”高速导弹。射手必须保持对目标的跟踪。' 920

    Add-VehicleVariant yr_btr ur_btr b82a 'BTR-82A 轮式装甲输送车' 'BTR-82A' '八轮两栖底盘。稳定式 30 毫米机关炮，侧门搭载 7 人。' 690 b80 @{
        cap=7;wt=15.4;hgt=2.82;arm=@(12,9,7);stab=2;fc=0.96;nv=2
    }
    $v=$db.VEH.b82a
    $v.w[0]=Copy-ModernValue $db.VEH.bmp2.w[0]
    $v.w[0].p=@(0.06,2.43,1.22); $v.w[0].iv=0.18; $v.w[0].r=1080
    $v.w[1].p=@(-0.14,2.43,1.18)
    Set-Cupola b82a @(0,1.99,0.72,0.75,0,0.71,-0.7,0.7)
    $tables.guns.veh.b82a=Copy-ModernValue $tables.guns.veh.bmp2
    Add-VehicleVariant yr_bmp ur_bmp bmp2m 'BMP-2M“岸边”步兵战车' 'BMP-2M' '两侧各挂两枚“短号”反坦克导弹。30 毫米机关炮，炮手有热像瞄具，搭载 7 人。' 1110 bmp2 @{
        wt=16;nv=3;fc=0.74;stab=2
    }
    $v=$db.VEH.bmp2m
    $v.w[0].r=1200
    $v.w[2].p=@(1.06,1.89,-0.32);$v.w[2].m='kornet';$v.w[2].r=2000;$v.w[2].c=8.5
    Set-Cupola bmp2m @(0,1.45,-0.22,1.08,0,0.68,-1,1.02)
    Add-VehicleVariant yr_72 ur_72 t72b3 'T-72B3 主战坦克（2016 年型）' 'T-72B3' '多通道瞄具和附加侧甲，沿用车体内转盘式装弹机，倒车缓慢。' 1710 t72 @{
        wt=46;arm=@(488,85,46);ah=@(705,203,48);fc=0.58;nv=3;v=11;vr=6.5;reverseMax=1.15;turn=0.63
    }
    Set-TankRound t72b3 a46m5 8.1
    $db.VEH.t72b3.w[0].r=1950
    Add-VehicleVariant yr_80 ur_80 t80bvm 'T-80BVM 主战坦克' 'T-80BVM' '燃气轮机，热像瞄具与新一代反应装甲。转向和倒车较快。' 1940 t80 @{
        wt=46;arm=@(524,92,46);ah=@(771,228,49);fc=0.55;nv=3;v=13;vr=7.6;reverseMax=3.05;turn=0.68
    }
    Set-TankWeapon t80bvm a46m4 a46m5 '125 毫米 2A46M-4' 7.9 535 1690 4.85
    $db.VEH.t80bvm.w[0].r=2100
    Add-VehicleVariant yr_90 ur_90 t90m 'T-90M“突破”主战坦克' 'T-90M' '重制炮塔，车长周视镜，125 毫米滑膛炮。自动装弹机仍在车体内。' 2150 t90a @{
        wt=48;arm=@(570,96,47);ah=@(835,248,55);fc=0.46;stab=3;v=11.8;vr=6.9;reverseMax=1.2;turn=0.66
    }
    Set-TankWeapon t90m a46m5s a46m5 '125 毫米 2A46M-5（改进型脱壳弹）' 7.9 568 1690 4.95
    $db.VEH.t90m.w[0].r=2200
    $db.VEH.t90m.w[2].ap=0; $db.VEH.t90m.w[2].sd='pkm'; $db.VEH.t90m.w[2].r=560
    $db.LAY.t90m.bus=@(-1,1,0.16,0.64,-2.05,-1.35)
    Set-Cupola t90m @(0,1.32,0.28,1.57,-0.01,0.76,-2.1,1.63)
    Add-VehicleVariant yr_tun ur_tun tung '2S6“通古斯卡”自行防空车' '通古斯卡' '两门双管 30 毫米机关炮，采用火炮防空模式。' 1000

    # 两款步战车分别用前置发动机的轮式和履带式底盘。
    Add-VehicleVariant yc_08 uc_86 zbl08 '08 式轮式步兵战车' '08 式步战车' '八轮两栖底盘，配 30 毫米机关炮和两枚红箭-73C，后门搭载 7 人。' 875 b80 @{
        rearRamp=1;wt=21;v=16.6;turn=0.59;arm=@(32,18,13);hp=67;nv=3;stab=2;fc=0.84;cap=7;wid=3;hgt=2.89
    }
    $db.MSL.hj73c=Copy-ModernValue $db.MSL.hj73
    $db.MSL.hj73c.n='红箭-73C';$db.MSL.hj73c.g='saclos';$db.MSL.hj73c.sg=0.82
    $db.MSL.hj73c.r=@(250,1700);$db.MSL.hj73c.pen=495
    $tables.guns.msl.hj73c=Copy-ModernValue $tables.guns.msl.hj73
    $v=$db.VEH.zbl08
    $v.w=Copy-ModernValue $db.VEH.bmp2.w
    $v.w[0].p=@(0,2.34,0.82);$v.w[0].r=1200;$v.w[0].iv=0.18
    $v.w[1].p=@(-0.18,2.34,0.79)
    $v.w[2].p=@(1.1,2.43,-0.1);$v.w[2].m='hj73c';$v.w[2].n=2;$v.w[2].r=1700
    $tables.guns.veh.zbl08=Copy-ModernValue $tables.guns.veh.bmp2
    $l=$db.LAY.zbl08
    $l.C=Copy-ModernValue $db.LAY.bmp2.C
    $l.S=Copy-ModernValue $db.LAY.bmp2.S
    $l.S[0].y=1.03; $l.S[0].z=2.37; $l.en='F'
    $l.P.eng=@(-1.17,0.18,0.67,1.76,1.32,2.89)
    $l.P.fuel=@(-1.07,1.07,0.62,0.82,-3.52,-2.87)
    $l.P.ring=@(-0.97,0.97,1.89,2.09,-1.09,0.85)
    Set-Cupola zbl08 @(0,1.99,-0.12,1.04,0,0.73,-1.12,1.03)
    Add-VehicleVariant yc_04 uc_86 zbd04a '04A 式履带步兵战车' '04A 式步战车' '100 毫米低压炮发射榴弹或炮射导弹，另有 30 毫米同轴机关炮。搭载 7 人。' 1140 bmp2 @{
        wt=24;v=12.2;turn=0.69;arm=@(47,28,15);hp=76;nv=3;stab=2;fc=0.73;cap=7;am=0;hgt=2.57
    }
    $db.GUN.zpl100=[ordered]@{n='100 毫米低压炮';cal=100;he=@(15.6,10,0.65);v=250;kg=15.6;R=10;kp=0.65}
    $tables.guns.guns.zpl100=[ordered]@{sm=0.64;he=[ordered]@{m=15.6;v=250;b='he100'}}
    $db.MSL.zbd100=Copy-ModernValue $db.MSL.kon
    $db.MSL.zbd100.n='100 毫米炮射导弹';$db.MSL.zbd100.ca=100;$db.MSL.zbd100.pen=506
    $db.MSL.zbd100.g='las';$db.MSL.zbd100.r=@(130,1920);$db.MSL.zbd100.v=265
    $tables.guns.msl.zbd100=@(16,100,'msl_s')
    $v=$db.VEH.zbd04a
    $v.w=@([ordered]@{k='gun';g='zpl100';p=@(0,1.83,0.72);a=0;h=3.2;r=1600;c=6.5;tur=1;cal=100;he=0.65},$v.w[0],$v.w[1],$v.w[2])
    $v.w[1].p=@(0.23,1.83,0.72);$v.w[1].r=1200;$v.w[1].iv=0.18;$v.w[1].tie=1
    $v.w[2].p=@(-0.2,1.83,0.71)
    $v.w[3].p=@(0,1.83,1.94);$v.w[3].m='zbd100';$v.w[3].r=1920
    Set-Cupola zbd04a @(0,1.45,-0.22,1.15,0,0.79,-1.21,1.03)
    $db.LAY.zbd04a.C.w=@(2,2,2,2)
    $db.LAY.zbd04a.cal=100
    $db.LAY.zbd04a.P.amm=@(-0.79,0.79,0.53,0.83,-0.93,0.27)

    Add-VehicleVariant yc_15 uc_96 ztq15 '15 式轻型坦克' '15 式轻坦' '三人车组，105 毫米线膛炮，轻型底盘提高机动性，装甲较薄。' 1360 ztz96 @{
        wt=33;tr=2.5;v=13.4;vr=8.1;turn=0.79;arm=@(146,48,28);ah=@(270,89,30);nv=3;fc=0.53;stab=3
    }
    Set-TankWeapon ztq15 zpl105 t83 '105 毫米线膛炮（改进型脱壳弹）' 7.1 432 1520 3.85
    $db.KIND.yc_15.Remove('mbt')
    $db.VEH.ztq15.w[0].cal=105;$db.VEH.ztq15.w[0].r=1880
    $db.LAY.ztq15.cal=105
    $db.LAY.ztq15.P.Remove('amm')
    $db.LAY.ztq15.bus=@(-0.96,0.96,0.17,0.62,-1.85,-0.94)
    Set-Cupola ztq15 @(0,1.32,0.28,1.43,-0.01,0.74,-1.94,1.56)
    Add-VehicleVariant yc_96 uc_96 ztz96a '96A 式主战坦克' '96A 式' '加装楔形装甲和热像瞄具，三人车组，保留车体内转盘装弹机。' 1620 ztz96 @{
        wt=43;arm=@(476,85,45);ah=@(676,166,47);nv=3;fc=0.57;v=11;vr=6.6;reverseMax=2.8
    }
    Set-TankWeapon ztz96a zpt96a zpt98 '125 毫米滑膛炮（改进型脱壳弹）' 8.2 504 1710 4.6
    $db.VEH.ztz96a.w[0].r=1990
    Add-VehicleVariant yc_99 uc_99 ztz99a '99A 式主战坦克' '99A 式' '改进动力与车长周视镜，125 毫米滑膛炮，炮塔和车首加强防护。' 2160 ztz99 @{
        wt=55;arm=@(572,97,48);ah=@(818,214,52);nv=3;fc=0.46;stab=3;v=12.9;turn=0.68
    }
    Set-TankWeapon ztz99a zpt99a zpt98 '125 毫米滑膛炮（长杆脱壳弹）' 7.9 568 1720 4.85
    $db.VEH.ztz99a.w[0].r=2200
    Add-VehicleVariant yc_aa uc_aa pgz09 '09 式双管自行高炮' '09 式高炮' '双管 35 毫米机关炮，兼顾低空防御和对地压制。' 1170 pgz95 @{
        wt=34;arm=@(18,14,9);nv=3;v=11.2
        aa=[ordered]@{g='双管 35 毫米机关炮';b=2;r=1475;p=0.48;d=@(16,22);l=500;c=0.54;n=8;sh=1;ca=35}
    }
    $v=$db.VEH.pgz09
    $v.w[0].cn=35;$v.w[0].ap=64;$v.w[0].nb=8;$v.w[0].iv=0.055;$v.w[0].r=1175
    $tables.guns.veh.pgz09=[ordered]@{ac=@('pgz35_ap','pgz35_he')}
    $tables.bursts.rows.he35=[ordered]@{w=0.073;n=127;eff=0.34}
    $tables.ammo.rows.pgz35_ap=[ordered]@{t='acap';n='35 毫米穿甲弹';m=0.55;d=35;f=1.1;v=1175;dc=35;p0=64}
    $tables.ammo.rows.pgz35_he=[ordered]@{t='ache';n='35 毫米榴弹';m=0.55;d=35;v=1175;dc=35;b='he35'}
    # 乌克兰的国产装备和援助车辆分列，年份限制由对应推演处理。
    Add-VehicleVariant yk_btr ur_btr btr4e 'BTR-4E“布策法尔”轮式装甲车' 'BTR-4E' '中置发动机，后门搭载 8 人。遥控炮塔配 30 毫米炮和两枚“屏障”反坦克导弹。' 1000 b80 @{
        wt=21.9;len=7.75;wid=2.93;hgt=3.04;rearRamp=1;hp=67;nv=3;stab=2;fc=0.77
        arm=@(27,17,12);v=16.4;vr=7.1;turn=0.61
    }
    $db.MSL.barrier=Copy-ModernValue $db.MSL.kon
    $m=$db.MSL.barrier
    $m.n='“屏障”反坦克导弹';$m.g='las';$m.sg=0.56;$m.ca=130;$m.pen=705;$m.v=225;$m.r=@(120,1920)
    $tables.guns.msl.barrier=@(16,130,'msl_m')
    $v=$db.VEH.btr4e
    $v.w=Copy-ModernValue $db.VEH.bmp2.w
    $v.w[0].p=@(0,2.54,-0.16);$v.w[0].r=1250;$v.w[0].iv=0.18
    $v.w[1].p=@(-0.19,2.54,-0.19)
    $v.w[2].p=@(0.883,2.61,-1);$v.w[2].m='barrier';$v.w[2].n=2;$v.w[2].r=1920
    $tables.guns.veh.btr4e=Copy-ModernValue $tables.guns.veh.bmp2
    $l=$db.LAY.btr4e
    $l.C.w=@(2,2,2)
    $l.S[0].z=$l.S[1].z=2.74
    $l.S[2].tu=-1;$l.S[2].y=1.07;$l.S[2].z=-0.93;$l.S[2].x=0.26
    $l.P.eng=@(-1,0.32,0.67,1.82,0.13,1.73)
    $l.P.fuel=@(-0.89,0.92,0.62,0.82,-3.37,-2.95)
    $l.P.ring=@(-0.82,0.82,1.89,2.09,-1.8,-0.16)
    Set-Cupola btr4e @(0,1.99,-0.98,0.94,0,0.95,-0.95,0.84)
    Add-VehicleVariant yk_64 ur_72 t64bv17 'T-64BV 主战坦克（2017 年型）' 'T-64BV 2017' '热像瞄具、反应装甲与 125 毫米滑膛炮，车体内自动装弹。' 1530 t72 @{
        wt=42.4;nv=3;fc=0.66;arm=@(412,80,44);ah=@(593,147,45);v=10.7;vr=6.3;reverseMax=1.15
    }
    $db.VEH.t64bv17.w[0].r=1810
    Add-VehicleVariant yk_m2b ur_bmp m2ods 'M2A2 ODS-SA“布雷德利”步兵战车' 'M2A2 ODS-SA' '美援型，车长无独立周视镜。配 25 毫米炮和“陶”2 导弹，搭载 7 人。' 1050 m2b @{
        wt=33;nv=3;fc=0.56;arm=@(49,36,16);ah=@(76,104,16);v=11.4;vr=6.2;am=0
    }
    $db.VEH.m2ods.w[0].r=1210
    Add-VehicleVariant yk_m1 ur_72 m1sa 'M1A1 SA“艾布拉姆斯”主战坦克' 'M1A1 SA' '美援型，四人车组，120 毫米滑膛炮，炮塔尾舱带泄压板。' 2090 m1 @{
        wt=61.3;arm=@(585,91,45);ah=@(848,263,50);fc=0.4;v=12;vr=7.3
    }
    $db.VEH.m1sa.w[0].r=2070
    Add-VehicleVariant yk_aa zr_aa z4 'ZSU-23-4“石勒喀”自行高炮' '石勒喀' '雷达火控，四管 23 毫米高炮。也能压制地面步兵。' 765

    # 伊朗保留基础型 M60A1 和 T-72S，不套用后期样车的改进项目。
    Add-VehicleVariant yp_bor ur_bmp boragh 'Boragh 履带式装甲运兵车' 'Boragh' '三人车组，车顶旋转枪架配 12.7 毫米重机枪。可搭载 8 人。' 460 bmp1 @{
        wt=13;v=12.4;vr=6.6;arm=@(24,16,12);hp=57;cap=8
        w=@([ordered]@{k='mg';p=@(0,2.07,0.035);a=0;h=3.2;r=760;c=1.4;nb=4;q=0.21;tur=1;ap=21;sd='m50'})
    }
    $tables.guns.veh.boragh=[ordered]@{hmg='b32'}
    Set-Cupola boragh @(0,1.45,-0.15,0.537,0,0.728,-0.51,0.51)
    $l=$db.LAY.boragh
    $l.cal=0;$l.P.Remove('amm');$l.C.w=@(2);$l.S[2].y=0.07
    Add-VehicleVariant yp_bmp ur_bmp bmp2ir 'BMP-2 步兵战车' 'BMP-2' '双人炮塔、30 毫米机关炮和“竞赛”导弹。搭载 7 人。' 780 bmp2 @{}
    Add-VehicleVariant yp_60 ur_72 m60ir 'M60A1 主战坦克' 'M60A1' '四人车组，105 毫米线膛炮，沿用早期火控与传统钢装甲。' 1040 m60 @{}
    Add-VehicleVariant yp_72 ur_72 t72s 'T-72S 主战坦克' 'T-72S' '三人车组，125 毫米滑膛炮和反应装甲。夜间观察靠老式夜视装置。' 1280 t72 @{
        wt=44.5;arm=@(427,82,46);ah=@(594,131,46);reverseMax=1.15
    }
    Add-VehicleVariant yp_aa zr_aa z4ir 'ZSU-23-4“石勒喀”自行高炮' '石勒喀' '四管 23 毫米高炮，采用雷达火控。' 765 z4 @{}

    $db.SPF3+=' m2a4 bulldog warup bmp2m zbd04a m2ods boragh bmp2ir'
    foreach($n in 'ya','yb','yr','yc','yk','yp'){
        foreach($id in $db.NAT[$n].kinds){
            $card=$db.KIND[$id]
            if($card.cls -ne 'veh'){continue}
            $card.cw=20
            $card.shop=$card.cd
            $card.range=($db.VEH[$card.vh].w.r | Measure-Object -Maximum).Maximum
        }
    }
}

# 与 2000 年代共用打包器。零件键名在低精度、正常、损坏状态里一起修改。
function Write-RecentVariants {
    Write-Variant strdv b80 0x434b36 us8
    Write-Variant m1v2 m1sep 0x3b4034
    Write-Variant m1v3 m1sep 0x3b4034
    Write-Variant m2a4 m2a3 0x3b4034
    Write-Variant bulldog f432 0x3c3f32
    Write-Variant warup war 0x3c3f32
    Write-Variant ch2tes ch2 0x3c3f32
    Write-Variant b82a b80 0x444e31
    Write-Variant bmp2m bmp2 0x444e31
    Write-Variant t72b3 t72 0x444e31
    Write-Variant t80bvm t80 0x444e31
    Write-Variant t90m t72 0x444e31
    Write-Variant zbl08 b80 0x475232 cn8
    Write-Variant zbd04a bmp2 0x475232 cn8
    Write-Variant ztq15 ztz96 0x475232 cn8
    Write-Variant ztz96a ztz99 0x475232 cn8
    Write-Variant ztz99a ztz99 0x475232 cn8
    Write-Variant pgz09 pgz95 0x475232 cn8
    Write-Variant btr4e b80 0x4e5a3c ru8
    Write-Variant t64bv17 t72 0x4e5a3c ru8
    Write-Variant m2ods m2b 0x4e5a3c ru8
    Write-Variant m1sa m1 0x4e5a3c ru8
    Write-Variant m60ir m60 0xa68c5c ru8
    Write-Variant t72s t72 0xa68c5c ru8
    Write-Variant z4ir z4 0xa68c5c ru8
    Write-Variant bmp2ir bmp2 0xa68c5c ru8
    Write-Variant boragh bmp1 0xa68c5c ru8
}
function Set-RecentRig($j,$id) {
    function Set-RigPart($before,$after){
        $j.camo[$after]=$j.camo[$before]
        $j.camo.Remove($before)
        foreach($p in $j.parts){if ($p.k -eq $before){$p.k=$after}}
        foreach($r in $j.rig.Values){foreach($a in $r.parts){if($a[0] -eq $before){$a[0]=$after}}}
    }
    function Set-RigGun($i,$part,$pos,$length){
        $t=$j.V2.tur
        $p=@(($pos[0]-$t[0]),($pos[1]-$t[1]),($pos[2]-$t[2]))
        foreach ($r in $j.rig.Values) {
            $gunParts=@($r.parts | Where-Object { $_[0] -match '/gun/|^mg/' })
            $w=$gunParts[$i][1]
            $w[3]=$pos[0]; $w[7]=$pos[1]; $w[11]=$pos[2]
            $r.mz[$i]=@($pos[0],$pos[1],($pos[2]+$length))
        }
        $j.V2.lay[$i]=@($part,$p,1)
        if($i -eq 0){$j.V2.gp=$p}
    }
    function Set-RigTower([double]$x,[double]$y,[double]$z){
        $j.V2.tur=@($x,$y,$z)
        foreach($r in $j.rig.Values) {
            foreach($q in $r.t,$r.parts[1][1]){$q[3]=$x; $q[7]=$y; $q[11]=$z}
        }
    }
    switch($id) {
        {$_ -in 'm1126','strdv'} {
            Set-RigTower -0.42 2.16 0.66
            Set-RigPart 'mg/kp/ru8' 'mg/gun/us8'
            $j.V2.wh=@(foreach($z in 2.24,0.87,-0.78,-2.15){,@(1.11,$z,0.56,0.32)})
            $j.V2.lay=,@('gun',@(0,0.46,0.06),1)
            $j.V2.mg=@(); $j.V2.mgk=@(); $j.V2.gun=@(0.0127,1.13,@{})
            $j.V2.ex=$j.EX=@(-1.07,1.89,1.08)
            foreach($r in $j.rig.Values){
                $r.parts=@($r.parts|Where-Object {$_[0] -notlike 'mg/pkt/*'})
                $r.mz=,$r.mz[0]
                foreach($a in $r.parts){
                    if ($a[0] -notlike '*/whl/*'){continue}
                    $i=[int]$a[0].Split('/')[3]
                    $a[1][3]=[Math]::Sign($a[1][3])*$(if($a[1][7] -lt 0.2){1.73}else{1.11})
                    $a[1][11]=$j.V2.wh[$i][1]+$(if($a[1][7] -lt 0.2){0.35}else{0})
                }
            }
            Set-RigGun 0 gun @(-0.42,2.62,0.72) 1.13
        }
        'b82a' {
            Set-RigPart 'mg/kp/ru8' 'mg/gun/ru8'
            $j.V2.gun=@(0.03,2.21,@{})
            Set-RigGun 0 gun @(0.06,2.43,1.22) 2.21
            Set-RigGun 1 'mg/pkt' @(-0.14,2.43,1.18) 0.62
        }
        'btr4e' {
            Set-RigPart 'mg/kp/ru8' 'mg/gun/ru8'
            Set-RigTower 0 1.99 -0.98
            $j.V2.ex=$j.EX=@(-1.17,1.71,0.51)
            $j.V2.gun=@(0.03,2.21,@{})
            Set-RigGun 0 gun @(0,2.54,-0.16) 2.21
            Set-RigGun 1 'mg/pkt' @(-0.19,2.54,-0.19) 0.62
            $j.V2.lay+=,@('mg/barrier',@(0.883,0.62,-0.02),1)
            foreach($r in $j.rig.Values){$r.mz+=,@(0.883,2.61,-0.31)}
        }
        'boragh' {
            $j.V2.lay=,@('gun',@(0,0.62,0.185),1)
            $j.V2.mg=@();$j.V2.mgk=@();$j.V2.gun=@(0.0127,1.13,@{})
            foreach($r in $j.rig.Values){
                $r.parts=@($r.parts|Where-Object {$_[0] -notlike 'mg/*'})
                $r.mz=,$r.mz[0]
            }
            Set-RigGun 0 gun @(0,2.07,0.035) 1.13
        }
        'zbl08' {
            Set-RigPart 'mg/kp/ru8' 'mg/gun/cn8'
            Set-RigTower 0 1.99 -0.12
            $j.V2.ex=$j.EX=@(-1.14,1.78,1.31)
            $j.V2.gun=@(0.03,2.21,@{})
            Set-RigGun 0 gun @(0,2.34,0.82) 2.21
            Set-RigGun 1 'mg/pkt' @(-0.18,2.34,0.79) 0.62
            $j.V2.lay+=,@('mg/hj73',@(1.1,0.44,0.02),1)
            foreach($r in $j.rig.Values){$r.mz+=,@(1.1,2.43,0.64)}
        }
        'bmp2m' {
            Set-RigPart 'mg/kon/ru8' 'mg/launcher/ru8'
            Set-RigGun 2 'mg/launcher' @(1.06,1.89,-0.32) 0.69
        }
        'zbd04a' {
            Set-RigPart 'mg/kon/ru8' 'mg/coax/cn8'
            foreach($r in $j.rig.Values){$r.parts[-2],$r.parts[-1]=$r.parts[-1],$r.parts[-2]}
            $j.V2.gun=@(0.1,2.68,@{})
            Set-RigGun 0 gun @(0,1.83,0.72) 2.68
            Set-RigGun 1 'mg/coax' @(0.23,1.83,0.72) 2.21
            Set-RigGun 2 'mg/pkt' @(-0.2,1.83,0.71) 0.62
            $j.V2.lay+=,@('mg/zbd100',@(0,0.38,2.16),1)
            foreach($r in $j.rig.Values){$r.mz+=,@(0,1.83,3.4)}
        }
        'pgz09' {
            $j.V2.gun=@(0.035,3.47,@{})
            $j.V2.bz=@(@(1.13,0),@(-1.13,0))
            Set-RigGun 0 gun @(0,2.26,-0.1) 3.47
        }
        'ztq15' {
            $j.V2.gun=@(0.105,4.4,@{})
            Set-RigGun 0 gun @(0,1.62,1.72) 4.4
        }
        default {return $id -in 'm1v2','m1v3','m2a4','bulldog','warup','ch2tes','t72b3','t80bvm','t90m','ztz96a','ztz99a','t64bv17','m2ods','m1sa','m60ir','t72s','z4ir','bmp2ir'}
    }
    return $true
}
