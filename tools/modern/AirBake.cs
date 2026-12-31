// PowerShell 7.5+，在仓库根目录编完现代数据后运行：
// Add-Type -Path sim/Io/Pak.cs,sim/Io/MeshCodec.cs,tools/modern/AirBake.cs
// [ModernAirBake]::Run("$PWD/data/proc","$PWD/data/db/game.json")
using System;
using System.IO;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Io;
using V = System.Numerics.Vector3;

// 保留原部件、断翼、旋翼和动作的本地坐标。歼-10A 使用独立网格。
public static class ModernAirBake
{
    class Shape
    {
        readonly List<float> p = new();
        readonly List<ushort> n = new(), x = new();
        readonly List<byte> b = new();
        readonly List<int> t = new();
        public void Import(RMesh m, string key)
        {
            if (m.NX != 8 || m.NB != 4) throw new InvalidDataException(key);
            for (int i=0;i<m.Verts;i++) {
                m.Pos(i,out float u,out float v,out float w);
                if (key == "har9" && MathF.Abs(u) > 1.15f && w > -3.1f)
                    u += MathF.CopySign(.775f * (MathF.Abs(u)-1.15f) / 2.70f, u);
                p.Add(u); p.Add(v); p.Add(w);
                int k = i*4;
                int color = (m.B[k]<<16) | (m.B[k+1]<<8) | m.B[k+2];
                if (m.B[k+3] == 0) {
                    color = (key,color) switch {
                        ("f16am",0x838a91) => 0x777f87,
                        ("f16am",0x676c6e) => 0x58626b,
                        ("m29u" or "su24u" or "su25u",0xc3c5c0) => 0x828d9d,
                        ("su24u" or "su25u",0x838a91) => 0x768597,
                        ("su24mk",0x838a91) => 0x96846a,
                        ("f4e",0x6d5b48) => 0x877456,
                        ("ah1j",0x3b372e or 0x3e4136) => 0x7e7257,
                        ("ch47c",0x3b372e or 0x43453a) => 0x928264,
                        ("wah1",0x2e312d) => 0x3a402f,
                        ("uh60l",0x2e312d) => 0x373b2e,
                        ("a10c",0x3d4431) => 0x828b94,
                        ("a10c",0x45483a) => 0x6f777c,
                        ("b52h",0x44484e or 0x3a3c3c) => 0x515861,
                        ("tor4" or "har9",0x52585c or 0x52564a) => 0x666f76,
                        ("hc2",0x52585c) => 0x434732,
                        ("f16cas",0x838a91) => 0x79828d,
                        _ => color
                    };
                }
                Paint(color,m.B[k+3]);
            }
            n.AddRange(m.N); x.AddRange(m.X);
            // 替换旧机体上的红星、星条机徽，保留原始的号码和贴花坐标。
            int badge=key switch {
                "mi8u" or "mi24u" or "m29u" or "su24u" or "su25u" or "f16am" => 101,
                "ah1j" or "ch47c" or "f4e" or "su24mk" => 6,
                _ => 0
            };
            if(badge!=0) for(int i=7;i<x.Count;i+=8) {
                int old=(int)BitConverter.UInt16BitsToHalf(x[i]);
                if(old is not (35 or 36 or 39)) continue;
                x[i]=BitConverter.HalfToUInt16Bits((Half)badge);
                if(old!=35) x[i-1]=BitConverter.HalfToUInt16Bits((Half)(.58f*(float)BitConverter.UInt16BitsToHalf(x[i-1])));
            }
            // AH.7 运输挂载。两侧的旧陶式发射筒和支架超出 1.15 米，保留起落架。
            for (int i=0;i<m.I.Length;i+=3) {
                if (key=="lyn7" && (MathF.Abs(p[m.I[i]*3])>1.15f || MathF.Abs(p[m.I[i+1]*3])>1.15f || MathF.Abs(p[m.I[i+2]*3])>1.15f)) continue;
                t.Add(m.I[i]); t.Add(m.I[i+1]); t.Add(m.I[i+2]);
            }
        }
        void Paint(int c,byte mat=0) { b.Add((byte)(c>>16)); b.Add((byte)(c>>8)); b.Add((byte)c); b.Add(mat); }
        void Vertex(V v,V norm,int c)
        {
            t.Add(p.Count/3); p.Add(v.X); p.Add(v.Y); p.Add(v.Z);
            var z = MeshTier.Oct(norm.X,norm.Y,norm.Z,10);
            n.Add(z.x); n.Add(z.y);
            x.AddRange([0,0,48128,48128,0,0,0,0]); Paint(c);
        }
        public void Quad(V a,V b,V d,V e,V outward,int c)
        {
            V norm=V.Cross(b-a,d-a);
            if (norm.LengthSquared()<1e-13f) return;
            if (V.Dot(norm,outward)<0) { (b,e)=(e,b); norm=-norm; }
            norm=V.Normalize(norm);
            int o=p.Count/3;
            Vertex(a,norm,c); Vertex(b,norm,c); Vertex(d,norm,c);
            t.Add(o); t.Add(o+2); Vertex(e,norm,c);
        }
        void Cap(V a,V b,V center,V norm,int color)
        {
            if(V.Dot(V.Cross(b-a,center-a),norm)<0) (a,b)=(b,a);
            Vertex(a,norm,color); Vertex(b,norm,color); Vertex(center,norm,color);
        }
        // 四点的封闭薄翼面，左右共用，自动定绕序。
        public void Plate(V a,V b,V c,V d,V h,int color)
        {
            V[] loop=[a,b,c,d]; V mid=(a+b+c+d)*.25f;
            Quad(a+h,b+h,c+h,d+h,h,color);
            Quad(a-h,b-h,c-h,d-h,-h,color);
            for (int i=0;i<4;i++) {
                V e=loop[i], f=loop[(i+1)%4]; Quad(e+h,f+h,f-h,e-h,e+f-2*mid,color);
            }
        }
        public void Box(float u,float v,float w,float dx,float dy,float dz,int color)
        {
            V mid=new(u,v,w), a=new(dx/2,0,0), b=new(0,0,dz/2);
            Plate(mid-a-b, mid+a-b,mid+a+b,mid-a+b,new(0,dy/2,0),color);
        }
        // 从机尾向前或从下向上的椭圆截面。截面给出轴上位置、偏移、半宽、半高。
        public void Tube(bool up,float u,float offset,int sides,int color,params (float z,float y,float r,float h)[] sections)
        {
            V Ring(int i,float a,float factor=1) {
                var (z,y,r,h)=sections[i];
                float x=u+factor*r*MathF.Cos(a), b=offset+y+factor*h*MathF.Sin(a);
                return up ? new(x,z,b) : new(x,b,z);
            }
            for (int i=0;i<sides;i++) {
                float a=i*MathF.Tau/sides, b=(i+1)*MathF.Tau/sides;
                V norm = Ring(0,(a+b)/2)-Ring(0,0,0);
                for (int k=1;k<sections.Length;k++)
                    Quad(Ring(k-1,a),Ring(k-1,b),Ring(k,b),Ring(k,a),norm,color);
                int e=sections.Length-1;
                V axis=up ? V.UnitY : V.UnitZ;
                Cap(Ring(0,a),Ring(0,b),Ring(0,0,0),-axis,color);
                Cap(Ring(e,a),Ring(e,b),Ring(e,0,0),axis,color);
            }
        }
        public RMesh Finish()
        {
            var m = new RMesh {NX=8,NB=4,X=x.ToArray(),B=b.ToArray(),N=n.ToArray(),I=t.ToArray()};
            m.SetPos(p.ToArray()); m.Weld();
            // 去掉被删挂载的包围盒余量。
            var used = new float[m.Verts*3];
            for(int i=0;i<m.Verts;i++) m.Pos(i,out used[3*i],out used[3*i+1],out used[3*i+2]);
            m.SetPos(used);
            if (m.Tris<1 || m.I.Length%3!=0 || m.Verts*4!=m.B.Length || m.N.Length!=m.Verts*2) throw new InvalidDataException();
            return m;
        }
    }

