using System;
using System.Collections.Generic;

namespace Era.Sim;

// 屋里怎么走、站哪儿、看得见什么。坐标约定：X Z 是世界坐标；Fl 是脚比房基（House.By）高多少，和 M.Fl 一样；房间号就是 RoomPlan.Rm 的下标，−1 是在门槛上。
// 平面图是死的（RoomPlan），这一仗里变的东西在 HouseNow。除了标着“串行”的，都能多线程同时调用

// 一个口子：门、炸开的洞、只能翻的窗户。O 门外站点，M 门槛，I 门里站点，都是房屋坐标
public sealed class RoomGate
{
    public int S, F, R; public char K; public float U, W, H, Nx, Nz, Ix, Iz, Ox, Oz, Mx, Mz, Y;     // S 墙面 F 楼层 R 通哪间 K d门 h洞 w窗；U 沿墙的位置；Y 窗台比房基高多少；Nx Nz 朝外
    public bool Blocked, Open, Bar; public float Kt, Q;                                         // 外头被堵死；门开着；从里头顶上了；撞门撞到什么时候；下一个人什么时候能过
    public int At = -1; public float Sx, Sz, Tx, Tz, Uh, Way;                                    // 城墙的台阶 K=s、云梯 K=l：在哪一段、上口（房屋坐标，高度是 Y）、落脚点、沿那段墙的位置、沿墙顶到本段当中有多远
}
public struct RoomStairs { public int R; public float X, Z0, Z1, W; public int Sd, Dn; }            // 楼梯：R 底层哪间，靠 X 这一侧，从 Z0（下口）到 Z1（上口）

// 一座房子这一仗里的情形
public sealed class HouseNow
{
    internal LandState L; public readonly House H; public readonly RoomPlan P; public readonly List<RoomGate> Gates = []; public readonly RoomStairs[] St; public readonly int Nr;
    public int[] Cnt = [], Tot = []; public float[] Cl = []; public int Side = -1; public bool Both; public float Since, Hot = -99, Cens = -1; internal float Void = -1; internal int Holes = -1, Ver = -1, Lad; // Cnt[阵营·Nr+房间]、Tot[阵营]：半秒数一遍；Cl 哪一方什么时候清过这间；Side 谁占着，−1 没人；Both 两边都有人；Void 从什么时候起一个人都没有
    public HouseNow(House h, RoomStairs[] st) { H = h; P = h.Rooms; St = st; Nr = P.Rm.Length; }
    public int In(int fac, int room) => fac * Nr + room < Cnt.Length ? Cnt[fac * Nr + room] : 0;
    public int Foes(Battle b, int fac, int room = -1) { int n = 0; for (int f = 0; f < Tot.Length; f++) if (b.Foe((byte)fac, (byte)f)) n += room < 0 ? Tot[f] : Cnt[f * Nr + room]; return n; }
}

// 一个人在屋里走的一串点。对象可以反复用，不再分配
public struct RoomHop { public float X, Z, Fl; public short Room; public byte Kind; }                // Room：到了这一点算进了哪间，−1 在门槛上，−2 不变，RoomWalk.Off 一动身就离开了墙顶；Kind 0 平地 1 门槛 2 翻窗 3 楼梯 4 门外 5 云梯
public sealed class RoomWalk
{
    public RoomHop[] H = new RoomHop[16]; public int N, I, House = -1; public bool Done => I >= N; public ref RoomHop Next => ref H[I];
    public void Clear(int house) { N = I = 0; House = house; }
    public void Add(float x, float z, float fl, int room, int kind) { if (N == H.Length) Array.Resize(ref H, N * 2); H[N++] = new RoomHop { X = x, Z = z, Fl = fl, Room = (short)room, Kind = (byte)kind }; }
    // 下一段最多走多快（米/秒）：楼梯上 1.5 下 1.7，翻窗 .75
    public float Limit(float fl) { if (Done) return 0; ref var h = ref H[I]; float d = h.Fl - fl; return h.Kind == 2 ? .75f : h.Kind == 5 && MathF.Abs(d) > .1f ? Walls.LAD * Ramp(h, d) : h.Kind == 3 && MathF.Abs(d) > .3f ? d > 0 ? 1.5f : 1.72f : 9; }
    public const int Off = -3; static float Ramp(in RoomHop h, float d) => .42f;                                            // 梯子陡：水平挪一点就是一大截高
    // 走 s 米。返回 false：走完了
    public bool Go(ref float x, ref float z, ref float fl, ref short room, float s)
    {
        while (I < N)
        {
            ref var h = ref H[I]; if (h.Room == Off) room = -1; float dx = h.X - x, dz = h.Z - z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > s + .03f) { x += dx / d * s; z += dz / d * s; fl += (h.Fl - fl) * (s / d); return true; }
            x = h.X; z = h.Z; fl = h.Fl; if (h.Room >= 0) room = h.Room; else if (h.Kind is 1 or 2 or 4) room = -1; s = MathF.Max(0, s - d); I++; if (s <= 0) break;
        }
        return I < N;
    }
}
// 驻守时一个人站的地方。Slot 是掩体号，−1 是站在屋当中
public readonly record struct Berth(float X, float Z, float Fl, float Dir, int Room, int Slot);

public sealed partial class LandState
{
    HouseNow[] _now; public readonly List<HouseNow> Lived = [];                                  // 进过人的房子（串行阶段用）
    // 这座房子的情形；没有房间（塌了、不能进）返回 null
    public HouseNow Now(int h)
    {
        if (h < 0 || h >= D.Houses.Length || !Rooms.Livable(this, h)) return null; if (_now == null) System.Threading.Interlocked.CompareExchange(ref _now, new HouseNow[D.Houses.Length], null); var o = System.Threading.Volatile.Read(ref _now[h]); if (o != null) return o;
        var n = Rooms.Make(this, h); return System.Threading.Interlocked.CompareExchange(ref _now[h], n, null) ?? n;
    }
    internal ReadOnlySpan<HouseNow> Asked => _now;                                               // 问过情形的房子，没问过的是 null
}

