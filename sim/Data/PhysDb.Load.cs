using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Era.Sim;

// 一门炮能打的弹种
public enum Rd : byte { Ball, Shell, Shr, Can, He, Ap, Ht }
// 一门炮：每个弹种的弹药，没有就是 null。Cal 米；Sm 炮自己的散布弧度；Lob 曲射；Mortar 迫击炮；Gun 是 game.json 里的同名炮（可能没有）
public sealed class GunKit { public string Key, Name; public float Cal, Sm; public bool Lob, Mortar; public GunDef Gun; public readonly AmmoDef[] R = new AmmoDef[7]; public AmmoDef this[Rd r] => R[(int)r]; }
// 装在架子、车、飞机上的一件武器：Main 是默认的；By 按弹种各一件（只有弹药不同，好让 Phys.Expect 分别估计）；导弹看 Msl；机枪、机关炮的 Gun 是空的，By 里只有 He、Ap。CanR 霰弹从多远开始用
public sealed class Fit { public GunKit Gun; public WeaponDef Main; public readonly WeaponDef[] By = new WeaponDef[7]; public MslDef Msl; public bool Mg, InfiniteBelts; public float CanR; public WeaponDef this[Rd r] => By[(int)r]; }
// 一架飞机的武器。Guns：固定枪炮（机关炮带穿甲、榴弹两种）和门数；Door 直升机舱门机枪；Nose 炮塔机枪；Miss 导弹，后面是带几枚
public sealed class AirFit { public (WeaponDef Ap, WeaponDef He, int N)[] Guns = []; public WeaponDef Door, Nose; public AmmoDef Bomb, Bomb2, Rocket, Napalm; public int NBomb, NBomb2, NRocket; public (MslDef M, AmmoDef A, int N)[] Miss = []; }
// 要靠拟合定人的因素的武器：Web 是照网页版哪条公式，Nb 那边一次点射判定几回，Q 车载机枪的 q。见 bench physdbtest fit
public sealed record FitJob(string Key, WeaponDef W, string Web, ArmDef Arm, float Nb, float Q);      // 手里的武器 Nb 是一发抵网页版几发

// 读 phys/*.json，再和 game.json 的表对上。对不上的键全部记下来，最后一次报出来
public sealed partial class PhysDb
{
    public static bool NoFit;                                                         // 只有重新拟合时才设：这时 fit.json 可以缺
    public readonly Dictionary<string, GunKit> GunBy = []; public readonly Dictionary<string, ArmourSet> ArmourBy = [], BeastBy = []; public readonly Dictionary<string, ShieldDef> ShieldBy = []; public readonly List<FitJob> Jobs = [];
    readonly List<string> _bad = []; readonly List<AmmoDef> _la = []; readonly List<BurstDef> _lb = []; readonly List<WeaponDef> _lw = []; GameDb _db; JsonElement _tpl, _gun, _wep, _burst;
    readonly Dictionary<string, Fit> _art = [], _aa = [], _vaa = []; readonly Dictionary<string, Fit[]> _veh = []; readonly Dictionary<string, AirFit> _air = []; readonly Dictionary<string, AmmoDef> _msl = []; readonly Dictionary<WeaponDef, float> _minR = [];

    static JsonElement Doc(string f) { string p = Path.Combine(Paths.Phys, f); try { return JsonDocument.Parse(File.ReadAllBytes(p)).RootElement; } catch (JsonException e) { throw new InvalidDataException($"{p} 写错了：{e.Message}", e); } }
    // 一行加它的模板：行里没写的从模板取
    readonly struct Row(JsonElement a, JsonElement b = default) { public readonly JsonElement A = a; public float F(string k, float d = 0) => J.F(A, k, J.F(b, k, d)); public string S(string k) => J.S(A, k) ?? J.S(b, k); public bool B(string k) => A.ValueKind == JsonValueKind.Object && A.TryGetProperty(k, out _) ? J.B(A, k) : J.B(b, k); }
    void Bad(string s) => _bad.Add(s);
    static bool Real(JsonElement e) => e.ValueKind == JsonValueKind.Object;
    static IEnumerable<JsonProperty> Each(JsonElement e) => Real(e) ? e.EnumerateObject().Where(p => !p.Name.EndsWith("ote", StringComparison.Ordinal)) : [];   // note、xxxNote 是说明

    partial void Load(GameDb db)
    {
        _db = db; var am = Doc("ammo.json"); _gun = Doc("guns.json"); _wep = Doc("weapons.json"); var bu = Doc("bursts.json"); var me = Doc("melee.json"); var ar = Doc("armour.json"); var ki = Doc("kinds.json"); _tpl = J.E(am, "tpl"); _burst = J.E(db.Raw, "BURST");
        foreach (var p in Each(J.E(bu, "rows"))) { var r = new Row(p.Value); Add(new BurstDef { Key = p.Name, W = r.F("w"), NFrag = r.F("n"), FragEff = r.F("eff", .3f), Set = (byte)r.F("set"), BallN = r.F("balls"), BallM = r.F("ballKg"), Cone = r.F("cone"), Fire = r.F("fire") }); }
        foreach (var p in Each(J.E(am, "rows"))) Add(Round(p.Name, J.S(p.Value, "n") ?? p.Name, Tpl(p.Value, J.S(p.Value, "t"))));
        foreach (var p in Each(J.E(am, "bombs"))) { var v = J.Fs(p.Value); if (v is not { Length: 3 }) { Bad($"炸弹 {p.Name} 要写 [弹径, 当量, 破片数]"); continue; } string k = "bomb_" + p.Name; Add(new BurstDef { Key = k, W = v[1], NFrag = v[2], FragEff = .2f }); var a = Round(k, p.Name + " 公斤炸弹", new Row(default, J.E(_tpl, "bomb")), v[0], 0, float.Parse(p.Name), k); Add(a); }
        LoadArmour(ar); LoadMelee(me); LoadGuns(); LoadMissiles(); LoadHand(); LoadArms(); LoadThrown(); LoadArt(); LoadVehicles(); LoadAir(); LoadFit(); LoadFind(); LoadKinds(ki);
        foreach (var b in _lb) if (b.BallN > 0 && !AmmoBy.ContainsKey(BallKey(b))) Add(Ball(b));                       // 霰弹、榴霰弹撒出去的弹子也是一种弹。开战以后谁都不许再改这些表：几场仗会同时跑
        Ammo = [.. _la]; Bursts = [.. _lb]; Weapons = [.. _lw];
        if (_bad.Count > 0) throw new InvalidDataException($"phys 有 {_bad.Count} 处对不上：\n  " + string.Join("\n  ", _bad.Take(200)));
    }

