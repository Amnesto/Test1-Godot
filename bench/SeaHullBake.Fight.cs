using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 两层板叠在同一个平面上、颜色又不一样：显卡分不清谁在前，画面上一条条花斑，镜头一动就闪（桨帆船艏楼的栏板和下面那道彩边、飞行甲板上的胎痕）；
    // 甲板上刷的漆是平的，甲板却有弧，中间一块被甲板吞掉（依阿华级艉部的直升机坪）。
    // 照面积从大到小一层层理：小的那片朝外抬，抬到比底下那层最高的地方再高一格。同色连着的角一起动，不裂口子。每一档各理一遍，格子越粗抬得越多
    static class Fight
    {
        const float Deep = .09f; // 平铺在甲板上的漆，最多被埋这么深还算是漆

        // step：这一档位置取整的格子（米）。返回叠着的面积（平方米）
        public static float Run(Soup s, float step, bool fix = true)
        {
            const float clearance = .03f; // 非漆面间距，米
            int nt = s.Tris, nb = s.NB; float same = MathF.Max(.0035f, step * .9f), lift = MathF.Max(.006f, step * 2 + .0036f), most = MathF.Max(.15f, lift * 3.2f); Vector3 V(int t, int k) { int v = s.I[t * 3 + k] * 3; return new(s.P[v], s.P[v + 1], s.P[v + 2]); }
            // 同色、同一个零件、位置连着的点算一个角；薄板两面背对背，各算各的角，不然朝前抬了又被背面拉回去
            int count = 0; var key = new Dictionary<(int, int, int, long), List<(Vector3 n, int id)>>(); var own = new int[s.Verts]; for (int i = 0; i < own.Length; i++) { int b = i * nb; long c = s.B[b] | (long)s.B[b + 1] << 8 | (long)s.B[b + 2] << 16 | (long)s.B[b + ShipPack.Mat] << 24 | (long)s.B[b + ShipPack.Kind] << 32 | (long)s.Num(i, ShipPack.Part) << 40; var k = ((int)MathF.Round(s.P[i * 3] * 2000), (int)MathF.Round(s.P[i * 3 + 1] * 2000), (int)MathF.Round(s.P[i * 3 + 2] * 2000), c); var m = new Vector3(s.N[i * 3], s.N[i * 3 + 1], s.N[i * 3 + 2]); int q = -1; if (!key.TryGetValue(k, out var L)) key[k] = L = []; foreach (var (w, e) in L) if (Vector3.Dot(w, m) > -.5f) { q = e; break; } if (q < 0) L.Add((m, q = count++)); own[i] = q; }
            var n = new Vector3[nt]; var a = new float[nt]; var ok = new bool[nt]; var slab = new Dictionary<int, List<int>>(); for (int t = 0; t < nt; t++)
            {
                int v = s.I[t * 3]; if (s.B[v * nb + ShipPack.Kind] != 0 || (s.B[v * nb + ShipPack.Flags] & ShipPack.Hidden) != 0) continue; var c = Vector3.Cross(V(t, 1) - V(t, 0), V(t, 2) - V(t, 0)); float l = c.Length(); if (l < 1e-6f) continue; ok[t] = true; n[t] = c / l; a[t] = l / 2; float z0 = MathF.Min(V(t, 0).Z, MathF.Min(V(t, 1).Z, V(t, 2).Z)), z1 = MathF.Max(V(t, 0).Z, MathF.Max(V(t, 1).Z, V(t, 2).Z));
                for (int k = (int)MathF.Floor(z0 * 4 - .02f), e = (int)MathF.Floor(z1 * 4 + .02f); k <= e; k++) { if (!slab.TryGetValue(k, out var L)) slab[k] = L = []; L.Add(t); }
            }
            // 一片：共着角、朝向差不到两度的三角
            var up = new int[nt]; for (int t = 0; t < nt; t++) up[t] = t; int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } var at = new Dictionary<int, List<int>>(); for (int t = 0; t < nt; t++) if (ok[t]) for (int k = 0; k < 3; k++) { int q = own[s.I[t * 3 + k]]; if (!at.TryGetValue(q, out var L)) at[q] = L = []; foreach (int u in L) if (Vector3.Dot(n[t], n[u]) > .9994f) up[Root(t)] = Root(u); L.Add(t); }
            // flat：朝上的一片，整件差不多没有侧面（一张纸，或者几厘米厚的薄板），多半是刷在甲板上的漆
            var whole = new int[nt]; for (int t = 0; t < nt; t++) whole[t] = t; int Top(int i) { while (whole[i] != i) i = whole[i] = whole[whole[i]]; return i; } foreach (var L in at.Values) for (int i = 1; i < L.Count; i++) whole[Top(L[i])] = Top(L[0]); var size = new float[nt]; var side = new float[nt]; var all = new float[nt]; for (int t = 0; t < nt; t++) if (ok[t]) { size[Root(t)] += a[t]; int c = Top(t); all[c] += a[t]; if (MathF.Abs(n[t].Y) < .97f) side[c] += a[t]; } var flat = new bool[nt]; for (int t = 0; t < nt; t++) if (ok[t] && n[t].Y > .985f && side[Top(t)] < .08f * all[Top(t)]) flat[Root(t)] = true;
            bool Unlike(int t, int u) { int x = s.I[t * 3] * nb, y = s.I[u * 3] * nb; if (s.B[x + ShipPack.Mat] != s.B[y + ShipPack.Mat] && (s.B[x + ShipPack.Mat] == 4 || s.B[y + ShipPack.Mat] == 4)) return true; double d = 0; for (int k = 0; k < 3; k++) d += Math.Abs(Math.Sqrt(s.B[x + k]) - Math.Sqrt(s.B[y + k])); return d > 1.6; }
            var pair = new Dictionary<(int t, int u), (float top, float low, float over, float under, float level)>(); float bad = 0;
            for (int t = 0; t < nt; t++)
            {
                if (!ok[t] || a[t] < .0004f) continue; int pt = Root(t); bool paint = flat[pt]; float far = paint ? Deep : same;
                // 远档一格已经比板间距大，底板抬高后可能碰到原在搜索范围外的盖板。
                // 只在粗量化时多找一层候选，量成品仍按原距离。
                float below = paint ? .16f : fix && step >= clearance ? 2 * lift : clearance;
                Vector3 A = V(t, 0), U = V(t, 1) - A, W = V(t, 2) - A; int m = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(MathF.Max(U.LengthSquared(), MathF.Max(W.LengthSquared(), (U - W).LengthSquared()))) / .8f), 2, 14); float each = a[t] / (m * m);
                for (int i = 0; i < m; i++) for (int j = 0; j < 2 * (m - i) - 1; j++)
                {
                    float x = (i + ((j & 1) == 0 ? 1 / 3f : 2 / 3f)) / m, y = (j / 2 + ((j & 1) == 0 ? 1 / 3f : 2 / 3f)) / m; var p = A + U * x + W * y; if (!slab.TryGetValue((int)MathF.Floor(p.Z * 4), out var L)) continue; bool hit = false; foreach (int u in L)
                    {
                        if (u == t || Vector3.Dot(n[t], n[u]) < (paint ? .9985f : .9995f)) continue; var q = V(u, 0) - p; float h = Vector3.Dot(q, n[u]); if (h < -below || h > far || !Unlike(t, u)) continue; int pu = Root(u); if (pu == pt) continue; var B = V(u, 1) - p; var C = V(u, 2) - p; if (Vector3.Dot(n[u], Vector3.Cross(q, B)) < 0 || Vector3.Dot(n[u], Vector3.Cross(B, C)) < 0 || Vector3.Dot(n[u], Vector3.Cross(C, q)) < 0) continue;
                        if (MathF.Abs(h) < same) hit = true; if (size[pt] > size[pu] || size[pt] == size[pu] && pt < pu) continue; pair.TryGetValue((pt, pu), out var o); if (o.over + o.under + o.level == 0) { o.top = -1; o.low = 1; } o.top = MathF.Max(o.top, h); if (h > same * .3f) { o.under += each; o.low = MathF.Min(o.low, h); } else if (h < -same) o.over += each; else o.level += each; pair[(pt, pu)] = o;
                    }
                    if (hit) bad += each;
                }
            }
            if (!fix || pair.Count == 0) return bad;
            // 一片压着一片又垫着一片（甲板上连着几道油渍）要多理几遍，直到谁也不用再抬
            var raise = new Dictionary<int, float>(); var sink = new Dictionary<int, float>(); var order = pair.GroupBy(q => q.Key.t).OrderByDescending(g => size[g.Key]).ThenBy(g => g.Key).ToArray(); bool again = true; for (int pass = 0; pass < 6 && again; pass++) { again = false; foreach (var g in order)
            {
                float r = 0, low = 0; foreach (var (k, o) in g) { if (o.under > (o.over + o.level) * 1.5f) { low = MathF.Max(low, lift - o.low); continue; } /* 大半埋在底下的本来就是里层：离面上那层不到一格就再往里沉，免得取整以后和它并到一起 */
                    // 伯克级垂发底板被甲板顶高时，舱盖原来的间隔可能足够，移动后却会和底板量化到同一层。
                    float b = raise.GetValueOrDefault(k.u) + o.top;
                    // 留 0.1 毫米给坐标相减的舍入误差（如舰桥侧窗名义间距正好 3 厘米）。
                    if (b > -lift * .97f && (flat[k.t] || b >= -clearance - .0001f)) r = MathF.Max(r, b + lift);
                }
                sink.Remove(g.Key); r = MathF.Max(r, raise.GetValueOrDefault(g.Key)); if (r > most) continue; if (r > raise.GetValueOrDefault(g.Key) + 1e-5f) { raise[g.Key] = r; again = true; } if (r <= 0) { if (low > 0) sink[g.Key] = low; continue; }
                foreach (var (k, o) in g) if (flat[k.u] && size[k.u] < 60 && o.under > (o.over + o.level) * 1.5f && r + lift - o.low is float b && b < most && b > raise.GetValueOrDefault(k.u) + 1e-5f) { raise[k.u] = b; again = true; }
            } }
            var move = new Dictionary<int, Vector3>(); for (int t = 0; t < nt; t++) if (ok[t] && raise.TryGetValue(Root(t), out float r)) for (int k = 0; k < 3; k++) { int q = own[s.I[t * 3 + k]]; var d = move.GetValueOrDefault(q); float have = Vector3.Dot(d, n[t]); if (have < r - 1e-5f) move[q] = d + n[t] * (r - have); } else if (ok[t] && sink.TryGetValue(Root(t), out r)) for (int k = 0; k < 3; k++) { int q = own[s.I[t * 3 + k]]; if (!move.ContainsKey(q)) move[q] = n[t] * -r; }
            s.P = [.. s.P]; for (int i = 0; i < own.Length; i++) if (move.TryGetValue(own[i], out var d)) { if (d.Length() > most) continue; s.P[i * 3] += d.X; s.P[i * 3 + 1] += d.Y; s.P[i * 3 + 2] += d.Z; }
            return bad;
        }
    }

    // 量一量每条船有多少面积是两层叠着打架的：SeaHullBake fight 包目录 [键…]，四档各量各的
    static int Fights(string[] a)
    {
        var keys = a.Skip(1).ToHashSet(); var L = new List<(float[] a, string s)>(); Parallel.ForEach(Directory.GetFiles(a[0], "*.prc").Where(f => keys.Count == 0 || keys.Contains(Path.GetFileNameWithoutExtension(f))), new ParallelOptions { MaxDegreeOfParallelism = 6 }, f =>
        {
            var q = Layers(ShipPack.Open(f)); lock (L) L.Add((q, Path.GetFileNameWithoutExtension(f)));
        });
        for (int d = 0; d < 4; d++) { Console.WriteLine($"档{d}：{L.Count} 种，叠着的面积合计 {L.Sum(q => q.a[Math.Min(d, q.a.Length - 1)]):0}，中位 {L.Select(q => q.a[Math.Min(d, q.a.Length - 1)]).Order().ElementAt(L.Count / 2):0.00} 平方米，超过 1 平方米 {L.Count(q => q.a[Math.Min(d, q.a.Length - 1)] > 1)} 种；最多的 {string.Join("  ", L.OrderByDescending(q => q.a[Math.Min(d, q.a.Length - 1)]).Take(24).Select(q => $"{q.s} {q.a[Math.Min(d, q.a.Length - 1)]:0.0}"))}"); } return 0;
    }
    // 一个船包四档各有多少平方米是两层叠着的，自检用
    public static float[] Layers(ShipPack p) { var q = p.Mesh("M").Select(m => Fight.Run(Loose(m), .002f, false)).ToArray(); return [.. Enumerable.Range(0, 4).Select(i => q[Math.Min(i, q.Length - 1)])]; }
    // 包里的网格变回没量化的，绕向翻回来
    static Soup Loose(RMesh m) { var s = new Soup { P = new float[m.Verts * 3], N = new float[m.Verts * 3], U = [], B = m.B, I = new int[m.I.Length], NU = 0, NB = m.NB }; for (int i = 0; i < m.Verts; i++) for (int k = 0; k < 3; k++) s.P[i * 3 + k] = At(m, i, k); for (int i = 0; i < m.I.Length; i += 3) { s.I[i] = m.I[i]; s.I[i + 1] = m.I[i + 2]; s.I[i + 2] = m.I[i + 1]; } return s; }
}