    static void Variant(Shape s, string key, int q)
    {
        const int dark=0x191e1e, pod=0x4e5555, olive=0x444837;
        int r=q==0?20:10;
        switch (key) {
            case "ah1j":
                foreach(int sign in new[]{-1,1}) {
                    float x=.33f*sign;
                    s.Tube(false,x,2.66f,r,0x766950,(-2.43f,0,.25f,.25f),(-1.11f,0,.38f,.38f),(-.38f,0,.35f,.34f));
                    s.Tube(false,x,2.66f,r,dark,(-2.49f,0,.23f,.23f),(-2.42f,0,.21f,.21f));
                    s.Box(sign*2.07f,1.64f,.49f,.57f,.32f,.29f,0x80785e);
                    foreach(float dx in new[]{1.92f,2.21f}) {
                        s.Tube(false,sign*dx,1.45f,r,olive,(-.27f,0,.115f,.115f),(1.23f,0,.115f,.115f));
                        s.Tube(false,sign*dx,1.45f,r,dark,(1.23f,0,.121f,.121f),(1.28f,0,.121f,.121f));
                    }
                }
                s.Tube(false,0,.83f,r,0x565343,(3.49f,0,.26f,.24f),(4.18f,0,.23f,.22f));
                for(int i=0;i<3;i++)s.Tube(false,.053f*MathF.Sin(i*MathF.Tau/3),.83f+.053f*MathF.Cos(i*MathF.Tau/3),8,dark,
                    (4.12f,0,.026f,.026f),(4.98f,0,.026f,.026f));
                break;
            case "m29u": case "f16am":
                bool mig=key=="m29u";
                foreach(int sign in new[]{-1,1}){
                    if(mig) {
                        s.Box(sign*2.97f,-.38f,-1.39f,.15f,.61f,1.35f,0x626972);
                        s.Box(sign*2.97f,-.73f,-1.39f,.17f,.12f,1.11f,0x44484c);
                    } else {
                        s.Box(sign*.076f,2.09f,-5.85f,.026f,.18f,.55f,0xe7be45);
                        s.Box(sign*.076f,2.27f,-5.85f,.026f,.18f,.55f,0x285c96);
                    }
                }
                break;
            case "b52j":
                foreach(int sign in new[]{-1,1}) {
                    s.Box(sign*6.8f,.65f,1.1f,.51f,1.18f,4.61f,pod);
                    s.Box(sign*6.8f,.16f,1.12f,1.92f,.22f,5.14f,0x4a4e52);
                    foreach(float rack in new[]{3.2f,-.95f})
                    for(int i=-1;i<=1;i++)s.Box(sign*6.8f+i*.74f,-.04f,rack,.19f,.29f,1.33f,dark);
                }
                break;
            case "ah64d": case "wah1":
                s.Tube(true,0,0,r,dark,(3.30f,0,.095f,.095f),(3.98f,0,.095f,.095f));
                s.Tube(true,0,0,r,olive,(3.91f,0,.33f,.33f),(4.02f,0,.59f,.59f),(4.20f,0,.59f,.59f),(4.31f,0,.43f,.43f),(4.35f,0,.12f,.12f));
                s.Tube(true,0,0,r,dark,(4.035f,0,.594f,.594f),(4.062f,0,.594f,.594f));
                foreach (int sign in new[]{1,-1}) {
                    s.Box(sign*.698f,1.26f,1.41f,.44f,.54f,2.06f,key=="wah1"?0x3a402f:0x31332e);
                    for(int i=0;i<5;i++) s.Box(sign*.920f,1.31f,1.05f+.08f*i,.01f,.18f,.024f,dark);
                }
                break;
            case "z9w":
                s.Box(0,2.79f,1.23f,.54f,.40f,.57f,olive);
                s.Box(0,2.86f,1.525f,.43f,.23f,.04f,0x182733);
                foreach (int sign in new[]{1,-1}) {
                    s.Box(sign*1.55f,1.40f,-.22f,1.47f,.14f,.37f,olive);
                    foreach(float dx in new[]{1.85f,2.15f}) {
                        float x=sign*dx;
                        s.Box(x,1.23f,-.22f,.15f,.26f,.33f,dark);
                        s.Tube(false,x,1.04f,r,0x444737,(-1.06f,0,.105f,.105f),(.60f,0,.105f,.105f));
                        s.Tube(false,x,1.04f,r,dark,(.60f,0,.108f,.108f),(.64f,0,.108f,.108f));
                    }
                }
                break;
            case "mi24v":
                foreach(int sign in new[]{1,-1}) {
                    float x=sign*1.87f;
                    s.Box(x,1.88f,.1f,.16f,.70f,.62f,olive);
                    s.Tube(false,x,1.46f,r,pod,(-1.50f,0,.25f,.25f),(.88f,0,.25f,.25f),(1.18f,0,.2f,.2f));
                    if (q==0) for (int i=0;i<20;i++) {
                        float a=i*MathF.Tau/(i<13?13:7), d=i<13?.156f:.080f;
                        s.Tube(false,x+d*MathF.Sin(a),1.46f+d*MathF.Cos(a),6,dark,(1.178f,0,.034f,.034f),(1.19f,0,.034f,.034f));
                    }
                }
                break;
            case "f16cas": case "a10c": case "har9": case "tor4":
                float u = key switch { "a10c"=>3.8f, "f16cas"=>.85f,"tor4"=>.68f,_=>.6f };
                float v = key switch { "a10c"=>-1.02f, "f16cas"=>-.85f,"tor4"=>-1.19f,_=>-1.18f };
                float z = key switch { "a10c"=>.1f, "f16cas"=>2,"tor4"=>3.7f,_=>2 };
                s.Box(u,v+.37f,z,.16f,.62f,.72f,pod);
                s.Tube(false,u,v,r,0x565e65,(z-1.06f,0,.09f,.09f),(z-.92f,0,.17f,.17f),(z+1.02f,0,.17f,.17f));
                s.Tube(false,u,v,r,dark,(z+.95f,0,.177f,.177f),(z+1.14f,0,.157f,.157f),(z+1.21f,0,.098f,.098f));
                break;
            case "uh60l": case "hc2": case "lyn7":
                float f = key=="hc2"?7.6f:key=="uh60l"?4.75f:3.7f;
                s.Tube(false,0,1.38f,r,olive,(f-.47f,0,.24f,.2f),(f+.05f,0,.23f,.20f),(f+.21f,0,.11f,.12f));
                s.Tube(false,0,1.37f,r,0x0f1820,(f+.20f,0,.103f,.091f),(f+.22f,0,.098f,.088f));
                break;
        }
    }

