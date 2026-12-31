# 在主脚本的内存副本中创建新条目。未改型的车辆继续引用旧数据。
function Add-VehicleVariant($id,$template,$key,$name,$card,$info,$price,$base,$fields) {
    $unit = Add-ModernKind $id $template $name $card $info $price
    if ($null -eq $base) { return }
    if ($db.VEH.Contains($key)) { throw "车型重复 $key" }
    $unit.vh = $key
    foreach ($part in 'VEH','BOX','LAY') {
        $db[$part][$key] = Copy-ModernValue $db[$part][$base]
    }
    $tables.guns.veh[$key] = Copy-ModernValue $tables.guns.veh[$base]
    $db.LAY[$key].k = $key
    $v = $db.VEH[$key]
    $v.n = $card
    foreach ($k in $fields.Keys) { $v[$k] = $fields[$k] }
}
function Set-TankWeapon($key,$gun,$base,$name,$reload,$estimate,$velocity,$mass) {
    $g = Copy-ModernValue $db.GUN[$base]
    $p = Copy-ModernValue $tables.guns.guns[$base]
    $g.n = $name
    $g.ap[0] = $estimate
    $g.v = $p.ap.v = $velocity
    $p.ap.m = $mass
    $db.GUN[$gun] = $g
    $tables.guns.guns[$gun] = $p
    $w = $db.VEH[$key].w[0]
    $w.g = $gun
    $w.c = $reload
    $w.ap = Copy-ModernValue $g.ap
}

