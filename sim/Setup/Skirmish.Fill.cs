using System;
using System.Collections.Generic;
using System.Linq;

namespace Era.Sim;

// 自动买兵：网页版 skirm.js 的 fill 和 w1_sk.js 的 fillW。权重用 double，给同一串随机数就买出同一支军队
public static partial class Skirmish
{
    // 买兵的规矩。Foes 同年代的对手是哪几国（有的兵种只对某几家出场）；No 当年没有的；Must 当年一定在场的，先买；Skip 对着这个对手毫无用处的
    public sealed class Buy { public string Nation, Era, Preset = "bal"; public IReadOnlyCollection<string> Foes = []; public int Funds = 10000; public IReadOnlyCollection<string> No = []; public IReadOnlyDictionary<string, int> Must; public Func<Kind, bool> Skip; }

    static readonly (string k, string n, double[] w)[] PreOld = [("bal", "均衡", [.62, .2, .18]), ("inf", "步兵", [.86, .04, .10]), ("cav", "骑兵", [.44, .46, .10]), ("gun", "炮兵", [.55, .10, .35]), ("rnd", "随机", null)];                                      // 步、骑、炮
    static readonly (string k, string n, double[] w)[] PreNew = [("bal", "均衡", null), ("inf", "步兵", [.70, .16, .07, .03, .04]), ("veh", "战车\u200b", [.44, .10, .08, .32, .06]), ("gun", "炮兵", [.44, .20, .29, .03, .04]), ("air", "空军", [.47, .14, .10, .09, .20]), ("hel", "机降", [.40, .07, .03, 0, .08, .42]), ("rnd", "随机", null)]; // 步兵、机枪迫击炮、火炮、战车、空军、直升机。战车后面的 \u200b 见 Txt.cs
    static readonly double[] Bal = [.52, .16, .13, .11, .08], BalC = [.41, .11, .11, .19, .08, .10];
    // 这一方能选的方子。机降要有直升机的年代
    public static IEnumerable<(string key, string name)> Presets(string nation) => IsNew(nation) ? PreNew.Where(p => p.k != "hel" || HasHel(nation)).Select(p => (p.k, p.n)) : PreOld.Select(p => (p.k, p.n));
    static bool IsNew(string nat) { var r = GameDb.Get.Nat[nat].Raw; return J.B(r, "ww") || J.B(r, "w2") || J.B(r, "cw"); }
    static bool HasHel(string nat) => J.B(GameDb.Get.Nat[nat].Raw, "cw");
    // 换到别的年代时方子的名字对不上：机动兵力古今对调，其余用均衡
    static string PreOf(string pre, bool modern) => (modern ? PreNew : PreOld).Any(p => p.k == pre) ? pre : pre == "cav" ? "veh" : pre == "veh" ? "cav" : "bal";

    // 买得到的兵种。同年代的对手里有一家用得上（vs）就能买，有一家忌讳（not）就不能买；没有同年代的对手，只看自己的年代
    static IEnumerable<Kind> Stock(string nation, string era, IReadOnlyCollection<string> foes) => GameDb.Get.KindsOf(nation, era).Where(k => foes.Count == 0 || (k.Vs.Length == 0 || k.Vs.Any(foes.Contains)) && !k.Not.Any(foes.Contains));
    public static IEnumerable<Kind> Kinds(string nation, string era, IReadOnlyCollection<string> foes = null) => Stock(nation, era, foes ?? []).Where(k => k.Cost > 0 && k.Cls != Cls.Gen);
    public static IEnumerable<Kind> Kinds(Side s, IReadOnlyList<Side> all) => Kinds(s.Nation, s.Era, Peers(s, all));
    static string[] Peers(Side s, IReadOnlyList<Side> all) => all == null ? [] : all.Where(q => Enemy(q, s) && q.Era == s.Era).Select(q => q.Nation).Distinct().ToArray();

