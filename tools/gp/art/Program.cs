using System.Text.Json;
using System.Text.Json.Nodes;
using Era.Io;

Directory.SetCurrentDirectory(args[0]);
string only = args.ElementAtOrDefault(3) ?? "";
string era = only switch { "tyw" or "syw" or "nap"=>only, "pl" or "tm" or "tq"=>"tyw", "ss" or "sr"=>"syw", "no" or "ni"=>"nap", "em" or "hm" or "lm"=>only, "eb" or "et"=>"em", "hj" or "hk"=>"hm", "lt" or "lv"=>"lm", "rr"=>"rr", "re" or "rome" or "kingdoms"=>"re", _=>"gp" };
var keys = JsonNode.Parse(File.ReadAllText($"tools/{era}/spec.json"))["kinds"].AsObject();
if (era == "gp")
    foreach (string name in new[] { "gk_hop", "gk_arc", "gk_ekd", "gk_pel", "gk_gen" })
        keys[name] = new JsonObject { ["as"] = name };
if (era == "re") {
    keys["ri_mar"] = new JsonObject { ["as"]="ro_pri" };
    foreach (string name in new[] { "ri_arc", "ri_aux", "ri_pra" })
        keys[name] = new JsonObject { ["as"]=name };
}
bool powder = era is "tyw" or "syw" or "nap";
bool medieval = era is "em" or "hm" or "lm";
var plan = keys.Where(k => only switch {
    "em" or "hm" or "lm" or "tyw" or "syw" or "nap" => true,
    "greek" => Model.Infantry(k.Key), "generals" => Model.Strategos(k.Key),
    "rr" => k.Key[..2] is "rc" or "rh", "rome" => k.Key.StartsWith("ri_"),
    "kingdoms" => k.Key[..2] is "rw" or "rl" or "rd", "re" => true, _ => k.Key.StartsWith(only)
}).ToDictionary(k=>k.Key,k=>k.Key switch {
    "no_sip" => "ep_garr", // 无马铠的布衣枪骑
    "no_lev" => "ep_guer", // 燧发枪，另配头巾
    "hk_ha" => "jn_cav", // 保留日本骑手和鞍具，下面换和弓和骑射骨架。
    "eb_cat" => "mo_lan", // 甲骑用带马铠的长槊骨架。
    _ => (string)k.Value["as"]
});
if (args[2]=="plan") {
    File.WriteAllBytes(Path.Combine(args[1],"plan.json"), JsonSerializer.SerializeToUtf8Bytes(plan));
    return;
}
Parallel.ForEach(plan,
    new ParallelOptions { MaxDegreeOfParallelism = 4 }, kv =>
{
    string key = kv.Key, src = kv.Value, tmp = args[1] + "/";
    if (key == src && !File.Exists($"tools/gp/base/units/{key}.u")) throw new InvalidDataException(key);
    byte[] Read(string dir, string name) => File.ReadAllBytes($"data/{dir}/{name}.u");
    // 原兵模与成品分开，防止下次生成时重复叠加头盔和甲片。
    byte[] Source(string dir) {
        string path = $"tools/gp/base/{dir}/{src}.u";
        return File.Exists(path) ? File.ReadAllBytes(path) : Read(dir, src);
    }
    var raw = Source("units");
    var h = JsonNode.Parse(raw.AsSpan(8, BitConverter.ToInt32(raw, 4)));
    var unit = new Model(key, src, h);
    if (key is "hk_ha" or "hk_spr" or "hk_gen" or "hk_cav") h["meta"]["sk"]=JsonNode.Parse("[0.49,0.27,0.15]");
    if (key=="hk_ha") { h["set"]="hbw"; h["meta"]["bones"]=46; }
    if (args[2] == "paint")
    {
        byte[] rgba = File.ReadAllBytes(tmp + src + ".rgba");
        int w = (int)h["size"][0], height = (int)h["size"][1];
        if (rgba.Length != w * height * 4) throw new InvalidDataException(key);
        if (key=="ri_pra") Model.Mail(rgba,File.ReadAllBytes(tmp+"ro_pri.rgba"),w);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < w; x++)
                unit.Tint(rgba, (x + y * w)*4, (x + .5f)/w, (y + .5f)/height);
        File.WriteAllBytes(tmp + key + ".out", rgba);
        return;
    }
    if (args[2] != "pack") throw new InvalidDataException(args[2]);
    var f = UnitFile.Read(raw);
    string donor = key switch { "hk_ha"=>"jn_yumi", "no_jan"=>"fr_line", "pl_hus"=>"mi_cav", _=>null };
    var gear = donor!=null ? UnitFile.Read(Read("units",donor)) : null;
    if (gear!=null) UnitFile.Read(Read("fine",donor),gear);
    UnitFile.Read(Source("fine"), f);
    byte[] header = JsonSerializer.SerializeToUtf8Bytes(h);
    foreach (string folder in new[]{"units", "fine"})
    {
        var parts = new List<(string, byte[])>();
        foreach (var (k,m) in f.Tiers)
        {
            if ((k == "k1") != (folder == "fine")) continue;
            if (key != src || era=="re") unit.Paint(m);
            if (Model.Infantry(key)) unit.Outfit(m);
            else if (Model.Strategos(key)) unit.OfficerHelm(m);
            else if (era=="re") unit.Empire(m);
            else if (medieval) unit.Medieval(m, gear?.Tiers[k]);
            else if (powder) unit.Powder(m, gear?.Tiers[k]);
            parts.Add((k, MeshCodec.Encode(m, 5)));
        }
        if (folder == "units") {
            parts.Add(("c",key == src && era!="re" ? f.Color : File.ReadAllBytes(tmp + key + ".webp")));
            parts.Add(("n", key is "ri_pra" or "eb_spr" or "pl_hus" or "hk_ha" or "hk_spr" or "hk_gen" or "hk_cav" ? File.ReadAllBytes(tmp+key+".n") : f.Normal));
        }
        UnitFile.Write($"data/{folder}/{key}.u", header, parts);
    }
    var check = UnitFile.Read(Read("units", key));
    UnitFile.Read(Read("fine", key), check);
    if (check.K != key || check.Set != (key=="hk_ha" ? "hbw" : f.Set) || check.Tiers.Count != 6 || check.Color.Length < 1000 ||
        check.Bones != f.Bones + (key=="hk_ha" ? 1 : 0) || check.View != f.View || check.Big != f.Big) throw new InvalidDataException(key);
    foreach (var m in check.Tiers.Values) {
        if (m.I.Any(i => i < 0 || i >= m.Verts) || m.I.Length % 3 != 0 ||
            m.J.Any(j => j >= check.Bones)) throw new InvalidDataException(key+" "+m.Name);
    }
    Console.WriteLine($"{key} ← {src} | {check.Set} {check.Bones} 根骨骼 {check.Tiers.Count} 档，近景 {check.Tiers["k1"].Tris} 面");
});

