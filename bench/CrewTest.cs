using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 近现代机枪组、迫击炮、步兵炮、反坦克炮、榴弹炮、导弹组的测试：crewtest info|duel|… [键=值…]
public static class CrewTest
{
    static Dictionary<string, string> _o; static string G(string k, string d) => _o.GetValueOrDefault(k, d); static int Gi(string k, int d) => int.Parse(G(k, d.ToString())); static string[] Gs(string k, string d) => G(k, d).Split(',', StringSplitOptions.RemoveEmptyEntries); static string P(double v) => double.IsFinite(v) ? $"{v * 100:0}%" : "—";
    static readonly GameDb Db = GameDb.Get; static readonly PhysDb Ph = PhysDb.Get;
    public static int Run(string[] a)
    {
        _o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); Tune(); return (a.Length > 0 ? a[0] : "") switch { "info" => Info(), "duel" => Duel(), "mg" => MgT(), "zone" => Zone1(), "gun" => GunT(), "set" => SetT(), _ => 1 };
    }

    // 试校准系数：cal=迫击炮.SaK=1.5,xd_88.ReloadK=1.2（类名或者兵种号），临时乘在 phys/kinds.json 的结果上
    static void Tune() { foreach (string s in Gs("cal", "")) { var p = s.Split('.', 2); var q = p[1].Split('='); float x = float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture); foreach (var k in Db.Kinds) if (k.Id == p[0] || k.Modern && What(k.Id) == p[0]) { var v = Ph.Of(k); switch (q[0]) { case "SaK": v.SaK *= x; break; case "PaK": v.PaK *= x; break; case "ReloadK": v.ReloadK *= x; break; case "CasK": v.CasK *= x; break; case "SupK": v.SupK *= x; break; default: throw new ArgumentException(s); } } } }

    // ---- 摆场子 ----
    static readonly (string id, float x, float z) Flat = ("阿拉曼", 450, 150);
    static BattleSetup Two(string ka, string kb, float d, uint seed, int na = 0, int nb = 0) { var s = new BattleSetup { MapFile = Skirmish.Map(Flat.id).Path, Seed = seed, TimeLimit = 3600 }; for (int i = 0; i < 2; i++) { var k = Db.Kind[i == 0 ? ka : kb]; var f = Fac(k, i); f.Units.Add(new UnitSetup { Kind = k.Id, Men = i == 0 ? na : nb, X = Flat.x, Z = Flat.z + (i == 0 ? 1 : -1) * d / 2, Dir = i == 0 ? MathF.PI : 0, Form = FormOf(k) }); s.Factions.Add(f); } return s; }
    static FactionSetup Fac(Kind k, int i) => new() { Nation = k.Nat ?? PhysDb.NatOf(k), Era = Db.Eras.First(e => e.Gen == k.Gen).Key, Team = i, HomeZ = i == 0 ? 680 : -680, HomeDir = i == 0 ? MathF.PI : 0 }; static Form FormOf(Kind k) => k.Modern ? k.Cls == Cls.Art ? Form.Battery : Form.Loose : Form.Line;
    static BattleSetup Many(string map, uint seed, params (string kind, int fac, float x, float z, float dir)[] L) { var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600 }; int nf = L.Max(q => q.fac) + 1; for (int i = 0; i < nf; i++) { var f = Fac(Db.Kind[L.First(q => q.fac == i).kind], i); foreach (var q in L) if (q.fac == i) f.Units.Add(new UnitSetup { Kind = q.kind, X = q.x, Z = q.z, Dir = q.dir, Form = FormOf(Db.Kind[q.kind]) }); s.Factions.Add(f); } return s; }
    static Battle New(BattleSetup s, bool serial = true) { var b = new Battle(s) { Serial = serial }; foreach (var f in b.Fac) f.Cmd = null; return b; }

    static int Info()
    {
        foreach (var k in Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art)) { var f = Ph.GunOf(k); var p = Ph.Of(k); Console.WriteLine($"{k.Id,-7} {k.Gen} {k.Label} 人{k.Men} 价{k.Cost} {(k.Mg ? "机枪 " : "")}{(k.Mo ? "迫击 " : "")}{(k.Lob ? "曲 " : "")}{(k.Bl ? "bl " : "")}{(k.At ? "反坦 " : "")}{(k.Aa ? "防空 " : "")}{(k.Rl ? "无后 " : "")}{(k.Hand ? "手推 " : "")}{(k.Aag ? "高炮 " : "")}{(k.Ags ? "榴发 " : "")}{(k.Hill ? "山 " : "")}射{k.Near}-{k.Range} 隔{k.Reload} 准{k.Acc} 士{k.Mor} 弹{k.Mn} 火箭{k.Rk} 管{k.Tubes} 压{k.Su} 声{k.Ns} 牵{k.Tow} 模{k.Model} 组{k.Crew} 键{k.GunKey} 枪{k.ArmKey}/{string.Join("+", k.Arms)} 导{k.Msl} Sq{p.Squad?.Length} | " + (f == null ? "没有炮" : string.Join(" ", Enumerable.Range(0, 7).Where(i => f.By[i] != null).Select(i => $"{(Rd)i}:{f.By[i].Key}{(f.By[i] == f.Main ? "*" : "")}({f.By[i].Ammo.Key} V{f.By[i].Ammo.V0:0} 发{f.By[i].Per}×{f.By[i].MagN} 周{f.By[i].Cycle} 装{f.By[i].Reload} Sa{f.By[i].Sa * 1000:0.0} Sm{f.By[i].Sm * 1000:0.0} Er{f.By[i].Er} 高{f.By[i].High} Y{f.By[i].MuzzleY} F{f.By[i].MuzzleF} Pa{f.By[i].Pa:0.00} Su{f.By[i].Su:0.00})")))); } return 0;
    }

    // ---- 打靶：对面一个班站着、蹲着、趴着不动也不还手 ----
    static readonly string[] Mgs = ["wb_vic", "wd_mg8", "xb_vic", "xd_mg4", "va_m2", "zr_nsv", "za_mk19"];
    static IEnumerable<Kind> Pickk(string def) { var g = Gs("a", def); return g.SelectMany(s => s.Length <= 2 && Db.Era.ContainsKey(s) ? Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art && k.Gen == Db.Era[s].Gen) : s == "mg" ? Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art && (k.Mg || k.Aag)) : s == "all" ? Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art) : Db.Kind.TryGetValue(s, out var q) ? [q] : []).Where((_, i) => i % Gi("every", 1) == 0); }
    static string Foe0(Kind k) => k.Gen switch { Gen.Ww1 => k.Nat == "wd" ? "wb_rif" : "wd_rif", Gen.Ww2 => "xd_rif", _ => "vr_rif" };
    static void Meek(Battle b, int u, string pose) { var U = b.Units[u]; U.Morale = U.MoraleMax = 900; U.Will = false; U.Shock = 0; if (U.Brain is SquadBrain q) q.Mode = pose == "stand" ? 1 : pose == "crouch" ? 2 : 3; }
    static int MgT()
    {
        string pose = G("pose", "stand"); int runs = Gi("runs", 6); Console.WriteLine($"对面的班{pose}着。每格：每分钟几梭子、每梭子打倒几个（网页版该是几个）、每梭子的压制"); foreach (var k in Pickk(string.Join(",", Mgs))) { var line = $"{k.Id,-8}{k.Label,-12}"; foreach (string ds in Gs("d", "50,100,200,300,450,600")) { float d = float.Parse(ds); if (d > k.Range || d < k.Near) continue; int sh = 0, hit = 0; double time = 0, sup = 0; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { var b = New(Two(k.Id, Foe0(k), d, (uint)(31 + q))); var U = b.Units; int n0 = U[1].N, s = 0; double su = 0; float s0 = 0; while (b.T < 60 && U[1].N > n0 / 2) { Meek(b, 1, pose); U[1].Sup = 0; b.Step(); foreach (var e in b.Events) if (e.T is EvT.Shot or EvT.Gun && e.A == 0) s++; b.Events.Clear(); su += U[1].Sup - s0; s0 = 0; } lock (l) { sh += s; hit += n0 - U[1].N; time += b.T; sup += su; } }); float w = k.Ags ? float.NaN : (k.Nb > 0 ? k.Nb : 5) * (.007f + .05f * k.Acc * MathF.Exp(-d / 250)) * (pose == "stand" ? 1 : pose == "crouch" ? .56f : .3f); line += $" | {d,3} 米 {sh / time * 60,3:0} {(double)hit / Math.Max(1, sh):0.000}({w:0.000}) 压{sup / Math.Max(1, sh),4:0.0}"; } Console.WriteLine(line); }
        return 0;
    }
    // 弹着区：照着空地上一点打两分钟，量子弹落地的左右、远近散布
    static int Zone1()
    {
        foreach (var k in Pickk("wb_vic,wd_mg8,xb_vic")) foreach (string ds in Gs("d", "200,400,600")) { float d = float.Parse(ds); var b = New(Two(k.Id, Foe0(k), 1100, 9)); var U = b.Units[0]; float x = U.X, z = U.Z - d; var o = new Order { T = Ord.Bomb, X = x, Z = z, R = 2, House = -1, Target = -1 }; b.Cmd(U, o); var lx = new List<float>(); var lz = new List<float>(); while (b.T < 60) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Impact && e.A == 0) { lx.Add(e.P.X - x); lz.Add(z - e.P.Z); } b.Events.Clear(); } lx.Sort(); lz.Sort(); float Q(List<float> l, float p) => l.Count == 0 ? float.NaN : l[(int)((l.Count - 1) * p)]; Console.WriteLine($"{k.Id,-8} {d,3} 米：落地 {lx.Count} 颗；左右一半在 {Q(lx, .25f):0.0}..{Q(lx, .75f):0.0}，九成 {Q(lx, .05f):0.0}..{Q(lx, .95f):0.0}；远近一半在 {Q(lz, .25f):0}..{Q(lz, .75f):0}，九成 {Q(lz, .05f):0}..{Q(lz, .95f):0} 米"); }
        return 0;
    }
    // 炮：每分钟几发、每发打倒几个（和按网页版公式对着同一群人掷出来的比）、第几发的弹着离目标多远
    static float WebShell(Kind k, Battle b, Unit e, float d, int adj, ref Rand r)
    {
        var M = b.M; int j = -1; for (int q = 0; q < 20 && j < 0; q++) { int v = e.O + r.I(e.N0); if (M.Here(v)) j = v; } if (j < 0) return 0; float s = (k.Lob ? .034f : k.Gen == Gen.Ww1 ? .013f : .010f) * (1.5f - .2f * adj), D = r.Tri() * d * s * (k.Mo ? 1 : k.Lob ? 1.25f : 1.8f), a = r.Tri() * s * (k.Lob ? .7f : .6f) * d, x = M.X[j] + a, z = M.Z[j] + D, R = k.R * 1.25f, n = 0; for (int i = e.O; i < e.O + e.N0; i++) if (M.Here(i)) { float q = M0.Hyp(M.X[i] - x, M.Z[i] - z); if (q < R) n += MathF.Min(1, k.Kp * (k.Kg > 3 ? .36f : .66f) * (1 - MathF.Pow(q / R, 1.1f)) * (M.Sta[i] == Pose.Prone ? .42f : M.Sta[i] == Pose.Crouch ? .75f : 1)); } return n;
    }
    static int GunT()
    {
        string pose = G("pose", "stand"); int runs = Gi("runs", 6); Console.WriteLine($"对面的班{pose}着。每格：每分钟几发、每发打倒几个（网页版该是几个）、第 1、2、3、4 发以后的弹着平均离目标中心几米"); foreach (var k in Pickk("ww,w2,c6,c8").Where(k => !k.Mg && !k.Aag && k.Msl == null)) { var line = $"{k.Id,-7}{k.Label,-14}"; foreach (string ds in Gs("d", "150,300,600")) { float d = float.Parse(ds); if (d > k.Range || d < k.Near) continue; int sh = 0, hit = 0; double time = 0, web = 0; var off = new double[4]; var on = new int[4]; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { var b = New(Two(k.Id, Foe0(k), d, (uint)(31 + q))); var U = b.Units; int n0 = U[1].N, s = 0, bo = 0; var r = new Rand(5, 0, q, Use.Setup); while (b.T < Gi("t", 90) && U[1].N > n0 / 2) { Meek(b, 1, pose); U[1].Sup = 0; b.Step(); foreach (var e in b.Events) { if (e.T is EvT.Gun or EvT.Launch && e.A == 0) { double v = 0; for (int m = 0; m < 40; m++) v += WebShell(k, b, U[1], d, Math.Min(4, s), ref r); s++; lock (l) web += v / 40; } if (e.T == EvT.Boom && e.F > .02f) { int c = Math.Min(3, bo++); lock (l) { on[c]++; off[c] += Math.Min(60, M0.Hyp(e.P.X - U[1].X, e.P.Z - U[1].Z)); } } } b.Events.Clear(); } lock (l) { sh += s; hit += n0 - U[1].N; time += b.T; } }); line += $" | {d,3} 米 {sh / time * 60,4:0.0} {(double)hit / Math.Max(1, sh):0.00}({web / Math.Max(1, sh):0.00}) {string.Join(" ", off.Select((v, i) => on[i] > 0 ? $"{v / on[i]:0}" : "—"))}"; } Console.WriteLine(line); }
        return 0;
    }
    // 挪 40 米再架好：几秒到、几秒架好、几秒打出第一发
    static int SetT()
    {
        foreach (var k in Pickk("all")) { var b = New(Two(k.Id, Foe0(k), MathF.Min(k.Range * .7f, 500), 3)); var U = b.Units[0]; var g = U.Guns[0]; b.Units[1].Will = false; b.Cmd(U, Order.Move(U.X + 40, U.Z, Gi("run", 0) != 0)); float at = -1, set = -1, fire = -1; float gx = U.X + 40, gz = U.Z; while (b.T < 150 && fire < 0) { Meek(b, 1, "stand"); b.Step(); if (at < 0 && !g.Set && M0.Hyp(g.X - gx, g.Z - gz) < 18 && !g.Moving && b.T > 5) at = b.T; if (g.Set && b.T > 5) { if (set < 0) set = b.T; } foreach (var e in b.Events) if (e.A == 0 && b.T > 3 && set > 0 && e.T is EvT.Shot or EvT.Gun or EvT.Launch && e.A == 0 && set > 0) fire = b.T; b.Events.Clear(); } Console.WriteLine($"{k.Id,-7}{k.Label,-16} 停 {at,5:0.0} 架好 {set,5:0.0} 开火 {fire,5:0.0} 秒  炮离目的地 {M0.Hyp(g.X - gx, g.Z - gz):0.0} 米 组 {g.Crew} 人 {(g.Set ? "" : "没架好")}"); }
        return 0;
    }

    // ---- 和网页版记录的单挑比：两边至少有一边是架着武器的，另一边是步兵（或者也是炮组）。同类归成一行 ----
    sealed class Du { public string Era, Mode, A, B; public float D; public int[] N0; public float[] Lw = new float[2], Ln = new float[2], Bw = new float[2], Bn = new float[2]; public float Tw, T; public int[] C = new int[26]; }
    static float[] Nums(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(v => v.GetSingle()).ToArray();
    static string What(string k) { var K = Db.Kind[k]; return K.Cls is Cls.Inf or Cls.Gen ? "班" : K.Cls == Cls.Veh ? "车" : K.Cls == Cls.Air ? "机" : K.Msl != null ? "导弹" : K.Aag ? "高炮" : K.Mg ? "机枪" : K.Mo ? "迫击炮" : K.Lob ? "榴弹炮" : K.At ? "反坦克" : "野炮"; }
    static int Duel()
    {
        var eras = Gs("era", "ww,w2,c6,c8").ToHashSet(); var modes = Gs("mode", "att,rush").ToHashSet(); int step = Gi("step", 1), seeds = Gi("seeds", 1); string only = G("kind", ""), pair = G("pair", ""); bool veh = Gi("veh", 0) != 0; var L = new List<Du>(); foreach (var f in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "duel*_*.json").OrderBy(f => f)) foreach (var e in JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray())
            { string A = J.S(e, "a"), B = J.S(e, "b"); if (!eras.Contains(J.S(e, "era")) || !modes.Contains(J.S(e, "mode")) || Db.Kind[A].Cls != Cls.Art && Db.Kind[B].Cls != Cls.Art || !veh && (What(A) is "车" or "机" || What(B) is "车" or "机") || only != "" && A != only && B != only || pair != "" && What(A) + "→" + What(B) != pair) continue; var n0 = Nums(e, "n0"); var n = Nums(e, "n"); var b = Nums(e, "brk"); L.Add(new Du { Era = J.S(e, "era"), Mode = J.S(e, "mode"), A = A, B = B, D = J.F(e, "d"), N0 = [(int)n0[0], (int)n0[1]], Lw = [1 - n[0] / n0[0], 1 - n[1] / n0[1]], Bw = [b[0] >= 0 ? 1 : 0, b[1] >= 0 ? 1 : 0], Tw = J.F(e, "t") }); }
        L = L.Where((_, i) => i % step == 0).ToList(); if (L.Count == 0) { Console.WriteLine("没有符合的场次"); return 1; } var sw = Stopwatch.StartNew(); Parallel.ForEach(L, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { for (int k = 0; k < seeds; k++) One(q, (uint)(1020 + k * 77), 1f / seeds); });
        Console.WriteLine($"{L.Count} 场 ×{seeds}，{sw.Elapsed.TotalSeconds:0} 秒。网页版 → 新版"); Console.WriteLine("年代  打法   谁打谁            场数   甲损失        乙损失        甲溃          乙溃          时长        一致"); void Row(string name, List<Du> l, bool cause) { string T(Func<Du, float> x, Func<Du, float> y) => $"{P(l.Average(x)),4} → {P(l.Average(y)),-5}"; var dec = l.Where(q => MathF.Abs(q.Lw[0] - q.Lw[1]) > .15f).ToList(); Console.WriteLine($"{name,-24} {l.Count,4}  {T(q => q.Lw[0], q => q.Ln[0])}  {T(q => q.Lw[1], q => q.Ln[1])}  {T(q => q.Bw[0], q => q.Bn[0])}  {T(q => q.Bw[1], q => q.Bn[1])}  {l.Average(q => q.Tw),3:0} → {l.Average(q => q.T),-3:0}   {(dec.Count > 0 ? P(dec.Average(q => (q.Lw[0] - q.Lw[1]) * (q.Ln[0] - q.Ln[1]) > 0 ? 1 : 0)) : "—")}（{dec.Count}）"); if (!cause) return; string Cs(int f) { var c = Enumerable.Range(0, 13).Select(i => l.Sum(q => q.C[f * 13 + i])).ToArray(); return string.Join(" ", Enumerable.Range(0, 13).Where(i => c[i] > 0).Select(i => $"{(Cause)i} {P((double)c[i] / c.Sum())}")); } Console.WriteLine($"        甲死于 {Cs(0)}；乙死于 {Cs(1)}"); }
        foreach (var g in L.GroupBy(q => (q.Era, q.Mode)).OrderBy(g => Db.Era[g.Key.Era].I)) { foreach (var p in g.GroupBy(q => What(q.A) + "→" + What(q.B)).OrderBy(p => p.Key, StringComparer.Ordinal)) Row($"{g.Key.Era,-5} {g.Key.Mode,-5} {p.Key}", p.ToList(), false); Row($"{g.Key.Era,-5} {g.Key.Mode,-5} 合计", g.ToList(), true); }
        var sc = L.SelectMany(q => new[] { (q.Era, k: q.A, w: q.Lw[1] - q.Lw[0], n: q.Ln[1] - q.Ln[0]), (q.Era, k: q.B, w: q.Lw[0] - q.Lw[1], n: q.Ln[0] - q.Ln[1]) }).GroupBy(q => (q.Era, q.k)).Select(g => (g.Key.Era, g.Key.k, w: g.Average(q => q.w), n: g.Average(q => q.n), c: g.Count())).ToList(); Console.WriteLine($"交换比差得最多的兵种（正数占便宜），平均差 {sc.Average(q => MathF.Abs(q.n - q.w)):0.00}："); foreach (var q in sc.OrderByDescending(q => MathF.Abs(q.n - q.w)).Take(Gi("top", 16))) Console.WriteLine($"  {q.Era,-4} {q.k,-8} {Db.Kind[q.k].Label,-10} {q.w,6:0.00} → {q.n,6:0.00}   {q.c} 场");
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
}
