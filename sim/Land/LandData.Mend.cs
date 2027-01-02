using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Era.Io;
using static System.MathF;

namespace Era.Sim;

// 地图文件是从网页版烘出来的：桥和路各算各的，常常错开；房子照着斜坡摆，半边悬空；有的房子压着路。
// 读进来以后在这里统一改正，模拟和画面用的是同一份。只靠地图自己的数据算，每次结果一样。
// 顺序：路对准桥和城门 → 没有路的桥补上小路 → 桥头接地、修引道 → 挪开压路、泡水、叠在一起的房子 → 房基垫平 → 地形码、草木跟着改
public sealed partial class LandData
{
    // 不改正的原样，只给 landtest 和网页版核对用
    public static LandData Raw(string file) => new(Pak.Read(File.ReadAllBytes(file)), Common(Path.GetDirectoryName(Path.GetFullPath(file))));

    float[] _rise;                                                                          // 每个高度点改了多少（原来的网格），没改过是 null
    public Vector3[] Moved = [];                                                            // 每座房子挪了多少（x、高、z）。画面里烘好的房子跟着挪
    // 地面改高了多少：烘好的栅栏、矮墙、木栅要跟着升降
    public float Rise(float x, float z)
    {
        if (_rise == null || !(Abs(x) < 699 && Abs(z) < 699)) return 0; float u = At0(x), v = At0(z); int i = (int)u, j = (int)v; float f = u - i, g = v - j; int k = j * HN + i; float a = _rise[k], b = _rise[k + 1], c = _rise[k + HN], d = _rise[k + HN + 1];
        return f + g < 1 ? a + (b - a) * f + (c - a) * g : d + (c - d) * (1 - f) + (b - d) * (1 - g);
    }
    static float At0(float v) { if (v >= -Half && v < Half) return 57 + (v + Half) / 3; int l = 0, r = HN - 1; while (r - l > 1) { int c = (l + r) >> 1; if (Axis[c] <= v) l = c; else r = c; } return l + (v - Axis[l]) / (Axis[r] - Axis[l]); }

    sealed class Way { public List<Vector2> P; public float W; public string K; public int T; public bool Bent; }
    List<Way> _ways; float[] _keep;                                                         // _keep：引道和门洞的路面占着的高度点，垫房基时不许动

    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    static float[] Arc(List<Vector2> p) { var s = new float[p.Count]; for (int i = 1; i < s.Length; i++) s[i] = s[i - 1] + (p[i] - p[i - 1]).Length(); return s; }
    static (float d, float s, int i) Close(List<Vector2> p, Vector2 q) { float bd = 1e18f, bs = 0, at = 0; int bi = 0; for (int i = 0; i + 1 < p.Count; i++) { var v = p[i + 1] - p[i]; float n = v.LengthSquared(), t = n < 1e-9f ? 0 : Math.Clamp(Vector2.Dot(q - p[i], v) / n, 0, 1), d = (q - p[i] - v * t).LengthSquared(); if (d < bd) { bd = d; bs = at + t * Sqrt(n); bi = i; } at += Sqrt(n); } return (Sqrt(bd), bs, bi); }
    static Vector2 Spot(List<Vector2> p, float s) { for (int i = 1; i < p.Count; i++) { float l = (p[i] - p[i - 1]).Length(); if (s <= l || i == p.Count - 1) return p[i - 1] + (p[i] - p[i - 1]) * (l < 1e-6f ? 0 : Math.Clamp(s / l, 0, 1)); s -= l; } return p[^1]; }
    static Vector2 Dir(List<Vector2> p, float s, float e = 8) { var v = Spot(p, s + e) - Spot(p, MathF.Max(0, s - e)); return v.LengthSquared() < 1e-6f ? Vector2.UnitY : Vector2.Normalize(v); }
    static void Curve(List<Vector2> o, Vector2 a, Vector2 ta, Vector2 b, Vector2 tb) { float l = (b - a).Length(); int n = Math.Max(2, (int)(l / 4)); ta *= l; tb *= l; for (int i = 1; i < n; i++) { float t = i / (float)n, t2 = t * t, t3 = t2 * t; o.Add(a * (2 * t3 - 3 * t2 + 1) + ta * (t3 - 2 * t2 + t) + b * (-2 * t3 + 3 * t2) + tb * (t3 - t2)); } }

