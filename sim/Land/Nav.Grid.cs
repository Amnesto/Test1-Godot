using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Era.Sim;

// 要收窄了才过得去的地方。(X,Z) 中心，(Nx,Nz) 穿过的方向，L 半长，W 能走的宽度（米）。对象在一场仗里不换，正在过的队伍可以一直拿着
public sealed class NavPass
{
    public float X, Z, Nx, Nz, L, W, Lo, Hi, Gap, Mid; public string K; public int Id; public bool Open = true; internal List<(float a, float b)> Jam;  // Gap Mid：残骸占掉一部分以后，最宽的空当有多宽、当中偏中线多少（同 Side），没有残骸就是 W 和 0；Jam 残骸占着沿路哪几段。Lo..Hi：沿穿过的方向，这一段两边是水、是墙，偏不得； K：桥 渡口 门 缺口 院门 坝；Open=false：没了（楼塌了堵上、合并到别的缺口里）
    public float Along(float x, float z) => (x - X) * Nx + (z - Z) * Nz; public float Side(float x, float z) => (x - X) * Nz - (z - Z) * Nx;
    // 宽 sx 米一路，能并排走几路
    public int Files(float sx) => Math.Max(1, (int)((Gap - .5f) / sx));
}

// 过路费：每格 4 米，战场外留 48 米；十种走法各一张。费用是“走一米相当于平地几米”，Inf 过不去。
// 查询可以多线程；Touch、Wreck 只在串行阶段调用
public sealed partial class Nav
{
    public const int K = (int)NavC.N; public const float S = 4, Inf = float.PositiveInfinity;
    public int N { get; private set; }
    public int NN => N * N;
    public float O { get; private set; }
    readonly float[][] _c = new float[K][]; public readonly List<NavPass> Passes = []; public int Version; int[] _ph; readonly List<(int p, int next)> _pn = [];
    readonly List<(float x, float z, float c, float s, float w, float l)> _wreck = []; readonly List<int> _cored = [];

