// 单独的手持武器网格。站在仓库根目录，从现有模型和新增几何重建三档。无需修改原包。
// Add-Type -Path sim/Io/Pak.cs,sim/Io/MeshCodec.cs,tools/modern/ArmBake.cs
// [ModernArmBake]::Run("$PWD/data/proc")
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Era.Io;
using V = System.Numerics.Vector3;

public static partial class ModernArmBake
{
    // 维持原版枪托抵肩、握把、枪管的骨骼局部坐标。Y 朝前，Z 朝上。
    sealed partial class Model
    {
        readonly List<float> p = new();
        readonly List<ushort> n = new(), x = new();
        readonly List<byte> b = new();
        readonly List<int> t = new();
        readonly int lod, sides;
        const int dark=0x171819, black=0x0c0c0b, steel=0x303238, polymer=0x1e2022,
            glass=0x233c4c, khaki=0x4e5135, green=0x2f3427, olive=0x414630;

        public Model(RMesh m,string key,int level)
        {
            lod=level;
            sides=level==0?16:level==1?10:6;
            if(key is "m82a1" or "m107") { Barrett(key=="m107"); return; }
            if (m.NX!=8 || m.NB!=4) throw new InvalidDataException(key);
            bool ar=key is "m4car" or "m4gl" or "m4sd" or "m4sg", tube=key=="fgm148";
            bool modern=key is "m16a4" or "m16gl" or "m27" or "m7" or "m250" or "m110" or "mk12" or "ak12" or "l85a3" or "l129" or "qbz191" or "qbu191";
            float end=key switch { "m27" => .585f, "m7" => .49f, "m250" => .608f, "m110" => .713f, "mk12" => .656f, "l129" => .596f, "qbz191" => .584f, "qbu191" => .682f, _ => m.Min[1]+m.Ext[1] };
            for (int i=0;i<m.Verts;i++) {
                m.Pos(i,out float u,out float v,out float w);
                int h=i*4;
                int color=(m.B[h]<<16)|(m.B[h+1]<<8)|m.B[h+2];
                byte mat=m.B[h+3];
                if (ar) {
                    // 改短护木和前段，前端消焰器保持原状。机匣上方压平，给导轨让出空间。
                    if(v>.156f) v-=Math.Min(.132f,(v-.156f)*.345f);
                    if(v<.152f && v>-.16f && w>.061f) w=.061f+(w-.061f)*.095f;
                    if(v<-.084f) v+=Math.Min(.028f,(-v-.084f)*.14f);
                    if(mat!=4 && v<-.104f && v>-.204f && w<-.033f) w=-.033f+(w+.033f)*.41f;
                } else if(key=="g3a6") {
                    if(v>.205f)v=.205f+(v-.205f)*.871f;
                    // 原型的提把收回到机匣上，准星、照门另画。
                    if(w>.049f)w=.049f+(w-.049f)*.13f;
                    if(v<-.076f || (v>.161f && v<.513f))color=green;
                    else color=steel;
                } else if(modern) {
                    if(v>.22f) v=.22f+(v-.22f)*(end-.22f)/(m.Min[1]+m.Ext[1]-.22f);
                    if(w>.055f && v<.17f && v>-.20f)w=.055f+(w-.055f)*.075f;
                    if(key=="mk12" && v<-.065f && v>-.225f && w<-.05f) w=-.05f+(w+.05f)*.6f;
                    if(key is "m7" or "m250" or "l85a3" or "m110" or "l129") {
                        if(mat!=4 && mat!=7 && v<end-.145f && w>-.077f)color=mat==1?0x6e6149:0x867254;
                    }
                    if(key is "ak12" or "qbz191" or "qbu191") {
                        if(mat!=4 && mat!=7 && v<end-.11f) color=mat==1?steel:polymer;
                    }
                } else if(tube) {
                    // 肩扛筒沿原来轴线增长。缩回原型号前端支脚，另加制导组件。
                    if(v<-.05f) v*=1.12f;
                    if(v>.32f) v+=Math.Min(.071f,(v-.32f)*.39f);
                    if(v>.30f && w<.06f && mat==1) { u=.13f+(u-.13f)*.12f; w=.095f+(w+.01f)*.09f; }
                    if(v<-.529f) { u=.13f+(u-.13f)*.76f; w=.115f+(w-.115f)*.76f; }
                    if(mat==15 && color==0x272b1b) color=olive;
                } else {
                    if (w>.055f && v<.149f) w=.055f+(w-.055f)*.075f;
                    if (mat==15 || color==0x24291e) color=polymer;
                    // 机枪弹鼓和狙击步枪的短弹匣，缩短原长匣。同时保留腰部握把和脚架。
                    if(key!="qbz95" && mat!=4 && mat!=7 && v<-.06f && v>-.235f && w<-.055f)
                        w=-.055f+(w+.055f)*(key=="qbb95"?.39f:.46f);
                    if(key=="qbu88" && v>.276f) v+=Math.Min(.106f,(v-.276f)*.58f);
                    if(key=="qbz95" && v>.207f) v-=Math.Min(.067f,(v-.207f)*.31f);
                    if(key=="qbb95" && v>.187f) v-=Math.Min(.168f,(v-.187f)*.40f);
                }
                p.Add(u); p.Add(v); p.Add(w); Color(color,mat);
            }
            n.AddRange(m.N); x.AddRange(m.X); t.AddRange(m.I);
            if(ar) {
                Carbine(key is "m4gl" or "m4sg", key is "m4sd" or "m4sg");
                if(key is "m4sd" or "m4sg") Can(.545f,.034f,false);
            }
            else if(key=="g3a6") {
                Round(0,.344f,.048f,.014f,.363f,steel);
                Box(0,.34f,.029f,.048f,.332f,.055f,green,15);
                Round(0,.52f,.068f,.018f,.017f,dark);
                Box(0,.52f,.048f,.018f,.015f,.038f,steel);
                if (lod<2) {
                    Round(-.026f,.43f,.048f,.007f,.029f,polymer,15,true);
                    Round(0,-.047f,.069f,.016f,.025f,steel);
                    for(int i=0;i<4;i++)
                        foreach(int side in new[]{-1,1})Box(side*.024f,.373f+i*.031f,.039f,.002f,.02f,.009f,dark);
                }
            }
            else if(tube) Launcher();
            else if(modern) Rails(key,end);
            else Bullpup(key);
        }