function Add-ModernVehicles {
    # 英军星光沿用对空指令制导的持续跟踪判定。三枚飞镖合并为一次命中。
    $db.MSL.hvm = [ordered]@{n='“星光”高速防空导弹';r=@(260,1600);v=900;g='cmd';pk=@(0.65,0.43);d=57;f=0.1;s='blpm'}
    $tables.guns.msl.hvm = @(14,130,'sam_m')
    $db.AAV += @('aveng','strmr')
    $db.SPF3 += ' m2a3 strmr'

    # 选兵卡保留原编号，车辆、武器、舱室和登车点都换成八轮步兵输送车型。
    Add-VehicleVariant ua_113 za_113 m1126 'M1126“史崔克”步兵输送车' 'M1126 史崔克' '两人车组，后跳板搭载 9 名步兵，遥控武器站配 M2 重机枪。' 540 b80 @{
        crew=2;cap=9;am=0;wt=17.5;len=6.95;wid=2.72;hgt=2.9;v=16.5;turn=0.62;rearRamp=1
        arm=@(25,20,13);hp=62;nv=3;stab=1;fc=0.85
        w=@([ordered]@{k='mg';p=@(-0.42,2.62,0.72);a=0;h=3.2;r=760;c=1.4;nb=4;q=0.21;tur=1;ap=21;sd='m50'})
    }
    $tables.guns.veh.m1126 = [ordered]@{hmg='m2ap'}
    $b = $db.BOX.m1126
    $l = $db.LAY.m1126
    $b.h = @(1.34,0.5,2.17,-3.39,3.4)
    $b.u[0] = @(-0.42,2.16,0.66,0.43,0,0.72,-0.45,0.42)
    $l.h=Copy-ModernValue $b.h
    $l.U=Copy-ModernValue $b.u
    $l.S = @($l.S[0],$l.S[1])
    $l.S[0].x=0.66; $l.S[0].z=1.92; $l.S[0].y=1.08
    $l.S[1].x=-0.42; $l.S[1].z=0.66; $l.S[1].y=1.17
    $l.P.eng=@(-1.08,0.19,0.67,1.68,1.23,2.74)
    $l.P.fuel=@(-1.17,1.17,0.56,0.79,-3.18,-2.43)
    $l.P.ring=@(-0.78,-0.06,2.06,2.27,0.3,1.02)
    $l.en='F'; $l.C=[ordered]@{s='dLh@1.92 cRh@.66'; w=@(1); en='F'}
    Add-VehicleVariant ua_m2b za_m2b m2a3 'M2A3“布雷德利”步兵战车' 'M2A3' '独立车长观瞄镜，搭载 7 人。配有 25 毫米炮和“陶”2 导弹。' 1060 m2b @{
        wt=30;arm=@(49,36,16);v=11.8;vr=6.5;turn=0.78;am=0;fc=0.5;stab=3
    }
    Add-VehicleVariant ua_m1 za_m1 m1sep 'M1A2 SEP“艾布拉姆斯”主战坦克' 'M1A2 SEP' '120 毫米滑膛炮，车长独立热像仪和炮塔尾舱泄压板。' 2240 m1 @{
        wt=63.1;arm=@(640,92,45);ah=@(920,270,50);fc=0.36;v=12.1;turn=0.74
    }
    Set-TankWeapon m1sep m256sep m256 '120 毫米 M256（改进型脱壳弹）' 5.6 660 1580 4.9
    Add-VehicleVariant ua_aa za_aa aveng 'AN/TWQ-1“复仇者”防空车' '复仇者' '轮式车，八枚待发“毒刺”。车体很轻，只有一挺机枪可供自卫。' 820 s222 @{
        cw=1;crew=2;wt=4.5;wid=2.16;hgt=2.60;arm=@(4,3,3);v=16;turn=0.76;nv=3
        aa=[ordered]@{g='“毒刺”防空导弹';b=8;r=1500;msl='stn';m=8;c=4.5}
        w=@([ordered]@{k='mg';p=@(-0.64,1.82,-0.14);a=0;h=3.2;r=760;c=1.5;nb=3;q=0.21;tur=1;ap=21;sd='m50'})
    }
    $tables.guns.veh.aveng = [ordered]@{hmg='m2ap'}
    $db.KIND.ua_aa.range = 760
    $b = $db.BOX.aveng
    $l = $db.LAY.aveng
    $b.u[0] = @(0,1.5,-0.72,1.04,0,1.12,-0.9,0.9)
    $l.U = Copy-ModernValue $b.u
    $l.S = @($l.S[0],$l.S[2])
    $l.S[0].x=0.43; $l.S[0].z=0.68; $l.S[0].y=0.82
    $l.S[1].x=0; $l.S[1].z=0; $l.S[1].y=0.08
    $l.P.eng=@(-0.45,0.45,0.54,1.03,1.22,2.13)
    $l.P.ring=@(-0.54,0.54,1.39,1.6,-1.26,-0.18)
    $l.en='F'; $l.cm=-1; $l.op=0
    $l.C=[ordered]@{s='dLh@.68 gC'; w=@(1); en='F'}

    Add-VehicleVariant ub_432 zb_432 f432 'FV432 装甲运兵车' 'FV432' '搭载 10 人，车顶配有一挺通用机枪。' 410
    Add-VehicleVariant ub_war zb_war war 'FV510“武士”步兵战车' '武士' '搭载 7 人。30 毫米机关炮采用短点射，停车射击更稳。' 820
    Add-VehicleVariant ub_scm zb_scm scm 'FV107“弯刀”侦察车' '弯刀' '轻型履带式侦察车，配有 30 毫米炮。' 630
    Add-VehicleVariant ub_ch2 zb_ch1 ch2 '“挑战者”2 主战坦克' '挑战者 2' '四人车组，120 毫米线膛炮，配脱壳穿甲弹和碎甲弹。' 2120 ch1 @{
        wt=62.5;arm=@(610,96,45);ah=@(920,265,50);fc=0.43;stab=3;turn=0.64
    }
    Set-TankWeapon ch2 l30a1 l11b '120 毫米 L30A1' 6.8 580 1560 4.65
    Add-VehicleVariant ub_aa zb_aa strmr '“风暴”自行防空导弹车' '风暴 HVM' '八枚待发“星光”高速导弹，射手需持续跟踪空中目标。' 920 rap @{
        wt=13.5;v=12.5;nv=3;aa=[ordered]@{g='“星光”高速防空导弹';b=8;r=1600;msl='hvm';m=8;c=5}
    }

    Add-VehicleVariant ur_btr zr_btr b80 'BTR-80 装甲运兵车' 'BTR-80' '八轮运兵车，可搭载 8 人，配有 14.5 毫米机枪。' 450
    Add-VehicleVariant ur_bmp zr_bmp bmp2 'BMP-2 步兵战车' 'BMP-2' '搭载 7 人，30 毫米机关炮和“竞赛”导弹。' 780
    Add-VehicleVariant ur_72 zr_72 t72 'T-72B 主战坦克' 'T-72B' '沿用旧式夜视仪和自动装弹机，车体内储弹。' 1250
    Add-VehicleVariant ur_80 zr_80 t80 'T-80BV 主战坦克' 'T-80BV' '燃气轮机和反应装甲，夜视设备沿用原有型号。' 1450
    Add-VehicleVariant ur_90 zr_72 t90a 'T-90A 主战坦克' 'T-90A' '焊接炮塔，125 毫米滑膛炮，采用配备炮手热像仪的批次。' 1800 t72 @{
        wt=46.5;arm=@(515,86,46);ah=@(735,155,46);fc=0.56;stab=2;nv=3;v=11.2;turn=0.64
    }
    Set-TankWeapon t90a a46m5 a46 '125 毫米 2A46M-5' 8.1 460 1700 4.55
    Add-VehicleVariant ur_tun zr_tun tung '2S6“通古斯卡”防空车' '通古斯卡' '两门双管 30 毫米机关炮。游戏采用火炮防空模式。' 1000

    Add-VehicleVariant uc_531 zc_531 w531 '63C 式装甲运兵车' '63C 运兵车' '旧式履带输送车，搭载 12 人，配有 12.7 毫米机枪。' 420
    Add-VehicleVariant uc_86 zc_86 w86 '86 式步兵战车' '86 式步战车' '搭载 8 人，73 毫米低压炮和红箭-73 导弹。' 580
    Add-VehicleVariant uc_96 zc_79 ztz96 '96 式主战坦克' '96 式' '早期型，三人车组，125 毫米滑膛炮和自动装弹机。' 1390 t72 @{
        wt=41;arm=@(425,80,44);ah=@(575,125,44);fc=0.68;nv=2;v=10.8
    }
    Add-VehicleVariant uc_99 zc_79 ztz99 '99 式主战坦克' '99 式' '早期型，加装楔形装甲，炮手配热像仪。与 96 式共用一档弹药。' 1720 t72 @{
        wt=51;arm=@(505,86,46);ah=@(715,155,46);fc=0.57;nv=3;v=11.6;turn=0.64
    }
    Set-TankWeapon ztz96 zpt98 a46 '125 毫米 ZPT-98 系列' 8.4 450 1720 4.4
    $db.VEH.ztz99.w[0] = Copy-ModernValue $db.VEH.ztz96.w[0]
    foreach ($k in 'uc_96','uc_99') { $db.KIND[$k].range = 1450 }
    Add-VehicleVariant uc_aa zc_aa pgz95 '95 式自行高炮' '95 式高炮' '四门 25 毫米机关炮，采用火炮防空模式。' 880 tung @{
        wt=22.5;crew=3;v=11.8;arm=@(14,10,8)
        aa=[ordered]@{g='四联 25 毫米机关炮';b=4;r=950;p=0.46;d=@(12,16);l=450;c=0.5;n=10;sh=1;ca=25}
    }
    $u = $db.VEH.pgz95.w[0]
    $u.cn=25; $u.ap=36; $u.nb=10; $u.iv=0.035
    $db.LAY.pgz95.S = $db.LAY.pgz95.S[0..2]
    $db.LAY.pgz95.C.s = 'dL cC gR'
    $tables.guns.veh.pgz95 = [ordered]@{ac=@('pgz25_ap','pgz25_he')}
    $tables.ammo.rows.pgz25_ap = [ordered]@{t='acap';n='25 毫米穿甲弹';m=0.26;d=25;f=1.1;v=900;dc=25;p0=36}
    $tables.ammo.rows.pgz25_he = [ordered]@{t='ache';n='25 毫米榴弹';m=0.25;d=25;v=900;dc=25;b='he25'}
}