    // 走一米相当于几米的倒数，按地形码。前六列是 1914 年以前的走法（tac.js TV），后四列是近现代的（w1_nav.js VT）
    static readonly float[] Sp = [
        1, 1, 1, 1, 1, 1, 1, 1, .55f, 1,                                    // 0 空地
        .74f, .92f, .5f, .42f, .72f, .3f, 0, 0, 0, .4f,                     // 1 树林
        .9f, 1, .84f, .7f, 1, .6f, .85f, .8f, .35f, .7f,                    // 2 灌木
        .5f, .55f, .55f, .35f, .75f, .35f, .55f, .5f, .2f, .35f,            // 3 浅水
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0,                                       // 4 深水
        .5f, .6f, .34f, .2f, .4f, .18f, .38f, .36f, .12f, .2f,              // 5 沼泽
        1.06f, 1.06f, 1.05f, 1.3f, 1, 1.15f, 1.05f, 1.05f, 1.9f, 1.3f,      // 6 道路
        1, 1, 1, 1, 1, 1, .8f, 1, 1, 1,                                     // 7 桥
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1,                                       // 8 房屋：按盒子算
        .5f, .7f, .45f, .25f, .85f, .15f, .8f, .7f, .15f, .25f,             // 9 矮墙
        .66f, .85f, .42f, .25f, .5f, .2f, .62f, .55f, .15f, .25f,           // 10 乱石坡
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1,                                       // 11 院落
        .8f, .85f, .65f, .6f, .5f, .5f, .7f, .8f, .5f, .6f,                 // 12 冰面
        .68f, .75f, .5f, .3f, .7f, .25f, .4f, .4f, .2f, .3f,                // 13 水田
        .95f, 1, .8f, .5f, .95f, .5f, .45f, .4f, .3f, .6f,                  // 14 疏林
        .3f, .4f, .15f, .12f, .5f, .1f, .5f, .4f, .1f, .12f];               // 15 工事
    // 列：Foot Skirm Horse Gun Elephant Chariot TankBig Tank Wheel Push
    static readonly float[] Hill = [3, 3, 3, 3, 3, 3, 5, 5, 5, 5];           // 坡度超过 .12 以后每 1 加几倍
    static readonly float[] Steep = [0, 0, 0, 8, 0, 8, 8, 8, 8, 8];          // 坡度超过 .55：轮子、履带爬不上去
    static readonly float[] Mud = [.25f, .25f, .25f, 1.2f, .25f, 1.2f, .45f, .45f, 2.4f, 1.2f];                // 炸烂的地
    static readonly float[] Wir = [9, 9, Inf, Inf, Inf, Inf, .4f, 1.2f, 40, 30];                              // 铁丝网
    static readonly float[] Tre = [.8f, .8f, Inf, Inf, Inf, Inf, 2.2f, 7, Inf, 14];                           // 战壕
    static readonly float[] Cross = [9, 9, 0, 0, 0, 0, 3.1f, 2.3f, 0, 9];                                     // 跨得过多宽的壕（米）
    static readonly float[] Ditch = [0, 0, 1, 3, 1, 5, .6f, 1, 3, 3];                                         // 浅沟、弹坑（深过 .7 米）
    static readonly float[] Near = [.6f, .6f, .6f, 3, 3, 3, 3, 3, 3, 3];                                      // 贴着墙走（离墙 2.6 到 3.8 米）
    static readonly float[] Ruin = [1.2f, 1.2f, Inf, Inf, Inf, Inf, 6, Inf, Inf, Inf];                        // 废墟
    static readonly float[] Need = [.9f, .9f, 1.3f, 2.2f, 2.4f, 2.6f, 3.4f, 3f, 2.4f, 2f];                    // 最少要多宽的路（米）
    static readonly float[] Break = [1.8f, 1.8f, 1.8f, 3.2f, 3.2f, 3.2f, 1.8f, 3.2f, 3.2f, 3.2f];             // 爬缺口的瓦砾

    public int Idx(float x, float z) => Math.Clamp((int)((z - O) * .25f), 0, N - 1) * N + Math.Clamp((int)((x - O) * .25f), 0, N - 1); // 坐标 → 格子号，danger 的参数就是它
    public float Cx(int q) => O + 4 * (q % N) + 2; public float Cz(int q) => O + 4 * (q / N) + 2;
    public ReadOnlySpan<float> Costs(NavC c) => _c[(int)c];
    partial void CostX(NavC c, float x, float z, ref float r) => r = _c[(int)c][Idx(x, z)];

    partial void Init()
    {
        O = -L.D.Radius - 48; N = (int)(-O / 2);
        Step8 = [-1, 1, -N, N, -N - 1, -N + 1, N - 1, N + 1];
        Sz = [0, 0, -N, N, -N, -N, N, N];
        L.Nav ??= this; for (int k = 0; k < K; k++) { _c[k] = new float[NN]; _lk[k] = new(); } _ph = new int[NN]; Array.Fill(_ph, -1);
        foreach (var h in L.D.Houses) if (h.Cored) _cored.Add(h.I); foreach (var p in FixedPasses()) if (!Twin(p)) Add(p); _fix = Passes.Count; foreach (var p in Holes()) Add(p); Graph(); Rebuild();
    }
    // 整张图重算。平时用 Touch
    public void Rebuild() { Parallel.For(0, N, j => { for (int i = 0; i < N; i++) Cell(j * N + i, i, j); }); for (int k = 0; k < K; k++) { _labOk[k] = false; _clrOk[k] = false; } Version++; }

