using System;
using System.Collections.Generic;

namespace Era.Sim;

// 城墙顶上。人归在一段墙的名下（M.In），可以站到左右相邻的几段上去，M.Fl 总是相对他名下那一段的房基。
// 一段墙照房子那套规则当作“一间敞着顶的屋子”，口子是台阶和云梯；从台阶到站位沿着墙顶走
public struct Ladder { public int H; public float U, T; public int Side; }                   // 云梯：靠在哪段墙、沿墙的位置、什么时候架好、1 外侧 −1 里侧

public sealed partial class LandState
{
    public readonly List<Ladder> Ladders = [];
    // 有屋顶、有四面墙的才算屋里；墙顶是露天的
    public bool Roofed(int h) => h >= 0 && D.Houses[h].Top == null;
    public bool Top(int h) => h >= 0 && D.Houses[h].Top != null;
    // 两个人是不是在同一座房子里、同一条城墙上
    public bool Same(int a, int b) => a == b || a >= 0 && b >= 0 && D.Houses[a].Top is { } p && D.Houses[b].Top is { } q && p.Run == q.Run;
    public int Key(int h) => h >= 0 && D.Houses[h].Top is { } t ? t.Run.H[0] : h;
    // 在梯子上被打死的、脚下的墙塌了的尸体往下掉，掉到地上为止（串行）
    readonly List<(int i, float v)> _fall = [];
    internal void Tumble(Battle b, int i) { foreach (var q in _fall) if (q.i == i) return; _fall.Add((i, 0)); }
    internal void Tumbling(Battle b)
    {
        for (int k = _fall.Count - 1; k >= 0; k--)
        {
            var (i, v) = _fall[k]; var M = b.M; var h = D.Houses[M.In[i]]; v += C.Grav * C.DT; float x = M.X[i], z = M.Z[i]; h.Local(x, z, out float a, out float c); float o = h.D / 2 + .8f; if (Math.Abs(c) < o && Walls.Sound(this, h.I, a)) { h.World(a, c > 0 ? MathF.Min(o, c + .1f) : MathF.Max(-o, c - .1f), out x, out z); M.X[i] = x; M.Z[i] = z; } // 离开墙面，别陷进墙里
            float g = Y(x, z), y = M.Y[i] - v * C.DT; if (y > g) { M.Y[i] = y; _fall[k] = (i, v); } else { M.Y[i] = g; M.In[i] = M.Rm[i] = -1; M.Fl[i] = 0; _fall.RemoveAt(k); }
        }
    }
}

public static class Walls
{
    public const float LAD = .55f, UP = 7;                                                   // 爬云梯一秒几米；扛来架稳要几秒
    static bool Gap(House h, HouseHurt d, int i) => MathF.Min(d.A[i], d.B[i]) * h.H < h.H - 1.2f;
    // 墙顶这一处还在不在（房屋坐标 u）
    public static bool Sound(LandState L, int hi, float u) { var d = L.Houses[hi]; if (d == null) return true; if (d.Razed) return false; var h = d.H; return !Gap(h, d, Math.Clamp((int)((u / h.W + .5f) * d.A.Length), 0, d.A.Length - 1)); }
    // 整段都走得通
    public static bool Whole(LandState L, int hi) { var d = L.Houses[hi]; if (d == null) return true; if (d.Razed) return false; for (int i = 0; i < d.A.Length; i++) if (Gap(d.H, d, i)) return false; return true; }
    // (x,z) 脚下是这条墙的哪一段；踩空了返回 −1
    public static int Under(LandState L, int hi, float x, float z, float e = .22f)
    {
        var H = L.D.Houses; var t = H[hi].Top; if (On(L, H[hi], x, z, e, 0)) return hi; int best = -1; float bd = 1e9f; var r = t.Run.H; int n = r.Length; for (int q = 1; q < n; q++) for (int s = -1; s <= 1; s += 2)
            {
                int i = t.At + q * s; if (t.Run.Ring) { i = (i % n + n) % n; if (q > n / 2) return best; } else if (i < 0 || i >= n) continue; var h = H[r[i]]; float dx = x - h.X, dz = z - h.Z, d = dx * dx + dz * dz; if (d > (h.R + 4) * (h.R + 4) || d >= bd || !On(L, h, x, z, e, 1)) continue; bd = d; best = r[i];
            }
        return best;
    }
    static bool On(LandState L, House h, float x, float z, float e, int far) { h.Local(x, z, out float a, out float b); if (far == 0 && MathF.Abs(a) > h.W / 2) return false; return h.Top.On(a, b, e) && Sound(L, h.I, a); }
    // 站在 (x,z) 的高度，相对 hi 的房基
    public static float Fl(LandState L, int hi, float x, float z) { int k = Under(L, hi, x, z, -.6f); if (k < 0) k = hi; var h = L.D.Houses[k]; h.Local(x, z, out float a, out _); return h.By + h.Top.Y(a) - L.D.Houses[hi].By; }