public static class Rooms
{
    // ---- 基本 ----
    public static bool Livable(LandState L, int h) { var o = L.D.Houses[h]; return o.Rooms != null && !o.Ruined && L.Houses[h]?.Razed != true && (o.Top == null || Walls.Whole(L, h)); }
    public static float Y(House h, float fl) => h.By + fl;                                      // 脚底的绝对高度
    // (x,z) 在哪座能进的房子里，m 是放宽多少米；没有返回 −1
    public static int At(LandState L, float x, float z, float m = 0) { foreach (int i in L.BoxesAt(x, z)) { var b = L.Boxes[i]; if (b.Hs.Length == 0 || !b.Has(x, z, m)) continue; foreach (int h in b.Hs) { if (h < 0 || !Livable(L, h)) continue; var o = L.D.Houses[h]; float e = o.Top != null ? -.3f : m; o.Local(x, z, out float a, out float c); if (MathF.Abs(a) < o.W / 2 + e && MathF.Abs(c) < o.D / 2 + e) return h; } } return -1; } // 站在城墙根下不算上了墙
    public static int Floor(RoomPlan p, float fl) { int f = 0; while (f < p.Fl.Length - 1 && fl > p.Fl[f + 1] - .6f) f++; return f; }
    // 房屋坐标 (a,b)、第 f 层是哪一间
    public static int RoomAt(RoomPlan p, int f, float a, float b) { int r = -1; float bd = 1e9f; foreach (var q in p.Rm) { if (q.F != f) continue; float d = MathF.Max(0, MathF.Max(q.X0 - a, a - q.X1)) + MathF.Max(0, MathF.Max(q.Z0 - b, b - q.Z1)); if (d < bd) { bd = d; r = q.Id; } } return r; }
    static void E(RoomPlan p, int s, float u, float o, out float x, out float z) { switch (s) { case 0: x = u; z = p.D / 2 - o; break; case 1: x = p.W / 2 - o; z = u; break; case 2: x = u; z = -p.D / 2 + o; break; default: x = -p.W / 2 + o; z = u; break; } }
    static void Turn(House h, float a, float b, out float x, out float z) { x = h.C * a + h.S * b; z = -h.S * a + h.C * b; }

    // ---- 口子 ----
    static RoomGate Hole(RoomPlan p, char k, int s, float u, float w, float ht, int f = 0, float y = 0)
    {
        var g = new RoomGate { S = s, U = u, W = w, H = ht, K = k, F = f, Y = y, Nx = s == 1 ? 1 : s == 3 ? -1 : 0, Nz = s == 0 ? 1 : s == 2 ? -1 : 0, Open = k != 'd' }; E(p, s, u, p.T + .62f, out g.Ix, out g.Iz); E(p, s, u, -.85f - ((s & 1) == 1 ? p.Sx : p.Sz), out g.Ox, out g.Oz); E(p, s, u, p.T * .5f, out g.Mx, out g.Mz);
        g.Ix = Math.Clamp(g.Ix, -p.Ix + .5f, p.Ix - .5f); g.Iz = Math.Clamp(g.Iz, -p.Iz + .5f, p.Iz - .5f); g.R = RoomAt(p, f, g.Ix, g.Iz); return g;
    }
    // 门外站得住人吗：没有别的房子、水堵着
    static bool Usable(LandState L, House h, RoomGate g)
    {
        h.World(g.Ox, g.Oz, out float x, out float z); h.World(g.Ox + g.Nx * 2.2f, g.Oz + g.Nz * 2.2f, out float x1, out float z1); if (L.Wet(x1, z1)) return false;
        foreach (int i in L.BoxesAt(x, z)) { var b = L.Boxes[i]; if (b.Lo <= 0 && !b.Thin && Array.IndexOf(b.Hs, h.I) < 0 && b.Has(x, z, .3f)) return false; } return L.InBox(x1, z1) < 0;
    }
    internal static HouseNow Make(LandState L, int hi)
    {
        var h = L.D.Houses[hi]; var p = h.Rooms; var st = new RoomStairs[p.Stairs.Length]; for (int i = 0; i < st.Length; i++) { var j = p.Stairs[i].Raw; float G(string k, float d = 0) => j.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetSingle() : d; st[i] = new RoomStairs { R = (int)G("r"), X = G("x"), Z0 = G("z0"), Z1 = G("z1"), W = G("w", .86f), Sd = (int)G("sd", 1), Dn = (int)G("dn", 1) }; }
        var n = new HouseNow(h, st) { L = L }; foreach (var e in p.Exts) { var g = Hole(p, e.K, e.S, e.U, e.W, e.H, e.F); g.Blocked = !Usable(L, h, g); n.Gates.Add(g); } Refresh(L, n); return n;
    }
    // 门全堵死了就翻窗，最多用三扇
    static void Windows(LandState L, HouseNow n) { foreach (var g in n.Gates) if (!g.Blocked || g.K == 'w') return; int k = 0; foreach (var w in n.P.Wins) { if (w.F != 0) continue; var g = Hole(n.P, 'w', w.S, w.U, .9f, 1.2f, 0, w.Y); if (!Usable(L, n.H, g)) continue; n.Gates.Add(g); if (++k == 3) return; } }
    // 墙板倒了就多一个洞；外头的房子塌了，堵着的门可能又通了（串行）
    public static void Refresh(LandState L, HouseNow n)
    {
        var h = n.H; var p = n.P; var u = L.Houses[h.I]; int fell = 0; if (h.Top != null) { if (n.Ver != L.Version || n.Lad != L.Ladders.Count) { n.Ver = L.Version; Walls.Gates(L, n); } return; } if (u != null) foreach (var k in u.K) foreach (float v in k) if (v <= 0) fell++; if (n.Ver == L.Version && fell == n.Holes) return; n.Ver = L.Version;      // 倒一块墙板不一定动盒子，Version 不一定变，所以墙板要自己数
        if (fell != n.Holes) { n.Holes = fell; for (int s = 0; s < 4 && fell > 0; s++) { var k = u.K[s]; float len = HouseHurt.Len(h, s); for (int i = 0; i < k.Length; i++) { if (k[i] > 0 || n.Gates.Count >= 14) continue; float a = Math.Clamp(((i + .5f) / k.Length - .5f) * len, -len / 2 + .9f, len / 2 - .9f); bool has = false; foreach (var g in n.Gates) if (g.K == 'h' && g.S == s && MathF.Abs(g.U - a) < 1.3f) { has = true; break; } if (!has) n.Gates.Add(Hole(p, 'h', s, a, MathF.Max(1.2f, len / k.Length * .8f), 2.2f)); } } }
        foreach (var g in n.Gates) g.Blocked = !Usable(L, h, g); Windows(L, n);
    }
    // 从外头 (x,z) 去这座房子走哪个口子。(tx,tz) 是敌人的方向（单位向量，没有就给 0,0），迎着敌人的门不好；storm 是强攻；not 不要这一个。cost 是要多走的路
    public static RoomGate Entry(HouseNow n, float x, float z, float tx, float tz, bool storm, out float cost, RoomGate not = null)
    {
        if (n.H.Top != null) return Walls.Entry(n.L, n, x, z, storm, out cost, not); n.H.Local(x, z, out float a, out float b); RoomGate r = null; cost = 1e9f; foreach (var g in n.Gates) { if (g.Blocked || g == not) continue; float dx = a - g.Ox, dz = b - g.Oz, c = M0.Hyp(dx, dz) + (dx * g.Nx + dz * g.Nz < -1 ? n.H.R * .9f : 0) + (g.K == 'w' ? 7 : 0) + (storm ? (g.K == 'h' ? -6 : 0) + (g.Bar ? 4 : 0) : 0); Turn(n.H, g.Nx, g.Nz, out float nx, out float nz); c += MathF.Max(0, nx * tx + nz * tz) * (storm ? 6 : 9); if (c < cost) { cost = c; r = g; } } return r;
    }
    // 门外站点（世界坐标），off 再往外退几米：排队、下令寻路用
    public static void Out(House h, RoomGate g, float off, out float x, out float z) => h.World(g.Ox + g.Nx * off, g.Oz + g.Nz * off, out x, out z);
    // 第 k 个人贴在门边墙根的位置：两边轮着站（世界坐标）
    public static void Stack(HouseNow n, RoomGate g, int k, out float x, out float z) { if (n.H.Top != null) { Walls.Stack(n, g, k, out x, out z); return; } E(n.P, g.S, g.U + (k % 2 == 1 ? 1 : -1) * (g.W / 2 + .6f + .78f * (k / 2)), -.56f - ((g.S & 1) == 1 ? n.P.Sx : n.P.Sz), out float a, out float b); n.H.World(a, b, out x, out z); }
    // 轮到我过门了吗（串行）。enemy：门是敌人关的，要撞。gap 是人和人隔几秒
    public static bool Admit(RoomGate g, float t, bool enemy, float gap = 0) { if (!g.Open) { if (g.Kt <= 0) g.Kt = t + (g.Bar && enemy ? 1.6f : .5f); if (t < g.Kt) return false; g.Open = true; g.Bar = false; g.Kt = 0; } if (t < g.Q) return false; g.Q = t + (g.K == 'l' ? 1.7f : gap > 0 ? gap : g.W > 1.8f ? .28f : .5f); return true; }