    static partial void FillX(Side s, IReadOnlyList<Side> all, uint seed, ref Dictionary<string, int> r)
    {
        var E = all == null ? [] : all.Where(q => Enemy(q, s)).ToArray(); var g = new Rand(seed, 0, 0, Use.Setup); r = Fill(new Buy { Nation = s.Nation, Era = s.Era, Preset = s.Preset, Funds = s.Funds, Foes = Peers(s, all), Skip = E.Any(q => q.Era != s.Era) ? Useless(E) : null }, () => g.F());
    }
    public static Dictionary<string, int> Fill(Buy b, uint seed) { var g = new Rand(seed, 0, 0, Use.Setup); return Fill(b, () => g.F()); }
    public static Dictionary<string, int> Fill(Buy b, Func<double> rnd) { string p = PreOf(b.Preset, IsNew(b.Nation)); return IsNew(b.Nation) ? FillNew(b, p, rnd) : FillOld(b, p, rnd); }

    // 对手里有别的年代的：真有什么就防什么。军队已经选好就看军队，没选好看那个国家买得到什么。谁都没有车就不带反坦克小组，没有飞机就不带只能打飞机的
    static Func<Kind, bool> Useless(Side[] foes)
    {
        var db = GameDb.Get; bool veh = false, air = false; foreach (var foe in foes) foreach (var k in foe.Army is { Count: > 0 } a ? a.Where(p => p.Value > 0).Select(p => db.Kind[p.Key]) : Kinds(foe.Nation, foe.Era)) { veh |= k.Cls == Cls.Veh; air |= k.Cls == Cls.Air; }
        return k => Nic(k) == 1 && !veh || (Nic(k) == 2 || AaOnly(k)) && !air;
    }
    static int Nic(Kind k) => k.FoeV || k.Msl != null && k.Cls == Cls.Art ? 1 : k.Aam ? 2 : 0;                   // 1 专打坦克 2 专打飞机
    static bool AaOnly(Kind k) => k.Cls == Cls.Veh && GameDb.Get.Veh[k.Vh] is { } v && v.Aa.ValueKind != System.Text.Json.JsonValueKind.Undefined && v.W.All(w => w.K == 'r');
    static double D(Kind k, string f, double d) => J.E(k.Raw, f) is { ValueKind: System.Text.Json.JsonValueKind.Number } e ? e.GetDouble() : d;
    static Kind Best(IEnumerable<Kind> L, Func<Kind, double> v) { Kind b = null; double bs = double.NegativeInfinity; foreach (var k in L) { double s = v(k); if (s > bs) { bs = s; b = k; } } return b; } // 一样好的取排在前面的

    sealed class Cart(int funds, int max)
    {
        public readonly Dictionary<string, int> A = []; public int Left = funds, N;
        public int Has(Kind k) => A.GetValueOrDefault(k.Id);
        public bool Add(Kind k) { if (k.Cost > Left || N >= max) return false; A[k.Id] = Has(k) + 1; Left -= k.Cost; N++; return true; }
    }
    static List<Kind> Shelf(Buy b, out Cart c)
    {
        var db = GameDb.Get; c = new Cart(b.Funds, MaxUnits(db.Era[b.Era])); if (b.Must != null) foreach (var (k, n) in b.Must) for (int q = 0; q < n; q++) c.Add(db.Kind[k]);
        var K = Stock(b.Nation, b.Era, b.Foes).Where(k => !b.No.Contains(k.Id)).ToList(); if (b.Skip != null) { var L = K.Where(k => !b.Skip(k)).ToList(); if (L.Count > 0) K = L; } return K;
    }

