using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Io;
using Era.Sim;
using static System.MathF;

namespace Era.Bench;

// 离线制图。按地貌选同建筑样式的村舍和夯土营垒，河道、道路、山势、植被另造。
// dotnet Bench.dll rrmaps tools/<rr|re|em|hm|lm|tyw|syw|nap>/maps.json
static class RrMaps
{
    const int N = LandData.NN, H = LandData.HN, P = 496;
    static readonly JsonSerializerOptions Opt = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static byte[] Json(JsonNode n) => JsonSerializer.SerializeToUtf8Bytes(n, Opt);
    static float S(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t*t*(3 - 2*t); }
    static float Sq(float x) => x*x;
    static float Ripples(float x, float z) => .51f * Sin(x * .026f + Sin(z * .013f)) + .33f * Sin(.033f * z - .012f * x) + .16f * Cos(x * .078f + z * .055f);
    static short Dist(float x) => (short)Round(Math.Clamp(x, -40, 40) * 800);
    readonly record struct Patch(float X, float Z, float A, float B, float Height, string Tree)
    {
        public float Distance(float x, float z) => (Sqrt(Sq((x-X)/A) + Sq((z-Z)/B)) - 1) * Min(A,B);
        public float Rise(float x, float z) => Height * Exp(-1.3f * (Sq((x-X)/A) + Sq((z-Z)/B)));
    }
    static Patch[] Areas(JsonNode data, string key) => data[key].AsArray().Select(p =>
    {
        int i = key == "h" ? 1 : 0;
        return new Patch((float)p[i], (float)p[i+1], (float)p[i+2], key == "vl" ? (float)p[i+2] : (float)p[i+3], key == "h" ? (float)p[5] : 0, key == "wd" ? (string)p[4] : null);
    }).ToArray();