    // ---- 沿墙顶走 ----
    // 离 (x,z) 最近的一段
    static int Near(LandState L, int hi, float x, float z) { int k = Under(L, hi, x, z, .1f); if (k < 0) k = Under(L, hi, x, z, -.3f); if (k >= 0) return k; /* 拐角上先认脚真踩着的那段，认错了会斜着往墙外走、卡住 */ var H = L.D.Houses; var r = H[hi].Top.Run.H; float bd = 1e9f; foreach (int q in r) { var h = H[q]; h.Local(x, z, out float a, out float b); float d = MathF.Max(0, MathF.Abs(a) - h.W / 2) + MathF.Max(0, MathF.Abs(b) - h.D / 2); if (d < bd) { bd = d; k = q; } } return k; }
    // 过路的人贴着里侧走，不跟站在垛墙后头的挤。这是两段相接的那一点
    static float Lane(House h) => MathF.Min(h.Top.Zi + .55f, (h.Top.Zi + h.Top.Zo) / 2);
    static void Joint(House a, House b, out float x, out float z, out float y)
    {
        if (MathF.Abs(a.D - b.D) > 1) { if (a.D > b.D) (a, b) = (b, a); float md = 1e9f; x = z = y = 0; for (int i = -1; i <= 1; i += 2) { a.World(i * a.W / 2, Lane(a), out float x0, out float z0); b.Local(x0, z0, out float u, out _); u = MathF.Abs(u) - b.W / 2; if (u < md) { md = u; x = x0; z = z0; y = a.By + a.Top.Y(i * a.W / 2); } } return; } // 城门楼比墙厚：从薄的那段走道口上过
        float ca = Lane(a), cb = Lane(b), bd = 1e9f; x = z = y = 0; for (int i = -1; i <= 1; i += 2) { a.World(i * a.W / 2, ca, out float x0, out float z0); for (int j = -1; j <= 1; j += 2) { b.World(j * b.W / 2, cb, out float x1, out float z1); float d = M0.Hyp(x1 - x0, z1 - z0); if (d >= bd) continue; bd = d; x = (x0 + x1) / 2; z = (z0 + z1) / 2; y = MathF.Max(a.By + a.Top.Y(i * a.W / 2), b.By + b.Top.Y(j * b.W / 2)); } }
    }
    // 从第 a 段到第 b 段往哪边走、走几段；中间断了返回 false
    static bool Path(LandState L, WallRun r, int a, int b, out int dir, out int n)
    {
        dir = 1; n = 0; if (a == b) return true; int N = r.H.Length; bool best = false; for (int s = -1; s <= 1; s += 2)
        {
            int c = r.Ring ? ((b - a) * s % N + N) % N : (b - a) * s; if (c <= 0 || best && c >= n) continue; bool ok = true; for (int k = 1; k < c && ok; k++) ok = Whole(L, r.H[((a + k * s) % N + N) % N]); if (ok) { best = true; dir = s; n = c; }
        }
        return best;
    }
    // 走道上 (x,z) → (X,Z) 有多远；走不通是 1e9
    public static float Dist(LandState L, int a, float x, float z, int b, float X, float Z)
    {
        var H = L.D.Houses; var r = H[a].Top.Run; if (r != H[b].Top.Run || !Path(L, r, H[a].Top.At, H[b].Top.At, out int s, out int n)) return 1e9f; float d = 0; int N = r.H.Length; for (int k = 0, at = H[a].Top.At; k < n; k++) { int to = ((at + s) % N + N) % N; Joint(H[r.H[at]], H[r.H[to]], out float jx, out float jz, out _); d += M0.Hyp(jx - x, jz - z); x = jx; z = jz; at = to; } return d + M0.Hyp(X - x, Z - z);
    }
    // 把沿墙顶的路加进 w。hi 是名下那一段（高度从它的房基算）
    static bool Along(LandState L, int hi, float x, float z, float X, float Z, RoomWalk w)
    {
        var H = L.D.Houses; int a = Near(L, hi, x, z), b = Near(L, hi, X, Z); var r = H[hi].Top.Run; if (!Path(L, r, H[a].Top.At, H[b].Top.At, out int s, out int n)) return false; float by = H[hi].By; int N = r.H.Length, at = H[a].Top.At;
        // 段里头有塌口的，只能在自己那半截里动
        if (!Clear(L, H[a], x, z, n > 0 ? H[r.H[((at + s) % N + N) % N]] : null, X, Z) || n > 0 && !Clear(L, H[b], X, Z, H[r.H[((H[b].Top.At - s) % N + N) % N]], x, z)) return false;
        for (int k = 0; k < n; k++) { int to = ((at + s) % N + N) % N; Joint(H[r.H[at]], H[r.H[to]], out float jx, out float jz, out float jy); w.Add(jx, jz, jy - by, 0, 0); at = to; } return true;
    }
    // 从这段里的一点到与 o 相接的那头（o 是 null 就到 (X,Z)），中间有没有塌口
    static bool Clear(LandState L, House h, float x, float z, House o, float X, float Z)
    {
        var d = L.Houses[h.I]; if (d == null) return true; if (d.Razed) return false; h.Local(x, z, out float a, out _); float b; if (o != null) { Joint(h, o, out float jx, out float jz, out _); h.Local(jx, jz, out b, out _); } else h.Local(X, Z, out b, out _); if (a > b) (a, b) = (b, a); int n = d.A.Length, i0 = Math.Clamp((int)((a / h.W + .5f) * n), 0, n - 1), i1 = Math.Clamp((int)((b / h.W + .5f) * n), 0, n - 1); for (int i = i0; i <= i1; i++) if (Gap(h, d, i)) return false; return true;
    }

