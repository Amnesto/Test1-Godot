using V = System.Numerics.Vector3;
using static System.MathF;

sealed partial class Model
{
    // 盔沿随眉骨抬高。侧后裙、盔耳与下颏带分开，头部转动时一起走 4 号骨。
    void Helmet() {
        if(deck) { WatchCap(); return; }
        bool steel=nat is "vf" or "zf" or "zi" or "uq";
        bool high=operatorKit && (role=="ran" || nat is "ya" or "yk" or "yb");
        bool audio=operatorKit && (high || role is "hq" or "crw");
        bool rails=high || nat=="yc";
        bool band=nat is not ("vf" or "zi" or "uq") || guard;
        (float w,float d,float top,float rim,float brow,float flare) = nat switch {
            "vf" => (112,138,1711,1526,1595,6),
            "zi" or "uq" => (110,134,1702,1528,1593,5),
            "zf" => (109,135,1698,1527,1595,3),
            "uf" => (110,135,1706,1517,1594,3),
            "ub" => (114,137,1712,1521,1593,2),
            "ur" or "yr" => (117,139,1708,1517,1593,1),
            "yc" or "uc" => (114,136,1703,1527,1598,3),
            _ when high => (107,132,1698,1553,1600,1),
            _ => (113,135,1702,1523,1591,2)
        };
        int count=lod switch {0=>40,1=>26,2=>16,_=>10};
        var rows= fine ? new float[]{-.02f,0,.038f,.13f,.26f,.42f,.58f,.72f,.83f,.91f,.969f,.995f,1} :
            new float[]{0,.10f,.42f,.72f,.93f,1};
        V Curve(int i,float u,float off=0) {
            float a=i*Tau/count,s=Sin(a),c=Cos(a);
            float front=clamp((c-.12f)*1.75f);
            float side=1-clamp(Abs(c)*1.65f);
            float y=rim+(brow-rim)*front+(high?32:0)*side-14*Max(0,-c);
            float round=Sqrt(1-Pow(Max(0,u),2.55f));
            float brim=(flare+Max(0,c)*6)*clamp(1-u*8);
            float ear=(!high && !steel?7:0)*side*clamp(1-u*1.9f);
            return P(s*((w+ear)*round+brim+off),y+(top-y)*u,46-11*u+c*(d*round+brim+off));
        }
        static float clamp(float v)=>Math.Clamp(v,0,1);
        for(int r=0;r<rows.Length;r++){
            float u=rows[r];
            for(int i=0;i<count;i++){
                V pos=Curve(i,u);
                V n=u>.994f?V.UnitY:V.Normalize(V.Cross(Curve(i+1,u)-Curve(i-1,u),Curve(i,u+.01f)-Curve(i,u-.01f)));
                int p=Point(pos,n,u<=0?edge:shell,4,(byte)(steel?3:16));
                if(r>0 && i>0)m.Quad(p-count-1,p-count,p,p-1);
                if(r>0 && i==count-1)m.Quad(p-count,p-count*2+1,p-count+1,p);
            }
        }
        if(lod==3)return;
        for(int i=0;i<count;i++) {
            int j=(i+1)%count;
            V a=Curve(i,0,1),b=Curve(j,0,1);
            Quad(a,b,b+P(0,5,0),a+P(0,5,0),edge,4,2);
            Quad(b,a,Curve(i,0,-10),Curve(j,0,-10),edge,4,2);
            if(!fine || !band)continue;
            float h=high?1614:1605;
            V Belt(int k,float add) {
                var lo=Curve(k,0);
                return Curve(k,clamp((h+add-lo.Y)/(top-lo.Y)),3);
            }
            Quad(Belt(i,0),Belt(j,0),Belt(j,13),Belt(i,13),edge,4);
        }
        foreach(int s in sides) {
            Line(11,5,edge,4,3,P(s*94,1580,94),P(s*76,1492,112),P(s*51,1443,128),
                P(s*21,1426,136),P(0,1426,136));
            if(!fine)continue;
            Line(9,6,edge,4,3,P(s*97,1561,5),P(s*80,1481,42),P(s*62,1465,118));
            if(steel) {
                Box(110*s,1567,55,6,9,9,metal,4,0);
                if(nat=="zf")Box(s*104,1590,-12,10,13,20,web,4);
                continue;
            }
            if(rails){
                Line(16,8,edge,4,2,P(s*92,1600,127),P(s*109,1609,71),P(s*108,1609,9),P(s*84,1579,-44));
                for(int i=0;i<4;i++)Box(s*111,1610,13+14*i,6,11,6,shell,4);
            }
            if(audio) {
                float ear=high?95:108;
                Box(s*ear,1539,39,30,80,60,black,4,2);
                Box(s*(ear+13),1541,39,17,67,54,web,4);
                Box(s*(ear+22),1545,39,5,38,33,edge,4);
                Line(5,4,black,4,2,P(s*(ear+12),1550,31),P(s*99,1624,50),P(s*89,1641,65));
            }
        }
        if(fine && (operatorKit || role=="ran")){
            float z=46+d-6;
            Box(0,1626,z,41,50,12,edge,4,2);
            Box(0,1623,z+7,27,31,9,black,4,0);
            Box(0,1622,z+12,18,17,3,metal,4,0);
            foreach(int s in sides)Box(s*16,1640,z+7,4,4,2,metal,4,0);
        }
        if(fine && audio){
            Line(4,4,black,4,2,P(110,1519,49),P(76,1477,134),P(30,1476,173));
            Box(25,1476,173,29,12,13,black,4,2);
        }
    }
    void WatchCap() {
        int n=fine?24:12;
        Lathe(n,shell,4,3,(0,1570,45,96,116),(0,1614,45,99,118),(0,1653,43,77,94),(0,1676,36,41,50),(0,1678,36,6,6));
        Lathe(n,edge,4,3,(0,1564,46,96,116),(0,1583,46,98,119));
        for(int i=0;i<n;i++) {
            V Brim(int k,bool outer) {
                float a=(float)k/n*2-1,y=1581-15*a*a,z=161-54*a*a;
                return P(85*a,outer?y-7:y,outer?z+56-49*a*a:z-8);
            }
            Quad(Brim(i,true),Brim(i+1,true),Brim(i+1,false),Brim(i,false),shell,4);
        }
        if(fine)Box(0,1606,164,32,13,4,Tone(web,1.25f),4);
    }
}
