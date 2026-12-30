using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public enum HitWhat : byte { None, Ground, Water, Box, Trunk, Rock }
public struct LandHit { public HitWhat What; public float T; public Vector3 P, N; public int Id; public float Depth; } // T 是线段上的比例；Id 是盒子或树干号；Depth 是沿弹道穿过去要走多长（米）

// 一场仗里的战场：地图数据加上会变的部分。查询可以多线程同时调用；改动只在世界阶段串行做。
// 这个文件是基础查询。房屋破坏、弹坑、铁丝网剪断写在 LandState.Ruin.cs（partial）
public sealed partial class LandState
{
    public readonly LandData D; public int Version;                                              // 地形、盒子变了就加一
    public short[] Det; public byte[] Code; public byte[] Wire; bool[] _dm;                      // _dm：这一格（4 米）有没有细节高度，没有就不用查
    public readonly List<Box> Boxes = []; int[] _bs, _bi, _bn; const int BN = 88; const float BO = -704;  // 16 米格子里的盒子
    public readonly List<Crater> Craters = [];

    public LandState(LandData d)
    {
        D = d; Code = (byte[])d.Code.Clone(); Craters.AddRange(d.Craters); Boxes.AddRange(d.Boxes); if (d.Det != null) { Det = (short[])d.Det.Clone(); Wire = (byte[])d.Wire.Clone(); _dm = new bool[LandData.NN * LandData.NN]; Remask(0, 0, LandData.DN - 1, LandData.DN - 1); }
        InitHurt(); Bin();
    }
    // 细节高度改过以后更新掩码（半米格坐标范围）
    public void Remask(int i0, int j0, int i1, int j1)
    {
        for (int j = Math.Max(0, j0); j <= Math.Min(LandData.DN - 1, j1); j++) for (int i = Math.Max(0, i0); i <= Math.Min(LandData.DN - 1, i1); i++) if (Det[j * LandData.DN + i] != 0) { float x = i * .5f - 600, z = j * .5f - 600; for (int q = 0; q < 4; q++) { int c = LandData.Cell(x + (q & 1) * .5f - .25f, z + (q >> 1) * .5f - .25f); if (c >= 0) _dm[c] = true; } }
    }
    // 没有细节高度的地图第一次被炸出弹坑时才分配
    public void NeedDet() { if (Det != null) return; Det = new short[LandData.DN * LandData.DN]; _dm = new bool[LandData.NN * LandData.NN]; }