    static void Delta(Shape s,string part,int q)
    {
        int r=q==0?32:14;
        const int paint=0x818c92, mid=0x757f85, gray=0x626c72, dark=0x252d31;
        if (part is "core" or "body") {
            s.Tube(false,0,0,r,paint,(-5,0,.72f,.73f),(-3.8f,0,.77f,.78f),(-1.7f,0,.9f,.81f),
                (.5f,0,.82f,.76f),(2.7f,.08f,.66f,.61f),(4.62f,.025f,.60f,.56f),(5.92f,-.04f,.48f,.46f));
            s.Tube(false,0,0,r,gray,(5.91f,-.04f,.487f,.468f),(6.71f,-.07f,.38f,.38f),(7.95f,-.11f,.076f,.067f),(8.20f,-.115f,.014f,.013f));
            s.Tube(false,0,0,r,mid,(.9f,.6f,.27f,.14f),(2.75f,.64f,.465f,.43f),(4,.65f,.45f,.36f),(5.46f,.4f,.27f,.1f));
            s.Tube(false,0,0,r,0x324654,(2.64f,.79f,.37f,.27f),(3.2f,.82f,.421f,.46f),(4.21f,.78f,.409f,.41f),(4.89f,.59f,.28f,.26f),(5.31f,.52f,.17f,.084f));
            s.Tube(false,0,0,r,dark,(4.19f,.78f,.415f,.417f),(4.245f,.78f,.414f,.415f));
            if (q==0) {
                s.Tube(false,0,0,r,mid,(2.72f,.80f,.38f,.302f),(2.76f,.80f,.385f,.321f));
                s.Tube(false,0,0,r,gray,(.48f,0,.826f,.767f),(.50f,0,.826f,.767f));
                s.Tube(false,0,0,r,gray,(-3.812f,0,.777f,.787f),(-3.782f,0,.777f,.787f));
                s.Tube(false,0,0,r,dark,(5.903f,-.04f,.49f,.47f),(5.94f,-.04f,.49f,.47f));
                s.Plate(new(0,.71f,-.4f),new(0,1.05f,-.52f),new(0,1.05f,-.42f),new(0,.71f,-.17f),new(.014f,0,0),mid);
                for(int j=0;j<8;j++) s.Box(0,.819f,-2.2f+j*.089f,.23f,.018f,.035f,gray);
            }
            s.Tube(false,0,0,r,mid,(-1.2f,-.24f,.74f,.56f),(1.7f,-.55f,.72f,.53f),(3.36f,-.72f,.68f,.42f));
            s.Box(0,-.707f,3.23f,1.25f,.69f,.47f,paint);
            s.Box(0,-.707f,3.472f,1.12f,.56f,.023f,0x101618);
            for(int i=-2;i<=2;i++) s.Box(.24f*i,-.425f,3.16f,.025f,.44f,.115f,gray);
            foreach(int d in new[]{1,-1}) {
                s.Plate(new(.48f*d,.25f,1.65f),new(2.58f*d,.17f,1.33f),new(2.62f*d,.17f,1.64f),new(.48f*d,.25f,3.25f),new(0,.045f,0),mid);
                s.Plate(new(.7f*d,.05f,-4.06f),new(1.58f*d,.05f,-4.1f),new(1.58f*d,.05f,1.30f),new(.55f*d,.05f,2.36f),new(0,.087f,0),paint);
            }
        }
        if(part is "body" or "cut4") {
            s.Tube(false,0,0,r,mid,(-6.32f,0,.592f,.592f),(-4.98f,0,.73f,.73f));
            s.Tube(false,0,0,r,0x464646,(-7.30f,0,.462f,.462f),(-6.46f,0,.612f,.612f),(-6.31f,0,.59f,.59f));
            s.Tube(false,0,0,r,0x101418,(-7.31f,0,.425f,.425f),(-7.29f,0,.427f,.427f));
            s.Plate(new(0,.42f,-6.33f),new(0,3.28f,-6.87f),new(0,3.28f,-5.89f),new(0,.42f,-2.38f),new(.06f,0,0),mid);
            s.Box(0,3.31f,-6.21f,.153f,.131f,1.55f,gray);
            foreach(int d in new[]{1,-1}) {
                s.Plate(new(.4f*d,-.31f,-5.96f),new(.75f*d,-1.20f,-6.22f),new(.75f*d,-1.20f,-5.73f),new(.4f*d,-.31f,-4.35f),new(.03f*d,.012f,0),gray);
                // 垂尾方向舵铰链线与缩略编号。
                s.Plate(new(.064f*d,.71f,-5.91f),new(.064f*d,3.19f,-6.33f),
                    new(.064f*d,3.19f,-6.30f),new(.064f*d,.71f,-5.88f),new(.003f,0,0),gray);
                for (int i=0;i<5;i++) {
                    float z=-6.14f+i*.174f;
                    int mask=new[]{6,91,63,109,7}[i];
                    for(int j=0;j<7;j++) if ((mask & (1<<j))!=0) {
                        bool flat=j is 0 or 3 or 6;
                        float v=j==0?.122f:j==6?0:j==3?-.122f:j is 1 or 5?.061f:-.061f;
                        s.Box(.07f*d,2.11f+v,z+(flat?0:j is 1 or 2?.053f:-.053f),.006f,flat?.024f:.124f,flat?.125f:.022f,0x3a4145);
                    }
                }
            }
        }
        foreach(int d in new[]{1,-1}) if(part=="body" || part==(d>0?"cut1":"cut2")) {
            s.Plate(new(1.57f*d,.05f,-4.10f),new(4.875f*d,.02f,-4.21f),new(4.875f*d,.02f,-3.18f),new(1.57f*d,.05f,1.31f),new(0,.079f,0),paint);
            s.Box(3.20f*d,.124f,-3.57f,3.20f,.018f,.024f,gray);
            s.Box(3.74f*d,.115f,-3.87f,.022f,.022f,.552f,gray);
            if(q==0){
                s.Plate(new(1.68f*d,.135f,.79f),new(4.82f*d,.105f,-3.43f),
                    new(4.82f*d,.105f,-3.45f),new(1.68f*d,.135f,.77f),new(0,.005f,0),gray);
                foreach(float dx in new[]{2.08f,2.44f,2.80f}) {
                    float y=.138f-.0091f*(dx-1.57f);
                    s.Box(dx*d,y,-2.86f,.023f,.007f,1.13f,mid);
                }
            }
            foreach(float X in new[]{2,3.02f,4.11f}) s.Box(X*d,-.173f,X>4?-2.88f:X>3?-1.67f:-.25f,.1f,.345f,.91f,gray);
            s.Box(4.86f*d,.028f,-3.68f,.052f,.18f,1.47f,mid);
            s.Box(4.887f*d,.024f,-3.13f,.018f,.118f,.164f,d==1?0xbf3030:0x31ae5f);
            // 八一标志的红黄翼徽。底色绕旗面收边，避免上层与机翼共面。
            s.Box(3.39f*d,.132f,-2.78f,1.02f,.012f,.177f,0xc6a247);
            s.Box(3.39f*d,.141f,-2.78f,.98f,.009f,.129f,0x9f3029);
            for(int i=0;i<5;i++) {
                float a=i*MathF.Tau/5; V p=new(3.39f*d,.157f,-2.78f);
                V e=new(MathF.Sin(a)*.345f,0,MathF.Cos(a)*.345f), b=new(.11f*MathF.Cos(a),0,-.11f*MathF.Sin(a));
                s.Plate(p-b,p+b,p+e+.01f*b,p+e-.01f*b,new(0,.005f,0),0xa83229);
            }
        }
    }