    public static string BallKey(BurstDef b) => FormattableString.Invariant($"ball_{b.BallM * 1000:f1}g");
    public static AmmoDef Ball(BurstDef b) { bool fe = b.BallM >= .03f; float d = MathF.Cbrt(6 * b.BallM / (C.PI * (fe ? 7200 : 11000))); return new AmmoDef { Key = BallKey(b), Name = "弹子", M = b.BallM, DRef = d, F = 1, V0 = 350, Shape = DragShape.Sphere, Kind = Contact2.Ball, Dc = d, Q = fe ? 2.2f : 2.6f, AFlesh = 1.4f * C.PI * .25f * d * d, Sup = .3f, Look = "ball" }; }

    AmmoDef Add(AmmoDef a) { if (a == null) return null; if (!AmmoBy.TryAdd(a.Key, a)) { Bad($"弹药 {a.Key} 写了两次"); return AmmoBy[a.Key]; } a.Id = _la.Count; _la.Add(a); return a; }
    BurstDef Add(BurstDef b) { if (!BurstBy.TryAdd(b.Key, b)) { Bad($"爆炸 {b.Key} 写了两次"); return BurstBy[b.Key]; } b.Id = _lb.Count; _lb.Add(b); return b; }
    WeaponDef Add(WeaponDef w) { if (w.Ammo == null) return null; if (!WeaponBy.TryAdd(w.Key, w)) { Bad($"武器 {w.Key} 写了两次"); return WeaponBy[w.Key]; } w.Id = _lw.Count; _lw.Add(w); return w; }
    AmmoDef Am(string k, string who) { if (k != null && AmmoBy.TryGetValue(k, out var a)) return a; Bad($"{who} 用的弹药 {k ?? "（空）"} 不在 ammo.json 里"); return null; }
    Row Tpl(JsonElement e, string t) { var q = J.E(_tpl, t ?? ""); if (!Real(q)) Bad($"弹药模板 {t ?? "（空）"} 没有"); return new Row(e, q); }

    // 行 → 弹药。cal、p0、kg、burst 是行里没写时用的（毫米、毫米、公斤）
    AmmoDef Round(string key, string name, Row r, float cal = 0, float p0 = 0, float kg = 0, string burst = null)
    {
        float d = r.F("d", cal), dc = r.F("dc", d), m = r.F("m", kg), v = r.F("v"), ps = r.F("ps", 1); p0 = r.F("p0", p0); burst ??= r.S("b"); if (m <= 0 || d <= 0 || dc <= 0) { Bad($"弹药 {key} 缺质量或直径"); return null; }
        var a = new AmmoDef { Key = key, Name = name, M = m, DRef = d * .001f, Dc = dc * .001f, F = r.F("f", 1), V0 = v, Vc = r.F("vc"), TBreak = r.F("tb", 99), Cut = r.F("cut", 1), Fuze = (byte)r.F("fz"), Thrust = r.F("th"), BurnT = r.F("bt"), Sticks = r.B("st"), Smoke = r.B("sm"), Tracer = r.B("tr"), Sup = r.F("sup", 1), Look = r.S("look") };
        if (!Enum.TryParse(r.S("s"), out a.Shape)) Bad($"弹药 {key} 的阻力曲线 {r.S("s")} 不认识"); if (!Enum.TryParse(r.S("k"), out a.Kind)) Bad($"弹药 {key} 的类型 {r.S("k")} 不认识"); if (r.S("g") is { } g && !Enum.TryParse(g, out a.Guide)) Bad($"弹药 {key} 的制导 {g} 不认识");
        if (burst != null) { if (BurstBy.TryGetValue(burst, out var b)) a.Burst = (short)b.Id; else Bad($"弹药 {key} 的爆炸 {burst} 没有"); }
        // 有穿深的实心弹倒推形状系数，出膛时正好等于那个数。P0 一律换成打均质钢（S = 1）的毫米
        a.Q = r.F("q", 2.2f); a.P0 = p0; if (a.Kind == Contact2.Shot && p0 > 0) { a.Q = .5f * m * v * v / (Est.S0 * ps * MathF.Pow(a.Dc, 1.55f) * MathF.Pow(p0 * .001f, 1.45f)); a.P0 = p0 * MathF.Pow(ps, 1 / 1.45f); } if (a.Kind is Contact2.Rod or Contact2.Jet && p0 <= 0) Bad($"弹药 {key} 没有穿深");
        float am = r.F("am"); a.AFlesh = r.F("af", am > 0 ? am * Est.Area(a.Dc) : a.Kind switch { Contact2.Point => a.Dc * .025f, Contact2.Edge => a.Dc * .05f, _ => 1.4f * Est.Area(a.Dc) }); return a;
    }

