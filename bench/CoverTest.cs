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
    static readonly string[] Def = ["m000", "m001", "m014", "m038", "m043", "m046", "m106", "m112", "m051", "m059", "m064", "m068", "m071", "m076", "m078", "m084", "m088", "m116", "m119"];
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
        Picks("m059"); Picks("m084"); Picks("m014"); Refs(); Speed(); if (!v) { Draw("m068", null, null); Draw("m088", null, null); }
        foreach (var s in Bad.Take(25)) Console.WriteLine("  ✗ " + s); Console.WriteLine(Bad.Count == 0 ? "掩体：全部通过" : $"掩体：{Bad.Count} 处不对"); return Bad.Count == 0 ? 0 : 1;
    }
    // 屋里的位置都在屋里，窗口朝外
    static void Rooms(string f, LandState L, Cover c)
    {
        int bad = 0, inw = 0; foreach (var h in L.D.Houses) { if (h.Rooms == null || h.Ruined) continue; var (a, b) = c.Berths(h.I); if (h.Top != null) { int odd = 0, face = 0; for (int i = a; i < b; i++) { ref var s = ref c.S[i]; h.Local(s.X, s.Z, out float x, out float z); if (!h.Top.On(x, z, .1f) || MathF.Abs(h.By + h.H + s.Yy - h.By - h.Top.Y(x)) > .05f) odd++; if (s.K != CovK.Win || s.Side != (z > 0 ? 0 : 2)) face++; } Check(b - a >= (h.K == "gate" ? 4 : 6) || MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) > 560, $"{f} 城墙 {h.I} 顶上只有 {b - a} 个位置"); Check(odd == 0 && face == 0, $"{f} 城墙 {h.I} 顶上 {odd} 个位置悬空，{face} 个朝向不对"); continue; } if (MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 560) Check(b - a == h.Rooms.Wins.Length + h.Rooms.Posts.Length, $"{f} 房子 {h.I} 位置 {b - a} 个，窗 {h.Rooms.Wins.Length} 岗 {h.Rooms.Posts.Length}"); for (int i = a; i < b; i++) { ref var s = ref c.S[i]; h.Local(s.X, s.Z, out float x, out float z); if (MathF.Abs(x) > h.W / 2 || MathF.Abs(z) > h.D / 2) bad++; if (s.K == CovK.Win && MathF.Max(MathF.Abs((s.X + s.Nx * 1.4f - h.X) * h.C - (s.Z + s.Nz * 1.4f - h.Z) * h.S) - h.W / 2 + h.Rooms.Sx, MathF.Abs((s.X + s.Nx * 1.4f - h.X) * h.S + (s.Z + s.Nz * 1.4f - h.Z) * h.C) - h.D / 2 + h.Rooms.Sz) < -.6f) inw++; } }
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
    // 位置上记的是哪个弹坑、哪辆残骸；坏输入；碉堡炸了；残骸拖走以后路也通了
    static void Refs()
    {
        int holes = 0; foreach (var f in new[] { "m059", "m088", "m084" })
        {
            var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); var nv = new Nav(L); var c = new Cover(L); void Right(string when) { for (int i = 0; i < c.N; i++) { if (c.From(i) != Cover.Src.Hole) continue; ref var s = ref c.S[i]; bool ok = s.Ref >= 0 && s.Ref < L.Craters.Count; if (ok) { var k = L.Craters[s.Ref]; ok = MathF.Abs(M0.Hyp(s.X - k.X, s.Z - k.Z) - k.R * .66f) < .01f; } if (!ok) { Check(false, $"{f} {when}：第 {i} 个位置记的弹坑号 {s.Ref} 不对"); return; } if (when != "开局") continue; holes++; } } Right("开局");
            var r = new Random(4); for (int q = 0; q < 30; q++) { var k = new Crater((float)r.NextDouble() * 900 - 450, (float)r.NextDouble() * 900 - 450, 1.3f + (float)r.NextDouble() * 3, 1, false); if (q % 3 == 0) { c.Hole(k); L.Craters.Add(k); } else { L.Craters.Add(k); if (q % 3 == 1) c.Hole(k); } } Right("半秒里连着炸"); c.Sync(); Right("对照以后"); int n = c.N; c.Sync(); Check(c.N == n, f + " 弹坑重复登记");
            for (int i = 0; i < L.PillHp.Length; i++) L.PillHp[i] = 0; c.Sync(); for (int i = 0; i < c.N; i++) Check(c.From(i) != Cover.Src.Pill || c.S[i].Dead, f + " 碉堡炸了位置还在");
            var was = nv.Costs(NavC.Tank).ToArray(); for (int q = 0; q < 6; q++) { int w = c.Wreck(q * 60 - 150, 35, q, 6.5f, 3.2f, 2.4f); if (q % 2 == 0) { c.Unwreck(w); c.Unwreck(w); for (int i = 0; i < c.N; i++) Check(c.From(i) != Cover.Src.Wreck || c.S[i].Ref != w || c.S[i].Dead, "残骸拖走了位置还在"); Check(nv.Costs(NavC.Tank).SequenceEqual(was), f + " 残骸拖走了路还堵着"); } else was = nv.Costs(NavC.Tank).ToArray(); }
            var o = new List<int>(); foreach (var (x, z, m, R) in new[] { (float.NaN, 0f, 5, 40f), (9999f, -9999f, 5, 40f), (0f, 0f, 0, 40f), (0f, 0f, 5, 0f), (0f, 0f, 5, 4000f), (596f, 596f, 5, 60f), (-648f, 0f, 5, 80f) }) { int g = c.Find(x, z, 0, 1, m, R, null, o); Check(g == o.Count && g <= m, $"{x},{z} 要 {m} 个给了 {g} 个"); }
            c.Release(77); c.Release(77); int a = Enumerable.Range(0, c.N).First(i => !c.S[i].Dead), b = Enumerable.Range(a + 1, c.N - a - 1).First(i => !c.S[i].Dead); Check(c.Take(a, 5) && c.Take(b, 5) && c.S[a].Owner == -1 && c.Of(5) == b, "换位置没让出原来的"); c.Release(5); Check(c.S[b].Owner == -1 && c.Free(b, 0, 0), "让出来的还占着");
        }
        Console.WriteLine($"弹坑位置 {holes} 个，记的弹坑号都对"); Check(holes > 100, "弹坑位置太少");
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