    static void Spirit(Shape s,string part,int q,JsonArray rows)
    {
        const int upper=0x434a53, edge=0x606972, panel=0x393f47, shade=0x2d333a, inlet=0x11161c;
        int r=q==0?28:12;
        bool body=part=="body";
        V Point(int i,float f,float t,int sign)
        {
            var a=rows[i];
            float x=(float)a[0], z=(float)a[1], end=(float)a[2], h=(float)a[3];
            return new(sign*x,t*h,z+f*(end-z));
        }
        // 从尾缘到前缘的分段曲面。中央后缘控制面和左右大翼均可脱落。
        float[] u=[0,.087f,.091f,.23f,.52f,.77f,.94f,.98f,1], h=[.045f,.20f,.21f,.52f,1,.83f,.4f,.19f,.045f];
        foreach(int sign in new[]{1,-1}) {
            for(int i=1;i<rows.Count;i++) {
                bool outer=i>2;
                for(int j=1;j<u.Length;j++) {
                    bool rear=i==1 && j<=3;
                    if(!body && part!=(rear?"cut4":outer?(sign==1?"cut1":"cut2"):"core")) continue;
                    foreach(int d in new[]{1,-1}) {
                        V P(int row,int k) => Point(row,u[k],h[k]*d,sign);
                        int color=d<0?panel:j==1?0x38414b:j==2?shade:j==8?edge:j==7?0x4c545e:i==1?0x454d57:upper;
                        s.Quad(P(i-1,j-1),P(i,j-1),P(i,j),P(i-1,j),V.UnitY*d,color);
                    }
                    void Close(int row,int dir) {
                        V P(int k,int d)=>Point(row,u[k],h[k]*d,sign);
                        s.Quad(P(j-1,-1),P(j-1,1),P(j,1),P(j,-1),V.UnitX*dir*sign,panel);
                    }
                    if(i==rows.Count-1 || (!body && (i==2 || rear))) Close(i,1);
                    if(!body && (i==3 || (i==2 && j<=3))) Close(i-1,-1);
                    void Join(int k,int dir) {
                        V P(int row,int d)=>Point(row,u[k],h[k]*d,sign);
                        s.Quad(P(i-1,-1),P(i,-1),P(i,1),P(i-1,1),V.UnitZ*dir,dir>0?edge:shade);
                    }
                    if(j==1 || !body && i==1 && j==4)Join(j-1,-1);
                    if(j==u.Length-1 || !body && rear && j==3)Join(j,1);
                }
            }
            if(body || part=="core"){
                // 埋入式进气口、喷管和导流唇。
                float x=4.95f*sign;
                s.Tube(false,x,.62f,r,upper,(-5.75f,-.26f,1.44f,.16f),(-3.08f,.03f,1.98f,.66f),(.24f,.33f,2.03f,.84f),(2.35f,.55f,1.82f,.64f),(3.18f,.43f,1.60f,.41f));
                s.Tube(false,x,1.10f,r,inlet,(3.15f,0,1.52f,.39f),(3.23f,0,1.52f,.39f));
                s.Box(x,1.16f,3.265f,.095f,.69f,.1f,panel);
                s.Box(x,.41f,-5.8f,2.71f,.215f,.26f,inlet);
                s.Box(x,.32f,-6.21f,2.83f,.055f,1.21f,0x6a6b6b);
                if(q==0) {
                    for(int j=-7;j<=7;j++)s.Box(x+j*.176f,.43f,-5.96f,.025f,.18f,.08f,0x646467);
                    for(int j=0;j<3;j++)s.Box(2.27f*sign,1.18f,1.4f+.23f*j,.42f,.04f,.034f,panel);
                    s.Box(1.6f*sign,-1.21f,.64f,.05f,.05f,5.4f,shade);
                }
            }
            if(body || part==(sign==1?"cut1":"cut2")){
                // 翼梢航行灯和后缘控制面接缝
                s.Box(sign*26.01f,0,-9.86f,.105f,.14f,.28f,sign==1?0xb73738:0x318556);
                if(q==0)foreach(float a in new[]{.17f,.49f,.83f}) {
                    V P(int j)=>V.Lerp(Point(3,u[j],h[j],sign),Point(4,u[j],h[j],sign),a)+V.UnitY*.008f;
                    s.Plate(P(0),P(1),P(1)+V.UnitX*.024f,P(0)+V.UnitX*.024f,V.UnitY*.005f,shade);
                }
            }
        }
        if(body || part=="core"){
            s.Tube(false,0,0,r,upper,(-5.6f,0,.9f,.5f),(-2.6f,0,2.23f,1.27f),(1.58f,.06f,2.51f,1.43f),(4.52f,.14f,2.12f,1.56f),(6.74f,.18f,1.32f,1.47f),(8.78f,.1f,.75f,.64f),(10.45f,.03f,.036f,.025f));
            s.Tube(false,0,1.04f,r,upper,(1.7f,0,1.44f,.28f),(5.0f,.23f,1.71f,.925f),(6.15f,.2f,1.54f,.94f),(8.14f,-.27f,.94f,.28f));
            foreach(int sign in new[]{1,-1}){
                s.Quad(new(.04f*sign,2.2f,6.11f),new(1.13f*sign,1.92f,5.68f),new(1.4f*sign,1.36f,7.12f),new(.04f*sign,1.49f,7.84f),V.UnitY,0x18232e);
                s.Quad(new(1.19f*sign,1.89f,5.64f),new(1.64f*sign,1.42f,5.37f),new(1.59f*sign,1.14f,6.81f),new(1.46f*sign,1.37f,7.04f),V.UnitY,0x273a47);
            }
            for(int j=0;j<3;j++)s.Box(0,1.58f+j*.037f,2.62f+j*.169f,.59f,.054f,.042f,shade);
        }
    }