sealed partial class Model
{
    // 队伍的主色、深色、镶边、上衣和下装。保留母本的分区透明度、纹理明暗和布料磨损。
    record Palette(int Main, int Dark, int Edge, string Shirts, string Pants);
    static readonly Dictionary<string,Palette> Colors = new()
    {
        ["pl"] = new(0x9d2537,0x402432,0xe6b956,"a3313b 823133 913c45 405476","452f32 433639 242c3e"),
        ["tq"] = new(0xc39932,0x283a55,0xecc766,"a07526 b7903f 364e76 86322c","23324b 313141 2c3951"),
        ["tm"] = new(0xa53024,0x293548,0xdcb257,"a12821 9a2820 7c231b 9a3220","293246 3c3530 493133"),
        ["sr"] = new(0x244a38,0x8e251e,0xe9bd6d,"244a38 234436","8e251e 8c2820"),
        ["ss"] = new(0xe3ddca,0x9c261a,0xe9b865,"dcd8c6 e7dfcb","d9d1ba d3d0ba"),
        ["no"] = new(0x1d6657,0x952222,0xe2b356,"2c5847 226254 405473 86312e 694534","243452 473233 40363b"),
        ["ni"] = new(0xc05b1a,0x84272c,0xebb656,"cd8136 ccbc94 a24226 ccc3a8 643132","412c2c e5d6b4 823c27"),
        ["eb"] = new(0x672453,0x391833,0xe8ba61,"61204f 70224e 834568 963f39 583559","403038 735332 432733 584e48"),
        ["et"] = new(0x2e6483,0x17334b,0xe6d29b,"24516e 486e88 26607a 475756 7b5639","362922 432c1f 41352a 26282e"),
        ["hj"] = new(0xad6022,0x331e18,0xe7b955,"774327 946523 9e5621 774a35 602d26","342c28 44261e 423b2e 302620"),
        ["hk"] = new(0x27375e,0x191927,0xecc37d,"364269 323457 38466c 594035 4b293a","313248 2c2937 3e3836 362c2c"),
        ["lt"] = new(0x117068,0x132e39,0xdfb15e,"196e6c 23615e 173b51 295a70 1c4649","493928 3a2d2f 34282b 24232f"),
        ["lv"] = new(0x971e1c,0x561a1b,0xe9b557,"98221b a93624 87251c a64a2f 9a3528","352025 433029 29343c 393c42"),
        ["gs"] = new(0x96251e,0x501821,0xd6a351,"ad3023 7d1d17 9a231d 862018 74271c","562725 352522 752f2a 853326"),
        ["gt"] = new(0x44447f,0x232345,0xe0c988,"414983 4a3e73 605683 394967 565182","242b4d 282638 503346 696359"),
        ["ri"] = new(0x922619,0x492322,0xeac675,"9f3022 a33828 882719 c2ab82","3b2a22 624234 963529"),
        ["rw"] = new(0x28456e,0x142332,0xeec67b,"234267 3c4e63 3a5477 223658 324f70","262c36 383430 293344 3a4457"),
        ["rl"] = new(0x982e26,0x42211d,0xf0be70,"862920 94241b 79332b b1412b 8a3028","4d3225 432824 392420 2e2724"),
        ["rd"] = new(0x1b5d51,0x142e29,0xf3cd79,"205747 285a54 244e3c 26695e 415f52","253c36 32423a 272b22 3c392b"),
        ["rc"] = new(0xa52c1c,0x381b17,0xeab558,"a8301e 711b12 8f2116 733327 9a4232","472b24 482623 2f1b18 5c281d"),
        ["rh"] = new(0x26282b,0xac3420,0xdfaa5c,"2a2824 343134 433634 3d4344 392b27","463d36 363333 292621 292e31"),
        ["gc"] = new(0x9f3024,0x261b1a,0xd89948,"95251b 782019 9b3927 482825 b4412b","362629 26201e 4c2c27 221d19"),
        ["gv"] = new(0xb47a33,0x46271c,0xe1bb72,"bf8f47 be8c47 a06a36 846038 9f773b","514233 382b1e 5f4231 554435"),
        ["gq"] = new(0x663463,0x2b202f,0xe1bf81,"733967 5d315f 713e66 805071 58305e","322938 493447 3c2732 54404a"),
        ["gm"] = new(0x197267,0x183d39,0xe0ae4d,"d9c9a0 c6b383 478478 d5c7ab 499081","146259 276357 244b48 d3be95")
    };
    readonly string id, nat;
    readonly bool horse, large, officer, shield, dye;
    readonly Palette p;
    public Model(string k, string src, JsonNode h)
    {
        id = k; nat = id[..2];
        if (k == src && nat!="ri") return;
        p = Colors[nat];
        horse = (int)h["cav"] == 1; large = (int)h["big"] == 1; officer = k.EndsWith("_gen");
        shield = k is "eb_spr" or "eb_cav" or "eb_gen" or "et_spr" or "hj_dao" or "lt_spr" or "lt_cav" || src is "gk_spa" or "gk_ekd" or "gk_hop" or "gk_pel" or "ca_ibe" or "ca_jav" or "zo_dun" or "gc_dun" or "ha_ji" or "ha_dao" or "qn_rui" or "ri_cav" or "ro_pri" or "pe_spa";
        if (k==src) return;
        h["k"] = id; h["meta"]["name"] = id;
        h["meta"]["as"] ??= src;
        if(nat=="ni") h["meta"]["sk"]=JsonNode.Parse("[0.36,0.166,0.083]");
        var d = h["meta"]["dye"]; dye = d != null;
        if (dye) {
            JsonNode List(string v) => JsonSerializer.SerializeToNode(v.Split(' ').Select(c => "#"+c));
            d["c"] = List(p.Shirts); d["t"] = List(p.Pants);
        }
    }