// 屋里的路测试。roomtest [地图…|all]：每座能进的房子，从外头走到每个窗口和岗位，再走出来；清屋、驻守、院墙
public static class RoomTest
{
    static readonly string[] Def = ["m000", "m001", "m014", "m046", "m059", "m068", "m071", "m076", "m084", "m088", "m116", "m119", "m125"];
    static readonly Dictionary<string, (int n, string ex)> Bad = []; static void Check(bool ok, string k, Func<string> s) { if (ok) return; Bad.TryGetValue(k, out var v); Bad[k] = (v.n + 1, v.ex ?? s()); }
    public static int Run(string[] a)
    {
        var ms = NavTest.Maps(a, Def); long ins = 0, outs = 0, hs = 0, shut = 0, wn = 0; double us = 0, sec = 0; foreach (var f in ms)
        {
            var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); _ = new Nav(L); var c = new Cover(L); var r = new Random(5); var w = new RoomWalk(); var M = new Men(2); int step = Math.Max(1, L.D.Houses.Length / 260), hn = 0; var sw = new Stopwatch(); var ks = new Dictionary<string, int>(); foreach (var h in L.D.Houses)
            {
                if (h.Top != null /* 城墙另有 walltest */ || !Rooms.Livable(L, h.I) || MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) > 560 || h.I % step != 0) continue; hn++; hs++; var n = L.Now(h.I); int open = n.Gates.Count(g => !g.Blocked); wn += n.Gates.Count(g => g.K == 'w'); if (open == 0) { shut++; continue; } ks[h.K ?? ""] = ks.GetValueOrDefault(h.K ?? "") + 1;
                var (s0, s1) = c.Berths(h.I); for (int i = s0; i < s1; i += 1 + (s1 - s0) / 14)
                {
                    float an = (float)r.NextDouble() * 6.28f, x = h.X + MathF.Sin(an) * (h.R + 20), z = h.Z + MathF.Cos(an) * (h.R + 20); sw.Start(); var g = Rooms.Entry(n, x, z, 0, 0, false, out _); var s = c.S[i]; bool ok = Rooms.In(L, n, g, s.Room, s.X, s.Z, c.Floor(i), w); sw.Stop(); ins++; Check(ok, "进不去", () => $"{f} 房 {h.I} {h.K} 去 {s.Room} 间"); if (!ok) continue; Rooms.Out(h, g, 0, out x, out z); float fl = L.Y(x, z) - h.By; Follow(L, n, w, ref x, ref z, ref fl, g.R, f, out short rm, out float t); sec += t; Check(rm == s.Room && M0.Hyp(x - s.X, z - s.Z) < .1f && MathF.Abs(fl - c.Floor(i)) < .05f, "没走到位置", () => $"{f} 房 {h.I} {h.K} 到了 {rm} 间，该去 {s.Room}；高 {fl:f1}/{c.Floor(i):f1}");
                    sw.Start(); var e = Rooms.Leave(L, n, rm, x, z, fl, h.X + 40, h.Z, null, false, w, out _); sw.Stop(); outs++; Check(e != null, "出不来", () => $"{f} 房 {h.I} {h.K} 从 {rm} 间"); if (e == null) continue; Follow(L, n, w, ref x, ref z, ref fl, rm, f, out rm, out _); h.Local(x, z, out float lx, out float lz); Check(rm == -1 && (MathF.Abs(lx) > h.W / 2 - n.P.Sx || MathF.Abs(lz) > h.D / 2 - n.P.Sz) && !L.Wet(x, z), "出来以后还在屋里", () => $"{f} 房 {h.I} {h.K} {lx:f1},{lz:f1} 半宽 {h.W / 2:f1}×{h.D / 2:f1}");
                }
                Clear(f, L, n); Fill(f, L, c, h, r); See(f, L, n, M, r);
            }
            us += sw.Elapsed.TotalMilliseconds * 1000; Yards(f, L); if (ms.Length < 30) Console.WriteLine($"{f} {L.D.Id,-10} 走了 {hn} 座房子：{string.Join(" ", ks.OrderByDescending(k => k.Value).Take(9).Select(k => (k.Key == "" ? "民房" : k.Key) + k.Value))}");
        }
        Console.WriteLine($"{hs} 座房子，进屋 {ins} 次、出屋 {outs} 次，每次找路 {us / Math.Max(1, ins + outs):f1} 微秒，进门走到位置平均 {sec / Math.Max(1, ins):f1} 秒；门全堵死的 {shut} 座，翻窗口子 {wn} 个"); Check(shut <= hs / 20, "进不去的房子太多", () => $"{shut}"); Breach(); Sample("m088"); Sample("m000");
        foreach (var (k, v) in Bad) Console.WriteLine($"  ✗ {k} {v.n} 次，例如 {v.ex}"); Console.WriteLine(Bad.Count == 0 ? "房间：全部通过" : $"房间：{Bad.Count} 类不对"); return Bad.Count == 0 ? 0 : 1;
    }
    // 照着路走，每步 .1 秒：不穿墙（换房间必须在门洞或楼梯上），高度连得上
    static void Follow(LandState L, HouseNow n, RoomWalk w, ref float x, ref float z, ref float fl, int start, string f, out short rm, out float t)
    {
        rm = -1; t = 0; var h = n.H; int last = -1; for (int k = 0; k < 4000 && !w.Done; k++) { float x0 = x, z0 = z, f0 = fl; float v = MathF.Min(1.25f, w.Limit(fl)); bool more = w.Go(ref x, ref z, ref fl, ref rm, v * .1f); t += .1f; Check(M0.Hyp(x - x0, z - z0) < .2f, "一步跨得太远", () => $"{f} 房 {h.I}"); if (rm >= 0) { h.Local(x, z, out float a, out float b); var r = n.P.Rm[rm]; float o = MathF.Max(MathF.Max(r.X0 - a, a - r.X1), MathF.Max(r.Z0 - b, b - r.Z1)); int rr = rm; Check(o < .75f, "走出了房间", () => $"{f} 房 {h.I} {h.K} {rr} 间外 {o:f1} 米"); if (last >= 0 && last != rm) { int la = last; Check(n.P.Rm[last].Nb.Any(e => e.R == rr), "跳到不挨着的房间", () => $"{f} 房 {h.I} {la}→{rr}"); } last = rm; } if (!more) break; }
        Check(w.Done, "走不完", () => $"{f} 房 {h.I} {h.K}");
    }
    // 一队人清屋：每间都清到，不会没完没了
    static void Clear(string f, LandState L, HouseNow n)
    {
        n.Cnt = []; n.Tot = []; n.Cl = []; int at = 0, k = 0; for (; k < n.Nr + 2; k++) { int q = Rooms.Next(null, n, 0, at, 10); if (q < 0) break; Rooms.Spot(n, q, k, out float x, out float z); int rq = q; Check(Rooms.RoomAt(n.P, n.P.Rm[q].F, Loc(n, x, z).a, Loc(n, x, z).b) == q, "散开站到别的房间", () => $"{f} 房 {n.H.I} {rq} 间"); int wt = Rooms.Wait(n, at, q, k, out _, out _, out _); Check(wt == q || n.P.Rm[wt].Nb.Any(e => e.R == rq), "等的地方不挨着", () => $"{f} 房 {n.H.I}"); Rooms.Cleared(n, 0, q, 11); at = q; } int kk = k; Check(k <= n.Nr, "清不完", () => $"{f} 房 {n.H.I} {n.H.K} {n.Nr} 间清了 {kk} 次"); Check(Enumerable.Range(0, n.Nr).All(r => n.Cl[r] == 11), "漏了房间", () => $"{f} 房 {n.H.I}"); n.Cnt = []; n.Tot = []; n.Cl = [];
    }
    static (float a, float b) Loc(HouseNow n, float x, float z) { n.H.Local(x, z, out float a, out float b); return (a, b); }
    static void Fill(string f, LandState L, Cover c, House h, Random r)
    {
        var o = new List<Berth>(); float an = (float)r.NextDouble() * 6.28f; int k = Rooms.Garrison(L, h.I, MathF.Sin(an), MathF.Cos(an), 80, i => true, o); for (int i = 0; i < o.Count; i++) { h.Local(o[i].X, o[i].Z, out float a, out float b); Check(MathF.Abs(a) < h.W / 2 && MathF.Abs(b) < h.D / 2, "驻守的人站到屋外", () => $"{f} 房 {h.I}"); if (o[i].Slot < 0) for (int j = 0; j < i; j++) Check(o[j].Room != o[i].Room || M0.Hyp(o[i].X - o[j].X, o[i].Z - o[j].Z) > .5f, "驻守的人叠在一起", () => $"{f} 房 {h.I}"); } Check(k >= Math.Min(6, c.Berths(h.I).b - c.Berths(h.I).a), "装不下几个人", () => $"{f} 房 {h.I} {h.K} {h.W:f0}×{h.D:f0} 只能站 {k} 人");
        var B = new List<int>(); int nb = Rooms.Berths(L, h.I, MathF.Sin(an), MathF.Cos(an), 10, null, B); int front = B.Take(3).Count(i => c.S[i].Side >= 0 && c.S[i].Nx * MathF.Sin(an) + c.S[i].Nz * MathF.Cos(an) > 0), wins = h.Rooms.Wins.Count(w => MathF.Sin(an) * (h.C * w.Nx + h.S * w.Nz) + MathF.Cos(an) * (h.C * w.Nz - h.S * w.Nx) > .3f); Check(nb == 0 || wins < 3 || front >= 1, "好位置没朝着敌人", () => $"{f} 房 {h.I}"); Check(B.Distinct().Count() == B.Count, "一个窗口派了两个人", () => f);
    }
    // 屋里互相看见要对称；窗口里能看到窗外、看不到背后
    static void See(string f, LandState L, HouseNow n, Men M, Random r)
    {
        for (int q = 0; q < 6; q++) { for (int i = 0; i < 2; i++) { var m = n.P.Rm[r.Next(n.Nr)]; n.H.World(m.X0 + (m.X1 - m.X0) * (float)r.NextDouble(), m.Z0 + (m.Z1 - m.Z0) * (float)r.NextDouble(), out M.X[i], out M.Z[i]); M.In[i] = (short)n.H.I; M.Rm[i] = (short)m.Id; M.Fl[i] = m.Y; } Check(Rooms.SeeIn(L, M, 0, 1) == Rooms.SeeIn(L, M, 1, 0), "屋里互相看见不对称", () => $"{f} 房 {n.H.I}"); if (M.Rm[0] == M.Rm[1]) Check(Rooms.SeeIn(L, M, 0, 1), "一间屋里看不见", () => f); }
        foreach (var w in n.P.Wins.Take(3)) { n.H.World(w.X, w.Z, out M.X[0], out M.Z[0]); M.Rm[0] = (short)w.R; M.Fl[0] = n.P.Fl[w.F]; float nx = n.H.C * w.Nx + n.H.S * w.Nz, nz = -n.H.S * w.Nx + n.H.C * w.Nz; Check(Rooms.Looks(L, M, 0, M.X[0] + nx * 60, M.Z[0] + nz * 60), "窗口看不到外面", () => $"{f} 房 {n.H.I}"); }
    }
    static void Yards(string f, LandState L)
    {
        foreach (var o in L.D.Forts) { for (int i = 0; i < 90; i++) { Rooms.Ring(o, i, 90, out float x, out float z, out float d); Check(Rooms.InYard(o, x, z, -.5f) && !Rooms.InYard(o, x + MathF.Sin(d) * 2, z + MathF.Cos(d) * 2), "院墙边的人没朝外", () => $"{f} {o.K}"); float X = x + MathF.Sin(d) * .9f, Z = z + MathF.Cos(d) * .9f; Rooms.Fence(L, x, z, ref X, ref Z); Check(Rooms.InYard(o, X, Z), "穿过了院墙", () => $"{f} {o.K} 第 {i} 个"); } float gx = o.X, gz = o.Z1 - .5f; Rooms.Fence(L, gx, o.Z1 + .5f, ref gx, ref gz); Check(gz < o.Z1, "院门过不去", () => f); var n = L.Nav.Route(NavC.Foot, o.X + 60, o.Z, o.X, o.Z); Check(M0.Hyp(n[^1].X - o.X, n[^1].Z - o.Z) < 8 && n.Any(w => w.G?.K == "院门"), "从外头走不进院子", () => $"{f} {o.K} 终点 {n[^1].X:f0},{n[^1].Z:f0}，院子 {o.X:f0},{o.Z:f0}"); }
    }
    // 墙轰开以后多一个口子，强攻的人先走它
    static void Breach()
    {
        var L = new LandState(LandData.Load(Skirmish.Map("m084").Path)); _ = new Nav(L); _ = new Cover(L); int n = 0, used = 0; foreach (var h in L.D.Houses) { if (h.Top != null || !Rooms.Livable(L, h.I) || h.W < 9 || n >= 40) continue; var now = L.Now(h.I); int g0 = now.Gates.Count; var k = L.Hurt(h.I).K[2]; k[k.Length / 2] = 0; L.Version++; Rooms.Refresh(L, now); n++; Check(now.Gates.Count == g0 + 1, "墙洞没变成口子", () => $"房 {h.I}"); h.World(0, -h.D / 2 - 20, out float x, out float z); if (Rooms.Entry(now, x, z, 0, 0, true, out _) is { K: 'h' }) used++; } Console.WriteLine($"  炸开后墙 {n} 座，从洞里强攻的 {used} 座"); Check(used > n / 2, "没人走墙洞", () => $"{used}/{n}");
    }
    static void Sample(string f)
    {
        var L = new LandState(LandData.Load(Skirmish.Map(f).Path)); _ = new Nav(L); var c = new Cover(L); var h = L.D.Houses.Where(h => h.Top == null && Rooms.Livable(L, h.I) && MathF.Max(MathF.Abs(h.X), MathF.Abs(h.Z)) < 500).MaxBy(h => h.Rooms.Fl.Length * 100 + h.Rooms.Rm.Length); if (h == null) return; var B = new List<int>(); Rooms.Berths(L, h.I, 0, -1, 10, null, B); var o = new List<Berth>(); int cap = Rooms.Garrison(L, h.I, 0, -1, 999, null, o); Console.WriteLine($"  {f} {(string.IsNullOrEmpty(h.K) ? "民房" : h.K)} {h.W:f0}×{h.D:f0} 米 {h.Rooms.Fl.Length} 层 {h.Rooms.Rm.Length} 间，窗 {h.Rooms.Wins.Length}，最多装 {cap} 人。敌人在北边，10 个人：{string.Join("，", B.Select(i => $"{c.S[i].Up + 1} 楼{(c.S[i].Side < 0 ? c.S[i].Side == -1 ? "守门" : "预备" : "南东北西"[(int)MathF.Round(MathF.Atan2(c.S[i].Nx, c.S[i].Nz) / 1.5708f) & 3] + "窗")}"))}");
        Rooms.Facing(L, h.I, h.X, h.Z - 120, L.D.Bare(h.X, h.Z - 120) + 1.2f, B); Console.WriteLine($"    北边 120 米有个站着的人，{B.Count} 扇窗打得到他");
    }
}