    // ---- 台阶和云梯 ----
    const float FAR = 130;
    internal static void Gates(LandState L, HouseNow n)
    {
        var T = n.H; var H = L.D.Houses; var r = T.Top.Run; if (n.Gates.Count == 0) foreach (int q in r.H) { var h = H[q]; if (M0.Hyp(h.X - T.X, h.Z - T.Z) > FAR + 60) continue; for (int i = 0; i < h.Top.St.Length; i++) n.Gates.Add(Stair(L, T, h, h.Top.St[i])); }
        for (; n.Lad < L.Ladders.Count; n.Lad++) { var l = L.Ladders[n.Lad]; if (H[l.H].Top?.Run == r && M0.Hyp(H[l.H].X - T.X, H[l.H].Z - T.Z) < FAR) n.Gates.Add(Rung(L, T, H[l.H], l)); }
        foreach (var g in n.Gates) { var h = H[g.At]; var d = L.Houses[g.At]; T.World(g.Tx, g.Tz, out float x, out float z); g.Way = Dist(L, g.At, x, z, T.I, T.X, T.Z); g.Blocked = d != null && (d.Razed || g.K == 's' && !LandData.Stands(h, d.B, h.Top.St[0]) || !Sound(L, g.At, g.Uh)) || g.Way > FAR; }
    }
    static RoomGate Stair(LandState L, House T, House h, in WallStair s)
    {
        float d = MathF.Sign(s.U1 - s.U0), c = -h.D / 2 - s.W / 2; var g = new RoomGate { S = 2, K = 's', W = s.W, H = 2.2f, Open = true, At = h.I, Uh = s.U1 }; h.World(s.U1, c, out float x, out float z); g.Y = h.By + h.Top.Y(s.U1) - T.By; T.Local(x, z, out g.Sx, out g.Sz); Set(T, h, g, s.U0 - d * .9f, c, s.U0, c, s.U1 - d * .5f, h.Top.Zi + .5f); return g;
    }
    static RoomGate Rung(LandState L, House T, House h, in Ladder l)
    {
        float e = l.Side, edge = h.D / 2, top = h.Top.Y(l.U), o = MathF.Max(1.2f, top * .28f); var g = new RoomGate { S = e > 0 ? 0 : 2, K = 'l', W = .5f, H = 2, Open = true, At = h.I, Uh = l.U, Q = l.T }; h.World(l.U, e * (edge - .1f), out float x, out float z); g.Y = h.By + top + (e > 0 ? h.Top.Par : h.Top.ParIn) * .8f - T.By; T.Local(x, z, out g.Sx, out g.Sz); Set(T, h, g, l.U, e * (edge + o + .7f), l.U, e * (edge + o), l.U, e > 0 ? h.Top.Zo - .5f : h.Top.Zi + .5f); return g;
    }
    // O 脚下、M 第一级、I 上去以后站的地方：换成名下那一段的坐标
    static void Set(House T, House h, RoomGate g, float ou, float ov, float mu, float mv, float iu, float iv)
    {
        h.World(ou, ov, out float x, out float z); T.Local(x, z, out g.Ox, out g.Oz); h.World(mu, mv, out x, out z); T.Local(x, z, out g.Mx, out g.Mz); h.World(iu, iv, out x, out z); T.Local(x, z, out g.Ix, out g.Iz); g.Tx = g.Ix; g.Tz = g.Iz; float dx = g.Ox - g.Mx, dz = g.Oz - g.Mz, l = MathF.Max(.01f, M0.Hyp(dx, dz)); g.Nx = dx / l; g.Nz = dz / l;
    }
    // 人在墙的哪一侧：1 外 −1 里
    public static int Side(LandState L, int hi, float x, float z) { var h = L.D.Houses[Near(L, hi, x, z)]; h.Local(x, z, out _, out float b); return b > 0 ? 1 : -1; }
    internal static RoomGate Entry(LandState L, HouseNow n, float x, float z, bool storm, out float cost, RoomGate not)
    {
        int s = Side(L, n.H.I, x, z); RoomGate r = null; cost = 1e9f; foreach (var g in n.Gates) { if (g.Blocked || g == not || g.K == 'l' && !storm) continue; n.H.World(g.Ox, g.Oz, out float X, out float Z); float c = M0.Hyp(X - x, Z - z) + g.Way * (storm ? .35f : .7f) + (Side1(L, g) != s ? 90 : 0); if (c < cost) { cost = c; r = g; } } return r;
    }
    static int Side1(LandState L, RoomGate g) => g.K == 'l' && g.S == 0 ? 1 : -1;
    internal static void Stack(HouseNow n, RoomGate g, int k, out float x, out float z) { float o = .9f * (k / 2 + 1), v = (k % 2 == 1 ? .5f : -.5f) * (g.K == 'l' ? 2.4f : 1.3f); n.H.World(g.Ox + g.Nx * o + g.Nz * v, g.Oz + g.Nz * o - g.Nx * v, out x, out z); }