    void LoadArmour(JsonElement ar)
    {
        var ms = J.E(ar, "mats"); string[] zs = ["head", "neck", "thorax", "abdomen", "arms", "legs"]; float[] share = [.065f, .025f, .18f, .17f, .17f, .39f]; int id = 0; var la = new List<ArmourSet>();
        void Sets(string table, Dictionary<string, ArmourSet> to, float skin)
        {
            foreach (var p in Each(J.E(ar, table)))
            {
                var s = new ArmourSet { Key = (skin > 2 ? "beast_" : "") + p.Name, Id = id++, Pad = J.F(p.Value, "pad") }; to[p.Name] = s; la.Add(s); string bs = J.S(p.Value, "base"); float wear = J.F(p.Value, "wear", J.F(ar, "wear", 1));
                for (int z = 0; z < 6; z++) { var e = J.E(p.Value, zs[z]); string m = e.ValueKind == JsonValueKind.Array ? e[0].GetString() : bs; var t = J.Fs(ms, m ?? ""); if (t is not { Length: >= 6 }) { Bad($"护甲 {p.Name} 的 {zs[z]} 用了没有的材料 {m}"); continue; } var q = J.Fs(ms, bs ?? ""); bool own = e.ValueKind == JsonValueKind.Array; s.P[z] = t[0]; s.E[z] = t[1]; s.B[z] = t[2]; s.F[z] = t[3]; s.DE[z] = t[5]; s.Cover[z] = own ? e[1].GetSingle() * wear : 1; s.CoverRear[z] = own ? e[2].GetSingle() * wear : 1; s.Kg += skin * share[z] * .5f * (s.Cover[z] + s.CoverRear[z]) * t[4]; }
            }
        }
        Sets("sets", ArmourBy, 1.75f); Sets("beasts", BeastBy, 5); Armours = [.. la];
        float hold = J.F(J.E(ar, "shields"), "hold", 1); var ls = new List<ShieldDef>(); foreach (var p in Each(J.E(J.E(ar, "shields"), "rows"))) { var v = J.Fs(p.Value); if (v.Length < 7) { Bad($"盾 {p.Name} 少了数字"); continue; } var s = new ShieldDef { Key = p.Name, Id = ls.Count, W = v[0] * hold, H = v[1] * hold, P = v[2], E = v[3], B = v[4], Kg = v[5], Cover = v[6] }; ls.Add(s); ShieldBy[p.Name] = s; } Shields = [.. ls];
        foreach (var p in Each(J.E(ar, "mounts"))) if (Enum.TryParse<Mount>(p.Name, out var m)) _mount[(int)m] = (J.F(p.Value, "mass"), J.F(p.Value, "r")); else Bad($"坐骑 {p.Name} 不认识");
    }
    readonly (float mass, float r)[] _mount = new (float, float)[5]; readonly Dictionary<string, string> _up = []; readonly List<(MeleeDef m, float w)> _ref = []; float _mbase = .15f;

    void LoadMelee(JsonElement me)
    {
        var l = new List<MeleeDef>(); _mbase = J.F(me, "base", .15f);
        foreach (var p in Each(J.E(me, "rows"))) { var r = new Row(p.Value); var m = new MeleeDef { Key = p.Name, Id = l.Count, Reach = r.F("r"), ReachMin = r.F("r0"), E = r.F("e"), EMax = r.F("emax"), FMax = r.F("fmax"), Dc = r.F("dc") * .001f, Q = r.F("q"), Cut = r.F("cut", 1), Cycle = r.F("c", 1.5f), Charge = r.B("chg"), FullReach = r.B("fullReach") }; if (!Enum.TryParse(r.S("k"), out m.Kind) || m.Dc <= 0 || m.E <= 0 || m.Q <= 0) Bad($"近战兵器 {p.Name} 写得不全"); l.Add(m); MeleeBy[p.Name] = m; if (r.S("up") is { } u) _up[p.Name] = u; }
        Melees = [.. l]; foreach (var (k, u) in _up) if (!MeleeBy.TryGetValue(u, out var m) || !m.Charge) Bad($"近战兵器 {k} 的冲锋那一下 {u} 没有"); foreach (var p in Each(J.E(me, "ref"))) if (MeleeBy.TryGetValue(p.Name, out var m)) _ref.Add((m, p.Value.GetSingle())); else Bad($"melee.json 的 ref 里 {p.Name} 没有");
    }

    void LoadGuns()
    {
        var art = J.E(_gun, "art"); var kindOf = new Dictionary<string, Kind>(); foreach (var p in Each(art)) if (_db.Kind.TryGetValue(p.Name, out var k)) kindOf.TryAdd(p.Value.GetString(), k); else Bad($"guns.json 的 art 里 {p.Name} 不是兵种"); var balls = J.E(_gun, "balls");
        foreach (var p in Each(J.E(_gun, "guns")))
        {
            string key = p.Name; var g = p.Value; var z = _db.Gun.GetValueOrDefault(key); float cal = J.F(g, "cal", z?.Cal ?? 0); var o = GunBy[key] = new GunKit { Key = key, Name = J.S(g, "n") ?? z?.Name ?? key, Cal = cal * .001f, Sm = J.F(g, "sm") * .001f, Lob = J.B(g, "lob"), Mortar = J.B(g, "mor"), Gun = z }; if (cal <= 0) { Bad($"炮 {key} 没有口径"); continue; }
            float Pen(JsonElement e, float d) { if (!J.B(e, "kindPen")) return d; if (kindOf.GetValueOrDefault(key)?.PenMm is { Length: > 0 } m) return m[0]; Bad($"炮 {key} 要从兵种取穿深，但是没有"); return d; }
            AmmoDef Make(string role, string tpl, string what, float d = 0, float p0 = 0, string burst = null) { var e = J.E(g, role); return Real(e) ? Add(Round($"{key}_{role}", o.Name + " " + what, Tpl(e, J.S(e, "k") == "Rod" ? "rod" : tpl), J.S(e, "k") == "Rod" ? J.F(e, "dc") : d > 0 ? d : cal, Pen(e, p0), 0, burst)) : null; }
            if (J.S(g, "ballKey") is { } bk) o.R[0] = Am(bk, $"炮 {key}"); else if (Real(J.E(g, "ball"))) { var e = J.E(g, "ball"); bool pb = J.B(e, "lead"); float d = 1000 * MathF.Cbrt(6 * J.F(e, "m") / (C.PI * (pb ? 11300 : 7100))); o.R[0] = Make("ball", pb ? "lead" : "iron", "实心弹", d); if (pb && o.R[0] != null) o.R[0].Sup = 10; }
            o.R[1] = Make("shell", "shell_bp", "爆炸弹"); if (Real(J.E(g, "shr"))) { var e = J.E(g, "shr"); string b = key + "_shr"; Add(new BurstDef { Key = b, W = .03f, NFrag = 10, FragEff = .3f, Set = 1, BallN = J.F(e, "n"), BallM = J.F(e, "bm"), Cone = .14f }); o.R[2] = Make("shr", "shell_bp", "榴霰弹", 0, 0, b); if (o.R[2] != null) o.R[2].Fuze = 3; }
            if (J.E(g, "can") is { ValueKind: JsonValueKind.Array } cn) { string bl = cn[0].GetString(); var q = J.Fs(balls, bl); int n = cn[1].GetInt32(); if (q is not { Length: 2 }) Bad($"炮 {key} 的霰弹弹丸 {bl} 没有"); else { var b = Add(new BurstDef { Key = key + "_can", BallN = n, BallM = q[0], Cone = cn[2].GetSingle() * .001f, FragEff = .3f }); o.R[3] = Add(new AmmoDef { Key = key + "_can", Name = o.Name + " 霰弹", M = n * q[0] * 1.15f, DRef = o.Cal, Dc = o.Cal, F = 1, V0 = q[1], Kind = Contact2.Ball, Q = 2.6f, AFlesh = Est.Area(o.Cal), Burst = (short)b.Id, Smoke = true, Sup = 1.5f, Look = "none" }); } }
            o.R[4] = J.S(g, "heKey") is { } hk ? Am(hk, $"炮 {key}") : Make("he", o.Mortar ? "mor" : "he", J.S(J.E(g, "he"), "b")?.StartsWith("hesh") == true ? "碎甲弹" : "榴弹"); bool same = J.B(g, "apIsHt");
            o.R[6] = Make("ht", "heat", "破甲弹", 0, z == null ? 0 : z.Ht > 0 ? z.Ht : z.P0); if (same) o.R[5] = o.R[6]; else if (Real(J.E(g, "ap"))) o.R[5] = z != null && float.IsInfinity(z.Decay) ? Make("ap", "heat", "破甲弹", 0, z.P0) : Make("ap", "ap", J.S(J.E(g, "ap"), "k") == "Rod" ? "脱壳穿甲弹" : "穿甲弹", 0, z?.P0 ?? 0);
            if (o.R.All(a => a == null)) Bad($"炮 {key} 一种弹都没有");
        }
        foreach (var k in _db.Gun.Keys) if (!GunBy.ContainsKey(k)) Bad($"game.json 的炮 {k} 在 guns.json 里没有");
    }

