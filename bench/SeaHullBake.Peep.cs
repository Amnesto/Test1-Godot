using System;
using System.Collections.Generic;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 从四面八方给模型拍“照片”（只记每个点最前面是哪个三角、哪一面），照片里露出背面的三角就补上背面。
    // 发射线的办法按点抽查，大三角从一条窄缝里露出一角时会漏掉；这里看到什么补什么
    static class Peep
    {
        const int Min = 3; const float Behind = .02f; // 背面往后让两厘米：薄板两面都有的时候算正面在前
        public static Soup Run(Soup s, int views, int wide, ref int back)
        {
            int nt = s.Tris; if (nt == 0) return s; var P = s.P; float[] lo = [1e9f, 1e9f, 1e9f], hi = [-1e9f, -1e9f, -1e9f]; for (int i = 0; i < P.Length; i++) { lo[i % 3] = MathF.Min(lo[i % 3], P[i]); hi[i % 3] = MathF.Max(hi[i % 3], P[i]); }
            var seen = new int[nt]; float[] dep = []; int[] who = []; var D = new List<(float x, float y, float z)> { (1, 0, 0), (0, 1, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0) }; for (int i = 0; i < views; i++) { float y = 1 - 2 * (i + .5f) / views, r = MathF.Sqrt(1 - y * y), a = i * 2.39996f; D.Add((MathF.Cos(a) * r, y, MathF.Sin(a) * r)); }
            var px = new float[s.Verts]; var py = new float[s.Verts]; var pz = new float[s.Verts];
            foreach (var (dx, dy, dz) in D)
            {
                // d 指向眼睛；u、v 是画面的横竖
                float ux = MathF.Abs(dy) < .95f ? dz : 1, uy = 0, uz = MathF.Abs(dy) < .95f ? -dx : 0, l = MathF.Sqrt(ux * ux + uz * uz); ux /= l; uz /= l; float vx = dy * uz - dz * uy, vy = dz * ux - dx * uz, vz = dx * uy - dy * ux; float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f;
                for (int c = 0; c < 8; c++) { float x = (c & 1) == 0 ? lo[0] : hi[0], y = (c & 2) == 0 ? lo[1] : hi[1], z = (c & 4) == 0 ? lo[2] : hi[2], u = x * ux + y * uy + z * uz, v = x * vx + y * vy + z * vz; a0 = MathF.Min(a0, u); a1 = MathF.Max(a1, u); b0 = MathF.Min(b0, v); b1 = MathF.Max(b1, v); }
                float k = (wide - 4) / MathF.Max(a1 - a0, b1 - b0); int W = (int)((a1 - a0) * k) + 4, H = (int)((b1 - b0) * k) + 4; if (dep.Length < W * H) { dep = new float[W * H]; who = new int[W * H]; } Array.Fill(dep, -1e9f, 0, W * H); Array.Clear(who, 0, W * H);
                for (int i = 0; i < px.Length; i++) { float x = P[i * 3], y = P[i * 3 + 1], z = P[i * 3 + 2]; px[i] = (x * ux + y * uy + z * uz - a0) * k + 1.5f; py[i] = (x * vx + y * vy + z * vz - b0) * k + 1.5f; pz[i] = x * dx + y * dy + z * dz; }
                for (int t = 0; t < nt; t++)
                {
                    int i = s.I[t * 3], j = s.I[t * 3 + 1], m = s.I[t * 3 + 2]; float x0 = px[i], y0 = py[i], x1 = px[j] - x0, y1 = py[j] - y0, x2 = px[m] - x0, y2 = py[m] - y0, A = x1 * y2 - x2 * y1; if (MathF.Abs(A) < 1e-6f) continue; bool rear = A < 0; // u×v 正好指向眼睛，正面在画面里是逆时针
                    int ya = Math.Max(0, (int)MathF.Ceiling(MathF.Min(0, MathF.Min(y1, y2)) + y0)), yb = Math.Min(H - 1, (int)(MathF.Max(0, MathF.Max(y1, y2)) + y0)), xa = Math.Max(0, (int)MathF.Ceiling(MathF.Min(0, MathF.Min(x1, x2)) + x0)), xb = Math.Min(W - 1, (int)(MathF.Max(0, MathF.Max(x1, x2)) + x0)); if (ya > yb || xa > xb) continue;
                    float q = 1 / A, z0 = pz[i] - (rear ? Behind : 0), zj = pz[j] - pz[i], zm = pz[m] - pz[i], gx = y2 * q, hx = -y1 * q, zx = gx * zj + hx * zm; int id = t * 2 + (rear ? 3 : 2);
                    for (int y = ya; y <= yb; y++) { float fy = y - y0, g = ((xa - x0) * y2 - x2 * fy) * q, h = (x1 * fy - (xa - x0) * y1) * q, z = z0 + g * zj + h * zm; int o = y * W + xa; for (int x = xa; x <= xb; x++, o++, g += gx, h += hx, z += zx) if (g >= 0 && h >= 0 && g + h <= 1 && z > dep[o]) { dep[o] = z; who[o] = id; } }
                }
                for (int o = W * H - 1; o >= 0; o--) if ((who[o] & 1) != 0) seen[(who[o] >> 1) - 1]++;
            }
            var add = new List<int>(); for (int t = 0; t < nt; t++) if (seen[t] >= Min) add.Add(t); if (add.Count == 0) return s; back += add.Count;
            var map = new Dictionary<int, int>(); var ord = new List<int>(); var I = new List<int>(s.I); int V(int v) { if (!map.TryGetValue(v, out int n)) { map[v] = n = s.Verts + ord.Count; ord.Add(v); } return n; } foreach (int t in add) { I.Add(V(s.I[t * 3])); I.Add(V(s.I[t * 3 + 2])); I.Add(V(s.I[t * 3 + 1])); }
            float[] Ex(float[] p, int k, float q) { if (k == 0) return p; var r = new float[p.Length + ord.Count * k]; Array.Copy(p, r, p.Length); for (int i = 0; i < ord.Count; i++) for (int j = 0; j < k; j++) r[p.Length + i * k + j] = p[ord[i] * k + j] * q; return r; }
            var B = new byte[(s.Verts + ord.Count) * s.NB]; Array.Copy(s.B, B, s.B.Length); for (int i = 0; i < ord.Count; i++) Array.Copy(s.B, ord[i] * s.NB, B, (s.Verts + i) * s.NB, s.NB); return new Soup { P = Ex(P, 3, 1), N = Ex(s.N, 3, -1), U = Ex(s.U, s.NU, 1), B = B, I = [.. I], NU = s.NU, NB = s.NB };
        }
    }
}