    // 盾面是独立的 UV 岛。双圈包边内的图案随兵种变化，金属钉与盾背皮带由原网格保留。
    int Badge(float x,float y)
    {
        float r = MathF.Sqrt(x*x + y*y), a = MathF.Atan2(y,x), u=MathF.Abs(x), v=MathF.Abs(y);
        const int ivory = 0xeed9aa;
        if (nat is "eb" or "et" or "hj" or "lt") return PaintedShield(x,y,r,a);
        if (nat is "gs" or "gt") {
            if (id == "gs_spa") {
                float d = Math.Abs(u-(y+.69f)*.475f);
                if (r>.899f || (y is >-.69f and <.53f && d<.070f)) return 0xdab06c;
                return 0x8c221a;
            }
            if (id == "gt_sac" && r<.8f) {
                float w=.052f+.104f*Math.Clamp((.16f-y)*2.1f,0,1);
                bool club = y is >-.61f and <.55f && (u<w || (y>.46f && u<.084f));
                return club ? 0xe5c88b : 0x20264b;
            }
            if (r > .94f) return 0xad8245;
            if (r > .895f || r is >.785f and <.81f) return p.Dark;
            if (r > .81f) return MathF.Cos(a*36) > .48f ? p.Edge : p.Main;
            if (nat == "gs") {
                bool lambda = y is >-.60f and <.42f && Math.Abs(u-(y+.59f)*.469f)<.099f;
                return lambda ? p.Main : 0xd3bb8b;
            }
            // 两侧开缺的椭圆盾作盾徽，中心做铜质盾钉。
            float oval = x*x*4 + y*y*2.3f, notch=(u-.525f)*(u-.525f)+y*y;
            if (r < .083f) return p.Edge;
            if (oval<1 && notch>.036f) {
                if (oval>.82f || notch<.057f || u<.024f) return ivory;
                if (v<.018f || r is >.124f and <.151f) return p.Edge;
                return p.Dark;
            }
            return p.Main;
        }
        if(nat == "gm") {
            if(r>.91f || r is >.75f and <.79f) return p.Edge;
            if(r<.13f) return 0xba8339;
            if(r<.2f || r>.79f) return p.Dark;
            if (r < .46f + .2f*MathF.Cos(8*a)) return r < .38f + .19f*MathF.Cos(8*a) ? ivory : p.Edge;
            return p.Main;
        }
        float border = MathF.Max(u,v);
        if (border>.925f) return p.Dark;
        if (border>.83f) return border>.865f ? p.Main : p.Edge;
        float motif = u + v*.75f;
        if (nat=="ri") {
            // 军团骑兵的椭圆盾以雷纹和羽翼区别于辅助队。共和末年的长盾沿用中脊。
            if (id=="ri_eq" && (r>.95f || r is >.85f and <.88f)) return p.Edge;
            if (u<.043f || id=="ri_mar" && r>.91f) return p.Dark;
            float slope = v+.37f*u;
            if (u>.1f && u<.715f && slope is >.28f and <.635f &&
                (int)(slope*32)%4<3 && u+v*.55f<.87f) return p.Edge;
            if (u+v<.18f || (u<.09f && v>.32f && v<.76f)) return ivory;
            return p.Main;
        }
        if (nat=="rw") {
            float arch = v+.52f*u;
            return u<.032f || arch is >.48f and <.531f || u+v<.127f ? p.Edge :
                arch is >.38f and <.62f || u+v<.29f ? p.Main : p.Dark;
        }
        if (nat=="rl") {
            float w=MathF.Abs(v-.46f+.35f*u-.118f*MathF.Sin(10*u));
            return w<.033f || u<.036f || v+u<.186f ? p.Edge : w<.14f || border>.76f ? p.Dark : p.Main;
        }
        if (nat=="rd") {
            float w = MathF.Abs(v-.33f-.105f*MathF.Sin(x*8));
            return w<.03f || u+v<.14f || v>.744f ? p.Edge : w<.125f || v>.64f ? p.Main : p.Dark;
        }
        if (nat=="rc") {
            float wing = MathF.Abs(v - (.07f + .49f*u + .105f*MathF.Sin(8*u)));
            if (wing<.032f || u<.026f || motif<.13f) return p.Edge;
            return wing<.115f || v+u<.31f ? p.Dark : p.Main;
        }
        if (nat=="rh") {
            float lozenge = MathF.Abs(u*1.3f + v - .67f);
            if (lozenge<.022f || u+v<.11f || u<.025f && v>.5f) return p.Edge;
            return lozenge<.113f || border>.76f || u+v<.26f ? p.Dark : p.Main;
        }
        if (nat=="gc") {
            float curl = MathF.Abs(v - (.3f + .16f*MathF.Sin(u*6)));
            if (curl<.033f || MathF.Abs(x)<.034f) return p.Edge;
            return curl<.157f || v+u<.215f ? p.Main : p.Dark;
        }
        if (nat=="gv") return motif is >.52f and <.57f || motif<.18f ? p.Edge : motif > .57f ? p.Dark : p.Main;
        return MathF.Abs(v-.15f*MathF.Cos(x*8)-.4f)<.024f || u<.025f ? p.Edge : v>.56f ? p.Dark : p.Main;
    }