    static float Ground(LandState L, House h, float x, float z) => L.Y(x, z) - h.By;
    // 上墙：从台阶脚下到 (X,Z)
    internal static bool In(LandState L, HouseNow n, RoomGate g, float X, float Z, float Fl, RoomWalk w)
    {
        w.Clear(n.H.I); var h = n.H; h.World(g.Mx, g.Mz, out float x, out float z); w.Add(x, z, MathF.Max(0, Ground(L, h, x, z)), -1, 1); Climb(h, g, true, w); h.World(g.Ix, g.Iz, out x, out z); w.Add(x, z, Walls.Fl(L, h.I, x, z), 0, 0); if (!Along(L, h.I, x, z, X, Z, w)) return false; w.Add(X, Z, Fl, 0, 0); return true;
    }
    static void Climb(House h, RoomGate g, bool up, RoomWalk w) { h.World(g.Sx, g.Sz, out float x, out float z); w.Add(x, z, g.Y, RoomWalk.Off, g.K == 'l' ? 5 : 3); _ = up; }
    internal static bool Inside(LandState L, HouseNow n, float x, float z, float fl, float X, float Z, float Fl, RoomWalk w)
    {
        w.Clear(n.H.I); if (!Landing(L, n, ref x, ref z, fl, w) || !Along(L, n.H.I, x, z, X, Z, w)) return false; w.Add(X, Z, Fl, 0, 0); return true;
    }
    // 正在台阶、梯子当中：先上到头
    static bool Landing(LandState L, HouseNow n, ref float x, ref float z, float fl, RoomWalk w)
    {
        if (Under(L, n.H.I, x, z, -.35f) >= 0 && MathF.Abs(fl - Walls.Fl(L, n.H.I, x, z)) < .9f) return true; n.H.Local(x, z, out float a, out float b); RoomGate r = null; float bd = 6; foreach (var g in n.Gates) { float d = Seg(a, b, g.Mx, g.Mz, g.Sx, g.Sz); if (d < bd) { bd = d; r = g; } } if (r == null) return false; Climb(n.H, r, true, w); n.H.World(r.Ix, r.Iz, out x, out z); w.Add(x, z, Walls.Fl(L, n.H.I, x, z), 0, 0); return true;
    }
    static float Seg(float x, float z, float x0, float z0, float x1, float z1) { float dx = x1 - x0, dz = z1 - z0, l = dx * dx + dz * dz, t = l < 1e-6f ? 0 : Math.Clamp(((x - x0) * dx + (z - z0) * dz) / l, 0, 1); return M0.Hyp(x - x0 - t * dx, z - z0 - t * dz); }
    // 下墙，往 (gx,gz) 去。溃逃时云梯也能下
    internal static RoomGate Leave(LandState L, HouseNow n, float x, float z, float fl, float gx, float gz, bool rout, RoomWalk w)
    {
        w.Clear(n.H.I); var H = L.D.Houses; RoomGate best = null; float bs = 1e9f; int a = Near(L, n.H.I, x, z), s = Side(L, n.H.I, gx, gz); foreach (var g in n.Gates) { if (g.Blocked || g.K == 'l' && !rout) continue; n.H.World(g.Ix, g.Iz, out float ix, out float iz); float d = Dist(L, a, x, z, g.At, ix, iz); if (d > 1e8f) continue; n.H.World(g.Ox, g.Oz, out float X, out float Z); d += M0.Hyp(X - gx, Z - gz) * .7f + (Side1(L, g) != s ? 60 : 0); if (d < bs) { bs = d; best = g; } }
        if (best == null || !Landing(L, n, ref x, ref z, fl, w)) return Rope(L, n, a, x, z, s, w); n.H.World(best.Ix, best.Iz, out float px, out float pz); if (!Along(L, n.H.I, x, z, px, pz, w)) return Rope(L, n, a, x, z, s, w); w.Add(px, pz, Walls.Fl(L, n.H.I, px, pz), 0, 0); Climb(n.H, best, false, w); n.H.World(best.Mx, best.Mz, out px, out pz); w.Add(px, pz, MathF.Max(0, Ground(L, n.H, px, pz)), -2, best.K == 'l' ? 5 : 3); n.H.World(best.Ox, best.Oz, out px, out pz); w.Add(px, pz, Ground(L, n.H, px, pz), -1, 4); return best;
    }

