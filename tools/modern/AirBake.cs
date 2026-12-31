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
        void Quad(V a,V b,V d,V e,V outward,int c)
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

    public static void Run(string dir,string db)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(db));
        foreach(var (old,key) in new (string,string)[]{
            ("uh60","uh60l"),("ah64","ah64d"),("ah64","wah1"),("f16","f16cas"),("a10","a10c"),("b52g","b52h"),
            ("ch47b","hc2"),("lyn","lyn7"),("har","har9"),("tor","tor4"),("mi24","mi24v"),("z9","z9w"),("f16","j10a")
        }) {
            string PathOf(string a)=>Path.Combine(dir,"air_"+a+".prc");
            var source=Pak.Read(File.ReadAllBytes(PathOf(old)));
            var js=JsonNode.Parse(source.Json.GetRawText().Replace(old+"@",key+"@"));
            js["k"]=key;
            js["ab"]=JsonNode.Parse(doc.RootElement.GetProperty("AB").GetProperty(key).GetRawText());
            if(key=="j10a"){js["seats"]=js["ab"]["s"].DeepClone();js["f"]=js["ab"]["h"].DeepClone();}
            if(key=="z9w") js["pax"]=new JsonArray();
            if(key is "har9" or "tor4" or "b52h" or "a10c" or "hc2") js["camo"]=new JsonObject();
            var m=RMesh.Split(source.Get("M"));
            foreach(JsonNode part in js["parts"].AsArray()) {
                string name=(string)part["k"]; int i=(int)part["m"], q=(int)part["q"];
                if(name.Contains('@')) continue;
                Shape s=new();
                if(key=="j10a") Delta(s,name,q);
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
