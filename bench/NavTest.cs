using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 寻路测试。navtest [地图…]：不写就测 16 张；写 all 测全部；加 -v 每张图都打印细节
public static class NavTest
{
    static readonly string[] Pick16 = ["m000", "m001", "m004", "m014", "m020", "m038", "m043", "m046", "m059", "m064", "m071", "m072", "m084", "m088", "m094", "m097", "m101", "m116", "m119", "m125"];
    static readonly NavC[] All = [NavC.Foot, NavC.Skirm, NavC.Horse, NavC.Gun, NavC.Elephant, NavC.Chariot, NavC.TankBig, NavC.Tank, NavC.Wheel, NavC.Push];
    public static List<string> Bad = [];
    public static string[] Maps(string[] a, string[] def) { var l = a.Where(s => s.StartsWith('m')).ToArray(); return a.Contains("all") ? Skirmish.Maps.Select(m => m.File).ToArray() : l.Length > 0 ? l : def; }
    public static int Run(string[] a)
    {
        bool v = a.Contains("-v"); var ms = Maps(a, Pick16); double tb = 0, tr = 0; int nr = 0; var per = new List<double>(); var sub = new List<float>(); _ = new Nav(new LandState(LandData.Load(Skirmish.Map("m000").Path)));
        foreach (var m in ms)
        {
            var i = Skirmish.Map(m); var D = LandData.Load(i.Path); var L = new LandState(D); var sw = Stopwatch.StartNew(); var n = new Nav(L); double b = sw.Elapsed.TotalMilliseconds; tb += b; int bad0 = Bad.Count;
            Rules(i, L, n); int pass = Narrow(i, L, n); var t = Routes(i, L, n, per, sub); nr += t.n; tr += t.ms;
            Console.WriteLine($"{m} {i.Id,-10} 建图 {b,4:f0} 毫秒  走得到的地方 {string.Join(" ", All.Select(c => $"{c}{n.Share(c) * 100:f0}"))}%  窄处过得去 {pass}  路线 {t.n} 条 {t.ms * 1000 / Math.Max(1, t.n):f0} 微秒/条，折点 {t.pts:f1}，贴墙进水 {t.hit}{(Bad.Count > bad0 ? "  ✗ " + (Bad.Count - bad0) + " 处不对" : "")}");
            if (v) foreach (var s in Bad.Skip(bad0).Take(12)) Console.WriteLine("    " + s);
        }
        per.Sort(); sub.Sort(); if (per.Count > 0) Console.WriteLine($"路线用时（微秒，单线程）：中位 {per[per.Count / 2]:f0}，九成 {per[per.Count * 9 / 10]:f0}，最长 {per[^1]:f0}。比最优多走：平均 {(sub.Average() - 1) * 100:f1}%，九成 {(sub[sub.Count * 9 / 10] - 1) * 100:f1}%，最多 {(sub[^1] - 1) * 100:f1}%");
        Typical(); Column(); Same(ms); Many(); Trenches(); Flee(); Hulks(ms); Edges(); Soak(ms); Slow(ms);
        foreach (var s in Bad.Take(25)) Console.WriteLine("  ✗ " + s); Console.WriteLine(Bad.Count == 0 ? "寻路：全部通过" : $"寻路：{Bad.Count} 处不对"); return Bad.Count == 0 ? 0 : 1;
    }
    static void Check(bool ok, string s) { if (!ok) Bad.Add(s); }