    // ---- 房间到房间 ----
    // 经过哪些门：链路号写进 path（from 间的第几个邻接），返回几段；走不通 −1。bad(房间) 是额外的路程，≥1e9 不能走，可以为 null
    public static int Way(RoomPlan p, int a, int b, Func<int, float> bad, Span<int> path, out float len)
    {
        len = 0; if (a == b) return 0; int n = p.Rm.Length; Span<float> D = n <= 128 ? stackalloc float[n] : new float[n]; Span<int> F = n <= 128 ? stackalloc int[n] : new int[n], G = n <= 128 ? stackalloc int[n] : new int[n]; Span<bool> done = n <= 128 ? stackalloc bool[n] : new bool[n]; D.Fill(1e9f); F.Fill(-1); done.Clear(); D[a] = 0;
        while (true)
        {
            int q = -1; float m = 1e8f; for (int i = 0; i < n; i++) if (!done[i] && D[i] < m) { m = D[i]; q = i; } if (q < 0 || q == b) break; done[q] = true; var r = p.Rm[q]; float cx = (r.X0 + r.X1) / 2, cz = (r.Z0 + r.Z1) / 2;
            for (int k = 0; k < r.Nb.Length; k++) { var e = r.Nb[k]; var o = p.Rm[e.R]; float d = m + M0.Hyp(cx - (o.X0 + o.X1) / 2, cz - (o.Z0 + o.Z1) / 2) + (e.S != 0 ? 5 : .5f) + (bad != null && e.R != b ? bad(e.R) : 0); if (d < D[e.R]) { D[e.R] = d; F[e.R] = q; G[e.R] = k; } }
        }
        if (!(D[b] < 1e8f)) return -1; len = D[b]; int c = 0; for (int q = b; q != a; q = F[q]) c++; if (c > path.Length) return -1; for (int q = b, i = c - 1; q != a; q = F[q], i--) path[i] = G[q]; return c;
    }
    static bool Chain(HouseNow n, int a, int b, Func<int, float> bad, RoomWalk w)
    {
        Span<int> L = stackalloc int[64]; int c = Way(n.P, a, b, bad, L, out _); if (c < 0) return false; var r = n.P.Rm[a]; for (int i = 0; i < c; i++) { var e = r.Nb[L[i]]; var o = n.P.Rm[e.R]; int m = e.P.Length / 2; for (int k = 0; k < m; k++) { n.H.World(e.P[k * 2], e.P[k * 2 + 1], out float x, out float z); bool up = e.S != 0 && k >= 2; w.Add(x, z, k >= m / 2 ? o.Y : r.Y, k == m - 1 ? e.R : -2, up && k == 2 ? 3 : 0); } r = o; }
        return true;
    }
    // 楼梯走到一半改主意：先走完这一截
    static void Settle(HouseNow n, int room, float x, float z, float fl, RoomWalk w) { var r = n.P.Rm[room]; if (MathF.Abs(fl - r.Y) <= .9f || n.St.Length == 0) return; n.H.Local(x, z, out float a, out float b); RoomStairs s = n.St[0]; float bd = 1e9f; foreach (var q in n.St) { float d = MathF.Abs(q.X - a) + MathF.Max(0, MathF.Max(MathF.Min(q.Z0, q.Z1) - b, b - MathF.Max(q.Z0, q.Z1))); if (d < bd) { bd = d; s = q; } } n.H.World(s.X, fl > r.Y ? s.Z0 : s.Z1, out float X, out float Z); w.Add(X, Z, r.Y, room, 3); }
    // 屋里：从 (x,z,fl) 在 from 间，去 to 间的 (X,Z)，站高 Fl。走不通返回 false
    public static bool Inside(HouseNow n, int from, float x, float z, float fl, int to, float X, float Z, float Fl, RoomWalk w, Func<int, float> bad = null) { if (n.H.Top != null) return Walls.Inside(n.L, n, x, z, fl, X, Z, Fl, w); w.Clear(n.H.I); if (from < 0) from = RoomOf(n, x, z, fl); Settle(n, from, x, z, fl, w); if (!Chain(n, from, to, bad, w)) return false; w.Add(X, Z, Fl, to, 0); return true; }
    public static int RoomOf(HouseNow n, float x, float z, float fl) { n.H.Local(x, z, out float a, out float b); return RoomAt(n.P, Floor(n.P, fl), a, b); }
    static float Ground(LandState L, House h, float x, float z) => L.Y(x, z) - h.By;
    // 进门：从门外站点过门槛到 to 间的 (X,Z)。人要先走到门外站点（Out），等 Admit 放行
    public static bool In(LandState L, HouseNow n, RoomGate g, int to, float X, float Z, float Fl, RoomWalk w, Func<int, float> bad = null)
    {
        if (n.H.Top != null) return Walls.In(L, n, g, X, Z, Fl, w); w.Clear(n.H.I); var h = n.H; float y = n.P.Fl[g.F]; h.World(g.Ox, g.Oz, out float x, out float z); float gy = Ground(L, h, x, z); h.World(g.Mx, g.Mz, out x, out z); w.Add(x, z, g.K == 'w' ? g.Y - .12f : MathF.Max(y, gy * .4f), -1, g.K == 'w' ? 2 : 1); h.World(g.Ix, g.Iz, out x, out z); w.Add(x, z, y, g.R, g.K == 'w' ? 2 : 1);
        if (!Chain(n, g.R, to, bad, w)) return false; w.Add(X, Z, Fl, to, 0); return true;
    }
    // 出去，往 (gx,gz) 方向。hot(房间)：那间有没有敌人；rout 溃逃时二楼也跳窗。困在里头返回 null；jump 是从几楼跳的
    public static RoomGate Leave(LandState L, HouseNow n, int from, float x, float z, float fl, float gx, float gz, Func<int, bool> hot, bool rout, RoomWalk w, out int jump)
    {
        jump = 0; if (n.H.Top != null) return Walls.Leave(L, n, x, z, fl, gx, gz, rout, w); w.Clear(n.H.I); if (from < 0) from = RoomOf(n, x, z, fl); if (hot != null && hot(from) && !rout) return null; Func<int, float> bad = hot == null ? null : r => hot(r) ? 1e9f : 0; n.H.Local(gx, gz, out float a, out float b); RoomGate best = null; float bs = 1e9f; Span<int> T = stackalloc int[64]; bool foe = false;
        foreach (var g in n.Gates) { if (g.Blocked || hot != null && hot(g.R) && g.R != from) { foe |= !g.Blocked; continue; } if (Way(n.P, from, g.R, bad, T, out float len) < 0) continue; float dx = a - g.Ox, dz = b - g.Oz, c = len + M0.Hyp(dx, dz) * .7f + (dx * g.Nx + dz * g.Nz < 0 ? n.H.R * .6f : 0) + (g.K == 'w' ? 6 : 0); if (c < bs) { bs = c; best = g; } }
        if (best == null || rout || bs > 45 && foe) foreach (var q in n.P.Wins)
            {
                if (q.F > 1 || q.W < .6f && !q.Cut || hot != null && hot(q.R) && q.R != from || Way(n.P, from, q.R, bad, T, out float len) < 0) continue; float c = len + (q.F > 0 ? 14 : 5); if (c >= bs) continue; var g = Hole(n.P, 'w', q.S, q.U, .9f, 1.2f, q.F, q.Y); n.H.World(g.Ox, g.Oz, out float X, out float Z); if (L.InBox(X, Z) >= 0 || L.Wet(X, Z)) continue; bs = c; best = g; jump = q.F;
            }
        if (best == null) return null; Settle(n, from, x, z, fl, w); Chain(n, from, best.R, bad, w); float y = n.P.Fl[best.F]; n.H.World(best.Ix, best.Iz, out float px, out float pz); w.Add(px, pz, y, best.R, 0); n.H.World(best.Mx, best.Mz, out px, out pz); w.Add(px, pz, best.K == 'w' ? best.Y - .12f : y, -1, best.K == 'w' ? 2 : 1); n.H.World(best.Ox, best.Oz, out px, out pz); w.Add(px, pz, MathF.Max(0, Ground(L, n.H, px, pz)), -1, 4); return best;
    }

