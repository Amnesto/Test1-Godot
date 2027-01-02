using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;

namespace Era.Sim;

// 路线上的一个折点。W：从上一个折点走到这里，最窄处有多宽（米，99 就是开阔地）；G：正在过哪个窄处；End：1 这是窄处的入口 2 是出口
public readonly record struct NavWay(float X, float Z, float W, NavPass G, byte End);

// 寻路：带权 A*，然后拉直，再把过桥、过门的那一段对准中线。每个线程一份草稿纸，不分配大块内存
public sealed partial class Nav
{
    readonly object[] _lk = new object[K]; readonly bool[] _labOk = new bool[K], _clrOk = new bool[K]; readonly int[][] _lab = new int[K][], _size = new int[K][]; readonly int[] _main = new int[K]; readonly float[][] _clr = new float[K][];
    // 每种走法最便宜的路，估价用：略高于真值，大路多的图上最多绕远 3%，换来少搜一半格子
    static readonly float[] Hk = [.97f, .97f, .97f, .85f, 1, .92f, .97f, .97f, .75f, .85f];
    int[] Step8, Sz; static readonly float[] Len8 = [4, 4, 4, 4, 5.656854f, 5.656854f, 5.656854f, 5.656854f];
    static readonly int[] Sx = [-1, 1, 0, 0, -1, 1, -1, 1];

    struct Node { public float G; public int From; public uint St; }
    sealed class Desk(int count)
    {
        public readonly Node[] A = new Node[count]; public uint Stamp; public readonly int[] Head = new int[BN]; public int[] Next = new int[8192], Q = new int[8192]; public float[] F = new float[8192]; public int Free, Cur, Count;
        public readonly float[] Dg = new float[count]; public readonly uint[] DgSt = new uint[count]; public readonly List<int> Cells = new(512); public readonly List<Vector2> P = new(64); public Func<int, float> D;
        // 草稿纸一个线程一份：danger 里头再去寻路会把正在算的这一趟写花
        public void Lend(Func<int, float> d) { if (D != null) { D = null; throw new InvalidOperationException("寻路：danger 里不能再寻路，上一次的 danger 也不能抛异常"); } D = d; Open(); }
        public void Open() { if (Stamp > uint.MaxValue - 4) { Array.Clear(A); Array.Clear(DgSt); Stamp = 0; } Stamp += 2; Array.Fill(Head, -1); Free = Count = 0; Cur = int.MaxValue; }
        // 桶队列：每桶 1 米费用，环形
        public void Push(int q, float f) { if (Free == Q.Length) { int n = Free * 2; Array.Resize(ref Next, n); Array.Resize(ref Q, n); Array.Resize(ref F, n); } int b = (int)f; if (b < Cur) Cur = b; else if (b >= Cur + BN && Cur != int.MaxValue) b = Cur + BN - 1; int e = Free++; Q[e] = q; F[e] = f; Next[e] = Head[b & (BN - 1)]; Head[b & (BN - 1)] = e; Count++; }
        public int Pop(out float f) { while (Head[Cur & (BN - 1)] < 0) Cur++; int e = Head[Cur & (BN - 1)]; Head[Cur & (BN - 1)] = Next[e]; Count--; f = F[e]; return Q[e]; }
    }
    const int BN = 4096; [ThreadStatic] static Desk _desk;
    Desk Scratch() => _desk != null && _desk.A.Length >= NN ? _desk : _desk = new Desk(NN);