    void LoadMissiles()
    {
        var t = J.E(_gun, "msl"); foreach (var m in _db.Msl.Values)
        {
            var e = J.E(t, m.Key); if (e.ValueKind != JsonValueKind.Array) { Bad($"导弹 {m.Key} 在 guns.json 里没有"); continue; } bool sam = m.Pen <= 0; var a = Round("msl_" + m.Key, m.Name, new Row(default, J.E(_tpl, sam ? "sam" : "msl")), e[1].GetSingle(), m.Pen, e[0].GetSingle(), e[2].GetString()); if (a == null) continue;
            a.Guide = m.G switch { "mclos" => Guide.Mclos, "saclos" => Guide.Saclos, "las" => Guide.Laser, "fnf" => Guide.Fire, "ir" => Guide.Ir, "cmd" => Guide.Cmd, "fpv" => Guide.Fpv, _ => Guide.None }; if (a.Guide == Guide.None) Bad($"导弹 {m.Key} 的制导 {m.G} 不认识"); a.V0 = m.V; a.Thrust = Est.Kb(a) * a.M * m.V * m.V; a.BurnT = m.R1 / m.V * 1.1f; _msl[m.Key] = Add(a);     // 发动机刚好抵消阻力，按表里的速度匀速飞
        }
        foreach (var p in Each(t)) if (!_db.Msl.ContainsKey(p.Name)) Bad($"guns.json 的导弹 {p.Name} 在 game.json 里没有");
    }

    static WeaponDef Wp(string key, string name, AmmoDef a, Row r) => new() { Key = key, Name = name, Ammo = a, Range = r.F("R"), Cycle = r.F("c", 1), Reload = r.F("rl"), MagN = Math.Max(1, (int)r.F("mag", 1)), Per = Math.Max(1, (int)r.F("per", 1)), Sm = r.F("sm") * .001f, Sa = r.F("sa") * .001f, Su = r.F("su", .13f), Er = r.F("er"), WalkF = r.F("wf"), Noise = r.F("nz", 1), MuzzleY = r.F("my", 1.4f), MuzzleF = r.F("mf", .6f), High = r.B("hi"), Auto = r.B("au"), Clip = r.S("clip"), Sound = r.S("snd"), Pa = 1, Rpm = r.F("rpm") };
    int Salvo(string snd, int d) => snd != null && J.Fs(_burst, snd) is { Length: > 0 } b ? (int)b[0] : d; float Rate0(string snd) => snd != null && J.Fs(_burst, snd) is { Length: > 1 } b && b[1] > 0 ? 60 / b[1] : 520;

    void LoadHand() { foreach (var p in Each(J.E(_wep, "hand"))) { var r = new Row(p.Value); var w = Add(Wp(p.Name, r.S("n") ?? p.Name, Am(r.S("a"), $"武器 {p.Name}"), r)); if (w == null) continue; float r0 = r.F("rl0", w.Reload); _rl0[w] = r0; Jobs.Add(new(p.Name, w, r.S("web"), null, w.Reload / r0, 0)); } }
    readonly Dictionary<WeaponDef, float> _rl0 = [];                                                     // rl0：网页版给这类武器定的装填时间。真的射得更快的轻弓、投石索，每一发就按比例算得弱些，单位时间里一样

