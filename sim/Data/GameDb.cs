using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Era.Sim;

public enum Gen : byte { Classic, Ww1, Ww2, Cw60, Cw80, Modern00, Modern20 }    // 只给界面、指挥官和编制用，物理里不许看

public sealed class Era { public string Key, Name, Yr, Tip; public int I; public Gen Gen; public bool Modern => Gen != Gen.Classic; public JsonElement Raw; }
public sealed class Nation { public string Key, Name, Short; public float[] Rgb; public string[] Kinds, Gens, Eras; public JsonElement Raw; public string[] Names(string kind) => J.Strs(Raw.TryGetProperty("names", out var n) && n.TryGetProperty(kind, out var k) ? k : default); }

// 一个兵种。原来的字段都在，含义见 docs/spec/data.md 第 5 节；少用的字段从 Raw 里取
public sealed class Kind
{
    public string Id, Label, Tip, Nat, Card, Model, Set, Crew, Pilot, Tow, Proj, GunKey, ArmKey, Vh, Ac; public string[] Arms, Eras, Vs, Not, Sq; public int I; public Cls Cls; public Gen Gen; public JsonElement Raw;
    public int Men, Cost, Ranks, Fd, Skirm, Gr, Rg, Fst, Pil, Nb, Mn, Rk, Tubes, Nv; public float? W; public float Range, Reload, Acc, Atk, Def, Mor, Spd, RunK, Parr, Pbul, Pen, Plate, Hp, CrewAtk, Rel, Nsh, Jn, Near, R, Kp, Kg, Cal, Fill, Fe, Tf, Dud, Can, Su, Ns, Rc, Cn;
    public bool Pike, Sar, Spear, Lance, Wall, Shd, Steel, Acav, Fury, Stake, NoSq, Bolt, Walk, NoFlag, Scy, Chis, Mg, Mo, Lob, Bl, At, Aa, Rl, Hand, Aag, Ags, Sto, Snp, FoeV, Aam, Hill, Sm, Hel; public BigK Big; public string Msl, Q, Snd; public float Slow;
    public (float ball, float shell, float shr, float he) Mix; public float Ap;
    public float[] PenMm; public float Ht; public float[] Ph;         // PenMm [毫米, 衰减米]；Ph [千克, 口径米, 初速, 装药, 长弹]
    public bool Modern => Gen != Gen.Classic; public bool Horse => Cls == Cls.Cav && Big == BigK.No || Cls == Cls.Gen && !Walk && !Modern;
    public override string ToString() => Id + " " + Label;
}
public sealed class ArmDef { public string Key, Name, T, Snd, Msl, Aam; public float R, C, Ml, P, L, Q, Sp, Mv, Ap, Dm, Jam, Heat, V, Kg, Rad, Sd; public int Mag, Nb; public bool CanWalk; public JsonElement Raw; }
public sealed class GunDef { public string Key, Name; public float Cal, P0, Decay, V, Ht, Kg, R, Kp; public bool HasHe; }                       // Decay 无穷大：破甲弹
public sealed class VehGun { public char K; public string G, M, Sd; public float X, Y, Z, A, H, R, C, Q, Ap, Cn, Iv, Cal; public int Tur, Nb, N; public bool Tie, Still; public GunDef Gun; public JsonElement Raw; } // K：g 炮 m 机枪 r 导弹
public sealed class VehDef { public string Key, Name; public float Len, Wid, Hgt, V, Vr, Tr, Turn, Hp, Wt, Brk = 1, Fc = 1; public float[] Arm, Ah; public bool Trk, Whl, Ht, W2, Cw, Am, Blow; public int Crew, Nv, Stab, Cap; public VehGun[] W; public JsonElement Raw, Aa, Box, Lay; }
public sealed class AirDef { public string Model => J.S(Raw, "model") ?? Key; public string Key, Name; public JsonElement Raw, Box, Lay; public float V, Turn, Hp, Span, Len, Alt; public bool Hel, Jet, Big, Bm, Hv, Atk, Dive, Low, Nap, W2, Cw; public int Cap, Count; }
public sealed class MslDef { public string Key, Name, G, S; public float Ca, R0, R1, V, Pen, Kg, R, Sg, F, D; public bool Top, Asp; public float[] Pk; }