    static void Strike(Shape s,string key,string part,int q,JsonNode ab)
    {
        bool full=part=="body", core=full||part=="core", tail=full||part=="cut4";
        bool f=key is "f35a" or "f35b", v=key=="f35b", ty=key=="ty4", ru=key=="su34", tom=key=="f14a", twin=ru||tom||key=="j16";
        int r=q==0?26:12, coat=f?0x59616b:ty?0x888f94:ru?0x637f91:tom?0x8293a1:0x79818b;
        int mid=f?0x434952:ty?0x697680:ru?0x426074:tom?0x657583:0x606875;
        const int shadow=0x121921, canopy=0x283848;
        float front=(float)ab["z"][1], rear=(float)ab["z"][0], span=(float)ab["w"][0];
        float z=tom?5.87f:twin?6.42f:ty?4.43f:4.23f, split=tom?-5.86f:twin?-6.64f:-5.05f, width=ru?1.43f:twin?1.03f:ty?.88f:1.24f;
        if(core) {
            // 机身脊、机腹、雷达罩和透明座舱，双座型并列或串列。
            float w=width, nd=ru?1.21f:twin?.67f:.54f;
            s.Tube(false,0,0,r,coat,(split,0,w*.85f,.64f),(-2.96f,0,w,.76f),(1,0,w*1.06f,.84f),
                (z-.85f,.06f,w*.89f,.84f),(z+.81f,.06f,w*.78f,.72f),(front-2.42f,-.08f,nd,.59f));
            s.Tube(false,0,0,r,ru?0x9cabb3:mid,(front-2.43f,-.08f,nd,.59f),(front-1.3f,-.13f,nd*.72f,.405f),
                (front-.4f,-.21f,nd*.29f,.177f),(front,-.23f,.028f,.023f));
            float back=tom||key=="j16"?z-2.83f:z-1.47f, crown=ru?1.23f:.92f, glass=ru?1.19f:.501f;
            s.Tube(false,0,0,r,coat,(split+.03f,.4f,.38f,.22f),(.1f,.62f,.61f,.46f),(back,.79f,glass+.22f,.43f),(z+.52f,.61f,glass+.1f,.33f));
            s.Tube(false,0,0,r,f?0x3d4447:canopy,(back,.83f,glass*.82f,.36f),(back+.52f,crown,glass,.54f),
                (z+.22f,crown,glass,.52f),(z+.93f,crown-.24f,glass*.80f,.37f),(z+1.45f,.52f,glass*.47f,.132f));
            if(!f) s.Tube(false,0,0,r,mid,(z-.57f,crown,glass+.024f,.556f),(z-.50f,crown,glass+.023f,.556f));
            if(ru) s.Plate(new(0,1.777f,z-.61f),new(0,1.72f,z+.29f),new(0,1.09f,z+1.44f),new(0,.91f,z+1.44f),new(.034f,0,0),coat);
            if(v){
                s.Tube(true,0,1.08f,r,mid,(.92f,0,.78f,.78f),(1.066f,0,.78f,.78f));
                s.Tube(true,0,1.08f,r,coat,(1.06f,0,.74f,.74f),(1.085f,0,.74f,.74f));
            }
            if(ty){
                s.Tube(false,0,-.41f,r,coat,(-2.3f,0,.84f,.34f),(.95f,-.19f,.87f,.54f),(2.55f,-.30f,.81f,.45f));
                s.Box(0,-.72f,2.54f,1.71f,.79f,.3f,coat);
                s.Box(0,-.72f,2.704f,1.56f,.67f,.045f,shadow);
                s.Box(0,-.72f,2.76f,.061f,.68f,.14f,mid);
            }
            if(q==0) {
                for(int j=0;j<6;j++)s.Box(.52f,.75f,-2.6f+.095f*j,.33f,.03f,.033f,mid);
                s.Tube(false,0,0,r,mid,(front-2.452f,-.08f,nd+.012f,.61f),(front-2.423f,-.08f,nd+.014f,.60f));
                s.Box(0,.95f,-.58f,.046f,.46f,.216f,mid);
            }
        }
        if(tail) {
            float noz=f?.651f:ty?.462f:.56f, nz=tom?-9.1f:twin?-9.49f:f?-6.65f:-7.11f;
            if(!f)s.Tube(false,0,0,r,mid,(rear,0,.111f,.14f),(rear+1.33f,0,.26f,.31f),(split,0,width*.84f,.64f));
            for(int i=f?0:-1;i<=1;i+=2) {
                float x=i*(ty?.548f:1.56f), y=twin?-.24f:0;
                s.Tube(false,x,y,r,mid,(nz,0,noz*.81f,noz*.81f),(nz+.66f,0,noz*1.075f,noz*1.075f),(split+.01f,0,noz*1.23f,noz*1.23f));
                s.Tube(false,x,y,r,shadow,(nz-.036f,0,noz*.778f,noz*.778f),(nz+.02f,0,noz*.778f,noz*.778f));
                s.Tube(false,x,y,r,0x363839,(nz+.31f,0,noz*.987f,noz*.987f),(nz+.55f,0,noz*1.09f,noz*1.09f));
            }
            if(ty){
                s.Plate(new(0,.47f,-7.05f),new(0,3.4f,-7.54f),new(0,3.4f,-6.32f),new(0,.47f,-2.27f),new(.08f,0,0),coat);
                s.Box(0,3.4f,-6.92f,.17f,.14f,1.4f,mid);
            }
        }
        foreach(int d in new[]{1,-1}) {
            V P(float x,float y,float z)=>new(d*x,y,z);
            V t=V.UnitY*.092f;
            if(core){
                if(f){
                    s.Tube(false,d*.99f,0,8,coat,(split,0,.29f,.45f),(-2,0,.785f,.64f),(.84f,0,.81f,.67f),(2.69f,0,.58f,.54f));
                    s.Tube(false,d*1.2f,0,7,shadow,(2.61f,0,.39f,.45f),(2.77f,0,.36f,.44f));
                    s.Plate(P(.51f,.21f,4.84f),P(1.77f,.18f,1.56f),P(1.96f,.18f,-3.59f),P(.71f,.16f,-5.22f),t,coat);
                }
                if(twin) {
                    s.Tube(false,d*1.56f,-.24f,r,mid,(split,0,.705f,.71f),(-3.3f,0,.81f,.78f),(-.4f,-.07f,.8f,.71f),(2.8f,-.3f,.72f,.57f));
                    s.Box(d*1.56f,-.53f,2.72f,1.51f,1.23f,.83f,coat);
                    s.Box(d*1.56f,-.53f,3.16f,1.35f,1.073f,.085f,shadow);
                    s.Plate(P(.47f,.13f,5.74f),P(2.27f,.12f,2.39f),P(2.62f,.11f,-4.61f),P(.54f,.12f,-6.21f),t,coat);
                }
                if(tom) s.Plate(P(1.84f,.14f,2.38f),P(3.72f,.16f,.07f),P(3.01f,.19f,-3.7f),P(1.77f,.14f,-4.1f),t*1.41f,coat);
                if(ty||ru) s.Plate(P(.49f,.28f,z-.6f),P(2.63f,.23f,z-1.54f),P(2.75f,.21f,z-2.05f),P(.77f,.23f,z-2.06f),t*.46f,mid);
                if(ty)s.Plate(P(.52f,.12f,2.67f),P(1.56f,.1f,1.62f),P(1.56f,.11f,-5.4f),P(.58f,.12f,-5.4f),t,coat);
            }
            if(tail&&!ty){
                float side=f?.96f:1.73f, tilt=f?1.12f:.31f, last=f?-6.87f:tom?-8.44f:-9.22f,top=f?2.58f:3.85f;
                s.Plate(P(side,.26f,last+1.16f),P(side+tilt,top,last+.3f),P(side+tilt,top,last+1.46f),
                    P(side,.26f,last+(f?4.68f:5.67f)),P(.07f,-.024f,0),coat);
                s.Plate(P(.65f,0,last+2.49f),P(f?3.42f:4.81f,0,last+.7f),P(f?3.42f:4.81f,0,last-.64f),P(.74f,0,last+.19f),t*.77f,mid);
                if(!f) s.Plate(P(1.52f,.04f,-6.26f),P(1.74f,-1.18f,-8.67f),P(1.74f,-1.13f,-7.76f),P(1.53f,0,-5.01f),P(.043f,0,0),mid);
                for(int j=0;j<3;j++)s.Box(d*(side+tilt+.046f),top-.12f,last+.67f+j*.199f,.063f,.149f,.092f,mid);
            }
            if(!full && part!=(d==1?"cut1":"cut2"))continue;
            float root=twin?2.12f:f?1.64f:1.52f, tz=tom?-3.50f:twin?-4.54f:ty?-4.86f:-1.81f;
            V A=P(root,.14f,tom?1.84f:twin?2.55f:1.68f),B=P(span,.17f,tz),C=P(span,.17f,tz-(tom?1.43f:1.04f)),D=P(root,.14f,twin?-5.15f:ty?-5.46f:-3.61f);
            s.Plate(A,B,C,D,t,coat);
            s.Plate(A+t,B+t,V.Lerp(B,C,.10f)+t,V.Lerp(A,D,.03f)+t,t*.051f,mid);
            s.Plate(D+t,C+t,V.Lerp(C,B,.16f)+t,V.Lerp(D,A,.09f)+t,t*.051f,mid);
            s.Box(d*span,.184f,tz-.42f,.083f,.165f,1.18f,mid);
            s.Box(d*span,.193f,tz+.19f,.083f,.108f,.16f,d==1?0xb73738:0x318556);
            if(!f) for(int i=0;i<2;i++) s.Box(d*(root+.64f+i*1.31f),-.127f,twin?-2.19f:ty?-3.01f:-1.4f,.148f,.46f,1.39f,mid);
            if(q==0) {
                float dx=twin?4.89f:ty?3.74f:3.65f, dz=twin?-3.12f:ty?-3.78f:-1.8f;
                int mark=f?mid:ty?0x344967:ru?0x8b3d3d:0x823738;
                if(tom) {
                    s.Tube(true,d*dx,dz,18,0x33564a,(.265f,0,.35f,.35f),(.274f,0,.35f,.35f));
                    s.Tube(true,d*dx,dz,18,0xc8c6bd,(.275f,0,.234f,.234f),(.285f,0,.234f,.234f));
                    s.Tube(true,d*dx,dz,18,0x994541,(.285f,0,.124f,.124f),(.294f,0,.124f,.124f));
                }
                else if(ty || v){
                    s.Tube(true,d*dx,dz,18,mark,(.261f,0,.348f,.348f),(.27f,0,.348f,.348f));
                    s.Tube(true,d*dx,dz,18,ty?0xb25b50:0x767d83,(.27f,0,.17f,.17f),(.277f,0,.17f,.17f));
                } else {
                    V center=P(dx,.273f,dz); if(!ru)s.Box(d*dx,.287f,dz,1.122f,.026f,.15f,mark);
                    for(int i=0;i<5;i++){
                        float a=i*MathF.Tau/5;V w=new(.107f*MathF.Cos(a),0,-.107f*MathF.Sin(a)), e=new(.362f*MathF.Sin(a),0,.362f*MathF.Cos(a));
                        s.Plate(center-w,center+w,center+e+w*.004f,center+e-w*.004f,.008f*V.UnitY,mark);
                    }
                }
                foreach(float k in new[]{.34f,.72f}) {
                    V p=V.Lerp(D,C,k)+t, l=V.Lerp(A,B,k)+t;
                    s.Plate(p,p+V.UnitX*.024f,l+V.UnitX*.024f,l,t*.09f,mid);
                }
            }
        }
    }

