using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 和网页版对照：用同样的开局跑新的模拟，比伤亡、时间、胜负。只量，不改任何数值
//   calib battle [era=nap,syw] [map=地图编号] [seed=1] [n=8] [max=20] [out=目录]     整场会战
//   calib series era=bx map=廊坊 [setup=1] [seed=1] [count=20] [n=4] [out=目录]  固定开局，只换随机种子
//   calib base                                            把网页版的结果整理成 docs/spec/baseline.md
//   calib duel   [era=…] [mode=rush,fire,att] [n=8] [step=5]  两个编队单挑，step 是每几场取一场
// 数据来自 data/local/stat（网页版批量跑出来的），结果写到 data/local/calib
public static partial class Calib
{
    static string Stat => Path.Combine(Paths.Data, "local", "stat");
    static string OutDir;

    public static int Run(string[] a)
    {
        var o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); string G(string k, string d) => o.GetValueOrDefault(k, d);
        if (a.FirstOrDefault() == "series") return Series(o);
        if (a.FirstOrDefault() == "friend") return Friend(o);
        OutDir = G("out", Path.Combine(Paths.Data, "local", "calib")); Directory.CreateDirectory(OutDir);
        var eras = G("era", "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(); int n = int.Parse(G("n", "8"));
        return (a.Length > 0 ? a[0] : "") switch { "battle" => Battles(eras, G("map", ""), G("seed", "1").Split(',').Select(int.Parse).ToHashSet(), n, int.Parse(G("max", "999"))), "duel" => Duels(eras, G("mode", "rush,fire,att").Split(',').ToHashSet(), n, int.Parse(G("step", "1"))), "base" => Base(), _ => Usage() };
    }
    static int Usage() { Console.WriteLine("calib battle|series|duel|base|friend [era=] [seed=] [mode=] [n=] [step=] [max=] [map=] [setup=] [count=] [out=]"); return 1; }

