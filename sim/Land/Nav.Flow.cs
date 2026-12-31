using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 从一片目的地往回铺开的走法：溃兵往家跑、很多人去同一处时用，每人每步只查一格
public sealed class NavFlow
{
    readonly Nav _nav; readonly int[] _to; public readonly float[] D; public readonly int Version; internal NavFlow(Nav nav, int[] to, float[] d, int v) { _nav = nav; _to = to; D = d; Version = v; }  // D：到目的地还有多远（相当于平地几米），走不到是无穷大
    public float Dist(float x, float z) => D[_nav.Idx(x, z)];
    // 往前看 n 格，给出该朝哪儿跑；已经到了或者走不到返回 false
    public bool Ahead(float x, float z, out float tx, out float tz, int n = 3)
    {
        int q = _nav.Idx(x, z), s = q; tx = x; tz = z; if (_to[q] < 0 && !(D[q] < Nav.Inf)) { float b = Nav.Inf; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) { int e = _nav.Idx(x + i * 4, z + j * 4); if (D[e] < b) { b = D[e]; s = e; } } if (!(b < Nav.Inf)) return false; tx = _nav.Cx(s); tz = _nav.Cz(s); return true; } // 挤在墙根的先回到能走的格子
        for (int i = 0; i < n && _to[q] >= 0; i++) q = _to[q]; if (q == s) return false; tx = _nav.Cx(q); tz = _nav.Cz(q); return true;
    }
}