    // 1914 年以前。按配方花光资金：步兵先保证主力，再掺精锐和散兵
    static Dictionary<string, int> FillOld(Buy b, string pre, Func<double> rnd)
    {
        var K = Shelf(b, out var c); Kind[] By(Cls q) => K.Where(k => k.Cls == q).ToArray(); Cls[] C3 = [Cls.Inf, Cls.Cav, Cls.Art]; var L3 = C3.Select(By).ToArray(); var pw = PreOld.First(p => p.k == pre).w; double[] Nums(System.Text.Json.JsonElement e) => e.ValueKind == System.Text.Json.JsonValueKind.Array ? e.EnumerateArray().Select(q => q.GetDouble()).ToArray() : null;
        var raw = GameDb.Get.Nat[b.Nation].Raw; var W = (double[])((pre == "bal" ? Nums(J.E(J.E(raw, "mixE"), b.Era)) ?? Nums(J.E(raw, "mix")) : null) ?? pw ?? [.4 + rnd() * .45, rnd() * .42, rnd() * .3]).Clone();
        for (int j = 1; j < 3; j++) if (L3[j].Length == 0) { W[0] += W[j]; W[j] = 0; } if (L3[0].Length == 0) { W[1] += W[0]; W[0] = 0; }
        double S = W[0] + W[1] + W[2]; double? Wv(Kind k) { double? v = null; foreach (var q in b.Foes) if (J.E(J.E(k.Raw, "wv"), q) is { ValueKind: System.Text.Json.JsonValueKind.Number } e && !(v >= e.GetDouble())) v = e.GetDouble(); return v; } double Wt(int i, Kind k) => i == 0 ? Wv(k) ?? (D(k, "w", k.Skirm != 0 ? .42 : k.Cost > 850 ? .38 : k.Cost < 500 ? .35 : 1.25)) : i == 1 && k.Big != BigK.No ? D(k, "w", 1) : 1;
        for (int i = 0; i < 3; i++)
        {
            double B = b.Funds * W[i] / S, s = 0; var n = new Dictionary<Kind, int>(); if (b.Must != null) foreach (var (id, m) in b.Must) if (L3[i].FirstOrDefault(k => k.Id == id) is { } k) { n[k] = m; s += k.Cost * m; }
            for (int q = 0; q < 30; q++) { var o = Best(L3[i].Where(k => s + k.Cost <= B * 1.04), k => Wt(i, k) * (pw != null ? 1 : .3 + rnd() * 1.4) / (1 + n.GetValueOrDefault(k))); if (o == null || !c.Add(o)) break; n[o] = n.GetValueOrDefault(o) + 1; s += o.Cost; }
        }
        for (int q = 0; q < 9; q++) { var o = Best((pw != null ? L3[0] : L3[0].Concat(L3[1])).Where(k => k.Cost <= c.Left), k => (double)k.Cost / b.Funds * 2 + 1.0 / (1 + c.Has(k)) * .5 + rnd() * .2); if (o == null || !c.Add(o)) break; }
        return c.A;
    }