    // 台阶断了、没有梯子：翻过垛墙，攀着绳子、断口下去
    static RoomGate Rope(LandState L, HouseNow n, int k, float x, float z, int s, RoomWalk w)
    {
        w.Clear(n.H.I); var h = L.D.Houses[k]; h.Local(x, z, out float a, out _); float e = h.D / 2; h.World(a, s * (e + .15f), out float X, out float Z); w.Add(X, Z, h.By + h.Top.Y(a) - n.H.By, RoomWalk.Off, 5); h.World(a, s * (e + .75f), out X, out Z); w.Add(X, Z, Ground(L, n.H, X, Z), -1, 5); return new RoomGate { K = 'l', At = k, Open = true, H = 2, W = .5f };
    }
    // 墙脚下离 (x,z) 近、离那一段也不远的一处，off 米开外；x,z 在哪一侧就在哪一侧。返回是哪一段
    public static int Foot(LandState L, int hi, float x, float z, float off, out float gx, out float gz)
    {
        var H = L.D.Houses; var T = H[hi]; int k = hi; float bd = 1e9f; foreach (int q in T.Top.Run.H) { var h = H[q]; float far = M0.Hyp(h.X - T.X, h.Z - T.Z); if (far > 45 || h.K == "gate") continue; float d = M0.Hyp(h.X - x, h.Z - z) + far * 1.2f; if (d < bd) { bd = d; k = q; } }
        var b = H[k]; b.Local(x, z, out float u, out float v); int s = v > 0 ? 1 : -1; u = Math.Clamp(u, -b.W / 2 + 1, b.W / 2 - 1); if (s > 0 && b.Top.Bz > 0 && MathF.Abs(u) < WallTop.BW + 1.2f) u = (u < 0 ? -1 : 1) * (WallTop.BW + 1.2f); b.World(u, s * (b.D / 2 + off), out gx, out gz); return k;
    }