    // 让路从 c 沿 n 直穿过去，前后各 L 米是直的，两头用弯道接回原来的走法。room 是弯道最多用多长
    static void Thread(Way w, Vector2 c, Vector2 n, float L, float room = 110)
    {
        var p = w.P; var (off, s0, _) = Close(p, c); var t = Dir(p, s0, 12); if (Vector2.Dot(t, n) < 0) n = -n; float turn = 1 - Abs(Vector2.Dot(t, n)), D = MathF.Min(room, MathF.Max(18, off * 5.5f + turn * 130 + 18)), all = Arc(p)[^1], sa = s0 - L - D, sb = s0 + L + D; var o = new List<Vector2>(); Vector2 a = c - n * L, b = c + n * L;
        if (sa > 2) { float s = 0; for (int i = 0; i < p.Count; i++) { if (i > 0) s += (p[i] - p[i - 1]).Length(); if (s < sa - 2) o.Add(p[i]); } var q = Spot(p, sa); o.Add(q); Curve(o, q, Dir(p, sa), a, n); } else if (Vector2.Dot(p[0] - c, n) < -L - 6) { o.Add(p[0]); Curve(o, p[0], Dir(p, 0), a, n); }
        int m = Math.Max(2, (int)(2 * L / 5)); for (int i = 0; i <= m; i++) o.Add(a + (b - a) * (i / (float)m));
        if (sb < all - 2) { var q = Spot(p, sb); Curve(o, b, n, q, Dir(p, sb)); o.Add(q); float s = 0; for (int i = 0; i < p.Count; i++) { if (i > 0) s += (p[i] - p[i - 1]).Length(); if (s > sb + 2) o.Add(p[i]); } } else if (Vector2.Dot(p[^1] - c, n) > L + 6) { Curve(o, b, n, p[^1], Dir(p, all)); o.Add(p[^1]); }
        w.P = o; w.Bent = true;
    }

    // 点在不在水里（深过脚面）
    bool Dip(float x, float z, float deep = .05f) { int k = Index(x, z); if (k < 0 || Water[k] >= 0) return false; float l = Level(x, z); return !float.IsNaN(l) && Bare(x, z) < l - deep; }
    // 这一格离水多远；地图外面当没有水
    public float Shore(float x, float z) { int k = Index(x, z); return k < 0 ? 99 : Water[k]; }
    static bool Walled(House h) => h.K is "cwall" or "gate";
    static bool Trifle(House h) => h.K is "hog" or "pile" or "termite" or "wagon" or "tomb" or "tentb" or "rock";

    void Mend()
    {
        Moved = new Vector3[Houses.Length]; _ways = Roads.Select(r => new Way { P = Enumerable.Range(0, r.L.N).Select(i => new Vector2(r.L.X[i], r.L.Z[i])).ToList(), W = r.W, K = r.K, T = r.T }).ToList();
        Align(); foreach (var w in _ways) Ease(w); Roads = _ways.Select(w => new Road { L = w.Bent ? new Polyline(w.P.Select(q => q.X).ToArray(), w.P.Select(q => q.Y).ToArray()) : new Polyline(w.P.Select(q => q.X).ToArray(), w.P.Select(q => q.Y).ToArray()), W = w.W, K = w.K, T = w.T }).ToArray();
        Fill(); Part(); var old = (float[])Hgt.Clone(); Terrace(); _keep = new float[HN * HN]; foreach (var g in Houses) if (g.K == "gate") Pave(g.X, g.Z, g.S, g.C, g.D / 2 + 9, 4.2f); foreach (var b in Bridges) Land1(b); Shove(); Grade(old); Recode(); Tops(); Clear(); _ways = null; _keep = null;
    }

    // 拐得太死的弯：把尖角削成两个缓角
    static void Ease(Way w)
    {
        for (int k = 0; k < 3; k++) { var p = w.P; var o = new List<Vector2> { p[0] }; bool any = false; for (int i = 1; i + 1 < p.Count; i++) { var a = p[i] - p[i - 1]; var b = p[i + 1] - p[i]; float la = a.Length(), lb = b.Length(); if (la < .5f || lb < .5f || Vector2.Dot(a, b) > .77f * la * lb) { o.Add(p[i]); continue; } any = true; o.Add(p[i] - a / la * MathF.Min(la * .35f, 9)); o.Add(p[i] + b / lb * MathF.Min(lb * .35f, 9)); } o.Add(p[^1]); w.P = o; if (!any) break; }
        for (int k = 0; k < 6; k++)
        {   // 十来米里掉个头的回头弯：改成一条宽弧
            var p = w.P; float all = Arc(p)[^1], at = -1; for (float s = 0; s + 12 <= all && at < 0; s += 3) { var a = Spot(p, s + 6) - Spot(p, s); var b = Spot(p, s + 12) - Spot(p, s + 6); if (Vector2.Dot(a, b) < .68f * a.Length() * b.Length()) at = s + 6; } if (at < 0) return;
            float s0 = MathF.Max(0, at - 22), s1 = MathF.Min(all, at + 22), l = (s1 - s0) * .9f; Vector2 u = Spot(p, s0), v = Spot(p, s1), tu = Dir(p, s0, 4) * l, tv = Dir(p, s1, 4) * l; var o = new List<Vector2>(); float c = 0; for (int i = 0; i < p.Count; i++) { if (i > 0) c += (p[i] - p[i - 1]).Length(); if (c < s0 - 1) o.Add(p[i]); }
            for (int i = 0; i <= 12; i++) { float t = i / 12f, t2 = t * t, t3 = t2 * t; o.Add(u * (2 * t3 - 3 * t2 + 1) + tu * (t3 - 2 * t2 + t) + v * (-2 * t3 + 3 * t2) + tv * (t3 - t2)); } c = 0; for (int i = 0; i < p.Count; i++) { if (i > 0) c += (p[i] - p[i - 1]).Length(); if (c > s1 + 1) o.Add(p[i]); } w.P = o; w.Bent = true;
        }
    }
    // 大路穿过城墙又没有城门的地方：墙在那儿断开一个口子（柏林墙本来就把街截断，不动）
    void Part()
    {
        foreach (var h in Houses)
        {
            if (h.K != "cwall" || h.Wk != null && h.Wk.StartsWith("bw")) continue; foreach (var r in Roads)
            {
                if (r.L.At(h.X, h.Z).D > h.W / 2 + r.W + 2) continue; float lo = 1e9f, hi = -1e9f; for (float u = -h.W / 2; u <= h.W / 2; u += .5f) for (float v = -h.D / 2; v <= h.D / 2; v += h.D / 2) { h.World(u, v, out float x, out float z); if (r.L.At(x, z).D < r.W + .9f) { lo = MathF.Min(lo, u); hi = MathF.Max(hi, u); } } if (hi < lo) continue;
                float a = lo + h.W / 2, b = h.W / 2 - hi, x0 = a >= b ? -h.W / 2 : hi, x1 = a >= b ? lo : h.W / 2; if (x1 - x0 < 1.2f) x1 = x0 + 1.2f; h.World((x0 + x1) / 2, 0, out float nx, out float nz); foreach (var q in Boxes) if (q.Hs is { Length: 1 } hs && hs[0] == h.I) { q.X = nx; q.Z = nz; q.W = (x1 - x0) / 2; q.R = M0.Hyp(q.W, q.D); } Moved[h.I] += new Vector3(nx - h.X, 0, nz - h.Z); h.X = nx; h.Z = nz; h.W = x1 - x0; h.R = M0.Hyp(h.W, h.D) / 2; h.Cut = true;
            }
        }
    }