    static int KindOf(Kind k) => k.Hel ? 5 : k.Cls switch { Cls.Art => k.Mg || k.Mo ? 1 : 2, Cls.Veh => 3, Cls.Air => 4, Cls.Inf => 0, _ => -1 };   // 步兵、机枪迫击炮、火炮、战车、空军、直升机。战车后面的 \u200b 见 Txt.cs
    // 1914 年以后
    static Dictionary<string, int> FillNew(Buy b, string pre, Func<double> rnd)
    {
        var db = GameDb.Get; var K = Shelf(b, out var c); var L6 = Enumerable.Range(0, 6).Select(i => K.Where(k => KindOf(k) == i).ToArray()).ToArray(); bool cw = HasHel(b.Nation); var pw = PreNew.First(p => p.k == pre).w; var w0 = pw ?? (pre == "rnd" ? [.35 + rnd() * .35, .08 + rnd() * .15, rnd() * .22, rnd() * .24, rnd() * .16] : cw ? BalC : Bal); var W = new double[6]; w0.CopyTo(W, 0);
        if (w0.Length < 6) W[5] = !cw ? 0 : pre switch { "inf" => .06, "veh" => .07, "gun" => .04, "air" => .14, _ => rnd() * .16 }; for (int i = 1; i < 6; i++) if (L6[i].Length == 0) { W[0] += W[i] * .7; W[1] += W[i] * .3; W[i] = 0; } double S = 0; foreach (var v in W) S += v;
        bool Lifts(Kind k) => k.Hel && db.Air[k.Ac].Cap >= 7; bool Carries(Kind k) => k.Cls == Cls.Veh && db.Veh[k.Vh].Cap >= 8;
        // 新年代的主战坦克比旧配方给车辆的剩余额度贵，先为合成部队留出一辆的预算。
        // 必带部队已经占用的资金、剧本年代限制和小额战斗都照常处理。
        if (pre is "bal" or "veh" && b.Funds >= 8000 && !c.A.Keys.Any(id => J.B(db.Kind[id].Raw, "mbt")))
        {
            var main = Best(L6[3].Where(k => J.B(k.Raw, "mbt") && k.Cost <= c.Left && k.Cost <= .30 * b.Funds),
                k => D(k, "w", 1) * (.55 + rnd() * .9));
            if (main != null) c.Add(main);
        }
        if (cw && pre == "hel") for (int q = 0; q < (b.Funds >= 9000 ? 2 : 1); q++) if (Best(K.Where(k => Lifts(k) && !db.Air[k.Ac].Atk && k.Cost < b.Funds * .2), k => (1 + rnd()) / (1 + c.Has(k) * 2)) is { } o) c.Add(o);            // 机降：先备下运输直升机，再配能坐进去的步兵
        if (cw && pre is "bal" or "inf" && b.Funds >= 2600) foreach (var f in new Func<Kind, bool>[] { Carries, Lifts }) { var o = Best(K.Where(k => f(k) && c.Has(k) == 0 && k.Cost < b.Funds * .17), k => D(k, "w", 1) * (.5 + rnd())); if (o != null && !c.A.Keys.Any(k => f(db.Kind[k]))) c.Add(o); } // 冷战：均衡、步兵方子里总有一辆运兵车、一架运输直升机
        var must = b.Must == null ? [] : new Dictionary<string, int>(b.Must); foreach (var (k, n) in c.A) if (!must.TryGetValue(k, out int m) || m == 0) must[k] = n; int[] lim = cw ? [99, 99, 3, 6, 3, 4] : [99, 99, 3, 3, 2, 99];
        bool Full(Kind k) { int t = cw ? Nic(k) : 0; if (t == 0) return false; int n = 0; foreach (var (j, m) in c.A) if (Nic(db.Kind[j]) == t) n += m; return n >= (b.Funds >= 12000 ? 2 : 1); }                     // 冷战：步兵班自己就有火箭筒，专门打坦克、打飞机的小组有一两个就够
        bool Spare(Kind k) => D(k, "w", 1) < .4;
        foreach (int i in cw ? new[] { 3, 5, 4, 2, 1, 0 } : [3, 4, 2, 1, 0])
        {
            double B = b.Funds * W[i] / S, s = 0; int m = 0; foreach (var (id, n) in must) if (L6[i].FirstOrDefault(k => k.Id == id) is { } k) { s += k.Cost * n; m += n; } int cap = pre == "hel" && i == 5 ? 5 : pw != null || pre == "rnd" ? 9 : lim[i];
            for (int q = 0; q < 30; q++) { var o = Best(L6[i].Where(k => s + k.Cost <= B * (i > 0 ? 1.35 : 1.04) && !(Spare(k) && c.Has(k) > 0) && !Full(k)), k => D(k, "w", 1) * (.55 + rnd() * .9) / (1 + c.Has(k) * (i > 0 ? 1 : .55))); if (o == null || m >= cap || !c.Add(o)) break; m++; s += o.Cost; }
        }
        for (int q = 0; q < 12; q++) { var o = Best(L6[0].Where(k => k.Cost <= c.Left && !Spare(k) && !Full(k)), k => 1.0 / (1 + c.Has(k)) + rnd() * .3); if (o == null || !c.Add(o)) break; }
        return c.A;
    }
}