    // ---- 对外 ----
    partial void PathX(NavC c, float x0, float z0, float x1, float z1, Func<int, float> danger, ref List<Vector2> r)
    {
        var w = Route(c, x0, z0, x1, z1, 0, danger, false); r = new List<Vector2>(w.Count); foreach (var p in w) r.Add(new(p.X, p.Z));
    }
    // 编队走的路。hw 是半宽（米）：比它窄的地方多算一点路程，能走宽处就走宽处；每一段带着宽度，太窄就先收成纵队。
    // widths=false 时不算宽度（快一点）
    public List<NavWay> Route(NavC c, float x0, float z0, float x1, float z1, float hw = 0, Func<int, float> danger = null, bool widths = true)
    {
        int k = (int)c; var C = _c[k]; var R = new List<NavWay>(8); float gx = Math.Clamp(x1, O + 6, -O - 6), gz = Math.Clamp(z1, O + 6, -O - 6), ax = x0, az = z0, bx = gx, bz = gz; if (!Snap2(k, ref ax, ref az) || !Snap2(k, ref bx, ref bz)) { R.Add(new(x1, z1, 99, null, 0)); return R; }
        // 起点终点不连着：去终点那边最近的能到的地方；自己困在小块地里就先翻出来
        var lab = Labels(k); int la = lab[Idx(ax, az)], lb = lab[Idx(bx, bz)]; if (la != lb) { if (_size[k][la] < 60 && _size[k][lb] > _size[k][la]) Nearest(k, lb, ref ax, ref az); else Nearest(k, la, ref bx, ref bz); }
        float[] clr = hw > 0 || widths ? Clear(k) : null; if (hw <= 0) hw = 0; var T = Scratch(); T.Lend(danger); int s = Idx(ax, az), e = Idx(bx, bz); float d = M0.Hyp(bx - ax, bz - az); var P = T.P; P.Clear();
        if (s == e || d < 6) P.Add(new(bx, bz));
        else
        {
            float dir = Seg(C, clr, hw, T, ax, az, bx, bz); if (dir < d * 1.12f) P.Add(new(bx, bz));
            else { Search(C, clr, hw, T, k, s, e); Pull(C, clr, hw, T, ax, az, bx, bz, dir); }
        }
        // 出发点离得远（在屋里、墙根）：先走到能走的地方
        var from = new Vector2(x0, z0); if (M0.Hyp(ax - x0, az - z0) > 1.5f && (Wall(x0, z0, P[0].X, P[0].Y) || Wet(x0, z0, P[0].X, P[0].Y))) { R.Add(new(ax, az, 99, null, 0)); from = new(ax, az); }
        if (R.Count == 0) { var f = from; if (Lane(k, ref f.X, ref f.Y) && Vector2.Distance(f, from) > 1.2f) { R.Add(new(f.X, f.Y, 99, null, 0)); from = f; } } NavPass via = null; for (int i = 0; i < P.Count; i++) { var p = P[i]; var g = i < P.Count - 1 ? Within(k, p.X, p.Y) : null; Lane(k, ref p.X, ref p.Y); Through(k, R, from, p, via, g); if (g == null) R.Add(new(p.X, p.Y, 99, null, 0)); from = p; via = g; } // 折点正好在桥上、门洞里的不写出来，换成入口和出口
        Mend(k, R, x0, z0, clr, hw, T); Fold(k, R);
        // 去掉离得太近的折点，桥头门口 8 米以内的也去掉，免得进出的时候横着扭一下；最后一点尽量落在点的地方
        for (int i = R.Count - 2; i >= 0; i--) if (R[i].G == null && ((i > 0 ? M0.Hyp(R[i].X - R[i - 1].X, R[i].Z - R[i - 1].Z) < (R[i - 1].End == 2 ? 8 : 3) : M0.Hyp(R[i].X - x0, R[i].Z - z0) < 1) || R[i + 1].End == 1 && M0.Hyp(R[i + 1].X - R[i].X, R[i + 1].Z - R[i].Z) < 8) && C[Idx(R[i].X, R[i].Z)] < Inf && !Blocked(k, i > 0 ? R[i - 1].X : x0, i > 0 ? R[i - 1].Z : z0, R[i + 1].X, R[i + 1].Z)) R.RemoveAt(i);
        var z = R[^1]; if (la == lb && z.G == null && (gx != z.X || gz != z.Z)) { if (k <= (int)NavC.Skirm && M0.Hyp(gx - z.X, gz - z.Z) < 12 && Stand(gx, gz) && !Wall(z.X, z.Z, gx, gz)) R[^1] = new(gx, gz, 99, null, 0); }
        Shore(k, R, x0, z0);
        if (widths) { float px = x0, pz = z0; for (int i = 0; i < R.Count; i++) { var w = R[i]; R[i] = w with { W = MathF.Min(w.G != null && w.End == 2 ? w.G.Gap : 99, Width(clr, px, pz, w.X, w.Z, w.End == 2 ? 99 : 0)) }; px = w.X; pz = w.Z; } }
        T.D = null; return R;
    }
    // 从 a 直着走到 b 过不过得去
    public bool Straight(NavC c, float x0, float z0, float x1, float z1) => Seg(_c[(int)c], null, 0, null, x0, z0, x1, z1) < Inf;
    // 直着走要多少路程（相当于平地几米），过不去是 Inf
    public float Line(NavC c, float x0, float z0, float x1, float z1) => Seg(_c[(int)c], null, 0, null, x0, z0, x1, z1);
    // 两处走不走得通
    public bool Reach(NavC c, float x0, float z0, float x1, float z1) { int k = (int)c; if (!Snap2(k, ref x0, ref z0) || !Snap2(k, ref x1, ref z1)) return false; var L = Labels(k); return L[Idx(x0, z0)] == L[Idx(x1, z1)]; }
    // 是不是在连成一片的那块大地上：摆阵用，四面被围死的院子不算
    public bool Open(NavC c, float x, float z) { int k = (int)c; return Labels(k)[Idx(x, z)] == _main[k]; }
    // 这种走法能到的地方占全图几成
    public float Share(NavC c) { int k = (int)c; Labels(k); return (float)_size[k][_main[k]] / NN; }
    // 这一点左右能摆开多宽（米），99 封顶
    public float Width(NavC c, float x, float z) => Wide(Clear((int)c)[Idx(x, z)]);
    // 路线上最窄的一段
    public static float Narrowest(List<NavWay> w) { float m = 99; foreach (var p in w) m = MathF.Min(m, p.W); return m; }
    // 路线总长（米），从 (x,z) 出发
    public static float Length(List<NavWay> w, float x, float z) { float s = 0; foreach (var p in w) { s += M0.Hyp(p.X - x, p.Z - z); x = p.X; z = p.Z; } return s; }
    // 绕开这些火力点：给 danger 用。r 米以内、看得见的每一处加 add 倍路程，16 米一块，边走边算
    public Func<int, float> Avoid(IReadOnlyList<Vector2> guns, float r = 330, float add = .55f)
    {
        if (guns.Count == 0) return null; int cells = (N + 3) / 4; var m = new float[cells * cells]; return q => { int b = q / N / 4 * cells + q % N / 4; float v = m[b]; if (v == 0) { v = 1; float x = O + (b % cells) * 16 + 8, z = O + (b / cells) * 16 + 8; foreach (var g in guns) if (M0.Hyp(g.X - x, g.Y - z) < r && L.Los(g.X, g.Y, 1.2f, x, z, .8f)) v += add; m[b] = v; } return v; };
    }