    // ARM 表的单兵武器。值取 game.json，弹药和枪的散布取 weapons.json；同一种枪不同国家用不同的弹时另起一件，键是 枪键.国家
    void LoadArms()
    {
        var t = J.E(_wep, "arm"); var df = J.E(_wep, "armDef"); var md = J.E(J.E(_wep, "gunDef"), "msl");
        foreach (var (key, a) in _db.Arm)
        {
            if (a.Key != key) continue; var e = J.E(t, key); if (!Real(e)) { Bad($"单兵武器 {key} 在 weapons.json 里没有"); continue; } if (J.B(e, "none")) continue; var d = J.E(df, a.Snd == "snp" ? "snp" : a.T ?? ""); if (!Real(d)) { Bad($"单兵武器 {key} 的类别 {a.T} 在 armDef 里没有"); continue; }
            void Put(string k, AmmoDef am)
            {
                var w = Wp(k, a.Name, am, new Row(e, d)); w.Range = a.R; w.Cycle = a.C; w.Reload = a.Ml; w.MagN = Math.Max(1, a.Mag); w.WalkF = a.Mv; w.Sound = a.Snd; w.Per0 = Salvo(a.Snd, 1); w.Per = (int)J.F(e, "per", a.T is "atl" or "flm" ? 1 : w.Per0); if (Add(w) == null) return; if (a.T == "lmg") { w.Cycle = J.F(e, "c", a.C); w.MagN = Math.Max(1, (int)J.F(e, "mag", w.MagN)); if (w.Rpm <= 0) w.Rpm = Rate0(a.Snd); w.Slow = (w.Cycle + w.Reload * 1.45f / w.MagN) / (a.C + a.Ml * 1.45f / Math.Max(1, a.Mag)); }
                if (a.T == "atl") { float sd = a.Sd > 0 ? a.Sd : .017f; w.Sa = .408f * sd; w.Er = .53f * sd; w.Sm = 0; } else if (w.Ammo.Guide != Guide.None) { } else if (new Row(e, d).S("web") == "arm") Jobs.Add(new(k, w, "arm", a, Math.Max(1, a.Nb) * w.Slow, a.Q)); else w.Sa = .02f;          // 火箭筒的散布已经包含人和弹
            }
            if (J.S(e, "msl") is { } mk) { if (!_msl.TryGetValue(mk, out var am)) { Bad($"单兵武器 {key} 的导弹 {mk} 没有"); continue; } var w = Wp(key, a.Name, am, new Row(e, md)); var m = _db.Msl[mk]; w.Range = m.R1; w.Cycle = a.C; w.Reload = a.Ml; w.Sound = a.Snd; w.Clip = "launcher"; w.MuzzleY = 1.5f; if (Add(w) != null) _minR[w] = m.R0; continue; }
            Put(key, Am(J.S(e, "a"), $"单兵武器 {key}")); foreach (var q in Each(J.E(e, "by"))) Put(key + "." + q.Name, Am(q.Value.GetString(), $"单兵武器 {key}.{q.Name}"));
        }
        foreach (var p in Each(t)) if (!_db.Arm.ContainsKey(p.Name)) Bad($"weapons.json 的单兵武器 {p.Name} 在 game.json 里没有");
    }

    void LoadThrown()
    {
        var df = J.E(_wep, "throwDef"); void Table(string raw, string mine, string pre, string sub)
        {
            // 枪榴弹：网页版落点横竖都偏 .408(2.2 + s·d) 米。高抛时仰角误差让远近偏 1.5 倍，所以除以 √1.5，散开的面积才一样。反坦克手榴弹表里射程超过 40 米的其实是枪榴弹（M9），平着打
            var t = J.E(_gun, mine); foreach (var p in Each(J.E(_db.Raw, raw)))
            {
                var e = sub == null ? p.Value : J.E(p.Value, sub); if (!Real(e)) continue; if (!t.TryGetProperty(p.Name, out var ak)) { Bad($"game.json {raw} 的 {p.Name} 在 guns.json 的 {mine} 里没有"); continue; } var w = Wp($"{pre}_{p.Name}", J.S(e, "n"), Am(ak.GetString(), $"{raw} {p.Name}"), new Row(J.E(df, pre))); var r = J.Fs(e, "r"); w.Range = r[^1]; w.Reload = J.F(e, "c", 2.5f); w.MagN = 1; w.Sound = J.S(e, "s") is { } sn ? sn : "throw";
                float sd = J.F(e, "sd"); bool far = pre == "vt" && w.Range > 40; if (far) { w.High = false; w.MuzzleY = 1.4f; w.Clip = "rifle"; } if (sd > 0) { w.Sa = .408f * sd; w.Er = .53f * sd; w.Sm = 0; } if (pre == "rg") { w.Sa = .333f * (J.F(e, "s", .028f) + 4.4f / w.Range); w.Er = w.Sm = 0; } if (Add(w) != null && r.Length > 1) _minR[w] = r[0];
            }
            foreach (var p in Each(t)) if (!Real(J.E(J.E(_db.Raw, raw), p.Name))) Bad($"guns.json {mine} 的 {p.Name} 在 game.json 里没有");
        }
        Table("HG", "hg", "hg", null); Table("HG", "vt", "vt", "vt"); Table("RG", "rg", "rg", null); Table("FST", "fst", "fst", null);
        var pz = Wp("pzf", "“铁拳”", Am(J.S(_gun, "pzf"), "铁拳"), new Row(J.E(df, "fst"))); pz.Range = 60; pz.Reload = 6; pz.Sa = .408f * .028f; pz.Er = .53f * .028f; pz.Sm = 0; pz.Sound = "baz"; Add(pz);
    }

    // 一件架设武器加上它各弹种的分身。he：榴弹、爆炸弹另给的瞄准误差。引擎里误差也加在仰角上，平射时落点会沿着地面散得很远，网页版只按比例散，所以要小得多，炸到的人数才一样。火箭弹没法减装药，高抛就打不了近处，一律平着打
    Fit Carry(string key, string name, GunKit g, Row def, float range, float reload, float y, Rd[] first, Action<WeaponDef> set = null)
    {
        var f = new Fit { Gun = g }; int main = -1; foreach (var r in first) if (main < 0 && g[r] != null) main = (int)r; for (int i = 0; i < 7; i++) if (g.R[i] is { } a) { var w = Wp(i == main ? key : key + "_" + ((Rd)i).ToString().ToLowerInvariant(), name, a, def); w.Range = range; w.Reload = reload; w.Sm = g.Sm; w.High = g.Lob && a.BurnT <= 0; if (y > 0) w.MuzzleY = y; if ((Rd)i is Rd.He or Rd.Shell && def.F("he") is > 0 and var s) w.Sa = s * .001f; w.Sound = "gun"; set?.Invoke(w); f.By[i] = Add(w); if (i == main) f.Main = w; } if (main < 0) Bad($"{key} 的炮 {g.Key} 没有合用的弹"); return f;
    }

