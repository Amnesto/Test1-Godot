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

// 近现代步兵小队的测试：squadtest info|duel|fire|cover|trench|storm|charge|tank|speed|stride|lane [键=值…]
public static partial class SquadTest
{
    static Dictionary<string, string> _o; static string G(string k, string d) => _o.GetValueOrDefault(k, d); static int Gi(string k, int d) => int.Parse(G(k, d.ToString())); static string[] Gs(string k, string d) => G(k, d).Split(',', StringSplitOptions.RemoveEmptyEntries); static string P(double v) => double.IsFinite(v) ? $"{v * 100:0}%" : "—";
    public static int Run(string[] a)
    {
        _o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); return (a.Length > 0 ? a[0] : "") switch { "info" => Info(), "duel" => Duel(), "trace" => Trace(), "fire" => Fire(), "cover" => Hide(), "trench" => TrenchT(), "storm" => StormT(), "charge" => ChargeT(), "tank" => TankT(), "speed" => Speed(), "orders" => Orders(), "soak" => Soak(), "air" => AirT(), "dug" => Dug(), "walk" => WalkT(), "flame" => FlameT(), "pill" => PillT(), "rout" => RoutT(), "stride" => StrideT(), "stance" => StanceT(), "lane" => LaneT(a.Skip(1).Where(s => !s.Contains((char)61)).ToArray()), _ => 1 };
    }

    // ---- 摆场子 ----
    static (string id, float x, float z) Flat = ("阿拉曼", 450, 150);
    static BattleSetup Two(string ka, string kb, float d, uint seed, int na = 0, int nb = 0, string map = null, float x = float.NaN, float z = 0)
    {
        if (float.IsNaN(x)) { x = Flat.x; z = Flat.z; } var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(map ?? Flat.id).Path, Seed = seed, TimeLimit = 3600 }; for (int i = 0; i < 2; i++) { var k = db.Kind[i == 0 ? ka : kb]; var f = new FactionSetup { Nation = k.Nat, Era = db.Eras.First(e => e.Gen == k.Gen).Key, HomeZ = i == 0 ? 680 : -680, HomeDir = i == 0 ? MathF.PI : 0 }; f.Units.Add(new UnitSetup { Kind = k.Id, Men = i == 0 ? na : nb, X = x, Z = z + (i == 0 ? 1 : -1) * d / 2, Dir = i == 0 ? MathF.PI : 0, Form = k.Modern ? Form.Loose : Form.Line }); s.Factions.Add(f); } return s;
    }
    static Battle New(BattleSetup s, bool serial = true) { var b = new Battle(s) { Serial = serial }; foreach (var f in b.Fac) f.Cmd = null; return b; }

    static int StanceT()
    {
        int bad = 0;
        foreach (var key in new[] { "wb_rif", "xu_rif", "ya_rif" })
        {
            var b = New(Two(key, "wd_rif", 660, 5, x: Flat.x, z: Flat.z - 330));
            var u = b.Units[0]; var brain = (SquadBrain)u.Brain;
            foreach (var v in b.Units) v.Will = false;
            bool Send(int v) { var o = Order.Of(Ord.Stance); o.V = v; return b.Cmd(u, o); }
            foreach (bool move in new[] { false, true })
            {
                if (move) b.Cmd(u, Order.Move(u.X - 60, u.Z));
                foreach (var pose in new[] { Pose.Crouch, Pose.Prone, Pose.Stand })
                {
                    int mode = 1 + (int)pose;
                    bool ok = Send(mode) && Send(mode) && brain.Mode == mode;
                    for (int t = 0; t < 2 * C.HZ; t++) b.Step();
                    int n = 0, moving = 0;
                    for (int i = u.O; i < u.O + u.N0; i++) { if (b.M.Sta[i] == pose) n++; if (b.M.V[i] > .1f) moving++; }
                    ok &= n == u.N0 && (!move || moving > 0);
                    Console.WriteLine($"{(ok ? "对" : "错")}  {key} {(pose == Pose.Stand ? "站立" : pose == Pose.Crouch ? "蹲下" : "趴下")} 执行 {n}/{u.N0} 人，移动中 {moving} 人");
                    if (!ok) bad++;
                }
            }
            if (!Send(0) || brain.Mode != 0 || Send(4) || brain.Mode != 0) { Console.WriteLine("错  " + key + " 自动或无效姿势"); bad++; }
        }
        return bad > 0 ? 1 : 0;
    }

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

    static BattleSetup Many(string map, uint seed, params (string kind, int fac, float x, float z, float dir, int house)[] L)
    {
        var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600 }; int nf = L.Max(q => q.fac) + 1; for (int i = 0; i < nf; i++) { var k = db.Kind[L.First(q => q.fac == i).kind]; var f = new FactionSetup { Nation = k.Nat, Era = db.Eras.First(e => e.Gen == k.Gen).Key, Team = i, HomeZ = i == 0 ? 680 : -680, HomeDir = i == 0 ? MathF.PI : 0 }; foreach (var q in L) if (q.fac == i) f.Units.Add(new UnitSetup { Kind = q.kind, X = q.x, Z = q.z, Dir = q.dir, House = q.house, Form = db.Kind[q.kind].Modern ? Form.Loose : Form.Line }); s.Factions.Add(f); } return s;
    }
    static IEnumerable<MapInfo> Modern(int step) => Skirmish.Maps.Where(m => m.Ww).Where((_, i) => i % step == 0); static double Med(List<double> l) { l.Sort(); return l.Count == 0 ? double.NaN : l[l.Count / 2]; }
    static int Alive(Battle b, int f) => b.Units.Where(u => u.Fac == f).Sum(u => u.N); static int Total(Battle b, int f) => b.Units.Where(u => u.Fac == f).Sum(u => u.N0);
    // 每个活着的人都该在能站的地方：不在墙里，坐标正常
    static string Where(Battle b, float x, float z) => $"地面{b.L.At(x, z)}{(b.L.Wet(x, z) ? "深水" : "")} 盒子 {string.Join(",", b.L.BoxesAt(x, z).ToArray().Where(q => b.L.Boxes[q].Has(x, z, .3f)).Select(q => { var o = b.L.Boxes[q]; return $"{q}(房{o.H} 底{o.Lo:0.0} {o.W * 2:0.0}×{o.D * 2:0.0}{(o.Gone ? " 没了" : "")} 堡{o.Pill})"; }))}";
    static bool Pilled(Battle b, float x, float z) { foreach (int q in b.L.BoxesAt(x, z)) if (b.L.Boxes[q].Pill >= 0 && b.L.Boxes[q].Has(x, z)) return true; return false; }        // 在碉堡里
    static string Sane(Battle b) { var M = b.M; int nan = 0, wall = 0, inn = 0; for (int i = 0; i < M.N; i++) { if (!M.Here(i) || b.Units[M.Un[i]].Brain is not SquadBrain) continue; if (!float.IsFinite(M.X[i] + M.Z[i] + M.Y[i] + M.Dir[i])) nan++; else if (M.In[i] < 0 && !b.Nav.Stand(M.X[i], M.Z[i], .1f) && !Pilled(b, M.X[i], M.Z[i])) wall++; else if (M.In[i] >= 0) { var h = b.L.D.Houses[M.In[i]]; h.Local(M.X[i], M.Z[i], out float x, out float z); if (MathF.Abs(x) > h.W / 2 + 1.4f || MathF.Abs(z) > h.D / 2 + 1.4f) inn++; } } return nan + wall + inn == 0 ? "" : $" 坏坐标{nan} 在墙里{wall} 屋号不对{inn}"; }

    // ---- 走 40 米去新位置，路上挨着机枪打：多久都躲好，多少人有掩体 ----
    static int Hide()
    {
        string ka = G("a", "xb_rif"), kb = G("b", "xd_mg"); var db = GameDb.Get; if (!db.Kind.ContainsKey(ka)) ka = db.Kinds.First(k => k.Modern && k.Cls == Cls.Inf && !k.Sto && k.Men >= 9 && k.Gen == Gen.Ww2).Id; if (!db.Kind.ContainsKey(kb)) kb = db.Kinds.First(k => k.Modern && k.Cls == Cls.Inf && k.Gen == Gen.Ww2 && k.Arms.Any(a => db.Arm[a].T == "lmg")).Id; var ms = Modern(Gi("step", 4)).ToList(); var tm = new List<double>(); double cov = 0, avail = 0, loss = 0; int n = 0; var bad = new List<string>(); object l = new();
        Parallel.ForEach(ms, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
        {
            var L = new LandState(LandData.Load(m.Path)); var nav = new Nav(L); var r = new Rand(7, 0, m.I, Use.Setup); int done = 0; for (int q = 0; q < 400 && done < Gi("k", 3); q++)
            {
                float x = r.R(-400, 400), z = r.R(-400, 400), a = r.R(0, C.TAU), gx = x + MathF.Sin(a) * 40, gz = z + MathF.Cos(a) * 40, ex = gx + MathF.Sin(a) * 170, ez = gz + MathF.Cos(a) * 170; if (nav.Cost(NavC.Foot, x, z) > 3 || nav.Cost(NavC.Foot, gx, gz) > 3 || nav.Cost(NavC.Foot, ex, ez) > 3 || L.InBox(x, z) >= 0 || L.InBox(gx, gz) >= 0 || L.InBox(ex, ez) >= 0 || !L.LosY(x, z, L.Y(x, z) + 1.5f, ex, ez, L.Y(ex, ez) + 1.4f) || !L.LosY(gx, gz, L.Y(gx, gz) + 1.5f, ex, ez, L.Y(ex, ez) + 1.4f)) continue; done++;
                var b = New(Many(m.File, (uint)q, (ka, 0, x, z, a, -1), (kb, 1, ex, ez, a + C.PI, -1))); var U = b.Units[0]; var o = new List<System.Numerics.Vector2>(); int have = ((SquadBrain)U.Brain).Preview(gx, gz, o); b.Cmd(U, Order.Move(gx, gz, false)); double got = double.NaN; while (b.T < 90 && U.N > 0 && U.State == UState.Ok) { b.Step(); b.Events.Clear(); if (double.IsNaN(got) && !((SquadBrain)U.Brain).Moving && b.T > 1) got = b.T; if (got > 0 && b.T > got + 6) break; }
                lock (l) { n++; loss += U.Loss; if (!double.IsNaN(got) && U.State == UState.Ok && U.N > 0) { tm.Add(got); cov += U.Cover; avail += Math.Min(1, have / (double)U.N0); } else if (U.State == UState.Ok && U.N > 0) bad.Add($"{m.Id} ({x:0},{z:0})→({gx:0},{gz:0}) 90 秒还没到位{Sane(b)}"); }
            }
        });
        Console.WriteLine($"{ka} 走 40 米，{kb} 在 170 米外打：{n} 次，{tm.Count} 次到位；到位用时中位 {Med(tm):0.0} 秒，到位后在掩体里 {P(cov / tm.Count)}（附近的掩体够 {P(avail / tm.Count)} 的人用），损失 {P(loss / n)}"); foreach (var s in bad.Take(8)) Console.WriteLine("  " + s); return 0;
    }

    // ---- 冲战壕：一个班守一段壕，三个班攻 ----
    static int TrenchT()
    {
        var db = GameDb.Get; string ka = G("a", "wb_raid"), kb = G("b", "wd_rif"); int runs = 0, won = 0, fell = 0; double la = 0, lb = 0, cov = 0, tt = 0; object l = new(); var bad = new List<string>(); var ms = Modern(1).Where(m => LandData.Load(m.Path).Trenches.Length > 2).Where((_, i) => i % Gi("step", 3) == 0).ToList(); Parallel.ForEach(ms, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
        {
            var L = new LandState(LandData.Load(m.Path)); var nav = new Nav(L); int c = 0; foreach (var tr in L.D.Trenches)
            {
                var (x, z, dx, dz) = tr.L.Pt(tr.L.Len / 2); if (MathF.Abs(x) > 420 || MathF.Abs(z) > 420 || L.Deep(x, z) < 1.2f || c >= Gi("k", 2)) continue; float q = M0.Hyp(dx, dz); if (q < .1f) continue; float nx = dz / q, nz = -dx / q; if (nz < 0) { nx = -nx; nz = -nz; } float ax = x + nx * 110, az = z + nz * 110; if (nav.Cost(NavC.Foot, ax, az) > 3 || L.InBox(ax, az) >= 0) continue; c++; float a = MathF.Atan2(-nx, -nz);
                var b = New(Many(m.File, (uint)(5 + c), (ka, 0, ax, az, a, -1), (ka, 0, ax + nz * 22, az - nx * 22, a, -1), (ka, 0, ax - nz * 22, az + nx * 22, a, -1), (kb, 1, x, z, a + C.PI, -1))); var D = b.Units[3]; for (int s = 0; s < 40; s++) b.Step(); float c0 = D.Cover; for (int i = 0; i < 3; i++) b.Cmd(b.Units[i], Order.Attack(3, true, true)); while (b.T < 150 && D.Fights && b.Units.Take(3).Any(u => u.Fights)) { b.Step(); b.Events.Clear(); if (b.Tick % 40 == 0) for (int i = 0; i < 3; i++) if (b.Units[i].Fights && b.Units[i].Order.T == Ord.Hold) b.Cmd(b.Units[i], Order.Attack(3, true, true)); }
                lock (l) { runs++; cov += c0; la += 1 - (double)Alive(b, 0) / Total(b, 0); lb += D.Loss; if (!D.Fights) { won++; tt += b.T; } else if (!b.Units.Take(3).Any(u => u.Fights)) fell++; string s = Sane(b); if (s != "" || D.Fights && b.T >= 150) bad.Add($"{m.Id} ({x:0},{z:0}){s} {b.T:0} 秒 守 {D.N}/{D.N0} 攻 {string.Join(" ", b.Units.Take(3).Select(u => $"{u.N}/{u.N0}{u.State}{u.Order.T} 距{M0.Hyp(u.X - D.X, u.Z - D.Z):0}"))}"); }
            }
        });
        Console.WriteLine($"{ka} ×3 冲 {kb} 守的战壕：{runs} 次，夺下 {won}（平均 {tt / Math.Max(1, won):0} 秒），全被打退 {fell}；守方开打前在掩体里 {P(cov / runs)}；损失 攻 {P(la / runs)} 守 {P(lb / runs)}"); foreach (var s in bad.Take(10)) Console.WriteLine("  " + s); return 0;
    }

    // ---- 夺房子 ----
    static int StormT()
    {
        string ka = G("a", "xd_rif"), kb = G("b", "xb_rif"); var db = GameDb.Get; foreach (string fs in Gs("floors", "1,3"))
        {
            int fl = int.Parse(fs), runs = 0, won = 0, lost = 0; double la = 0, lb = 0, tt = 0, inn = 0; var by = new int[13]; int nade = 0; var bad = new List<string>(); object l = new(); var ms = Modern(1).Where(m => G("map", "") == "" || m.Id == G("map", "")).ToList(); int hsel = Gi("h", -1), per = Gi("k", 2), want = Gi("runs", 16), got = 0; Parallel.ForEach(ms, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
            {
                if (Volatile.Read(ref got) >= want) return; var D = LandData.Load(m.Path); int c = 0; foreach (var h in D.Houses)
                {
                    if (hsel >= 0 && h.I != hsel || h.Rooms == null || h.Ruined || h.Rooms.Fl.Length != fl || h.Rooms.Hall || h.Rooms.Rm.Length < 2 || MathF.Abs(h.X) > 450 || MathF.Abs(h.Z) > 450 || c >= per || Volatile.Read(ref got) >= want) continue; var L = new LandState(D); var nav = new Nav(L); float X = float.NaN, Z = 0, a = 0; for (int q = 0; q < 12 && float.IsNaN(X); q++) { a = q * C.TAU / 12; float x = h.X + MathF.Sin(a) * (h.R + 45), z = h.Z + MathF.Cos(a) * (h.R + 45); if (nav.Cost(NavC.Foot, x, z) < 3 && L.InBox(x, z) < 0) { X = x; Z = z; } } if (float.IsNaN(X)) continue; c++; Interlocked.Increment(ref got); float d = a + C.PI, ox = MathF.Cos(a) * 14, oz = -MathF.Sin(a) * 14;
                    var b = New(Many(m.File, (uint)(9 + c), (ka, 0, X, Z, d, -1), (ka, 0, X + ox, Z + oz, d, -1), (ka, 0, X - ox, Z - oz, d, -1), (kb, 1, h.X, h.Z, a, h.I))); var E = b.Units[3]; int e0 = Enumerable.Range(E.O, E.N0).Count(i => b.M.In[i] == h.I); for (int s = 0; s < 30; s++) b.Step(); for (int i = 0; i < 3; i++) b.Cmd(b.Units[i], Order.Attack(3, true, true)); bool tr = G("v", "") != ""; int th = 0; var cs = new int[13]; while (b.T < 200 && E.Fights && b.Units.Take(3).Any(u => u.Fights)) { b.Step(); foreach (var e in b.Events) { if (e.T == EvT.Fall) cs[e.C]++; if (e.T == EvT.Throw) th++; if (tr && e.T == EvT.Msg) Console.WriteLine($"  {m.Id} {b.T:0.0} {e.S}"); } b.Events.Clear(); if (b.Tick % 100 == 0) { for (int i = 0; i < 3; i++) if (b.Units[i].Fights && b.Units[i].Order.T == Ord.Hold && !((SquadBrain)b.Units[i].Brain).Moving) b.Cmd(b.Units[i], Order.Attack(3, true, true)); if (tr) Console.WriteLine($"  {m.Id} {b.T,4:0} " + string.Join(" | ", b.Units.Select(u => $"{u.N}/{u.N0} {u.State} 士{u.Morale:0} 压{u.Sup:0} 屋里{Enumerable.Range(u.O, u.N0).Count(i => b.M.Alive[i] == 1 && b.M.In[i] == h.I)} {((SquadBrain)u.Brain).Status}"))); if (tr && b.T > Gi("from", 999)) for (int i = E.O; i < E.O + E.N0; i++) if (b.M.Alive[i] == 1) Console.WriteLine($"      {i} " + ((SquadBrain)E.Brain).Man(i)); } }
                    lock (l) { runs++; inn += (double)e0 / E.N0; nade += th; for (int i = 0; i < 13; i++) by[i] += cs[i]; la += 1 - (double)Alive(b, 0) / Total(b, 0); lb += E.Loss; if (!E.Fights) { won++; tt += b.T; } else if (!b.Units.Take(3).Any(u => u.Fights)) lost++; string s = Sane(b); if (s != "" || E.Fights && b.T >= 200) bad.Add($"{m.Id} 房{h.I} {h.K} ({h.X:0},{h.Z:0}){s} {b.T:0} 秒 守 {E.N}/{E.N0} 攻 {string.Join(" ", b.Units.Take(3).Select(u => $"{u.N}/{u.N0}{u.State}{u.Order.T}"))} 屋里 {Enumerable.Range(0, b.M.N).Count(i => b.M.Alive[i] == 1 && b.M.In[i] == h.I && b.Units[b.M.Un[i]].Fac == 0)}"); }
                }
            });
            Console.WriteLine($"{ka} ×3 夺 {kb} 守的 {fl} 层房子：{runs} 次，夺下 {won}（平均 {tt / Math.Max(1, won):0} 秒），全被打退 {lost}；开打前 {P(inn / runs)} 守方在屋里；损失 攻 {P(la / runs)} 守 {P(lb / runs)}；每场投弹 {(double)nade / Math.Max(1, runs):0.0}；死因 {string.Join(" ", Enumerable.Range(0, 13).Where(i => by[i] > 0).Select(i => $"{(Cause)i} {by[i]}"))}"); foreach (var s in bad.Take(10)) Console.WriteLine("  " + s);
        }
        return 0;
    }

    // ---- 古代方阵朝班冲过来（测试用的假脑子：排成一块一直往前跑，碰上就砍）----
    sealed class Mob(Battle b, Unit u) : Brain(b, u)
    {
        public override void Deploy() { U.Files = (int)MathF.Ceiling(MathF.Sqrt(U.N0 * 4)); U.Hw = U.Files * .4f; U.Hd = U.N0 / U.Files * .5f; for (int i = 0; i < U.N0; i++) U.Spot((i % U.Files - U.Files / 2f) * .8f, -(i / U.Files) * 1f, out B.M.X[U.O + i], out B.M.Z[U.O + i]); } public override bool Cmd(in Order o) => false; Unit E => B.Units[0];
        public override void Think() { var M = B.M; float x = 0, z = 0; int n = 0; for (int i = U.O; i < U.O + U.N0; i++) if (M.Alive[i] == 1) { x += M.X[i]; z += M.Z[i]; n++; } if (n > 0) { U.X = x / n; U.Z = z / n; } U.Speed = 3.4f; U.Charge = true; U.Morale -= U.Sup * .002f; U.Sup *= .98f; if (U.State == UState.Ok && U.Morale < 20) U.State = UState.Rout; }
        public override void Men() { var M = B.M; bool r = U.State == UState.Rout; for (int i = U.O; i < U.O + U.N0; i++) { if (M.Alive[i] != 1 || M.Stunned(i, B.T)) continue; float bx = E.X, bz = E.Z, bd = 1e9f; for (int j = E.O; j < E.O + E.N0; j++) if (M.Alive[j] == 1) { float q = M0.Hyp(M.Px[j] - M.X[i], M.Pz[j] - M.Z[i]); if (q < bd) { bd = q; bx = M.Px[j]; bz = M.Pz[j]; } } float dx = (bx - M.X[i]) * (r ? -1 : 1), dz = (bz - M.Z[i]) * (r ? -1 : 1), d = MathF.Max(.01f, M0.Hyp(dx, dz)); M.Dir[i] = MathF.Atan2(dx, dz); if (!r && bd < 1.2f) { M.V[i] = 0; continue; } M.X[i] += dx / d * 3.4f * C.DT; M.Z[i] += dz / d * 3.4f * C.DT; M.V[i] = 3.4f; } }
        public override void Act() { if (U.State == UState.Rout) return; var M = B.M; for (int i = U.O; i < U.O + U.N0; i++) { if (M.Alive[i] != 1 || M.Stunned(i, B.T) || M.Mel[i] < 0) continue; M.Sw[i] -= C.DT; if (M.Sw[i] > 0) continue; int b = -1; float bd = 1.8f; for (int j = E.O; j < E.O + E.N0; j++) if (M.Alive[j] == 1) { float d = M0.Hyp(M.X[j] - M.X[i], M.Z[j] - M.Z[i]); if (d < bd) { bd = d; b = j; } } if (b < 0) continue; M.Sw[i] = PhysDb.Get.Melees[M.Mel[i]].Cycle; U.Out.Blows.Add(new Blow { Man = i, Foe = b, Mel = M.Mel[i], VClose = M.V[i], Skill = 1, FoeUnit = 0 }); } }
        public override void OnLoss(in Loss l) => U.Morale -= 60f / U.N0; public override void OnPress(float v, bool h, float x, float z, int by) => U.Sup = MathF.Min(100, U.Sup + v);
    }
    static int ChargeT()
    {
        Registry.Init(); Battle.Brains.Insert(0, (b, u) => u.K.Modern ? null : new Mob(b, u)); var db = GameDb.Get; string foe = G("b", db.Kinds.First(k => !k.Modern && k.Cls == Cls.Inf && k.Men >= 100 && k.Range <= 0).Id); int men = Gi("men", 0); foreach (string ka in Gs("a", "wb_rif,wb_vic,xd_rif,va_rif,zr_rif"))
        {
            if (!db.Kind.ContainsKey(ka)) { Console.WriteLine($"没有 {ka}"); continue; } int runs = Gi("runs", 6), hold = 0, brk = 0; double kill = 0, loss = 0, near = 0, stand = 0, sn = 0, tend = 0; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, k => { var b = New(Two(ka, foe, Gi("d", 220), (uint)(3 + k), 0, men)); var A = b.Units[0]; var D = b.Units[1]; float touch = -1; int at = 0; double st = 0, c = 0; while (b.T < 120 && A.Fights && D.Fights) { b.Step(); b.Events.Clear(); float d = 1e9f; for (int i = D.O; i < D.O + D.N0; i++) if (b.M.Alive[i] == 1) d = MathF.Min(d, M0.Hyp(b.M.X[i] - A.X, b.M.Z[i] - A.Z)); if (d < 40) { for (int i = A.O; i < A.O + A.N0; i++) if (b.M.Alive[i] == 1) { c++; if (b.M.Sta[i] != Pose.Prone) st++; } } if (touch < 0 && d < 8) { touch = b.T; at = D.N0 - D.N; } } lock (l) { kill += D.N0 - D.N; loss += A.Loss; near += touch < 0 ? D.N0 - D.N : at; stand += st; sn += c; tend += b.T; if (!D.Fights) hold++; else if (!A.Fights) brk++; } });
            Console.WriteLine($"{ka,-7} {db.Kind[ka].Label} 对 {db.Kind[foe].Label}{(men > 0 ? men : db.Kind[foe].Men)} 人冲锋：打退 {hold}/{runs}，自己垮 {brk}；碰上之前打倒 {near / runs:0}，一共 {kill / runs:0}；自己损失 {P(loss / runs)}；近到 40 米以后没趴着的 {P(stand / Math.Max(1, sn))}；{tend / runs:0} 秒");
        }
        return 0;
    }

    // ---- 战车开过来（假想的铁盒子）----
    sealed class Box(Unit u, float mm) : IHulls
    {
        public int Hits, Pens, Near, Burns; VehRec V => u.Veh; public bool Ray(System.Numerics.Vector3 a, System.Numerics.Vector3 b, int skip, out HullHit h) { h = default; if (skip == u.Id) return false; var d = b - a; float t0 = 0, t1 = 1; int f = -1; System.Numerics.Vector3 lo = new(V.X - 1.5f, V.Y, V.Z - 3.3f), hi = new(V.X + 1.5f, V.Y + 2.4f, V.Z + 3.3f); for (int k = 0; k < 3; k++) { float o = a[k], v = d[k]; if (MathF.Abs(v) < 1e-9f) { if (o < lo[k] || o > hi[k]) return false; continue; } float p = (lo[k] - o) / v, q = (hi[k] - o) / v; if (p > q) (p, q) = (q, p); if (p > t0) { t0 = p; f = k; } t1 = MathF.Min(t1, q); if (t0 > t1) return false; } if (f < 0) return false; var n = System.Numerics.Vector3.Zero; n[f] = -MathF.Sign(d[f]); h = new HullHit { Un = u.Id, T = t0, P = a + d * t0, N = n, Cos = MathF.Abs(d[f]) / d.Length() }; return true; }
        public void Hit(in HullHit h, ref Threat t, in Shot s, ref Rand r) { Hits++; if (Terminal.Plate(ref t, mm, 1, h.Cos, false, ref r) == Layer.Through) { Pens++; } t.E = 0; } public void Blast(System.Numerics.Vector3 p, float w, float nf, int by, byte f, ref Rand r) { if (w > .1f && M0.Hyp(p.X - V.X, p.Z - V.Z) < 4) Near++; } public void Burn(System.Numerics.Vector3 p, float r, float kw, float dt, int by, byte f, ref Rand q) { if (M0.Hyp(p.X - V.X, p.Z - V.Z) < 4) Burns++; }
        public float Effect(AmmoDef a, Unit t, float d, float b) => t != u ? 0 : a.Kind == Contact2.Jet ? PhysDb.Pierce(a, d) > mm ? .5f : 0 : Terminal.QOf(a) > 0 && a.Kind == Contact2.Shot && Terminal.Thick(.5f * a.M * a.V0 * a.V0, Terminal.QOf(a), a.Dc, 1) > mm ? .3f : 0;
    }
    static int TankT()
    {
        var db = GameDb.Get; float mm = Gi("mm", 50); foreach (string ka in Gs("a", "wb_rif,xd_rif,xb_piat,xd_pzs,va_rif,va_law,vr_rif,zr_rif,zc_rpg"))
        {
            if (!db.Kind.TryGetValue(ka, out var k0)) { Console.WriteLine($"没有 {ka}"); continue; } var veh = db.Kinds.First(k => k.Cls == Cls.Veh && k.Gen == k0.Gen).Id; int runs = Gi("runs", 6), pens = 0, hits = 0, shots = 0, thr = 0, near = 0, dead = 0; double first = 0; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, k =>
            {
                var b = New(Two(ka, veh, Gi("d", 260), (uint)(3 + k))); var V = b.Units[1]; V.Veh = new VehRec { X = V.X, Z = V.Z, Hw = 1.5f, Hl = 3.3f, Hh = 1.2f }; var h = new Box(V, mm); b.Hulls.Add(h); float pen = -1; int s = 0, th = 0; while (b.T < 90 && b.Units[0].Fights) { V.Veh.Px = V.Veh.X; V.Veh.Pz = V.Veh.Z; if (V.Z < b.Units[0].Z - 6) V.Veh.Z += 3.5f * C.DT; V.Z = V.Veh.Z; V.Veh.Y = b.L.Y(V.X, V.Z); for (int i = V.O; i < V.O + V.N0; i++) { b.M.X[i] = V.X; b.M.Z[i] = V.Z; b.M.Mnt[i] = Mount.Riding; } b.Step(); foreach (var e in b.Events) if (e.A == 0) { if (e.T == EvT.Launch) s++; else if (e.T == EvT.Throw) th++; } b.Events.Clear(); if (pen < 0 && h.Pens > 0) { pen = b.T; break; } }
                lock (l) { shots += s; thr += th; pens += h.Pens > 0 ? 1 : 0; hits += h.Hits; near += h.Near; if (pen > 0) first += pen; dead += b.Units[0].N0 - b.Units[0].N; }
            }); Console.WriteLine($"{ka,-8} {k0.Label,-8} 对 {mm} 毫米厚的战车：击穿 {pens}/{runs}（平均第 {first / Math.Max(1, pens):0} 秒）；火箭 {shots} 发、投弹 {thr} 颗，打中车体 {hits}，近旁爆炸 {near}");
        }
        return 0;
    }

    // ---- 600 人每刻多久；单线程和多线程一样不一样 ----
    static ulong Sum(Battle b) { ulong h = 1469598103934665603; void A(float v) { h = (h ^ (uint)BitConverter.SingleToInt32Bits(v)) * 1099511628211; } var M = b.M; for (int i = 0; i < M.N; i++) { A(M.X[i]); A(M.Z[i]); A(M.Dir[i]); A(M.Tm[i]); A(M.Alive[i]); A((int)M.Sta[i]); A(M.In[i]); A(M.Rm[i]); } foreach (var u in b.Units) { A(u.Morale); A(u.Sup); A(u.X); } return h; }
    static int Speed()
    {
        var db = GameDb.Get; var ks = db.Kinds.Where(k => k.Modern && k.Cls == Cls.Inf && k.Gen == Gen.Ww2 && k.Arms.Length > 0 && k.Men >= 5).Select(k => k.Id).ToArray(); int rc = 0; foreach (string map in Gs("map", "阿拉曼,m070,m095"))
        {
            var m = Skirmish.Maps.FirstOrDefault(q => q.Id == map || q.File == map); if (m == null || !m.Ww) m = Skirmish.Maps.Where(q => q.Ww).ElementAt(Math.Abs(map.GetHashCode(StringComparison.Ordinal) % 5) * 7 % Skirmish.Maps.Count(q => q.Ww)); var L = new LandState(LandData.Load(m.Path)); var nav = new Nav(L); var r = new Rand(11, 0, 1, Use.Setup); var l = new List<(string, int, float, float, float, int)>(); int men = 0; for (int q = 0; q < 4000 && men < Gi("men", 600); q++) { int f = l.Count % 2; float x = r.R(-150, 150), z = (f == 0 ? 1 : -1) * r.R(40, 160); if (nav.Cost(NavC.Foot, x, z) > 6 || L.InBox(x, z) >= 0) continue; string k = ks[l.Count * 7 % ks.Length]; men += db.Kind[k].Men; l.Add((k, f, x, z, f == 0 ? C.PI : 0, -1)); }
            Battle Go(bool serial, out double ms, out double max, out double brain) { var b = New(Many(m.File, 5, l.ToArray()), serial); var sw = new Stopwatch(); double tot = 0, mx = 0; int n = 0; for (int i = 0; i < Gi("t", 60) * 20; i++) { if (b.Tick % 200 == 20) foreach (var u in b.Units) if (u.Fights && u.Order.T == Ord.Hold && u.Near.Count > 0 && (u.Id + b.Tick / 200) % 3 != 0) b.Cmd(u, Order.Attack(u.Near[0].E.Id, (u.Id + b.Tick) % 4 == 0, false)); int gc = GC.CollectionCount(0); long al = GC.GetTotalAllocatedBytes(); sw.Restart(); b.Step(); sw.Stop(); if (serial && i > 40 && sw.Elapsed.TotalMilliseconds > Gi("spike", 999)) Console.WriteLine($"  第 {b.Tick} 刻 {sw.Elapsed.TotalMilliseconds:0.0} 毫秒 回收{GC.CollectionCount(0) - gc} 分配{(GC.GetTotalAllocatedBytes() - al) / 1024}K 溃{b.Events.Count(e => e.T == EvT.Break)} 塌{b.Events.Count(e => e.T is EvT.Raze or EvT.PanelFall or EvT.RoofFall)} 坑{b.Events.Count(e => e.T == EvT.Crater)}"); b.Events.Clear(); if (i > 40) { double q = sw.Elapsed.TotalMilliseconds; tot += q; mx = Math.Max(mx, q); n++; } } ms = tot / n; max = mx; brain = 0; return b; }
            Go(true, out _, out _, out _); var a = Go(true, out double m1, out double x1, out _); var c = Go(false, out double m2, out double x2, out _); bool same = Sum(a) == Sum(c); if (!same) rc = 1; Console.WriteLine($"{m.Id}：{l.Count} 个班 {men} 人，60 秒打完剩 {Alive(a, 0)}/{Alive(a, 1)}；整局每刻 单线程 {m1:0.00} 毫秒（最多 {x1:0.0}），多线程 {m2:0.00}（最多 {x2:0.0}）；两种结果{(same ? "一样" : "不一样")}{Sane(a)}");
        }
        return rc;
    }

    // ---- 命令：进房、换楼层、出来、压住一栋房子 ----
    static int Orders()
    {
        string ka = G("a", "xb_rif"), kb = G("b", "xd_rif"); int n = 0; double inn = 0, tin = 0, up = 0, down = 0, outN = 0, tout = 0, seat = 0; var bad = new List<string>(); object l = new(); int nb = 0; double sup = 0, hurt = 0; Parallel.ForEach(Modern(Gi("step", 3)), new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
        {
            var D = LandData.Load(m.Path); int c = 0; foreach (var h in D.Houses)
            {
                if (h.Rooms == null || h.Ruined || h.Rooms.Rm.Length < 3 || h.Rooms.Fl.Length < 2 || c >= Gi("k", 2) || MathF.Abs(h.X) > 480 || MathF.Abs(h.Z) > 480) continue; var L = new LandState(D); var nav = new Nav(L); float X = float.NaN, Z = 0; for (int q = 0; q < 12 && float.IsNaN(X); q++) { float a = q * C.TAU / 12, x = h.X + MathF.Sin(a) * (h.R + 25), z = h.Z + MathF.Cos(a) * (h.R + 25); if (nav.Cost(NavC.Foot, x, z) < 3 && L.InBox(x, z) < 0) { X = x; Z = z; } } if (float.IsNaN(X)) continue; c++;
                var b = New(Many(m.File, (uint)c, (ka, 0, X, Z, 0, -1), (kb, 1, -560, -560, 0, -1))); var U = b.Units[0]; var S = (SquadBrain)U.Brain; int In(Func<int, bool> f = null) => Enumerable.Range(U.O, U.N0).Count(i => b.M.Alive[i] == 1 && b.M.In[i] == h.I && (f == null || f(i))); void Run(float t, Func<bool> done = null) { float e = b.T + t; while (b.T < e && !(done?.Invoke() ?? false)) { b.Step(); b.Events.Clear(); } } string w = "";
                var o = Order.Move(h.X, h.Z, false); o.T = Ord.Garrison; o.House = h.I; b.Cmd(U, o); float t0 = b.T; Run(70, () => In() == U.N && !S.Moving); float t1 = b.T - t0; Run(1); int i1 = In(), sl = Enumerable.Range(U.O, U.N0).Count(i => b.Cover.Of(i) >= 0); if (i1 < U.N && sl >= U.N) w += $" 进屋 {i1}/{U.N}"; if (t1 > 45) w += $" 进屋用了 {t1:0} 秒：{string.Join("；", Enumerable.Range(U.O, U.N0).Where(S.Wants).Take(2).Select(S.Man))}"; float f1 = h.Rooms.Fl[1] - .3f; b.Cmd(U, new Order { T = Ord.Floor, V = 1 }); Run(25); double u1 = In(i => b.M.Fl[i] > f1) / (double)Math.Max(1, In()); b.Cmd(U, new Order { T = Ord.Floor, V = 2 }); Run(25); double u2 = In(i => b.M.Fl[i] <= f1) / (double)Math.Max(1, In());
                t0 = b.T; b.Cmd(U, Order.Move(X, Z, false)); Run(60, () => In() == 0); float t2 = b.T - t0; if (In() > 0) w += $" 60 秒没出来 {In()} 个：{string.Join("；", Enumerable.Range(U.O, U.N0).Where(i => b.M.In[i] >= 0).Take(2).Select(S.Man))}"; w += Sane(b); lock (l) { n++; inn += (double)i1 / U.N; seat += (double)sl / U.N; tin += t1; up += u1; down += u2; outN += 1 - (double)In() / U.N; tout += t2; if (w != "") bad.Add($"{m.Id} 房{h.I} {h.K} {h.Rooms.Fl.Length} 层 {w}"); }
                // 压住一栋有人的房子：看里头的人抬不抬得起头
                var b2 = New(Many(m.File, (uint)c, (ka, 0, X, Z, 0, -1), (kb, 1, h.X, h.Z, 0, h.I))); var bo = new Order { T = Ord.Bomb, X = h.X, Z = h.Z, House = h.I, Target = -1 }; b2.Cmd(b2.Units[0], bo); double s2 = 0; int k2 = 0; while (b2.T < 30) { b2.Step(); b2.Events.Clear(); s2 += b2.Units[1].Sup; k2++; } lock (l) { nb++; sup += s2 / k2; hurt += b2.Units[1].Loss; }
            }
        });
        Console.WriteLine($"{n} 栋两层以上的房子：进屋 {P(inn / n)}（有位子的 {P(seat / n)}），用 {tin / n:0} 秒；叫上楼以后在楼上 {P(up / n)}，叫下楼以后在底层 {P(down / n)}；出来 {P(outN / n)}，用 {tout / n:0} 秒；照着房子打 30 秒：里头压制平均 {sup / nb:0}，损失 {P(hurt / nb)}"); foreach (var s in bad.Take(12)) Console.WriteLine("  " + s); return 0;
    }

    // ---- 乱下命令跑几分钟：有没有异常、卡住的人、坏坐标；串行并行一样不一样 ----
    static int Soak()
    {
        var db = GameDb.Get; int rc = 0; foreach (var m in Modern(Gi("step", 9)).Skip(Gi("skip", 0)))
        {
            var g = (m.I % 4) switch { 0 => Gen.Ww1, 1 => Gen.Ww2, 2 => Gen.Cw60, _ => Gen.Cw80 }; var ks = db.Kinds.Where(k => k.Modern && (k.Cls is Cls.Inf or Cls.Gen) && k.Gen == g).Select(k => k.Id).ToArray(); var D = LandData.Load(m.Path); var L = new LandState(D); var nav = new Nav(L); var r = new Rand(3, 0, m.I, Use.Setup); var l = new List<(string, int, float, float, float, int)>(); for (int q = 0; q < 4000 && l.Count < Gi("units", 36); q++) { int f = l.Count % 3; float x = r.R(-200, 200), z = r.R(-200, 200); if (nav.Cost(NavC.Foot, x, z) > 6 || L.InBox(x, z) >= 0) continue; l.Add((ks[l.Count * 5 % ks.Length], f, x, z, r.R(0, C.TAU), -1)); }
            ulong[] sum = new ulong[2]; string say = ""; for (int p = 0; p < 2; p++)
            {
                var b = New(Many(m.File, 5, l.ToArray()), p == 0); var M = b.M; var qx = new float[M.N]; var qz = new float[M.N]; var st = new float[M.N]; var seen = new HashSet<int>(); var first = new Dictionary<int, string>(); var why = new List<string>(); int storms = 0; for (int i = 0; i < Gi("t", 120) * 20; i++)
                {
                    if (b.Tick % 20 == 10) foreach (var u in b.Units)
                        {
                            var q = new Rand(9, b.Tick, u.Id, Use.Setup); if (!u.Fights || !q.P(.06f)) continue; int w = q.I(8); if (w == 0) b.Cmd(u, Order.Of(Ord.Hold)); else if (w <= 3) b.Cmd(u, Order.Move(u.X + q.R(-90, 90), u.Z + q.R(-90, 90), q.P(.4f))); else if (w == 4) { var o = new Order { T = Ord.Stance, V = 1 + q.I(3) }; b.Cmd(u, o); }
                            else if (w == 5) { var h = D.Houses.Where(h => h.Rooms != null && M0.Hyp(h.X - u.X, h.Z - u.Z) < 120).ToList(); if (h.Count > 0) { var k = h[q.I(h.Count)]; var o = Order.Move(k.X, k.Z, true); o.T = Ord.Garrison; o.House = k.I; b.Cmd(u, o); } } else { var e = b.Units.Where(e => e.Fights && b.Foe(u, e)).OrderBy(e => M0.Hyp(e.X - u.X, e.Z - u.Z)).FirstOrDefault(); if (e != null) b.Cmd(u, Order.Attack(e.Id, w == 7, w == 7)); }
                        }
                    b.Step(); b.Events.Clear(); if (p == 0 && b.Tick % 20 == 0) { foreach (var u in b.Units) if (u.Brain is SquadBrain { Storming: >= 0 }) storms++; for (int k = 0; k < M.N; k++) { var u = b.Units[M.Un[k]]; if (M.Here(k) && M.In[k] < 0 && !b.Nav.Stand(M.X[k], M.Z[k], .1f)) { if (!first.ContainsKey(k)) first[k] = $"[{b.T:0} 秒起站不住 {Where(b, M.X[k], M.Z[k])} {u.State} {u.Order.T}]"; } else first.Remove(k); bool wants = M.Here(k) && u.Fights && u.Brain is SquadBrain s && s.Wants(k); if (!wants || M0.Hyp(M.X[k] - qx[k], M.Z[k] - qz[k]) > .8f) { qx[k] = M.X[k]; qz[k] = M.Z[k]; st[k] = b.T; } else if (b.T - st[k] > 25 && seen.Add(k)) why.Add($"{Where(b, M.X[k], M.Z[k])} 从 {first.GetValueOrDefault(k)} {b.T:0} 秒 {u.Kind} 兵{k} ({M.X[k]:0.0},{M.Z[k]:0.0}) {u.State} {u.Order.T} 压{u.Sup:0} {((SquadBrain)u.Brain).Status} {((SquadBrain)u.Brain).Man(k)}"); } }
                }
                sum[p] = Sum(b); if (p == 0) { say = $"{m.Id} {g}：{l.Count} 个班 {M.N} 人，剩 {string.Join("/", b.Fac.Select(f => Alive(b, f.I)))}，强攻 {storms} 班秒，想走走不动超过 25 秒的 {seen.Count} 个{Sane(b)}"; foreach (var s in why.Take(Gi("show", 4))) say += "\n    " + s; }
            }
            if (sum[0] != sum[1]) rc = 1; Console.WriteLine($"{(sum[0] == sum[1] ? "" : "并行不一样 ")}{say}");
        }
        return rc;
    }

    // ---- 肩扛导弹打飞机：只看发不发、朝不朝它去（飞机模块还没有）----
    static int AirT()
    {
        var db = GameDb.Get; foreach (string ka in Gs("a", "vr_sa7,zr_igl,zc_hn5")) { var air = db.Kinds.First(k => k.Cls == Cls.Air && k.Modern && k.Gen == db.Kind[ka].Gen); var b = New(Two(ka, air.Id, 500, 5)); var A = b.Units[1]; A.Air = new AirRec { Key = air.Ac }; var p = new AirRec.Plane { X = A.X - 900, Y = b.L.Y(A.X, A.Z) + 300, Z = A.Z, H = C.PI / 2, V = 120 }; A.Air.Planes.Add(p); int n = 0; float off = 0, t0 = 0; while (b.T < 25) { p.Px = p.X; p.X += 90 * C.DT; A.X = p.X; b.Step(); foreach (var e in b.Events) if (e.T == EvT.Launch && e.A == 0) { n++; if (n == 1) { t0 = b.T; var d = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(p.X, p.Y, p.Z) - e.P); off = MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(d, System.Numerics.Vector3.Normalize(e.V)), -1, 1)) * 57.3f; } } b.Events.Clear(); } Console.WriteLine($"{ka} {db.Kind[ka].Label} 对 {air.Label}：25 秒发射 {n} 枚，第一枚在 {t0:0.0} 秒，离目标方向 {off:0.0} 度"); }
        return 0;
    }

    // ---- 打掩体里的人：战壕、窗口。探身还击的和缩着的分开量 ----
    static int Dug()
    {
        var db = GameDb.Get; string ka = G("a", "wb_rif"), kb = G("b", "wd_rif"); db.Kind[ka].Gr = db.Kind[ka].Rg = db.Kind[kb].Gr = db.Kind[kb].Rg = 0; var ms = Modern(1).ToList(); foreach (string where in Gs("in", "壕,窗")) foreach (string ds in Gs("d", "60,120,200"))
            {
                float d = float.Parse(ds); long[] shots = new long[2], hits = new long[2]; double[] sup = new double[2], tm = new double[2]; object l = new(); int n = 0; Parallel.ForEach(ms, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
                {
                    if (Volatile.Read(ref n) >= Gi("runs", 10)) return; var D = LandData.Load(m.Path); var L = new LandState(D); var nav = new Nav(L); int c = 0; IEnumerable<(float x, float z, float nx, float nz, int h)> Q() { if (where == "壕") foreach (var tr in D.Trenches) { var (x, z, dx, dz) = tr.L.Pt(tr.L.Len / 2); float q = M0.Hyp(dx, dz); if (q > .1f && L.Deep(x, z) > 1.2f) { yield return (x, z, dz / q, -dx / q, -1); yield return (x, z, -dz / q, dx / q, -1); } } else foreach (var h in D.Houses) if (h.Rooms != null && !h.Ruined && h.Rooms.Wins.Length > 4) for (int s = 0; s < 4; s++) { float a = s * C.PI / 2; h.World(MathF.Sin(a), MathF.Cos(a), out float wx, out float wz); yield return (h.X, h.Z, wx - h.X, wz - h.Z, h.I); } }
                    foreach (var (x, z, nx, nz, h) in Q())
                    {
                        if (c >= 2 || Volatile.Read(ref n) >= Gi("runs", 10)) break; float ax = x + nx * d, az = z + nz * d; if (MathF.Abs(ax) > 500 || MathF.Abs(az) > 500 || nav.Cost(NavC.Foot, ax, az) > 3 || L.InBox(ax, az) >= 0 || !L.LosY(ax, az, L.Y(ax, az) + 1.4f, x + nx * 9, z + nz * 9, L.D.Bare(x + nx * 9, z + nz * 9) + 1)) continue; c++; Interlocked.Increment(ref n); float a = MathF.Atan2(-nx, -nz);
                        for (int p = 0; p < 2; p++) { var b = New(Many(m.File, (uint)(5 + c), (ka, 0, ax, az, a, -1), (kb, 1, x, z, a + C.PI, h))); var A = b.Units[0]; var E = b.Units[1]; ((SquadBrain)A.Brain).Mode = 1; int sh = 0; double su = 0; float s0 = 0; while (b.T < 60 && E.N > 3) { A.Morale = E.Morale = 900; A.Shock = E.Shock = 0; A.Sup = 0; E.Will = p == 0; A.LastHit = 0; b.Step(); foreach (var e in b.Events) if (e.T == EvT.Shot && e.A == 0) sh++; b.Events.Clear(); if (E.Sup > 0) su += MathF.Max(0, E.Sup - s0 + .23f); if (E.Sup > 25) E.Sup = 0; s0 = E.Sup; if (A.N < 5) break; } lock (l) { shots[p] += sh; hits[p] += E.N0 - E.N; sup[p] += su; tm[p] += b.T; } }
                    }
                }); Console.WriteLine($"{ka} 打{where}里的 {kb}，{d} 米，{n} 处：探身的 每次打倒 {(double)hits[0] / Math.Max(1, shots[0]):0.0000}（{shots[0]} 枪）压 {sup[0] / Math.Max(1, shots[0]):0.0}；缩着的 {(double)hits[1] / Math.Max(1, shots[1]):0.0000}（{shots[1]} 枪）压 {sup[1] / Math.Max(1, shots[1]):0.0}");
            }
        return 0;
    }

    // ---- 沿着战壕走；过铁丝网、蹚水 ----
    static int WalkT()
    {
        int n = 0, came = 0, nt = 0; double deep = 0, sp = 0; var bad = new List<string>(); object l = new(); Parallel.ForEach(Modern(1).Where(m => LandData.Load(m.Path).Trenches.Length > 1), new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
        {
            var D = LandData.Load(m.Path); int c = 0; foreach (var tr in D.Trenches)
            {
                if (tr.L.Len < 60 || c >= 1) continue; float s0 = MathF.Max(6, tr.L.Len / 2 - 60), s1 = MathF.Min(tr.L.Len - 6, tr.L.Len / 2 + 60); var a = tr.L.Pt(s0); var z = tr.L.Pt(s1); var L = new LandState(D); if (L.Deep(a.x, a.z) < 1.2f || L.Deep(z.x, z.z) < 1.2f) continue; c++; float nx = a.dz, nz = -a.dx; var b = New(Many(m.File, 5, ("wb_rif", 0, a.x, a.z, 0, -1), ("wd_rif", 1, Math.Clamp(a.x + nx * 220, -560, 560), Math.Clamp(a.z + nz * 220, -560, 560), 0, -1))); b.Units[1].Will = false; var U = b.Units[0]; b.Step(); b.Cmd(U, Order.Move(z.x, z.z, false)); string how = $"{((SquadBrain)U.Brain).Route?.Count} 点 {(((SquadBrain)U.Brain).Trenching ? "壕" : "地面")} 看见敌人 {U.Near.Count} 中心离壕 {tr.L.At(U.X, U.Z).D:0.0} 深 {L.Deep(U.X, U.Z):0.0}"; bool trp = ((SquadBrain)U.Brain).Trenching; int dn = 0, k = 0; while (b.T < 150 && ((SquadBrain)U.Brain).Moving | b.T < 1) { b.Units[1].Will = false; b.Step(); b.Events.Clear(); for (int i = U.O; i < U.O + U.N0; i++) if (b.M.Alive[i] == 1 && b.M.V[i] > .1f) { k++; if (b.M.Deep[i] > 1) dn++; } } float d = M0.Hyp(U.X - z.x, U.Z - z.z); lock (l) { n++; if (d < 15) came++; else bad.Add($"{m.Id} 离目的地还有 {d:0} 米，{b.T:0} 秒 {U.State}"); if (trp && dn < k * .6) bad.Add($"{m.Id} 壕 {tr.K} 长 {tr.L.Len:0} 半宽 {tr.Hw} 只有 {P(dn / (double)Math.Max(1, k))} 在壕里，{b.T:0} 秒，路 {how}"); if (trp) { nt++; deep += dn / (double)Math.Max(1, k); } sp += b.T; }
            }
        });
        Console.WriteLine($"沿战壕挪 120 米：{n} 条，到了 {came}，走战壕的 {nt} 个班（其余没看见敌人、壕又绕远，走地面），走着的时候在壕里 {P(deep / Math.Max(1, nt))}，平均 {sp / n:0} 秒"); foreach (var s in bad.Take(6)) Console.WriteLine("  " + s);
        n = 0; int over = 0; double tw = 0, cr = 0; bad.Clear(); foreach (var m in Modern(1))
        {
            var D = LandData.Load(m.Path); var L = new LandState(D); if (L.Wire == null || n >= Gi("runs", 12)) continue; var nav = new Nav(L); for (int j = 100; j < 500 && n < 40; j += 7) { bool got = false; for (int i = 100; i < 500; i += 7) if (L.Wire[j * 600 + i] == 3) { float x = i * 2 - 600, z = j * 2 - 600; if (nav.Cost(NavC.Foot, x, z - 20) > 3 || nav.Cost(NavC.Foot, x, z + 20) > 3 || L.InBox(x, z - 20) >= 0 || L.InBox(x, z + 20) >= 0) continue; var b = New(Many(m.File, 5, ("wb_rif", 0, x, z - 20, 0, -1), ("wd_rif", 1, -560, -560, 0, -1))); var U = b.Units[0]; b.Cmd(U, Order.Move(x, z + 20, false)); int wm = 0; while (b.T < 150 && ((SquadBrain)U.Brain).Moving | b.T < 1) { b.Step(); b.Events.Clear(); for (int q = U.O; q < U.O + U.N0; q++) { int a = (int)((b.M.X[q] + 600) / 2), c = (int)((b.M.Z[q] + 600) / 2); if (a >= 0 && c >= 0 && a < 600 && c < 600 && L.Wire[c * 600 + a] == 3) wm++; } } n++; got = true; float d = M0.Hyp(U.X - x, U.Z - z - 20); if (d < 22) over++; else bad.Add($"{m.Id} ({x:0},{z:0}) 离目的地还有 {d:0} 米，{b.T:0} 秒"); tw += b.T; cr += wm / 20.0 / U.N; break; } if (got) break; }
        }
        Console.WriteLine($"过铁丝网走 40 米：{n} 处，过去了 {over}，平均 {tw / n:0} 秒，每人在网里 {cr / n:0} 秒"); foreach (var s in bad.Take(6)) Console.WriteLine("  " + s); return 0;
    }
    // ---- 喷火：打空地上的、战壕里的、屋里的 ----
    // ---- 溃退：三方里有两方是敌人，一方在自己和家之间。往哪儿跑、收不收得拢 ----
    static int RoutT()
    {
        foreach (bool shoot in new[] { false, true })
        {
            int n = 0, rally = 0, off = 0, dead = 0, still = 0, near = 0; double d0 = 0, d1 = 0, tr = 0, left = 0; var bad = new List<string>(); object l = new(); Parallel.ForEach(Modern(Gi("step", 2)), new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
            {
                var D = LandData.Load(m.Path); var L = new LandState(D); var nav = new Nav(L); var r = new Rand(7, 0, m.I, Use.Setup); for (int q = 0; q < 300; q++)
                {
                    float x = r.R(-250, 250), z = r.R(-250, 250); var st = Many(m.File, 5, ("xb_rif", 0, x, z, 0, -1), ("xd_rif", 1, x, z, 0, -1), ("va_rif", 2, x, z, 0, -1)); var F = st.Factions; float hx = F[0].HomeX - x, hz = F[0].HomeZ - z, h = MathF.Max(1, M0.Hyp(hx, hz)); hx /= h; hz /= h; float x1 = x + hx * 110, z1 = z + hz * 110, x2 = x + hz * 110, z2 = z - hx * 110;     // 甲在回家的路上，乙在侧面
                    if (nav.Cost(NavC.Foot, x, z) > 3 || nav.Cost(NavC.Foot, x1, z1) > 3 || nav.Cost(NavC.Foot, x2, z2) > 3 || L.InBox(x, z) >= 0 || L.InBox(x1, z1) >= 0 || L.InBox(x2, z2) >= 0) continue;
                    var b = New(Many(m.File, 5, ("xb_rif", 0, x, z, MathF.Atan2(hx, hz), -1), ("xd_rif", 1, x1, z1, MathF.Atan2(-hx, -hz), -1), ("va_rif", 2, x2, z2, MathF.Atan2(-hz, hx), -1))); var U = b.Units[0]; float Dist() => MathF.Min(M0.Hyp(U.X - b.Units[1].X, U.Z - b.Units[1].Z), M0.Hyp(U.X - b.Units[2].X, U.Z - b.Units[2].Z)); void Calm() { b.Units[1].Will = b.Units[2].Will = shoot; b.Units[1].Sup = b.Units[2].Sup = 0; b.Units[1].Morale = b.Units[2].Morale = 90; } while (b.T < 3) { Calm(); b.Step(); b.Events.Clear(); }
                    U.Morale = 0; float a = Dist(), t0 = b.T, e = a, tb = -1; bool broke = false; while (b.T < t0 + 120) { Calm(); b.Step(); b.Events.Clear(); if (U.State == UState.Rout && !broke) { broke = true; tb = b.T; } if (G("v", "") != "" && b.Tick % 60 == 0) Console.WriteLine($"  {m.Id} {b.T:0} 秒 {U.State} 剩{U.N} 在{S(U)} 甲{S(b.Units[1])} 乙{S(b.Units[2])} 知道 {string.Join(",", U.Near.Select(q => $"{q.E.Id}:{q.D:0}{q.E.State}"))} 去 {(((SquadBrain)U.Brain).Route is { Count: > 0 } R ? $"{R[^1]} 共{R.Count}点" : "无")}"); if (broke && U.State != UState.Rout) break; if (b.T - t0 < 30 && U.N > 0) e = Dist(); }
                    lock (l) { n++; d0 += a; d1 += e; if (!broke) { bad.Add($"{m.Id} 没溃：{U.State} 剩 {U.N} 士 {U.Morale:0}"); continue; } if (U.State == UState.Ok) { rally++; tr += b.T - tb; left += U.N / (double)U.N0; } else if (U.State == UState.Rout) { still++; bad.Add($"{m.Id} 120 秒还在溃 剩 {U.N} 士 {U.Morale:0} 离敌 {Dist():0} {S(U)}"); } else if (Enumerable.Range(U.O, U.N0).Any(i => b.M.St[i] == Do.Off)) off++; else dead++; if (e < a - 15) { near++; bad.Add($"{m.Id} 往敌人那边跑了：{a:0} → {e:0} 米"); } } break;
                }
            }); static string S(Unit u) => $"({u.X:0},{u.Z:0})";
            Console.WriteLine($"溃退（敌人{(shoot ? "照打" : "不开火")}，一个敌班挡在回家路上、一个在侧面）：{n} 次，离最近的敌人 {d0 / n:0} → 30 秒后 {d1 / n:0} 米，越跑越近的 {near}；重新集结 {rally}（平均 {tr / Math.Max(1, rally):0} 秒，剩 {P(left / Math.Max(1, rally))} 的人），跑出地图 {off}，跑的路上打光 {dead}，两分钟还在跑 {still}"); foreach (var s in bad.Take(Gi("show", 5))) Console.WriteLine("  " + s);
        }
        return 0;
    }

    static int PillT()
    {
        int n = 0, outs = 0, ins = 0, all = 0; double t0 = 0, t1 = 0; var bad = new List<string>(); object l = new(); Parallel.ForEach(Modern(1), new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, m =>
        {
            var D = LandData.Load(m.Path); if (D.Pills.Length == 0) return; var L = new LandState(D); var nav = new Nav(L); for (int k = 0; k < Math.Min(2, D.Pills.Length); k++)
            {
                var p = D.Pills[k]; float X = float.NaN, Z = 0; for (int q = 0; q < 12 && float.IsNaN(X); q++) { float a = p.A + q * C.TAU / 12, x = p.X + MathF.Sin(a) * 45, z = p.Z + MathF.Cos(a) * 45; if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) < 560 && nav.Cost(NavC.Foot, x, z) < 3 && L.InBox(x, z) < 0) { X = x; Z = z; } } if (float.IsNaN(X)) continue;
                var b = New(Many(m.File, 5, ("xb_rif", 0, p.X, p.Z, p.A, -1), ("xd_rif", 1, -560, -560, 0, -1))); var U = b.Units[0]; var S = (SquadBrain)U.Brain; int In() => Enumerable.Range(U.O, U.N0).Count(i => b.M.Alive[i] == 1 && Pilled(b, b.M.X[i], b.M.Z[i])); float Run(float t) { float e = b.T + t, s = b.T; do { b.Step(); b.Events.Clear(); } while (b.T < e && (b.T < s + 1 || S.Moving)); return b.T - s; }
                Run(2); int a0 = In(); if (a0 == 0) continue; b.Cmd(U, Order.Move(X, Z, false)); float o = Run(90); int a1 = In(); string who = string.Join("；", Enumerable.Range(U.O, U.N0).Where(i => b.M.Alive[i] == 1 && M0.Hyp(b.M.X[i] - X, b.M.Z[i] - Z) > 25).Take(2).Select(i => { var q = L.Boxes.First(q => q.Pill == k); float a = b.M.X[i] - q.X, c = b.M.Z[i] - q.Z; return $"兵{i} 横{q.C * a - q.S * c:0.0} 纵{q.S * a + q.C * c:0.0} {Where(b, b.M.X[i], b.M.Z[i])} {string.Join(",", b.L.BoxesAt(b.M.X[i], b.M.Z[i]).ToArray().Where(o => b.L.Boxes[o].Has(b.M.X[i], b.M.Z[i], .6f)).Select(o => $"{o}薄{b.L.Boxes[o].Thin}堡{b.L.Boxes[o].Pill}"))} 深{b.L.Dt(b.M.X[i], b.M.Z[i]):0.0} 令{U.Order.T} {U.State} {S.Man(i)}"; })); float far = M0.Hyp(U.X - X, U.Z - Z); b.Cmd(U, Order.Move(p.X, p.Z, false)); float r = Run(90); int a2 = In(); lock (l) { n++; all += a0; outs += a0 - a1; ins += a2; t0 += o; t1 += r; if (a1 > 0 || far > 25 || a2 < a0) bad.Add($"{(who == "" ? "" : who + "\n    ")}{m.Id} 碉堡{k} {p.W:0.0}×{p.D:0.0}：里头 {a0}，出去以后 {a1}（离目的地 {far:0} 米，{o:0} 秒），回来 {a2}（{r:0} 秒）"); }
            }
        });
        Console.WriteLine($"{n} 座碉堡：开头里头 {all} 人，出去 {outs}，用 {t0 / n:0} 秒；45 米外回来进去 {ins} 人，用 {t1 / n:0} 秒"); foreach (var s in bad.Take(Gi("show", 10))) Console.WriteLine("  " + s); return 0;
    }
    static int FlameT()
    {
        string ka = G("a", "wd_flm"), kb = G("b", "wb_rif"); foreach (string where in Gs("in", "地,壕,屋")) { int n = 0, won = 0, puff = 0, burnt = 0, fire = 0; double la = 0, lb = 0, tt = 0; foreach (var m in Modern(1)) { if (n >= Gi("runs", 8)) break; var D = LandData.Load(m.Path); var L = new LandState(D); var nav = new Nav(L); float x = 40, z = 40, nx = 0, nz = 1; int h = -1; if (where == "壕") { var tr = D.Trenches.FirstOrDefault(t => t.L.Len > 40 && L.Deep(t.L.Pt(t.L.Len / 2).x, t.L.Pt(t.L.Len / 2).z) > 1.2f); if (tr == null) continue; var p = tr.L.Pt(tr.L.Len / 2); x = p.x; z = p.z; nx = p.dz; nz = -p.dx; } else if (where == "屋") { var q = D.Houses.FirstOrDefault(q => q.Rooms != null && !q.Ruined && q.Rooms.Fl.Length == 1 && q.Rooms.Wins.Length > 3); if (q == null) continue; h = q.I; x = q.X; z = q.Z; } float ax = x + nx * 45, az = z + nz * 45; if (nav.Cost(NavC.Foot, ax, az) > 3 || L.InBox(ax, az) >= 0 || h < 0 && where != "壕" && nav.Cost(NavC.Foot, x, z) > 3) continue; n++; float a = MathF.Atan2(-nx, -nz); var b = New(Many(m.File, (uint)n, (ka, 0, ax, az, a, -1), (ka, 0, ax + nz * 12, az - nx * 12, a, -1), (kb, 1, x, z, a + C.PI, h))); var E = b.Units[2]; for (int i = 0; i < 2; i++) b.Cmd(b.Units[i], Order.Attack(2, false, true)); while (b.T < 90 && E.Fights && (b.Units[0].Fights || b.Units[1].Fights)) { b.Step(); for (int i = 0; i < 2; i++) foreach (var q in b.Units[i].Out.Heats) if (q.Len > 0) puff++; foreach (var e in b.Events) if (e.T == EvT.Fall && e.C == (int)Cause.Fire) { if (e.Fac == 1) burnt++; else fire++; } b.Events.Clear(); } if (!E.Fights) won++; tt += b.T; la += 1 - (double)Alive(b, 0) / Total(b, 0); lb += E.Loss; } Console.WriteLine($"{ka} ×2 攻{where}里的 {kb}：{n} 次赢 {won}，{tt / Math.Max(1, n):0} 秒，喷 {(double)puff / Math.Max(1, n):0.0} 次，烧倒 {burnt}，烧着自己人 {fire}；损失 {P(la / n)} / {P(lb / n)}"); }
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
