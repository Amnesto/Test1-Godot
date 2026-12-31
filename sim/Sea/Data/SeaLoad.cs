using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Era.Sim.Sea;

// 把 data/sea（网页版导出的船型、国家、海图）和 phys/sea（真实的炮、弹、钢、船）读成 SeaDb 的数组。
// 单位在这里换好：表里是毫米、吨、节、度、千米，出去的是合同写的那些
public sealed partial class SeaDb
{
    static float Rad(float deg) => deg * C.PI / 180; static float Ms(float knot) => knot * SeaC.Knot;
    static JsonElement Doc(string dir, string f) { using var j = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, "sea", f))); return j.RootElement.Clone(); }
    static IEnumerable<JsonProperty> Rows(JsonElement doc) => doc.GetProperty("rows").EnumerateObject();
    // 出处的短写法：nw:网页 → NavWeaps；通；估…。没有核对过的老实写“未逐条核对”
    static string Src(JsonElement e) { string s = J.S(e, "src"); bool ok = J.B(e, "ok"); if (string.IsNullOrEmpty(s)) return s; if (s.StartsWith("nw:")) { int i = s.IndexOf('；'); string page = i < 0 ? s[3..] : s[3..i], rest = i < 0 ? "" : s[i..]; return (ok ? $"NavWeaps 网页 {page}（查过）" : $"通行资料（同 NavWeaps {page} 那门炮），未逐条核对") + rest; } if (s.StartsWith("wk:")) { int i = s.IndexOf('；'); return (ok ? $"维基百科 {(i < 0 ? s[3..] : s[3..i])}（查过）" : $"通行资料（同维基百科 {(i < 0 ? s[3..] : s[3..i])}），未逐条核对") + (i < 0 ? "" : s[i..]); } return s == "通" || s.StartsWith("通；") ? "通行资料，未逐条核对" + s[1..] : s.StartsWith("通：") ? "通行资料（" + s[2..] + "），未逐条核对" : s; }
    static float Tnt(JsonElement doc, JsonElement b) => b.ValueKind != JsonValueKind.Array ? 0 : b[0].GetSingle() * J.F(doc.GetProperty("expl"), b[1].GetString());

    partial void Load(ref bool done)
    {
        if (!File.Exists(Path.Combine(Paths.Data, "sea", "db.json")) || !File.Exists(Path.Combine(Paths.Phys, "sea", "ship.json"))) return;
        LoadSteel(Doc(Paths.Phys, "steel.json")); LoadGuns(Doc(Paths.Phys, "gun.json"), Doc(Paths.Phys, "ammo.json")); LoadUnder(); LoadMissiles(Doc(Paths.Phys, "missile.json")); LoadPlanes(Doc(Paths.Phys, "air.json"));
        Sensors = [.. Rows(Doc(Paths.Phys, "sensor.json")).Select(p => { var e = p.Value; return new SensorDef { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), K = Enum.Parse<SenseK>(J.S(e, "k")), Range = J.F(e, "r") * 1000, AirRange = J.F(e, "ar") * 1000, Passive = J.F(e, "pas") * 1000, Base = J.F(e, "base"), Err = J.F(e, "err"), Bear = Rad(J.F(e, "bear")), Period = J.F(e, "per", 1), MinSize = J.F(e, "min"), Night = J.B(e, "night"), Air = J.B(e, "air"), Sea = J.B(e, "sea") || J.S(e, "k") is "Eye" or "Optic" }; })];
        foreach (var q in Sensors) if (q.K is SenseK.Eye or SenseK.Optic) q.Air = true;
        var db = Doc(Paths.Data, "db.json"); LoadShips(db, Doc(Paths.Phys, "ship.json")); LoadNavies(db); LoadMaps(Doc(Paths.Data, "maps.json")); done = true;
    }

    void LoadSteel(JsonElement d) => Steels = [.. Rows(d).Select(p => { var e = p.Value; float k = J.F(e, "k", 1); return new SteelDef { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), K = k, S = MathF.Pow(k, 1.45f), Wood = J.B(e, "wood"), Face = J.B(e, "face"), OakA = J.F(e, "a"), OakB = J.F(e, "b") }; })];
    short SteelId(string key, string who) { int i = Array.FindIndex(Steels, q => q.Key == key); return i >= 0 ? (short)i : throw new Exception($"{who}：没有钢种 {key}"); }

    // ---------- 弹和炮 ----------
    readonly List<BurstDef> _bursts = []; readonly List<AmmoDef> _ammo = []; readonly List<ShellK> _shells = []; readonly Dictionary<string, short> _ammoId = [];
    short AddAmmo(AmmoDef a, ShellK k, BurstDef b) { if (b != null) { a.Burst = (short)(SeaC.AmmoBase + _bursts.Count); _bursts.Add(b); } short id = (short)(SeaC.AmmoBase + _ammo.Count); _ammo.Add(a); _shells.Add(k); _ammoId[a.Key] = id; return id; }
    // 一种弹炸开的样子：Ms 是弹壳重（弹重减装药）。破片数按破甲弹、半穿甲弹、高爆弹三类估：穿甲弹碎成几十到几百块大的，高爆弹几百到几千块小的
    static BurstDef MakeBurst(string key, float kg, float raw, float tnt, string cls, int set) { float ms = MathF.Max(.02f, kg - raw); float n = cls switch { "Ap" => 48 * MathF.Pow(ms, .3f), "Sap" => 144 * MathF.Pow(ms, .3f), "Shell" => 45 * MathF.Sqrt(ms), "Fire" => 6, "Aa" => 260 * MathF.Pow(ms, .6f), _ => 1500 * MathF.Pow(ms / 13, .6f) }; return new BurstDef { Key = key, W = MathF.Max(tnt, cls == "Fire" ? .02f : 0), NFrag = n, FragEff = cls == "Fire" ? .05f : .3f, Set = (byte)set, Fire = cls == "Fire" ? raw * 12 : cls == "Shell" ? raw * 3 : raw * 2 }; }

    void LoadGuns(JsonElement jg, JsonElement ja)
    {
        var tpl = ja.GetProperty("tpl"); var cal = Rows(jg).ToDictionary(p => p.Name, p => J.F(p.Value, "cal")); var black = Rows(jg).Where(p => J.B(p.Value, "bp")).Select(p => p.Name).ToHashSet();
        foreach (var p in Rows(ja))
        {
            var e = p.Value; string g = J.S(e, "g"), tn = J.S(e, "t"), src = Src(e); if (!tpl.TryGetProperty(tn, out var t)) throw new Exception($"弹 {p.Name}：没有模板 {tn}"); float mm = J.F(e, "d", g != null && cal.TryGetValue(g, out var c) ? c : 0), kg = J.F(e, "kg"); if (mm <= 0 || kg <= 0) throw new Exception($"弹 {p.Name} 没有直径或重量");
            var kind = Enum.Parse<Contact2>(J.S(t, "k")); var sk = Enum.Parse<ShellK>(J.S(t, "sk")); var shape = Enum.Parse<DragShape>(J.S(t, "s")); int balls = J.I(t, "balls"); if (shape == DragShape.Sphere && !(J.F(e, "d") > 0) && balls == 0) mm *= .955f; // 滑膛炮的弹比炮膛小一点（游隙）
            var a = new AmmoDef { Key = p.Name, Name = J.S(e, "name") ?? (g != null && Rows(jg).FirstOrDefault(q => q.Name == g) is { Name: not null } gn ? J.S(gn.Value, "name") + " " : "") + J.S(t, "n"), M = kg, DRef = mm * .001f, Dc = J.F(e, "dc", mm) * .001f, V0 = J.F(e, "v"), Shape = shape, Kind = kind, F = J.F(e, "F", J.F(t, "F", 1)), P0 = J.F(e, "P0"), Q = J.F(e, "q", J.F(t, "q")), TBreak = J.F(t, "tb", 99), Nx = J.F(t, "nx"), CosMin = J.F(t, "cm"), Graze = J.F(t, "gr"), Fuze = (byte)J.I(t, "fz"), FuzeT = J.F(t, "ft"), FuzeMm = J.F(t, "fm") * mm, Dive = J.F(t, "dive"), Sup = J.F(t, "sup"), Look = J.S(t, "look"), Tracer = J.B(t, "tr"), Smoke = g != null && black.Contains(g) };
            BurstDef b = null; if (balls > 0) { float bd = MathF.Cbrt(6 * kg / balls / (C.PI * 7200)); a.Dc = bd; a.DRef = bd * MathF.Sqrt(balls); b = new BurstDef { Key = p.Name, W = 0, BallN = balls, BallM = kg / balls, Cone = J.F(t, "cone") }; } else if (e.TryGetProperty("b", out var w) && w[0].GetSingle() > 0) b = MakeBurst(p.Name, kg, w[0].GetSingle(), Tnt(ja, w), J.S(t, "sk"), J.I(t, "set")); else if (sk == ShellK.Fire) b = MakeBurst(p.Name, kg, kg * .4f, 0, "Fire", 1);
            if (b == null) a.Fuze = 0; AddAmmo(a, sk, b); if (string.IsNullOrEmpty(src)) throw new Exception($"弹 {p.Name} 没写出处");
        }
        Guns = [.. Rows(jg).Select(p =>
        {
            var e = p.Value; string kind = J.S(e, "kind"); var el = J.Fs(e, "el"); float rpm = J.F(e, "rpm"), mm = J.F(e, "cal"); var sh = J.Ss(e, "sh"); bool smooth = sh.All(s => _ammo[_ammoId[s] - SeaC.AmmoBase].Shape is DragShape.Sphere or DragShape.Const), old = kind == "old", aa = p.Name.StartsWith("aa_");
            var (ve, di) = kind switch { "old" => (.03f, .012f), "lm" => (.03f, .012f), "sail" => (.015f, .008f), "in" => smooth ? (.015f, .008f) : (.008f, .003f), "bx" => (.005f, .0015f), "ww" => (.003f, .001f), "w2" => (.0025f, .0008f), _ => (.002f, .0007f) }; if (rpm > 0) { ve = MathF.Max(ve, .003f); di = p.Name is "aa_20m" or "aa_30r" ? .0015f : .0025f; }
            var roles = old ? Role.Ship | Role.Men : p.Name is "aa_20m" or "aa_30r" ? Role.Air | Role.Msl : aa ? Role.Air | Role.Ship : el[1] >= 70 ? Role.Ship | Role.Air : Role.Ship;
            return new SeaGun { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), Kind = kind, Black = J.B(e, "bp"), Cal = mm, Len = J.F(e, "len"), Mass = J.F(e, "t") * 1000, Shells = [.. sh.Select(s => _ammoId.TryGetValue(s, out short id) ? id : throw new Exception($"炮 {p.Name}：没有弹 {s}"))], Reload = rpm > 0 ? MathF.Max(1, 60 / rpm) : J.F(e, "re"), Rpm = rpm, V0Err = ve, Disp = di, ElMin = Rad(el[0]), ElMax = Rad(el[1]), Turn = Rad(J.F(e, "turn")), Elev = Rad(J.F(e, "elev")), Crew = J.I(e, "crew"), Rounds = J.I(e, "rounds"), Burst = 1, Rifled = !smooth, Quick = rpm > 0 || J.F(e, "re") <= 15 && !old, Old = old, Auto = rpm > 0, Roles = roles, Look = J.S(e, "look") ?? p.Name };
        })];
    }

    // ---------- 鱼雷、水雷、深弹 ----------
    void LoadUnder()
    {
        var t = Doc(Paths.Phys, "torp.json"); Torps = [.. Rows(t).Select(p => { var e = p.Value; Role ro = 0; foreach (string s in (J.S(e, "roles") ?? "Ship").Split(',')) ro |= Enum.Parse<Role>(s); return new TorpDef { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), W = Tnt(t, e.GetProperty("w")), Dia = J.F(e, "dia") * .001f, V = Ms(J.F(e, "kn")), Run = J.F(e, "run"), V2 = Ms(J.F(e, "kn2")), Run2 = J.F(e, "run2"), Depth = J.F(e, "depth", 3), Reli = J.F(e, "reli", .9f), Turn = Rad(J.F(e, "turn", 5)), Wake = J.B(e, "wake"), Homing = J.B(e, "home"), Wire = J.B(e, "wire"), Seek = J.F(e, "seek"), Fuze = (byte)J.I(e, "fuze", 1), Roles = ro }; })];
        var m = Doc(Paths.Phys, "mine.json"); Mines = [.. Rows(m).Select(p => { var e = p.Value; return new MineDef { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), W = Tnt(m, e.GetProperty("w")), Depth = J.F(e, "depth", 3), Reach = J.F(e, "reach", .6f), Reli = J.F(e, "reli", .85f), Fuze = (byte)J.I(e, "fuze", 1) }; })];
        var c = Doc(Paths.Phys, "charge.json"); Charges = [.. Rows(c).Select(p => { var e = p.Value; return new ChargeDef { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), W = Tnt(c, e.GetProperty("w")), Sink = J.F(e, "sink"), Range = J.F(e, "range"), Min = J.F(e, "min"), MaxDepth = J.F(e, "maxd"), Salvo = J.I(e, "salvo", 1), Gap = J.F(e, "gap", 1), Reload = J.F(e, "reload"), Contact = J.B(e, "contact"), Torp = J.S(e, "torp"), V = J.F(e, "v") }; })];
    }

    // ---------- 导弹 ----------
    void LoadMissiles(JsonElement d) => Msls = [.. Rows(d).Select(p =>
    {
        var e = p.Value; bool sam = J.B(e, "sam"), hit = !sam || J.B(e, "surf_hit"); var wh = e.GetProperty("wh"); float raw = wh[1].GetSingle(), tnt = raw * J.F(d.GetProperty("expl"), wh[2].GetString()), v = J.F(e, "v"), mass = J.F(e, "m"), dia = J.F(e, "dia", sam ? 340 : 400); string cls = sam ? "he" : wh[3].GetString(); short am = -1;
        if (hit) { float left = J.F(e, "hit", mass * .45f), dc = dia * .001f; am = AddAmmo(new AmmoDef { Key = "msl_" + p.Name, Name = J.S(e, "name") + "的战斗部", M = left, DRef = dc, Dc = dc * (cls == "hc" ? .9f : 1), F = 1.2f, V0 = v, Shape = DragShape.G1, Kind = Contact2.Shot, Q = cls switch { "sap" => 3, "hc" => 3.4f, _ => 4 }, TBreak = cls == "sap" ? .45f : .3f, Nx = 1.8f, CosMin = .1f, Fuze = (byte)(cls == "sap" ? 2 : 1), FuzeT = cls == "sap" ? .015f : .004f, FuzeMm = 5, Sup = 34, Look = "shell" }, cls == "sap" ? ShellK.Sap : ShellK.He, new BurstDef { Key = "msl_" + p.Name, W = tnt, NFrag = 1500 * MathF.Pow(MathF.Max(1, wh[0].GetSingle() - raw) / 13, .6f), FragEff = .3f, Set = (byte)(cls == "sap" ? 2 : 0), Fire = raw * 2 + left * .15f }); } // 剩下的燃料也会烧
        return new SeaMsl { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), V = v, Range = J.F(e, "r") * 1000, Min = J.F(e, "min") * 1000, W = tnt, Mass = mass, Hit = J.F(e, "hit", mass * .45f), Dia = dia * .001f, Rcs = J.F(e, "rcs", .1f), Burn = J.F(e, "burn", J.F(e, "r") * 1000 / v), Thrust = J.F(e, "thrust") > 0 ? J.F(e, "thrust") * 1000 : .5f * 1.225f * v * v * .3f * C.PI * .25f * dia * dia * 1e-6f, Turn = J.F(e, "turn", 8), Cruise = J.F(e, "cruise"), End = MathF.Max(0, J.F(e, "end")), Water = J.F(e, "end") < 0, Seek = J.F(e, "seek") * 1000, Cone = J.F(e, "cone", .6f), Reli = J.F(e, "reli", .85f), Decoy = J.F(e, "decoy", .3f), Hp = J.F(e, "hp", 1), Gap = J.F(e, "gap", 5), FloorY = J.F(e, "floor"), CeilY = J.F(e, "ceil", 20000), Pk = J.F(e, "pk", .5f), PkLow = J.F(e, "pkl", .4f), Ammo = am, Guide = (byte)J.I(e, "guide"), Surf = J.B(e, "surf"), Watch = J.B(e, "watch"), Mid = J.B(e, "mid"), Tail = J.B(e, "tail"), Sam = sam, Pop = J.B(e, "pop"), Look = J.S(e, "look") ?? p.Name };
    })];

    // ---------- 飞机 ----------
    void LoadPlanes(JsonElement d)
    {
        Planes = [.. Rows(d).Select(p =>
        {
            var e = p.Value; var bomb = J.E(e, "bomb"); var asm = J.E(e, "asm"); var aam = J.E(e, "aam"); byte roles = 0; foreach (var r in e.GetProperty("roles").EnumerateArray()) roles |= (byte)r.GetInt32(); short ba = -1; int nb = 1; float bw = 0; if (bomb.ValueKind == JsonValueKind.Array) { string k = bomb[0].GetString(); ba = _ammoId.TryGetValue(k, out short id) ? id : throw new Exception($"飞机 {p.Name}：没有炸弹 {k}"); nb = bomb[1].GetInt32(); bw = _ammo[ba - SeaC.AmmoBase].M * nb; }
            return new PlaneDef { Key = p.Name, Name = J.S(e, "name"), Src = Src(e), V = Ms(J.F(e, "kt")), VMax = Ms(J.F(e, "mx")), VStall = Ms(J.F(e, "st")), Climb = J.F(e, "cl"), Ceil = J.F(e, "ce"), Turn = Rad(J.F(e, "tn")), Fuel = J.F(e, "fuel") * 60, Mass = J.F(e, "m") * 1000, Hp = J.F(e, "hp", 1), Span = J.F(e, "span"), DeckLength = J.F(e, "len"), ParkedSpan = J.F(e, "fold"), Rcs = J.F(e, "rcs", 5), Bomb = bw, BombAmmo = ba, Bombs = nb, Radar = J.F(e, "radar") * 1000, DipSonar = J.F(e, "dip") * 1000, Crew = J.I(e, "crew", 1), Heli = J.B(e, "heli"), Jet = J.B(e, "jet"), Night = J.B(e, "night"), Vtol = J.B(e, "vtol") || J.B(e, "heli"), Roles = roles, Gun = J.S(e, "gun"), Torp = J.S(e, "torp"), NTorp = J.I(e, "nt", 1), Asm = asm.ValueKind == JsonValueKind.Array ? asm[0].GetString() : null, NAsm = asm.ValueKind == JsonValueKind.Array ? asm[1].GetInt32() : 0, Aam = aam.ValueKind == JsonValueKind.Array ? aam[0].GetString() : null, NAam = aam.ValueKind == JsonValueKind.Array ? aam[1].GetInt32() : 0, Aam2 = aam.ValueKind == JsonValueKind.Array && aam.GetArrayLength() > 3 ? aam[2].GetString() : null, NAam2 = aam.ValueKind == JsonValueKind.Array && aam.GetArrayLength() > 3 ? aam[3].GetInt32() : 0, Rearm = J.B(e, "heli") ? 1200 : J.B(e, "jet") ? 2700 : 2400, Look = J.S(e, "look") ?? p.Name };
        })]; Ammo = [.. _ammo]; Bursts = [.. _bursts]; Shells = [.. _shells]; // 飞机最后读，这时弹药表才齐（导弹战斗部也算弹）
    }
}