    void LoadArt()
    {
        // 1914 年以前的机枪，网页版每打 1.85 秒就停 k.Reload 秒；我们按真的弹匣、弹带停，所以每次点射要折算，长时间平均才一样
        var map = J.E(_gun, "art"); var mg = J.E(_wep, "mgs"); var gd = J.E(_wep, "gunDef"); var used = new HashSet<string>();
        foreach (var k in _db.Kinds)
        {
            if (k.Cls != Cls.Art) continue; string gk = J.S(map, k.Id), key = "art_" + k.Id; if (gk != null) used.Add(k.Id);
            if (k.Msl != null) { if (!_msl.TryGetValue(k.Msl, out var am)) { Bad($"兵种 {k.Id} 的导弹 {k.Msl} 没有"); continue; } var m = _db.Msl[k.Msl]; var w = Wp(key, k.Label, am, new Row(J.E(gd, "msl"))); w.Range = m.R1; w.Reload = k.Reload; w.Sound = "msl"; Add(w); _minR[w] = m.R0; var f = _art[k.Id] = new Fit { Main = w, Msl = m }; f.By[(int)Rd.Ht] = w; continue; }
            if (gk != null && gk.StartsWith("mg:"))
            {
                var e = J.E(mg, gk[3..]); if (!Real(e)) { Bad($"兵种 {k.Id} 的机枪 {gk} 在 weapons.json 的 mgs 里没有"); continue; } var r = new Row(e, J.E(_wep, "mgDef")); string web = r.S("web"); var w = Wp("mg_" + k.Id, k.Label, Am(r.S("a"), $"机枪 {gk}"), r); w.Range = k.Range; w.Auto = true; if (web != "mg_old") { float c0 = MathF.Max(.5f, k.Reload); w.Cycle = r.F("c", c0); w.Per0 = Salvo(k.Snd, 5); w.Per = Math.Max(1, (int)r.F("per", w.Per0)); w.Sound = k.Snd ?? "hmg"; if (w.Rpm <= 0) w.Rpm = w.Per >= 7 ? 1200 : 600; w.Slow = (w.Cycle + w.Reload / w.MagN) / (c0 + 5.5f / 18); } else w.Cycle = 1.85f; if (web == "ags") w.Per = Math.Max(1, k.Nb); if (Add(w) == null) continue; // 机枪、自动榴弹发射器和高射炮共用点射代码，只有机枪的备用弹带不限量。
                var f = _art[k.Id] = new Fit { Main = w, Mg = true, InfiniteBelts = web is "mg" or "mg_old" && w.Ammo.DRef < .02f };
                if (web == "ags") { w.Sa = .003f; w.Clip = "mg"; } else if (web is "mg" or "mg_old") Jobs.Add(new(w.Key, w, web, null, web == "mg" ? Math.Max(1, k.Nb) * w.Slow : r.F("roll") * (1.85f + w.Reload / w.MagN) / (1.85f + k.Reload), 0)); bool he = w.Ammo.Key.EndsWith("_he"); f.By[(int)(he || web == "ags" ? Rd.He : Rd.Ap)] = w; if (he && AmmoBy.TryGetValue(w.Ammo.Key[..^3] + "_ap", out var ap)) f.By[(int)Rd.Ap] = Add(Twin(w, w.Key + "_ap", ap)); continue;
            }
            gk ??= k.Q; if (gk == null || !GunBy.TryGetValue(gk, out var g)) { Bad($"炮兵 {k.Id} 用的炮 {gk ?? "（空）"} 不在 guns.json 里"); continue; }
            string d = k.Modern ? k.Rk > 0 ? "rk" : g.Mortar ? "mor" : g.Lob ? "lob" : k.Rl ? "rl" : k.At ? "at" : k.Gen == Gen.Ww1 ? "ww1" : "field" : g.Lob ? "oldLob" : "old"; _art[k.Id] = Carry(key, k.Label, g, new Row(J.E(gd, d)), k.Range, k.Reload, 0, k.At ? [Rd.Ap, Rd.Ht, Rd.He] : [Rd.Ball, Rd.He, Rd.Shell, Rd.Shr, Rd.Ht], w => { if (k.Rk > 0) { w.MagN = k.Rk; w.Cycle = .48f; w.Reload = 34; } }); _art[k.Id].CanR = k.Can;
        }
        foreach (var p in Each(map)) if (!used.Contains(p.Name)) Bad($"guns.json 的 art 里 {p.Name} 不是炮兵"); foreach (var k in _db.Kinds) if (J.E(k.Raw, "fa") is { ValueKind: JsonValueKind.Object } fa && _art.TryGetValue(k.Id, out var f) && f.Mg) _aa[k.Id] = AaGun("aa_" + k.Id, fa, f[Rd.Ap]?.Ammo, f[Rd.He]?.Ammo, 12, 3.2f);
    }
    static WeaponDef Twin(WeaponDef w, string key, AmmoDef a) => new() { Key = key, Name = w.Name, Ammo = a, Range = w.Range, Cycle = w.Cycle, Reload = w.Reload, MagN = w.MagN, Per = w.Per, Sm = w.Sm, Sa = w.Sa, Su = w.Su, Er = w.Er, WalkF = w.WalkF, Noise = w.Noise, MuzzleY = w.MuzzleY, MuzzleF = w.MuzzleF, High = w.High, Auto = w.Auto, Clip = w.Clip, Sound = w.Sound, Pa = w.Pa, Per0 = w.Per0, Rpm = w.Rpm, Slow = w.Slow };
    // 高射：每次点射 n 发（网页版 AA 表），真机关炮。瞄准误差由防空模块按目标速度算，这里只给枪自己的散布。打 mag 次停 pause 秒换弹
    Fit AaGun(string key, JsonElement aa, AmmoDef ap, AmmoDef he, int mag, float pause)
    {
        var f = new Fit { Mg = true }; var r = new Row(J.E(_wep, "vehAc")); WeaponDef One(string k, AmmoDef a) { if (a == null) return null; var w = Wp(k, J.S(aa, "g") ?? k, a, r); w.Range = J.F(aa, "r"); w.Cycle = J.F(aa, "c", .5f); w.Per = Math.Max(1, J.I(aa, "n", 4)); w.MagN = mag; w.Reload = pause; w.Sa = .006f; w.MuzzleY = 1.8f; w.Auto = true; w.Sound = "aa"; return Add(w); }
        f.By[(int)Rd.He] = One(he != null ? key : null, he); f.By[(int)Rd.Ap] = One(he != null ? key + "_ap" : key, ap); f.Main = f[Rd.He] ?? f[Rd.Ap]; return f;
    }