    // ---------- 路对准桥和城门 ----------
    void Align()
    {
        if (_ways.Count == 0) return;
        // 岔路口：一条路的头搭在另一条路上，那条路弯过去以后要重新搭上
        var J = new List<(int a, bool end, int b)>(); for (int i = 0; i < _ways.Count; i++) for (int e = 0; e < 2; e++) { var q = e == 0 ? _ways[i].P[0] : _ways[i].P[^1]; if (MathF.Max(Abs(q.X), Abs(q.Y)) > 640) continue; int bj = -1; float bd = 1e9f; for (int j = 0; j < _ways.Count; j++) if (j != i) { float d = Close(_ways[j].P, q).d; if (d < _ways[j].W + 3 && d < bd) { bd = d; bj = j; } } if (bj >= 0) J.Add((i, e == 1, bj)); }
        var used = new bool[Bridges.Length];
        // 每条路每次过河，归最近的那座桥
        for (int i = 0; i < _ways.Count; i++)
        {
            var w = _ways[i]; var hit = new List<int>(); for (int b = 0; b < Bridges.Length; b++)
            {
                var q = Bridges[b]; var c = new Vector2(q.X, q.Z); var n = new Vector2(q.Nx, q.Nz); var (d, s, _) = Close(w.P, c); if (d > 46) continue; float lo = 1e9f, hi = -1e9f, all = Arc(w.P)[^1]; for (float t = MathF.Max(0, s - q.L - 50); t <= MathF.Min(all, s + q.L + 50); t += 3) { float u = Vector2.Dot(Spot(w.P, t) - c, n); lo = MathF.Min(lo, u); hi = MathF.Max(hi, u); }
                if (lo > -q.L * .8f || hi < q.L * .8f) continue; hit.Add(b);                          // 只在一边挨着，没有过河
            }
            if (hit.Count == 0) continue; var near = new List<(int b, float s, float d)>(); foreach (int b in hit) { var (d, s, _) = Close(w.P, new Vector2(Bridges[b].X, Bridges[b].Z)); int k = near.FindIndex(o => Bridges[o.b].River == Bridges[b].River && Abs(o.s - s) < 60); if (k < 0) near.Add((b, s, d)); else if (d < near[k].d) near[k] = (b, s, d); }
            near.Sort((a, b) => a.s.CompareTo(b.s)); for (int k = 0; k < near.Count; k++)
            {
                var q = Bridges[near[k].b]; float gap = 1e9f; for (int m = 0; m < near.Count; m++) if (m != k) gap = MathF.Min(gap, (new Vector2(Bridges[near[m].b].X - q.X, Bridges[near[m].b].Z - q.Z).Length() - Bridges[near[m].b].L - q.L) / 2); used[near[k].b] = true; Thread(w, new(q.X, q.Z), new(q.Nx, q.Nz), q.L + Math.Clamp(gap - 4, 2, 6), Math.Clamp(gap - 6, 6, 110));
            }
        }
        foreach (var g in Houses) if (g.K == "gate") { float room = 90; foreach (var q in Bridges) room = MathF.Min(room, MathF.Max(5, M0.Hyp(q.X - g.X, q.Z - g.Z) - q.L - g.D / 2 - 8)); var c = new Vector2(g.X, g.Z); g.World(0, 1, out float fx, out float fz); var n = new Vector2(fx - g.X, fz - g.Z); foreach (var w in _ways) { var (d, s, _) = Close(w.P, c); if (d < 9 && (d > .6f || Abs(Vector2.Dot(Dir(w.P, s), n)) < .985f) && Abs(Vector2.Dot(Dir(w.P, s, 20), n)) > .6f) Thread(w, c, n, g.D / 2 + 5, room); } }
        // 一头扎进水里、又没有桥的路：退回岸上
        foreach (var w in _ways) for (int e = 0; e < 2; e++) { var p = w.P; float all = Arc(p)[^1], s = 0; bool Dunk(float t) { var q = Spot(p, e == 0 ? t : all - t); return Dip(q.X, q.Y) && !Bridges.Any(b => M0.Hyp(b.X - q.X, b.Z - q.Y) < b.L + 9) && !Fords.Any(f => M0.Hyp(f.X - q.X, f.Z - q.Y) < f.W / 2 + 12) && !Lakes.Any(l => l.Ice); } float s0 = 0; while (s0 < all * .5f) { var q = Spot(p, e == 0 ? s0 : all - s0); if (Index(q.X, q.Y) >= 0) break; s0 += 4; } s = s0 + 1; while (s < all * .6f && Dunk(s)) s += 2; if (s == s0 + 1 || s >= all * .6f) continue; s += 5; var o = new List<Vector2> { Spot(p, e == 0 ? s : all - s) }; var S = Arc(p); for (int i = 0; i < p.Count; i++) if (e == 0 ? S[i] > s + 2 : S[i] < all - s - 2) o.Add(p[i]); if (e == 1) { o.Add(o[0]); o.RemoveAt(0); } w.P = o; }
        for (int b = 0; b < Bridges.Length; b++) if (!used[b]) for (int e = -1; e <= 1; e += 2) Spur(Bridges[b], e);
        foreach (var (a, end, b) in J)
        {
            if (!_ways[b].Bent) continue; var w = _ways[a]; var q = end ? w.P[^1] : w.P[0]; var to = Spot(_ways[b].P, Close(_ways[b].P, q).s); var d = to - q; if (d.Length() < .5f) continue; w.Bent = true; float all = Arc(w.P)[^1], run = MathF.Min(MathF.Max(30, d.Length() * 4), all * .8f), s = 0; var o = new List<Vector2>(w.P); for (int i = 0; i < o.Count; i++) { if (i > 0) s += (w.P[i] - w.P[i - 1]).Length(); float k = Smooth(1 - (end ? all - s : s) / run); o[i] = w.P[i] + d * k; } w.P = o;
        }
    }
    // 没有路通过的桥：从桥头修一条小路，接到同一岸最近的大路上；附近没有路就往外通到远处
    void Spur(Bridge b, int e)
    {
        var n = new Vector2(b.Nx, b.Nz) * e; var c = new Vector2(b.X, b.Z) + n * b.L; var h = c + n * 9; float best = 1e9f; Vector2 to = default, dir = default; bool Free(Vector2 p, Vector2 q) { float l = (q - p).Length(); for (float t = 0; t <= l; t += 3) { var v = p + (q - p) * (t / MathF.Max(l, .01f)); if (Shore(v.X, v.Y) < 1.5f || InDig(v.X, v.Y)) return false; } return true; }
        foreach (var w in _ways) { float all = Arc(w.P)[^1]; for (float s = 4; s < all - 4; s += 8) { var q = Spot(w.P, s); if (MathF.Max(Abs(q.X), Abs(q.Y)) > 600) continue; var v = q - h; float l = v.Length(); if (l < 12 || l > 260) continue; float f = Vector2.Dot(v / l, n); if (f < .1f) continue; float cost = l * (1.6f - .6f * f); if (cost < best && Free(h, q)) { best = cost; to = q; var t = Dir(w.P, s); dir = Vector2.Dot(t, v) < 0 ? -t : t; } } }
        var p = new List<Vector2> { new Vector2(b.X, b.Z), c, c + n * 4, h }; if (best < 1e8f) { Curve(p, h, n, to, Vector2.Normalize(dir + Vector2.Normalize(to - h))); p.Add(to); }
        else { var q = h; float yaw = 0; for (int i = 0; i < 260; i++) { yaw += .012f * Sin(i * .23f + b.X); var v = q + new Vector2(n.X * Cos(yaw) - n.Y * Sin(yaw), n.X * Sin(yaw) + n.Y * Cos(yaw)) * 5; if (Shore(v.X, v.Y) < 2 || InDig(v.X, v.Y) || MathF.Max(Abs(v.X), Abs(v.Y)) > 690) break; q = v; p.Add(q); } }
        if (e < 0) p.Reverse(); int at = _ways.FindIndex(w => w.K == "spur" && (e < 0 ? w.P[0] == new Vector2(b.X, b.Z) : w.P[^1] == new Vector2(b.X, b.Z))); if (at >= 0) { var w = _ways[at]; if (e < 0) { p.RemoveAt(p.Count - 1); p.AddRange(w.P); w.P = p; } else { p.RemoveAt(0); w.P.AddRange(p); } w.K = "dirt"; } else _ways.Add(new Way { P = p, W = MathF.Min(2.2f, b.W / 2 - .4f), K = "spur", Bent = true });
        foreach (var w in _ways) if (e > 0 && w.K == "spur") w.K = "dirt";
    }
    bool InDig(float x, float z) { if (Det == null || Abs(x) > Radius - 2 || Abs(z) > Radius - 2) return false; int i = (int)((x + Radius) * 2), j = (int)((z + Radius) * 2); return Det[j * Detail + i] < -60; }