    // ---- 谁站哪个窗口 ----
    // 迎着 (tx,tz) 的几面多站人，别的面也留人；5 个人以上派人守门、守楼梯。好位置排前头，机枪手、狙击手先挑。gun：一门枪和它的人挨着站；floor 1 优先底层 2 优先楼上；bad(房间) 不想去的。写进 o，返回几个
    public static int Berths(LandState L, int house, float tx, float tz, int n, Func<int, bool> free, List<int> o, bool gun = false, int floor = 0, Func<int, bool> bad = null)
    {
        o.Clear(); var cv = L.Cover; var (a, b) = cv.Berths(house); int m = b - a; if (m <= 0 || n <= 0) return 0; var S = cv.S; Span<bool> used = m <= 512 ? stackalloc bool[m] : new bool[m]; for (int i = 0; i < m; i++) used[i] = S[a + i].Dead || free != null && !free(a + i); Span<int> F = stackalloc int[8], C = stackalloc int[4]; F.Clear(); C.Clear(); int posts = 0, want = gun ? 0 : n >= 9 ? 2 : n >= 5 ? 1 : 0, nf = L.D.Houses[house].Rooms.Fl.Length;
        for (int k = 0; k < n; k++)
        {
            int kd = gun && k > 0 ? 2 : posts < want && (k == 4 || k == 8) ? 1 : 0, best = -1; for (int e = 0; e < 3; e++)
            {
                int want1 = gun && k > 0 ? 2 - e : kd == 1 ? e == 0 ? 1 : e == 1 ? 0 : 2 : e; float bs = -1e8f; for (int i = 0; i < m; i++)
                {
                    if (used[i]) continue; ref var s = ref S[a + i]; int ty = s.Side >= 0 ? 0 : s.Side == -1 ? 1 : 2, f = s.Up; if (ty != want1) continue; float v;
                    if (gun && o.Count > 0) { ref var g = ref S[o[0]]; v = -M0.Hyp(s.X - g.X, s.Z - g.Z) * .3f - Math.Abs(f - g.Up) * 9; }
                    else if (ty == 0) { float d = MathF.Max(0, s.Nx * tx + s.Nz * tz); v = gun ? d * 4 + (f == 1 ? .6f : f * .2f) : (1 + 2.2f * d) / (1 + C[s.Side]) + (f == 1 ? .35f : f == 0 ? .2f : .1f - .12f * f) - F[f] * .05f; }
                    else v = ty == 1 ? (f == 0 ? 1 : .4f) - F[f] * .1f : (f == 0 ? .3f : .2f) - F[f] * .05f;
                    if (nf > 1 && (floor == 1 && f > 0 || floor == 2 && f == 0)) v -= 5; if (bad != null && bad(s.Room)) v -= 20; foreach (int q in o) { ref var g = ref S[q]; if (g.Up != f) continue; float dx = g.X - s.X, dz = g.Z - s.Z, d2 = dx * dx + dz * dz; if (d2 < 1.2f) v -= 3; else if (!gun && d2 < 4) v -= 1.6f; else if (!gun && d2 < 10) v -= .25f; }
                    if (v > bs) { bs = v; best = i; }
                }
                if (best >= 0 && bs > -4) break;
            }
            if (best < 0) break; used[best] = true; int id = a + best; o.Add(id); F[S[id].Up]++; if (S[id].Side == -1) posts++; else if (S[id].Side >= 0) C[S[id].Side]++;
        }
        return o.Count;
    }
    // 整队人马驻进去（古代的连队也用这个）：先占窗口和门口，多出来的人在各间排开站，每人 .75 米见方。装不下的返回少于 n 个
    public static int Garrison(LandState L, int house, float tx, float tz, int n, Func<int, bool> free, List<Berth> o)
    {
        o.Clear(); if (!Livable(L, house)) return 0; var S = L.Cover.S; var B = new List<int>(); Berths(L, house, tx, tz, n, free, B); var h = L.D.Houses[house]; var p = h.Rooms; foreach (int i in B) { ref var s = ref S[i]; o.Add(new Berth(s.X, s.Z, L.Cover.Floor(i), MathF.Atan2(s.Nx, s.Nz), s.Room, i)); }
        var N = L.Now(house); const float g = .75f; foreach (var r in p.Rm) // 靠墙的先站满，当中留一条走道
        {
            for (float a = r.X0 + .5f; a <= r.X1 - .45f && o.Count < n; a += g) for (float b = r.Z0 + .5f; b <= r.Z1 - .45f && o.Count < n; b += g)
                {
                    h.World(a, b, out float x, out float z); bool bad = false; foreach (var q in o) if (q.Room == r.Id && M0.Hyp(q.X - x, q.Z - z) < .62f) { bad = true; break; } if (bad) continue; foreach (var e in r.Nb) for (int k = 0; k < e.P.Length && !bad; k += 2) bad = M0.Hyp(e.P[k] - a, e.P[k + 1] - b) < .7f; foreach (var e in N.Gates) if (e.R == r.Id && e.K == 'd' && M0.Hyp(e.Ix - a, e.Iz - b) < 1) bad = true; foreach (var s in N.St) { var q = p.Rm[s.R]; if (q.I == r.I && q.J == r.J && MathF.Abs(s.X - a) < .8f && b > MathF.Min(s.Z0, s.Z1) - .5f && b < MathF.Max(s.Z0, s.Z1) + .5f) bad = true; }
                    if (!bad) o.Add(new Berth(x, z, r.Y, MathF.Atan2(tx, tz), r.Id, -1));
                }
        }
        return o.Count;
    }