        void Color(int c,byte mat)
        {
            b.Add((byte)(c>>16)); b.Add((byte)(c>>8)); b.Add((byte)c); b.Add(mat);
        }
        int Vert(V v,V norm,int c,byte mat)
        {
            int idx=p.Count/3;
            p.Add(v.X); p.Add(v.Y); p.Add(v.Z);
            var oct=MeshTier.Oct(norm.X,norm.Y,norm.Z,10);
            n.Add(oct.x); n.Add(oct.y);
            x.AddRange([0,0,48128,48128,0,0,0,0]); Color(c,mat);
            return idx;
        }
        void Face(V a,V b,V c,V d,V outer,int col,byte mat)
        {
            var norm=V.Cross(b-a,c-a);
            if(norm.LengthSquared()<1e-18f) return;
            if(V.Dot(norm,outer)<0){(b,d)=(d,b);norm=-norm;}
            norm=V.Normalize(norm);
            int i=Vert(a,norm,col,mat);
            t.Add(i); t.Add(Vert(b,norm,col,mat)); t.Add(Vert(c,norm,col,mat));
            t.Add(i); t.Add(i+2); t.Add(Vert(d,norm,col,mat));
        }
        void Bar(V start,V end,float width,float height,int c,byte mat=1)
        {
            var axis=V.Normalize(end-start);
            var l=V.Normalize(V.Cross(axis,Math.Abs(axis.Z)<.94f?V.UnitZ:V.UnitY))*(width/2);
            var h=V.Normalize(V.Cross(l,axis))*(height/2);
            V[] v=[l+h,l-h,-l-h,-l+h];
            for(int j=0;j<4;j++){
                var e=v[j];var f=v[(j+1)%4];
                Face(start+e,start+f,end+f,end+e,e+f,c,mat);
            }
            Face(start+v[0],start+v[1],start+v[2],start+v[3],-axis,c,mat);
            Face(end+v[0],end+v[1],end+v[2],end+v[3],axis,c,mat);
        }
        void Box(float u,float v,float w,float dx,float dy,float dz,int c,byte mat=1)
            =>Bar(new(u,v-dy/2,w),new(u,v+dy/2,w),dx,dz,c,mat);
        void Round(float u,float v,float w,float radius,float length,int c,byte mat=1,bool across=false)
        {
            V h=across?V.UnitX:V.UnitY, mid=new(u,v,w), left=mid-h*length/2, right=mid+h*length/2;
            V E(int i){float a=i*MathF.Tau/sides;return radius*(MathF.Cos(a)*(across?V.UnitY:V.UnitX)+MathF.Sin(a)*V.UnitZ);}
            void Cap(V a,V b,V center,V normal) {
                if(V.Dot(V.Cross(b-a,center-a),normal)<0)(a,b)=(b,a);
                t.Add(Vert(a,normal,c,mat));t.Add(Vert(b,normal,c,mat));t.Add(Vert(center,normal,c,mat));
            }
            for(int i=0;i<sides;i++){
                V e=E(i), f=E(i+1);
                Face(left+e,left+f,right+f,right+e,e+f,c,mat);
                Cap(left+e,left+f,left,-h); Cap(right+e,right+f,right,h);
            }
        }
        void Sight(float y,float z,float length,float r)
        {
            Round(0,y,z,r*.74f,length,dark);
            Round(0,y+.37f*length,z,r,length*.28f,polymer,15);
            Round(0,y-.41f*length,z,r*.83f,length*.21f,polymer,15);
            if(lod==2)return;
            Round(0,y+.516f*length,z,r*.78f,.0025f,glass,6);
            Round(0,y-.519f*length,z,r*.66f,.003f,black,10);
            Box(0,y,z+r*.78f,r*.95f,r*.9f,r*.81f,steel);
            if(lod==0) {
                Round(0,y-.26f*length,z,r*.88f,.009f,steel);
                Round(0,y+.19f*length,z,r*.89f,.011f,steel);
                Round(r*.8f,y,z,r*.44f,r*.77f,steel,1,true);
            }
        }
        void Carbine(bool grenade, bool suppressed)
        {
            Box(0,.025f,.063f,.025f,.208f,.013f,dark);
            Box(0,.012f,.076f,.026f,.068f,.022f,steel);
            Sight(.01f,.098f,.124f,.022f);
            Box(0,-.213f,-.014f,.052f,.086f,.096f,polymer,15);
            Round(0,-.138f,.016f,.02f,.128f,steel);
            if(suppressed){
                // 托枪手落在护木末端，延长握持段，留出前方消声器。
                Round(0,.365f,.029f,.028f,.101f,polymer,15);
                Box(0,.359f,.059f,.022f,.093f,.011f,dark);
                if(lod<2)for(int i=0;i<5;i++)Round(0,.338f+.015f*i,.029f,.029f,.004f,steel);
            }
            if(lod>1)return;
            Box(0,.251f,.059f,.021f,.174f,.01f,steel);
            Box(.026f,.264f,.038f,.038f,.076f,.033f,0x605643,15);
            Round(.03f,.305f,.039f,.009f,.011f,black,10);
            if(!grenade && !suppressed) Bar(new(0,.245f,.017f),new(0,.233f,-.082f),.026f,.036f,polymer,15);
            if(lod==0)for(int i=0;i<14;i++){
                Box(0,.172f+i*.012f,.066f,.025f,.006f,.005f,dark);
                Box(0,-.078f+i*.014f,.072f,.027f,.007f,.006f,polymer);
            }
        }
        void Can(float end,float z,bool tan)
        {
            int c=tan?0x706042:0x343531;
            // 前端单独一圈深色端盖，枪口由渲染器读取最前端坐标。
            Round(0,end+.046f,z,.021f,.17f,c);
            Round(0,end-.024f,z,.022f,.033f,steel);
            Round(0,end+.131f,z,.019f,.004f,dark);
            Round(0,end+.134f,z,.005f,.003f,black,10);
            if(lod==0)for(int i=0;i<5;i++)Round(0,end+.078f+.01f*i,z,.0216f,.0025f,c);
        }
        void Rails(string key,float end)
        {
            bool longScope=key is "m110" or "mk12" or "qbu191" or "l129" or "m7" or "m250";
            bool brit=key=="l85a3", ak=key=="ak12", gl=key=="m16gl";
            bool tan=key is "m7" or "m250" or "l85a3" or "m110" or "l129";
            int shell=tan?0x7e704e:0x242725;
            float h=key=="m250"?.081f:.059f;
            float y=brit?-.041f:.007f;
            Box(0,.083f,h,.029f,.397f,.015f,shell);
            Box(0,y,h+.016f,.03f,.118f,.026f,dark);
            Sight(y,h+.045f,longScope?.252f:.15f,longScope?.027f:.024f);
            float length=end-(brit?.26f:ak?.37f:.283f);
            float front=length+.133f;
            Box(0,.133f+length/2,.033f,.053f,length,.065f,shell,15);
            Box(0,.133f+length/2,.068f,.027f,length,.01f,steel);
            if(key is "m27" or "m7" or "m250")Can(end,key=="m250"?.04f:.034f,tan);
            if(key is "m7" or "m250"){
                Box(-.024f,y,h+.043f,.033f,.122f,.045f,0x5b4e38);
                Box(0,y,h+.075f,.047f,.105f,.025f,0x8a7e58);
                Round(0,y+.054f,h+.075f,.009f,.005f,glass,6);
            }
            if(key is not ("m16a4" or "m16gl" or "l85a3" or "m110" or "mk12")){
                Box(0,-.229f,-.005f,.047f,.123f,.081f,shell,15);
                Box(0,-.28f,-.018f,.05f,.019f,.117f,dark,15);
            }
            if(lod==2)return;
            if(!gl && !longScope)Bar(new(0,.263f,.006f),new(0,.247f,-.03f),.021f,.027f,polymer,15);
            if(longScope && key is not ("m250" or "m7"))foreach(int sign in new[]{1,-1}) {
                V foot=new(sign*.096f,front+.012f,-.189f);
                Bar(new(sign*.018f,front-.022f,.013f),foot,.009f,.012f,steel);
                Box(foot.X,foot.Y,foot.Z,.027f,.031f,.016f,black,15);
            }
            if(lod==0) {
                for(float v=-.10f;v<front;v+=.012f)Box(0,v,.074f,.027f,.006f,.007f,steel);
                for(float v=.157f;v<front-.014f;v+=.029f)foreach(int sign in new[]{1,-1}){
                    Box(sign*.027f,v,.042f,.003f,.019f,.008f,black,10);
                    Box(sign*.027f,v,.024f,.003f,.019f,.008f,dark,10);
                }
            }
        }
        // 反器材步枪的长机匣、外露重枪管和双室制退器。肩托与握把对齐普通步枪骨架。
        void Barrett(bool newer)
        {
            int body=newer?0x806f4b:0x353838, edge=newer?0x5c523f:0x26292a;
            Box(0,.138f,.035f,.057f,.863f,.077f,body);
            Box(0,-.285f,.011f,.064f,.049f,.125f,black,15);
            Box(0,-.185f,.074f,.056f,.159f,.021f,edge,15);
            Bar(new(0,-.012f,.002f),new(0,-.048f,-.103f),.036f,.049f,polymer,15);
            Box(0,.087f,-.025f,.061f,.151f,.069f,edge);
            Bar(new(0,.115f,-.044f),new(0,.135f,-.177f),.041f,.123f,dark);
            Box(0,.12f,.082f,.031f,newer?.48f:.29f,.015f,steel);
            foreach(float y in new[]{-.021f,.12f})Box(0,y,.107f,.024f,.025f,.038f,dark);
            Sight(.041f,.136f,.344f,.034f);
            Round(0,.777f,.037f,.019f,.5f,steel);
            Round(0,.568f,.037f,.034f,.064f,edge);
            // 最前面的圆孔供枪口火光定位。
            Round(0,1.05f,.037f,.022f,.124f,dark);
            Round(0,1.114f,.037f,.007f,.005f,black,10);
            foreach(int sign in new[]{-1,1}) {
                foreach(float z in new[]{.012f,.062f}) Box(sign*.024f,1.05f,z,.053f,.107f,.007f,steel);
                foreach(float y in new[]{1.048f,1.099f})
                    Bar(new(0,y,.037f),new(sign*.047f,y-.019f,.037f),.01f,.051f,steel);
                var foot=new V(sign*.135f,.57f,-.222f);
                Bar(new(sign*.022f,.490f,.019f),foot,.015f,.017f,steel);
                Box(foot.X,foot.Y,foot.Z,.031f,.045f,.017f,black,15);
                if(lod==2)continue;
                Round(sign*.03f,.49f,.012f,.027f,.035f,dark,1,true);
                Box(sign*.03f,.296f,.064f,.006f,.535f,.011f,edge);
                for(int j=0;j<9;j++) Box(sign*.029f,.224f+j*.035f,.035f,.003f,.022f,.018f,black,10);
                for(int j=0;j<3;j++) Bar(new(sign*.021f,.087f+j*.032f,-.066f),new(sign*.021f,.099f+j*.032f,-.16f),.003f,.006f,steel);
                if(lod==0)for(int j=0;j<7;j++)Round(sign*.03f,.011f+j*.082f,.053f,.004f,.005f,dark,1,true);
            }
            if(lod==2)return;
            Box(0,.024f,-.044f,.014f,.072f,.008f,dark);
            Box(-.03f,.078f,.036f,.004f,.118f,.023f,black,10);
            Round(-.049f,.096f,.037f,.008f,.05f,steel,1,true);
            Round(-.073f,.096f,.037f,.014f,.014f,polymer,15,true);
            if(newer)Bar(new(0,-.188f,.004f),new(0,-.246f,-.085f),.019f,.027f,edge);
            if(lod==0) {
                for(float y=newer?-.102f:-.018f;y<(newer?.35f:.26f);y+=.012f) Box(0,y,.092f,.033f,.006f,.006f,edge);
                for(int i=0;i<8;i++) {
                    float t=MathF.Tau*i/8;
                    Round(.017f*MathF.Cos(t),.777f,.037f+.017f*MathF.Sin(t),.003f,.321f,dark);
                }
            }
        }
        void Bullpup(string key)
        {
            Box(0,-.17f,.013f,.048f,.232f,.081f,polymer,15);
            Box(0,.127f,.031f,.052f,.312f,.056f,polymer,15);
            if(lod<2){
                Box(0,-.171f,.055f,.049f,.212f,.011f,dark,15);
                foreach(int sign in new[]{1,-1}){
                    Box(.025f*sign,-.18f,-.018f,.002f,.126f,.006f,dark,15);
                    Box(.025f*sign,-.211f,.036f,.002f,.026f,.005f,steel);
                }
            }
            if(key=="qbu88") {
                Box(0,-.007f,.064f,.029f,.207f,.013f,steel);
                foreach(float y in new[]{-.069f,.058f})Box(0,y,.09f,.033f,.018f,.048f,dark);
                Sight(-.011f,.115f,.283f,.026f);
                foreach(int sign in new[]{-1,1}){
                    V foot=new(sign*.112f,.38f,-.216f);
                    Bar(new(sign*.014f,.325f,.024f),foot,.01f,.011f,steel);
                    Box(foot.X,foot.Y,foot.Z,.022f,.038f,.018f,black,15);
                }
                Round(0,.344f,.028f,.016f,.138f,steel);
            } else {
                // 95 式提把和护圈，侧面能透过提把看到背景。
                Bar(new(0,-.089f,.045f),new(0,-.063f,.104f),.029f,.032f,polymer,15);
                Bar(new(0,.14f,.049f),new(0,.108f,.105f),.03f,.032f,polymer,15);
                Box(0,.023f,.102f,.032f,.206f,.022f,dark,15);
                Box(0,-.053f,.119f,.02f,.035f,.017f,steel);
                Bar(new(0,.108f,.004f),new(0,.069f,-.095f),.02f,.022f,polymer,15);
                Bar(new(0,.069f,-.095f),new(0,-.014f,-.086f),.02f,.012f,polymer,15);
                if(key=="qbb95") {
                    Round(0,-.146f,-.098f,.081f,.099f,polymer,15,true);
                    if(lod<2) {
                        Round(0,-.146f,-.098f,.069f,.102f,dark,1,true);
                        Round(0,-.146f,-.098f,.039f,.108f,steel,1,true);
                        Round(0,-.146f,-.098f,.014f,.111f,black,1,true);
                    }
                }
            }
            if(lod<2)foreach(int sign in new[]{-1,1}){
                Box(sign*.0245f,-.16f,.034f,.002f,.076f,.017f,steel);
                for(int j=0;j<7;j++) Box(sign*.026f,.14f+j*.019f,.044f,.002f,.011f,.01f,black,10);
                if(lod==0)for(int j=0;j<12;j++) Box(sign*.026f,.13f+j*.012f,.022f,.004f,.004f,.019f,0x282a2c,15);
            }
        }
        void Launcher()
        {
            foreach(float y in new[]{-.514f,.534f}) {
                Round(.13f,y,.115f,.153f,.088f,dark,15);
                if(lod<2)Round(.13f,y,.115f,.156f,.029f,polymer,15);
            }
            // 大型热像观察窗、光学镜筒、目镜与把手的轮廓，保留筒口中心。
            Box(-.016f,.151f,.129f,.158f,.192f,.216f,khaki,15);
            Box(-.028f,.256f,.168f,.146f,.055f,.127f,olive,15);
            Box(-.038f,.287f,.176f,.109f,.014f,.087f,dark);
            Box(-.038f,.296f,.176f,.092f,.008f,.067f,glass,6);
            Round(-.034f,.272f,.067f,.039f,.089f,dark);
            Round(-.034f,.317f,.067f,.032f,.005f,glass,6);
            Box(-.112f,.132f,.071f,.038f,.059f,.136f,polymer,15);
            if(lod==2)return;
            Round(-.025f,.035f,.152f,.052f,.063f,dark,15);
            Round(-.025f,.002f,.152f,.058f,.017f,black,15);
            Box(.124f,-.252f,.208f,.154f,.081f,.024f,0x777452,15);
            for(int i=0;i<9;i++)Box(-.096f,.087f+i*.014f,.181f,.007f,.006f,.057f,green,15);
            if(lod==0)foreach(float y in new[]{-.392f,-.332f,.438f})Round(.13f,y,.115f,.09f,.012f,green,15);
        }