    // 车上的机枪、机关炮打 14 次点射停一下（网页版：大战间和二战以后 3.6 秒，一战 5 秒）；导弹 MagN 是一共带几枚，打完就没有了
    void LoadVehicles()
    {
        var t = J.E(_gun, "veh"); var gd = J.E(_wep, "gunDef"); var seen = new Dictionary<string, FitJob>();
        foreach (var v in _db.Veh.Values)
        {
            var e = J.E(t, v.Key); if (v.W.Length > 0 && !Real(e)) { Bad($"车辆 {v.Key} 在 guns.json 的 veh 里没有"); continue; } AmmoDef Mg(string s) { if (J.S(e, s) is { } k) return Am(k, $"车辆 {v.Key}"); Bad($"车辆 {v.Key} 没写 {s} 用什么弹"); return null; } (AmmoDef, AmmoDef) Ac() { var s = J.Ss(e, "ac"); if (s.Length == 2) return (Am(s[0], $"车辆 {v.Key}"), Am(s[1], $"车辆 {v.Key}")); Bad($"车辆 {v.Key} 没写机关炮用什么弹"); return (null, null); }
            var o = _veh[v.Key] = new Fit[v.W.Length]; for (int i = 0; i < v.W.Length; i++)
            {
                var g = v.W[i]; string key = $"veh_{v.Key}_{i}", nm = v.Name ?? v.Key; void Fill(WeaponDef w) { w.Range = g.R; w.Cycle = g.C; w.MuzzleY = g.Y; }
                if (g.K == 'g') { string gk = g.G ?? "gp" + (int)g.Cal; if (!GunBy.TryGetValue(gk, out var kit)) { Bad($"车辆 {v.Key} 的炮 {gk} 没有"); o[i] = new Fit(); continue; } o[i] = Carry(key, $"{nm} {kit.Name}", kit, new Row(J.E(gd, g.G == null ? "veh1" : "veh")), g.R, g.C, g.Y, [Rd.Ap, Rd.Ht, Rd.He]); if (kit.Lob) foreach (var w in o[i].By) if (w != null) w.High = false; continue; }
                if (g.K == 'r') { if (g.M == null || !_msl.TryGetValue(g.M, out var am)) { Bad($"车辆 {v.Key} 的导弹 {g.M} 没有"); o[i] = new Fit(); continue; } var w = Wp(key, $"{nm} {am.Name}", am, new Row(J.E(gd, "msl"))); Fill(w); w.Range = MathF.Min(g.R, _db.Msl[g.M].R1); w.Reload = g.C; w.MagN = Math.Max(1, g.N); w.Sound = "msl"; Add(w); _minR[w] = _db.Msl[g.M].R0; o[i] = new Fit { Main = w, Msl = _db.Msl[g.M] }; o[i].By[(int)Rd.Ht] = w; continue; }
                var f = o[i] = new Fit { Mg = true }; if (g.Cn >= 20) { var (ap, he) = Ac(); if (he == null || ap == null) continue; var w = Wp(key, $"{nm} 机关炮", he, new Row(J.E(_wep, "vehAc"))); Fill(w); w.Per = g.Nb; w.Auto = true; w.Sound = "ac"; w.MagN = 14; w.Reload = v.W2 ? 3.6f : 5; if (Add(w) == null) continue; f.Main = f.By[(int)Rd.He] = w; f.By[(int)Rd.Ap] = Add(Twin(w, key + "_ap", ap)); Jobs.Add(new($"v:{he.Key}:{g.Nb}:{w.Per}:{g.Q:0.##}", w, "vmg", null, g.Nb, g.Q)); continue; }
                // 车载机枪一次点射占间隔的四分之三，发数照真的射速
                if (g.R <= 0) continue; var m = Wp(key, $"{nm} 机枪", Mg(g.Ap >= 19 ? "hmg" : "mg"), new Row(J.E(_wep, "vehMg"))); Fill(m); m.Per0 = m.Per = g.Iv > 0 ? g.Nb : Salvo(g.Sd ?? "hmg", 5); if (g.Iv <= 0) { m.Rpm = J.F(J.E(J.E(_wep, "vehMg"), "rpm"), g.Sd ?? "hmg", 600); m.Per = Math.Max(m.Per, (int)MathF.Round(m.Rpm / 60 * .75f * g.C)); } m.Auto = true; m.Sound = g.Sd ?? "hmg"; m.MagN = 14; m.Reload = v.W2 ? 3.6f : 5; if (Add(m) == null) continue; f.Main = f.By[(int)Rd.Ap] = m; string jk = $"v:{m.Ammo.Key}:{g.Nb}:{m.Per}:{g.Q:0.##}"; Jobs.Add(new(jk, m, "vmg", null, g.Nb, g.Q));
            }
            if (Real(v.Aa)) { if (J.S(v.Aa, "msl") is { } mk) { if (!_msl.TryGetValue(mk, out var am)) { Bad($"车辆 {v.Key} 的防空导弹 {mk} 没有"); continue; } var w = Wp("vaa_" + v.Key, am.Name, am, new Row(J.E(gd, "msl"))); w.Range = _db.Msl[mk].R1; w.Cycle = J.F(v.Aa, "c", 1); w.Reload = 45; w.MagN = Math.Max(1, J.I(v.Aa, "m", 1)); w.MuzzleY = 2; w.Sound = "msl"; Add(w); _minR[w] = _db.Msl[mk].R0; _vaa[v.Key] = new Fit { Main = w, Msl = _db.Msl[mk] }; } else { var (ap, he) = J.Ss(e, "ac").Length == 2 ? Ac() : (Mg(J.S(e, "hmg") != null ? "hmg" : "mg"), null); _vaa[v.Key] = AaGun("vaa_" + v.Key, v.Aa, ap, he, 11, 1.7f); } }
        }
        foreach (var p in Each(t)) if (!_db.Veh.ContainsKey(p.Name)) Bad($"guns.json 的车辆 {p.Name} 在 game.json 里没有");
    }