    // ---- 看和打 ----
    // 哪些窗口对着 (x,z)（目标高 y，绝对高度）：能打到的写进 o，最正的在前
    public static int Facing(LandState L, int house, float x, float z, float y, List<int> o)
    {
        o.Clear(); var cv = L.Cover; var (a, b) = cv.Berths(house); for (int i = a; i < b; i++) if (cv.S[i].K == CovK.Win && !cv.S[i].Dead && Shot(L, i, x, z, y)) o.Add(i); var S = cv.S; o.Sort((p, q) => { float c = Cos(S[p], x, z) - Cos(S[q], x, z); return c > 0 ? -1 : c < 0 ? 1 : p.CompareTo(q); }); return o.Count;
    }
    static float Cos(in CovSlot s, float x, float z) { float dx = x - s.X, dz = z - s.Z, d = M0.Hyp(dx, dz); return d < .1f ? 1 : (dx * s.Nx + dz * s.Nz) / d; }
    // 从这个窗口打不打得到 (x,z,y)：偏得太多、太陡（往下超过 50 度）、外头挡着都不行
    public static bool Shot(LandState L, int slot, float x, float z, float y)
    {
        ref var s = ref L.Cover.S[slot]; if (s.Dead) return false; float dx = x - s.X, dz = z - s.Z, d = M0.Hyp(dx, dz); if (dx * s.Nx + dz * s.Nz <= .19f * d) return false; float e = L.D.Houses[s.Ref].By + L.Cover.Floor(slot) + 1.45f; return MathF.Abs(e - y) < 1.2f * d && L.LosY(s.X, s.Z, e, x, z, y);
    }
    // 屋里的人看不看得到外头 (x,z)：只能从自己那扇窗、敞着的门、墙上的洞往外看；外头的人也只能从那儿看见他。没在屋里返回 true
    public static bool Looks(LandState L, Men M, int i, float x, float z)
    {
        int hi = M.In[i]; if (hi < 0 || M.Rm[i] < 0) return true; float dx = x - M.X[i], dz = z - M.Z[i], d = MathF.Sqrt(dx * dx + dz * dz); if (d < .1f) return true; if (L.D.Houses[hi].Top != null) return d > M.Fl[i] * .8f; /* 墙根底下是死角 */ dx /= d; dz /= d; var cv = L.Cover; int c = cv.Of(i); if (c >= 0) { ref var s = ref cv.S[c]; if (s.K == CovK.Win && s.Ref == hi && MathF.Abs(s.X - M.X[i]) + MathF.Abs(s.Z - M.Z[i]) < 1.2f) return dx * s.Nx + dz * s.Nz > .19f; }
        var n = L.Now(hi); if (n == null) return true; var h = n.H; h.Local(M.X[i], M.Z[i], out float a, out float b); float u = h.C * dx - h.S * dz, v = h.S * dx + h.C * dz; int f = Floor(n.P, M.Fl[i]); foreach (var w in n.P.Wins) if (w.F == f && w.Nx * u + w.Nz * v > .19f && MathF.Abs(w.X - a) + MathF.Abs(w.Z - b) < 1.3f) return true;
        foreach (var g in n.Gates) if (g.Open && !g.Blocked && g.F == f && g.Nx * u + g.Nz * v > .3f) { float t = (g.Mx - a) * g.Nx + (g.Mz - b) * g.Nz; if (t > 6) continue; float k = t / MathF.Max(.05f, u * g.Nx + v * g.Nz), o = (g.S & 1) == 0 ? a + u * k - g.U : b + v * k - g.U; if (MathF.Abs(o) < g.W / 2) return true; } return false;
    }
    // 同一座房子里 i 看不看得见 j：同一间、隔着开着的门、隔着楼梯
    public static bool SeeIn(LandState L, Men M, int i, int j)
    {
        if (!L.Same(M.In[i], M.In[j])) return false; if (L.Top(M.In[i])) return L.LosY(M.X[i], M.Z[i], M.Y[i] + 1.5f, M.X[j], M.Z[j], M.Y[j] + 1.3f); var n = L.Now(M.In[i]); if (n == null) return true; int a = M.Rm[i], b = M.Rm[j]; if (a < 0 && b < 0) return true; if (a < 0) a = RoomOf(n, M.X[i], M.Z[i], M.Fl[i]); if (b < 0) b = RoomOf(n, M.X[j], M.Z[j], M.Fl[j]); if (a == b) return MathF.Abs(M.Fl[i] - M.Fl[j]) < 2.2f; var A = n.P.Rm[a]; var B = n.P.Rm[b];
        if (A.F != B.F) { if (Math.Abs(A.F - B.F) > 1 || A.I != B.I || A.J != B.J) return false; foreach (var s in n.St) { var q = n.P.Rm[s.R]; if (q.I != A.I || q.J != A.J) continue; int lo = A.F < B.F ? i : j, hi = lo == i ? j : i; n.H.Local(M.X[hi], M.Z[hi], out float x, out float z); return M.Fl[lo] - MathF.Min(A.Y, B.Y) > .9f && M0.Hyp(x - s.X, z - s.Z1) < 3.6f; } return false; } // 一头在楼梯口，一头已经上了楼梯
        if (n.P.Hall || n.P.Hull) return M0.Hyp(M.X[i] - M.X[j], M.Z[i] - M.Z[j]) < 30;
        foreach (var d in n.P.Doors) { if (!(d.A == a && d.B == b || d.A == b && d.B == a)) continue; n.H.Local(M.X[i], M.Z[i], out float x0, out float z0); n.H.Local(M.X[j], M.Z[j], out float x1, out float z1); float s = d.Ax == 0 ? x0 : z0, e = d.Ax == 0 ? x1 : z1, o = d.Ax == 0 ? d.X : d.Z; if ((s - o) * (e - o) > 0) return true; float f = MathF.Abs(e - s) < 1e-4f ? .5f : (o - s) / (e - s), c = d.Ax == 0 ? z0 + (z1 - z0) * f : x0 + (x1 - x0) * f; return MathF.Abs(c - (d.Ax == 0 ? d.Z : d.X)) < MathF.Max(.44f, d.W / 2 - .04f); } return false;
    }