        public RMesh Build()
        {
            var m=new RMesh {NX=8,NB=4,N=n.ToArray(),X=x.ToArray(),B=b.ToArray(),I=t.ToArray()};
            m.SetPos(p.ToArray()); m.Weld();
            return m;
        }
    }
    public static void Run(string dir)
    {
        Bake(dir,"m0",[
            ("l85","qbz95"),("l86","qbb95"),("l85","qbu88"),("m162","m4car"),("m203","m4gl"),("drg","fgm148"),
            ("m162","m4sd"),("m203","m4sg"),("m162","m16a4"),("m203","m16gl"),("m162","m27"),
            ("m162","m7"),("m249","m250"),("m162","m110"),("l85","l85a3"),("m162","l129"),
            ("ak74","ak12"),("m162","qbz191"),("m162","qbu191"),("slr","g3a6"),
            ("m162","mk12"),(null,"m82a1"),(null,"m107")
        ],(m,key,i)=>new Model(m,key,i).Build());
    }

    static void Bake(string dir,string pack,(string,string)[] variants,Func<RMesh,string,int,RMesh> build)
    {
        var parts=new List<object>(); var all=new List<RMesh>(); var entries=new Dictionary<(string key,int level),RMesh>();
        foreach(int i in new[]{4,5,6}) {
            var pak=Pak.Read(File.ReadAllBytes(Path.Combine(dir,$"arm_{i}.prc")));
            var meshes=RMesh.Split(pak.Get("M"));
            foreach(var e in pak.Json.GetProperty("parts").EnumerateArray()){
                string k=e.GetProperty("k").GetString();
                bool near=k.StartsWith("h_",StringComparison.Ordinal);
                int q=e.GetProperty("q").GetInt32();
                entries[(near?k[2..]:k,near?0:q+1)]=meshes[e.GetProperty("m").GetInt32()];
            }
        }
        foreach(var (source,key) in variants) {
            int prev=int.MaxValue;
            for(int i=0;i<3;i++) {
                var m=build(source==null?null:entries[(source,i)],key,i);
                if(m.Tris>=prev || m.Tris<1)throw new InvalidDataException(key);
                prev=m.Tris;
                var bb=new float[6]; for(int a=0;a<3;a++){bb[a]=m.Min[a];bb[a+3]=m.Min[a]+m.Ext[a];}
                parts.Add(new{k=(i==0?"h_":"")+pack+"_"+key,q=i==2?1:0,bb,m=all.Count,tris=m.Tris}); all.Add(m);
                Console.WriteLine($"{key} {i} {m.Tris} {m.Ext[1]:F3} m");
            }
        }
        string path=Path.Combine(dir,"arm_"+pack+".prc");
        Pak.Write(path,JsonSerializer.SerializeToUtf8Bytes(new{parts}),[new Pak.Seg("M",RMesh.Join(all))],7);
        var result=RMesh.Split(Pak.Read(File.ReadAllBytes(path)).Get("M"));
        if(result.Length!=3*variants.Length)throw new InvalidDataException(path);
        foreach(var m in result)foreach(var i in m.I)if(i<0||i>=m.Verts)throw new InvalidDataException(path);
    }
}