    void LoadAir()
    {
        var t = J.E(_gun, "air"); var rpm = J.E(_gun, "airRpm"); var old = J.E(_gun, "airRpm1"); var vm = J.E(_wep, "vehMg");
        foreach (var p in _db.Air.Values)
        {
            var e = J.E(t, p.Key); if (!Real(e)) { Bad($"飞机 {p.Key} 在 guns.json 的 air 里没有"); continue; } var o = _air[p.Key] = new AirFit(); var raw = p.Raw; float[] Pair(string k) => J.Fs(raw, k) is { Length: 2 } a && a[0] > 0 ? a : null;
            WeaponDef Gun(string key, AmmoDef a) { if (a == null) return null; string b = a.Key.EndsWith("_he") ? a.Key[..^3] + "_ap" : a.Key; float r = J.F(p.W2 ? rpm : old, b, J.F(rpm, b)); if (r <= 0) { Bad($"飞机 {p.Key} 的枪 {b} 没写射速"); r = 600; } var w = Wp(key, p.Name, a, new Row(vm)); w.Range = 600; w.Cycle = 60 / r; w.Sm = .003f; w.Sa = .004f; w.Er = 0; w.MagN = 500; w.Auto = true; w.Sound = "air"; return Add(w); }
            if (J.E(e, "guns") is { ValueKind: JsonValueKind.Array } gs) { int i = 0; var l = new List<(WeaponDef, WeaponDef, int)>(); foreach (var g in gs.EnumerateArray()) { var a = Am(g[0].GetString(), $"飞机 {p.Key}"); if (a == null) continue; var he = a.Key.EndsWith("_ap") ? AmmoBy.GetValueOrDefault(a.Key[..^3] + "_he") : null; string k = $"air_{p.Key}_{i++}"; l.Add((Gun(k, a), Gun(k + "_he", he), g[1].GetInt32())); } o.Guns = [.. l]; }
            AmmoDef Bomb(float kg) => Am("bomb_" + kg.ToString("0"), $"飞机 {p.Key}"); if (Pair("bomb") is { } b1) { o.NBomb = (int)b1[1]; if (p.Nap) o.Napalm = Am("napalm", $"飞机 {p.Key}"); o.Bomb = Bomb(b1[0]); } if (Pair("b2") is { } b2) { o.NBomb2 = (int)b2[1]; o.Bomb2 = Bomb(b2[0]); }
            if (Pair("rk") is { } rk) { o.NRocket = (int)rk[1]; o.Rocket = Am(J.S(e, "rk"), $"飞机 {p.Key} 的火箭"); } else if (J.S(e, "rk") is { } extra) Bad($"飞机 {p.Key} 在 guns.json 里有火箭 {extra}，game.json 里没有"); var ms = new List<(MslDef, AmmoDef, int)>(); foreach (string k in new[] { "msl", "agm", "aam" }) if (J.E(raw, k) is { ValueKind: JsonValueKind.Array } m && m.GetArrayLength() > 1) { string mk = m[0].GetString(); if (_msl.TryGetValue(mk, out var a)) ms.Add((_db.Msl[mk], a, m[1].GetInt32())); else Bad($"飞机 {p.Key} 的导弹 {mk} 没有"); } o.Miss = [.. ms];
            int hi = 0; var hw = J.E(raw, "hw"); if (hw.ValueKind == JsonValueKind.Array) foreach (var g in hw.EnumerateArray())
                {
                    bool door = g.TryGetProperty("door", out _); if (door && o.Door != null) continue; string k = door ? J.S(e, "door") : J.Ss(e, "hw").ElementAtOrDefault(hi++); var w = Gun($"air_{p.Key}_{(door ? "door" : "nose")}", Am(k, $"直升机 {p.Key} 的机枪")); if (w == null) continue; if (door) { w.Range = 420; w.Per = 6; w.Cycle = 1.2f; w.MuzzleY = 1.3f; o.Door = w; } else { w.Range = J.F(g, "r", 520); w.Cycle = J.F(g, "c", 1); w.Per = J.F(g, "cn") >= 20 ? J.I(g, "nb", 4) : Salvo(J.S(g, "sd"), J.I(g, "nb", 8)) * 3; w.Name = J.S(g, "n") ?? w.Name; o.Nose = w; }     // 六管机枪一秒五十发，网页版只判十来回；这里按一次点射三十多发
                }
        }
        foreach (var p in Each(t)) if (!_db.Air.ContainsKey(p.Name)) Bad($"guns.json 的飞机 {p.Name} 在 game.json 里没有");
    }

    // 人的因素：fit.json 里 rows 是 [瞄准的比例, 瞄准误差毫弧度]，su 是没瞄准的散布弧度（只有排枪有）
    void LoadFit()
    {
        string f = Path.Combine(Paths.Phys, "fit.json"); if (NoFit && !File.Exists(f)) return; var fit = Doc("fit.json"); var t = J.E(fit, "rows"); var ts = J.E(fit, "su");
        foreach (var j in Jobs) if (J.Fs(t, j.Key) is { Length: 2 } v) { j.W.Pa = v[0]; j.W.Sa = v[1] * .001f; j.W.Su = J.F(ts, j.Key, j.W.Su); if (WeaponBy.TryGetValue(j.W.Key + "_ap", out var w)) { w.Pa = j.W.Pa; w.Sa = j.W.Sa; w.Su = j.W.Su; } } else if (!NoFit) Bad($"fit.json 里没有 {j.Key}，要重新跑 bench physdbtest fit");
    }
}