    // ---- 一间一间清 ----
    // 下一间清哪儿：先近后远，先清完这一层再上楼；别的组去了的往后排。since：这次强攻从什么时候开始；taken(房间) 有几个别的组在那儿。−1 是都清过了
    public static int Next(Battle B, HouseNow n, int fac, int from, float since, Func<int, int> taken = null)
    {
        int b = -1; float bs = 1e9f; Span<int> T = stackalloc int[64]; int f0 = n.P.Rm[from].F; foreach (var r in n.P.Rm) { int foe = n.Foes(B, fac, r.Id); if (foe == 0 && n.Cl.Length > fac * n.Nr + r.Id && n.Cl[fac * n.Nr + r.Id] >= since) continue; if (Way(n.P, from, r.Id, null, T, out float len) < 0) continue; float s = len + (r.F != f0 ? 14 : 0) - (foe > 0 ? 6 : 0); int k = taken == null ? 0 : taken(r.Id); if (k > 0) s += k * (foe > 1 ? 4 : 22); if (s < bs) { bs = s; b = r.Id; } } return b;
    }
    // 这间清过了（串行）。大厅、空壳子一层算一间
    public static void Cleared(HouseNow n, int fac, int room, float t) { var r = n.P.Rm[room]; if ((fac + 1) * n.Nr > n.Cl.Length) { int k = n.Cl.Length; Array.Resize(ref n.Cl, (fac + 1) * n.Nr); Array.Fill(n.Cl, -99, k, n.Cl.Length - k); } n.Cl[fac * n.Nr + room] = t; if (n.P.Hall || n.P.Hull) foreach (var q in n.P.Rm) if (q.F == r.F) n.Cl[fac * n.Nr + q.Id] = t; }
    // 冲进去以后第 k 个人站哪儿：散在四角，别扎在门口（世界坐标）
    public static void Spot(HouseNow n, int room, int k, out float x, out float z)
    {
        var r = n.P.Rm[room]; float a = MathF.Max(0, (r.X1 - r.X0) / 2 - .65f), b = MathF.Max(0, (r.Z1 - r.Z0) / 2 - .65f); var (u, v) = (k % 6) switch { 0 => (.8f, -.8f), 1 => (-.8f, .8f), 2 => (.8f, .8f), 3 => (-.8f, -.8f), 4 => (0f, .7f), _ => (.7f, 0f) }; float X = (r.X0 + r.X1) / 2 + u * a, Z = (r.Z0 + r.Z1) / 2 + v * b; foreach (var s in n.St) { var q = n.P.Rm[s.R]; if (q.I == r.I && q.J == r.J && MathF.Abs(X - s.X) < .9f) X = Math.Clamp(s.X - s.Sd * 1.4f, r.X0 + .4f, r.X1 - .4f); } n.H.World(X, Z, out x, out z);
    }
    // 去 room 间之前，第 k 个人在门这边哪儿等：贴着门框两边，不正对门洞。from 是已经占住的那间，返回实际要在哪一间等
    public static int Wait(HouseNow n, int from, int room, int k, out float x, out float z, out float dir)
    {
        Span<int> T = stackalloc int[64]; int c = Way(n.P, from, room, null, T, out _); int a = from; for (int i = 0; i + 1 < c; i++) a = n.P.Rm[a].Nb[T[i]].R; var r = n.P.Rm[a]; if (c <= 0) { Spot(n, a, k, out x, out z); dir = 0; return a; } var e = r.Nb[T[c - 1]]; float px = e.P[0], pz = e.P[1]; bool ax = MathF.Abs(e.P[2] - px) > .2f; float o = (k % 2 == 1 ? .8f : -.8f) * (1 + (k >> 1) * .5f), X = Math.Clamp(px + (ax ? 0 : o), r.X0 + .4f, r.X1 - .4f), Z = Math.Clamp(pz + (ax ? o : 0), r.Z0 + .4f, r.Z1 - .4f);
        n.H.World(X, Z, out x, out z); n.H.World(px, pz, out float qx, out float qz); dir = MathF.Atan2(qx - x, qz - z); return a;
    }