    // ---- 谁站哪儿 ----
    // 整队人在墙上排开：从名下那一段往两边，垛墙后头一排，人多了再站第二、第三排，里侧留一条走道。返回站得下几个
    public static int Fit(LandState L, int hi) => Man(null, null, hi, 0, 0, 0, null, L);                                // 这一段和两边够得着的地方一共站得下几个
    internal static int Man(Battle B, Unit u, int hi, float tx, float tz, int n, List<Berth> o, LandState L = null)
    {
        o?.Clear(); List<(float x, float z)> taken = []; L ??= B.L; var H = L.D.Houses; var T = H[hi]; var r = T.Top.Run; int N = r.H.Length, cnt = 0; const float step = .82f, rank = .85f, reach = 62; float ny = T.S * tx + T.C * tz; int e = ny < -.25f ? -1 : 1, rows = Math.Clamp((int)((T.Top.Zo - T.Top.Zi - 1f) / rank), 1, 3);
        List<(float s, float x, float z, float fl, float dir, float nx, float nz)> S = []; for (int s = 1; s >= -1; s -= 2)
        {
            float at = s > 0 ? step / 2 : -step / 2; int k = T.Top.At; var h = T; bool fwd = s > 0; float far = 0; for (int q = 0; q < N; q++)
            {   // fwd：沿本段 +x 走
                if (!Whole(L, h.I)) break; float a0 = q == 0 ? at : fwd ? -h.W / 2 + step / 2 : h.W / 2 - step / 2; for (float a = a0; MathF.Abs(a) <= h.W / 2 - .1f && MathF.Abs(far) < reach; a += fwd ? step : -step, far += step)
                { float b = e > 0 ? h.Top.Zo - .36f : h.Top.Zi + .36f; h.World(a, b, out float x, out float z); float nx = h.S * e, nz = h.C * e; bool bad = !h.Top.Free(a, b); foreach (var st in h.Top.St) if (e < 0 && MathF.Abs(a - st.U1) < 1.4f) bad = true; if (!bad) S.Add((far, x, z, h.By + h.Top.Y(a) - T.By, MathF.Atan2(nx, nz), nx, nz)); }
                if (far >= reach) break; int to = q == 0 ? Step(H, r, k, h, fwd) : Next(H, r, k, h, fwd); if (to < 0 || to == T.Top.At) break; var p = H[r.H[to]]; fwd = End0(h, p, fwd); h = p; k = to;
            }
        }
        S.Sort((a, b) => a.s.CompareTo(b.s)); if (o == null) return S.Count * rows; int R = Math.Clamp((n + S.Count - 1) / Math.Max(1, S.Count), 1, rows); foreach (var v in B.Units) if (v != u && v.N > 0 && v.Brain is FormBrain f && f.House >= 0 && L.Same(f.House, hi)) f.Held(taken); int m = (n + R - 1) / R + taken.Count; for (int q = 0; q < R; q++)
            for (int i = 0; i < S.Count && i < m && cnt < n; i++) { var v = S[i]; float x = v.x - v.nx * rank * q, z = v.z - v.nz * rank * q; bool bad = false; foreach (var (X, Z) in taken) if (MathF.Abs(X - x) + MathF.Abs(Z - z) < .7f) { bad = true; break; } if (bad) continue; o.Add(new Berth(x, z, v.fl, v.dir, 0, -1 - q)); cnt++; }
        return cnt;                                                                           // Berth.Slot 记第几排：−1 贴着垛墙，−2、−3 在后头
    }
    static int Step(House[] H, WallRun r, int k, House h, bool fwd) => Next(H, r, k, h, fwd);
    // 从 h 的这一头出去是哪一段
    static int Next(House[] H, WallRun r, int k, House h, bool fwd)
    {
        h.World(fwd ? h.W / 2 : -h.W / 2, 0, out float x, out float z); int N = r.H.Length, best = -1; float bd = 9; for (int s = -1; s <= 1; s += 2) { int i = k + s; if (r.Ring) i = (i + N) % N; else if (i < 0 || i >= N) continue; var p = H[r.H[i]]; for (int e = -1; e <= 1; e += 2) { p.World(e * p.W / 2, 0, out float X, out float Z); float d = M0.Hyp(X - x, Z - z); if (d < bd) { bd = d; best = i; } } } return best;
    }
    // 进了下一段以后是不是沿它的 +x 走
    static bool End0(House h, House p, bool fwd) { h.World(fwd ? h.W / 2 : -h.W / 2, 0, out float x, out float z); p.World(-p.W / 2, 0, out float X, out float Z); p.World(p.W / 2, 0, out float X1, out float Z1); return M0.Hyp(X - x, Z - z) < M0.Hyp(X1 - x, Z1 - z); }