// 容错地从 JSON 里取值
public static class J
{
    public static float F(JsonElement e, string k, float d = 0) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v.ValueKind switch { JsonValueKind.Number => v.GetSingle(), JsonValueKind.True => 1, JsonValueKind.False => 0, _ => d } : d;
    public static int I(JsonElement e, string k, int d = 0) => (int)F(e, k, d);
    public static bool B(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && !(v.ValueKind is JsonValueKind.Null or JsonValueKind.False or JsonValueKind.Undefined || v.ValueKind == JsonValueKind.Number && v.GetDouble() == 0 || v.ValueKind == JsonValueKind.String && v.GetString() == "");
    public static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    public static string[] Strs(JsonElement v) => v.ValueKind == JsonValueKind.String ? [v.GetString()] : v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()).ToArray() : [];
    public static string[] Ss(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? Strs(v) : [];
    public static float[] Fs(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? Fs(v) : null;
    public static float[] Fs(JsonElement v) => v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number ? e.GetSingle() : 0).ToArray() : v.ValueKind == JsonValueKind.Number ? [v.GetSingle()] : null;
    public static JsonElement E(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v : default;
}

// 从网页版整理出来的全部表。只读，全程序共用一份
public sealed class GameDb
{
    public JsonElement Raw; public Era[] Eras; public readonly Dictionary<string, Era> Era = []; public Kind[] Kinds; public readonly Dictionary<string, Kind> Kind = []; public readonly Dictionary<string, Nation> Nat = []; public string[] NatOrder;
    public readonly Dictionary<string, ArmDef> Arm = []; public readonly Dictionary<string, GunDef> Gun = []; public readonly Dictionary<string, VehDef> Veh = []; public readonly Dictionary<string, AirDef> Air = []; public readonly Dictionary<string, MslDef> Msl = [];
    static GameDb _g; static readonly object _lk = new(); public static GameDb Get { get { lock (_lk) return _g ??= new GameDb(Path.Combine(Paths.Data, "db", "game.json")); } }
    public Era[] SeaEras { get; }

    public GameDb(string file)
    {
        Raw = JsonDocument.Parse(File.ReadAllBytes(file)).RootElement; var ord = J.E(Raw, "order"); int n = 0; Eras = J.Ss(ord, "era").Select(k => { var e = J.E(J.E(Raw, "ERA"), k); return new Era { Key = k, I = n++, Name = J.S(e, "name"), Yr = J.S(e, "yr"), Tip = J.S(e, "tip"), Raw = e, Gen = k switch { "ww" => Gen.Ww1, "w2" => Gen.Ww2, "c6" => Gen.Cw60, "c8" => Gen.Cw80, "m2" => Gen.Modern20, "m0" => Gen.Modern00, _ => Gen.Classic } }; }).ToArray(); foreach (var e in Eras) Era[e.Key] = e;
        SeaEras = Eras.Where(e => !J.B(e.Raw, "landOnly")).ToArray();
        NatOrder = J.Ss(ord, "nat"); foreach (var p in J.E(Raw, "NAT").EnumerateObject()) { var e = p.Value; Nat[p.Name] = new Nation { Key = p.Name, Name = J.S(e, "name"), Short = J.S(e, "short"), Rgb = J.Fs(e, "rgb"), Kinds = J.Ss(e, "kinds"), Gens = J.Ss(e, "gen"), Eras = J.Ss(e, "era"), Raw = e }; }
        foreach (var p in J.E(Raw, "GUN").EnumerateObject()) { var e = p.Value; var ap = J.Fs(e, "ap") ?? [0, 1]; var he = J.Fs(e, "he"); Gun[p.Name] = new GunDef { Key = p.Name, Name = J.S(e, "n"), Cal = J.F(e, "cal"), P0 = ap[0], Decay = ap.Length > 1 ? ap[1] > 1e8f ? float.PositiveInfinity : ap[1] : float.PositiveInfinity, V = J.F(e, "v"), Ht = J.F(e, "ht"), Kg = J.F(e, "kg"), R = J.F(e, "R"), Kp = J.F(e, "kp"), HasHe = he is { Length: > 1 } }; }
        foreach (var p in J.E(Raw, "ARM").EnumerateObject()) { var e = p.Value; Arm[p.Name] = new ArmDef { Key = p.Name, Name = J.S(e, "n"), T = J.S(e, "t"), Snd = J.S(e, "snd"), Msl = J.S(e, "msl"), Aam = J.S(e, "aam"), R = J.F(e, "r"), C = J.F(e, "c", 1), Ml = J.F(e, "ml"), P = J.F(e, "p"), L = J.F(e, "L", 1), Q = J.F(e, "q"), Sp = J.F(e, "sp"), Mv = J.F(e, "mv"), CanWalk = J.B(e, "mv"), Ap = J.F(e, "ap"), Dm = J.F(e, "dm"), Jam = J.F(e, "jam"), Heat = J.F(e, "heat"), V = J.F(e, "v"), Kg = J.F(e, "kg"), Rad = J.F(e, "R"), Sd = J.F(e, "sd"), Mag = J.I(e, "mag", 1), Nb = J.I(e, "nb", 1), Raw = e }; }
        foreach (var p in J.E(Raw, "ALIAS").EnumerateObject()) if (Arm.TryGetValue(p.Value.GetString(), out var a) && !Arm.ContainsKey(p.Name)) Arm[p.Name] = a;
        foreach (var p in J.E(Raw, "MSL").EnumerateObject()) { var e = p.Value; var r = J.Fs(e, "r") ?? [0, 0]; Msl[p.Name] = new MslDef { Key = p.Name, Name = J.S(e, "n"), G = J.S(e, "g"), S = J.S(e, "s"), Ca = J.F(e, "ca"), R0 = r.Length > 1 ? r[0] : 0, R1 = r[^1], V = J.F(e, "v"), Pen = J.F(e, "pen"), Kg = J.F(e, "kg"), R = J.F(e, "R"), Sg = J.F(e, "sg"), F = J.F(e, "f"), D = J.F(e, "d"), Top = J.B(e, "top"), Asp = J.B(e, "asp"), Pk = J.Fs(e, "pk") }; }
        foreach (var p in J.E(Raw, "VEH").EnumerateObject())
        {
            var e = p.Value; var g = J.E(e, "w"); Veh[p.Name] = new VehDef { Key = p.Name, Name = J.S(e, "n"), Len = J.F(e, "len"), Wid = J.F(e, "wid"), Hgt = J.F(e, "hgt"), Arm = J.Fs(e, "arm"), Ah = J.Fs(e, "ah"), V = J.F(e, "v"), Vr = J.F(e, "vr"), Tr = J.F(e, "tr"), Turn = J.F(e, "turn"), Hp = J.F(e, "hp"), Wt = J.F(e, "wt"), Brk = J.F(e, "brk", 1), Fc = J.F(e, "fc", 1), Trk = J.B(e, "trk"), Whl = J.B(e, "whl"), Ht = J.B(e, "ht"), W2 = J.B(e, "w2"), Cw = J.B(e, "cw"), Am = J.B(e, "am"), Blow = J.B(e, "blow"), Crew = J.I(e, "crew"), Nv = J.I(e, "nv"), Stab = J.I(e, "stab"), Cap = J.I(e, "cap"), Raw = e, Aa = J.E(e, "aa"), Box = J.E(J.E(Raw, "BOX"), p.Name), Lay = J.E(J.E(Raw, "LAY"), p.Name),
                W = g.ValueKind != JsonValueKind.Array ? [] : g.EnumerateArray().Select(w => { var q = J.Fs(w, "p") ?? [0, 1.5f, 0]; var o = new VehGun { K = J.S(w, "k") switch { "gun" => 'g', "msl" => 'r', _ => 'm' }, G = J.S(w, "g"), M = J.S(w, "m"), Sd = J.S(w, "sd"), X = q[0], Y = q[1], Z = q[2], A = J.F(w, "a"), H = J.F(w, "h", 3.2f), R = J.F(w, "r"), C = J.F(w, "c", 1), Q = J.F(w, "q", .15f), Ap = J.Fs(w, "ap") is { Length: > 0 } ap ? ap[0] : 0, Cn = J.F(w, "cn"), Iv = J.F(w, "iv"), Cal = J.F(w, "cal"), Tur = J.I(w, "tur"), Nb = J.I(w, "nb", 1), N = J.I(w, "n"), Tie = J.B(w, "tie"), Still = J.B(w, "still"), Raw = w }; if (o.G != null) Gun.TryGetValue(o.G, out o.Gun); return o; }).ToArray() };
        }
        foreach (var p in J.E(Raw, "AIR").EnumerateObject()) { var e = p.Value; Air[p.Name] = new AirDef { Key = p.Name, Name = J.S(e, "n"), Raw = e, Box = J.E(J.E(Raw, "AB"), p.Name), Lay = J.E(J.E(Raw, "LAYA"), p.Name), V = J.F(e, "v"), Turn = J.F(e, "turn"), Hp = J.F(e, "hp"), Span = J.F(e, "span"), Len = J.F(e, "len"), Alt = J.F(e, "alt"), Hel = J.B(e, "hel"), Jet = J.B(e, "jet"), Big = J.B(e, "big"), Bm = J.B(e, "bm"), Hv = J.B(e, "hv"), Atk = J.B(e, "atk"), Dive = J.B(e, "dive"), Low = J.B(e, "low"), Nap = J.B(e, "nap"), W2 = J.B(e, "w2"), Cw = J.B(e, "cw"), Cap = J.I(e, "cap"), Count = J.I(e, "ct") }; }
        var L = new List<Kind>(); var rs = J.E(Raw, "resolved"); foreach (var p in J.E(Raw, "KIND").EnumerateObject()) { var k = MakeKind(p.Name, p.Value, J.E(rs, p.Name)); k.I = L.Count; L.Add(k); Kind[k.Id] = k; } Kinds = L.ToArray();
    }

    static Kind MakeKind(string id, JsonElement e, JsonElement r)
    {
        bool gun = J.S(e, "cls") == "art", mod = J.B(e, "ww") || J.B(e, "w2") || J.B(e, "cw"); var am = J.E(e, "am"); var pen = J.E(e, "pen"); var tw = J.E(r, "tow"); var ma = J.E(r, "arms");
        var k = new Kind
        {
            Id = id, Raw = e, Label = J.S(e, "label"), Tip = J.S(e, "tip"), Nat = J.S(e, "nat"), Card = J.S(e, "cd"), Model = J.S(r, "model") ?? id, Set = J.S(r, "set") ?? J.S(e, "set") ?? "inf", Crew = J.S(r, "crew"), Pilot = J.S(r, "pilot"), Tow = tw.ValueKind == JsonValueKind.String ? tw.GetString() : null, Arms = J.Strs(ma), Proj = J.S(e, "proj"), GunKey = J.S(e, "gun"), ArmKey = J.S(e, "arm"), Vh = J.S(e, "vh"), Ac = J.S(e, "ac"), Eras = J.Ss(e, "eras"), Vs = J.Ss(e, "vs"), Not = J.Ss(e, "not"), Sq = J.Ss(e, "sq"),
            Cls = J.S(e, "cls") switch { "cav" => Cls.Cav, "art" => Cls.Art, "gen" => Cls.Gen, "veh" => Cls.Veh, "air" => Cls.Air, _ => Cls.Inf }, Gen = J.I(e, "cw") switch { 20 => Gen.Modern20, 10 => Gen.Modern00, 8 => Gen.Cw80, _ => J.B(e, "cw") ? Gen.Cw60 : J.B(e, "w2") ? Gen.Ww2 : J.B(e, "ww") ? Gen.Ww1 : Gen.Classic },
            Men = J.I(e, "n"), Cost = J.I(e, "cost"), Ranks = J.I(e, "ranks", 3), Fd = J.I(e, "fd"), Skirm = J.I(e, "skirm"), Gr = J.I(e, "gr"), Rg = J.I(e, "rg"), Fst = J.I(e, "fst"), Nv = J.I(e, "nv"), Pil = J.I(e, "pil"), Nb = J.I(e, "nb"), Mn = J.I(e, "mn"), Rk = J.I(e, "rk"), W = J.E(e, "w").ValueKind == JsonValueKind.Number ? J.F(e, "w") : null, Range = J.F(e, "range"), Reload = J.F(e, "reload"), Acc = J.F(e, "acc", 1), Atk = J.F(e, "atk", 1), Def = J.F(e, "def", 1), Mor = J.F(e, "mor", 80), Spd = J.F(e, "spd", 1), RunK = J.F(e, "run", 1), Parr = J.F(e, "parr", 1), Pbul = J.F(e, "pbul", 1), Pen = pen.ValueKind == JsonValueKind.Number ? pen.GetSingle() : 1, PenMm = pen.ValueKind == JsonValueKind.Array ? J.Fs(pen) : null, Plate = J.F(e, "plate", 1), Hp = J.F(e, "hp"), CrewAtk = J.F(e, "crew"), Rel = J.F(e, "rel"), Nsh = J.F(e, "nsh", 1), Jn = J.F(e, "jn"), Near = J.F(e, "near"),
            R = J.F(e, "R", mod ? 0 : 4.6f), Kp = J.F(e, "kp", mod ? 0 : .36f), Kg = J.F(e, "kg"), Cal = J.F(e, "cal"), Fill = J.F(e, "W"), Fe = J.F(e, "fe", 12), Tf = J.F(e, "tf"), Dud = J.F(e, "dud"), Can = J.F(e, "can", gun && !mod ? 175 : 0), Su = J.F(e, "su"), Ns = J.F(e, "ns"), Rc = J.F(e, "rc"), Cn = J.F(e, "cn"), Ap = J.F(e, "ap"), Ht = J.F(e, "ht"), Ph = J.Fs(e, "ph"), Slow = J.F(e, "slow", 1), Mix = am.ValueKind == JsonValueKind.Object ? (J.F(am, "ball"), J.F(am, "shell"), J.F(am, "shr"), J.F(am, "he")) : (1, 0, 0, 0), Msl = J.S(e, "msl"), Q = J.S(e, "q"), Snd = J.S(e, "snd"),
            Pike = J.B(e, "pike"), Sar = J.B(e, "sar"), Spear = J.B(e, "spear"), Lance = J.B(e, "lance"), Wall = J.B(e, "wall"), Shd = J.B(e, "shd"), Steel = J.B(e, "steel"), Acav = J.B(e, "acav"), Fury = J.B(e, "fury"), Stake = J.B(e, "stake"), NoSq = J.B(e, "nosq"), Bolt = J.B(e, "bolt"), Walk = J.B(e, "walk"), NoFlag = J.B(e, "noflag"), Scy = J.B(e, "scy"), Chis = J.B(e, "chis"), Mg = J.B(e, "mg"), Mo = J.B(e, "mo"), Lob = J.B(e, "lob"), Bl = J.B(e, "bl"), At = J.B(e, "at"), Aa = J.B(e, "aa"), Rl = J.B(e, "rl"), Hand = J.B(e, "hand"), Aag = J.B(e, "aag"), Ags = J.B(e, "ags"), Sto = J.B(e, "sto"), Snp = J.B(e, "snp"), FoeV = J.B(e, "foeV"), Aam = J.B(e, "aam"), Hill = J.B(e, "hill"), Sm = J.B(e, "sm"), Hel = J.B(e, "hel"),
            Big = J.S(e, "big") switch { "ele" => BigK.Elephant, "ch" => BigK.Chariot, _ => BigK.No }
        };
        return k;
    }

    // 夜视器材随观察者的装备走，车组与机组用所在平台的设备。
    public int NightOptic(Kind k)
    {
        if (k.Cls == Cls.Veh && k.Vh != null && Veh.TryGetValue(k.Vh, out var v)) return v.Nv;
        if (k.Cls == Cls.Air && k.Ac != null && Air.TryGetValue(k.Ac, out var a)) return J.I(a.Raw, "nv");
        return k.Nv;
    }

    // 这个国家在这个年代能买什么（大乱斗：不看对手，只看年代）
    public IEnumerable<Kind> KindsOf(string nat, string era, string foe = null) => Nat[nat].Kinds.Select(k => Kind.GetValueOrDefault(k)).Where(k => k != null && (k.Eras.Length == 0 || era == null || k.Eras.Contains(era)) && (foe == null || (k.Vs.Length == 0 || k.Vs.Contains(foe)) && !k.Not.Contains(foe)));
    public IEnumerable<Nation> Nations(string era) => NatOrder.Select(k => Nat[k]).Where(n => n.Eras.Contains(era));
}
