using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 近现代步兵小队的测试：squadtest info|duel|fire|cover|trench|storm|charge|tank|speed [键=值…]
public static class SquadTest
{
    static Dictionary<string, string> _o; static string G(string k, string d) => _o.GetValueOrDefault(k, d); static int Gi(string k, int d) => int.Parse(G(k, d.ToString())); static string[] Gs(string k, string d) => G(k, d).Split(',', StringSplitOptions.RemoveEmptyEntries); static string P(double v) => double.IsFinite(v) ? $"{v * 100:0}%" : "—";
    public static int Run(string[] a)
    {
        _o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); return (a.Length > 0 ? a[0] : "") switch { "info" => Info(), "duel" => Duel(), "trace" => Trace(), "fire" => Fire(), _ => 1 };
    }

    // ---- 摆场子 ----
    static (string id, float x, float z) Flat = ("阿拉曼", 450, 150);
    static BattleSetup Two(string ka, string kb, float d, uint seed, int na = 0, int nb = 0, string map = null, float x = float.NaN, float z = 0)
    {
        if (float.IsNaN(x)) { x = Flat.x; z = Flat.z; } var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(map ?? Flat.id).Path, Seed = seed, TimeLimit = 3600 }; for (int i = 0; i < 2; i++) { var k = db.Kind[i == 0 ? ka : kb]; var f = new FactionSetup { Nation = k.Nat, Era = db.Eras.First(e => e.Gen == k.Gen).Key, HomeZ = i == 0 ? 680 : -680, HomeDir = i == 0 ? MathF.PI : 0 }; f.Units.Add(new UnitSetup { Kind = k.Id, Men = i == 0 ? na : nb, X = x, Z = z + (i == 0 ? 1 : -1) * d / 2, Dir = i == 0 ? MathF.PI : 0, Form = k.Modern ? Form.Loose : Form.Line }); s.Factions.Add(f); } return s;
    }
    static Battle New(BattleSetup s, bool serial = true) { var b = new Battle(s) { Serial = serial }; foreach (var f in b.Fac) f.Cmd = null; return b; }

    // ---- 和网页版记录的单挑比（只取步兵对步兵）----
    sealed class Du { public string Era, Mode, A, B; public float D; public int[] N0; public float[] Lw = new float[2], Ln = new float[2], Bw = new float[2], Bn = new float[2]; public float Tw, T; public int[] C = new int[26]; }
    static float[] Nums(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(v => v.GetSingle()).ToArray();
    static int Duel()
    {
        var db = GameDb.Get; var eras = Gs("era", "ww,w2,c6,c8").ToHashSet(); var modes = Gs("mode", "att,rush").ToHashSet(); int step = Gi("step", 1), seeds = Gi("seeds", 1); bool Foot(string k) => db.Kind[k].Cls is Cls.Inf or Cls.Gen; string only = G("kind", ""); var L = new List<Du>(); foreach (var f in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "duel*_*.json").OrderBy(f => f)) foreach (var e in JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray())
            { if (!eras.Contains(J.S(e, "era")) || !modes.Contains(J.S(e, "mode")) || !Foot(J.S(e, "a")) || !Foot(J.S(e, "b")) || only != "" && J.S(e, "a") != only && J.S(e, "b") != only) continue; var n0 = Nums(e, "n0"); var n = Nums(e, "n"); var b = Nums(e, "brk"); L.Add(new Du { Era = J.S(e, "era"), Mode = J.S(e, "mode"), A = J.S(e, "a"), B = J.S(e, "b"), D = J.F(e, "d"), N0 = [(int)n0[0], (int)n0[1]], Lw = [1 - n[0] / n0[0], 1 - n[1] / n0[1]], Bw = [b[0] >= 0 ? 1 : 0, b[1] >= 0 ? 1 : 0], Tw = J.F(e, "t") }); }
        L = L.Where((_, i) => i % step == 0).ToList(); var sw = Stopwatch.StartNew(); Parallel.ForEach(L, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { for (int k = 0; k < seeds; k++) One(q, (uint)(1020 + k * 77), 1f / seeds); });
        Console.WriteLine($"{L.Count} 场 ×{seeds}，{sw.Elapsed.TotalSeconds:0} 秒。网页版 → 新版"); Console.WriteLine("年代  打法   场数   甲损失        乙损失        甲溃          乙溃          时长        一致"); foreach (var g in L.GroupBy(q => (q.Era, q.Mode)).OrderBy(g => db.Era[g.Key.Era].I)) { var l = g.ToList(); string T(Func<Du, float> x, Func<Du, float> y) => $"{P(l.Average(x)),4} → {P(l.Average(y)),-5}"; var dec = l.Where(q => MathF.Abs(q.Lw[0] - q.Lw[1]) > .15f).ToList(); Console.WriteLine($"{g.Key.Era,-5} {g.Key.Mode,-5} {l.Count,4}  {T(q => q.Lw[0], q => q.Ln[0])}  {T(q => q.Lw[1], q => q.Ln[1])}  {T(q => q.Bw[0], q => q.Bn[0])}  {T(q => q.Bw[1], q => q.Bn[1])}  {l.Average(q => q.Tw),3:0} → {l.Average(q => q.T),-3:0}   {(dec.Count > 0 ? P(dec.Average(q => (q.Lw[0] - q.Lw[1]) * (q.Ln[0] - q.Ln[1]) > 0 ? 1 : 0)) : "—")}"); string Cs(int f) { var c = Enumerable.Range(0, 13).Select(i => l.Sum(q => q.C[f * 13 + i])).ToArray(); return string.Join(" ", Enumerable.Range(0, 13).Where(i => c[i] > 0).Select(i => $"{(Cause)i} {P((double)c[i] / c.Sum())}")); } Console.WriteLine($"        甲死于 {Cs(0)}；乙死于 {Cs(1)}"); }
        var sc = L.SelectMany(q => new[] { (q.Era, k: q.A, w: q.Lw[1] - q.Lw[0], n: q.Ln[1] - q.Ln[0]), (q.Era, k: q.B, w: q.Lw[0] - q.Lw[1], n: q.Ln[0] - q.Ln[1]) }).GroupBy(q => (q.Era, q.k)).Select(g => (g.Key.Era, g.Key.k, w: g.Average(q => q.w), n: g.Average(q => q.n), c: g.Count())).ToList(); Console.WriteLine($"交换比差得最多的兵种（正数占便宜），平均差 {sc.Average(q => MathF.Abs(q.n - q.w)):0.00}："); foreach (var q in sc.OrderByDescending(q => MathF.Abs(q.n - q.w)).Take(Gi("top", 16))) Console.WriteLine($"  {q.Era,-4} {q.k,-8} {db.Kind[q.k].Label,-10} {q.w,6:0.00} → {q.n,6:0.00}   {q.c} 场");
        if (G("list", "") != "") foreach (var q in L) Console.WriteLine($"  {q.Era} {q.Mode,-4} {q.A,-8} {q.B,-8} 损失 {P(q.Lw[0])}/{P(q.Lw[1])} → {P(q.Ln[0])}/{P(q.Ln[1])}  溃 {q.Bw[0]}/{q.Bw[1]} → {q.Bn[0]:0.#}/{q.Bn[1]:0.#}  {q.Tw:0} → {q.T:0} 秒"); return 0;
    }
    static void One(Du q, uint seed, float w)
    {
        var b = New(Two(q.A, q.B, q.D, seed, q.N0[0], q.N0[1])); var U = b.Units; var go = Order.Attack(1, q.Mode == "rush", q.Mode == "rush"); b.Cmd(U[0], go); float brk = -1, lim = q.Mode == "att" ? 240 : 120; var bn = new bool[2]; while (b.T < lim)
        {
            b.Step(); foreach (var e in b.Events) if (e.T == EvT.Fall) q.C[e.Fac * 13 + e.C]++; b.Events.Clear(); if (q.Mode == "rush" && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go); for (int i = 0; i < 2; i++) if (!bn[i] && (U[i].State != UState.Ok || U[i].N < 1)) { bn[i] = true; brk = b.T; } if (U[0].N < 1 || U[1].N < 1 || bn[0] && bn[1] || brk >= 0 && b.T > brk + 8) break;
        }
        q.T += b.T * w; for (int i = 0; i < 2; i++) { q.Ln[i] += (1 - (float)U[i].N / U[i].N0) * w; q.Bn[i] += bn[i] ? w : 0; }
    }
    // 看一场的过程：每 dt 秒打一行
    static int Trace()
    {
        var b = New(Two(G("a", "wb_rif"), G("b", "wd_rif"), Gi("d", 130), (uint)Gi("seed", 1020))); var U = b.Units; string mode = G("mode", "att"); var go = Order.Attack(1, mode == "rush", mode == "rush"); if (mode != "hold") b.Cmd(U[0], go); int dt = Gi("dt", 4); var c = new int[2]; var M = b.M; var by = new Dictionary<string, int>();
        while (b.T < Gi("t", 120) && U[0].N > 0 && U[1].N > 0)
        {
            b.Step(); foreach (var e in b.Events) { if (e.T == EvT.Shot) c[e.A]++; else if (e.T is EvT.Msg) Console.WriteLine($"      {b.T:0.0} {e.S}"); else if (e.T is EvT.Throw or EvT.Launch) Console.WriteLine($"      {b.T:0.0} {U[e.A].Name} {(e.T == EvT.Throw ? "投" : "射")} {e.B}"); else if (e.T == EvT.Fall) { string k = $"{e.Fac}<{(Cause)e.C}"; by[k] = by.GetValueOrDefault(k) + 1; } } b.Events.Clear(); if (mode == "rush" && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go);
            if (b.Tick % (20 * dt) == 0) { Console.WriteLine($"{b.T,5:0} 距{M0.Hyp(U[0].X - U[1].X, U[0].Z - U[1].Z),4:0} " + string.Join(" | ", U.Select(u => $"{u.N,2}/{u.N0} {u.State,-4} 士{u.Morale,3:0} 压{u.Sup,3:0} 震{u.Shock,3:0} {(u.Low ? "低" : "  ")}{(u.Pinned ? "趴" : "  ")} 掩{u.Cover:0.0} {u.Order.T,-6} 动{Enumerable.Range(u.O, u.N0).Count(i => M.Alive[i] == 1 && M.V[i] > .1f),2} 站{Enumerable.Range(u.O, u.N0).Count(i => M.Alive[i] == 1 && M.Sta[i] == Pose.Stand),2} 蹲{Enumerable.Range(u.O, u.N0).Count(i => M.Alive[i] == 1 && M.Sta[i] == Pose.Crouch),2} 枪{c[u.Id],3} 白{Enumerable.Range(u.O, u.N0).Count(i => M.Alive[i] == 1 && M.Foe[i] >= 0),2} 伤{Enumerable.Range(u.O, u.N0).Sum(i => M.Alive[i] == 1 ? M.Wounds[i] : 0)}"))); c[0] = c[1] = 0; }
        }
        foreach (var q in by) Console.WriteLine($"阵营 {q.Key} {q.Value}"); return 0;
    }

    // ---- 打靶：一个班朝不还手的靶子打一分钟，不同距离、姿势 ----
    static int Fire()
    {
        // 网页版：每次扣扳机打倒站着的人的机会，距离 10 25 50 100 200 300；蹲 ×.56，趴 ×.30
        var web = new Dictionary<string, (float[] d, float[] p)> { ["rif"] = ([10, 25, 50, 100, 200, 300], [.173f, .111f, .056f, .019f, .0063f, .0034f]) }; string ka = G("a", "wb_rif"), kb = G("b", "wd_rif"); int runs = Gi("runs", 6); var db = GameDb.Get; if (G("nade", "0") == "0") { db.Kind[ka].Gr = 0; db.Kind[ka].Rg = 0; } Console.WriteLine($"{ka} → {kb}，每格：每分钟扣几次扳机、每次打倒几成、每分钟打倒几个、每次扣扳机的压制");
        foreach (string pose in Gs("pose", "stand,crouch,prone")) { string line = $"{pose,-7}"; foreach (string ds in Gs("d", "25,50,100,200,300")) { float d = float.Parse(ds); long shots = 0, hits = 0; double time = 0, sup = 0; int sn = 0; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, k => { var b = New(Two(ka, kb, d, (uint)(77 + k))); var U = b.Units; U[1].Will = false; int sh = 0, n0 = U[1].N; double su = 0; int c = 0; float s0 = 0; if (U[1].Brain is SquadBrain q) q.Mode = pose == "stand" ? 1 : pose == "crouch" ? 2 : 3; if (U[0].Brain is SquadBrain qa) qa.Mode = 1; U[1].Morale = U[1].MoraleMax = 900; while (b.T < 60 && U[1].N > n0 / 3) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Shot && e.A == 0) sh++; b.Events.Clear(); U[1].Shock = 0; if (U[1].Sup > 0) su += MathF.Max(0, U[1].Sup - s0 + .18f); if (U[1].Sup > 60) U[1].Sup = 0; s0 = U[1].Sup; c++; U[1].Will = false; } lock (l) { shots += sh; hits += n0 - U[1].N; time += b.T; sup += su; sn++; } }); line += $" | {d,3} 米 {shots / time * 60,4:0} {(double)hits / Math.Max(1, shots):0.0000} {hits / time * 60,5:0.0} 压{sup / Math.Max(1, shots),4:0.0}"; } Console.WriteLine(line); }
        return 0;
    }

    static int Info()
    {
        var db = GameDb.Get; var ph = PhysDb.Get; foreach (var k in db.Kinds.Where(k => k.Modern && k.Cls is Cls.Inf or Cls.Gen && k.Modern))
        {
            var p = ph.Of(k); Console.WriteLine($"{k.Id,-10} {k.Label} n{k.Men} ￥{k.Cost} 士气{k.Mor} acc{k.Acc} r{k.Range} gr{k.Gr} rg{k.Rg} fst{k.Fst} {(k.Sto ? "sto " : "")}{(k.Snp ? "snp " : "")}{(k.FoeV ? "foeV " : "")}{(k.Aam ? "aam " : "")}{(k.Hill ? "hill " : "")}run{k.RunK} msl{k.Msl} | {string.Join(' ', k.Arms)} | PaK{p.PaK} SaK{p.SaK} {k.Nat} hg={ph.Grenade(k.Nat)?.Key} vt={ph.AtGrenade(k.Nat)?.Key} rg={ph.RifleGrenade(k.Nat)?.Key} fst={ph.Tube(k.Nat)?.Key} mel={p.Melee}");
        }
        foreach (var x in ph.Weapons.Where(x => x != null && (db.Arm.ContainsKey(x.Key.Split('.')[0]) || x.Key.StartsWith("hg_") || x.Key.StartsWith("rg_") || x.Key.StartsWith("vt_") || x.Key.StartsWith("fst_") || x.Key == "pzf"))) { db.Arm.TryGetValue(x.Key.Split('.')[0], out var A); Console.WriteLine($"{x.Key,-14} {x.Name} t={A?.T} R{x.Range} cyc{x.Cycle:0.##} rl{x.Reload:0.#} mag{x.MagN} per{x.Per} nb{A?.Nb} sp{A?.Sp} wf{x.WalkF} Pa{x.Pa:0.###} Sa{x.Sa * 1000:0.#} Sm{x.Sm * 1000:0.#} v{x.Ammo.V0} fuze{x.Ammo.Fuze} guide{x.Ammo.Guide} hi{x.High} jam{A?.Jam} my{x.MuzzleY} tnt{ph.Tnt(x.Ammo):0.###} sup{x.Ammo.Sup}"); }
        return 0;
    }
}