    // ---------- 房子 ----------
    // 挪开压路、泡水、堵桥、叠在一起的房子。连成一排的一起挪
    void Shove()
    {
        var H = Houses; if (H.Length == 0) return; var gr = new Dictionary<int, List<House>>(); foreach (var h in H) { if (Walled(h)) continue; int k = h.Rw >= 0 ? h.Rw : 100000 + h.I; if (!gr.TryGetValue(k, out var l)) gr[k] = l = []; l.Add(h); }
        var of = new List<House>[H.Length]; foreach (var l in gr.Values) foreach (var h in l) of[h.I] = l; int lim = Radius - 6;
        float RoadIn(House h, float X, float Z) { float deep = -99; foreach (var r in Roads) { if (r.L.At(X, Z).D > h.R + r.W + 4) continue; for (float a = -.5f; a <= .5f; a += .125f) for (float c = -.5f; c <= .5f; c += .125f) { float lx = a * h.W, lz = c * h.D; deep = MathF.Max(deep, r.W - r.L.At(X + h.C * lx + h.S * lz, Z - h.S * lx + h.C * lz).D); } } return deep; }
        bool WetIn(House h, float X, float Z, float edge) { for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { float lx = a * h.W, lz = c * h.D, x = X + h.C * lx + h.S * lz, z = Z - h.S * lx + h.C * lz; if (edge > 0 ? Shore(x, z) < edge : Dip(x, z)) return true; } return false; }
        bool Ramp(House h, float X, float Z) { float hi = -1e9f, lo = 1e9f; for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { float lx = a * h.W, lz = c * h.D, x = X + h.C * lx + h.S * lz, z = Z - h.S * lx + h.C * lz; if (Abs(x) > 690 || Abs(z) > 690) return false; int k = (int)At0(z) * HN + (int)At0(x); if (_keep[k] < .1f) continue; float y = Bare(x, z); hi = MathF.Max(hi, y); lo = MathF.Min(lo, y); } return hi - lo > 1.2f; }
        bool OnBridge(House h, float X, float Z, float pad) { foreach (var b in Bridges) for (float t = -b.L - 10; t <= b.L + 10; t += 1) { float dx = b.X + b.Nx * t - X, dz = b.Z + b.Nz * t - Z; if (Abs(h.C * dx - h.S * dz) < h.W / 2 + b.W / 2 + pad && Abs(h.S * dx + h.C * dz) < h.D / 2 + b.W / 2 + pad) return true; } return false; }
        float Lap(House a, float ax, float az, House b) { float best = 1e9f; for (int q = 0; q < 2; q++) { var h = q == 0 ? a : b; for (int e = 0; e < 2; e++) { float ux = e == 0 ? h.C : h.S, uz = e == 0 ? -h.S : h.C, d = Abs((b.X - ax) * ux + (b.Z - az) * uz); best = MathF.Min(best, (Abs(a.C * ux - a.S * uz) * a.W + Abs(a.S * ux + a.C * uz) * a.D + Abs(b.C * ux - b.S * uz) * b.W + Abs(b.S * ux + b.C * uz) * b.D) * .5f - d); } } return best; }
        int Yard(float x, float z) { foreach (var f in Forts) if (x > f.X0 && x < f.X1 && z > f.Z0 && z < f.Z1) return f.I; return -1; }
        bool Fits(List<House> g, float dx, float dz)
        {
            foreach (var h in g)
            {
                float X = h.X + dx, Z = h.Z + dz; if (MathF.Max(Abs(h.X), Abs(h.Z)) < lim && MathF.Max(Abs(X), Abs(Z)) > lim - h.R) return false; if (WetIn(h, X, Z, 2.5f) || RoadIn(h, X, Z) > -.7f || OnBridge(h, X, Z, 2) || Ramp(h, X, Z)) return false; int y = Yard(h.X, h.Z); foreach (var f in Forts) { if (f.I == y) { if (X - h.R < f.X0 || X + h.R > f.X1 || Z - h.R < f.Z0 || Z + h.R > f.Z1) return false; } else if (X + h.R > f.X0 - 1 && X - h.R < f.X1 + 1 && Z + h.R > f.Z0 - 1 && Z - h.R < f.Z1 + 1) return false; }
                foreach (var o in H) if (!g.Contains(o) && M0.Hyp(o.X - X, o.Z - Z) < o.R + h.R + 2 && Lap(h, X, Z, o) > (Walled(o) ? -2 : -1)) return false; foreach (var l in Lines) if (l.K is "w" or "f" or "p" or "r" or "d" or "h" or "t" or "y") for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { float lx = a * h.W, lz = c * h.D; if (l.L.At(X + h.C * lx + h.S * lz, Z - h.S * lx + h.C * lz).D < MathF.Max(.8f, l.W > 0 ? l.W : .8f)) return false; }
                for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { float lx = a * h.W, lz = c * h.D; if (InDig(X + h.C * lx + h.S * lz, Z - h.S * lx + h.C * lz)) return false; }
            }
            return true;
        }
        bool Move(List<House> g)
        {
            for (float r = 1; r < 90; r += r < 20 ? 1 : 2) { int n = Math.Max(12, (int)(r * 2)); for (int k = 0; k < n; k++) { float a = k * C.TAU / n + .3f, dx = Sin(a) * r, dz = Cos(a) * r; if (!Fits(g, dx, dz)) continue; foreach (var h in g) { Moved[h.I].X += dx; Moved[h.I].Z += dz; h.X += dx; h.Z += dz; } var done = new HashSet<Box>(); foreach (var b in Boxes) if (b.Hs is { Length: > 0 } hs && hs.Any(q => q >= 0 && of[q] == g) && done.Add(b)) { b.X += dx; b.Z += dz; } return true; } }
            return false;
        }
        bool Low(House h) => h.K is null or "h1" or "h2" or "barn" or "hut6"; float Big(List<House> g) => g.Sum(h => h.W * h.D) + (g.All(Low) ? 0 : 1000);
        foreach (var h in H) { if (Walled(h) || Trifle(h) || h.K is "chkp" or "ship") continue; bool bad = WetIn(h, h.X, h.Z, 0) || OnBridge(h, h.X, h.Z, -.5f) || !(h.Ruined && Ww) && RoadIn(h, h.X, h.Z) > .4f || Ramp(h, h.X, h.Z); if (bad) Move(of[h.I]); }
        for (int i = 0; i < H.Length; i++) for (int k = 0; k < H.Length; k++) { var a = H[i]; var b = H[k]; if (i == k || Walled(a) || Trifle(a) || Trifle(b) || !Walled(b) && k < i || a.Rw >= 0 && a.Rw == b.Rw || M0.Hyp(a.X - b.X, a.Z - b.Z) > a.R + b.R || Lap(a, a.X, a.Z, b) < .3f) continue; var g = Walled(b) || Big(of[i]) <= Big(of[k]) ? of[i] : of[k]; if (!Move(g) && !Walled(b)) Move(g == of[i] ? of[k] : of[i]); }
    }