    public static void Run(string dir,string db) => Run(dir,db,false);
    public static void Run(string dir,string db,bool expansionOnly)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(db));
        foreach(var (old,key) in new (string,string)[]{
            ("uh60","uh60l"),("ah64","ah64d"),("ah64","wah1"),("f16","f16cas"),("a10","a10c"),("b52g","b52h"),
            ("ch47b","hc2"),("lyn","lyn7"),("har","har9"),("tor","tor4"),("mi24","mi24v"),("z9","z9w"),("f16","j10a"),
            ("b52h","b52j"),("f16","b2a"),("f16","f35a"),("f16","f35b"),("f16","ty4"),("f16","su34"),("f16","j16"),
            ("mi24v","mi24u"),("m29","m29u"),("f16","f16am"),("ch47","ch47c"),
            ("ah1","ah1j"),("f4","f4e"),("su24","su24mk"),("f16","f14a"),
            ("mi8m","mi8u"),("su25","su25u"),("su24","su24u")
        }) {
            bool jet=key is "f35a" or "f35b" or "ty4" or "su34" or "j16" or "f14a";
            if(expansionOnly && !jet && key is not ("b52j" or "b2a" or "mi24u" or "m29u" or "f16am" or "ch47c" or "ah1j" or "f4e" or "su24mk" or "mi8u" or "su25u" or "su24u")) continue;
            string PathOf(string a)=>Path.Combine(dir,"air_"+a+".prc");
            var source=Pak.Read(File.ReadAllBytes(PathOf(old)));
            var js=JsonNode.Parse(source.Json.GetRawText().Replace(old+"@",key+"@"));
            js["k"]=key;
            js["ab"]=JsonNode.Parse(doc.RootElement.GetProperty("AB").GetProperty(key).GetRawText());
            if(jet || key is "b2a" or "j10a"){js["seats"]=js["ab"]["s"].DeepClone();js["f"]=js["ab"]["h"].DeepClone();}
            void PaintScheme(string a,string b,string c) {
                js["camo"]=new JsonObject {["k"]=1,["a"]=a,["b"]=b,["c"]=c,["s"]=.065f,["e"]=-1,["o"]=0};
            }
            if(key is "mi24u" or "mi8u")PaintScheme("#718076","#455049","#515e5a");
            if(key is "m29u" or "su24u" or "su25u")PaintScheme("#737e8e","#506072","#acb9c2");
            if(key is "ah1j" or "ch47c" or "f4e" or "su24mk")PaintScheme("#b8a37d","#60533c","#766e52");
            if(key=="z9w") js["pax"]=new JsonArray();
            if(key is "har9" or "tor4" or "b52h" or "a10c" or "hc2") js["camo"]=new JsonObject();
            var m=RMesh.Split(source.Get("M"));
            foreach(JsonNode part in js["parts"].AsArray()) {
                string name=(string)part["k"]; int i=(int)part["m"], q=(int)part["q"];
                if(name.Contains('@')) continue;
                Shape s=new();
                if(key=="b2a") Spirit(s,name,q,js["ab"]["wing"].AsArray());
                else if(jet) Strike(s,key,name,q,js["ab"]);
                else if(key=="j10a") Delta(s,name,q);
                else {
                    s.Import(m[i],key);
                    if(name=="body" || name=="core") Variant(s,key,q);
                }
                var b=m[i]=s.Finish();
                var box=new JsonArray();
                foreach(float v in b.Min) box.Add(v);
                for(int j=0;j<3;j++) box.Add(b.Min[j]+b.Ext[j]);
                part["bb"]=box; part["tris"]=b.Tris;
            }
            Pak.Write(PathOf(key),JsonSerializer.SerializeToUtf8Bytes(js),[new Pak.Seg("M",RMesh.Join(m))],7);
            var check=Pak.Read(File.ReadAllBytes(PathOf(key)));
            var mesh=RMesh.Split(check.Get("M"));
            if(mesh.Length!=m.Length) throw new InvalidDataException(key);
            foreach (var a in mesh) foreach(int index in a.I) if(index<0 || index>=a.Verts) throw new InvalidDataException(key);
            Console.WriteLine($"{key}: {m.Length} parts, {m[0].Tris} tris");
        }
    }
}