    // 墙上离他最近的敌人，走得到的
    internal static int Foe(Battle B, Unit u, int i, float r = 48)
    {
        var M = B.M; var L = B.L; int b = -1; float bd = r; foreach (int j in B.Grid.Around(M.X[i], M.Z[i], r)) { if (M.Alive[j] != 1 || !L.Same(M.In[i], M.In[j]) || !B.Foe(u, B.Units[M.Un[j]])) continue; float d = M0.Hyp(M.X[j] - M.X[i], M.Z[j] - M.Z[i]); if (d < bd) { bd = d; b = j; } } return b;
    }

    // ---- 攻城的架云梯（串行）----
    // 在离 (x,z) 最近的外墙脚架一架；离别的梯子至少 2.6 米。架不成返回 false
    public static bool Raise(Battle b, int hi, float x, float z)
    {
        var L = b.L; var H = L.D.Houses; int k = Foot(L, hi, x, z, 2, out float fx, out float fz); float carry = M0.Hyp(fx - x, fz - z) / 2.6f; var h = H[k]; if (h.K == "gate" || !Whole(L, k) || h.H > 12.5f || L.Ladders.Count > 160) return false; h.Local(x, z, out float a, out float v); int s = v > 0 ? 1 : -1; for (int q = 0; q < 9; q++)
        {
            float u = Math.Clamp(a + (q % 2 == 1 ? 1 : -1) * (q + 1) / 2 * 2.7f, -h.W / 2 + .7f, h.W / 2 - .7f); if (s > 0 && h.Top.Bz > 0 && MathF.Abs(u) < WallTop.BW + .7f || s < 0 && h.Top.St.Length > 0 && MathF.Abs(u) < h.W) continue; bool bad = false; foreach (var l in L.Ladders) if (l.H == k && l.Side == s && MathF.Abs(l.U - u) < 2.6f) { bad = true; break; } if (bad) continue;
            float o = h.D / 2 + MathF.Max(1.2f, h.Top.Y(u) * .28f) + .7f; h.World(u, s * o, out float X, out float Z); if (L.Wet(X, Z) || L.InBox(X, Z, .2f) >= 0) continue; L.Say(b, new Ev { T = EvT.Ladder, A = k, B = s, F = u, G = b.T + UP + carry, P = new(X, L.Y(X, Z), Z) }); return true;
        }
        return false;
    }

