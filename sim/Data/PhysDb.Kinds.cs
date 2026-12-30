using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Era.Sim;

// 每个兵种用什么：kinds.json 的规则表按顺序套，后面的盖住前面的，再套单独写的，最后乘 cal
public sealed partial class PhysDb
{
    // 一个兵种的装备，还是键名
    sealed class Gear { public string Arm, Sh, Beast, W, Mel, Mel2; }
    sealed class Rule { public string Text; public List<Func<Kind, bool>> If = []; public string Set; public int Used; }
    readonly Dictionary<string, BodyDef> _body = []; readonly List<BodyDef> _lbody = [];
    public int Floored;                                                               // 有几个兵种的 SkD 被抬到下限（近战打实的机会顶到头了）
    public string[] IdleRules = [];                                                   // 一个兵种都没套上的规则，测试会报

    static readonly HashSet<string> Fields = ["arm", "sh", "beast", "w", "mel", "mel2"];
    void Apply(Gear g, string s, string who)
    {
        bool mel2 = false; foreach (var q in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int i = q.IndexOf('='); string f = i > 0 ? q[..i] : q, v = i > 0 ? q[(i + 1)..] : ""; if (!Fields.Contains(f) || v == "") { Bad($"{who}：看不懂 {q}"); continue; }
            switch (f) { case "arm": g.Arm = v; break; case "sh": g.Sh = v; break; case "beast": g.Beast = v; break; case "w": g.W = v; break; case "mel": g.Mel = v; if (!mel2) g.Mel2 = null; break; case "mel2": g.Mel2 = v; mel2 = true; break; }      // 换了近战兵器，冲锋那一下也得重新找
        }
    }
    static float Num(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    Rule Parse(string cond, string set)
    {
        var r = new Rule { Text = cond, Set = set }; foreach (var q in cond.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int i = q.IndexOf('='), j = q.IndexOf('~'); if (j > 0 && (i < 0 || j < i)) { var re = new Regex(q[(j + 1)..]); string f = q[..j]; if (f == "id") r.If.Add(k => re.IsMatch(k.Id)); else if (f == "lb") r.If.Add(k => re.IsMatch(k.Label + " " + k.Tip)); else Bad($"规则“{cond}”看不懂 {q}"); continue; }
            if (i <= 0) { Bad($"规则“{cond}”看不懂 {q}"); continue; } string n = q[..i], v = q[(i + 1)..]; var vs = v.Split(',');
            switch (n)
            {
                case "era": foreach (var e in vs) if (!_db.Era.ContainsKey(e)) Bad($"规则“{cond}”：没有年代 {e}"); r.If.Add(k => vs.Any(e => ErasOf(k).Contains(e))); break;
                case "nat": foreach (var e in vs) if (!_db.Nat.ContainsKey(e)) Bad($"规则“{cond}”：没有国家 {e}"); r.If.Add(k => vs.Contains(NatOf(k))); break;
                case "cls": r.If.Add(k => vs.Contains(k.Cls.ToString().ToLowerInvariant())); break; case "gen": r.If.Add(k => vs.Contains(k.Gen.ToString())); break; case "set": r.If.Add(k => vs.Contains(k.Set)); break; case "proj": r.If.Add(k => vs.Contains(k.Proj)); break;
                case "f": r.If.Add(k => vs.All(f => f[0] == '!' ? !J.B(k.Raw, f[1..]) : J.B(k.Raw, f))); break; case "parr": { var ab = v.Split(".."); float a = Num(ab[0]), b = Num(ab[1]); r.If.Add(k => k.Parr >= a && k.Parr <= b); break; }
                default: Bad($"规则“{cond}”看不懂 {q}"); break;
            }
        }
        return r;
    }
    public static string NatOf(Kind k) => k.Nat ?? k.Id[..k.Id.IndexOf('_')];
    string[] ErasOf(Kind k) => k.Eras.Length > 0 ? k.Eras : _db.Nat.TryGetValue(NatOf(k), out var n) ? n.Eras : [];

    void LoadKinds(JsonElement ki)
    {
        var rules = J.E(ki, "rules").EnumerateArray().Select(e => Parse(e[0].GetString(), e[1].GetString())).ToArray(); var own = J.E(ki, "kinds"); var cal = J.E(ki, "cal"); foreach (var t in new[] { own, cal }) foreach (var p in Each(t)) if (!_db.Kind.ContainsKey(p.Name)) Bad($"kinds.json 里的 {p.Name} 不是兵种");
        var bare = new BodyDef { Key = "man", Man = ArmourBy.GetValueOrDefault("cloth") ?? new ArmourSet { Key = "none" }, Mass = _mount[0].mass, R = _mount[0].r, Mount = Mount.Foot }; _lbody.Add(bare); _body[bare.Key] = bare; Kinds = new KindPhys[_db.Kinds.Length];
        var naked = new BodyDef { Man = null }; var pb = _ref.Sum(r => r.w * Est.Struck(naked, r.m)); if (_bad.Count > 0 && (_ref.Count == 0 || pb <= 0)) return;
        float canPa = J.F(ki, "canPa", 1);
        if (canPa is <= 0 or > 1) Bad("kinds.json 的 canPa 应大于 0 且不超过 1");
        foreach (var k in _db.Kinds)
        {
            var g = new Gear(); foreach (var r in rules) if (r.If.All(f => f(k))) { r.Used++; Apply(g, r.Set, $"规则“{r.Text}”"); } if (J.S(own, k.Id) is { } s) Apply(g, s, k.Id); Kinds[k.I] = Map(k, g, pb, J.E(cal, k.Id));
            if (!k.Modern && k.Cls == Cls.Art && !k.Mg && k.Can > 0) Kinds[k.I].PaK *= canPa;
        }
        IdleRules = [.. rules.Where(r => r.Used == 0).Select(r => r.Text)]; Bodies = [.. _lbody];
    }

    T Pick<T>(Dictionary<string, T> by, string key, Kind k, string what) where T : class { if (key is null or "-") return null; if (by.TryGetValue(key, out var v)) return v; Bad($"兵种 {k.Id}（{k.Label}）的{what} {key} 没有"); return null; }
    BodyDef Shape(Kind k, ArmourSet man, ShieldDef sh, ArmourSet beast, Mount m)
    {
        string key = $"{man?.Key}|{sh?.Key}|{m}|{beast?.Key}"; if (_body.TryGetValue(key, out var b)) return b; var (mass, r) = _mount[(int)m]; b = new BodyDef { Key = key, Id = _lbody.Count, Mount = m, Man = man, Beast = beast, Shield = sh, Mass = mass + (man?.Kg ?? 0) + (sh?.Kg ?? 0) + (beast?.Kg ?? 0), R = r }; _lbody.Add(b); return _body[key] = b;
    }

    KindPhys Map(Kind k, Gear g, float bare, JsonElement cal)
    {
        var p = new KindPhys { K = k }; string nat = NatOf(k); bool classic = !k.Modern, ride = k.Cls is Cls.Veh or Cls.Air; if (g.Arm == null) Bad($"兵种 {k.Id}（{k.Label}）没有护甲：kinds.json 没有一条规则套得上"); if (g.Mel == null) Bad($"兵种 {k.Id}（{k.Label}）没有近战兵器");
        var mnt = ride ? Mount.Riding : k.Big == BigK.Elephant ? Mount.Elephant : k.Big == BigK.Chariot ? Mount.Chariot : k.Horse ? Mount.Horse : Mount.Foot; bool animal = mnt is Mount.Horse or Mount.Elephant or Mount.Chariot;
        var body = Shape(k, Pick(ArmourBy, g.Arm, k, "护甲"), Pick(ShieldBy, g.Sh, k, "盾"), animal ? Pick(BeastBy, g.Beast ?? "none", k, "马甲") : null, mnt); p.Body = (short)body.Id;
        var mel = Pick(MeleeBy, g.Mel, k, "近战兵器"); p.Melee = (short)(mel?.Id ?? -1); string up = g.Mel2 ?? (g.Mel != null ? _up.GetValueOrDefault(g.Mel) : null); if (up != null && Pick(MeleeBy, up, k, "冲锋兵器") is { } m2) p.Melee2 = (short)m2.Id;
        // 投射武器
        bool shoots = k.Range > 0 || k.Pil > 0 || k.Jn > 0; if (k.Cls == Cls.Art) { if (_art.TryGetValue(k.Id, out var f) && f.Main != null) p.Weapon = (short)f.Main.Id; }
        else if (k.Cls == Cls.Veh) { if (k.Vh == null || !_veh.TryGetValue(k.Vh, out var vf)) Bad($"车辆兵种 {k.Id} 的 {k.Vh} 没有"); else { var f = vf.FirstOrDefault(q => q?.Main != null)?.Main ?? _vaa.GetValueOrDefault(k.Vh)?.Main; if (f != null) p.Weapon = (short)f.Id; } }
        else if (k.Cls == Cls.Air) { if (k.Ac == null || !_air.TryGetValue(k.Ac, out var af)) Bad($"飞机兵种 {k.Id} 的 {k.Ac} 没有"); else { var w = af.Guns.Length > 0 ? af.Guns[0].Ap : af.Nose ?? af.Door; if (w != null) p.Weapon = (short)w.Id; } }
        else if (classic) { var w = Pick(WeaponBy, g.W, k, "投射武器"); if (shoots && w != null) p.Weapon = (short)w.Id; else if (shoots && g.W is null or "-" && (k.Range > 0 || k.Pil > 0)) Bad($"兵种 {k.Id}（{k.Label}）会射击（射程 {k.Range}、投枪 {k.Pil}），但没有投射武器"); }
        if (!classic && !ride)
        {
            var arms = k.Arms.Length > 0 ? k.Arms : k.ArmKey != null ? [k.ArmKey] : []; if (arms.Length == 0) Bad($"兵种 {k.Id}（{k.Label}）没有每人的枪"); p.Squad = [.. arms.Select(a => { if (!_db.Arm.TryGetValue(a, out var d)) { Bad($"兵种 {k.Id} 的枪 {a} 不在 ARM 表里"); return (short)-1; } return (short)(ArmWeapon(d.Key, nat)?.Id ?? -1); })];
            if (k.Cls != Cls.Art && p.Squad.Length > 0) { short want = k.ArmKey != null && ArmWeapon(k.ArmKey, nat) is { } aw && p.Squad.Contains((short)aw.Id) ? (short)aw.Id : p.Squad.Where(x => x >= 0).GroupBy(x => x).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).Select(x => x.Key).DefaultIfEmpty((short)-1).First(); p.Weapon = want; }
            if (k.Gr > 0) { if (Grenade(nat) is { } gr) p.Side = (short)gr.Id; else Bad($"兵种 {k.Id} 有手榴弹，但是国家 {nat} 没有对应的 HG 键"); } if (k.Rg > 0 && RifleGrenade(nat) == null) Bad($"兵种 {k.Id} 有枪榴弹，但是国家 {nat} 没有对应的 RG 键"); if (k.Fst > 0 && Tube(nat) == null) Bad($"兵种 {k.Id} 有一次性火箭筒，但是国家 {nat} 没有");
        }
        // 人的因素。Acc 已经折进来了，别处不要再乘
        var wp = p.Weapon >= 0 ? _lw[p.Weapon] : null; bool gun = k.Cls == Cls.Art && !(_art.TryGetValue(k.Id, out var fa) && fa.Mg); if (gun) p.SaK = 1 / MathF.Max(.2f, k.Acc); else p.PaK = k.Acc; if (classic && wp != null && k.Cls != Cls.Art && _rl0.TryGetValue(wp, out float r0) && r0 > 0 && k.Reload > 0) p.ReloadK = k.Reload / r0; p.SkA = k.Atk; p.SkD = k.Def;
        if (!ride && mel != null)
        {
            // 网页版每一下的杀伤率是 .15·atk/def，护甲已经在 def 里；这里护甲另外算，所以把它从 SkD 里除掉：打没有护甲的人是 b，打这个兵是 a
            float a = _ref.Sum(r => r.w * Est.Struck(body, r.m)), v = k.Def * a / bare; if (mnt is Mount.Elephant or Mount.Chariot && k.Hp > 0) v *= k.Hp;                   // 大象、战车的血是一点点扣的：Hp 是网页版能挨几下
            float l0 = 0; foreach (var (m, w) in _ref) l0 = MathF.Max(l0, Land(m)); float lo = l0 * 1.2f / .95f; if (v < lo) { Floored++; v = lo; } p.SkD = v;                                      // 再小，打实的机会就超过 .95 了
        }
        foreach (var q in Each(cal)) { float x = q.Value.ValueKind == JsonValueKind.Number ? q.Value.GetSingle() : 0; if (x <= 0) { Bad($"cal 里 {k.Id} 的 {q.Name} 要写大于 0 的数"); continue; } switch (q.Name) { case "SkA": p.SkA *= x; break; case "SkD": p.SkD *= x; break; case "PaK": p.PaK *= x; break; case "SaK": p.SaK *= x; break; case "ReloadK": p.ReloadK *= x; break; case "CasK": p.CasK *= x; break; case "SupK": p.SupK *= x; break; default: Bad($"cal 里 {k.Id} 的 {q.Name} 不认识"); break; } }
        return p;
    }
    // 打实的基准机会：对没有护甲的步兵，每次出手平均放倒 .15 人（网页版 .15·atk/def）。和 Phys.LandChance 是同一个定义
    public float Land(MeleeDef m) => Math.Clamp(_mbase / MathF.Max(.01f, Est.Mean(Est.Blow(m), null, Est.OnFoot)), .15f, .95f);
}