    // ---- 搜索 ----
    // 关了的格子不再打开：估价略高于真值，反复打开在路多的图上要多花三倍时间，找到的路几乎一样
    void Search(float[] C, float[] clr, float hw, Desk T, int k, int s, int e)
    {
        ref var A = ref MemoryMarshal.GetArrayDataReference(T.A); ref float c0 = ref MemoryMarshal.GetArrayDataReference(C); uint op = T.Stamp, cl = op + 1; int ex = e % N, ez = e / N; float hk = Hk[k] * 4; bool more = hw > 0 || T.D != null;
        float H(int q, int ex, int ez, float hk) { int u = Math.Abs(q % N - ex), v = Math.Abs(q / N - ez); return (u > v ? u + .41421356f * v : v + .41421356f * u) * hk; }
        ref var n0 = ref Unsafe.Add(ref A, s); n0.G = 0; n0.From = -1; n0.St = op; T.Push(s, H(s, ex, ez, hk));
        while (T.Count > 0)
        {
            int q = T.Pop(out _); ref var n = ref Unsafe.Add(ref A, q); if (n.St == cl) continue; if (q == e) return; n.St = cl; float g = n.G, cq = Unsafe.Add(ref c0, q); if (more) cq *= Extra(T, clr, hw, q);
            for (int d = 0; d < 8; d++)
            {
                int o = q + Step8[d]; float co = Unsafe.Add(ref c0, o); if (!(co < Inf)) continue; if (d > 3 && (!(Unsafe.Add(ref c0, q + Sx[d]) < Inf) || !(Unsafe.Add(ref c0, q + Sz[d]) < Inf))) continue; if (more) co *= Extra(T, clr, hw, o);
                float t = g + (cq + co) * .5f * Len8[d]; ref var m = ref Unsafe.Add(ref A, o); if (m.St == cl || m.St == op && m.G <= t + .01f) continue; m.G = t; m.From = q; m.St = op; T.Push(o, t + H(o, ex, ez, hk));
            }
        }
        throw new InvalidOperationException("寻路：连着的两格却走不到");
    }
    static float Extra(Desk T, float[] clr, float hw, int q) { float m = 1; if (hw > 0 && clr[q] < hw + 2) m += .8f * (1 - clr[q] / (hw + 2)); if (T?.D != null) { if (T.DgSt[q] != T.Stamp) { T.DgSt[q] = T.Stamp; float v = T.D(q); T.Dg[q] = v > 1 ? v : 1; } m *= T.Dg[q]; } return m; }

