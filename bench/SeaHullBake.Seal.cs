using System;
using System.Collections.Generic;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 封口：不少船的左右两片舷侧到了船艉（有的是船头）没有合拢，从正后方看是一道露馅的缝。找出两舷对称的断边，拿面片把它们连起来；
    // 外头已经有别的东西挡着、或者里头紧挨着就有艉板的不补，免得两层面打架
    static class Seal
    {
        // 桨、桅、桁是空心的管子，桨柄和桨叶那两头敞着口，凑近了看得进去：把一圈断边（不超过 16 条、直径不到 1 米）按扇形封上
        static Soup Ends(Soup s)
        {
            var id = new Dictionary<(int, int, int, int), int>(); var own = new int[s.Verts]; Array.Fill(own, -1); var at = new List<int>(); var edge = new Dictionary<(int, int), int>(); var tri = new Dictionary<(int, int), int>(); int K(int v) => s.B[v * s.NB + ShipPack.Kind] << 16 | s.Num(v, ShipPack.Which);
            int Pos(int v) { if (own[v] >= 0) return own[v]; var k = ((int)MathF.Round(s.P[v * 3] * 2000), (int)MathF.Round(s.P[v * 3 + 1] * 2000), (int)MathF.Round(s.P[v * 3 + 2] * 2000), K(v)); if (!id.TryGetValue(k, out int q)) { q = at.Count; id[k] = q; at.Add(v); } return own[v] = q; }
            for (int t = 0; t < s.I.Length; t += 3) { if (s.B[s.I[t] * s.NB + ShipPack.Kind] is not (ShipPack.Oar or ShipPack.Mast)) continue; for (int k = 0; k < 3; k++) { int p = Pos(s.I[t + k]), q = Pos(s.I[t + (k + 1) % 3]); if (p != q) { edge[(p, q)] = edge.GetValueOrDefault((p, q)) + 1; tri[(p, q)] = t; } } }
            var next = new Dictionary<int, int>(); var many = new HashSet<int>(); foreach (var ((p, q), n) in edge) if (n == 1 && !edge.ContainsKey((q, p))) { if (!next.TryAdd(p, q)) many.Add(p); } if (next.Count == 0) return s; // 断边顺着三角的绕向走
            var P = new List<float>(s.P); var N = new List<float>(s.N); var U = new List<float>(s.U); var B = new List<byte>(s.B); var I = new List<int>(s.I); var done = new HashSet<int>(); var ring = new List<int>(); foreach (int a in next.Keys)
            {
                if (done.Contains(a)) continue; ring.Clear(); int c = a; while (ring.Count <= 16 && next.TryGetValue(c, out int d) && !many.Contains(c) && done.Add(c)) { ring.Add(c); c = d; if (c == a) break; } if (c != a || ring.Count is < 3 or > 16) continue;
                var lo = new System.Numerics.Vector3(1e9f); var hi = -lo; var n = new System.Numerics.Vector3(); System.Numerics.Vector3 G(int q) => new(s.P[at[q] * 3], s.P[at[q] * 3 + 1], s.P[at[q] * 3 + 2]); foreach (int q in ring) { lo = System.Numerics.Vector3.Min(lo, G(q)); hi = System.Numerics.Vector3.Max(hi, G(q)); } if ((hi - lo).Length() > 1) continue; for (int i = 1; i + 1 < ring.Count; i++) n -= System.Numerics.Vector3.Cross(G(ring[i]) - G(ring[0]), G(ring[i + 1]) - G(ring[0])); if (n.Length() < 1e-7f) continue; n = System.Numerics.Vector3.Normalize(n); { int t = tri[(ring[0], ring[1])]; var (fx, fy, fz) = Face(s.P, s.I[t], s.I[t + 1], s.I[t + 2]); if (fx * n.X + fy * n.Y + fz * n.Z < -.8) continue; } /* 本来就是一张薄片，背面归 Sides 管 */
                int o = P.Count / 3; foreach (int q in ring) { int v = at[q]; for (int k = 0; k < 3; k++) P.Add(s.P[v * 3 + k]); N.Add(n.X); N.Add(n.Y); N.Add(n.Z); for (int k = 0; k < s.NU; k++) U.Add(s.U[v * s.NU + k]); for (int k = 0; k < s.NB; k++) B.Add(s.B[v * s.NB + k]); } for (int i = 1; i + 1 < ring.Count; i++) I.AddRange([o, o + i + 1, o + i]);
            }
            return I.Count == s.I.Length ? s : new Soup { P = [.. P], N = [.. N], U = [.. U], B = [.. B], I = [.. I], NU = s.NU, NB = s.NB };
        }

        public static Soup Run(Soup s, float L, ref int plug)
        {
            // 造型里左右两片在中线上各让开一毫米，船头船尾就留一道两毫米的缝：拨回中线上
            for (int i = 0; i < s.Verts; i++) if (MathF.Abs(s.P[i * 3]) < .0015f && s.B[i * s.NB + ShipPack.Kind] == 0) s.P[i * 3] = 0;
            int n0 = s.Tris; s = Ends(s); plug += s.Tris - n0; s = Stern(s, L, ref plug); n0 = s.Tris; return Judge.Run(Slit.Run(s, L, ref plug), n0, 60, 1500, L, ref plug);
        }
        [ThreadStatic] public static bool Twin;
        static Soup Stern(Soup s, float L, ref int plug)
        {
            int nt = s.Tris; var id = new Dictionary<(int, int, int), int>(); var pos = new List<(float x, float y, float z)>(); var pv = new int[s.Verts]; Array.Fill(pv, -1); var edge = new Dictionary<long, (int n, int a, int b, int c)>(); bool Shell(int v) => s.B[v * s.NB + ShipPack.Kind] == 0 && s.Num(v, ShipPack.Part) == 0;
            int Pos(int v) { if (pv[v] >= 0) return pv[v]; var k = ((int)MathF.Round(s.P[v * 3] * 500), (int)MathF.Round(s.P[v * 3 + 1] * 500), (int)MathF.Round(s.P[v * 3 + 2] * 500)); if (!id.TryGetValue(k, out int q)) { q = pos.Count; id[k] = q; pos.Add((s.P[v * 3], s.P[v * 3 + 1], s.P[v * 3 + 2])); } return pv[v] = q; }
            for (int t = 0; t < nt; t++) { if (!Shell(s.I[t * 3])) continue; for (int k = 0; k < 3; k++) { int a = s.I[t * 3 + k], b = s.I[t * 3 + (k + 1) % 3], p = Pos(a), q = Pos(b); if (p == q) continue; long e = (long)Math.Min(p, q) << 32 | (uint)Math.Max(p, q); edge[e] = edge.TryGetValue(e, out var o) ? (o.n + 1, o.a, o.b, o.c) : (1, a, b, s.I[t * 3 + (k + 2) % 3]); } }
            // 船中几处的中线底下，水线以下一块船底都没有：两条船身并排（舫船、双体船），中间是水面。左右两边的断边分属两条船，连起来就成了一堵墙
            bool Floor(float z)
            {
                for (int t = 0; t < nt; t++) { int i = s.I[t * 3] * 3, j = s.I[t * 3 + 1] * 3, k = s.I[t * 3 + 2] * 3; if (!Shell(i / 3) || MathF.Min(s.P[i + 1], MathF.Min(s.P[j + 1], s.P[k + 1])) > 0) continue; float x0 = s.P[i], x1 = s.P[j] - x0, x2 = s.P[k] - x0, z0 = s.P[i + 2], z1 = s.P[j + 2] - z0, z2 = s.P[k + 2] - z0, D = x1 * z2 - x2 * z1; if (MathF.Abs(D) < 1e-9f) continue; float px = .004f - x0, pz = z - z0, g = (px * z2 - x2 * pz) / D, h = (x1 * pz - px * z1) / D; if (g >= 0 && h >= 0 && g + h <= 1) return true; }
                return false;
            }
            if (!Floor(.013f * L) && !Floor(.17f * L) && !Floor(-.17f * L)) { Twin = true; return s; }
            // 从船艏船艉一条断边旁边的一点，垂直于这条边往外走，碰不碰得到船壳
            bool Bare(float x, float y, float z, float ey, float ez, int sg)
            {
                float l = MathF.Sqrt(ey * ey + ez * ez), hy = ez / l, hz = -ey / l; if (hz * sg < 0) { hy = -hy; hz = -hz; }
                for (int t = 0; t < nt; t++)
                {
                    int i = s.I[t * 3], j = s.I[t * 3 + 1], k = s.I[t * 3 + 2]; if (!Shell(i)) continue; float x0 = s.P[i * 3], x1 = s.P[j * 3], x2 = s.P[k * 3]; if (MathF.Min(x0, MathF.Min(x1, x2)) > x || MathF.Max(x0, MathF.Max(x1, x2)) < x) continue;
                    // 沿前进方向和垂直方向两个坐标看：u 是走了多远，w 是偏开多少；三角在 x 和 w 上盖住这一点，再看 u
                    float U(int v) => (s.P[v * 3 + 1] - y) * hy + (s.P[v * 3 + 2] - z) * hz; float W(int v) => (s.P[v * 3 + 1] - y) * hz - (s.P[v * 3 + 2] - z) * hy; float w0 = W(i), w1 = W(j) - w0, w2 = W(k) - w0, a1 = x1 - x0, a2 = x2 - x0, D = a1 * w2 - a2 * w1; if (MathF.Abs(D) < 1e-9f) continue;
                    float px = x - x0, pw = -w0, g = (px * w2 - a2 * pw) / D, h = (a1 * pw - px * w1) / D; if (g < 0 || h < 0 || g + h > 1) continue; float u0 = U(i); if (u0 + g * (U(j) - u0) + h * (U(k) - u0) > .01f) return false;
                }
                return true;
            }
            // 这个高低前后的地方，差不多同样宽窄处有没有外板
            bool Plank(float xm, float y, float z)
            {
                for (int t = 0; t < nt; t++)
                {
                    int i = s.I[t * 3] * 3, j = s.I[t * 3 + 1] * 3, k = s.I[t * 3 + 2] * 3; if (!Shell(i / 3)) continue; float y0 = s.P[i + 1], y1 = s.P[j + 1], y2 = s.P[k + 1]; if (MathF.Min(y0, MathF.Min(y1, y2)) > y || MathF.Max(y0, MathF.Max(y1, y2)) < y) continue;
                    float z0 = s.P[i + 2], z1 = s.P[j + 2] - z0, z2 = s.P[k + 2] - z0; y1 -= y0; y2 -= y0; float D = z1 * y2 - z2 * y1; if (MathF.Abs(D) < 1e-9f) continue; float pz = z - z0, py = y - y0, g = (pz * y2 - z2 * py) / D, h = (z1 * py - pz * y1) / D; if (g < 0 || h < 0 || g + h > 1) continue;
                    float x = s.P[i] + g * (s.P[j] - s.P[i]) + h * (s.P[k] - s.P[i]); if (x > xm * .8f && x < xm * 1.15f) return true;
                }
                return false;
            }
            // 对称的那几个点（两毫米以内的都算：有的船底和船头板在同一处各有一个点，只差一毫米）
            List<int> Across(int v) { var r = new List<int>(); var k = ((int)MathF.Round(-s.P[v * 3] * 500), (int)MathF.Round(s.P[v * 3 + 1] * 500), (int)MathF.Round(s.P[v * 3 + 2] * 500)); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int l = -1; l <= 1; l++) if (id.TryGetValue((k.Item1 + i, k.Item2 + j, k.Item3 + l), out int q)) r.Add(q); return r; }
            var cand = new List<(int a, int b, bool old, bool fresh)>(); foreach (var (e, o) in edge)
            {
                if (o.n != 1) continue; float xa = s.P[o.a * 3], xb = s.P[o.b * 3], ey = s.P[o.b * 3 + 1] - s.P[o.a * 3 + 1], ez = s.P[o.b * 3 + 2] - s.P[o.a * 3 + 2], za = s.P[o.a * 3 + 2]; if (xa < 0 || xb < 0 || xa + xb < .02f || MathF.Abs(za) < .3f * L || MathF.Abs(ey) < .25f * MathF.Sqrt(ey * ey + ez * ez) || MathF.Abs(ey) < 1e-3f) continue;
                float hy = ez, hz = -ey; if (hz * za < 0) { hy = -hy; hz = -hz; } bool old = MathF.Abs(ey) >= .4f * MathF.Sqrt(ey * ey + ez * ez), fresh = hy * (s.P[o.c * 3 + 1] * 2 - s.P[o.a * 3 + 1] - s.P[o.b * 3 + 1]) + hz * (s.P[o.c * 3 + 2] * 2 - za - s.P[o.b * 3 + 2]) <= 0; if (!old && !fresh) continue; // fresh：板在这条边的里头，外头是空的；反过来的是敞口小船翘起来的舷缘
                bool pair = false; var tb = Across(o.b); foreach (int p in Across(o.a)) foreach (int q in tb) if (p != q && edge.TryGetValue((long)Math.Min(p, q) << 32 | (uint)Math.Max(p, q), out var m) && m.n == 1) pair = true; if (!pair) continue; cand.Add((o.a, o.b, old, fresh));
            }
            if (cand.Count == 0) return s; var P = new List<float>(s.P); var N = new List<float>(s.N); var U = new List<float>(s.U); var B = new List<byte>(s.B); var I = new List<int>(s.I); int n0 = plug;
            Span<float> near = stackalloc float[5], face = stackalloc float[5]; Span<bool> shut = stackalloc bool[5]; var go = new bool[cand.Count]; bool Near(int a, int b) => MathF.Abs(s.P[a * 3] - s.P[b * 3]) + MathF.Abs(s.P[a * 3 + 1] - s.P[b * 3 + 1]) + MathF.Abs(s.P[a * 3 + 2] - s.P[b * 3 + 2]) < .005f; for (int c = 0; c < cand.Count; c++)
            {
                var (a, b, old, fresh) = cand[c]; float xa = s.P[a * 3], ya = s.P[a * 3 + 1], za = s.P[a * 3 + 2], xb = s.P[b * 3], yb = s.P[b * 3 + 1], zb = s.P[b * 3 + 2]; int sg = za > 0 ? 1 : -1; near.Fill(1e9f); shut.Clear(); float ym = (ya + yb) / 2, zm = (za + zb) / 2, xm = (xa + xb) / 2;
                for (int t = 0; t < nt; t++)
                {
                    int i = s.I[t * 3] * 3, j = s.I[t * 3 + 1] * 3, k = s.I[t * 3 + 2] * 3; if (s.B[i / 3 * s.NB + ShipPack.Kind] != 0) continue; float y0 = s.P[i + 1], y1 = s.P[j + 1], y2 = s.P[k + 1]; if (MathF.Min(y0, MathF.Min(y1, y2)) > ym || MathF.Max(y0, MathF.Max(y1, y2)) < ym || s.P[i + 2] * sg < 0) continue; float x0 = s.P[i], x1 = s.P[j] - x0, x2 = s.P[k] - x0; y1 -= y0; y2 -= y0; float D = x1 * y2 - x2 * y1; if (MathF.Abs(D) < 1e-9f) continue; float z1 = s.P[j + 2] - s.P[i + 2], z2 = s.P[k + 2] - s.P[i + 2], cx = y1 * z2 - z1 * y2, cy = z1 * x2 - x1 * z2; bool flat = D * sg > 0 && D * D > .25f * (cx * cx + cy * cy + D * D);
                    for (int q = 0; q < 5; q++) { float px = (q - 2) * .4f * xm - x0, py = ym - y0, g = (px * y2 - x2 * py) / D, h = (x1 * py - px * y1) / D; if (g < 0 || h < 0 || g + h > 1) continue; float z = s.P[i + 2] + g * (s.P[j + 2] - s.P[i + 2]) + h * (s.P[k + 2] - s.P[i + 2]), d = (zm - z) * sg; if (d < near[q]) { near[q] = d; face[q] = D * sg; } if (flat && d > -.35f && d < (sg > 0 ? .02f : .35f)) shut[q] = true; }
                }
                int open = 0, bare = 0; for (int q = 0; q < 5; q++) { if (near[q] > .02f && !(near[q] < .35f && face[q] > 0)) open++; if (!shut[q]) bare++; } // d>0 是在里头；面朝外而且离得很近的是艉板
                // 正后方有东西挡着的（圆的艉柱、舵）斜着看还是一道缝；中国船方船头的平板比弯的舷边缩进去一掌，露出一条月牙。这两样：边上没有正对着外头的板，从靠边的地方往外走再也碰不到船壳，紧挨着底下也没有接着往下的外板，才补。搭接的外板条里头那些断边底下就是下一条板，不能补，补了敞口船里就多出一层层隔板
                if (!(old && open >= 2) && !(fresh && bare >= 2 && Bare(xm * .93f, ym, zm, yb - ya, zb - za, sg) && Bare(-xm * .93f, ym, zm, yb - ya, zb - za, sg) && !Plank(xm, ym - .02f, zm + sg * .01f) && !Plank(xm, ym - .05f, zm + sg * .01f))) continue; go[c] = true;
            }
            // 上一段下一段都要补的，中间这段跟着补，不然一整面里空出一格
            for (int c = 0; c < cand.Count; c++) if (!go[c]) { var (a, b, _, _) = cand[c]; bool up = false, down = false; for (int d = 0; d < cand.Count; d++) if (go[d]) { if (Near(cand[d].b, a) || Near(cand[d].a, a)) up = true; if (Near(cand[d].a, b) || Near(cand[d].b, b)) down = true; } if (up && down) go[c] = true; }
            for (int c = 0; c < cand.Count; c++)
            {
                if (!go[c]) continue; var (a, b, _, _) = cand[c]; float ya = s.P[a * 3 + 1], za = s.P[a * 3 + 2], yb = s.P[b * 3 + 1], zb = s.P[b * 3 + 2]; int sg = za > 0 ? 1 : -1;
                float ey = yb - ya, ez = zb - za, l = MathF.Sqrt(ey * ey + ez * ez), ny = ez / l, nz = -ey / l; if (nz * sg < 0) { ny = -ny; nz = -nz; } int o = P.Count / 3; foreach (var (v, m) in new[] { (a, 1), (b, 1), (b, -1), (a, -1) }) { P.Add(s.P[v * 3] * m); P.Add(s.P[v * 3 + 1]); P.Add(s.P[v * 3 + 2]); N.Add(0); N.Add(ny); N.Add(nz); for (int k = 0; k < s.NU; k++) U.Add(s.U[v * s.NU + k]); for (int k = 0; k < s.NB; k++) B.Add(s.B[v * s.NB + k]); }
                var pa = new float[9]; for (int k = 0; k < 9; k++) pa[k] = P[o * 3 + k]; var (_, fy, fz) = Face(pa, 0, 1, 2); if (fy * ny + fz * nz < 0) I.AddRange([o, o + 2, o + 1, o, o + 3, o + 2]); else I.AddRange([o, o + 1, o + 2, o, o + 2, o + 3]); plug += 2;
            }
            return plug == n0 ? s : new Soup { P = [.. P], N = [.. N], U = [.. U], B = [.. B], I = [.. I], NU = s.NU, NB = s.NB };
        }
    }
}
