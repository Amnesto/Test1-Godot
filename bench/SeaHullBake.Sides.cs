using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 网页版的船是双面画的：薄板只有一层，有些面还绕反了。这里从每个三角的两面往外放线，看哪一面真能从外头看见，把网格改成单面画也不漏：
    // 只有背面看得见的翻过来，两面都看得见的（栏板、旗、桨叶、敞口的箱子）补一层背面。会动的炮座只拿自己挡自己，别的东西不拿它挡
    static class Sides
    {
        static readonly float[] Dir = Fan(40);
        static float[] Fan(int n) { var d = new float[n * 3]; for (int i = 0; i < n; i++) { float y = (i + .5f) / n, r = MathF.Sqrt(1 - y * y), a = i * 2.3999632f; d[i * 3] = r * MathF.Cos(a); d[i * 3 + 1] = y; d[i * 3 + 2] = r * MathF.Sin(a); } return d; }

        sealed class Tree
        {
            readonly float[] _v; readonly int[] _id; readonly float[] _b; readonly int[] _n; int _c; readonly int[] _st = new int[128];
            // T 每个三角九个数
            public Tree(float[] T)
            {
                _v = T; int n = T.Length / 9; _id = new int[n]; for (int i = 0; i < n; i++) _id[i] = i; _b = new float[Math.Max(1, n) * 12]; _n = new int[Math.Max(1, n) * 4]; var c = new float[n * 3]; for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) c[i * 3 + k] = (T[i * 9 + k] + T[i * 9 + 3 + k] + T[i * 9 + 6 + k]) / 3; if (n > 0) Build(0, n, c);
            }
            int Build(int a, int b, float[] c)
            {
                int me = _c++; float[] lo = [1e30f, 1e30f, 1e30f], hi = [-1e30f, -1e30f, -1e30f], cl = [1e30f, 1e30f, 1e30f], ch = [-1e30f, -1e30f, -1e30f]; for (int i = a; i < b; i++) { int t = _id[i]; for (int k = 0; k < 9; k++) { lo[k % 3] = MathF.Min(lo[k % 3], _v[t * 9 + k]); hi[k % 3] = MathF.Max(hi[k % 3], _v[t * 9 + k]); } for (int k = 0; k < 3; k++) { cl[k] = MathF.Min(cl[k], c[t * 3 + k]); ch[k] = MathF.Max(ch[k], c[t * 3 + k]); } }
                for (int k = 0; k < 3; k++) { _b[me * 6 + k] = lo[k] - 1e-4f; _b[me * 6 + 3 + k] = hi[k] + 1e-4f; } if (b - a <= 4) { _n[me * 2] = a; _n[me * 2 + 1] = -b; return me; }
                int ax = 0; for (int k = 1; k < 3; k++) if (ch[k] - cl[k] > ch[ax] - cl[ax]) ax = k; float mid = (cl[ax] + ch[ax]) / 2; int m = a; for (int i = a; i < b; i++) if (c[_id[i] * 3 + ax] < mid) { (_id[i], _id[m]) = (_id[m], _id[i]); m++; } if (m == a || m == b) m = (a + b) / 2; int l = Build(a, m, c), r = Build(m, b, c); _n[me * 2] = l; _n[me * 2 + 1] = r; return me;
            }
            // 从 o 沿 d 走到无穷远，碰不碰得到东西；no 是自己
            public bool Hit(float ox, float oy, float oz, float dx, float dy, float dz, int no)
            {
                if (_c == 0) return false; float ix = 1 / (MathF.Abs(dx) < 1e-9f ? 1e-9f : dx), iy = 1 / (MathF.Abs(dy) < 1e-9f ? 1e-9f : dy), iz = 1 / (MathF.Abs(dz) < 1e-9f ? 1e-9f : dz); int sp = 0; _st[sp++] = 0;
                while (sp > 0)
                {
                    int q = _st[--sp], b = q * 6; float x0 = (_b[b] - ox) * ix, x1 = (_b[b + 3] - ox) * ix, y0 = (_b[b + 1] - oy) * iy, y1 = (_b[b + 4] - oy) * iy, z0 = (_b[b + 2] - oz) * iz, z1 = (_b[b + 5] - oz) * iz; float n = MathF.Max(MathF.Max(MathF.Min(x0, x1), MathF.Min(y0, y1)), MathF.Max(MathF.Min(z0, z1), 0)), f = MathF.Min(MathF.Min(MathF.Max(x0, x1), MathF.Max(y0, y1)), MathF.Max(z0, z1)); if (n > f) continue; int l = _n[q * 2], r = _n[q * 2 + 1]; if (r > 0) { _st[sp++] = l; _st[sp++] = r; continue; }
                    for (int i = l; i < -r; i++)
                    {
                        int t = _id[i]; if (t == no) continue; int v = t * 9; float ax = _v[v], ay = _v[v + 1], az = _v[v + 2], ux = _v[v + 3] - ax, uy = _v[v + 4] - ay, uz = _v[v + 5] - az, wx = _v[v + 6] - ax, wy = _v[v + 7] - ay, wz = _v[v + 8] - az, px = dy * wz - dz * wy, py = dz * wx - dx * wz, pz = dx * wy - dy * wx, det = ux * px + uy * py + uz * pz; if (MathF.Abs(det) < 1e-12f) continue; float s = 1 / det, tx = ox - ax, ty = oy - ay, tz = oz - az, u = (tx * px + ty * py + tz * pz) * s; if (u < -1e-5f || u > 1.00001f) continue; float qx = ty * uz - tz * uy, qy = tz * ux - tx * uz, qz = tx * uy - ty * ux, w = (dx * qx + dy * qy + dz * qz) * s; if (w < -1e-5f || u + w > 1.00001f) continue; if ((wx * qx + wy * qy + wz * qz) * s > 0) return true;
                    }
                }
                return false;
            }
        }

        // 每个三角：1 正面看得见，2 背面看得见
        static byte[] See(Soup s, int need)
        {
            int nt = s.Tris; var g = new Dictionary<int, List<int>>(); for (int t = 0; t < nt; t++) { int v = s.I[t * 3], k = s.B[v * s.NB + ShipPack.Kind], q = k is ShipPack.Gun or ShipPack.Radar or ShipPack.Launcher or ShipPack.Screw or ShipPack.Rudder or ShipPack.Oar or (>= 16 and <= 20) or 22 ? k << 16 | s.Num(v, ShipPack.Which) : 0; if (!g.TryGetValue(q, out var L)) g[q] = L = []; L.Add(t); } var o = new byte[nt];
            foreach (var L in g.Values)
            {
                var T = new float[L.Count * 9]; for (int i = 0; i < L.Count; i++) for (int k = 0; k < 3; k++) Array.Copy(s.P, s.I[L[i] * 3 + k] * 3, T, i * 9 + k * 3, 3); var tree = new Tree(T); Span<float> w = [1 / 3f, 1 / 3f, .6f, .2f, .2f, .6f, .2f, .2f];
                for (int i = 0; i < L.Count; i++)
                {
                    int e = i * 9; float ux = T[e + 3] - T[e], uy = T[e + 4] - T[e + 1], uz = T[e + 5] - T[e + 2], vx = T[e + 6] - T[e], vy = T[e + 7] - T[e + 1], vz = T[e + 8] - T[e + 2], nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, l = MathF.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-12f) { o[L[i]] = 1; continue; } nx /= l; ny /= l; nz /= l;
                    // 一组正交的横向，把半球上的方向转过来
                    float tx = MathF.Abs(ny) < .9f ? nz : 0, ty = MathF.Abs(ny) < .9f ? 0 : -nz, tz = MathF.Abs(ny) < .9f ? -nx : ny, tl = MathF.Sqrt(tx * tx + ty * ty + tz * tz); tx /= tl; ty /= tl; tz /= tl; float bx = ny * tz - nz * ty, by = nz * tx - nx * tz, bz = nx * ty - ny * tx;
                    for (int side = 0; side < 2; side++)
                    {
                        float q = side == 0 ? 1 : -1; int free = 0; bool seen = false; for (int c = 0; c < 4 && !seen; c++)
                        {
                            float u = w[c * 2], v = w[c * 2 + 1], ox = T[e] + ux * u + vx * v + nx * q * 4e-4f, oy = T[e + 1] + uy * u + vy * v + ny * q * 4e-4f, oz = T[e + 2] + uz * u + vz * v + nz * q * 4e-4f;
                            for (int k = c; k < Dir.Length / 3 && !seen; k += c == 0 ? 1 : 2) { float a = Dir[k * 3], b = Dir[k * 3 + 1] * q, d = Dir[k * 3 + 2]; if (!tree.Hit(ox, oy, oz, tx * a + nx * b + bx * d, ty * a + ny * b + by * d, tz * a + nz * b + bz * d, i) && ++free >= need) seen = true; }
                            if (c == 0 && free == 0 && l < .02f) break;
                        }
                        if (seen) o[L[i]] |= (byte)(1 << side);
                    }
                }
            }
            return o;
        }

        // 返回补好的网格；back 是补了几个，turn 是翻了几个，dark 是两面都看不见的
        public static Soup Run(Soup s, ref int back, ref int turn, ref int dark, int need = 3)
        {
            var see = See(s, need); int n = s.Verts, extra = 0; var map = new int[n]; Array.Fill(map, -1); var ord = new List<int>(); var I = new List<int>(s.I.Length); var far = new List<int>(); int Neg(int v) { if (map[v] < 0) { map[v] = n + extra++; ord.Add(v); } return map[v]; }
            for (int t = 0; t < see.Length; t++)
            {
                int a = s.I[t * 3], b = s.I[t * 3 + 1], c = s.I[t * 3 + 2]; if (see[t] == 0) dark++; if (see[t] != 2) { I.Add(a); I.Add(b); I.Add(c); } if (see[t] >= 2) { var to = see[t] == 2 ? I : far; to.Add(Neg(a)); to.Add(Neg(c)); to.Add(Neg(b)); if (see[t] == 2) turn++; else back++; }
            }
            I.AddRange(far); // 补的背面排在后头：一样的东西前半截还是一样的，压得小
            if (extra == 0) return s; float[] Ex(float[] p, int k, float q) { if (k == 0) return p; var r = new float[(n + extra) * k]; Array.Copy(p, r, n * k); for (int i = 0; i < extra; i++) for (int j = 0; j < k; j++) r[(n + i) * k + j] = p[ord[i] * k + j] * q; return r; }
            var B = new byte[(n + extra) * s.NB]; Array.Copy(s.B, B, n * s.NB); for (int i = 0; i < extra; i++) Array.Copy(s.B, ord[i] * s.NB, B, (n + i) * s.NB, s.NB); return new Soup { P = Ex(s.P, 3, 1), N = Ex(s.N, 3, -1), U = Ex(s.U, s.NU, 1), B = B, I = [.. I], NU = s.NU, NB = s.NB }.Pick(_ => true);
        }
    }
}