    // 规则：墙里、深水里谁都过不去；开阔平地按表算；战壕人过得去、轮子过不去
    static void Rules(MapInfo m, LandState L, Nav n)
    {
        var r = new Random(5); int wet = 0, box = 0, open = 0; for (int q = 0; q < 6000; q++)
        {
            float x = (float)r.NextDouble() * 1160 - 580, z = (float)r.NextDouble() * 1160 - 580; int c = n.Idx(x, z); float cx = n.Cx(c), cz = n.Cz(c); bool near = n.Passes.Any(p => p.Open && MathF.Abs(p.Along(cx, cz)) < p.L + 6 && MathF.Abs(p.Side(cx, cz)) < p.W / 2 + 6); if (near) continue;
            float f = n.Cost(NavC.Foot, x, z); if (L.Wet(cx, cz)) { wet++; Check(All.All(k => float.IsInfinity(n.Cost(k, x, z))), $"{m.File} 深水能走 {cx:f0},{cz:f0}"); continue; }
            int bi = L.InBox(cx, cz, .3f, true); if (bi >= 0 && L.Boxes[bi].Hs.All(h => !L.D.Houses[h].Ruined) && L.Boxes[bi].Hs.Length > 0) { box++; Check(All.All(k => float.IsInfinity(n.Cost(k, x, z))), $"{m.File} 墙里能走 {cx:f0},{cz:f0}"); continue; }
            if (L.At(cx, cz) == 0 && L.InBox(cx, cz, 5, true) < 0 && L.ChurnAt(cx, cz) == 0 && L.Deep(cx, cz) == 0 && !float.IsInfinity(f)) { open++; Check(f >= 1 && f < 60, $"{m.File} 空地费用 {f}"); }
        }
    }
    // 每座桥、每个渡口、每道门、每条土坝：每种走法都要能从一头到另一头，不绕远
    static int Narrow(MapInfo m, LandState L, Nav n)
    {
        int ok = 0; foreach (var p in n.Passes) foreach (var c in new[] { NavC.Foot, NavC.Horse, NavC.Gun, NavC.Elephant, NavC.Tank, NavC.Wheel, NavC.Push })
            {
                if (p.K == "院门" && c > NavC.Skirm || (p.W < 3 && c != NavC.Foot)) continue; float e = p.L + (p.K == "院门" ? 0 : 6), x0 = p.X - p.Nx * e, z0 = p.Z - p.Nz * e, x1 = p.X + p.Nx * e, z1 = p.Z + p.Nz * e; if (MathF.Max(MathF.Abs(x0), MathF.Max(MathF.Abs(z0), MathF.Max(MathF.Abs(x1), MathF.Abs(z1)))) > 640) continue;
                if (float.IsInfinity(n.Cost(c, p.X, p.Z))) { Check(false, $"{m.File} {p.K} {p.X:f0},{p.Z:f0} 宽 {p.W:f1} {c} 当中不通"); continue; }
                var w = n.Route(c, x0, z0, x1, z1); float len = Nav.Length(w, x0, z0); bool good = len < 2 * e * 1.35f + 12 && M0.Hyp(w[^1].X - x1, w[^1].Z - z1) < 10; Check(good, $"{m.File} {p.K} {p.X:f0},{p.Z:f0} 宽 {p.W:f1} {c}：走了 {len:f0} 米，直线 {2 * e:f0} 米，终点差 {M0.Hyp(w[^1].X - x1, w[^1].Z - z1):f0} 米"); if (good) ok++;
            }
        return ok;
    }
    static (float x, float z) Spot(Nav n, NavC c, Random r) { for (; ; ) { float x = (float)r.NextDouble() * 1100 - 550, z = (float)r.NextDouble() * 1100 - 550; if (n.Open(c, x, z) && n.Stand(x, z)) return (x, z); } }
    // 随机路线：走得通吗，会不会撞墙、下深水，花多久，比最优的多走多少
    static (int n, double ms, float pts, int hit) Routes(MapInfo m, LandState L, Nav n, List<double> per, List<float> sub)
    {
        var r = new Random(11); int cnt = 0, hit = 0; double ms = 0; float pts = 0; var sw = new Stopwatch(); foreach (var c in new[] { NavC.Foot, NavC.Horse, NavC.TankBig, NavC.Wheel }) for (int q = 0; q < 40; q++)
            {
                var a = Spot(n, c, r); var b = Spot(n, c, r); if (q < 1) n.Path(c, a.x, a.z, b.x, b.z); sw.Restart(); var P = n.Path(c, a.x, a.z, b.x, b.z); double t = sw.Elapsed.TotalMilliseconds; ms += t; per.Add(t * 1000); cnt++; pts += P.Count; float x = a.x, z = a.z, cost = 0; var e = P[^1]; Check(M0.Hyp(e.X - b.x, e.Y - b.z) < 8, $"{m.File} {c} {a} → {b} 没走到，差 {M0.Hyp(e.X - b.x, e.Y - b.z):f0} 米");
                foreach (var p in P) { float l = M0.Hyp(p.X - x, p.Y - z); cost += n.Line(c, x, z, p.X, p.Y); for (float s = 0; s < l; s += .5f) { float X = x + (p.X - x) * s / l, Z = z + (p.Y - z) * s / l; bool w = L.Wet(X, Z); int bi = w ? -1 : InSolid(L, X, Z); if (w || bi >= 0) { hit++; Check(false, $"{m.File} {c} 路线穿过{(w ? "深水" : "墙")} {X:f0},{Z:f0}（{a.x:f0},{a.z:f0} → {b.x:f0},{b.z:f0}）{Side(n, X, Z)}{(bi < 0 ? "" : $" 盒子 {string.Join(",", L.Boxes[bi].Hs.Select(h => L.D.Houses[h].K + (L.D.Houses[h].Cored ? "芯" : "") + (L.D.Houses[h].Ruined ? "废" : "")))} {L.Boxes[bi].X:f0},{L.Boxes[bi].Z:f0} 半宽 {L.Boxes[bi].W:f1}×{L.Boxes[bi].D:f1} 高 {L.Boxes[bi].H:f1} 这格 {n.Cost(c, X, Z):f1}")}；这一段 {x:f0},{z:f0} → {p.X:f0},{p.Y:f0}"); break; } } x = p.X; z = p.Y; }
                if (q < 12) { float best = Exact(n, c, a, b); if (best < 1e8f && cost < 1e8f) sub.Add(cost / best); }
            }
        return (cnt, ms, pts / cnt, hit);
    }
    static string Side(Nav n, float x, float z) { var p = n.Passes.Where(p => p.Open).MinBy(p => MathF.Max(MathF.Abs(p.Along(x, z)) - p.L, MathF.Abs(p.Side(x, z)) - p.W / 2)); return p == null ? "" : $" 旁边是{p.K} 半长 {p.L:f1} 宽 {p.W:f1}，沿 {p.Along(x, z):f1} 偏 {p.Side(x, z):f1}"; }
    // 4 米一格，墙角最多蹭进 .23 米，人自己会让开
    static int InSolid(LandState L, float x, float z) { foreach (int i in L.BoxesAt(x, z)) { var b = L.Boxes[i]; if (b.Lo <= 0 && b.Has(x, z, -.25f) && !(b.Hs.Length > 0 && b.Hs.All(h => L.D.Houses[h].Ruined || L.Houses[h]?.Razed == true))) return i; } return -1; }
    // 对照：普通的 Dijkstra，8 邻格
    static float Exact(Nav n, NavC c, (float x, float z) a, (float x, float z) b) { var f = n.Spread(c, [(n.Idx(b.x, b.z), 0)]); return f.Dist(a.x, a.z); }