    // ---- 爆炸和手榴弹 ----
    // 房屋号、房间、药量（公斤 TNT）的爆炸，对房屋 hj、房间 rj 的人还剩几成。hs −1 是在屋外炸；rj −1 是在门槛上
    public static float Blast(LandState L, int hs, int rs, float kg, int hj, int rj)
    {
        if (L.Top(hj)) hj = -1; if (L.Top(hs)) hs = -1; if (hj < 0) return hs >= 0 ? .12f : 1; if (hs != hj) return rj < 0 ? 1 : .10f; var n = L.Now(hs); if (n == null) return 1; var a = n.P.Rm[Math.Max(0, rs)]; var b = n.P.Rm[Math.Max(0, rj)]; if (a.Id == b.Id) return 1.7f; // 屋里炸开，冲击波没处跑
        if (a.F == b.F) { if (n.P.Hall || n.P.Hull) return .9f; bool nb = false; foreach (var e in a.Nb) if (e.R == b.Id) nb = true; return kg > 3 ? nb ? .8f : .35f : nb ? .28f : .03f; } return Math.Abs(a.F - b.F) == 1 && a.I == b.I && a.J == b.J ? kg > 3 ? .5f : .10f : kg > 10 ? .2f : 0;
    }
    // 从外头 (x,z) 往 room 间扔东西：找最近、最低的窗口或开着的门。p 是扔得进去的机会（网页版估的），(wx,wz,wy) 是口子的位置
    public static bool Lob(HouseNow n, int room, float x, float z, out float wx, out float wz, out float wy, out float p)
    {
        n.H.Local(x, z, out float a, out float b); float bd = 1e9f, X = 0, Z = 0; wy = 0; if (n.H.Top != null) { wx = wz = p = 0; return false; } foreach (var w in n.P.Wins) { if (w.R != room) continue; E(n.P, w.S, w.U, -.3f, out float ox, out float oz); if ((a - ox) * w.Nx + (b - oz) * w.Nz < .4f) continue; float d = M0.Hyp(a - ox, b - oz); if (d < bd) { bd = d; X = ox; Z = oz; wy = w.Y + w.H / 2; } }
        foreach (var g in n.Gates) if (g.Open && !g.Blocked && g.R == room) { float d = M0.Hyp(a - g.Ox, b - g.Oz); if ((a - g.Ox) * g.Nx + (b - g.Oz) * g.Nz > .2f && d < bd) { bd = d; X = g.Ox; Z = g.Oz; wy = n.P.Fl[g.F] + 1; } } n.H.World(X, Z, out wx, out wz); wy += n.H.By; p = bd < 1e8f ? Math.Clamp(.95f - .048f * bd - .2f * n.P.Rm[room].F, .06f, .92f) : 0; return bd < 1e8f;
    }