    static IEnumerable<JsonElement> Rows(string pattern) { foreach (var f in Directory.GetFiles(Stat, pattern).OrderBy(f => f)) foreach (var e in JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray()) yield return e; }
    static float[] Nums(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(v => v.GetSingle()).ToArray();
    static Form FormOf(string s, Kind k) => k.Modern ? k.Cls == Cls.Art ? Form.Battery : Form.Loose : s switch { "column" => Form.Column, "square" => Form.Square, "skirm" => Form.Skirm, "garrison" => Form.Garrison, "battery" => Form.Battery, _ => Form.Line };
    static float Mean(IEnumerable<float> v) { float s = 0; int n = 0; foreach (var x in v) if (float.IsFinite(x)) { s += x; n++; } return n > 0 ? s / n : float.NaN; }
    static string P(float v) => float.IsFinite(v) ? (v * 100).ToString("0", CultureInfo.InvariantCulture) + "%" : "—";
    static string N(float v, string f = "0.##") => float.IsFinite(v) ? v.ToString(f, CultureInfo.InvariantCulture) : "";
    // 名次相关：1 是排名完全一样
    static float Rank(IReadOnlyList<(float a, float b)> v) { int n = v.Count; if (n < 4) return float.NaN; float[] R(Func<(float a, float b), float> f) { var ix = Enumerable.Range(0, n).OrderBy(i => f(v[i])).ToArray(); var r = new float[n]; for (int i = 0; i < n;) { int j = i; while (j + 1 < n && f(v[ix[j + 1]]) == f(v[ix[i]])) j++; for (int k = i; k <= j; k++) r[ix[k]] = (i + j) / 2f; i = j + 1; } return r; } var x = R(q => q.a); var y = R(q => q.b); float mx = x.Average(), my = y.Average(), sxy = 0, sx = 0, sy = 0; for (int i = 0; i < n; i++) { sxy += (x[i] - mx) * (y[i] - my); sx += (x[i] - mx) * (x[i] - mx); sy += (y[i] - my) * (y[i] - my); } return sx > 0 && sy > 0 ? sxy / MathF.Sqrt(sx * sy) : float.NaN; }

    // ---------- 整场会战 ----------
    sealed class Res { public string Era, Map; public int Seed, Win = -1, Def = -1, Men; public float T, First; public readonly float[] Loss = new float[2]; public readonly float[] Cause = new float[5]; public float Ms; public string Err, Why; public readonly int[] Own = new int[2]; } // Cause：枪箭 炮 白刃 踩踏 其他
    static Res Web(JsonElement e)
    {
        var r = new Res { Era = J.S(e, "era"), Map = J.S(e, "id"), Seed = J.I(e, "seed"), Win = J.I(e, "win", -1) is (0 or 1) and var ww ? ww : -1 /* 网页版 2 是两军都垮 */, Def = J.I(e, "def", -1), T = J.F(e, "t"), First = J.F(e, "first") }; float[] n0 = [0, 0], n = [0, 0]; foreach (var u in e.GetProperty("units").EnumerateArray()) { int s = u[0].GetInt32(); n0[s] += u[2].GetSingle(); n[s] += u[3].GetSingle(); }
        for (int i = 0; i < 2; i++) r.Loss[i] = 1 - n[i] / MathF.Max(1, n0[i]); r.Men = (int)(n0[0] + n0[1]); float all = 0; foreach (var c in e.GetProperty("cause").EnumerateObject()) { float v = c.Value.GetSingle(); all += v; r.Cause[c.Name switch { "m" or "a" => 0, "c" => 1, "x" => 2, "t" => 3, _ => 4 }] += v; }
        if (all > 0) for (int i = 0; i < 5; i++) r.Cause[i] /= all; return r;
    }
    // 录下来的 pos 是电脑挑选驻守房屋之前的队形。按原地图和攻守方恢复各自的部署区。
    static void DeploymentZones(BattleSetup b, string id)
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(id), Rule = b.Rule };
        foreach (var f in b.Factions) o.Sides.Add(new Skirmish.Side { Nation = f.Nation, Era = f.Era, Attacker = f.Attacker });
        var zones = Skirmish.Zones(o);
        for (int i = 0; i < zones.Length; i++) b.Factions[i].Zone = zones[i].P;
    }

    public static BattleSetup SetupOf(JsonElement e, uint seed)
    {
        var db = GameDb.Get; string era = J.S(e, "era"); int def = J.I(e, "def", -1); var nat = J.Ss(e, "nat"); var b = new BattleSetup { MapFile = Skirmish.Map(J.S(e, "id")).Path, Title = J.S(e, "map"), Seed = seed, Rule = def >= 0 ? Rule.Hold : Rule.Meet, TimeLimit = J.F(e, "time", 1200), Sight = J.F(e, "sight", 900) };
        if (e.TryGetProperty("point", out var p) && p.ValueKind == JsonValueKind.Array) b.Point = (p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle(), p[3].GetString()); int side = 0;
        foreach (var s in e.GetProperty("pos").EnumerateArray())
        {
            float hz = side == 0 ? 680 : -680; var c = Skirmish.Palette[side]; var f = new FactionSetup { Nation = nat[side], Era = era, HomeZ = hz, HomeDir = side == 0 ? MathF.PI : 0, Attacker = def >= 0 && def != side, R = c.r, G = c.g, B = c.b }; b.Factions.Add(f);
            foreach (var u in s.EnumerateArray()) { var k = db.Kind[u[0].GetString()]; int fort = u[6].GetInt32(); f.Units.Add(new UnitSetup { Kind = k.Id, Men = u[1].GetInt32(), X = u[2].GetSingle(), Z = u[3].GetSingle(), Dir = u[4].GetSingle(), Form = FormOf(u[5].GetString(), k), Fort = fort - 1, Name = u.GetArrayLength() > 7 ? u[7].GetString() : null }); } side++;
        }
        if (db.Era[era].Modern) DeploymentZones(b, J.S(e, "id"));
        return b;
    }
    static int CauseI(Cause c) => c switch { Cause.Bullet or Cause.Arrow => 0, Cause.Ball or Cause.Blast or Cause.Frag => 1, Cause.Melee => 2, Cause.Trample => 3, _ => 4 };
    internal static uint BattleSeed(int seed) => (uint)seed * 1013 + 7;
    static Res Fight(JsonElement e, int seed, bool detail = false)
    {
        var r = new Res { Era = J.S(e, "era"), Map = J.S(e, "id"), Seed = seed, Def = J.I(e, "def", -1) }; var sw = Stopwatch.StartNew(); try
        {
            var b = new Battle(SetupOf(e, BattleSeed(seed))) { Serial = true }; float all = 0; while (!b.Over && b.T < b.Setup.TimeLimit + 5) { b.Step(); foreach (var v in b.Events) if (v.T == EvT.Fall) { if (all == 0) r.First = b.T; all++; r.Cause[CauseI((Cause)v.C)]++; } b.Events.Clear(); }
            r.T = b.T; r.Win = b.Winner; for (int i = 0; i < 2; i++) { int n0 = b.Fac[i].Units.Sum(u => u.N0), n = b.Fac[i].Units.Sum(u => u.N); r.Men += n0; r.Loss[i] = 1 - (float)n / Math.Max(1, n0); } if (all > 0) for (int i = 0; i < 5; i++) r.Cause[i] /= all;
            if (detail)
            {
                if (!b.Over) throw new InvalidOperationException("超过时限未结算");
                r.Why = b.Why;
                var sides = b.Report().Sides;
                for (int i = 0; i < 2; i++) r.Own[i] = sides[i].Own;
            }
        }
        catch (Exception x) { r.Err = x.GetType().Name + " " + x.Message + " " + x.StackTrace?.Split('\n').FirstOrDefault()?.Trim(); } r.Ms = (float)sw.Elapsed.TotalMilliseconds; return r;
    }
    static int Battles(HashSet<string> eras, string map, HashSet<int> seeds, int thr, int max)
    {
        bool Ok(JsonElement e) => (eras.Count == 0 || eras.Contains(J.S(e, "era"))) && (map == "" || J.S(e, "id") == map);
        var set = Rows("setup_*.json").Where(e => Ok(e) && seeds.Contains(J.I(e, "seed"))).GroupBy(e => J.S(e, "era")).SelectMany(g => g.Take(max)).ToList();
        if (set.Count == 0) { Console.WriteLine("没有符合条件的会战开局"); return 1; }
        var res = new Res[set.Count]; var sw = Stopwatch.StartNew();
        Parallel.For(0, set.Count, new ParallelOptions { MaxDegreeOfParallelism = thr }, i => res[i] = Fight(set[i], J.I(set[i], "seed"))); foreach (var r in res.Where(r => r.Err != null).Take(10)) Console.WriteLine($"出错 {r.Era} {r.Map}：{r.Err}");
        // 过滤地图、种子或只跑前几场时，不能拿整个年代的网页均值和这个子集比较。
        // CSV 保留所有本地场次。只有双方都有结果、开局人数和攻守一致的才进入并排统计。
        static (string, string, int, int, int) Key(Res r) => (r.Era, r.Map, r.Seed, r.Def, r.Men);
        var completed = res.Where(r => r.Err == null).ToDictionary(Key);
        var web = Rows("bat*.json").Where(Ok).Select(Web).Where(r => completed.ContainsKey(Key(r))).ToList();
        Console.WriteLine($"本地完成 {completed.Count} 场，用时 {sw.Elapsed.TotalSeconds:0} 秒。与网页配对 {web.Count} 场，以下仅统计配对样本（网页 → 本地）。");
        if (web.Count != completed.Count) Console.WriteLine($"另有 {completed.Count - web.Count} 场无对应网页记录，仅列在 battle.csv。");
        if (web.Count > 0) Console.WriteLine("年代   场数      时长          首个伤亡      南方胜率      南方损失      北方损失      胜方损失      败方损失      枪箭/炮/白刃/踩踏/其他");
        var csv = new StringBuilder("ver,era,map,seed,win,def,men,t,first,loss0,loss1,shot,gun,melee,tram,other,ms\n"); foreach (var (v, l) in new[] { ("web", (IEnumerable<Res>)web), ("new", res) }) foreach (var r in l) csv.Append($"{v},{r.Era},{r.Map},{r.Seed},{r.Win},{r.Def},{r.Men},{N(r.T)},{N(r.First)},{N(r.Loss[0])},{N(r.Loss[1])},{string.Join(',', r.Cause.Select(c => N(c)))},{N(r.Ms, "0")}\n"); File.WriteAllText(Path.Combine(OutDir, "battle.csv"), csv.ToString(), new UTF8Encoding(true));
        foreach (var E in GameDb.Get.Eras)
        {
            var w = web.Where(r => r.Era == E.Key).ToList(); var q = w.Select(r => completed[Key(r)]).ToList(); if (q.Count == 0) continue; string Two(Func<List<Res>, float> f, Func<float, string> s) => $"{s(f(w)),5} → {s(f(q)),-5}"; float WL(List<Res> l, bool win) => Mean(l.Where(r => r.Win is 0 or 1).Select(r => r.Loss[win ? r.Win : 1 - r.Win]));
            Console.WriteLine($"{E.Key,-5}{w.Count,3}/{q.Count,-3} {Two(l => Mean(l.Select(r => r.T)), v => N(v, "0"))} {Two(l => Mean(l.Select(r => r.First)), v => N(v, "0"))} {Two(l => Mean(l.Select(r => r.Win == 0 ? 1f : 0)), P)} {Two(l => Mean(l.Select(r => r.Loss[0])), P)} {Two(l => Mean(l.Select(r => r.Loss[1])), P)} {Two(l => WL(l, true), P)} {Two(l => WL(l, false), P)} {string.Join('/', Enumerable.Range(0, 5).Select(i => N(Mean(w.Select(r => r.Cause[i])) * 100, "0")))} → {string.Join('/', Enumerable.Range(0, 5).Select(i => N(Mean(q.Select(r => r.Cause[i])) * 100, "0")))}  {N(Mean(q.Select(r => r.Ms)) / 1000, "0.0")} 秒/场");
        }
        return res.Any(r => r.Err != null) ? 1 : 0;
    }

    // ---------- 单挑 ----------
    sealed class Du { public string Era, Mode, A, B; public float D, T, First; public int[] N0; public float[] Lw = new float[2], Ln = new float[2]; public bool[] Bw = new bool[2], Bn = new bool[2]; public string Err; }
    static readonly (string id, float x, float z) Old = ("新奥尔良", -100, 0), Late = ("阿拉曼", 450, 150); // 网页版跑单挑用的两块平地
    static void Duel(Du q, float lim)
    {
        try
        {
            var db = GameDb.Get; bool ww = db.Era[q.Era].Modern; var ar = ww ? Late : Old; var s = new BattleSetup { MapFile = Skirmish.Map(ar.id).Path, Seed = 1020, TimeLimit = 3600 };
            for (int i = 0; i < 2; i++) { var k = db.Kind[i == 0 ? q.A : q.B]; var f = new FactionSetup { Nation = k.Nat, Era = q.Era, HomeZ = i == 0 ? 680 : -680, HomeDir = i == 0 ? MathF.PI : 0 }; f.Units.Add(new UnitSetup { Kind = k.Id, Men = q.N0[i], X = ar.x, Z = ar.z + (i == 0 ? 1 : -1) * q.D / 2, Dir = i == 0 ? MathF.PI : 0, Form = FormOf(k.Cls == Cls.Art ? "battery" : "line", k) }); s.Factions.Add(f); }
            var b = new Battle(s) { Serial = true }; foreach (var f in b.Fac) f.Cmd = null; var U = b.Units; var go = Order.Attack(1, q.Mode == "rush", q.Mode == "rush"); if (q.Mode != "fire") b.Cmd(U[0], go); float brk = -1;
            while (b.T < lim) { b.Step(); if (q.Mode == "rush" && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go); if (q.First == 0 && b.Events.Any(e => e.T == EvT.Fall)) q.First = b.T; b.Events.Clear(); for (int i = 0; i < 2; i++) if (!q.Bn[i] && (U[i].State != UState.Ok || U[i].N < 1)) { q.Bn[i] = true; brk = b.T; } if (U[0].N < 1 || U[1].N < 1 || q.Bn[0] && q.Bn[1] || brk >= 0 && b.T > brk + 8) break; }
            q.T = b.T; for (int i = 0; i < 2; i++) q.Ln[i] = 1 - (float)U[i].N / U[i].N0;
        }
        catch (Exception x) { q.Err = x.GetType().Name + " " + x.Message + " " + x.StackTrace?.Split('\n').FirstOrDefault()?.Trim(); }
    }
    static int Duels(HashSet<string> eras, HashSet<string> modes, int thr, int step)
    {
        var L = Rows("duel*_*.json").Where(e => !(GameDb.Get.Era[J.S(e, "era")].Modern && J.S(e, "mode") == "fire")).Where(e => (eras.Count == 0 || eras.Contains(J.S(e, "era"))) && modes.Contains(J.S(e, "mode"))).Where((_, i) => i % step == 0).Select(e => { var n0 = Nums(e, "n0"); var n = Nums(e, "n"); var b = Nums(e, "brk"); return new Du { Era = J.S(e, "era"), Mode = J.S(e, "mode"), A = J.S(e, "a"), B = J.S(e, "b"), D = J.F(e, "d"), N0 = [(int)n0[0], (int)n0[1]], Lw = [1 - n[0] / n0[0], 1 - n[1] / n0[1]], Bw = [b[0] >= 0, b[1] >= 0] }; }).ToArray(); var sw = Stopwatch.StartNew(); var db = GameDb.Get;
        Parallel.ForEach(L, new ParallelOptions { MaxDegreeOfParallelism = thr }, q => Duel(q, q.Mode == "fire" ? 60 : q.Mode == "att" ? 240 : db.Era[q.Era].Modern ? 120 : 90)); foreach (var q in L.Where(q => q.Err != null).Take(10)) Console.WriteLine($"出错 {q.Era} {q.A}→{q.B}：{q.Err}");
        Console.WriteLine($"{L.Length} 场，{sw.Elapsed.TotalSeconds:0} 秒。每格：网页版 → 新版；一致＝谁吃亏判断相同（网页版差距大于 15 点的场次里）；名次＝吃亏程度的排名相关"); Console.WriteLine("年代  打法   场数   甲损失         乙损失         甲溃           乙溃           一致   名次");
        foreach (var g in L.Where(q => q.Err == null).GroupBy(q => (db.Era[q.Era].I, q.Era, q.Mode)).OrderBy(g => g.Key)) { var l = g.ToList(); var dec = l.Where(q => MathF.Abs(q.Lw[0] - q.Lw[1]) > .15f).ToList(); string T(Func<Du, float> a, Func<Du, float> b) => $"{P(Mean(l.Select(a))),4} → {P(Mean(l.Select(b))),-5}"; Console.WriteLine($"{g.Key.Era,-5} {g.Key.Mode,-5} {l.Count,4}   {T(q => q.Lw[0], q => q.Ln[0])}   {T(q => q.Lw[1], q => q.Ln[1])}   {T(q => q.Bw[0] ? 1 : 0, q => q.Bn[0] ? 1 : 0)}   {T(q => q.Bw[1] ? 1 : 0, q => q.Bn[1] ? 1 : 0)}   {(dec.Count > 0 ? P(Mean(dec.Select(q => (q.Lw[0] - q.Lw[1]) * (q.Ln[0] - q.Ln[1]) > 0 ? 1f : 0))) : "—"),4}   {N(Rank(l.Select(q => (q.Lw[0] - q.Lw[1], q.Ln[0] - q.Ln[1])).ToList()), "0.00")}"); }
        // 每个兵种：平均让对方损失减去自己损失，按兵力折算；差得最多的列出来
        var score = L.Where(q => q.Err == null).SelectMany(q => new[] { (q.Era, k: q.A, w: q.Lw[1] - q.Lw[0], n: q.Ln[1] - q.Ln[0]), (q.Era, k: q.B, w: q.Lw[0] - q.Lw[1], n: q.Ln[0] - q.Ln[1]) }).GroupBy(q => (q.Era, q.k)).Select(g => (g.Key.Era, g.Key.k, w: g.Average(q => q.w), n: g.Average(q => q.n), c: g.Count())).ToList(); Console.WriteLine("和网页版差得最多的兵种（交换比差，正数是占便宜）："); foreach (var q in score.OrderByDescending(q => MathF.Abs(q.n - q.w)).Take(24)) Console.WriteLine($"  {q.Era,-4} {q.k,-8} {db.Kind[q.k].Label,-10} {q.w,6:0.00} → {q.n,6:0.00}   {q.c} 场");
        var csv = new StringBuilder("era,mode,a,b,d,menA,menB,webLossA,webLossB,newLossA,newLossB,webBrokeA,webBrokeB,newBrokeA,newBrokeB,first,t\n"); foreach (var q in L) csv.Append($"{q.Era},{q.Mode},{q.A},{q.B},{N(q.D)},{q.N0[0]},{q.N0[1]},{N(q.Lw[0])},{N(q.Lw[1])},{N(q.Ln[0])},{N(q.Ln[1])},{(q.Bw[0] ? 1 : 0)},{(q.Bw[1] ? 1 : 0)},{(q.Bn[0] ? 1 : 0)},{(q.Bn[1] ? 1 : 0)},{N(q.First)},{N(q.T)}\n"); File.WriteAllText(Path.Combine(OutDir, "duel.csv"), csv.ToString(), new UTF8Encoding(true)); return L.Any(q => q.Err != null) ? 1 : 0;
    }

    // ---------- 网页版的基准 ----------
    static int Base()
    {
        var db = GameDb.Get; var web = Rows("bat*.json").Select(Web).ToList(); var rows = Rows("bat*.json").ToList(); var s = new StringBuilder(); string M(IEnumerable<float> v) { var l = v.Where(float.IsFinite).OrderBy(x => x).ToArray(); return l.Length == 0 ? "—" : N(l[l.Length / 2], "0"); } string R(IEnumerable<float> v) { var l = v.Where(float.IsFinite).OrderBy(x => x).ToArray(); return l.Length == 0 ? "—" : $"{l[l.Length / 10]:0}–{l[l.Length * 9 / 10]:0}"; }
        s.Append("# Measured baseline of the web game\n\nGenerated by `Bench.dll calib base` from headless runs of the web simulation (raw rows: `data/local/stat`). Both sides are led by the web AI at standard skill, automatic balanced armies of 10,000 funds, 20 minute limit, clear noon, historic nations and maps. Side 0 is the south side (web z > 0). \"Loss\" is dead / start (web has no wounded; compare with Disabled + Dead). These numbers are what \"same-era balance close to the web game\" means.\n\n");
        s.Append("## 1. Whole battles per era\n\n| era | battles | men both sides | length s, median (10-90 %) | first death s | south wins | loss winner | loss loser | killed by shot / shells / blade / trampling % | ended by time |\n|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var E in db.Eras) { var l = web.Where(r => r.Era == E.Key).ToList(); if (l.Count == 0) continue; float L(bool w) => Mean(l.Where(r => r.Win >= 0).Select(r => r.Loss[w ? r.Win : 1 - r.Win])); int tm = rows.Count(e => J.S(e, "era") == E.Key && (J.S(e, "why") ?? "").StartsWith("时间到")); s.Append($"| {E.Key} | {l.Count} | {N(Mean(l.Select(r => (float)r.Men)), "0")} | {M(l.Select(r => r.T))} ({R(l.Select(r => r.T))}) | {M(l.Select(r => r.First))} | {P(Mean(l.Select(r => r.Win == 0 ? 1f : 0)))} | {P(L(true))} | {P(L(false))} | {string.Join(" / ", Enumerable.Range(0, 4).Select(i => N(Mean(l.Select(r => r.Cause[i])) * 100, "0")))} | {tm} |\n"); }
        // 战斗中两边剩余战力随时间的平均走势
        s.Append("\n## 2. Course of a battle: mean strength of both sides (share of start) at given times\n\n| era | 60 s | 120 s | 180 s | 240 s | 300 s | 420 s | 600 s | 900 s |\n|---|---|---|---|---|---|---|---|---|\n"); int[] ts = [60, 120, 180, 240, 300, 420, 600, 900];
        foreach (var E in db.Eras) { var l = rows.Where(e => J.S(e, "era") == E.Key).ToList(); if (l.Count == 0) continue; s.Append($"| {E.Key} |"); foreach (int t in ts) { var v = l.Select(e => { float x = float.NaN; foreach (var q in e.GetProperty("line").EnumerateArray()) if (Math.Abs(q[0].GetInt32() - t) <= 1 && q.GetArrayLength() >= 5) x = (q[1].GetSingle() + q[2].GetSingle()) / 2; return x; }).Where(float.IsFinite).ToList(); s.Append(v.Count > 0 ? $" {N(v.Average())} ({v.Count}) |" : " — |"); } s.Append('\n'); }
        s.Append("\nIn brackets: battles still running at that time.\n\n## 3. Duels of single units on flat open ground\n\n`rush`: A charges from 120 m (modern 160 m), B holds. `fire`: both stand at .55 of the shorter range for 60 s. `att` (modern): A gets an ordinary attack order from 130 m, B holds, 240 s. A is broken or B is broken: routed or destroyed.\n\n| era | mode | duels | loss A | loss B | A broken | B broken | no kills | first death s | length s |\n|---|---|---|---|---|---|---|---|---|---|\n");
        var du = Rows("duel*_*.json").Where(e => !(db.Era[J.S(e, "era")].Modern && J.S(e, "mode") == "fire")).ToList(); float L0(JsonElement e, int i) => 1 - Nums(e, "n")[i] / Nums(e, "n0")[i];
        foreach (var g in du.GroupBy(e => (db.Era[J.S(e, "era")].I, J.S(e, "era"), J.S(e, "mode"))).OrderBy(g => g.Key)) { var l = g.ToList(); s.Append($"| {g.Key.Item2} | {g.Key.Item3} | {l.Count} | {P(Mean(l.Select(e => L0(e, 0))))} | {P(Mean(l.Select(e => L0(e, 1))))} | {P(Mean(l.Select(e => Nums(e, "brk")[0] >= 0 ? 1f : 0)))} | {P(Mean(l.Select(e => Nums(e, "brk")[1] >= 0 ? 1f : 0)))} | {P(Mean(l.Select(e => Nums(e, "kills").Sum() == 0 ? 1f : 0)))} | {M(l.Where(e => J.F(e, "first") > 0).Select(e => J.F(e, "first")))} | {N(Mean(l.Select(e => J.F(e, "t"))), "0")} |\n"); }
        // 同类对同类：谁打谁
        s.Append("\n## 4. Class against class in rush duels (attacker loss / defender loss, share of duels in which the defender breaks)\n\n| attacker → defender | before 1914 | 1914 and later |\n|---|---|---|\n"); string Cl(string k) { var K = db.Kind[k]; return K.Big == BigK.Elephant ? "elephant" : K.Big == BigK.Chariot ? "chariot" : K.Cls == Cls.Veh ? "vehicle" : K.Cls == Cls.Cav ? "cavalry" : K.Cls == Cls.Art ? "gun" : !K.Modern && K.Range <= 0 ? "melee foot" : K.Modern ? "squad" : "missile foot"; }
        foreach (var g in du.Where(e => J.S(e, "mode") == "rush").GroupBy(e => (Cl(J.S(e, "a")), Cl(J.S(e, "b")))).OrderBy(g => g.Key)) { string C2(bool m) { var l = g.Where(e => db.Era[J.S(e, "era")].Modern == m).ToList(); return l.Count == 0 ? "—" : $"{P(Mean(l.Select(e => L0(e, 0))))} / {P(Mean(l.Select(e => L0(e, 1))))}, {P(Mean(l.Select(e => Nums(e, "brk")[1] >= 0 ? 1f : 0)))} (n={l.Count})"; } s.Append($"| {g.Key.Item1} → {g.Key.Item2} | {C2(false)} | {C2(true)} |\n"); }
        s.Append("\n## 5. Notes\n\n- A lone modern squad lying still in the open is not seen beyond 55-200 m by the web rules, so two holding squads never fire at each other; in whole battles fire opens early because machine guns, guns and aircraft find targets.\n- Seeds: pre-1914 eras 1 and 2, modern eras 1 to 3, one historic army draw per seed. The exact starts are in `data/local/stat/setup_*.json`.\n- Random spread between seeds of the same battle is large; compare era means, not single battles.\n"); string file = Path.Combine(Paths.Data, "..", "docs", "spec", "baseline.md"); File.WriteAllText(file, s.ToString(), new UTF8Encoding(false)); Console.WriteLine($"{web.Count} 场会战，{du.Count} 场单挑 → {Path.GetFullPath(file)}"); return 0;
    }
}
