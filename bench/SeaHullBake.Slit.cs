using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 补缝：艉板是几条直边，舷侧到那里却是一条细分过的弧，两边只有几个点对得上，中间裂开一道几分米宽的月牙缝，凑近了从外头看得到船里头。
    // 顺着断边走成一圈，又细又长的圈就是缝，拿三角填平；圈是宽的（舱口、敞口的艇）不动。
    // 两边一个点都对不上的（甲板比舷侧缩进五厘米，风帆舰的艉图和船壳差一掌）许跨两步：船头船尾跨两分米，别处一掌半（炮塔舰和安宅船的甲板边差十四厘米）
    static class Slit
    {
        const int Most = 48; const float Wide = .5f, Thin = .13f, Step = .17f, Leap = .22f, Rim = .24f; // Rim：甲板边和舷侧顶边，两边都是从头通到尾的长边
        public static Soup Run(Soup s, float L, ref int plug)
        {
            var id = new Dictionary<(int, int, int), int>(); var own = new int[s.Verts]; Array.Fill(own, -1); var at = new List<Vector3>(); var first = new List<int>(); var edge = new Dictionary<(int p, int q), (int n, int t, int v)>();
            int Pos(int v) { if (own[v] >= 0) return own[v]; var k = ((int)MathF.Round(s.P[v * 3] * 200), (int)MathF.Round(s.P[v * 3 + 1] * 200), (int)MathF.Round(s.P[v * 3 + 2] * 200)); if (!id.TryGetValue(k, out int q)) { q = at.Count; id[k] = q; first.Add(v); at.Add(new(s.P[v * 3], s.P[v * 3 + 1], s.P[v * 3 + 2])); } return own[v] = q; }
            for (int t = 0; t < s.I.Length; t += 3) { if (s.B[s.I[t] * s.NB + ShipPack.Kind] != 0) continue; for (int k = 0; k < 3; k++) { int a = s.I[t + k], p = Pos(a), q = Pos(s.I[t + (k + 1) % 3]); if (p != q) edge[(p, q)] = edge.TryGetValue((p, q), out var o) ? (o.n + 1, o.t, o.v) : (1, t, a); } }
            var next = new Dictionary<int, List<int>>(); var list = new List<(int p, int q)>(); foreach (var (e, o) in edge) if (o.n == 1 && !edge.ContainsKey((e.q, e.p))) { list.Add(e); if (!next.TryGetValue(e.p, out var l)) next[e.p] = l = []; l.Add(e.q); }
            var cell = new Dictionary<(int, int, int), List<int>>(); (int, int, int) C(Vector3 v) => ((int)MathF.Floor(v.X * 4), (int)MathF.Floor(v.Y * 4), (int)MathF.Floor(v.Z * 4)); foreach (int c in next.Keys) { var k = C(at[c]); if (!cell.TryGetValue(k, out var l)) cell[k] = l = []; l.Add(c); } var by = new Dictionary<int, List<int>>(); // 每个断点跨一步够得着的别的断点，近的在前
            List<int> By(int c) { if (by.TryGetValue(c, out var l)) return l; by[c] = l = []; float r = MathF.Abs(at[c].Z) > .42f * L ? Leap : Step; var (x, y, z) = C(at[c]); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) if (cell.TryGetValue((x + i, y + j, z + k), out var m)) foreach (int d in m) if (d != c && (Vector3.DistanceSquared(at[c], at[d]) < r * r || MathF.Abs(at[c].X) < .03f && MathF.Abs(at[d].X) < .03f && MathF.Abs(at[c].Z) > .4f * L && Vector3.DistanceSquared(at[c], at[d]) < .01f)) l.Add(d); l.Sort((a, b) => { int o = Vector3.DistanceSquared(at[c], at[a]).CompareTo(Vector3.DistanceSquared(at[c], at[b])); return o != 0 ? o : a.CompareTo(b); }); return l; }
            bool Side(int d, int p, int q) { if (!Long(d) || !Long(p)) return false; var e = at[q] - at[p]; float l = e.LengthSquared(), k = Vector3.Dot(at[d] - at[p], e) / l, r = Rim; return k > -.05f && k < 1.05f && l < 4 && Vector3.DistanceSquared(at[d], at[p] + e * k) < r * r; } // 斜边长不要紧，离这条边近就行：两边分段不一样长时，只认短斜边会一格补一格不补，补成锯齿。只认两条从头通到尾的长边，盾牌、栏板这些小件不许借远处的点，会扯出一张张蹼
            bool Real(int a, int b) => next.TryGetValue(a, out var l) && l.Contains(b); int Of(int c, int a, int b) => edge.TryGetValue((c, a), out var e) ? e.v : edge.TryGetValue((b, c), out e) && e.t >= 0 ? s.I[Enumerable.Range(e.t, 3).First(i => own[s.I[i]] == c)] : first[c];
            // 一圈断边像不像缝：平均多宽、窄不窄、和旁边的面顺不顺；不像的宽度给 -1
            float Good(List<int> r, out Vector3 n)
            {
                int hop = 0, soft = 0; for (int i = 0; i < r.Count; i++) if (!Real(r[(i + 1) % r.Count], r[i])) { hop++; soft++; } else if (edge[(r[(i + 1) % r.Count], r[i])].t < 0) soft++; n = default; if (hop > 2) return -1; var o = at[r[0]]; var A = Vector3.Zero; float per = 0; for (int i = 0; i < r.Count; i++) { var a = at[r[i]] - o; var b = at[r[(i + 1) % r.Count]] - o; A += Vector3.Cross(a, b); per += Vector3.Distance(a, b); }
                float area = A.Length() / 2, w = 2 * area / per; if (area < 1e-6f || w < .002f || w > Wide || w > MathF.Max(Thin * per / 2, soft > 0 ? .15f : 0)) return -1; n = Vector3.Normalize(A);
                int anti = 0, both = 0; for (int i = 0; i < r.Count; i++) { if (!edge.TryGetValue((r[(i + 1) % r.Count], r[i]), out var e) || e.t < 0) continue; int t = e.t; var (fx, fy, fz) = Face(s.P, s.I[t], s.I[t + 1], s.I[t + 2]); double l = Math.Sqrt(fx * fx + fy * fy + fz * fz); if (l > 1e-9 && (fx * n.X + fy * n.Y + fz * n.Z) / l < -.35) anti++; both++; } return anti * 5 > both * 3 ? -1 : w; // 和旁边的面多半反着：本来就是一条薄带子，补了等于给它贴背面（那归 Sides 和 Peep 管）
            }
            // 缝的里头一掌半以内就有一块差不多平行、朝外的好板子（舷缘条底下露出来的舷板）：看不穿，补了反倒在好板子外头糊一层花的
            bool Backed(List<int> r, Vector3 n)
            {
                var c = Vector3.Zero; foreach (int i in r) c += at[i]; c /= r.Count; for (int k = -1; k < r.Count; k++) if (!Hit(k < 0 ? c : Vector3.Lerp(c, (at[r[k]] + at[r[(k + 1) % r.Count]]) / 2, .6f), n)) return false; return true;
            }
            var slab = new Dictionary<int, List<int>>(); for (int t = 0; t < s.I.Length; t += 3) { if (s.B[s.I[t] * s.NB + ShipPack.Kind] != 0) continue; float a = s.P[s.I[t] * 3 + 2], b = s.P[s.I[t + 1] * 3 + 2], c = s.P[s.I[t + 2] * 3 + 2]; for (int k = (int)MathF.Floor(MathF.Min(a, MathF.Min(b, c)) * 2 - .5f), e = (int)MathF.Floor(MathF.Max(a, MathF.Max(b, c)) * 2 + .5f); k <= e; k++) { if (!slab.TryGetValue(k, out var l)) slab[k] = l = []; l.Add(t); } } // 按前后每半米一片分好，前后各多放四分之一米
            bool Hit(Vector3 o, Vector3 n)
            {
                float best = .25f; bool good = false; if (!slab.TryGetValue((int)MathF.Floor(o.Z * 2), out var near)) return false; foreach (int t in near)
                {
                    int a = s.I[t] * 3; int b = s.I[t + 1] * 3, c = s.I[t + 2] * 3; var A = new Vector3(s.P[a], s.P[a + 1], s.P[a + 2]) - o; var B = new Vector3(s.P[b], s.P[b + 1], s.P[b + 2]) - o; var C = new Vector3(s.P[c], s.P[c + 1], s.P[c + 2]) - o; float u = -Vector3.Dot(n, Vector3.Cross(B, C)), v = -Vector3.Dot(n, Vector3.Cross(C, A)), w = -Vector3.Dot(n, Vector3.Cross(A, B)); if (!(u >= 0 && v >= 0 && w >= 0 || u <= 0 && v <= 0 && w <= 0)) continue; float sum = u + v + w; if (MathF.Abs(sum) < 1e-9f) continue; float d = -Vector3.Dot(n, (A * u + B * v + C * w) / sum); if (d < -.004f || d >= best) continue; best = d; var f = Vector3.Cross(B - A, C - A); good = Vector3.Dot(f, n) > .6f * f.Length();
                }
                return good;
            }
            // 断边连成的一串有多长：舷侧和甲板的边从头通到尾，炮、瓦、通风筒上的是小圈。零碎的短边只认长串，免得给小零件乱贴
            var root = new int[at.Count]; for (int i = 0; i < root.Length; i++) root[i] = i; int Root(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; } foreach (var (a, b) in list) root[Root(a)] = Root(b); var lo = new Vector3[root.Length]; var hi = new Vector3[root.Length]; Array.Fill(lo, new Vector3(1e9f)); Array.Fill(hi, new Vector3(-1e9f)); foreach (int i in next.Keys) { int r = Root(i); lo[r] = Vector3.Min(lo[r], at[i]); hi[r] = Vector3.Max(hi[r], at[i]); } bool Long(int i) { int r = Root(i); return (hi[r] - lo[r]).Length() > .25f * L; } int[] far = [.. next.Keys.Where(Long)];
            var used = new HashSet<(int, int)>(); var best4 = new List<int>(); var from = new Dictionary<int, int>(); var wave = new Queue<int>(); var ring = new List<int>(); List<float> P = null, N = null, U = null; List<byte> B = null; List<int> I = null; var near = new Dictionary<int, List<int>>(); // 每个断点上已经有的补缝顶点：一条边上挨着的几块共用，边才是顺的，包也小
            for (int step = 0; step < 3; step++) for (int at0 = 0; at0 < list.Count; at0++) // 先补对得上的，再补要跨的，最后许借已经补过的边（救生艇的篷布和两层艉板）
            {
                var (p, q) = list[at0]; float len = Vector3.Distance(at[p], at[q]); bool stem = MathF.Abs(at[p].X) < .03f && MathF.Abs(at[q].X) < .03f && MathF.Abs(at[p].Z) > .4f * L, tiny = len < .15f && !stem; if (used.Contains((p, q)) || len < .04f && !stem || tiny && !Long(p)) continue; ring.Clear(); Vector3 n = default; bool Free(int c, int d, int step) => step == 2 || !used.Contains((c, d));
                if (step > 0) // 对面就有一条差不多平行的断边：直接连成四边形（或者三角形），挑最窄的
                {
                    float bw = 1e9f; best4.Clear(); void Take(params int[] r) { var l = new List<int>(r); if (tiny && !l.TrueForAll(Long)) return; float w = Good(l, out var m); if (w < 0) return; for (int i = 0; i < l.Count; i++) { int a = l[(i + 1) % l.Count], b = l[i]; if (edge.TryGetValue((a, b), out var o)) { if (o.t < 0 && !used.Contains((a, b))) w -= 1; } else if (step < 2 && edge.ContainsKey((b, a))) return; } if (w < bw) { bw = w; best4 = l; } } // 先接着补过的那一片往下补；这条边已经有朝同一面的板了就不许再补：两条对边各挑各的斜线，会一格叠两层、一格空着
                    foreach (int d in By(q)) { if (d == p) continue; if (By(p).Contains(d) || Side(d, p, q)) Take(p, d, q); if (next.TryGetValue(d, out var l)) foreach (int e in l) if (e != q && Free(d, e, step)) { if (e == p) Take(p, d, q); else if (By(p).Contains(e)) Take(p, e, d, q); } }
                    if (Long(p)) foreach (int d in far) if (d != p && d != q && MathF.Abs(at[d].Z - at[p].Z) < 4 && Side(d, p, q)) Take(p, d, q); if (next.TryGetValue(q, out var l2)) foreach (int e in l2) if (e != p && Free(q, e, step) && By(p).Contains(e)) Take(p, e, q); if (best4.Count > 0) { ring.AddRange(best4); Good(ring, out n); }
                }
                if (ring.Count == 0 && tiny) continue; if (ring.Count == 0)
                {
                    var home = at[p]; from.Clear(); wave.Clear(); from[q] = -1; wave.Enqueue(q); int look = 0; bool hit = false; // 从这条边的尾巴出发，沿断边最少走几步回到头上
                    while (wave.Count > 0 && !hit && look++ < 4000) { int c = wave.Dequeue(); if (next.TryGetValue(c, out var l)) foreach (int d in l) { if (!Free(c, d, step) || from.ContainsKey(d) || Vector3.Distance(at[d], home) > 14) continue; from[d] = c; if (d == p) { hit = true; break; } wave.Enqueue(d); } if (hit || step == 0 || c != q && !Real(from[c], c)) continue; foreach (int d in By(c)) { if (from.ContainsKey(d) || d == p && !Real(from[c], c)) continue; from[d] = c; if (d == p) { hit = true; break; } wave.Enqueue(d); } }
                    if (!hit) continue; for (int c = p; c >= 0; c = from[c]) ring.Add(c); if (ring.Count is < 3 or > Most || Good(ring, out n) < 0) continue; // 倒着收的，正好是填的那一面的绕向
                }
                if (Backed(ring, n)) { used.Add((p, q)); continue; }
                int[] src = [.. Enumerable.Range(0, ring.Count).Select(i => Of(ring[i], ring[(i + ring.Count - 1) % ring.Count], ring[(i + 1) % ring.Count]))]; int M(int v) => s.B[v * s.NB + ShipPack.Mat]; int mat = M(src[Enumerable.Range(0, src.Length).OrderBy(i => M(src[i]) == 4 ? 1 : 0).ThenByDescending(i => MathF.Abs(at[ring[i]].X)).ThenBy(i => i).First()]); int[] use = [.. src]; for (int i = 0; i < src.Length; i++) if (M(src[i]) != mat) { int best = -1; float bd = 1e9f; for (int j = 0; j < src.Length; j++) if (M(src[j]) == mat && Vector3.DistanceSquared(at[ring[i]], at[ring[j]]) is var dd && dd < bd) { bd = dd; best = j; } use[i] = src[best]; } // 颜色、材质跟最靠外的那一片（多半是舷侧）走，一条边才是一个颜色；船艉图不往外抹
                if (P == null) { P = [.. s.P]; N = [.. s.N]; U = [.. s.U]; B = [.. s.B]; I = [.. s.I]; } var mine = new int[ring.Count]; for (int i = 0; i < ring.Count; i++) { int v = use[i]; var g = at[ring[i]]; if (!near.TryGetValue(ring[i], out var old)) near[ring[i]] = old = []; int same = old.FindIndex(u => N[u * 3] * n.X + N[u * 3 + 1] * n.Y + N[u * 3 + 2] * n.Z > .9f && Enumerable.Range(0, s.NB).All(k => B[u * s.NB + k] == s.B[v * s.NB + k])); if (same >= 0) { mine[i] = old[same]; continue; } mine[i] = P.Count / 3; old.Add(mine[i]); P.Add(g.X); P.Add(g.Y); P.Add(g.Z); N.Add(n.X); N.Add(n.Y); N.Add(n.Z); for (int k = 0; k < s.NU; k++) U.Add(s.U[v * s.NU + k]); for (int k = 0; k < s.NB; k++) B.Add(s.B[v * s.NB + k]); }
                int i0 = I.Count; plug += Fill(ring, at, mine, I); for (int i = i0; i < I.Count; i += 3) { Vector3 G(int k) => new(P[I[i + k] * 3], P[I[i + k] * 3 + 1], P[I[i + k] * 3 + 2]); var f = Vector3.Normalize(Vector3.Cross(G(1) - G(0), G(2) - G(0))); if (Vector3.Dot(f, n) > .5f) continue; for (int k = 0; k < 3; k++) { int v = I[i + k]; I[i + k] = P.Count / 3; for (int j = 0; j < 3; j++) P.Add(P[v * 3 + j]); N.Add(f.X); N.Add(f.Y); N.Add(f.Z); for (int j = 0; j < s.NU; j++) U.Add(U[v * s.NU + j]); for (int j = 0; j < s.NB; j++) B.Add(B[v * s.NB + j]); } } // 拧着的小三角用自己的法线
                for (int i = 0; i < ring.Count; i++) { int a = ring[(i + 1) % ring.Count], b = ring[i]; if (Real(a, b)) { used.Add((a, b)); continue; } if (edge.TryAdd((b, a), (1, -1, use[i]))) { list.Add((b, a)); if (!next.TryGetValue(b, out var l)) next[b] = l = []; l.Add(a); } } // 跨的那一步成了新的断边，旁边接着补
            }
            return P == null ? s : new Soup { P = [.. P], N = [.. N], U = [.. U], B = [.. B], I = [.. I], NU = s.NU, NB = s.NB };
        }

        // 把一圈点切成总面积最小的一组三角
        static int Fill(List<int> R, List<Vector3> at, int[] o, List<int> I)
        {
            int n = R.Count, made = 0; var c = new float[n, n]; var k = new int[n, n]; Vector3 G(int i) => at[R[i]]; for (int d = 2; d < n; d++) for (int i = 0; i + d < n; i++) { int j = i + d; float b = 1e30f; for (int m = i + 1; m < j; m++) { float e = c[i, m] + c[m, j] + Vector3.Cross(G(m) - G(i), G(j) - G(i)).Length() / 2 + 1e-4f * Vector3.Distance(G(i), G(j)); if (e < b) { b = e; k[i, j] = m; } } c[i, j] = b; }
            var S = new Stack<(int, int)>(); S.Push((0, n - 1)); while (S.Count > 0) { var (i, j) = S.Pop(); if (j - i < 2) continue; int m = k[i, j]; if (Vector3.Cross(G(m) - G(i), G(j) - G(i)).Length() > 2e-6f) { I.Add(o[i]); I.Add(o[m]); I.Add(o[j]); made++; } S.Push((i, m)); S.Push((m, j)); } return made;
        }
    }
}