    // ---- 半秒数一遍屋里的人（串行，由视野模块调用）----
    public static void Census(Battle B)
    {
        var L = B.L; var M = B.M; float t = B.T; int nf = B.Fac.Count; foreach (var n in L.Asked) if (n != null && Livable(L, n.H.I)) { Refresh(L, n); if (n.H.Top != null && n.Cens < 0) { n.Cens = t; n.Cnt = new int[nf * n.Nr]; n.Tot = new int[nf]; L.Lived.Add(n); } } foreach (var n in L.Lived) { if (n.Cnt.Length < nf * n.Nr) { n.Cnt = new int[nf * n.Nr]; n.Tot = new int[nf]; } Array.Clear(n.Cnt); Array.Clear(n.Tot); }
        foreach (var u in B.Units) { if (!u.Here || u.Cls is Cls.Veh or Cls.Air) continue; for (int i = u.O; i < u.O + u.N0; i++) { int h = M.In[i]; if (h < 0 || !M.Here(i)) continue; var n = L.Now(h); if (n == null) continue; if (n.Cens < 0) { n.Cens = t; n.Cnt = new int[nf * n.Nr]; n.Tot = new int[nf]; L.Lived.Add(n); } n.Tot[u.Fac]++; if (M.Rm[i] >= 0 && M.Rm[i] < n.Nr) n.Cnt[u.Fac * n.Nr + M.Rm[i]]++; } }
        for (int k = L.Lived.Count - 1; k >= 0; k--)
        {
            var n = L.Lived[k]; if (!Livable(L, n.H.I)) { L.Lived.RemoveAt(k); n.Cens = -1; continue; } n.Cens = t; if (n.H.Top != null) Crowd(B, n); int s = n.Side >= 0 && n.Side < nf && n.Tot[n.Side] > 0 ? n.Side : -1; bool both = false; for (int f = 0; f < nf; f++) if (n.Tot[f] > 0) { if (s < 0 || s != n.Side && n.Tot[f] > n.Tot[s] && !B.Foe((byte)f, (byte)s)) s = f; else if (B.Foe((byte)f, (byte)s)) both = true; } n.Both = both; if (both) { n.Hot = t; n.Since = t; n.Void = -1; continue; }
            if (s >= 0 && s != n.Side) { n.Side = s; n.Since = t; } if (s >= 0) n.Void = -1; else { if (n.Void < 0) n.Void = t; if (n.Side >= 0 && t - n.Void >= 3) { n.Side = -1; foreach (var g in n.Gates) g.Bar = false; } continue; } if (t - n.Since > 14 && t > 14) foreach (var g in n.Gates) if (g.K == 'd' && !g.Bar && !g.Blocked && t > g.Q + 5) { g.Bar = true; g.Open = false; } // 站稳 14 秒就把门顶上
        }
    }

    // 城墙：这一段左右四十几米里同一条墙上的人都算
    static void Crowd(Battle B, HouseNow n)
    {
        var M = B.M; var L = B.L; Array.Clear(n.Cnt); Array.Clear(n.Tot); foreach (int i in B.Grid.Around(n.H.X, n.H.Z, 44)) { if (M.Alive[i] == 0 || !M.Here(i) || !L.Same(M.In[i], n.H.I)) continue; int f = B.Units[M.Un[i]].Fac; n.Tot[f]++; n.Cnt[f]++; }
    }

    // ---- 院子（没有房间，只有围墙和南北两道门）----
    public static bool InYard(Fort f, float x, float z, float m = 0) => x > f.X0 - m && x < f.X1 + m && z > f.Z0 - m && z < f.Z1 + m;
    public static int YardAt(LandState L, float x, float z, float m = 0) { foreach (var f in L.D.Forts) if (InYard(f, x, z, m)) return f.I; return -1; }
    // n 个人沿墙根站一圈，第 i 个站哪儿、朝哪儿；门口让出 2.2 米
    public static void Ring(Fort f, int i, int n, out float x, out float z, out float dir)
    {
        const float e = 1.15f; float x0 = f.X0 + e, x1 = f.X1 - e, z0 = f.Z0 + e, z1 = f.Z1 - e, w = x1 - x0, d = z1 - z0, s = (i + .5f) / Math.Max(1, n) * 2 * (w + d); if (s < w) { x = x0 + s; z = z1; dir = 0; } else if ((s -= w) < d) { x = x1; z = z1 - s; dir = MathF.PI / 2; } else if ((s -= d) < w) { x = x1 - s; z = z0; dir = MathF.PI; } else { s -= w; x = x0; z = z0 + s; dir = -MathF.PI / 2; }
        if (z == z0 || z == z1) { float a = x - f.X; if (MathF.Abs(a) < 2.1f) x = f.X + (a < 0 ? -1 : 1) * (2.2f + .8f * (i % 3)); }
    }
    // 走一步别穿院墙：从 (ox,oz) 到 (x,z)，r 是人的半径。门、打塌的墙板放行
    public static void Fence(LandState L, float ox, float oz, ref float x, ref float z, float r = .3f)
    {
        foreach (var f in L.D.Forts)
        {
            if (!InYard(f, x, z, r + .6f) && !InYard(f, ox, oz, r + .6f)) continue; bool a = InYard(f, ox, oz), b = InYard(f, x, z); float m = f.T / 2 + r; for (int s = 0; s < 4; s++) { bool xs = (s & 1) == 0; float w = s switch { 0 => f.Z1, 1 => f.X1, 2 => f.Z0, _ => f.X0 }, q = xs ? z : x, u = xs ? x : z, lo = xs ? f.X0 : f.Z0, hi = xs ? f.X1 : f.Z1; if (MathF.Abs(q - w) > m && a == b || u < lo - m || u > hi + m) continue; if (MathF.Abs(q - w) > m && (xs ? (oz - w) * (z - w) : (ox - w) * (x - w)) > 0) continue; if (xs && MathF.Abs(x - f.X) < 1.9f) continue; var k = L.Forts[f.I]?.K[s]; if (k != null && k[Math.Clamp((int)((u - lo) / (hi - lo) * k.Length), 0, k.Length - 1)] <= 0) continue; float side = (xs ? oz : ox) > w ? 1 : -1; if (xs) z = w + side * m; else x = w + side * m; }
        }
    }
}