    // 直着走的花费：逐格算走了多长，碰到过不去的格子返回 Inf
    float Seg(float[] C, float[] clr, float hw, Desk T, float x0, float z0, float x1, float z1)
    {
        float dx = x1 - x0, dz = z1 - z0, len = MathF.Sqrt(dx * dx + dz * dz); int i = Lim((x0 - O) / 4), j = Lim((z0 - O) / 4), i1 = Lim((x1 - O) / 4), j1 = Lim((z1 - O) / 4), n = Math.Abs(i1 - i) + Math.Abs(j1 - j), q = j * N + i; bool more = hw > 0 || T?.D != null; if (len < 1e-4f) return 0;
        int si = dx > 0 ? 1 : -1, sj = dz > 0 ? 1 : -1; float tx = MathF.Abs(dx) < 1e-6f ? Inf : ((O + 4 * (i + (dx > 0 ? 1 : 0))) - x0) / dx, tz = MathF.Abs(dz) < 1e-6f ? Inf : ((O + 4 * (j + (dz > 0 ? 1 : 0))) - z0) / dz, ux = MathF.Abs(dx) < 1e-6f ? Inf : 4 / MathF.Abs(dx), uz = MathF.Abs(dz) < 1e-6f ? Inf : 4 / MathF.Abs(dz), t = 0, s = 0;
        for (; ; n--) { float c = C[q]; if (!(c < Inf)) return Inf; if (more) c *= Extra(T, clr, hw, q); float e = n <= 0 ? 1 : MathF.Min(1, MathF.Min(tx, tz)); s += c * MathF.Max(0, e - t); t = MathF.Max(t, e); if (n <= 0) return s * len; if (tx < tz) { q += si; tx += ux; } else { q += sj * N; tz += uz; } }
    }
    // 拉直：直着走花的力气差不多就直着走
    void Pull(float[] C, float[] clr, float hw, Desk T, float ax, float az, float bx, float bz, float dir)
    {
        var Q = T.Cells; Q.Clear(); int e = Idx(bx, bz); for (int q = e; q >= 0; q = T.A[q].From) Q.Add(q); Q.Reverse(); int n = Q.Count; var P = T.P; if (dir <= T.A[e].G * 1.03f + 2) { P.Add(new(bx, bz)); return; }
        float X(int i) => i == 0 ? ax : i == n - 1 ? bx : Cx(Q[i]); float Z(int i) => i == 0 ? az : i == n - 1 ? bz : Cz(Q[i]); int a = 0;
        while (a < n - 1) { int b = a + 1; float g = T.A[Q[a]].G; for (int s = Math.Min(n - 1, a + 48); s > a + 1; s -= s - a > 20 ? 3 : 1) if (Seg(C, clr, hw, T, X(a), Z(a), X(s), Z(s)) <= (T.A[Q[s]].G - g) * 1.03f + .6f) { b = s; break; } P.Add(new(X(b), Z(b))); a = b; }
    }
    static float Reach(string k) => k switch { "桥" => 4.5f, "坝" => 2.5f, _ => 3.5f };
    // (x,z) 在哪个窄处卡人的那一段里
    NavPass Within(int k, float x, float z) { foreach (var p in Passes) { if (!Fits(p, k) || p.K == "渡口" || p.K == "坝" && k <= (int)NavC.Skirm) continue; float u = p.Along(x, z); if (u > p.Lo && u < p.Hi && MathF.Abs(p.Side(x, z)) <= p.W / 2 + Reach(p.K)) return p; } return null; }
    // 折点落在桥边、门框里：挪到能走的那一条里
    bool Lane(int k, ref float x, ref float z)
    {
        bool m = false; foreach (var p in Passes) { if (!Fits(p, k) || p.K == "渡口" || p.K == "坝" && k <= (int)NavC.Skirm) continue; float u = p.Along(x, z), h; if (u <= p.Lo || u >= p.Hi) continue; float v = p.Side(x, z); if (MathF.Abs(v) > p.W / 2 + Reach(p.K) || MathF.Abs(v) <= (h = MathF.Max(0, p.W / 2 - .7f))) continue; float d = Math.Clamp(v, -h, h) - v; x += p.Nz * d; z -= p.Nx * d; m = true; } return m;
    }
    static bool On(NavPass p, float u, float v, float w) => u > p.Lo && u < p.Hi && MathF.Abs(v) <= w;
    // 过桥、过门、过渡口：对准中线，加上入口和出口两个点。起点或终点就在桥上的，只加一个。ga、gb：a、b 是落在这个窄处里的折点，一定要加
    void Through(int k, List<NavWay> R, Vector2 a, Vector2 b, NavPass ga, NavPass gb)
    {
        Span<int> id = stackalloc int[16]; Span<float> at = stackalloc float[16], sd = stackalloc float[16]; int n = 0;
        foreach (var p in Passes)
        {
            if (!Fits(p, k) || p.K == "坝" && k <= (int)NavC.Skirm) continue; float ua = p.Along(a.X, a.Y), ub = p.Along(b.X, b.Y); if (ua == ub || MathF.Min(ua, ub) >= p.Hi || MathF.Max(ua, ub) <= p.Lo) continue; float va = p.Side(a.X, a.Y), vb = p.Side(b.X, b.Y), wd = p.W / 2 + (p.K == "渡口" ? 1 : Reach(p.K)); bool ia = On(p, ua, va, wd), ib = On(p, ub, vb, wd); if (ia && ib || !ia && !ib && (ua > p.Lo && ua < p.Hi || ub > p.Lo && ub < p.Hi)) continue;       // 站在桥头旁边的岸上不算在桥上；从旁边蹚过去的也不拉回桥上
            float v = ia ? va : ib ? vb : va + (vb - va) * ua / (ua - ub); if (!ia && !ib && p.K == "桥") { float v0 = va + (vb - va) * Math.Clamp((ua - p.Lo) / (ua - ub), 0, 1), v1 = va + (vb - va) * Math.Clamp((ua - p.Hi) / (ua - ub), 0, 1); v = v0 * v1 <= 0 ? 0 : MathF.Abs(v0) < MathF.Abs(v1) ? v0 : v1; } if (MathF.Abs(v) > wd || n == 16 || p.K == "渡口" && (ia || ib)) continue;
            if ((ia || ib) && p != ga && p != gb && p.Jam == null) { float e = (ia ? ub : ua) > 0 ? p.Hi : p.Lo, o = va + (vb - va) * Math.Clamp((ua - e) / (ua - ub), 0, 1); if (MathF.Abs(o) < p.W / 2 - .6f) continue; }          // 斜着走也没出桥面
            float t = Math.Clamp(ua / (ua - ub), 0, 1); int i = n++; while (i > 0 && at[i - 1] > t) { at[i] = at[i - 1]; id[i] = id[i - 1]; sd[i] = sd[i - 1]; i--; } at[i] = t; id[i] = p.Id; sd[i] = v;
        }
        for (int i = 0; i < n; i++)
        {
            var p = Passes[id[i]]; float ua = p.Along(a.X, a.Y), ub = p.Along(b.X, b.Y), wd = p.W / 2 + (p.K == "渡口" ? 1 : Reach(p.K)); bool ia = On(p, ua, p.Side(a.X, a.Y), wd), ib = On(p, ub, p.Side(b.X, b.Y), wd); float s = (ib ? -ua : ub) > 0 ? 1 : -1, c0 = s > 0 ? -p.Lo : p.Hi, c1 = s > 0 ? p.Hi : -p.Lo, m = MathF.Max(0, p.W / 2 - 10), o = p.Jam != null ? p.Mid : p.K == "渡口" || p.W > 24 ? Math.Clamp(sd[i], -m, m) : 0, X = p.X + p.Nz * o, Z = p.Z - p.Nx * o;
            float ul = R.Count > 0 ? p.Along(R[^1].X, R[^1].Z) : ua; if (i > 0 && ul * s > ua * s) { ua = ul; ia = ua > p.Lo && ua < p.Hi; } if (!ia) { float len = p.L; while (len > c0 + .5f && !Good(k, X - p.Nx * s * len, Z - p.Nz * s * len)) len -= .5f; if (ua * s < -len + 1) R.Add(new(X - p.Nx * s * len, Z - p.Nz * s * len, 99, p, 1)); else if (MathF.Abs(p.Side(a.X, a.Y) - o) > p.W / 2 - .6f) { float u = s * MathF.Min(ua * s, -c0); R.Add(new(X + p.Nx * u, Z + p.Nz * u, 99, p, 1)); } else if (R.Count > 0 && R[^1].G == null && MathF.Abs(R[^1].X - a.X) + MathF.Abs(R[^1].Z - a.Y) < .5f) R[^1] = R[^1] with { G = p, End = 1 }; } // 已经站在门口的不往回走；半路上的折点正好在门口，它就是入口
            if (!ib) { float len = p.L; while (len > c1 + .5f && !Good(k, X + p.Nx * s * len, Z + p.Nz * s * len)) len -= .5f; if (ub * s > len - 1 || MathF.Abs(p.Side(b.X, b.Y) - o) <= p.W / 2 - .6f) R.Add(new(X + p.Nx * s * MathF.Min(len, ub * s), Z + p.Nz * s * MathF.Min(len, ub * s), 99, p, 2)); else { float u = s * MathF.Max(ub * s, c1); R.Add(new(X + p.Nx * u, Z + p.Nz * u, 99, p, 2)); } }
        }
    }
    bool Good(int k, float x, float z) => _c[k][Idx(x, z)] < Inf && Stand(x, z, .3f);
    // 加了桥头、门口的点以后，后面那一段可能会蹭上房子：蹭上的那一段重新找路
    void Mend(int k, List<NavWay> R, float x, float z, float[] clr, float hw, Desk T)
    {
        var C = _c[k]; for (int i = 0; i < R.Count; i++)
        {
            var w = R[i]; int s = Idx(x, z), e = Idx(w.X, w.Z); if (s != e && C[s] < Inf && C[e] < Inf && !(Seg(C, null, 0, null, x, z, w.X, w.Z) < Inf) && _lab[k][s] == _lab[k][e]) { T.Open(); T.P.Clear(); Search(C, clr, hw, T, k, s, e); Pull(C, clr, hw, T, x, z, w.X, w.Z, Inf); for (int j = 0; j < T.P.Count - 1; j++) R.Insert(i++, new(T.P[j].X, T.P[j].Y, 99, null, 0)); } x = w.X; z = w.Z;
        }
    }
    // 门口正对着房子的，重新找的路会绕进门里再退回门口：已经站在门里的，就从脚下进、从脚下出
    void Fold(int k, List<NavWay> R)
    {
        for (int i = 0; i < R.Count; i++)
        {
            var w = R[i]; var p = w.G; if (p == null || p.Jam != null) continue; bool In(int j) => R[j].G == null && On(p, p.Along(R[j].X, R[j].Z), p.Side(R[j].X, R[j].Z), p.W / 2); int e = i;
            if (w.End == 1) { while (e > 0 && In(e - 1)) e--; if (e == i || i + 1 >= R.Count || Blocked(k, R[e].X, R[e].Z, R[i + 1].X, R[i + 1].Z)) continue; R[e] = w with { X = R[e].X, Z = R[e].Z }; R.RemoveRange(e + 1, i - e); i = e; }
            else { while (e + 2 < R.Count && In(e + 1)) e++; if (e == i || i == 0 || Blocked(k, R[i - 1].X, R[i - 1].Z, R[e].X, R[e].Z)) continue; R[e] = w with { X = R[e].X, Z = R[e].Z }; R.RemoveRange(i, e - i); }
        }
    }
    // 桥占的格子有一部分在水上，拉直的路会斜着擦过桥头的水角：擦到的那一段改从桥口当中过，挑一条不沾水又最短的；要多绕 25 米以上就算了
    void Shore(int k, List<NavWay> R, float x, float z)
    {
        for (int i = 0; i < R.Count; i++)
        {
            foreach (var p in Passes)
            {
                if (p.K != "桥" || !Fits(p, k)) continue; var w = R[i]; if (!Clip(p, x, z, w.X, w.Z)) continue; Span<float> A = [p.Lo, -p.L, p.Hi, p.L]; int how = -1; float best = M0.Hyp(w.X - x, w.Z - z) + 25; void At(float u, out float X, out float Z) { X = p.X + p.Nx * u + p.Nz * p.Mid; Z = p.Z + p.Nz * u - p.Nx * p.Mid; }
                for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++)                                                // 桥口（水边）和引桥头，低头高头各两处；a 和 b 同头就只插一个点
                    {
                        if (a != b && a / 2 == b / 2) continue; At(A[a], out float ax, out float az); At(A[b], out float bx, out float bz); float l = M0.Hyp(ax - x, az - z) + M0.Hyp(bx - ax, bz - az) + M0.Hyp(w.X - bx, w.Z - bz); if (l >= best || Clip(p, x, z, ax, az) || Clip(p, bx, bz, w.X, w.Z) || Blocked(k, x, z, ax, az) || Blocked(k, bx, bz, w.X, w.Z)) continue; best = l; how = a * 4 + b;
                    }
                if (how < 0) continue; int c = how / 4, d = how % 4; At(A[c], out float cx, out float cz); if (c == d) R.Insert(i++, new(cx, cz, 99, null, 0)); else { At(A[d], out float dx, out float dz); R.Insert(i++, new(cx, cz, 99, p, 1)); R.Insert(i++, new(dx, dz, 99, p, 2)); }
                x = R[i - 1].X; z = R[i - 1].Z;
            }
            x = R[i].X; z = R[i].Z;
        }
    }
    // 这一段在桥跟前有没有踩进深水：半米看一处
    bool Clip(NavPass p, float x0, float z0, float x1, float z1)
    {
        float u0 = p.Along(x0, z0), u1 = p.Along(x1, z1), v0 = p.Side(x0, z0), v1 = p.Side(x1, z1), t0 = 0, t1 = 1; if (!Cut(u0, u1 - u0, p.L + 2, ref t0, ref t1) || !Cut(v0, v1 - v0, p.W / 2 + 9, ref t0, ref t1)) return false; float l = M0.Hyp(x1 - x0, z1 - z0) * (t1 - t0); int n = Math.Max(1, (int)(l * 2)); for (int i = 0; i <= n; i++) { float t = t0 + (t1 - t0) * i / n; if (L.Wet(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t)) return true; } return false;
    }
    static bool Cut(float a, float d, float h, ref float t0, ref float t1) { if (MathF.Abs(d) < 1e-6f) return MathF.Abs(a) <= h; float p = (-h - a) / d, q = (h - a) / d; if (p > q) (p, q) = (q, p); t0 = MathF.Max(t0, p); t1 = MathF.Min(t1, q); return t0 < t1; }
    static float Wide(float clr) => MathF.Min(99, MathF.Max(3.5f, 2 * clr - 2.8f));
    float Width(float[] clr, float x0, float z0, float x1, float z1, float skip) { if (skip > 0) return 99; float d = M0.Hyp(x1 - x0, z1 - z0), m = 99; int n = Math.Max(1, (int)(d / 3)); for (int i = 1; i <= n; i++) { float c = clr[Idx(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n)]; if (c > 0) m = MathF.Min(m, c); } return Wide(m); }
    // 去掉一个折点以后，中间会不会撞上东西
    bool Blocked(int k, float x0, float z0, float x1, float z1) => !(Seg(_c[k], null, 0, null, x0, z0, x1, z1) < Inf);

    // ---- 站得住的地方 ----
    partial void SnapX(NavC c, ref float x, ref float z, ref bool ok) => ok = Snap2((int)c, ref x, ref z);
    // 隔着墙的地方多算 40 米：屋里的人别从后墙“穿”出去
    bool Snap2(int k, ref float x, ref float z)
    {
        x = Math.Clamp(x, O + 6, -O - 6); z = Math.Clamp(z, O + 6, -O - 6); var C = _c[k]; if (C[Idx(x, z)] < Inf) return true; int i = Lim((x - O) / 4), j = Lim((z - O) / 4); float bd = 1e9f, bx = 0, bz = 0; for (int r = 1; r < N; r++)
        {
            if (r > 3 && bd < 1e9f && (bd < 40 || r * 4 - 6 > bd)) break; for (int e = -r; e <= r; e++) for (int s = 0; s < 4; s++) { int I = i + (s == 0 ? -r : s == 1 ? r : e), J = j + (s == 0 || s == 1 ? e : s == 2 ? -r : r); if (I < 0 || J < 0 || I >= N || J >= N || !(C[J * N + I] < Inf)) continue; float X = Math.Clamp(x, O + 4 * I + 1, O + 4 * I + 3), Z = Math.Clamp(z, O + 4 * J + 1, O + 4 * J + 3), d = M0.Hyp(X - x, Z - z); if (d >= bd) continue; if (Wall(x, z, X, Z)) d += 40; if (d < bd) { bd = d; bx = X; bz = Z; } }
            if (r <= 3 && bd < r * 4 - 2) break;
        }
        if (bd > 1e8f) return false; x = bx; z = bz; return true;
    }
    void Nearest(int k, int lab, ref float x, ref float z)
    {
        var A = _lab[k]; int i = Lim((x - O) / 4), j = Lim((z - O) / 4); float bd = 1e9f, bx = x, bz = z; for (int r = 0; r < N && (r - 1) * 4 < bd; r++) for (int e = -r; e <= r; e++) for (int s = 0; s < 4; s++) { int I = i + (s == 0 ? -r : s == 1 ? r : e), J = j + (s == 0 || s == 1 ? e : s == 2 ? -r : r); if (I < 0 || J < 0 || I >= N || J >= N || A[J * N + I] != lab) continue; float X = O + 4 * I + 2, Z = O + 4 * J + 2, d = M0.Hyp(X - x, Z - z); if (d < bd) { bd = d; bx = X; bz = Z; } } x = bx; z = bz;
    }
    // 两点中间隔着墙没有（废墟不算，门洞不算）
    public bool Wall(float x0, float z0, float x1, float z1)
    {
        float d = M0.Hyp(x1 - x0, z1 - z0); int n = Math.Max(1, (int)MathF.Ceiling(d / 8)); for (int i = 0; i <= n; i++) { float t = (float)i / n; foreach (int b in L.BoxesAt(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t)) { var q = L.Boxes[b]; if (q.Lo <= 0 && q.Slab(x0, z0, x1, z1, .05f) && !Ruined(q)) return true; } } return false;
    }
    bool Wet(float x0, float z0, float x1, float z1) { float d = M0.Hyp(x1 - x0, z1 - z0); int n = Math.Max(1, (int)(d / 2)); for (int i = 1; i < n; i++) if (L.Wet(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n)) return true; return false; }
    // 一个人站在这儿行不行：不在水里、墙里、车里
    public bool Stand(float x, float z, float r = .35f) { if (L.Wet(x, z)) return false; foreach (int b in L.BoxesAt(x, z)) { var q = L.Boxes[b]; if (q.Lo <= 0 && q.Has(x, z, r) && !Ruined(q)) return false; } foreach (var w in _wreck) { float dx = x - w.x, dz = z - w.z; if (MathF.Abs(w.c * dx - w.s * dz) < w.w - .5f && MathF.Abs(w.s * dx + w.c * dz) < w.l - .5f) return false; } return true; }

    // ---- 连成几片 ----
    int[] Labels(int k)
    {
        if (System.Threading.Volatile.Read(ref _labOk[k])) return _lab[k]; lock (_lk[k])
        {
            if (_labOk[k]) return _lab[k]; var C = _c[k]; var A = new int[NN]; var Q = new int[NN]; var z = new List<int> { 0 }; int n = 0, best = 0; for (int s = 0; s < NN; s++)
            {
                if (A[s] != 0 || !(C[s] < Inf)) continue; int h = 0, t = 0; A[s] = ++n; Q[t++] = s; while (h < t) { int q = Q[h++]; for (int d = 0; d < 4; d++) { int e = q + Step8[d]; if (A[e] == 0 && C[e] < Inf) { A[e] = n; Q[t++] = e; } } } z.Add(t); if (t > z[best]) best = n;
            }
            _size[k] = z.ToArray(); _main[k] = best; _lab[k] = A; System.Threading.Volatile.Write(ref _labOk[k], true); return A;
        }
    }
    // 每格离最近的过不去的格子多远（米，格心到格心）：两遍扫描的精确欧氏距离
    float[] Clear(int k)
    {
        if (System.Threading.Volatile.Read(ref _clrOk[k])) return _clr[k]; lock (_lk[k])
        {
            if (_clrOk[k]) return _clr[k]; var C = _c[k]; var A = new float[NN]; var f = new float[N]; var v = new int[N]; var z = new float[N + 1];
            for (int i = 0; i < N; i++) { int d = 999; for (int j = 0; j < N; j++) { d = C[j * N + i] < Inf ? d + 1 : 0; A[j * N + i] = d; } d = 999; for (int j = N - 1; j >= 0; j--) { d = C[j * N + i] < Inf ? d + 1 : 0; if (d < A[j * N + i]) A[j * N + i] = d; } }
            for (int j = 0; j < N; j++) { int m = 0; for (int i = 0; i < N; i++) { float g = A[j * N + i]; f[i] = g * g; } v[0] = 0; z[0] = -1e9f; z[1] = 1e9f; for (int q = 1; q < N; q++) { float s; while (true) { int p = v[m]; s = (f[q] + q * q - f[p] - p * p) / (2 * q - 2 * p); if (s > z[m]) break; m--; } m++; v[m] = q; z[m] = s; z[m + 1] = 1e9f; } m = 0; for (int q = 0; q < N; q++) { while (z[m + 1] < q) m++; int p = v[m]; A[j * N + q] = 4 * MathF.Sqrt((q - p) * (q - p) + f[p]); } }
            _clr[k] = A; System.Threading.Volatile.Write(ref _clrOk[k], true); return A;
        }
    }
}
