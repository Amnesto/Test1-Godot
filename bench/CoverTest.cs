using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 掩体测试。covertest [地图…|all] [-v]
public static class CoverTest
{
    static readonly string[] Def = ["m000", "m001", "m014", "m038", "m043", "m046", "m106", "m112", "m051", "m059", "m064", "m068", "m071", "m076", "m084", "m088", "m116", "m119"];
    static readonly List<string> Bad = []; static void Check(bool ok, string s) { if (!ok) Bad.Add(s); }
    public static int Run(string[] a)
    {
        var ms = NavTest.Maps(a, Def); bool v = a.Contains("-v"); var sum = new long[18]; double bt = 0; _ = new Cover(new LandState(LandData.Load(Skirmish.Map("m059").Path)));
        foreach (var f in ms)
        {
            var m = Skirmish.Map(f); var L = new LandState(LandData.Load(m.Path)); _ = new Nav(L); var sw = Stopwatch.StartNew(); var c = new Cover(L); double b = sw.Elapsed.TotalMilliseconds; bt += b; var n = new int[18]; int odd = 0, stuck = 0;
            for (int i = 0; i < c.N; i++) { ref var s = ref c.S[i]; n[(int)s.K]++; sum[(int)s.K]++; float l = MathF.Abs(s.Nx * s.Nx + s.Nz * s.Nz - 1); if (!Cover.Kinds[(int)s.K].Omni && l > .15f && s.K is not (CovK.Corner or CovK.Post)) odd++; if (c.From(i) is not (Cover.Src.House or Cover.Src.Pill or Cover.Src.Trench or Cover.Src.Tree or Cover.Src.Rock) && L.InBox(s.X, s.Z, -.05f, true) is int q && q >= 0 && !L.Boxes[q].Hs.All(h => L.D.Houses[h].Ruined)) stuck++; }
            Check(odd == 0, $"{f} 有 {odd} 个位置的朝向不是单位长度"); Check(stuck == 0, $"{f} 有 {stuck} 个位置在墙里"); Check(c.N > 40, f + " 几乎没有掩体");
            if (ms.Length < 40 || c.N < 400) Console.WriteLine($"{f} {m.Id,-10} {b,4:f0} 毫秒 {c.N,6} 个：{string.Join(" ", Enumerable.Range(0, 18).Where(k => n[k] > 0).Select(k => $"{(CovK)k}{n[k]}"))}");
            Rooms(f, L, c); Hurt(f, L, c); if (v) Draw(f, L, c);
        }
        Console.WriteLine($"{ms.Length} 张图平均 {bt / ms.Length:f0} 毫秒。各种合计：{string.Join(" ", Enumerable.Range(0, 18).Select(k => $"{(CovK)k}{sum[k]}"))}"); if (ms.Length >= 16) for (int k = 0; k < 18; k++) if (k != (int)CovK.Wreck) Check(sum[k] > 0, $"{(CovK)k} 一个都没有");
        Picks("m059"); Picks("m084"); Picks("m014"); Speed(); if (!v) { Draw("m068", null, null); Draw("m088", null, null); }
        foreach (var s in Bad.Take(25)) Console.WriteLine("  ✗ " + s); Console.WriteLine(Bad.Count == 0 ? "掩体：全部通过" : $"掩体：{Bad.Count} 处不对"); return Bad.Count == 0 ? 0 : 1;
    }
    // 屋里的位置都在屋里，窗口朝外
    static void Rooms(string f, LandState L, Cover c)
    {
        int bad = 0, inw = 0; foreach (var h in L.D.Houses) { if (h.Rooms == null || h.Ruined) continue; var (a, b) = c.Berths(h.I); if (MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 560) Check(b - a == h.Rooms.Wins.Length + h.Rooms.Posts.Length, $"{f} 房子 {h.I} 位置 {b - a} 个，窗 {h.Rooms.Wins.Length} 岗 {h.Rooms.Posts.Length}"); for (int i = a; i < b; i++) { ref var s = ref c.S[i]; h.Local(s.X, s.Z, out float x, out float z); if (MathF.Abs(x) > h.W / 2 || MathF.Abs(z) > h.D / 2) bad++; if (s.K == CovK.Win && MathF.Max(MathF.Abs((s.X + s.Nx * 1.4f - h.X) * h.C - (s.Z + s.Nz * 1.4f - h.Z) * h.S) - h.W / 2 + h.Rooms.Sx, MathF.Abs((s.X + s.Nx * 1.4f - h.X) * h.S + (s.Z + s.Nz * 1.4f - h.Z) * h.C) - h.D / 2 + h.Rooms.Sz) < -.6f) inw++; } }
        Check(bad == 0, $"{f} {bad} 个屋里的位置跑到屋外"); Check(inw == 0, $"{f} {inw} 个窗口朝里");
    }
    // 房子塌、弹坑、残骸、墙板、城墙：旧的作废、新的出现，占着的人让出来；对照一遍不会再变
    static void Hurt(string f, LandState L, Cover c)
    {
        int man = 0; foreach (var h in L.D.Houses.Where(h => h.Rooms != null && !h.Ruined && h.K != "pile" && MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 500).Take(3)) { var (a, b) = c.Berths(h.I); if (b == a) continue; Check(c.Take(a, man) && c.Of(man) == a && c.S[a].Owner == man, "占不住位置"); Check(!c.Take(a, man + 1), "一个位置占了两个人"); int n0 = c.N; L.Hurt(h.I).Razed = true; L.Boxes.RemoveAll(o => o.Hs.Contains(h.I)); L.Bin(); c.Sync(); Check(c.S[a].Dead && c.Of(man) < 0, "房子塌了位置还在"); if (L.InBox(h.X, h.Z, 1) < 0) Check(c.N > n0, $"{f} 房子 {h.I} {h.K} 塌了没有瓦砾"); man += 2; }
        int n1 = c.N; var cr = new Crater(30, 40, 2.5f, 1, false); L.Craters.Add(cr); c.Sync(); int n2 = c.N; c.Sync(); c.Hole(cr); Check(c.N == n2, "对照两遍多出了位置"); c.Wreck(-20, 60, .5f, 6.5f, 3, 2.4f); Check(L.At(30, 40) == 4 || L.InBox(30, 40, 3) >= 0 || n2 > n1, f + " 弹坑没有位置"); if (L.At(-20, 60) != 4 && L.InBox(-20, 60, 6) < 0) Check(c.N - n2 >= 6, $"{f} 残骸只有 {c.N - n2} 个位置");
        foreach (var h in L.D.Houses.Where(h => h.Rooms is { Wins.Length: > 3 } && L.Houses[h.I] == null && !h.Ruined).Take(2)) { var u = L.Hurt(h.I); var w = h.Rooms.Wins.FirstOrDefault(w => w.F == 0); if (w == null) continue; var k = u.K[w.S]; float len = HouseHurt.Len(h, w.S); int p = Math.Clamp((int)((w.U / len + .5f) * k.Length), 0, k.Length - 1); int al = Alive(c, h.I); k[p] = 0; c.Sync(); Check(Alive(c, h.I) < al, $"{f} 墙板倒了窗口还在"); }
        var g = L.D.Houses.FirstOrDefault(h => h.Cored && h.K != "gate" && L.Houses[h.I] == null); if (g != null) { var u = L.Hurt(g.I); int q = u.A.Length / 2, n3 = c.N; u.A[q] = u.B[q] = 0; c.Sync(); Check(c.N >= n3, "城墙缺口"); }
    }
    static int Alive(Cover c, int h) { var (a, b) = c.Berths(h); int n = 0; for (int i = a; i < b; i++) if (!c.S[i].Dead) n++; return n; }
    // 挑出来的位置：朝向对、不重叠、多线程一样
    static void Picks(string f)
    {
        var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); _ = new Nav(L); var c = new Cover(L); var r = new Random(3); int got = 0, all = 0, face = 0; var kinds = new int[18]; float dist = 0; for (int q = 0; q < 300; q++) { float x = (float)r.NextDouble() * 1000 - 500, z = (float)r.NextDouble() * 1000 - 500, a = (float)r.NextDouble() * 6.28f, tx = MathF.Sin(a), tz = MathF.Cos(a); var P = c.Pick(x, z, tx, tz, 10, 40, i => c.S[i].Owner < 0, true, true); all++; got += P.Count; for (int i = 0; i < P.Count; i++) { ref var s = ref c.S[P[i]]; kinds[(int)s.K]++; c.Pos(P[i], tx, tz, out float X, out float Z, out float nx, out float nz); dist += M0.Hyp(X - x, Z - z); if (nx * tx + nz * tz > .1f) face++; for (int j = 0; j < i; j++) { c.Pos(P[j], tx, tz, out float X1, out float Z1, out _, out _); Check(M0.Hyp(X - X1, Z - Z1) > 1 || s.Up != c.S[P[j]].Up, f + " 两个人挤在一处"); } } }
        Console.WriteLine($"  {f} 随便 300 处各给 10 人找位置（40 米内）：平均 {got / (float)all:f1} 个，离 {dist / Math.Max(1, got):f0} 米，朝着敌人 {100f * face / Math.Max(1, got):f0}%：{string.Join(" ", Enumerable.Range(0, 18).Where(k => kinds[k] > 0).OrderByDescending(k => kinds[k]).Select(k => $"{Cover.Kinds[k].Name}{100 * kinds[k] / got}%"))}");
    }
    static void Speed()
    {
        var L = new LandState(LandData.Load(Skirmish.Map("m084").Path)); _ = new Nav(L); var c = new Cover(L); var o = new List<int>(); Func<int, bool> free = i => c.S[i].Owner < 0; var r = new Random(1); var Q = Enumerable.Range(0, 2000).Select(_ => ((float)r.NextDouble() * 1000 - 500, (float)r.NextDouble() * 1000 - 500)).ToArray(); for (int k = 0; k < 2; k++) { long g = GC.GetAllocatedBytesForCurrentThread(); var sw = Stopwatch.StartNew(); foreach (var (x, z) in Q) c.Find(x, z, 0, 1, 12, 45, free, o, true, true); if (k == 1) { double us = sw.Elapsed.TotalMilliseconds * 1000 / Q.Length; Console.WriteLine($"  45 米内挑 12 个位置：{us:f0} 微秒一次，每次分配 {(GC.GetAllocatedBytesForCurrentThread() - g) / Q.Length} 字节"); Check(us < 400, "挑位置太慢"); } }
        var A = Q.Select(q => string.Join(",", c.Pick(q.Item1, q.Item2, 0, 1, 12, 45, free))).ToArray(); var B = new string[Q.Length]; Parallel.For(0, Q.Length, i => B[i] = string.Join(",", c.Pick(Q[i].Item1, Q[i].Item2, 0, 1, 12, 45, free))); Check(A.SequenceEqual(B), "多线程挑的位置不一样");
        var sy = Stopwatch.StartNew(); for (int i = 0; i < 20; i++) c.Sync(); Console.WriteLine($"  对照一遍 {sy.Elapsed.TotalMilliseconds / 20:f3} 毫秒（{c.N} 个位置，{L.D.Houses.Length} 座房子）");
    }
    // 文字画：1 米一格，# 墙，字母是位置，大写的是挑中的（敌人在上方）
    static void Draw(string f, LandState L, Cover c)
    {
        if (L == null) { L = new LandState(LandData.Load(Skirmish.Map(f).Path)); _ = new Nav(L); c = new Cover(L); } var h = L.D.Houses.Where(h => h.Rooms != null && !h.Ruined && MathF.Abs(h.X) < 400 && MathF.Abs(h.Z) < 400).OrderBy(h => MathF.Abs(h.W * h.D - 110)).FirstOrDefault(); float x0 = h?.X ?? 0, z0 = h?.Z ?? 0; var P = new HashSet<int>(c.Pick(x0, z0, 0, -1, 12, 30, i => true, true, true)); const string S = "tcobwhgkenviurxlsp";
        Console.WriteLine($"{f} {h?.K} {x0:f0},{z0:f0}　t战壕 c交通壕 o弹坑 b沙袋 w石墙 h树篱 g拒马 k路堤 e屋角 n屋后 v窗口 i岗位 u废墟 r瓦砾 l树 s石头 p碉堡；# 墙 ~ 水；大写是给 12 个人挑的，敌人在上"); for (int j = -16; j <= 16; j++) { var row = new char[70]; for (int i = 0; i < 70; i++) { float x = x0 + i - 35, z = z0 + j; row[i] = L.Wet(x, z) ? '~' : L.InBox(x, z, 0, true) >= 0 ? '#' : L.Deep(x, z) > .5f ? '_' : '.'; } for (int i = 0; i < c.N; i++) { ref var s = ref c.S[i]; int a = (int)MathF.Round(s.X - x0) + 35, b = (int)MathF.Round(s.Z - z0); if (s.Dead || b != j || a < 0 || a >= 70 || s.Up > 0) continue; char k = S[(int)s.K]; if (P.Contains(i)) row[a] = char.ToUpper(k); else if (!char.IsUpper(row[a])) row[a] = k; } Console.WriteLine(new string(row)); }
    }
}