    // 典型的 600 米路线
    static void Typical()
    {
        var L = new LandState(LandData.Load(Skirmish.Map("m088").Path)); foreach (var f in new[] { "m014", "m059", "m077", "m088", "m116" })
        {
            var n = new Nav(new LandState(LandData.Load(Skirmish.Map(f).Path))); var r = new Random(3); var sw = new Stopwatch(); double t = 0, tw = 0; int cnt = 0; for (int q = 0; q < 400 && cnt < 120; q++) { var a = Spot(n, NavC.Foot, r); var b = Spot(n, NavC.Foot, r); float d = M0.Hyp(a.x - b.x, a.z - b.z); if (d < 520 || d > 680) continue; cnt++; sw.Restart(); n.Path(NavC.Foot, a.x, a.z, b.x, b.z); t += sw.Elapsed.TotalMilliseconds; if (cnt == 1) n.Route(NavC.Foot, a.x, a.z, b.x, b.z, 30); sw.Restart(); n.Route(NavC.Foot, a.x, a.z, b.x, b.z, 30); tw += sw.Elapsed.TotalMilliseconds; }
            Console.WriteLine($"  {f} 600 米左右的步兵路线 {cnt} 条：单人 {t / cnt:f3} 毫秒，半宽 30 米的编队 {tw / cnt:f3} 毫秒"); Check(t / cnt < .8, $"{f} 600 米路线平均 {t / cnt:f2} 毫秒，太慢");
        }
    }
    // 编队过桥：路线告诉他在哪儿收成纵队、能并排走几路、在哪儿展开；房子塌了以后头一次问路要多久
    static void Column()
    {
        foreach (var f in new[] { "m116", "m046" }) { var n = new Nav(new LandState(LandData.Load(Skirmish.Map(f).Path))); foreach (var p in n.Passes.Where(p => p.K is "桥" or "门").Take(1)) { float d = p.L + (p.K == "门" ? 38 : 70), x0 = p.X - p.Nx * d + p.Nz * 25, z0 = p.Z - p.Nz * d - p.Nx * 25, x1 = p.X + p.Nx * d, z1 = p.Z + p.Nz * d; var w = n.Route(NavC.Foot, x0, z0, x1, z1, 40); Console.WriteLine($"  {f} 横宽 80 米的营从 {x0:f0},{z0:f0} 去 {x1:f0},{z1:f0}，过{p.K}宽 {p.W:f1} 米（步兵 {p.Files(.78f)} 路、骑兵 {p.Files(1.55f)} 路）：{string.Join(" → ", w.Select(q => $"{q.X:f0},{q.Z:f0}{(q.End == 1 ? "[收拢]" : q.End == 2 ? "[展开]" : "")}宽{q.W:f0}"))}"); Check(w.Any(q => q.End == 1 && q.G == p) && w.Any(q => q.End == 2 && q.G == p) && w.First(q => q.End == 2).W <= p.W, f + " 编队过窄处没有收拢展开"); } }
        var L = new LandState(LandData.Load(Skirmish.Map("m084").Path)); var m = new Nav(L); m.Route(NavC.Foot, -300, 0, 300, 0, 20); int c = 0; double a = 0, b = 0; var sw = new Stopwatch(); foreach (var h in L.D.Houses.Where(h => h.Rooms != null).Take(30)) { L.Hurt(h.I).Razed = true; m.Touch(h.X, h.Z, h.R + 2); sw.Restart(); m.Open(NavC.Foot, 0, 0); a += sw.Elapsed.TotalMilliseconds; sw.Restart(); m.Width(NavC.Foot, 0, 0); b += sw.Elapsed.TotalMilliseconds; c++; } Console.WriteLine($"  柏林塌一座房子以后头一次问路：重标连通 {a / c:f2} 毫秒，重算宽度 {b / c:f2} 毫秒"); Check((a + b) / c < 12, "重算连通和宽度太慢");
    }
    // 破坏以后只重算一圈，要和整张图重算一样
    static void Same(string[] ms)
    {
        int cells = 0, nt = 0; double us = 0; foreach (var f in ms)
        {
            var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var n = new Nav(L); var r = new Random(7); var sw = new Stopwatch(); void T(float x, float z, float R) { sw.Restart(); n.Touch(x, z, R); us += sw.Elapsed.TotalMilliseconds * 1000; nt++; }
            for (int q = 0; q < 12; q++) { float x = (float)r.NextDouble() * 1000 - 500, z = (float)r.NextDouble() * 1000 - 500, R = 2 + (float)r.NextDouble() * 5; Dig(L, x, z, R); T(x, z, R * 1.6f); }
            if (L.Wire != null) foreach (var w in L.D.WireSegs.Take(200).Where((_, i) => i % 9 == 0)) { for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { int k = ((int)(w.Z + 600) / 2 + j) * 600 + (int)(w.X + 600) / 2 + i; if (k >= 0 && k < 360000) L.Wire[k] = 0; } T(w.X, w.Z, 6); }
            foreach (var h in L.D.Houses.Where((h, i) => !h.Cored && i % 7 == 0).Take(12)) { var o = L.Boxes.Where(b => b.Hs.Contains(h.I)).ToArray(); if (o.Any(b => b.Hs.Length > 1)) continue; L.Hurt(h.I).Razed = true; L.Boxes.RemoveAll(o.Contains); L.Bin(); T(h.X, h.Z, h.R + 3); }
            foreach (var h in L.D.Houses.Where((h, i) => h.Cored && h.K != "gate" && i % 9 == 0).Take(6)) { var u = L.Hurt(h.I); Array.Clear(u.A); Array.Clear(u.B); L.Boxes.RemoveAll(b => b.Hs.Contains(h.I)); L.Bin(); T(h.X, h.Z, h.R + 2); }
            foreach (var o in L.D.Forts) { var u = L.HurtF(o.I); u.K[0][1] = 0; u.K[1][u.K[1].Length / 2] = 0; T(o.X, o.Z, 40); }
            n.Wreck(20, 30, .7f, 7, 3.4f); var m = new Nav(L); m.Wreck(20, 30, .7f, 7, 3.4f); foreach (var c in All) { var a = n.Costs(c); var b = m.Costs(c); for (int q = 0; q < a.Length; q++) if (!(a[q] == b[q] || MathF.Abs(a[q] - b[q]) < 1e-4f)) { cells++; if (cells < 6) Bad.Add($"{f} {c} 局部重算和整张不一样 {n.Cx(q):f0},{n.Cz(q):f0}：{a[q]} / {b[q]}"); } }
            // 缺口要能过人
            foreach (var p in n.Passes) if (p.Open && p.K == "缺口") { float x0 = p.X - p.Nx * (p.L + 4), z0 = p.Z - p.Nz * (p.L + 4), x1 = p.X + p.Nx * (p.L + 4), z1 = p.Z + p.Nz * (p.L + 4); if (!n.Open(NavC.Foot, x0, z0) || !n.Open(NavC.Foot, x1, z1)) continue; var w = n.Route(NavC.Foot, x0, z0, x1, z1); Check(Nav.Length(w, x0, z0) < 2 * p.L + 30, $"{f} 缺口 {p.X:f0},{p.Z:f0} 过不去：绕了 {Nav.Length(w, x0, z0):f0} 米"); }
        }
        Console.WriteLine($"局部重算 {nt} 次，平均 {us / nt:f0} 微秒，和整张重算不同的格子 {cells}"); Check(cells == 0, "局部重算和整张重算不一样");
    }
    static void Dig(LandState L, float x, float z, float r) { L.NeedDet(); int i0 = (int)((x - r + 600) * 2), i1 = (int)((x + r + 600) * 2), j0 = (int)((z - r + 600) * 2), j1 = (int)((z + r + 600) * 2); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float d = M0.Hyp(i * .5f - 600 - x, j * .5f - 600 - z) / r; if (d < 1) L.Det[j * 2400 + i] = (short)MathF.Min(L.Det[j * 2400 + i], -(36 * r + 12) * (1 - d * d)); } L.Remask(i0, j0, i1, j1); }
    // 200 支部队同时问路，和单线程的结果要一样
    static void Many()
    {
        var n = new Nav(new LandState(LandData.Load(Skirmish.Map("m088").Path))); var r = new Random(9); var q = new (float x, float z, float X, float Z)[2000]; for (int i = 0; i < q.Length; i++) { var a = Spot(n, NavC.Foot, r); var b = Spot(n, NavC.Foot, r); q[i] = (a.x, a.z, b.x, b.z); }
        var A = new List<Vector2>[q.Length]; var B = new List<Vector2>[q.Length]; for (int i = 0; i < q.Length; i++) A[i] = n.Path((NavC)(i % 10), q[i].x, q[i].z, q[i].X, q[i].Z); int diff = 0; var fresh = new Nav(new LandState(LandData.Load(Skirmish.Map("m088").Path))); Parallel.For(0, q.Length, i => B[i] = fresh.Path((NavC)(i % 10), q[i].x, q[i].z, q[i].X, q[i].Z)); for (int i = 0; i < q.Length; i++) if (!A[i].SequenceEqual(B[i])) diff++; // 头一遍：连通、宽度也是几个线程抢着建的
        var sw = Stopwatch.StartNew(); long g0 = GC.GetTotalAllocatedBytes(true); Parallel.For(0, q.Length, i => B[i] = n.Path((NavC)(i % 10), q[i].x, q[i].z, q[i].X, q[i].Z)); double t = sw.Elapsed.TotalMilliseconds; long g = GC.GetTotalAllocatedBytes(true) - g0; for (int i = 0; i < q.Length; i++) if (!A[i].SequenceEqual(B[i])) diff++;
        Console.WriteLine($"2000 条路多线程一起算 {t:f0} 毫秒，每条分配 {g / q.Length} 字节，和单线程不同的 {diff} 条"); Check(diff == 0, "多线程寻路结果不一样");
    }
    static void Trenches()
    {
        int ok = 0, all = 0; double len = 0, dir = 0; foreach (var f in new[] { "m059", "m060", "m065", "m081" })
        {
            var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var n = new Nav(L); var r = new Random(2); var T = L.D.Trenches; for (int q = 0; q < 60; q++)
            {
                var a = T[r.Next(T.Length)]; var b = T[r.Next(T.Length)]; var p = a.L.Pt((float)r.NextDouble() * a.L.Len); var e = b.L.Pt((float)r.NextDouble() * b.L.Len); if (MathF.Max(MathF.Abs(p.x), MathF.Abs(e.x)) > 590) continue; all++; var P = n.Trench(p.x, p.z, e.x, e.z, 5, out float l); if (P == null) continue; ok++; len += l; dir += M0.Hyp(p.x - e.x, p.z - e.z); float x = p.x, z = p.z; int dry = 0, tot = 0;
                foreach (var w in P) { float s = M0.Hyp(w.X - x, w.Y - z); for (float t = 0; t < s; t += 2) { tot++; if (L.Deep(x + (w.X - x) * t / s, z + (w.Y - z) * t / s) < .5f) dry++; } x = w.X; z = w.Y; } Check(dry <= tot * .25f + 8, $"{f} 壕里的路有 {dry}/{tot} 露在外头");
            }
        }
        Console.WriteLine($"壕网：随便挑两处，{ok}/{all} 对能一路走壕，平均 {len / Math.Max(1, ok):f0} 米（直线 {dir / Math.Max(1, ok):f0} 米）"); Check(ok > all / 5, "壕网几乎走不通");
    }
    static void Flee()
    {
        foreach (var f in new[] { "m014", "m072" })
        {
            var n = new Nav(new LandState(LandData.Load(Skirmish.Map(f).Path))); var sw = Stopwatch.StartNew(); var F = n.Flee(NavC.Foot, 0, 680); double ms = sw.Elapsed.TotalMilliseconds; sw.Restart(); F = n.Flee(NavC.Foot, 480, 480); ms = Math.Min(ms, sw.Elapsed.TotalMilliseconds); var r = new Random(4); int bad = 0; float walk = 0; for (int q = 0; q < 100; q++) { var a = Spot(n, NavC.Foot, r); float x = a.x, z = a.z; int s = 0; while (s++ < 700 && F.Ahead(x, z, out float X, out float Z)) { walk += M0.Hyp(X - x, Z - z); x = X; z = Z; } if (MathF.Max(MathF.Abs(x), MathF.Abs(z)) < 630) bad++; }
            Console.WriteLine($"  {f} 往家跑的路铺满全图 {ms:f1} 毫秒，100 人平均跑 {walk / 100:f0} 米到边，没到边的 {bad}"); Check(bad == 0, f + " 溃兵跑不到边上");
        }
    }
    // 残骸停在桥上、门洞里：占掉一边的从另一边过，横着堵死的车过不去（从旁边浅滩过的不算）、人翻得过去，拖走以后和原来一样
    static void Hulks(string[] ms)
    {
        int side = 0, shut = 0, men = 0; foreach (var f in ms)
        {
            var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var n = new Nav(L); var was = All.Select(c => n.Costs(c).ToArray()).ToArray(); int done = 0; foreach (var p in n.Passes.ToArray())
            {
                if (p.K is not ("桥" or "门") || p.W < 4 || p.W > 12 || done >= 6) continue; float e = p.Hi + 14, x0 = p.X - p.Nx * e, z0 = p.Z - p.Nz * e, x1 = p.X + p.Nx * e, z1 = p.Z + p.Nz * e; if (MathF.Max(MathF.Max(MathF.Abs(x0), MathF.Abs(z0)), MathF.Max(MathF.Abs(x1), MathF.Abs(z1))) > 600) continue; bool Can(NavC c, out List<NavWay> w) { w = n.Route(c, x0, z0, x1, z1); return M0.Hyp(w[^1].X - x1, w[^1].Z - z1) < 8 && Nav.Length(w, x0, z0) < 2 * e * 1.4f + 14; }
                if (!Can(NavC.Foot, out _) || !Can(NavC.Tank, out _)) continue; done++; float dir = MathF.Atan2(p.Nx, p.Nz); int v = n.Version;
                if (p.W >= 7) { float o = p.W / 2 - 1.7f; int id = n.Wreck(p.X + p.Nz * o, p.Z - p.Nx * o, dir, 6.5f, 3.3f); Check(MathF.Abs(p.Gap - (p.W - 3.35f)) < .06f && p.Mid < 0, $"{f} {p.K} 宽 {p.W:f1} 剩 {p.Gap:f1} 偏 {p.Mid:f1}"); bool ok = Can(NavC.Tank, out var w); Check(ok, $"{f} {p.K} {p.X:f0},{p.Z:f0} 宽 {p.W:f1}：旁边还有 {p.Gap:f1} 米，战车过不去"); if (ok) { side++; float px = x0, pz = z0; foreach (var q in w) { float l = M0.Hyp(q.X - px, q.Z - pz); for (float s = 0; s < l; s += .5f) if (!n.Stand(px + (q.X - px) * s / l, pz + (q.Z - pz) * s / l, 0) && L.InBox(px + (q.X - px) * s / l, pz + (q.Z - pz) * s / l) < 0) { Check(false, $"{f} {p.K} {p.X:f0},{p.Z:f0}：路线穿过残骸 沿 {p.Along(px + (q.X - px) * s / l, pz + (q.Z - pz) * s / l):f1} 偏 {p.Side(px + (q.X - px) * s / l, pz + (q.Z - pz) * s / l):f1}"); break; } px = q.X; pz = q.Z; } } n.Unwreck(id); }
                int a = n.Wreck(p.X, p.Z, dir + MathF.PI / 2, MathF.Max(6.5f, p.W), 3.3f); Check(n.Version > v, "残骸没让 Version 变"); foreach (var c in new[] { NavC.Tank, NavC.Wheel, NavC.Gun, NavC.Horse }) if (Can(c, out var r)) { float px = x0, pz = z0; foreach (var q in r) { float u0 = p.Along(px, pz), u1 = p.Along(q.X, q.Z); if (u0 < 0 != u1 < 0) { float s = p.Side(px, pz) + (p.Side(q.X, q.Z) - p.Side(px, pz)) * u0 / (u0 - u1); Check(MathF.Abs(s) > p.W / 2, $"{f} {p.K} {p.X:f0},{p.Z:f0} 横着堵死了，{c} 还从上头过，偏 {s:f1}"); } px = q.X; pz = q.Z; } } shut++; bool mf = Can(NavC.Foot, out _); Check(mf, $"{f} {p.K} {p.X:f0},{p.Z:f0} 宽 {p.W:f1} 人翻不过残骸"); if (mf) men++; n.Unwreck(a); n.Unwreck(a); Check(p.Gap == p.W && p.Mid == 0, "拖走以后没恢复");
            }
            for (int k = 0; k < All.Length; k++) Check(n.Costs(All[k]).SequenceEqual(was[k]), $"{f} {All[k]} 残骸拖走以后路网没恢复");
        }
        Console.WriteLine($"残骸：占掉半边从旁边过的桥和门 {side} 处；横着堵死 {shut} 处，车都过不去，人翻得过 {men}");
    }
    // 坏输入、图外、没变化的 Touch、盒子格子够不够宽
    static void Edges()
    {
        var L = new LandState(LandData.Load(Skirmish.Map("m084").Path)); var n = new Nav(L); float nan = float.NaN, inf = float.PositiveInfinity; var sw = Stopwatch.StartNew(); foreach (var (a, b, c, d) in new[] { (nan, 0f, 10f, 10f), (0f, 0f, nan, 5f), (0f, 0f, inf, -inf), (-5000f, 90f, 5000f, 90f), (30f, 40f, 30f, 40f), (-648f, -648f, 648f, 648f) }) foreach (var k in All)
            { var w = n.Route(k, a, b, c, d, 25); Check(w.Count > 0, "空路线"); if (!float.IsNaN(a + b + c + d)) Check(w.All(q => MathF.Abs(q.X) <= 648 && MathF.Abs(q.Z) <= 648), $"{k} {a},{b} → {c},{d} 走到图外 {w[^1]}"); n.Straight(k, a, b, c, d); n.Reach(k, a, b, c, d); n.Width(k, a, b); n.Cost(k, a, b); }
        n.Trench(nan, 0, 3, 3, 4, out _); n.InTrench(-9000, 9000, 5, out _, out _, out _); Check(n.Avoid([]) == null, "没有火力点也绕路"); var E = n.Spread(NavC.Foot, []); Check(!E.Ahead(0, 0, out _, out _) && float.IsInfinity(E.Dist(0, 0)), "没有目的地的流场"); E.Ahead(nan, nan, out _, out _); E.Ahead(9999, -9999, out _, out _); Check(sw.ElapsedMilliseconds < 3000, $"坏输入花了 {sw.ElapsedMilliseconds} 毫秒");
        // danger：给不出数、无穷大都要走得完；里头再寻路要报错，不能悄悄算坏
        foreach (float bad in new[] { nan, inf, -3 }) { var w = n.Route(NavC.Foot, -300, -200, 300, 200, 0, _ => bad); Check(w.Count > 0 && M0.Hyp(w[^1].X - 300, w[^1].Z - 200) < 20, $"danger 返回 {bad} 就走不到"); }
        bool threw = false; try { n.Route(NavC.Foot, -300, -200, 300, 200, 0, _ => { n.Route(NavC.Foot, 0, 0, 50, 50, 0, _ => 1); return 1; }); } catch (InvalidOperationException) { threw = true; } Check(threw, "danger 里再寻路没报错");
        // 没改变任何东西的 Touch 不让存着的路线作废
        int v = n.Version; for (int i = 0; i < 20; i++) n.Touch(i * 20 - 200, 30, 8); Check(n.Version == v, "没变化也加了 Version"); L.Hurt(L.D.Houses.First(h => h.Rooms != null && !h.Ruined).I); var o = L.D.Houses.First(h => h.Rooms != null && !h.Ruined && MathF.Abs(h.X) < 400 && MathF.Abs(h.Z) < 400); L.Hurt(o.I).Razed = true; L.Boxes.RemoveAll(b => b.Hs.Length == 1 && b.Hs[0] == o.I); L.Bin(); n.Touch(o.X, o.Z, o.R + 2); Check(n.Version > v, "房子塌了 Version 没变");
        // 盒子按 16 米格子存，边上放宽 2.5 米；路网要查到 3.8 米远
        int far = 0, miss = 0, cells = 0; foreach (var f in new[] { "m000", "m059", "m068", "m084", "m088", "m116", "m119" }) { var l = new LandState(LandData.Load(Skirmish.Map(f).Path)); var grid = new Nav(l); var near = new HashSet<int>(); for (int i = 0; i < l.Boxes.Count; i++) { var b = l.Boxes[i]; if (b.Lo > 0) continue; float q = b.R + 6; for (int z = grid.Idx(0, b.Z - q) / grid.N; z <= grid.Idx(0, b.Z + q) / grid.N; z++) for (int x = grid.Idx(b.X - q, 0) % grid.N; x <= grid.Idx(b.X + q, 0) % grid.N; x++) { float X = grid.Cx(z * grid.N + x), Z = grid.Cz(z * grid.N + x); if (!b.Has(X, Z, 3.8f)) continue; cells++; if (l.BoxesAt(X, Z).Contains(i)) continue; if (b.Has(X, Z, 2.6f)) miss++; else far++; } } } Console.WriteLine($"房屋边上的格子 {cells} 个：没查到的 2.6 米内 {miss} 个、3.8 米内 {far} 个"); Check(miss == 0 && far < cells / 1000, "盒子格子放宽得不够，路网查不全");
    }
    // 十种走法、带和不带宽度的大量路线：不穿墙、不下深水、都走得到。前七条是以前会擦到桥边深水的
    static void Soak(string[] ms)
    {
        int Hit(LandState L, List<NavWay> w, float x, float z) { foreach (var p in w) { float l = M0.Hyp(p.X - x, p.Z - z); for (float s = 0; s < l; s += .5f) { float X = x + (p.X - x) * s / l, Z = z + (p.Z - z) * s / l; if (L.Wet(X, Z)) return 1; if (InSolid(L, X, Z) >= 0) return 2; } x = p.X; z = p.Z; } return 0; }
        foreach (var (f, c, sx, sz, ex, ez, hw) in new[] { ("m064", NavC.Foot, -69.994415f, 177.70923f, -388.11652f, -385.77557f, 0f), ("m029", NavC.Elephant, -259.1936f, 60.807922f, 545.6726f, 248.82574f, 25f), ("m051", NavC.Gun, -165.9708f, 306.19263f, 298.28003f, 309.70532f, 0f), ("m074", NavC.Foot, -29.769897f, 19.321838f, 221.85858f, -198.57898f, 0f), ("m074", NavC.Foot, -69.89914f, 209.27539f, 282.4386f, 34.453613f, 25f), ("m097", NavC.Horse, 110.63202f, -156.07678f, 15.02771f, 179.7547f, 25f), ("m115", NavC.TankBig, -8.817139f, -127.184235f, 423.99127f, -496.4277f, 0f) }) { var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var w = new Nav(L).Route(c, sx, sz, ex, ez, hw); Check(Hit(L, w, sx, sz) == 0 && M0.Hyp(w[^1].X - ex, w[^1].Z - ez) < 8, $"{f} {c} 桥边的水角又擦到了"); }
        static int Back(List<NavWay> w, float x, float z) { int n = 0; for (int i = 0; i + 1 < w.Count; i++) { float a = w[i].X - x, b = w[i].Z - z, c = w[i + 1].X - w[i].X, d = w[i + 1].Z - w[i].Z, l = M0.Hyp(a, b), m = M0.Hyp(c, d); if (l > 4 && m > 4 && a * c + b * d < -.85f * l * m) n++; x = w[i].X; z = w[i].Z; } return n; }
        int tot = 0, wet = 0, box = 0, off = 0, back = 0; Parallel.ForEach(ms, new ParallelOptions { MaxDegreeOfParallelism = 4 }, f => { var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var n = new Nav(L); var r = new Random(77); foreach (var c in All) for (int q = 0; q < 40; q++) { var a = Spot(n, c, r); var b = Spot(n, c, r); var w = n.Route(c, a.x, a.z, b.x, b.z, q % 3 == 0 ? 25 : 0); System.Threading.Interlocked.Increment(ref tot); if (M0.Hyp(w[^1].X - b.x, w[^1].Z - b.z) > 8) System.Threading.Interlocked.Increment(ref off); System.Threading.Interlocked.Add(ref back, Back(w, a.x, a.z)); int h = Hit(L, w, a.x, a.z); if (h == 1) System.Threading.Interlocked.Increment(ref wet); else if (h == 2) System.Threading.Interlocked.Increment(ref box); } });
        Console.WriteLine($"十种走法随机路线 {tot} 条：下深水 {wet}，穿墙 {box}，没走到 {off}，折返 {back}"); Check(back <= tot / 2000, $"随机路线折返 {back} 处"); Check(wet <= 1 + tot / 50000 && box == 0 && off == 0, $"随机路线：下深水 {wet} 穿墙 {box} 没走到 {off}");
    }
    // 最慢的路线到底慢在哪儿：热身以后再走一遍，记分配。超过 4 毫秒的多走几遍取最快的，别把别的程序抢处理器算进来
    static void Slow(string[] ms)
    {
        var all = new List<(double us, string s)>(); long al = 0; int cnt = 0; foreach (var f in ms.Take(20)) { var n = new Nav(new LandState(LandData.Load(Skirmish.Map(f).Path))); var r = new Random(11); foreach (var c in new[] { NavC.Foot, NavC.Horse, NavC.TankBig, NavC.Wheel }) { var P = Enumerable.Range(0, 40).Select(_ => (a: Spot(n, c, r), b: Spot(n, c, r))).ToArray(); foreach (var (a, b) in P.Take(4)) n.Route(c, a.x, a.z, b.x, b.z); foreach (var (a, b) in P) { double best = 1e9; for (int k = 0; k < (best > 4000 ? 10 : 2); k++) { long g = GC.GetAllocatedBytesForCurrentThread(); long t0 = Stopwatch.GetTimestamp(); n.Route(c, a.x, a.z, b.x, b.z); best = Math.Min(best, Stopwatch.GetElapsedTime(t0).TotalMilliseconds * 1000); if (k == 1) { al += GC.GetAllocatedBytesForCurrentThread() - g; cnt++; } } all.Add((best, $"{f} {c} {a.x:f0},{a.z:f0} → {b.x:f0},{b.z:f0}")); } } }
        all.Sort((a, b) => b.us.CompareTo(a.us)); Console.WriteLine($"热身以后带宽度的路线 {cnt} 条：中位 {all[cnt / 2].us:f0} 微秒，九成 {all[cnt / 10].us:f0}，最长 {all[0].us:f0}（{all[0].s}），第二 {all[1].us:f0}（{all[1].s}）；每条分配 {al / cnt} 字节"); foreach (var g in all.GroupBy(q => q.s.Split(' ')[0] + " " + q.s.Split(' ')[1]).OrderByDescending(g => g.Average(q => q.us)).Take(6)) Console.WriteLine($"    {g.Key} 平均 {g.Average(q => q.us):f0} 微秒"); Check(all[0].us < 9000, "有的路线太慢"); Check(al / cnt < 4000, "寻路分配太多");
    }
}