    // Version 只在过路费或窄处真的变了的时候才加：一轮炮击里大多数弹坑改不了路，存着的路线不用重找
    // 地上变了样（弹坑、铁丝网断了、房子塌了、墙开了口子）：重算 (x,z) 周围 r 米
    partial void TouchX(float x, float z, float r)
    {
        bool holes = false; foreach (int i in _cored) { var h = L.D.Houses[i]; if (M0.Hyp(h.X - x, h.Z - z) < h.R + r + 8) { holes = true; break; } } if (!holes) foreach (var f in L.D.Forts) if (MathF.Abs(f.X - x) < f.W / 2 + r + 8 && MathF.Abs(f.Z - z) < f.D / 2 + r + 8) { holes = true; break; }
        bool ch = holes && Rehole(); r += 6; int i0 = Lim((x - r - O) / 4), i1 = Lim((x + r - O) / 4), j0 = Lim((z - r - O) / 4), j1 = Lim((z + r - O) / 4); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) ch |= Redo(j * N + i); if (ch) Version++;
    }
    int Lim(float v) => Math.Clamp((int)MathF.Floor(v), 0, N - 1);
    bool Redo(int q) { Span<float> o = stackalloc float[K]; for (int k = 0; k < K; k++) o[k] = _c[k][q]; Cell(q, q % N, q / N); bool ch = false; for (int k = 0; k < K; k++) { float c = _c[k][q]; if (c == o[k]) continue; ch = true; if (c < Inf != o[k] < Inf) { _labOk[k] = false; _clrOk[k] = false; } } return ch; }
    // 毁掉的车挡路，停在桥上、门洞里的把路面占窄。wid、len 是全宽、全长。返回残骸号，拖走、炸散了交给 Unwreck
    public int Wreck(float x, float z, float dir, float len, float wid) { _wreck.Add((x, z, MathF.Cos(dir), MathF.Sin(dir), wid / 2 + .8f, len / 2 + .8f)); Hulk(x, z, len * .7f + wid); return _wreck.Count - 1; }
    public void Unwreck(int id) { var w = _wreck[id]; if (w.w <= 0) return; _wreck[id] = (w.x, w.z, w.c, w.s, -1, -1); Hulk(w.x, w.z, (w.l + w.w) * 2); }
    void Hulk(float x, float z, float r) { int v = Version; bool ch = false; foreach (var p in Passes) if (p.Open && M0.Hyp(p.X - x, p.Z - z) < p.L + p.W / 2 + r) { Clog(p); Cells(p); foreach (int q in _pq) ch |= Redo(q); } TouchX(x, z, r); if (ch && v == Version) Version++; }
    // 残骸把窄处占掉多少：剩下最宽的一道空当。两辆前后错开的也按并排算，4 米一格画不出绕着走的路
    void Clog(NavPass p)
    {
        p.Gap = p.W; p.Mid = 0; p.Jam = null; if (p.K == "渡口") return; List<(float a, float b)> E = null; foreach (var w in _wreck)
        {
            if (w.w <= 0) continue; float hw = w.w - .8f, hl = w.l - .8f, u = p.Along(w.x, w.z), v = p.Side(w.x, w.z), eu = hw * MathF.Abs(w.c * p.Nx - w.s * p.Nz) + hl * MathF.Abs(w.s * p.Nx + w.c * p.Nz), ev = hw * MathF.Abs(w.c * p.Nz + w.s * p.Nx) + hl * MathF.Abs(w.s * p.Nz - w.c * p.Nx);
            if (u + eu < p.Lo - 1 || u - eu > p.Hi + 1 || MathF.Abs(v) - ev > p.W / 2) continue; (E ??= []).Add((v - ev, v + ev)); (p.Jam ??= []).Add((u - eu - .8f, u + eu + .8f));
        }
        if (E == null) return; E.Sort((a, b) => a.a.CompareTo(b.a)); E.Add((p.W / 2, p.W / 2)); float at = -p.W / 2; p.Gap = 0; foreach (var (a, b) in E) { if (a - at > p.Gap) { p.Gap = a - at; p.Mid = (a + at) / 2; } at = MathF.Max(at, b); } if (p.Gap < .9f) p.Mid = 0;                                        // 挤都挤不过去：人从当中翻
    }
    static bool Jammed(NavPass p, float x, float z) { if (p.Jam == null) return false; float u = p.Along(x, z); foreach (var (a, b) in p.Jam) if (u > a && u < b) return true; return false; }
    // 这种走法过不过得了这个窄处。人能从残骸上翻过去
    static bool Fits(NavPass p, int k) => p.Open && p.W >= Need[k] && (p.Gap >= Need[k] || k <= (int)NavC.Skirm);

    // ---- 一格的过路费 ----
    void Cell(int q, int i, int j)
    {
        for (int k = 0; k < K; k++) _c[k][q] = Inf; if (i == 0 || j == 0 || i == N - 1 || j == N - 1) return;               // 最外一圈永远不通，寻路就不用查边界
        var D = L.D; float x = O + 4 * i + 2, z = O + 4 * j + 2; int gc = D.Index(x, z), g = L.Code[gc]; float ch = D.Churn == null ? 0 : D.Churn[gc]; bool deck = false;
        if (g == 7) { deck = !float.IsNaN(D.Deck(x, z)); if (!deck) g = D.Water[gc] < -.5f ? 4 : D.Water[gc] < 0 ? 3 : 0; }
        float a = D.Bare(x + 3, z) - D.Bare(x - 3, z), b = D.Bare(x, z + 3) - D.Bare(x, z - 3), sl = deck ? 0 : MathF.Sqrt(a * a + b * b) / 6; float wr = 0, dp = 0, tw = 0;
        if (L.Wire != null) { if (Wired(x - 1, z - 1)) wr += .25f; if (Wired(x + 1, z - 1)) wr += .25f; if (Wired(x - 1, z + 1)) wr += .25f; if (Wired(x + 1, z + 1)) wr += .25f; }
        if (L.Dt(x - 1.5f, z - 1.5f) is var d0 && L.Det != null) { dp = d0; for (int v = 0; v < 4; v++) for (int u = 0; u < 4; u++) dp = MathF.Min(dp, L.Dt(x - 1.5f + u, z - 1.5f + v)); if (dp < -1.3f && InTrench(x, z, 3.2f, out int tr, out _, out _)) tw = 2 * D.Trenches[tr].Hw; }
        int box = 0, ru = 0; bool wk = false; foreach (int bi in L.BoxesAt(x, z)) { var o = L.Boxes[bi]; if (o.Lo > 0) continue; if (o.Has(x, z, 2.6f)) { if (Ruined(o)) ru = 1; else box = 2; } else if (box == 0 && o.Has(x, z, 3.8f) && !Ruined(o)) box = 1; } foreach (var w in _wreck) { float dx = x - w.x, dz = z - w.z; if (MathF.Abs(w.c * dx - w.s * dz) < w.w && MathF.Abs(w.s * dx + w.c * dz) < w.l) { box = 2; wk = true; } }
        float yard = 0; bool wall = false; foreach (var f in D.Forts) { float d = MathF.Max(MathF.Abs(x - f.X) - f.W / 2, MathF.Abs(z - f.Z) - f.D / 2); if (d >= 2.6f) continue; if (d > -1.7f) wall = true; else yard = d > -6 ? 6 : 14; }
        int wet = 0; if (g != 4 && !deck) { if (L.Code[gc - 1] == 4) wet++; if (L.Code[gc + 1] == 4) wet++; if (L.Code[gc - D.Grid] == 4) wet++; if (L.Code[gc + D.Grid] == 4) wet++; }
        float edge = MathF.Max(MathF.Abs(x), MathF.Abs(z)) > D.Radius - 6 ? 1.5f : 1;
        for (int k = 0; k < K; k++)
        {
            float v = Sp[g * K + k]; bool wheel = k is (int)NavC.Gun or (int)NavC.Chariot or >= (int)NavC.TankBig; if (g == 1 && ch > .5f && wheel) v = MathF.Max(v, .45f); float c0 = Inf;   // 炸烂的林子没有树挡
            if (v > 0)
            {
                c0 = 1 / v * (1 + MathF.Max(0, sl - .12f) * Hill[k] + (sl > .55f ? Steep[k] : 0)) * edge; if (ch > 0 && !(k == (int)NavC.Wheel && (g == 6 || g == 7))) c0 *= 1 + ch * Mud[k];
                if (wr > 0) c0 += Wir[k] < Inf ? wr * Wir[k] : wr >= .5f ? Inf : 20; if (tw > 0) c0 += tw <= Cross[k] ? Tre[k] : Inf; else if (dp < -.7f) c0 += dp < -1.3f && k == (int)NavC.Wheel ? 6 : Ditch[k]; if (wet is 1 or 2) c0 *= 1.35f;
            }
            float c = box == 2 || wall || yard > 0 && k > (int)NavC.Skirm ? Inf : c0 + (box == 1 ? Near[k] : 0) + yard; if (ru != 0) c += Ruin[k];
            // 桥占的格子里，当中是深水的贵一点：路就贴着桥面走，拉直的时候也不斜着擦水角
            for (int n = _ph[q]; n >= 0; n = _pn[n].next)
            {
                var p = Passes[_pn[n].p]; if (!p.Open || p.W < Need[k]) continue;
                float e = p.K switch { "桥" => 1 / Sp[7 * K + k] + (g == 4 ? 1.5f : 0), "坝" => edge / Sp[6 * K + k], "门" => c0 * 1.2f, "缺口" => c0 * Break[k], "院门" => k <= (int)NavC.Skirm ? c0 + 4 : Inf, _ => Inf };
                if (Jammed(p, x, z)) { if (p.Gap >= Need[k]) { if (wk && p.W > 12) continue; e += 1.5f; } else if (k <= (int)NavC.Skirm) e += 6; else { c = Inf; break; } } if (e < c) c = e;      // 残骸：剩下的空当够宽就挤过去（宽过 12 米的从旁边的格子绕），不够宽只有人能翻过去
            }
            _c[k][q] = c;
        }
    }
    bool Wired(float x, float z) { int i = (int)MathF.Floor((x + L.D.Radius) / 2), j = (int)MathF.Floor((z + L.D.Radius) / 2); return i >= 0 && j >= 0 && i < L.D.Radius && j < L.D.Radius && L.Wire[j * L.D.Radius + i] != 0; }
    // 盒子里的房子全成了废墟：人爬得进去，重坦克碾得过去
    bool Ruined(Box b) { if (b.Hs == null || b.Hs.Length == 0) return false; foreach (int h in b.Hs) if (h >= 0 && !L.D.Houses[h].Ruined && L.Houses[h]?.Razed != true) return false; return true; }

    // ---- 窄处 ----
    IEnumerable<NavPass> FixedPasses()
    {
        var D = L.D; foreach (var p in D.Passages) yield return new NavPass { X = p.X, Z = p.Z, Nx = p.Nx, Nz = p.Nz, L = p.L, W = p.W, K = p.K }; foreach (var c in D.Causeways) yield return new NavPass { X = c.x, Z = c.z, Nx = c.dx, Nz = c.dz, L = 7, W = 4.6f, K = "坝" }; // 大路过壕的土坝，坝面 4.6 米
        foreach (var f in D.Forts) { yield return new NavPass { X = f.X, Z = f.Z1, Nx = 0, Nz = 1, L = 5, W = 3.8f, K = "院门" }; yield return new NavPass { X = f.X, Z = f.Z0, Nx = 0, Nz = 1, L = 5, W = 3.8f, K = "院门" }; } // 院子只在南北两边当中有门
    }
    // 城墙、院墙轰开的缺口：挨着的几段并成一个，窄于 3.6 米（院墙 1.5 米）的不算
    List<NavPass> Holes()
    {
        var B = new List<(float ax, float az, float bx, float bz, float d)>(); foreach (int i in _cored)
        {
            var h = L.D.Houses[i]; var u = L.Houses[i]; if (u == null || h.K == "gate" && !u.Razed) continue; float w = h.W / 2 - .3f; void Put(float a, float b) { h.World(Math.Max(a, -w), 0, out float ax, out float az); h.World(Math.Min(b, w), 0, out float bx, out float bz); B.Add((ax, az, bx, bz, h.D)); }
            if (u.Razed) { Put(-w, w); continue; } if (u.A == null) continue; int n = u.A.Length; float st = h.W / n, from = float.NaN; for (int c = 0; c <= n; c++) { bool dn = c < n && MathF.Max(u.A[c], u.B[c]) * h.H <= 1.5f; if (dn && float.IsNaN(from)) from = -h.W / 2 + c * st; else if (!dn && !float.IsNaN(from)) { Put(from, -h.W / 2 + c * st); from = float.NaN; } }
        }
        for (bool m = true; m;) { m = false; for (int i = 0; i < B.Count && !m; i++) for (int j = 0; j < B.Count; j++) if (i != j && M0.Hyp(B[i].bx - B[j].ax, B[i].bz - B[j].az) < 1.4f) { B[i] = (B[i].ax, B[i].az, B[j].bx, B[j].bz, MathF.Max(B[i].d, B[j].d)); B.RemoveAt(j); m = true; break; } }
        var R = new List<NavPass>(); foreach (var e in B) { float dx = e.bx - e.ax, dz = e.bz - e.az, l = M0.Hyp(dx, dz); if (l >= 3.6f) R.Add(new NavPass { X = (e.ax + e.bx) / 2, Z = (e.az + e.bz) / 2, Nx = -dz / l, Nz = dx / l, L = e.d / 2 + 6, W = l - 1, K = "缺口" }); }
        for (int fi = 0; fi < L.Forts.Length; fi++) if (L.Forts[fi] is { } h) { var f = h.F; for (int s = 0; s < 4; s++) { var k = h.K[s]; bool xs = (s & 1) == 0; float len = xs ? f.X1 - f.X0 : f.Z1 - f.Z0, st = len / k.Length; int from = -1; for (int i = 0; i <= k.Length; i++) { bool dn = i < k.Length && k[i] <= 0; if (dn && from < 0) from = i; else if (!dn && from >= 0) { float w = (i - from) * st, u = (from + i) * .5f * st; R.Add(new NavPass { X = xs ? f.X0 + u : s == 1 ? f.X1 : f.X0, Z = xs ? s == 0 ? f.Z1 : f.Z0 : f.Z0 + u, Nx = xs ? 0 : 1, Nz = xs ? 1 : 0, L = 5, W = w - .6f, K = "院门" }); from = -1; } } } }
        return R;
    }
    void Add(NavPass p) { p.Id = Passes.Count; Fit(p); Clog(p); Passes.Add(p); Link(p); }
    // 两边真正卡人的是哪一段：桥看水面到哪儿为止，墙看多厚
    void Fit(NavPass p)
    {
        float c = p.K switch { "门" or "缺口" => MathF.Max(1.5f, p.L - 5), "坝" => 3, "院门" => 2, _ => p.L }; p.Lo = -c; p.Hi = c; if (p.K != "桥") return;
        bool Dry(float t) { float o = p.W / 2 + 1; for (int i = 0; i < 3; i++, o += 1.5f) if (L.Wet(p.X + p.Nx * t + p.Nz * o, p.Z + p.Nz * t - p.Nx * o) || L.Wet(p.X + p.Nx * t - p.Nz * o, p.Z + p.Nz * t + p.Nx * o)) return false; return true; }
        while (p.Hi > 1 && Dry(p.Hi)) p.Hi -= .5f; while (p.Lo < -1 && Dry(p.Lo)) p.Lo += .5f; p.Hi = MathF.Min(p.L, p.Hi + 1); p.Lo = MathF.Max(-p.L, p.Lo - 1);
    }
    // 沿着中线把路过的格子记下来，过门的格子按窄处算，不按盒子算
    readonly List<int> _pq = [];
    void Link(NavPass p) { Cells(p); foreach (int q in _pq) { _pn.Add((p.Id, _ph[q])); _ph[q] = _pn.Count - 1; } }
    void Cells(NavPass p)
    {
        _pq.Clear(); if (p.K == "渡口") return; float half = MathF.Min(p.W / 2 - (p.K == "桥" ? .5f : 1f), 30), len = p.K is "桥" or "坝" ? p.L - 1 : p.L; int m = Math.Max(0, (int)(half / 1.5f)); _near.Clear();
        if (p.K is "门" or "缺口") foreach (var b in L.D.Boxes) if (b.Lo <= 0 && M0.Hyp(b.X - p.X, b.Z - p.Z) < b.R + len + half + 1 && !Core(b)) _near.Add(b);
        for (int v = -m; v <= m; v++) { float o = m > 0 ? v * half / m : 0; for (int s = -1; s <= 1; s += 2) for (float t = 0; t <= len; t += .5f) { float x = p.X + p.Nx * t * s + p.Nz * o, z = p.Z + p.Nz * t * s - p.Nx * o; bool hit = false; foreach (var b in _near) if (b.Has(x, z, .4f)) { hit = true; break; } if (hit) break; int q = Idx(x, z); if (_pq.Contains(q)) continue; if (v != 0) { float cx = Cx(q), cz = Cz(q); foreach (var b in _near) if (b.Has(cx, cz, 2.6f)) { hit = true; break; } if (hit) continue; } _pq.Add(q); } } // 墙后头挨着别的房子：到房子跟前为止
    }
    readonly List<Box> _near = [];
    bool Core(Box b) { if (b.Hs == null) return false; foreach (int h in b.Hs) if (h >= 0 && L.D.Houses[h].Cored) return true; return false; }
    // 缺口变了：老的缺口沿用原来的对象，格子重算。返回变没变
    bool Rehole()
    {
        var H = Holes(); int fix = _fix; bool same = true; var old = new List<NavPass>(); for (int i = fix; i < Passes.Count; i++) if (Passes[i].Open) old.Add(Passes[i]);
        same = old.Count == H.Count; for (int i = 0; i < H.Count && same; i++) { same = false; foreach (var p in old) if (p.X == H[i].X && p.Z == H[i].Z && p.W == H[i].W) { same = true; break; } } if (same) return false;
        var dirty = new HashSet<int>(); foreach (var p in old) { p.Open = false; Cells(p); foreach (int q in _pq) dirty.Add(q); }
        foreach (var n in H) { Fit(n); NavPass o = null; foreach (var p in old) if (!p.Open && p.K == n.K && M0.Hyp(p.X - n.X, p.Z - n.Z) < 1.5f) { o = p; break; } if (o != null) { o.X = n.X; o.Z = n.Z; o.Nx = n.Nx; o.Nz = n.Nz; o.L = n.L; o.W = n.W; o.Lo = n.Lo; o.Hi = n.Hi; o.Open = true; } else { n.Id = Passes.Count; Passes.Add(n); o = n; } Clog(o); }
        Array.Fill(_ph, -1); _pn.Clear(); foreach (var p in Passes) if (p.Open) { Link(p); if (p.Id >= fix) foreach (int q in _pq) dirty.Add(q); } foreach (int q in dirty) Redo(q); return true;
    }
    int _fix; bool Twin(NavPass p) { foreach (var o in Passes) if (o.K == p.K && M0.Hyp(o.X - p.X, o.Z - p.Z) < 3 && MathF.Abs(o.Nx * p.Nx + o.Nz * p.Nz) > .9f) return true; return false; } // 大路正好从两条壕接头的地方过：坝只有一条
}