    // ---- 墙塌了（串行）----
    // 脚下空了的人摔下去；名下那一段断了的改记到他站着的、走得通的那一段
    internal static void Shed(Battle b, int hi, int man, int unit, byte fac)
    {
        var L = b.L; var M = b.M; var H = L.D.Houses; for (int i = 0; i < M.N; i++)
        {
            int h = M.In[i]; if (h < 0 || !L.Same(h, hi)) continue; if (M.Alive[i] == 0) { if (M.DeadT[i] >= 0 && M.St[i] == Do.Dead && Under(L, h, M.X[i], M.Z[i], -.3f) < 0 && Flight(L, h, M.X[i], M.Z[i]) is var k0 && (k0 < 0 || L.Razed(k0))) L.Tumble(b, i); continue; } float x = M.X[i], z = M.Z[i]; bool stair = M.Rm[i] < 0; H[hi].Local(x, z, out float a, out float c); bool here = MathF.Abs(a) < H[hi].W / 2 + .3f && c > -H[hi].D / 2 - 2 && c < H[hi].D / 2 + H[hi].Top.Bz + 1.5f;
            if (here && (!Sound(L, hi, a) || stair && L.Razed(hi))) { float y = M.Y[i]; Down(b, i); float drop = MathF.Max(0, y - L.Y(x, z)) * .7f; var r = b.Rng(i, Use.House, 1); float p = Math.Clamp(drop * .07f, .05f, .6f); if (r.P(p)) b.Hurt(i, r.P(.35f) ? Outcome.Dead : Outcome.Disabled, Cause.Collapse, man, unit, fac, H[hi].X, H[hi].Z); else if (r.P(.7f)) b.Hurt(i, Outcome.Stunned, Cause.Collapse, man, unit, fac, H[hi].X, H[hi].Z); continue; }
            if (h == hi && !Whole(L, hi)) { int k = -1; float bd = 40; foreach (int q in H[hi].Top.Run.H) { if (q == hi || !Whole(L, q)) continue; float d = M0.Hyp(H[q].X - x, H[q].Z - z); if (d < bd) { bd = d; k = q; } } if (k < 0) { Down(b, i); continue; } M.Fl[i] += H[h].By - H[k].By; M.In[i] = (short)k; }
        }
    }
    // (x,z) 在这条墙哪一段的台阶上，不在台阶上是 −1
    static int Flight(LandState L, int hi, float x, float z) { var H = L.D.Houses; foreach (int q in H[hi].Top.Run.H) { var h = H[q]; if (h.Top.St.Length == 0 || M0.Hyp(h.X - x, h.Z - z) > h.R + 12) continue; h.Local(x, z, out float a, out float c); foreach (var s in h.Top.St) if (c < -h.D / 2 + .3f && c > -h.D / 2 - s.W - .3f && a > MathF.Min(s.U0, s.U1) - .5f && a < MathF.Max(s.U0, s.U1) + .5f) return q; } return -1; }
    // 有人死了：死在梯子上、半空里的要掉下去
    internal static void Slain(Battle b, int i) { var M = b.M; if (M.Rm[i] < 0 && Under(b.L, M.In[i], M.X[i], M.Z[i], -.1f) < 0 && Flight(b.L, M.In[i], M.X[i], M.Z[i]) < 0) b.L.Tumble(b, i); }
    static void Down(Battle b, int i) { var M = b.M; M.In[i] = M.Rm[i] = -1; M.Fl[i] = 0; M.Y[i] = b.L.Y(M.X[i], M.Z[i]); }
}