# 重烘改型。复用已有行走机构和骨骼，把新增零件分别烘到车身、炮塔和俯仰架。
# 生成后直接读 data/proc，不要求终端用户执行脚本。
function Write-ModernVehiclePacks {
    param([string]$Destination = (Join-Path $PSScriptRoot '../../data/proc'), [switch]$RecentOnly)
    . "$PSScriptRoot/vehicles20.ps1"
    $source = (Resolve-Path (Join-Path $PSScriptRoot '../../data/proc')).Path
    $out = (Resolve-Path $Destination).Path
    if (!('ModernPacks.Detail' -as [type])) {
        $codec = Get-Content -Raw (Join-Path $PSScriptRoot '../../sim/Io/Pak.cs')
        $code = 'using V = System.Numerics.Vector3;' + $codec.Replace('namespace Era.Io;', 'namespace ModernPacks;') + @'

public sealed partial class Detail {
    const int rubber = 0x222426, steel = 0x34383a, glass = 0x365f69, edge = 0x53564b;
    readonly List<float> xyz = [];
    readonly List<ushort> normals = [], uv = [];
    readonly List<byte> colors = [];
    readonly List<int> indices = [];
    readonly int paint;
    readonly bool high;
    Detail(int color, bool highDetail) { paint = color; high = highDetail; }
    static V P(double x, double y, double z) => new V((float)x, (float)y, (float)z);
    static V Rotate(V v,double yaw,double pitch) {
        double a = v.Z * Math.Cos(pitch) - v.Y * Math.Sin(pitch);
        return P(v.X * Math.Cos(yaw) + a * Math.Sin(yaw),v.Y * Math.Cos(pitch) + v.Z * Math.Sin(pitch),a * Math.Cos(yaw) - v.X * Math.Sin(yaw));
    }
    void Face(V a, V b, V c, V d, int color) {
        V n = V.Cross(b-a,c-a);
        if (n.LengthSquared() < 1e-14f) return;
        n /= Math.Abs(n.X)+Math.Abs(n.Y)+Math.Abs(n.Z);
        if (n.Z < 0) n = P((1-Math.Abs(n.Y))*(n.X<0?-1:1),(1-Math.Abs(n.X))*(n.Y<0?-1:1),0);
        var i = xyz.Count/3;
        if (color<0) color = paint;
        void Point(V p) {
            xyz.AddRange([p.X,p.Y,p.Z]);
            normals.Add((ushort)Math.Round((n.X+1)*511.5)); normals.Add((ushort)Math.Round((n.Y+1)*511.5));
            uv.AddRange([0,0,0xbc00,0,0,0,0,0]);
            colors.AddRange([(byte)(color>>16),(byte)(color>>8),(byte)color,(byte)(color==steel?1:0)]);
        }
        Point(a); Point(b); Point(c);
        indices.AddRange([i,i+1,i+2]);
        if(c!=d){ Point(d); indices.AddRange([i,i+2,i+3]); }
    }
    void Box(double x,double y,double z,double w,double h,double d,int col=-1,double yaw=0,double pitch=0,double taper=1) {
        V C(int i,int j,int k) {
            double scale = j<0 ? 1 : taper;
            return P(x,y,z)+Rotate(P(i*w*.5*scale,j*h*.5,k*d*.5*scale),yaw,pitch);
        }
        var a=C(-1,-1,-1); var b=C(1,-1,-1); var c=C(1,-1,1); var e=C(-1,-1,1);
        var f=C(-1,1,-1); var g=C(1,1,-1); var m=C(1,1,1); var l=C(-1,1,1);
        Face(a,b,c,e,col); Face(f,l,m,g,col); Face(a,f,g,b,col);
        Face(e,c,m,l,col); Face(a,e,l,f,col); Face(b,g,m,c,col);
    }
    void Tube(double x,double y,double z,double radius,double length,int color=-1,double tilt=0) {
        int n = high?12:8;
        V C(double a,double r,double d)=>P(x,y,z)+Rotate(P(r*Math.Cos(a),r*Math.Sin(a),d),0,tilt);
        double h=length*.5;
        for(int i=0;i<n;i++){
            double a=Math.PI*2*i/n, b=Math.PI*2*(i+1)/n;
            V g=C(a,radius,-h),f=C(b,radius,-h),k=C(a,radius,h),m=C(b,radius,h);
            Face(g,f,m,k,color);
            Face(k,m,C(0,0,h),C(0,0,h),color); Face(f,g,C(0,0,-h),C(0,0,-h),color);
        }
    }
    void Sensor(double x,double y,double z,double size,bool round=false) {
        Tube(x,y+.06,z,size*.56,.13,steel,Math.PI/2);
        if(round) Tube(x,y+size*.54,z,size*.5,size*.9,-1,Math.PI/2);
        else Box(x,y+size*.54,z,size,size*.95,size,-1,0,0,.85);
        Box(x,y+size*.59,z+size*.45,size*.72,size*.61,.07,rubber);
        Box(x,y+size*.59,z+size*.48,size*.59,size*.43,.07,glass);
        Box(x,y+size*1.01,z,size*1.04,.045,size*1.18);
    }
    void Skirts(int n,double side,double y,double span,double h,double z=0) {
        foreach(int s in new[]{-1,1})for(int j=0;j<n;j++) {
            double zz=z+(j-(n-1)*.5)*span/n;
            Box(s*side,y,zz,.105,h,span/n-.019);
            if(high) {
                foreach(int end in new[]{-1,1}) Box(s*(side+.06),y+h*.32,zz+end*span/n*.39,.022,.054,.071,edge);
                Box(s*(side+.06),y-h*.28,zz,.019,.042,span/n-.085,steel);
            }
        }
    }
    // 新焊接炮塔覆在原有炮塔座、舱盖和机枪上。模块按侧面、正面独立排列。
    void Welded(string id) {
        bool rus=id=="t90a", arrow=id=="ztz99";
        Box(0,.33,-.18,2.95,.61,2.52,-1,0,0,.84);
        Box(0,.38,-1.38,2.52,.57,rus?.54:.87,-1,0,0,.9);
        for(int i=-2;i<=2;i++) {
            Box(i*.48,.42,rus?-1.64:-1.8,.46,.4,.095,edge);
            if(high) Box(i*.48,.46,rus?-1.703:-1.865,.34,.078,.036,steel);
        }
        foreach(int s in new[]{-1,1}){
            Box(1.42*s,.35,-.5,.25,.55,1.5,-1,0,0,.85);
            double a=s*.49;
            Box(.88*s,.32,1.055,1.38,.59,.63,-1,a,0,.86);
            int count=rus?4:3;
            for(int i=0; i<count; i++) {
                double dx = ((i+.5)/count-.5)*1.38;
                double x = s*(1.00+dx*Math.Cos(a)), z=1.365-dx*Math.Sin(.49);
                if(arrow) {
                    Box(x,.47,z+.06,.461,.2,.54,-1,a,-.58);
                    Box(x,.20,z+.06,.461,.2,.54,-1,a,.58);
                } else {
                    Box(x,.425,z,1.36/count,.23,.28,-1,a,-.57);
                    if(high)Box(x,.46,z+.137,.092,.046,.036,edge,a,-.57);
                }
            }
            if(rus){
                Box(.67*s,.4,1.49,.45,.43,.24,steel);
                Tube(.67*s,.4,1.65,.188,.15);
                Tube(.67*s,.4,1.735,.146,.03,0x6d3026);
                Tube(.67*s,.4,1.754,.095,.014,0x381f1c);
            }
            if(high)for(int i=0;i<4;i++)Tube(1.53*s,.62,-.29-i*.14,.061,.32,steel,1.1);
        }
        Sensor(.72,.66,.58,.33); if(arrow)Sensor(-.69,.66,-.72,.39,true);
    }
    void LowTurret(bool arrow) {
        // 共用座圈，另造扁平的顶部、炮盾、后部储物篮和舱盖。
        Tube(0,.06,0,1.27,.12,steel,Math.PI/2);
        Box(0,.351,1.242,.695,.551,.7,-1,0,0,.85);
        Tube(0,.306,1.588,.17,.272,steel);
        Tube(-.224,.337,1.571,.031,.27,steel);
        Box(0,.647,-.011,2.45,.074,2.19);
        foreach(int s in new[]{-1,1}){
            Tube(s*.61,.708,-.168,.344,.083,steel,Math.PI/2);
            Tube(s*.61,.77,-.168,.286,.075,-1,Math.PI/2);
            if(high)for(int i=0;i<6;i++){
                double a=i*Math.PI/3;
                Box(s*.61+.303*Math.Sin(a),.752,-.168+.303*Math.Cos(a),.096,.058,.052,rubber,a);
            }
            for(int i=0;i<4;i++){
                Box(1.419*s,.57,-1.578+i*.367,.223,.387,.311,-1,0,0,.88);
                Box(1.419*s,.77,-1.578+i*.367,.243,.057,.329,edge);
            }
            Box(1.611*s,.476,-.796,.042,.044,2.087,steel);
            for(int i=0;i<8;i++)Box(1.61*s,.447,-1.795+i*.274,.032,.389,.032,steel);
            Tube(s*1.086,.783,-1.369,.085,.201,steel,Math.PI/2);
            Tube(s*1.086,1.685,-1.369,.012,s<0?1.792:1.802,steel,Math.PI/2);
        }
        Box(.49,.897,-.195,.092,.26,.104,steel);
        Box(.49,1.012,-.164,.131,.161,.54,steel);
        Box(.359,1.035,-.17,.169,.204,.249);
        Tube(.49,1.043,.461,.031,.728,steel);
        Tube(.49,1.043,.876,.046,.108,rubber);
        for(int j=0;j<3;j++)Box(0,.36+j*.118,-1.937,2.759,.026,.045,steel);
        for(int j=0;j<13;j++)Box(-1.367+j*.228,.511,-1.932,.026,.466,.032,steel);
        Box(0,.262,-1.84,2.789,.071,.31);
        if(arrow){
            Box(1.033,.77,-.942,.37,.276,.33);
            Box(1.033,.94,-.942,.287,.111,.342,steel);
        }
    }
    void Hummer(string part) {
        if(part=="hull"){
            Box(0,.58,0,1.48,.28,4.18,steel);
            Box(0,.94,0,1.98,.29,4.43);
            Box(0,1.12,-.11,1.90,.63,2.09);
            Box(0,1.397,.48,1.87,.653,1.34,-1,0,0,.86);
            Box(0,1.721,.48,1.90,.08,1.32);
            Box(0,1.105,1.56,1.83,.24,1.23,-1,0,0,.92);
            Box(0,1.178,1.65,1.22,.13,.69);
            Box(0,.93,2.228,1.02,.32,.042,steel);
            for(int i=-4;i<=4;i++)Box(.11*i,.93,2.26,.036,.31,.021);
            Box(0,.64,2.27,2.04,.153,.165,steel);
            Box(0,.70,-2.23,2.04,.17,.18,steel);
            Box(0,1.27,-1.37,1.88,.39,1.66);
            foreach(int s in new[]{-1,1}) {
                Box(.424*s,1.459,1.110,.799,.44,.034,rubber,0,.12);
                Box(.424*s,1.459,1.129,.74,.372,.019,glass,0,.12);
                Box(.88*s,1.457,.545,.051,.425,.838,rubber);
                Box(.91*s,1.457,.545,.02,.374,.757,glass);
                Box(.959*s,1.127,.54,.054,.458,.89);
                Box(.997*s,1.27,.273,.027,.034,.159,steel);
                Tube(s*.753,.94,2.223,.143,.11,steel);
                Tube(s*.753,.94,2.288,.104,.04,0xe6d795);
                Box(s*.793,.94,-2.23,.19,.16,.06,0x963425);
                if(high){
                    Box(s*1.045,1.53,1.01,.254,.042,.05,steel);
                    Box(s*1.153,1.62,1.01,.121,.227,.051,steel);
                    for(int j=0;j<8;j++) Box(s*.58,1.25,1.35+j*.072,.20,.02,.021,steel);
                }
            }
        } else if(part=="tur"){
            Tube(0,.07,0,.57,.129,steel,Math.PI/2);
            Box(0,.569,0,.958,.967,1.23,-1,0,0,.8);
            Box(0,.68,.605,.756,.498,.059,rubber);
            Box(0,.68,.643,.674,.411,.024,glass);
            Box(0,1.071,0,.862,.078,1.17);
            Box(0,.57,-.682,.765,.628,.258,edge);
            Box(0,.607,0,1.69,.164,.387,steel);
        } else if(part=="gun"){
            foreach(int s in new[]{-1,1}){
                Box(.81*s,.28,-.52,.55,.55,1.72);
                for(int a=-1;a<=1;a+=2) for(int b=-1;b<=1;b+=2){
                    Tube(.81*s+a*.124,.28+b*.124,.35,.111,.131,steel);
                    Tube(.81*s+a*.124,.28+b*.124,.418,.09,.025,rubber);
                }
                foreach(int k in new[]{-1,1}) Box(.81*s,.28,-.52+k*.52,.587,.585,.063,steel);
            }
            Box(0,-.03,-.41,.199,.181,.764,steel);
            Tube(0,0,.356,.036,.833,steel);
            Tube(0,0,.799,.054,.105,rubber);
            Sensor(.63,-.399,-.039,.268);
        }
    }

    void Shape(string id,string part) {
        bool hull=part=="hull", tur=part=="tur", gun=part=="gun";
        if(id=="aveng"){ Hummer(part); return; }
        if (id=="strmr"){
            if(tur){
                Tube(0,.332,0,.59,.66,-1,Math.PI/2);
                Box(0,.73,0,.82,.486,1.11,-1,0,0,.86);
                Box(0,.80,0,1.85,.18,.42,steel);
                Sensor(0,.95,0,.39,true);
            }
            if(gun)foreach(int s in new[]{-1,1}){
                foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
                    double x=s*(.846+i*.158),y=.148*j;
                    Tube(x,y,0,.133,1.66);
                    Tube(x,y,.85,.135,.076,steel);
                    Tube(x,y,.895,.103,.032,rubber);
                    Tube(x,y,-.84,.128,.04,steel);
                }
                foreach(int k in new[]{-1,1}) Box(.846*s,0,.55*k,.638,.59,.069,steel);
            }
            return;
        }
        if(id=="pgz95") {
            if(tur){
                Tube(0,.099,0,.99,.2,steel,Math.PI/2);
                Box(0,.541,-.04,1.834,.941,2.51,-1,0,0,.8);
                Box(0,.398,-1.265,1.774,.533,.491);
                Box(0,.62,.1,2.4,.354,.6,steel);
                Box(0,1.15,-.958,.216,.788,.24,steel);
                Box(0,1.62,-1.014,1.573,.63,.18,-1,0,.22);
                Box(0,1.635,-.915,1.431,.559,.052,0x434e49,0,.22);
                Sensor(.28,1.006,.535,.414);
                foreach(int s in new[]{-1,1}) {
                    Tube(.62*s,1,-.57,.219,.129,steel,Math.PI/2);
                    if(high)for(int i=0;i<4;i++)Tube(.785*s,.886,.36-i*.15,.056,.318,steel,1.2);
                }
            }
            if(gun)foreach(int s in new[]{-1,1}){
                Box(s*1.122,0,-.07,.36,.854,1.534);
                Box(s*1.122,0,.65,.387,.752,.15,steel);
                for(int k=-1;k<=1;k+=2){
                    Tube(s*1.122,k*.194,.854,.117,.31);
                    Tube(s*1.122,k*.194,1.482,.051,1.207,steel);
                    Tube(s*1.122,k*.194,2.117,.069,.16,rubber);
                    if(high)for(int i=0;i<4;i++)Tube(s*1.122,k*.194,1.03+i*.054,.078,.026,edge);
                }
            }
            return;
        }
        if(id=="m1sep"){
            if(hull)Skirts(7,1.843,1.007,6.63,.619);
            if(tur){
                Sensor(.696,.861,.705,.407,true);
                Box(-1.135,.575,-2.558,.878,.59,.63);
                Box(-1.135,.886,-2.558,.902,.064,.656,edge);
                for(int i=0;i<5;i++)Box(-1.135,.92,-2.488-.063*i,.719,.024,.035,steel);
                foreach(int s in new[]{-1,1}) {
                    Box(1.52*s,.421,-1.37,.262,.419,1.475);
                    if(high)for(int i=0;i<3;i++)Box(1.659*s,.421,-1.83+i*.45,.049,.445,.077,steel);
                }
            }
        }
        if(id=="m2a3"){
            if(tur)Sensor(-.55,.687,-.48,.407);
            if(hull) {
                Skirts(6,1.621,1.019,5.638,.609);
                Skirts(5,1.619,1.604,4.708,.488,-.335);
            }
        }
        if(id=="ch2"){
            if(hull)Skirts(6,1.809,.976,6.607,.637);
            if(tur){
                Sensor(-.213,.915,1.333,.412);
                Sensor(-.883,.908,.453,.364,true);
                foreach(int s in new[]{-1,1}){
                    Box(1.553*s,.42,-.91,.29,.696,2.563,-1,0,0,.91);
                    Box(.845*s,.418,1.106,1.49,.802,1.012,-1,s*.529,0,.733);
                    if(high)for(int i=0;i<6;i++)Box(1.709*s,.39,-2.1+.414*i,.03,.635,.044,steel);
                }
            }
            if(gun) {
                Tube(0,0,3.202,.133,.356);
                foreach(double z in new[]{1.22,2.24,3.94})Tube(0,0,z,.131,.068,edge);
            }
        }
        if(id is "t90a" or "ztz96" or "ztz99"){
            if(tur){Welded(id);if(id!="t90a")LowTurret(id=="ztz99");}
            if(hull) {
                Skirts(id=="ztz99"?8:6,1.795,.934,5.627,.537);
                if(id!="ztz96")foreach(int s in new[]{-1,1})for(int i=0;i<4;i++)
                    Box(s*(.197+i*.363),1.284,2.46,.347,.116,1.023,-1,0,-.318);
            }
        }
    }
    public static void Bake(RMesh m, string id, string part, bool high, int paint) {
        // 旧底盘的油漆顶点也要用新迷彩底色。只替换涂漆材质，保留橡胶、玻璃与钢件。
        if (paint is 0xa68c5c or 0x4e5a3c) {
            for(int i=0;i<m.Verts;i++){
                int k=i*4, color=(m.B[k]<<16)|(m.B[k+1]<<8)|m.B[k+2];
                if(m.B[k+3]!=0 || color is not (0x363e25 or 0x444e31 or 0x3c3f28 or 0x3b4034)) continue;
                m.B[k]=(byte)(paint>>16);m.B[k+1]=(byte)(paint>>8);m.B[k+2]=(byte)paint;
            }
        }
        if(id=="aveng" && part=="whl") {
            for(int i=0;i<m.Verts;i++) if(m.B[4*i]>98){
                m.B[4*i]=59;m.B[4*i+1]=64;m.B[4*i+2]=52;
            }
        }
        if(part is not ("tur" or "hull" or "gun" or "launcher" or "coax")) return;
        bool replace = (id is "ztz96" or "ztz99" && part=="tur") || id=="aveng" || ((id=="pgz95" || id=="strmr") && part!="hull") || NewPiece(id,part);
        var b = new Detail(paint,high);
        if(!replace){
            for(int i=0;i<m.Verts;i++) {
                m.Pos(i,out float x,out float y,out float z);
                b.xyz.AddRange([x,y,z]);
                if((id.StartsWith("ztz")||id=="pgz95")&&m.B[4*i]==68&&m.B[4*i+1]==78&&m.B[4*i+2]==49){
                    m.B[4*i]=(byte)(paint>>16);m.B[4*i+1]=(byte)(paint>>8);m.B[4*i+2]=(byte)paint;
                }
            }
            if(id is "ztz96" or "ztz99" && part=="hull"){
                for(int i=0;i<m.I.Length;i+=3) {
                    bool drum=true;
                    for(int j=0;j<3;j++) {
                        int p=m.I[i+j]*3;
                        if(b.xyz[p+2]>-3.25f || b.xyz[p+1]<1.03f) drum=false;
                    }
                    if(!drum) b.indices.AddRange([m.I[i],m.I[i+1],m.I[i+2]]);
                }
                b.Box(0,1.263,-3.279,2.339,.176,.48);
                for(int j=0;j<14;j++)b.Box(-1.048+j*.162,1.351,-3.279,.044,.02,.386,steel);
            }else b.indices.AddRange(m.I);
            b.uv.AddRange(m.X);
            b.colors.AddRange(m.B); b.normals.AddRange(m.N);
        }
        b.Shape(id,part);
        b.Recent(id,part);
        if(b.xyz.Count==0 || m.NX!=8 || m.NB!=4) throw new InvalidDataException($"{id}/{part}");
        m.SetPos(b.xyz.ToArray());
        m.I=b.indices.ToArray(); m.N=b.normals.ToArray(); m.B=b.colors.ToArray(); m.X=b.uv.ToArray();
        m.Weld();
    }
}
'@
        Add-Type -TypeDefinition ($code + [Environment]::NewLine + (Get-Content -Raw "$PSScriptRoot/Vehicle20Bake.cs"))
    }
    function Write-Variant($id,$from,$paint,$newNat) {
        $pk=[ModernPacks.Pak]::Read([IO.File]::ReadAllBytes((Join-Path $source "veh_$from.prc")))
        $j=$pk.Json.GetRawText() | ConvertFrom-Json -AsHashtable
        $mesh=[ModernPacks.RMesh]::Split($pk.Get('M'))
        $j.k=$id
        if($newNat) {
            $oldNat = @($j.rig.Keys)[0]
            $j.rig = [ordered]@{$newNat=$j.rig[$oldNat]; "$newNat|b"=$j.rig["$oldNat|b"]}
        }
        if($id -eq 'aveng') {
            $j.V2.tur = @(0,1.5,-0.72)
            $j.V2.gp = @(-0.64,0.32,0.58)
            $j.V2.lay = ,@('gun',$j.V2.gp,1)
            $j.V2.mg = @()
            $j.V2.gun = @(0.0127,0.85,@{})
            $j.V2.ex = $j.EX = @(0.5,0.7,-2.22)
            foreach($r in $j.rig.Values) {
                $r.parts = @($r.parts | Where-Object { $_[0] -notlike 'mg/*' })
                $r.t[11] = -0.72
                $r.parts[1][1][11] = -0.72
                $r.parts[2][1][11] = -0.14
                $r.mz = ,@(-0.64,1.82,0.71)
            }
        }
        if($id -eq 'pgz95') {
            $j.V2.gun = @(0.025,2.2,@{})
            $j.V2.bz = @(@(1.122,0.194),@(-1.122,0.194),@(1.122,-0.194),@(-1.122,-0.194))
        }
        if($id -eq 'strmr') { $j.V2.bz=@(foreach($x in 0.688,1.004,-0.688,-1.004){ ,@($x,0.148); ,@($x,-0.148) }) }
        $current = Set-RecentRig $j $id
        $baked = [Collections.Generic.HashSet[int]]::new()
        foreach($p in $j.parts) {
            $part = $p.k.Split('/')[1]
            if($newNat -eq 'cn8' -and $part -in 'hull','tur','gun') {
                $j.camo[$p.k]=[ordered]@{k=1;a='#4f5a38';b='#776949';c='#303a29';s=0.115}
            }
            if($id -eq 'aveng') {
                $j.camo[$p.k]=[ordered]@{k=1;a='#41473a';b='#4d413b';c='#2e2f30';s=0.09}
            }
            if($id -eq 'strdv' -and $part -in 'hull','tur','gun') {
                $j.camo[$p.k]=[ordered]@{k=1;a='#4c543d';b='#695442';c='#30332e';s=0.115}
            }
            if($id -in 'btr4e','m1sa','m2ods','t64bv17' -and $part -in 'hull','tur','gun') {
                $j.camo[$p.k]=[ordered]@{k=1;a='#566343';b='#7c734c';c='#343e2f';s=0.105}
            }
            if($id -in 't72s','boragh','z4ir','bmp2ir','m60ir' -and $part -in 'hull','tur','gun') {
                $j.camo[$p.k]=[ordered]@{k=1;a='#ae9565';b='#796340';c='#5a5a38';s=0.088}
            }
            if($baked.Add($p.m)) { [ModernPacks.Detail]::Bake($mesh[$p.m],$id,$part,($p.q -eq 0),$paint) }
            if($current){
                $m=$mesh[$p.m]
                $p.tris=$m.Tris
                $p.bb=@($m.Min)+@(foreach($i in 0..2){$m.Min[$i]+$m.Ext[$i]})
            }
        }
        $seg=[ModernPacks.Pak+Seg]::new('M',[ModernPacks.RMesh]::Join($mesh),0,1)
        $json=[Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $j -Depth 50 -Compress))
        [ModernPacks.Pak]::Write((Join-Path $out "veh_$id.prc"),$json,[ModernPacks.Pak+Seg[]]@($seg),8)
    }
    Write-Variant m1126 b80 0x434b36 us8
    if ($RecentOnly) { Write-RecentVariants; return }
    Write-Variant m1sep m1 0x3b4034
    Write-Variant m2a3 m2b 0x3b4034
    Write-Variant aveng s222 0x3b4034 us8
    Write-Variant ch2 ch1 0x3c3f32
    Write-Variant strmr rap 0x3c3f32
    Write-Variant t90a t72 0x444e31
    Write-Variant ztz96 t72 0x475232 cn8
    Write-Variant ztz99 t72 0x475232 cn8
    Write-Variant pgz95 tung 0x475232 cn8
    Write-RecentVariants
}