    static Polyline PathOf(JsonNode p)
    {
        var line = new List<Vector2>();
        for (int i = 0; i < p.AsArray().Count; i += 2) line.Add(new((float)p[i], (float)p[i+1]));
        for (int pass = 0; pass < 3; pass++)
        {
            var a = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++) { a.Add(Vector2.Lerp(line[i-1],line[i],.25f)); a.Add(Vector2.Lerp(line[i-1],line[i],.75f)); }
            a.Add(line[^1]); line = a;
        }
        return new Polyline(line.Select(p => p.X).ToArray(), line.Select(p => p.Y).ToArray());
    }
    static float[][] Points(Polyline line) => line.X.Select((x, i) => new[] { x, line.Z[i] }).ToArray();

    public static int Run(string[] a)
    {
        var maps = JsonNode.Parse(File.ReadAllBytes(a[0]))["maps"];
        foreach (var (name, desc) in maps.AsObject())
        {
            var (id, kit) = name switch
            {
                "彭城" => (138,133), "垓下" => (139,136),
                "夷陵" => (140,136), "街亭" => (141,133),
                "突袭阴山" => (142,33), "雅尔穆克" => (143,28),
                "郾城" => (144,133), "博多湾" => (145,42), "安卡拉" => (146,15),
                "萨尔浒" => (147,133), "特尔恰纳" => (148,54),
                "库讷斯多夫" => (149,50), "维拉韦利亚" => (150,100),
                "塔博尔山" => (151,15), "阿萨耶" => (152,135),
                _ => throw new ArgumentException("未登记的地图 " + name)
            };
            Build(id, name, desc, kit);
        }
        return 0;
    }
    static void Build(int number, string name, JsonNode desc, int kit)
    {
        string target = Paths.Map(number);
        if (File.Exists(target) && Pak.Read(File.ReadAllBytes(target)).Json.GetProperty("id").GetString() != name) throw new IOException($"{target} 已登记为其他地图");
        var source = LandData.Load(Paths.Map(kit));
        var view = Pak.Read(File.ReadAllBytes(Path.ChangeExtension(Paths.Map(kit), ".view")));
        var j = JsonNode.Parse(source.Json.GetRawText()); var v = JsonNode.Parse(view.Json.GetRawText());
        var style = (string)desc["st"];
        var d = JsonNode.Parse(LandData.Common(Path.GetDirectoryName(target)).GetProperty("STY").GetProperty(style).GetRawText());
        foreach (var (k,x) in desc.AsObject()) d[k] = x.DeepClone();
        int seed = (int)d["sd"]; var rng = new Rand((uint)seed, 0, number, Use.Setup);
        d["n"] = name; j["id"] = name; v["id"] = name; j["n"] = number; j["sd"] = seed; j["desc"] = d;
        var hills = Areas(d,"h"); var woods = Areas(d,"wd"); var shrubs = Areas(d,"sb"); var bogs = Areas(d,"ms");
        var roads = d["rd"].AsArray().Select(PathOf).ToArray();
        var channels = d["rv"].AsArray().Select(p => (Path:PathOf(p["p"]), Half:(float)p["w"]/2, Deep:p["d"]!=null)).ToArray();
        var r = d["rv"][0]; var river = channels[0].Path; float half = channels[0].Half;
        // 阿萨耶两翼各有一河。以较近的岸为准，河床、植被与通行采样共用同一条边界。
        (float Bank, float Half, float Along, bool Deep, bool Main) Nearest(float x, float z)
        {
            var hit = river.At(x,z);
            var best = (Bank:hit.D-half, Half:half, Along:hit.S, Deep:channels[0].Deep, Main:true);
            for (int i=1;i<channels.Length;i++)
            {
                var b = channels[i]; var q = b.Path.At(x,z);
                if (q.D-b.Half < best.Bank) best = (q.D-b.Half,b.Half,q.S,b.Deep,false);
            }
            return best;
        }
        float shore = d["sea"] == null ? float.PositiveInfinity : (float)d["sea"][2];
        if(float.IsFinite(shore)) j["sea"] = JsonSerializer.SerializeToNode(new { nx=0, nz=-1, d=shore, y=0 });
        float Coast(float x,float z) => z+shore+10*Ripples(x*.47f,z*.42f);
        j["roads"] = JsonSerializer.SerializeToNode(roads.Select(line => new { L = Points(line), w = 2.4f, k = "dirt" }));
        j["rivers"] = JsonSerializer.SerializeToNode(channels.Select(c => new { L = Points(c.Path), lv = new float[c.Path.N], hw = c.Half, deep = c.Deep }));
        j["lakes"] = new JsonArray(); // 村舍母本的湖泊不跟着建筑迁移。
        j["bridges"] = new JsonArray(); j["fords"] = new JsonArray(); j["passages"] = new JsonArray();
        float crossing = 0, span = 0;
        if (r["fd"]?[0] is { } fd)
        {
            crossing = river.At((float)fd[0], (float)fd[1]).S; span = (float)fd[2];
            var (x,z,dx,dz) = river.Pt(crossing);
            var ford = JsonSerializer.SerializeToNode(new { x,z,nx=dz,nz=-dx,w=span,river=0,L=half+9,k="渡口" });
            j["fords"].AsArray().Add(ford); j["passages"].AsArray().Add(ford.DeepClone());
        }

        // 整个村子的房屋、碰撞盒、两档模型和地基在同一处。平移量是 3 米高度格的整数倍。
        var before = Areas(JsonNode.Parse(source.Desc.GetRawText()), "vl"); var villages = Areas(d,"vl");
        // 库讷斯多夫保留母本风车的位置、地基和独立转动的叶片。
        foreach(var mill in source.Houses.Where(h=>h.K=="windmill"))
        {
            var pad = new Patch(mill.X,mill.Z,10,10,0,null);
            before = [.. before, pad]; villages = [.. villages, pad];
        }
        var shifts = villages.Select((p,i) => new Vector2(p.X-before[i].X, p.Z-before[i].Z)).ToArray();
        var offsets = new Vector2[v["recs"].AsArray().Count];
        foreach (var house in source.Houses)
        {
            int g = Array.FindIndex(before, b => b.Distance(house.X, house.Z) <= 25);
            if (g < 0) throw new Exception($"村外房屋 {kit} / {house.I}");
            Vector2 move = shifts[g]; offsets[house.Rec] = move;
            foreach (var item in new[] { j["houses"][house.I], j["boxes"][house.I] })
            {
                item["x"] = (float)item["x"] + move.X; item["z"] = (float)item["z"] + move.Y;
            }
            var rec = v["recs"][house.Rec]; rec[1] = house.X + move.X; rec[2] = house.Z + move.Y;
        }
        var fort = d["ft"]==null ? null : source.Forts.SingleOrDefault();
        // 村舍组件以外的营垒不随村子迁移。先核对它确为最后一条记录，免得挪动房屋索引。
        if (fort==null && source.Forts.Length!=0)
        {
            var recs=v["recs"].AsArray();
            if(source.Forts.Length!=1 || recs.Count!=source.Houses.Length+1 || (string)recs.Last()[0]!="f") throw new InvalidDataException("建筑组件含额外物件 "+kit);
            recs.RemoveAt(recs.Count-1); j["forts"]=new JsonArray();
        }
        // 炊烟按所属村舍一起平移。
        var smoke=v["smoke"].AsArray();
        for(int i=smoke.Count-1;i>=0;i--)
        {
            var plume=smoke[i];
            float x=(float)plume[0],z=(float)plume[2];
            int g=Array.FindIndex(before,b=>b.Distance(x,z)<=25);
            if(g<0) { smoke.RemoveAt(i); continue; } // 原营垒的炊烟
            plume[0]=x+shifts[g].X; plume[2]=z+shifts[g].Y;
        }
        if (fort != null) j["forts"][0]["name"] = d["ft"][0][5].DeepClone();
        byte[] Structures(int lod)
        {
            var meshes = RMesh.Split(view.Get("H" + lod)); var keep = new List<RMesh>(); var parts = new JsonArray();
            int i = 0;
            foreach (var row in v["parts"+lod].AsArray())
            {
                var m = meshes[i++]; int rec = (int)row[0];
                if (rec < 0 || rec>=v["recs"].AsArray().Count) continue;
                m.Min[0] += offsets[rec].X; m.Min[2] += offsets[rec].Y;
                keep.Add(m); parts.Add(row.DeepClone());
            }
            v["parts"+lod] = parts; return RMesh.Join(keep);
        }

        // 草原帐篷落在起伏的坡地上，按各帐外沿接坡，避免把整圈山地削平。
        var tents=style=="step" ? source.Houses.Select(h=>(X:h.X+offsets[h.Rec].X,Z:h.Z+offsets[h.Rec].Y,h.R)).ToArray() : [];
        // 河岸与河床共用同一条中线。浅滩处抬高河底，两侧渐变到深水。
        float Height(float x, float z)
        {
            float y = 2.3f + Ripples(x + seed,z) + .19f*Ripples(x*3,z*3);
            foreach (var h in hills) y += h.Rise(x,z);
            float far = S(710,1650,Max(Abs(x),Abs(z)));
            y += far * (26 + 31*Ripples(x*.24f,z*.24f));
            for (int g = 0; g < villages.Length; g++)
            {
                float u = villages[g].Distance(x,z);
                if(tents.Length>0)
                {
                    if(u>=100) continue;
                    float near=tents.Min(h=>Sqrt(Sq(x-h.X)+Sq(z-h.Z))-h.R);
                    y+=S(96,6,near)*(source.Bare(x-shifts[g].X,z-shifts[g].Y)-y);
                    continue;
                }
                if (u < 56) y += S(56,24,u) * (source.Bare(x-shifts[g].X,z-shifts[g].Y)-y);
            }
            if (fort != null) y += S(78,44,Max(Abs(x-fort.X),Abs(z-fort.Z))) * (source.Bare(x,z)-y);
            var o = Nearest(x,z); float bank = o.Bank;
            float beach=Coast(x,z);
            if (beach<36)
            {
                float sea=beach<0 ? Max(-13,beach*.16f) : beach*.08f;
                y=sea+S(0,36,beach)*(y-sea);
                if(beach<0) return y;
            }
            if (bank >= 33) return y; // 超出河网索引时距离是 1e9，不能参与高程插值
            float depth = .43f + (o.Deep ? 1.47f*(o.Main ? S(span/2,span/2+16,Abs(o.Along-crossing)) : 1) : 0);
            float bed = bank <= 0 ? -depth*S(0,-o.Half*.64f,bank) : bank*.11f;
            return bed + S(0,33,bank)*(y-bed);
        }
        var hgt = new float[H*H];
        for (int k=0;k<hgt.Length;k++) hgt[k] = Height(LandData.Axis[k%H],LandData.Axis[k/H]);
        float lo = hgt.Min(), hi = hgt.Max(); j["lo"]=lo; j["hi"]=hi;
        var hq = hgt.Select(y => (ushort)Round((y-lo)/(hi-lo)*65535)).ToArray();

        var water = new short[N*N]; var road = new short[N*N]; var forest = new short[N*N]; var yard = new short[N*N];
        var marsh = new short[N*N]; var brush = new byte[N*N]; var gc = new byte[N*N]; var crop = new byte[N*N];
        var trees = new List<Plant>(); var bushes = new List<Plant>(); var trunks = new List<float>();
        var codes = source.Species.Select((sp,i) => (sp,i)).ToDictionary(q => q.sp,q => (byte)q.i);
        var houses = source.Houses.Select(b => (X:b.X + offsets[b.Rec].X,Z:b.Z + offsets[b.Rec].Y,b.R)).ToArray();
        float field = (float)d["fl"];
        for (int k=0;k<gc.Length;k++)
        {
            float x=k%N*4-698, z=k/N*4-698, wiggle=7*Ripples(x,z)+3*Ripples(x*3,z*3);
            float rd = roads.Min(l => l.At(x,z).D)-2.4f;
            var o=Nearest(x,z); float beach=Coast(x,z), bank=Min(o.Bank,beach); bool ford=o.Main && Abs(o.Along-crossing)<span/2;
            float by=houses.Min(h => Sqrt(Sq(h.X-x)+Sq(h.Z-z))-h.R);
            float compound=fort==null? 999 : Max(Abs(x-fort.X)-fort.W/2,Abs(z-fort.Z)-fort.D/2);
            float area=Min(compound,by-4);
            float wet=bogs.Min(b=>b.Distance(x,z))+wiggle;
            var wood=woods.MinBy(p=>p.Distance(x,z));
            float edge=Max(wood.Distance(x,z)+wiggle,Max(-area+2,Max(-rd+1,-bank+2)));
            float scrub=shrubs.Min(b=>b.Distance(x,z))+wiggle;
            water[k]=Dist(bank); road[k]=Dist(rd); forest[k]=Dist(edge); yard[k]=Dist(area); marsh[k]=Dist(wet);
            int c=bank<0 ? (beach<0 || o.Deep && !ford ? 4 : 3) : by<0 ? 8 : area<0 ? 11 : rd<0 ? 6 : wet<0 ? 5 : edge<0 ? 1 : scrub<0 ? 2 : 0;
            gc[k]=(byte)c;
            if (c==0 && field>0 && Ripples(Floor(x/57)*37,Floor(z/71)*65) < field-.5f) crop[k]=(byte)Round((float)d["cr"][(int)Abs(Floor(x/57)+Floor(z/71)*3)%d["cr"].AsArray().Count][1]*100);
            if (c==2) brush[k]=(byte)(S(3,-7,scrub)*255);
            bool willow=bank>4 && bank<17 && !ford && beach>17;
            bool tree=c==1 ? rng.P(.27f) : (c==0 || c==5) && rng.P(willow ? .17f : .00035f);
            if (tree || c==2 && rng.P(.42f))
            {
                string sp = !tree ? (string)d["bs"] : willow && codes.ContainsKey("willow") ? "willow" : wood.Tree;
                float scale=rng.R(.74f,1.2f), tx=x+rng.Tri()*1.55f, tz=z+rng.Tri()*1.55f;
                (tree?trees:bushes).Add(new Plant(codes[sp],false,tx,tz,scale,rng.F()*C.TAU));
                if (tree) trunks.AddRange([tx,tz,source.Tall[sp]*.014f*scale]);
            }
        }
        static byte[] Plants(List<Plant> list)
        {
            using var s = new MemoryStream(); using var b = new BinaryWriter(s);
            foreach (var p in list) { b.Write((int)p.Sp); b.Write(p.X); b.Write(p.Z); b.Write(p.Scale); b.Write(p.Yaw); }
            return s.ToArray();
        }
        Pak.Write(target,Json(j),[
            new("HGT",Pak.Bytes(hq),2,H),new("GCOD",gc,0,N),new("CROP",crop,1,N),new("WATR",Pak.Bytes(water),2,N),
            new("TREE",Plants(trees)),new("BUSH",Plants(bushes)),new("TRNK",Pak.Bytes(trunks.ToArray())),new("ROCK",[])],9);
        byte[] near=Structures(0), farMesh=Structures(1);
        Pak.Write(Path.ChangeExtension(target,".view"),Json(v),[
            new("ROAD",Pak.Bytes(road),2,N),new("WOOD",Pak.Bytes(forest),2,N),new("BOG",Pak.Bytes(marsh),2,N),new("YARD",Pak.Bytes(yard),2,N),
            new("PAD",Pak.Bytes(Enumerable.Repeat((short)32000,N*N).ToArray()),2,N),new("BUSHC",brush,1,N),new("ROCKC",new byte[N*N],1,N),new("ICE",new byte[N*N],1,N),
            new("FART",view.Get("FART")),new("PLAN",Plan(gc,hgt,fort,trees,bushes,road,water,forest,marsh,style)),new("H0",near),new("H1",farMesh)],9);
        Console.WriteLine($"m{number} {name}  村舍 {houses.Length}，树 {trees.Count}，灌木 {bushes.Count}，高度 {lo:f1} 至 {hi:f1} 米");
    }

    // 俯视图与战场共用河岸、树林及村舍位置。田垄只做底纹，不作为障碍。
    static byte[] Plan(byte[] gc, float[] h, Fort fort, List<Plant> trees, List<Plant> bushes,
        short[] road, short[] water, short[] forest, short[] marsh, string style)
    {
        var pixels=new byte[P*P*4];
        static float Noise(float a, float b)
        {
            float s=Sin(a*12.99f + b*78.23f)*43758.54f;
            return s-Floor(s);
        }
        static Vector3 Tint(int c) => new(c>>16,(c>>8)&255,c&255);
        void Pixel(int i,Vector3 c)
        {
            c=Vector3.Clamp(c,Vector3.Zero,new Vector3(255));
            pixels[i]=(byte)c.X; pixels[i+1]=(byte)c.Y; pixels[i+2]=(byte)c.Z; pixels[i+3]=255;
        }
        for(int k=0;k<P*P;k++)
        {
            float x=(k%P+.5f)*1200/P-600,z=(k/P+.5f)*1200/P-600;
            int q=LandData.Cell(x,z), a=(int)Round(x/3)+257+((int)Round(z/3)+257)*H;
            float light=1 + Math.Clamp((h[a+4]-h[a-4]+h[a+4*H]-h[a-4*H])*.051f,-.31f,.29f);
            float u=(x+.13f*z+8*Sin(z*.009f))/112, v=(z-.13f*x+4*Sin(x*.013f))/91;
            float tone=Noise(Floor(u),Floor(v));
            float ridge=Min(Abs(u-Round(u)),Abs(v-Round(v)));
            float fleck=Noise(x,z)-.5f, ripple=Ripples(x*5,z*5);
            var color=Vector3.Lerp(Tint(0x9c9567),Tint(0xc8b58b),.53f+.21f*Ripples(x,z)+.25f*ripple);
            if(style=="dry") color=Vector3.Lerp(Tint(0xbb925f),Tint(0xe8d4ab),.62f+.26f*Ripples(x,z)+.21f*ripple);
            if(style=="step") color=Vector3.Lerp(Tint(0x737445),Tint(0xb8aa80),.66f+.27f*Ripples(x,z)+.18f*ripple);
            if(style=="jp") color=Vector3.Lerp(Tint(0x7e8a47),Tint(0xc2b883),.46f+.21f*Ripples(x,z)+.25f*ripple);
            if(tone>(style switch { "step"=>1f,"dry"=>.88f,"jp"=>.63f,_=>.41f }))
            {
                color=Vector3.Lerp(Tint(0x9f935e),Tint(0xe1c48d),(tone-.41f)*1.7f);
                color*=.89f+.11f*S(0,.025f,ridge)+.018f*Sin(v*160);
            }
            float fuzz=ripple*12 + fleck*6;
            color=Vector3.Lerp(color,Tint(0x767449),S(12,-16,marsh[q]/800f + fuzz));
            color=Vector3.Lerp(color,Tint(0x536238),S(12,-14,forest[q]/800f + fuzz));
            if(gc[q]==2) color=Vector3.Lerp(color,Tint(0x898c4f),.59f+.25f*ripple);
            if(gc[q]==11) color=Vector3.Lerp(color,Tint(0xb69778),.38f);
            color=Vector3.Lerp(color,Tint(0xe8d3ae),S(3,-1,road[q]/800f));
            float bank=water[q]/800f;
            color=Vector3.Lerp(color,Tint(0xd3bf8b),S(9,1,bank+fuzz*.2f));
            if(bank<0) color=Vector3.Lerp(Tint(0x425e66),Tint(0x739093),gc[q]==3?.65f:.22f*S(-9,0,bank));
            if(style=="jp" && z< -456)
            {
                float waves=Sin(z*1.5f+Sin(.1f*x)+.5f*Ripples(x,z));
                color=Vector3.Lerp(color,Tint(0xdac38a),S(29,5,bank));
                var sea=Vector3.Lerp(Tint(0x34556a),Tint(0x789a94),S(-39,0,bank));
                sea+=new Vector3(4*waves+9*ripple+fuzz*.26f+47*S(5,0,Abs(bank+3+waves)));
                color=Vector3.Lerp(color,sea,S(2,-3,bank+fuzz*.19f));
            }
            if(gc[q]==8) color=Tint(0x72553e);
            if(fort!=null)
            {
                float d=Max(Abs(x-fort.X)-fort.W/2,Abs(z-fort.Z)-fort.D/2);
                if(d<0) color=Tint(0xc6a27c);
                if(Abs(d)<2.2f) color=Tint(0x67402a);
            }
            Pixel(4*k,color*(light+.047f*ripple+.083f*fleck+.022f*Ripples(x*11,z*11)));
        }
        void Dot(float x,float z,float radius,Vector3 color,float opacity)
        {
            for(int i=(int)x-3;i<=(int)x+3;i++) for(int j=(int)z-3;j<=(int)z+3;j++)
            {
                if(i<0 || i>=P || j<0 || j>=P) continue;
                int b=4*(j*P+i); float t=S(radius+.5f,radius-.45f,Sqrt(Sq(x-i)+Sq(z-j)));
                if(t>0) Pixel(b,Vector3.Lerp(new Vector3(pixels[b],pixels[b+1],pixels[b+2]),color,t*opacity));
            }
        }
        foreach (var group in new[]{bushes,trees})
        {
            bool tall=group==trees;
            foreach(var p in group)
            {
                float x=(p.X+600)*P/1200, z=(p.Z+600)*P/1200, r=p.Scale*(tall?1.12f:.67f);
                float tint=Noise(p.X,p.Z);
                if(tall) Dot(x+r*.65f,z+r*.88f,r*1.1f,Tint(0x352f1d),.52f);
                Dot(x,z,r,Vector3.Lerp(Tint(0x2f4a24),Tint(0x74814b),tint),tall?.9f:.53f);
                if(tall) Dot(x-.4f,z-.5f,r*.48f,Tint(0xb3b972),.34f);
            }
        }
        return pixels;
    }
}