public sealed partial class Nav
{
    // 往自家边缘跑：离 (hx,hz) 近的那段边最好，free 米以内一样好，再远就要多跑；danger 是每格的附加倍数（敌人占着的地方调高，就会绕去别的边）
    public NavFlow Flee(NavC c, float hx, float hz, Func<int, float> danger = null, float free = 400)
    {
        float m = MathF.Max(MathF.Max(MathF.Abs(hx), MathF.Abs(hz)), 1), px = hx / m * (-O - 8), pz = hz / m * (-O - 8); var L = new List<(int q, float v)>(); for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++) { if (i > 2 && j > 2 && i < N - 3 && j < N - 3) { i = N - 4; continue; } int q = j * N + i; if (!(_c[(int)c][q] < Inf)) continue; float d = Rim(Cx(q), Cz(q), px, pz); L.Add((q, d <= free ? 0 : 200 + (d - free))); }
        return Spread(c, L, danger);
    }
    // 沿着方形边框走，两点隔多远（米）
    float Rim(float x0, float z0, float x1, float z1) { float r = -O - 8; float At(float x, float z) => z >= MathF.Abs(x) ? x + r : x >= MathF.Abs(z) ? 3 * r - z : -z >= MathF.Abs(x) ? 5 * r - x : 7 * r + z; float d = MathF.Abs(At(x0, z0) - At(x1, z1)); return MathF.Min(d, 8 * r - d); }
    // 很多人去同一处
    public NavFlow To(NavC c, float x, float z, Func<int, float> danger = null) { Snap(c, ref x, ref z); return Spread(c, [(Idx(x, z), 0)], danger); }
    // 多个目的地，v 是到了以后还要再加的路程
    public NavFlow Spread(NavC c, List<(int q, float v)> seeds, Func<int, float> danger = null)
    {
        var C = _c[(int)c]; var T = Scratch(); T.Lend(danger); var to = new int[NN]; var D = new float[NN]; Array.Fill(to, -1); Array.Fill(D, Inf); foreach (var (q, v) in seeds) if (C[q] < Inf && v < D[q]) { D[q] = v; T.Push(q, v); }
        while (T.Count > 0) { int q = T.Pop(out float f); float g = D[q]; if (f > g + .001f) continue; float cq = C[q] * (danger != null ? Extra(T, null, 0, q) : 1); for (int d = 0; d < 8; d++) { int o = q + Step8[d]; float co = C[o]; if (!(co < Inf) || d > 3 && (!(C[q + Sx[d]] < Inf) || !(C[q + Sz[d]] < Inf))) continue; if (danger != null) co *= Extra(T, null, 0, o); float t = g + (cq + co) * .5f * Len8[d]; if (t < D[o] - .001f) { D[o] = t; to[o] = q; T.Push(o, t); } } }
        T.D = null; return new NavFlow(this, to, D, Version);
    }

    // ---- 战壕网：接口之间沿着壕走，人不用露头 ----
    struct Knot { public int L; public float S, X, Z; public List<(int to, float w)> E; }
    Knot[] _kn = []; int[][] _on = [];
    void Graph()
    {
        var D = L.D; var V = new List<Knot>(); _on = new int[D.Trenches.Length][]; var by = new List<int>[_on.Length]; for (int i = 0; i < by.Length; i++) by[i] = []; foreach (var j in D.Junctions) { int n = V.Count; var p = D.Trenches[j.A].L.Pt(j.Sa); var q = D.Trenches[j.B].L.Pt(j.Sb); V.Add(new Knot { L = j.A, S = j.Sa, X = p.x, Z = p.z, E = [(n + 1, 1)] }); V.Add(new Knot { L = j.B, S = j.Sb, X = q.x, Z = q.z, E = [(n, 1)] }); by[j.A].Add(n); by[j.B].Add(n + 1); }
        _kn = V.ToArray(); for (int l = 0; l < by.Length; l++) { var a = by[l]; a.Sort((p, q) => _kn[p].S != _kn[q].S ? _kn[p].S.CompareTo(_kn[q].S) : p.CompareTo(q)); for (int i = 1; i < a.Count; i++) { float d = _kn[a[i]].S - _kn[a[i - 1]].S; _kn[a[i]].E.Add((a[i - 1], d)); _kn[a[i - 1]].E.Add((a[i], d)); } _on[l] = a.ToArray(); }
    }
    // 离 (x,z) r 米以内的战壕：号、沿壕的位置、离中线多远
    public bool InTrench(float x, float z, float r, out int id, out float s, out float d)
    {
        id = -1; s = 0; d = r; var T = L.D.TrenchId; if (T == null) return false; int i = (int)MathF.Floor((x + L.D.Radius) / 4), j = (int)MathF.Floor((z + L.D.Radius) / 4); if (i < 0 || j < 0 || i >= (L.D.Radius / 2) || j >= (L.D.Radius / 2)) return false; int e = Math.Max(1, (int)MathF.Ceiling(r / 4)), last = -1;
        for (int q = -e; q <= e; q++) for (int p = -e; p <= e; p++) { if (j + q < 0 || i + p < 0 || j + q >= (L.D.Radius / 2) || i + p >= (L.D.Radius / 2)) continue; int t = T[(j + q) * (L.D.Radius / 2) + i + p]; if (t < 0 || t == last) continue; last = t; var o = L.D.Trenches[t].L.At(x, z); if (o.D < d) { d = o.D; id = t; s = o.S; } }
        return id >= 0;
    }
    // 从一处壕到另一处壕，沿壕走的折点（不含起点、含终点）。两头都要在壕边 r 米以内；不通返回 null。len 是沿壕的路程
    public List<Vector2> Trench(float x0, float z0, float x1, float z1, float r, out float len)
    {
        len = 0; if (!InTrench(x0, z0, r, out int la, out float sa, out _) || !InTrench(x1, z1, r, out int lb, out float sb, out _)) return null; var R = new List<Vector2>(); if (la == lb) { Along(R, la, sa, sb); R.Add(new(x1, z1)); len = MathF.Abs(sa - sb); return R; }
        int n = _kn.Length; var D = new float[n]; var F = new int[n]; var done = new bool[n]; Array.Fill(D, Inf); Array.Fill(F, -1); foreach (int k in _on[la]) D[k] = MathF.Abs(_kn[k].S - sa); float bd = Inf; int best = -1;
        while (true) { int k = -1; float m = bd; for (int i = 0; i < n; i++) if (!done[i] && D[i] < m) { m = D[i]; k = i; } if (k < 0) break; done[k] = true; if (_kn[k].L == lb) { float t = m + MathF.Abs(_kn[k].S - sb); if (t < bd) { bd = t; best = k; } } foreach (var (to, w) in _kn[k].E) if (m + w < D[to]) { D[to] = m + w; F[to] = k; } }
        if (best < 0) return null; var C = new List<int>(); for (int k = best; k >= 0; k = F[k]) C.Add(k); C.Reverse(); Along(R, la, sa, _kn[C[0]].S); for (int i = 0; i < C.Count; i++) { R.Add(new(_kn[C[i]].X, _kn[C[i]].Z)); if (i + 1 < C.Count && _kn[C[i]].L == _kn[C[i + 1]].L) Along(R, _kn[C[i]].L, _kn[C[i]].S, _kn[C[i + 1]].S); }
        Along(R, lb, _kn[best].S, sb); R.Add(new(x1, z1)); len = bd; return R;
    }
    void Along(List<Vector2> R, int l, float s0, float s1) { var p = L.D.Trenches[l].L; if (s1 > s0) { for (int i = 0; i < p.N; i++) if (p.S[i] > s0 + .3f && p.S[i] < s1 - .3f) R.Add(new(p.X[i], p.Z[i])); } else for (int i = p.N - 1; i >= 0; i--) if (p.S[i] < s0 - .3f && p.S[i] > s1 + .3f) R.Add(new(p.X[i], p.Z[i])); }
}