    // ---------- 垫地基、接桥头 ----------
    void Grade(float[] old)
    {
        int i0 = 57, i1 = 457; float X(int i) => Axis[i];
        // 房基：取脚下地面的平均高度；坡上的房子下面垫平，四周用五米接回坡面
        var sum = new float[HN * HN]; var wt = new float[HN * HN]; var top = new float[HN * HN];
        foreach (var h in Houses)
        {
            if (Walled(h)) continue; float ox = h.X - Moved[h.I].X, oz = h.Z - Moved[h.I].Z, g0 = 0, g1 = 0, lo = 1e9f, hi = -1e9f; int n = 0; for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { float lx = a * h.W, lz = c * h.D, dx = h.C * lx + h.S * lz, dz = -h.S * lx + h.C * lz, y = Bare(h.X + dx, h.Z + dz); g0 += Bare(ox + dx, oz + dz); g1 += y; lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); n++; }
            g0 /= n; g1 /= n; float by = h.By + g1 - g0; if (!Trifle(h)) by = Math.Clamp(by, g1 - .15f, g1 + .3f); float dy = by - h.By; if (Abs(dy) > .01f) { Moved[h.I].Y = dy; h.By = by; h.Gd = MathF.Max(0, hi - by); foreach (var b in Boxes) if (b.Hs is { Length: > 0 } hs && hs[0] == h.I) b.Y += dy; }
            if (Trifle(h) || hi - by < .25f && by - lo < .25f) continue; float R = h.R + 7; int a0 = Math.Max(i0, Ix(h.X - R)), a1 = Math.Min(i1, Ix(h.X + R) + 1), b0 = Math.Max(i0, Ix(h.Z - R)), b1 = Math.Min(i1, Ix(h.Z + R) + 1);
            for (int j = b0; j <= b1; j++) for (int i = a0; i <= a1; i++) { h.Local(X(i), X(j), out float lx, out float lz); float d = M0.Hyp(MathF.Max(0, Abs(lx) - h.W / 2), MathF.Max(0, Abs(lz) - h.D / 2)), w = Smooth(1 - (d - 2.2f) / 4.8f); if (w <= 0) continue; float s = Shore(X(i), X(j)); if (s < 4) w *= Smooth((s - .5f) / 3.5f); int k = j * HN + i; w *= 1 - _keep[k]; if (w <= 0) continue; sum[k] += w * w * (by - .05f); wt[k] += w * w; top[k] = MathF.Max(top[k], w); }
        }
        for (int k = 0; k < sum.Length; k++) if (wt[k] > 0) Hgt[k] += (sum[k] / wt[k] - Hgt[k]) * top[k];
        // 坡上挨得近的几座互相迁就过以后，再按新的地面定一次房基
        foreach (var h in Houses) { if (Walled(h) || Trifle(h)) continue; float g = 0, lo = 1e9f, hi = -1e9f; for (float a = -.5f; a <= .5f; a += .25f) for (float c = -.5f; c <= .5f; c += .25f) { h.World(a * h.W, c * h.D, out float x, out float z); float y = Bare(x, z); g += y / 25; lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); } float by = Math.Clamp(h.By, g - .05f, g + .2f); if (by - lo > .8f) by = MathF.Min(by, MathF.Max(lo + .7f, hi - 1)); float dy = by - h.By; if (Abs(dy) < .01f) continue; Moved[h.I].Y += dy; h.By = by; foreach (var b in Boxes) if (b.Hs is { Length: > 0 } hs && hs[0] == h.I) b.Y += dy; }

        bool any = false; var dh = new float[HN * HN]; for (int k = 0; k < dh.Length; k++) { dh[k] = Hgt[k] - old[k]; any |= Abs(dh[k]) > .003f; } if (!any) return; _rise = dh;
        foreach (var b in Bags) b.Y += Rise(b.X, b.Z); foreach (var p in Pills) p.Y += Rise(p.X, p.Z); foreach (var b in Boxes) if (b.Pill < 0 && (b.Hs == null || b.Hs.Length == 0 || b.Hs[0] < 0)) b.Y += Rise(b.X, b.Z); for (int k = 0; k < Hgt.Length; k++) { Lo = MathF.Min(Lo, Hgt[k]); Hi = MathF.Max(Hi, Hgt[k]); }
    }
    static int Ix(float v) => (int)Floor(At0(Math.Clamp(v, -1399, 1399)));
    // 门洞里外的路面：沿路只许缓缓升降
    void Pave(float x, float z, float nx, float nz, float L, float W)
    {
        int n = (int)(L * 2 / 3) + 1; var y = new float[n + 1]; for (int i = 0; i <= n; i++) { float t = -L + 2 * L * i / n; y[i] = Bare(x + nx * t, z + nz * t); } float st = 2 * L / n; for (int k = 0; k < 60; k++) for (int i = 1; i < n; i++) y[i] = (y[i - 1] + y[i + 1]) / 2 * .5f + y[i] * .5f; float R = L + 6; for (int j = Ix(z - R); j <= Ix(z + R) + 1; j++) for (int i = Ix(x - R); i <= Ix(x + R) + 1; i++) { float dx = Axis[i] - x, dz = Axis[j] - z, u = dx * nx + dz * nz, v = Abs(dx * nz - dz * nx), w = Smooth(1 - (v - W) / 4) * Smooth(1 - (Abs(u) - L) / 4); if (w <= 0) continue; float q = Math.Clamp((u + L) / st, 0, n), f = q - (int)q; int a = Math.Min((int)q, n - 1); f = q - a; int k = j * HN + i; Hgt[k] += (y[a] + (y[a + 1] - y[a]) * f - Hgt[k]) * w; _keep[k] = MathF.Max(_keep[k], w); }
    }
    // 桥头：桥面两端落在实地上，引道坡度不超过一成
    void Land1(Bridge b)
    {
        float lx = b.Nz, lz = -b.Nx, lv = Level(b.X, b.Z); for (int e = -1; e <= 1; e += 2)
        {
            float x = b.X + b.Nx * b.L * e, z = b.Z + b.Nz * b.L * e, nx = b.Nx * e, nz = b.Nz * e, g = 0; for (int i = -1; i <= 1; i++) for (int k = 1; k <= 3; k++) g += Bare(x + nx * k * 2 + lx * i * b.W * .4f, z + nz * k * 2 + lz * i * b.W * .4f) / 9; ref float Y = ref e < 0 ? ref b.Y0 : ref b.Y1; float min = float.IsNaN(lv) ? -1e9f : lv + (b.K == "pont" ? .55f : .9f); if (g > Y && g - Y < 2.5f || g < Y - .3f && g > min) Y = MathF.Max(g, min);
            // 引道的纵断面：从桥头往外 44 米，挖高填低，坡度不超过一成四
            const int PN = 45; Span<float> nat = stackalloc float[PN], pro = stackalloc float[PN]; float y = Y - .06f, R = 46; for (int i = 0; i < PN; i++) nat[i] = Math.Clamp(Bare(x + nx * i, z + nz * i), y - MathF.Max(0, i - 2.5f) * .13f, y + MathF.Max(0, i - 2.5f) * .13f); for (int i = 0; i < PN; i++) { float up = -1e9f, dn = 1e9f; for (int k = 0; k < PN; k++) { float q = Abs(i - k) * .14f; up = MathF.Max(up, nat[k] - q); dn = MathF.Min(dn, nat[k] + q); } pro[i] = (up + dn) / 2; } float fix = pro[0] - y; for (int i = 0; i < PN; i++) pro[i] -= fix * MathF.Max(0, 1 - i / 30f);
            float hw = b.W / 2 + 1.6f; for (int j = Ix(z - R); j <= Ix(z + R) + 1; j++) for (int i = Ix(x - R); i <= Ix(x + R) + 1; i++)
            {
                float dx = Axis[i] - x, dz = Axis[j] - z, u = dx * nx + dz * nz, v = Abs(dx * lx + dz * lz); if (u < -3.2f) continue; int k = j * HN + i; float q = Math.Clamp(u, 0, PN - 1.01f); int q0 = (int)q; float to = pro[q0] + (pro[q0 + 1] - pro[q0]) * (q - q0), w = Smooth(1 - (v - hw) / (3 + 2 * Abs(to - Hgt[k]))) * Smooth((44 - u) / 10); if (w > 0) { Hgt[k] += (to - Hgt[k]) * w; _keep[k] = MathF.Max(_keep[k], w); }
            }
        }
        // 桥身底下的地要低于桥面
        float S = b.L + b.W; for (int j = Ix(b.Z - S); j <= Ix(b.Z + S) + 1; j++) for (int i = Ix(b.X - S); i <= Ix(b.X + S) + 1; i++) { float dx = Axis[i] - b.X, dz = Axis[j] - b.Z, u = dx * b.Nx + dz * b.Nz, v = Abs(dx * b.Nz - dz * b.Nx); if (Abs(u) > b.L || v > b.W / 2 + 4) continue; float t = (u / b.L + 1) / 2, q = 2 * t - 1, y = b.Y0 + (b.Y1 - b.Y0) * t + b.Arch * (1 - q * q) - (Abs(u) > b.L - 3.2f ? .05f : .5f); int k = j * HN + i; if (Hgt[k] > y) Hgt[k] = y; }
    }

    // ---------- 地形码和草木 ----------
    void Recode()
    {
        for (int j = 0; j < NN; j++) for (int i = 0; i < NN; i++)
        {
            int k = j * NN + i; byte c = Code[k]; if (c is 3 or 4 or 7 or 8 or 9 or 12 or 15) continue; float x = i * 4 - MapHalf + 2, z = j * 4 - MapHalf + 2; bool on = false; foreach (var w in Roads) if (w.L.At(x, z).D < MathF.Max(2.5f, w.W)) { on = true; break; }
            if (on) { if (c != 6) { Code[k] = 6; Crop[k] = 0; } } else if (c == 6 && !Lines.Any(l => l.K == "t" && l.L.At(x, z).D < 4)) Code[k] = 0;
        }
    }
    void Clear()
    {
        var mv = Houses.Where(h => (!Walled(h) || h.New || Moved[h.I].X != 0) && !Trifle(h)).ToArray(); var cell = new Dictionary<int, List<House>>(); int Key(float x, float z) => (int)Floor(x / 32) * 1000 + (int)Floor(z / 32); foreach (var h in mv) for (float x = h.X - h.R - 2; x < h.X + h.R + 34; x += 32) for (float z = h.Z - h.R - 2; z < h.Z + h.R + 34; z += 32) { int k = Key(x, z); if (!cell.TryGetValue(k, out var l)) cell[k] = l = []; if (!l.Contains(h)) l.Add(h); }
        bool Drop(float x, float z, bool tree)
        {
            foreach (var b in Bridges) { float a = x - b.X, c = z - b.Z; if (Abs(a * b.Nx + c * b.Nz) < b.L + 8 && Abs(a * b.Nz - c * b.Nx) < b.W / 2 + (tree ? 1.6f : .8f)) return true; }
            foreach (var r in Roads) if (r.K != "path" && r.L.At(x, z).D < (tree ? r.W * .8f + .2f : r.W * .7f)) return true;
            if (cell.TryGetValue(Key(x, z), out var l)) foreach (var h in l) { float e = !h.New && Moved[h.I] is { X: 0, Z: 0 } ? tree ? .15f : -.2f : .8f; h.Local(x, z, out float a, out float c); if (Abs(a) < h.W / 2 + e && Abs(c) < h.D / 2 + e) return true; }
            return false;
        }
        Trees = Array.FindAll(Trees, t => !Drop(t.X, t.Z, true)); Bushes = Array.FindAll(Bushes, t => !Drop(t.X, t.Z, false)); var o = new List<float>(Trunk.Length); for (int i = 0; i + 2 < Trunk.Length; i += 3) if (!Drop(Trunk[i], Trunk[i + 1], true)) { o.Add(Trunk[i]); o.Add(Trunk[i + 1]); o.Add(Trunk[i + 2]); } if (o.Count == Trunk.Length) return;
        Trunk = o.ToArray(); Array.Fill(TrunkHead, -1); TrunkNext = new int[Trunk.Length / 3]; for (int i = 0; i < TrunkNext.Length; i++) { int c = Cell(Trunk[i * 3], Trunk[i * 3 + 1]); if (c < 0) { TrunkNext[i] = -1; continue; } TrunkNext[i] = TrunkHead[c]; TrunkHead[c] = i; }
    }
}