    // ---- 高度 ----
    public float Bare(float x, float z) => D.Bare(x, z);                                         // 不含壕沟、桥
    public float Dt(float x, float z)                                                            // 壕沟、弹坑、胸墙：比地面高（正）低（负）多少
    {
        if (_dm == null) return 0; int c = LandData.Cell(x, z); if (c < 0 || !_dm[c]) return 0; float u = (x + 600) * 2, v = (z + 600) * 2; if (u < 0 || v < 0) return 0; int i = (int)u, j = (int)v; if (i >= LandData.DN - 1 || j >= LandData.DN - 1) return 0;
        float f = u - i, g = v - j; int k = j * LandData.DN + i; var X = Det; return ((X[k] * (1 - f) + X[k + 1] * f) * (1 - g) + (X[k + LandData.DN] * (1 - f) + X[k + LandData.DN + 1] * f) * g) / 100;
    }
    public float Deep(float x, float z) => MathF.Max(0, -Dt(x, z));
    public byte At(float x, float z) { int c = LandData.Cell(x, z); return c < 0 ? (byte)0 : Code[c]; }
    public float CropAt(float x, float z) { int c = LandData.Cell(x, z); return c < 0 ? 0 : Crop[c] / 100f; }
    public float ChurnAt(float x, float z) { if (D.Churn == null) return 0; int c = LandData.Cell(x, z); return c < 0 ? 0 : D.Churn[c]; }
    // 人站的地方有多高：桥面、翻矮墙、战壕都算
    public float Y(float x, float z)
    {
        float dt = Dt(x, z); int c = At(x, z);
        if (c == 7) { float y = D.Deck(x, z); if (!float.IsNaN(y)) return y + dt; }
        else if (c == 9 && D.Low.Length > 0) { float m = 9; foreach (var l in D.Low) m = MathF.Min(m, l.L.At(x, z).D); if (m < .6f) return D.Bare(x, z) + .95f * (1 - Ss(.18f, .6f, m)) + dt; }
        return D.Bare(x, z) + dt;
    }
    static float Ss(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    // 过不去的水
    public bool Wet(float x, float z) { int k = LandData.Cell(x, z); if (k < 0) return false; int c = Code[k]; return c == 4 || c == 7 && float.IsNaN(D.Deck(x, z)) && D.Water[k] < -.5f; }

    // ---- 盒子 ----
    public void Bin()
    {
        // 两遍计数，不分配链表：房子塌得多的时候一刻要重建好几次。拆掉的盒子不进格子
        _bs ??= new int[BN * BN + 1]; _bn ??= new int[BN * BN]; Array.Clear(_bs); int s = 0; for (int i = 0; i < Boxes.Count; i++) Put(i, false);
        for (int i = 0; i < BN * BN; i++) { int n = _bs[i]; _bs[i] = _bn[i] = s; s += n; } _bs[^1] = s; if (_bi == null || _bi.Length < s) _bi = new int[s + s / 4 + 16];
        for (int i = 0; i < Boxes.Count; i++) Put(i, true); Version++;
        void Put(int i, bool w) { var b = Boxes[i]; if (b.Gone) return; float q = b.R + 2.5f; int x0 = Math.Max(0, Bc(b.X - q)), x1 = Math.Min(BN - 1, Bc(b.X + q)), z1 = Math.Min(BN - 1, Bc(b.Z + q)); for (int z = Math.Max(0, Bc(b.Z - q)); z <= z1; z++) for (int x = x0; x <= x1; x++) if (w) _bi[_bn[z * BN + x]++] = i; else _bs[z * BN + x]++; }
    }
    static int Bc(float v) => (int)MathF.Floor((v - BO) / 16);
    public ReadOnlySpan<int> BoxesAt(float x, float z) { int i = Bc(x), j = Bc(z); if (i < 0 || j < 0 || i >= BN || j >= BN) return default; int k = j * BN + i; return _bi.AsSpan(_bs[k], _bs[k + 1] - _bs[k]); }
    // 站在哪个盒子里，没有返回 −1
    public int InBox(float x, float z, float e = 0, bool thin = false) { foreach (int i in BoxesAt(x, z)) { var b = Boxes[i]; if ((thin || !b.Thin) && b.Lo <= 0 && b.Has(x, z, e)) return i; } return -1; }

    // ---- 视线：眼睛和目标都用离地高度（不含壕沟）。规则同网页版战壕地图，所有地图通用 ----
    public bool Los(float x0, float z0, float e0, float x1, float z1, float e1) => LosY(x0, z0, D.Bare(x0, z0) + e0, x1, z1, D.Bare(x1, z1) + e1);
    public bool LosY(float x0, float z0, float a, float x1, float z1, float b)
    {
        float d = MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)); int n = Math.Max(2, Math.Min(60, (int)(d / 8))); float st = d / n, w = 0, o = 0; int last = -1;
        for (int i = 1; i < n; i++)
        {
            float t = (float)i / n, x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t, y = a + (b - a) * t, h = D.Bare(x, z); if (h > y) return false; int k = LandData.Cell(x, z), c = k < 0 ? 0 : Code[k];
            if (c == 1 && y < h + 9) { float q = D.Churn == null ? 0 : D.Churn[k]; if ((w += st * (1 - q * .9f)) > 38) return false; } else if (c == 14 && y < h + 5) { if ((o += st) > 130) return false; }
            int bx = Bc(x), bz = Bc(z), g = bz * BN + bx; if (g == last || bx < 0 || bz < 0 || bx >= BN || bz >= BN) continue; last = g;
            for (int p = _bs[g]; p < _bs[g + 1]; p++) { var q = Boxes[_bi[p]]; if (!q.Thin && y < q.Y + q.H && !(q.Lo > 0 && y < q.Y + q.Lo) && q.Slab(x0, z0, x1, z1) && !q.Has(x0, z0, .9f) && !q.Has(x1, z1, .9f)) return false; }
        }
        return true;
    }

    // ---- 弹道：线段 a→b 先碰到什么。skipBox 是出发点所在的盒子；树干用真实圆柱；树冠另算 ----
    public bool Ray(Vector3 a, Vector3 b, out LandHit h, int skipBox = -1, bool trunks = true)
    {
        h = default; float best = 1; bool hit = false; var v = b - a; float len = v.Length(); if (len < 1e-6f) return false;
        // 地面：0.5 到 2 米一步，再二分
        float hor = MathF.Sqrt(v.X * v.X + v.Z * v.Z); if (MathF.Min(a.Y, b.Y) < D.Hi + 1.2f) { int n = Math.Clamp((int)(hor / 1.5f) + 1, 1, 200); float pt = 0; for (int i = 1; i <= n; i++) { float t = (float)i / n; var p = a + v * t; if (p.Y > D.Hi + 1.2f) { pt = t; continue; } if (p.Y < Y(p.X, p.Z)) { float lo = pt, hi = t; for (int q = 0; q < 9; q++) { float m = (lo + hi) * .5f; var r = a + v * m; if (r.Y < Y(r.X, r.Z)) hi = m; else lo = m; } best = hi; hit = true; var g = a + v * hi; h = new LandHit { What = HitWhat.Ground, T = hi, P = g, N = Normal(g.X, g.Z), Id = -1 }; break; } pt = t; } }
        // 水面
        if (b.Y < a.Y) { float y = D.Level(b.X, b.Z); if (!float.IsNaN(y) && b.Y < y && a.Y > y) { float t = (a.Y - y) / (a.Y - b.Y); if (t < best) { var p = a + v * t; int k = LandData.Cell(p.X, p.Z); if (k >= 0 && D.Water[k] < 0 && float.IsNaN(D.Deck(p.X, p.Z))) { best = t; hit = true; h = new LandHit { What = HitWhat.Water, T = t, P = p, N = Vector3.UnitY, Id = -1 }; } } } }
        // 盒子和树干：沿水平方向走 4 米格
        int m4 = Math.Max(1, (int)MathF.Ceiling(hor / 4)); int lastB = -1, lastT = -1; Span<int> seen = stackalloc int[24]; int ns = 0;
        for (int i = 0; i <= m4; i++)
        {
            float t = (float)i / m4; if (t > best + 4 / MathF.Max(hor, 4)) break; float x = a.X + v.X * t, z = a.Z + v.Z * t; int bx = Bc(x), bz = Bc(z), g = bz * BN + bx;
            if (g != lastB && bx >= 0 && bz >= 0 && bx < BN && bz < BN)
            {
                lastB = g; for (int p = _bs[g]; p < _bs[g + 1]; p++)
                {
                    int id = _bi[p]; if (id == skipBox) continue; bool dup = false; for (int q = 0; q < ns; q++) if (seen[q] == id) { dup = true; break; } if (dup) continue; if (ns < 24) seen[ns++] = id;
                    if (RayBox(Boxes[id], a, v, out float t0, out float t1, out var nrm) && t0 < best && t0 >= 0) { best = t0; hit = true; h = new LandHit { What = HitWhat.Box, T = t0, P = a + v * t0, N = nrm, Id = id, Depth = (t1 - t0) * len }; }
                }
            }
            if (!trunks) continue; int c0 = LandData.Cell(x, z); if (c0 == lastT || c0 < 0) continue; lastT = c0;
            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { int c = c0 + dz * LandData.NN + dx; if (c < 0 || c >= D.TrunkHead.Length) continue; for (int k = D.TrunkHead[c]; k >= 0; k = D.TrunkNext[k]) { if (Down(k)) continue; float px = D.Trunk[k * 3], pz = D.Trunk[k * 3 + 1], r = D.Trunk[k * 3 + 2]; if (RayDisc(a, v, px, pz, r, out float q) && q < best) { var P = a + v * q; float gy = D.Bare(px, pz); if (P.Y > gy + r * 40 || P.Y < gy - .5f) continue; best = q; hit = true; var nn = Vector3.Normalize(new Vector3(P.X - px, 0, P.Z - pz)); h = new LandHit { What = HitWhat.Trunk, T = q, P = P, N = nn, Id = k, Depth = 2 * r * .8f }; } } }
        }
        return hit;
    }
    static bool RayDisc(Vector3 a, Vector3 v, float x, float z, float r, out float t) { float ox = a.X - x, oz = a.Z - z, A = v.X * v.X + v.Z * v.Z, B = ox * v.X + oz * v.Z, C = ox * ox + oz * oz - r * r, D = B * B - A * C; t = 0; if (A < 1e-9f || D < 0 || C < 0) return false; t = (-B - MathF.Sqrt(D)) / A; return t >= 0 && t <= 1; }
    // 斜放的盒子（含高度）。门洞 Lo：洞口以下放过去
    public static bool RayBox(Box q, Vector3 a, Vector3 v, out float t0, out float t1, out Vector3 n)
    {
        float ax = a.X - q.X, az = a.Z - q.Z, ux = q.C * ax - q.S * az, uz = q.S * ax + q.C * az, vx = q.C * v.X - q.S * v.Z, vz = q.S * v.X + q.C * v.Z; t0 = 0; t1 = 1; int f = -1; n = default; float y0 = q.Y + q.Lo, y1 = q.Y + q.H; if (q.Lo <= 0) y0 = q.Y - 3;
        if (!Ax(ux, vx, -q.W, q.W, 0, ref t0, ref t1, ref f) || !Ax(uz, vz, -q.D, q.D, 1, ref t0, ref t1, ref f) || !Ax(a.Y, v.Y, y0, y1, 2, ref t0, ref t1, ref f) || f < 0) return false;
        if (f == 2) n = v.Y < 0 ? Vector3.UnitY : -Vector3.UnitY; else { float lx = f == 0 ? -MathF.Sign(vx) : 0, lz = f == 1 ? -MathF.Sign(vz) : 0; n = new Vector3(q.C * lx + q.S * lz, 0, -q.S * lx + q.C * lz); }
        return true;
    }
    static bool Ax(float o, float v, float lo, float hi, int id, ref float t0, ref float t1, ref int f) { if (MathF.Abs(v) < 1e-9f) return o >= lo && o <= hi; float m = (lo - o) / v, n = (hi - o) / v; if (m > n) (m, n) = (n, m); if (m > t0) { t0 = m; f = id; } if (n < t1) t1 = n; return t0 <= t1; }
    public Vector3 Normal(float x, float z) { const float e = .4f; return Vector3.Normalize(new Vector3(Y(x - e, z) - Y(x + e, z), 2 * e, Y(x, z - e) - Y(x, z + e))); }
}