    static void Set(byte[] c,int i,int tint,float shade) {
        c[i]=(byte)Math.Clamp((int)((tint>>16)*shade),0,255);
        c[i+1]=(byte)Math.Clamp((int)((tint>>8&255)*shade),0,255);
        c[i+2]=(byte)Math.Clamp((int)((tint&255)*shade),0,255);
    }
    public void Tint(byte[] c,int i,float x,float y)
    {
        if (nat == "gk") return;
        if (id is "ri_arc" or "ri_pra" or "ri_aux") {
            HelmetTint(c,i,x,y);
            return;
        }
        int r=c[i],g=c[i+1],b=c[i+2],hi=Math.Max(r,Math.Max(g,b));
        if (hi<18) return;
        if (horse) x*=2;
        if (nat is "pl" or "tm" or "tq" or "sr" or "ss" or "no" or "ni") {
            Uniform(c,i,x,y,hi);
            return;
        }
        if (nat=="gm" && !large && x>.835f && x<.985f && y>.411f && y<.451f) {
            int ink = x<.875f ? p.Main : x<.913f ? 0xe4d4b0 : x<.95f ? p.Edge : 0x135751;
            Set(c,i,ink,1); c[i+3]=dye?(byte)200:(byte)255;
            return;
        }
        if(shield && x>=.85f && x<=1 && y>=.6f && y<=.744f) {
            float u=(x-.925f)/.075f,v=(y-.672f)/.072f;
            float light = .99f-.07f*v + MathF.Sin(x*3200f+y*1123f)*.015f;
            Set(c,i,Badge(u,v),light); c[i+3]=dye?(byte)200:(byte)255;
            return;
        }
        if (nat is "eb" or "et" or "hj" or "hk" or "lt" or "lv") { Heraldry(c,i,x,y,hi); return; }
        if (nat=="ri") return;
        if (id == "gs_spa" && x is > .498f and < .706f && y is > .59f and < .75f) {
            float hem = Math.Abs(y - .729f);
            int linen = hem < .003f || hem is > .006f and < .0075f ? 0x77231a : 0xe3cda6;
            Set(c,i,linen,Math.Clamp(hi/143f,.55f,1.13f));
            return;
        }
        bool red = r > g*1.9f && r > b*1.45f;
        bool violet = b > g*1.36f && r > g*1.15f;
        bool blue = b > r*1.2f && b > g*1.12f;
        bool green = g > r*1.28f && g>b*1.1f;
        if (dye && Math.Abs(c[i+3]-200)>28) return;
        if (large) {
            if (id=="gm_ele") {
                if (x < .65f && y < .49f) return;
                float sx=(x-.63f)/.030f, sy=(y-.616f)/.069f;
                if (sx*sx+sy*sy<.84f) { Set(c,i,Badge(sx,sy),.94f); return; }
                if (x>.665f && y<.24f && hi>144 && hi<245 && Math.Abs(r-b)<32 && x<.82f)
                    { Set(c,i,p.Main,.1f+hi/220f); return; }
                if (red || violet || blue) Set(c,i,blue?p.Dark:p.Main,.15f+hi/134f);
                return;
            }
            if (id=="gm_ch" && ((x is >.165f and <.334f && y<.05f && r>b*1.15f) ||
                (x is >.50f and <.667f && y is >.499f and <.55f && r>g*1.28f))) {
                Set(c,i,p.Main,.1f+hi/145f); return;
            }
            if (x>.32f && y<(id=="gm_ch"?.50f:.51f)) return;
            if (red || violet || blue || green || id=="gm_ch" && r>g*1.46f && g>1.21f*b && x is >.33f and <.667f && y is >.495f and <.765f)
                Set(c,i,p.Main,.10f+hi/145f);
            return;
        }
        if (horse && x>1 && y<.56f) return;
        if (red || violet || blue || green) {
            bool cuff = y>.58f && y<.76f && x<.8f;
            Set(c,i,cuff?p.Dark:p.Main,.09f+hi/148f);
        }
    }
}
