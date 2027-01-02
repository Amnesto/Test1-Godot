using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Era.Sim;

public enum RoomSt : byte { Ok, Open, Burn, Gone }                                       // 完好 屋顶没了露着天 烧着呢 没了
public struct Gap { public int House, Side; public float U, W, X, Z, Nx, Nz, Ox, Oz, Ix, Iz; } // 人走得过去的破口：中点、朝外的方向、外头和里头站的地方（都是地图坐标）

// 炮弹、炸药、火、车辆怎样毁坏房屋、城墙、院子、碉堡、木栅、树、铁丝网和地面。规则见 docs/spec/land.md 第 8 节、physics.md 第 5、8、11 节。
// 状态只在 Set 里改，而且只照事件里写的数改：模拟先算出结果、发一个事件，再调 Set；画面收到同一个事件也调 Set。所以两份状态必然一样。
// 随机数、扣血、发事件都只在模拟这一侧。所有改动都在串行阶段做，查询可以多线程。
public sealed partial class LandState
{
    public const float LOW = 1.5f;                                                       // 城墙塌到这么高就能爬过去（米）
    const float SigJ = 1.7e6f;                                                           // 钝撞：打掉一整块一米厚方石墙板要多少牛秒；按 100 公斤石弹 45 米/秒约 80 发开一米厚的墙定的
    const float WoodA = 1.15e7f, WoodB = 2e-5f, ConA = 1.4e8f, ConB = 1.2e-5f;           // 木头；钢筋混凝土（review C11）
    public int ByMan = -1, ByUnit = -1; public byte ByFac = 255;                         // 是谁打的：结算前由弹道模块填，压死的人记在他账上
    int _rn, _sn; int[] _mark = [], _hm; readonly List<int> _near = [], _slot = []; readonly List<Box> _mk = []; readonly List<Vector3> _touch = []; WallMat[] _fm;

    Rand Dice(Battle b) => b.Rng(_rn++, Use.Ruin);
    void Do(Battle b, Ev e) { e.Time = b.T; Set(e); b.Say(e); } internal void Say(Battle b, Ev e) => Do(b, e);
    void Touch(float x, float z, float r) { for (int i = 0; i < _touch.Count; i++) { var q = _touch[i]; if (M0.Hyp(q.X - x, q.Z - z) + r <= q.Y) return; } _touch.Add(new(x, r, z)); }
    static bool Truthy(System.Text.Json.JsonElement d, string k) => d.TryGetProperty(k, out var v) && v.ValueKind is not (System.Text.Json.JsonValueKind.False or System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.Undefined) && !(v.ValueKind == System.Text.Json.JsonValueKind.Number && v.GetSingle() == 0);
    float Damp(Battle b) => _mud || b.Setup.Sky == Sky.Rain ? 1 : 0; // 1 地上房上都是湿的
    WallMat FMat(int f) => (_fm ??= new WallMat[D.Forts.Length])[f] ??= LandData.MatOf(LandData.Common(Path.Combine(Paths.Data, "land")), D.Forts[f].Mat);

    // ---- 侵彻：庞赛莱公式。口径小于 60 毫米的有尺寸效应（review C10），不再乘别的系数 ----
    public static float Depth(float m, float d, float v, float a, float b) { float k = d < .06f ? MathF.Pow(.06f / d, .6f) : 1, q = b / k; return m / (2 * (C.PI * d * d / 4) * a * b) * MathF.Log(1 + q * v * v); } // a·k 乘 b/k 约掉了 k
    // 一公斤数的弹丸炸出多大的坑（半径、深），米
    public static (float r, float d) CraterOf(float kg) { float r = .60f * MathF.Pow(kg, .34f); return (r, .36f * r + .12f); }

    // ================ 弹丸撞上东西 ================
    // 返回 true：停在 p 这儿（炮弹在这里炸，inside 是不是在屋里）；false：穿过去了，v 是剩下的速度，inside 是不是进了屋。
    // N 朝外；速度顺着 N 就是从里往外撞（配合 RayOut）。filler 是装药（TNT 千克），0 是实心的
    public bool Smack(Battle b, in LandHit h, ref Vector3 p, ref Vector3 v, float mass, float cal, float filler, bool elongated, out bool inside)
    {
        inside = false; float sp = v.Length(); p = h.P; if (!(sp >= 1) || h.What is not (HitWhat.Box or HitWhat.Trunk)) return true; var dir = v / sp;
        if (h.What == HitWhat.Trunk) return Bole(b, h, ref p, ref v, sp, dir, mass, cal, filler);
        if (h.Id < 0) return HitFort(b, -1 - h.Id, ref p, ref v, h.N, mass, cal, filler);
        var q = Boxes[h.Id]; if (q.Gone || !q.Has(p.X, p.Z, .3f)) return false; if (q.Pill >= 0) { Bunker(b, q, p, v, mass, cal); return true; } if (q.Thin) return Pales(b, h.Id, p, ref v, sp, dir, mass, cal, filler); if (q.Hs.Length == 0) return true; // 同一刻里先结算的那发可能已经把这儿打塌、盒子换成了别处的
        int hi = HouseOf(q, p.X, p.Z); var H = D.Houses[hi]; if (H.Hard) return true; var d = Houses[hi]; bool outw = Vector3.Dot(dir, h.N) > 0, he = filler > 0, top = h.N.Y > .5f; if (d is { Razed: true }) return false;
        H.Local(p.X, p.Z, out float X, out float Z); float nx = H.C * h.N.X - H.S * h.N.Z, nz = H.S * h.N.X + H.C * h.N.Z, y = p.Y - H.By, cos = MathF.Max(.35f, MathF.Abs(Vector3.Dot(dir, h.N)));
        // 屋顶、山尖
        if (!H.Cored && (top || y > H.H))
        {
            if (H.Ruined || d is { RoofGone: true }) { inside = !outw; return false; } bool tile = H.Pr > 0; float t = (tile ? .12f : MathF.Min(.25f, H.Mat.T * .6f)) / cos, dep = Depth(mass, cal, sp, tile ? WoodA : H.Mat.A, tile ? WoodB : H.Mat.B); if (he) dep = MathF.Min(dep, 4 * cal);
            float ls = (top ? .03f : .05f) * MathF.Min(1, cal * cal / .0064f); if (Tick(b, ref ls)) { Do(b, new Ev { T = EvT.WallHit, A = hi, B = -1, C = -1, P = p, V = v, F = MathF.Min(.35f, 3.5f * cal), G = MathF.Max(0, (d?.Roof ?? 1) - ls) }); Lid(b, hi); if (Houses[hi].Razed) return true; }
            if (dep <= t) { inside = outw; return true; } v *= MathF.Sqrt(MathF.Max(.02f, 1 - t / dep)); if (he && !outw) { p = Into(H, p, dir, 1.2f + 1.6f * Dice(b).F()); inside = true; return true; } if (he || v.Length() < 20) return true; p += dir * MathF.Min(t, .5f); inside = !outw; return false;
        }
        int s = MathF.Abs(nz) >= MathF.Abs(nx) ? nz > 0 ? 0 : 2 : nx > 0 ? 1 : 3; float u = (s & 1) == 0 ? X : Z, L = HouseHurt.Len(H, s); int n = Math.Max(1, (int)MathF.Floor(L / 2.2f + .5f)), i = Math.Clamp((int)((u / L + .5f) * n), 0, n - 1); float k = d == null ? 1 : d.K[s][i];
        // 这儿的墙已经没了，或者正好从前一发的洞里钻过去
        if (!H.Cored) { bool free = k <= 0; if (!free && d != null) for (int j = 0; j < d.Holes.Count; j++) { if (!d.Thru[j]) continue; var o = d.Holes[j]; float ex = o.X - X, ey = o.Y - y, ez = o.Z - Z; if (ex * ex + ey * ey + ez * ez < o.W * o.W * .36f) { free = true; break; } } if (free) return Through(b, h.Id, H, ref p, ref v, dir, mass, cal, filler, elongated, outw, out inside); }
        bool gap = false; if (!H.Cored) foreach (var o in H.Ops) if (o.Side == s && MathF.Abs(u - o.U) < o.W / 2 && y > o.Y && y < o.Y + o.H) { gap = true; break; } // 门窗：两三厘米的木板
        var M = H.Mat; float th = gap ? .03f / cos : (H.Cored ? M.T : M.T * (.3f + .7f * k)) / cos, de = gap ? Depth(mass, cal, sp, WoodA, WoodB) : Depth(mass, cal, sp, M.A, M.B); if (he) de = MathF.Min(de, 4 * cal); bool thru = de > th; // 啃薄了的墙下一发就容易穿；炮弹壳会先碎
        if (!gap)
        {
            float rk = cal * .5f + (thru ? M.Sp * MathF.Min(th, 1) : MathF.Min(de, 1) * M.Sp * .8f); rk = MathF.Min(rk, cal * 3.5f); float sh = thru ? 1 : MathF.Min(1, de / (cal * .5f)); // sh：石弹陷不进去，只崩掉浅浅一层
            float ls = MathF.Min(.9f, C.PI * rk * rk / (2.2f * 2.6f) * 3.8f * M.Cr * (thru ? 1 : .55f + .45f * de / th) * sh); if (!thru && !elongated) ls += 1.3f * mass * sp * cos / (SigJ * (M.A / 5.4e7f) * MathF.Pow(th, 1.5f)); // 后一项是钝撞的冲量
            if (H.Cored && cal < .03f) ls = 0; float hole = cal < .03f ? 0 : thru ? rk : rk * .5f; if (ls > 0 && Tick(b, ref ls)) /* 几米厚的城墙挨箭挨枪只留个印子，一点点啃掉的体积在 Erode 里算 */ Wear(b, hi, s, i, ls, p, v, hole, thru); if (H.Cored && !Houses_(hi)) Erode(b, hi, X, Z, y, C.PI * rk * rk * MathF.Min(de, th) * .9f * sh, 0, dir.X, dir.Z);
        }
        if (Houses_(hi)) { inside = false; return true; }
        if (!thru) { inside = outw; return true; } v *= MathF.Sqrt(MathF.Max(.02f, 1 - th / de)); if (he) { if (!outw) { p = Into(H, p, dir, 1.2f + 1.6f * Dice(b).F()); inside = true; } else p += dir * (th + .1f); return true; }
        if (v.Length() < 20) return true; p += dir * MathF.Min(th, 1); inside = !outw; return false;
    }
    // 从豁口钻进去的炮弹没碰响引信，接着撞对面的墙或者地板；实心弹交还给弹道模块继续飞
    bool Through(Battle b, int box, House H, ref Vector3 p, ref Vector3 v, Vector3 dir, float mass, float cal, float filler, bool elongated, bool outw, out bool inside)
    {
        inside = !outw; if (outw || !(filler > 0) || !RayOut(box, p + dir * .1f, p + dir * 120, out var o)) return false; if (dir.Y < -1e-3f && o.P.Y < H.By + .1f) { float t = MathF.Max(0, (p.Y - H.By - .1f) / -dir.Y); p += dir * t; return true; } return Smack(b, o, ref p, ref v, mass, cal, filler, elongated, out inside);
    }
    bool Houses_(int hi) => Houses[hi] is { Razed: true };
    // 掉得太少就按几率攒成 2 % 一次，平均不变：机枪扫墙不用每发都发事件
    bool Tick(Battle b, ref float loss) { if (loss >= .02f) return true; if (loss <= 0 || !Dice(b).P(loss / .02f)) return false; loss = .02f; return true; }
    static Vector3 Into(House H, Vector3 p, Vector3 dir, float r) { p += dir * r; H.Local(p.X, p.Z, out float x, out float z); float w = MathF.Max(.2f, H.W / 2 - .5f), d = MathF.Max(.2f, H.D / 2 - .5f); H.World(Math.Clamp(x, -w, w), Math.Clamp(z, -d, d), out p.X, out p.Z); p.Y = Math.Clamp(p.Y, H.By + .4f, H.By + H.H * .85f); return p; }
    int HouseOf(Box q, float x, float z) { if (q.Hs.Length == 1) return q.Hs[0]; int r = q.Hs[0]; float bd = 1e9f; foreach (int i in q.Hs) { var h = D.Houses[i]; h.Local(x, z, out float a, out float c); float d = MathF.Max(MathF.Abs(a) - h.W / 2, MathF.Abs(c) - h.D / 2); if (d < bd) { bd = d; r = i; } } return r; }

    // 在盒子里往外飞：线段从哪一面出去。用来让穿进屋的弹丸再撞对面的墙，结果交给 Smack
    public bool RayOut(int box, Vector3 a, Vector3 to, out LandHit h)
    {
        h = default; var q = Boxes[box]; if (q.Gone) return false; var v = to - a; float ax = a.X - q.X, az = a.Z - q.Z, ux = q.C * ax - q.S * az, uz = q.S * ax + q.C * az, vx = q.C * v.X - q.S * v.Z, vz = q.S * v.X + q.C * v.Z, t = 1; int f = -1; if (MathF.Abs(ux) > q.W + .05f || MathF.Abs(uz) > q.D + .05f) return false;
        void Go(float o, float w, float e, int id) { if (MathF.Abs(w) < 1e-6f) return; float m = ((w > 0 ? e : -e) - o) / w; if (m < t) { t = MathF.Max(0, m); f = id; } }
        Go(ux, vx, q.W, 0); Go(uz, vz, q.D, 1); if (v.Y > 0) { float m = (q.Y + q.H - a.Y) / v.Y; if (m < t && m >= 0) { t = m; f = 2; } } if (f < 0) return false;
        float lx = f == 0 ? MathF.Sign(vx) : 0, lz = f == 1 ? MathF.Sign(vz) : 0; h = new LandHit { What = HitWhat.Box, T = t, P = a + v * t, N = f == 2 ? Vector3.UnitY : new Vector3(q.C * lx + q.S * lz, 0, -q.S * lx + q.C * lz), Id = box }; return true;
    }

    // ---- 墙板 ----
    void Wear(Battle b, int hi, int s, int i, float loss, Vector3 p, Vector3 v, float hole, bool thru = true)
    { // WallHit 的 Fac=1 表示没打穿，只啃了个坑
        var d = Hurt(hi); if (d.Razed) return; var H = d.H; float k = d.K[s][i]; if (k <= 0) { if (hole > 0 && H.Cored) Do(b, new Ev { T = EvT.WallHit, A = hi, B = s, C = i, P = p, V = v, F = hole, G = 0, Fac = (byte)(thru ? 0 : 1) }); return; }
        k -= loss; if (k > .34f || hole > 0) Do(b, new Ev { T = EvT.WallHit, A = hi, B = s, C = i, P = p, V = v, F = hole, G = MathF.Max(k, .01f), Fac = (byte)(thru ? 0 : 1) }); if (k > .34f) return;
        Spot(H, s, ((i + .5f) / d.K[s].Length - .5f) * HouseHurt.Len(H, s), 0, out float x, out float z); Do(b, new Ev { T = EvT.PanelFall, A = hi, B = s, C = i, P = new(x, H.By, z), V = v }); Touch(x, z, 2.5f); if (H.Cored) return; Lid(b, hi); if (!d.Razed && Failing(d)) Raze(b, hi, v.X, v.Z);
    }
    // 倒掉的墙板超过 45 %（没屋顶 36 %），或者整整两面都倒了，房子就塌
    static bool Failing(HouseHurt d) { int f = 0, n = 0, full = 0; for (int s = 0; s < 4; s++) { int q = 0; foreach (float k in d.K[s]) if (k <= 0) q++; f += q; n += d.K[s].Length; if (q == d.K[s].Length && q > 1) full++; } return f > n * (d.Roof > 0 ? .45f : .36f) || full >= 2; }
    void Lid(Battle b, int hi)
    {
        var d = Houses[hi]; if (d == null || d.Roof > 0 || d.RoofGone || d.Razed || d.H.K == "cwall") return; Do(b, new Ev { T = EvT.RoofFall, A = hi, P = new(d.H.X, d.H.By + d.H.H, d.H.Z) });
        int top = d.H.Rooms == null ? 0 : d.H.Rooms.Fl.Length - 1; var M = b.M; for (int i = 0; i < M.N; i++) if (M.In[i] == hi && M.Here(i) && (d.H.Rooms == null || M.Rm[i] < 0 || M.Rm[i] >= d.H.Rooms.Rm.Length || d.H.Rooms.Rm[M.Rm[i]].F == top)) { var r = b.Rng(i, Use.House, 2); float q = r.F(); if (q < .45f) b.Hurt(i, q < .06f ? Outcome.Dead : q < .2f ? Outcome.Disabled : Outcome.Stunned, Cause.Collapse, ByMan, ByUnit, ByFac, d.H.X, d.H.Z, Zone.Head); } // 只砸顶层的人
        if (Failing(d)) Raze(b, hi, 0, 0);
    }
    static void Spot(House H, int s, float u, float o, out float x, out float z) { float w = H.W / 2 + o, d = H.D / 2 + o; if (s == 0) H.World(u, d, out x, out z); else if (s == 1) H.World(w, u, out x, out z); else if (s == 2) H.World(u, -d, out x, out z); else H.World(-w, u, out x, out z); }

    // 整栋塌掉：里头的人死一多半，剩下的埋在边上爬出来
    void Raze(Battle b, int hi, float dx, float dz)
    {
        var d = Hurt(hi); if (d.Razed) return; var H = d.H; if (d.A != null) { var r = Dice(b); for (int i = 0; i < d.A.Length; i++) for (int q = 0; q < 2; q++) { var K = q == 0 ? d.A : d.B; float k = (.6f + .7f * r.F()) / H.H; if (K[i] > k) Do(b, new Ev { T = EvT.Core, A = hi, B = q, C = i, G = k, P = new(H.X, H.By, H.Z) }); } }
        float l = MathF.Max(1e-3f, M0.Hyp(dx, dz)); Do(b, new Ev { T = EvT.Raze, A = hi, P = new(H.X, H.By, H.Z), V = new(dx / l, 0, dz / l), F = H.W, G = H.D }); Touch(H.X, H.Z, H.R + 3);
        if (H.Top != null) { Walls.Shed(b, hi, ByMan, ByUnit, ByFac); return; } var M = b.M; for (int i = 0; i < M.N; i++) if (M.In[i] == hi && M.Alive[i] != 0) { M.In[i] = M.Rm[i] = -1; M.Fl[i] = 0; var r = b.Rng(i, Use.House, 1); if (r.P(.55f)) b.Hurt(i, r.P(.5f) ? Outcome.Dead : Outcome.Disabled, Cause.Collapse, ByMan, ByUnit, ByFac, H.X, H.Z); else if (r.P(.6f)) b.Hurt(i, Outcome.Stunned, Cause.Collapse, ByMan, ByUnit, ByFac, H.X, H.Z); }
    }

    // ---- 厚城墙、城门台子：炸掉、啃掉多少方土石，按底下掏空、上头垮下来算，记到最近几列上 ----
    static bool Jp(House h) => h.St != null && (h.St.Contains("jp") || h.St.Contains("machi"));
    public static float GapW(House h) => h.K != "gate" ? 0 : Jp(h) ? 9.8f : 6.4f; public static float GapH(House h) => h.K != "gate" ? 0 : Jp(h) ? 4.1f : h.Top != null ? Math.Clamp(h.H - 1.6f, 3.3f, 5.6f) : 5.6f; // 门洞多宽、洞顶多高
    static bool Span(House h, int i, int n) => MathF.Abs((i + .5f) / n - .5f) * h.W < GapW(h) / 2;
    void Erode(Battle b, int hi, float X, float Z, float y, float V, float rad, float dx, float dz)
    {
        var d = Hurt(hi); var H = d.H; if (d.Razed || !(V > 0) || d.A == null) return; var A = d.Ta ??= (float[])d.A.Clone(); var B = d.Tb ??= (float[])d.B.Clone(); int n = A.Length; float cw = H.W / n; bool gate = H.K == "gate";
        V *= 2.4f - 1.4f * M0.Clamp01(y / H.H); int i0 = Math.Clamp((int)((X / H.W + .5f) * n), 0, n - 1), m = Math.Max(1, (int)(rad / cw)), sum = (m + 1) * (m + 1);  // 摊到两边各 m 列，中间多两头少；小洞就是一半、四分之一、四分之一
        for (int o = -m; o <= m; o++) { int i = Math.Clamp(i0 + o, 0, n - 1); float cv = cw * H.D / 2 * H.H * (Span(H, i, n) ? .35f : 1), w = V * (m + 1 - Math.Abs(o)) / sum; for (int q = 0; q < 2; q++) { var K = Z >= 0 == (q == 0) ? A : B; float a = MathF.Min(K[i], w / cv); K[i] -= a; w -= a * cv; if (w <= 0) break; } }
        for (int i = 0; i < n; i++) for (int q = 0; q < 2; q++) { var K = q == 0 ? A : B; K[i] = MathF.Min(K[i], (q == 0 ? B : A)[i] + .6f); for (int j = i - 1; j <= i + 1; j += 2) if (j >= 0 && j < n && Span(H, j, n) == Span(H, i, n)) K[i] = MathF.Min(K[i], K[j] + .75f); }
        if (gate) { float gh = GapH(H); bool bad = false; for (int i = 0; i < n; i++) { float t = MathF.Max(A[i], B[i]); if (Span(H, i, n) ? t * H.H < gh + 1 : t < .6f && (i > 0 && Span(H, i - 1, n) || i < n - 1 && Span(H, i + 1, n))) bad = true; } if (bad) for (int i = 0; i < n; i++) if (Span(H, i, n)) A[i] = B[i] = 0; } // 门洞两边的墩子垮了，拱顶就没了着落
        float s = 0, wt = 0; for (int i = 0; i < n; i++) { float w = Span(H, i, n) ? .35f : 1; s += (A[i] + B[i]) / 2 * w; wt += w; }
        if (s / wt < (gate ? .45f : .3f)) { Raze(b, hi, dx, dz); return; } int sg = d.Sg;
        for (int i = 0; i < n; i++) for (int q = 0; q < 2; q++) { float t = (q == 0 ? A : B)[i], o = (q == 0 ? d.A : d.B)[i]; if (o - t > .01f || o != t && (o * H.H > LOW) != (t * H.H > LOW)) { H.World(((i + .5f) / n - .5f) * H.W, (q == 0 ? 1 : -1) * H.D / 4, out float x, out float z); Do(b, new Ev { T = EvT.Core, A = hi, B = q, C = i, G = t, P = new(x, H.By + t * H.H, z) }); } }
        if (d.Sg != sg) { Touch(H.X, H.Z, H.R + 3); if (H.Top != null) Walls.Shed(b, hi, ByMan, ByUnit, ByFac); }
    }
    Box Mk(House h, float x0, float x1, float z0, float z1, float hh, float lo) { h.World((x0 + x1) / 2, (z0 + z1) / 2, out float x, out float z); float w = (x1 - x0) / 2, d = (z1 - z0) / 2; return new Box { X = x, Z = z, C = h.C, S = h.S, W = w, D = d, H = hh, R = M0.Hyp(w, d), Y = D.Bare(h.X, h.Z), Lo = lo, Bar = lo <= 0, Hs = [h.I] }; }
    static int Lump(float t, float f) => f > .94f ? 99 : t > LOW ? (int)MathF.Ceiling(t / .8f) : 0;
    // 照每列剩下的高度重新搭挡人挡炮的盒子。形状没变就不动
    void CoreBoxes(int hi)
    {
        var d = Houses[hi]; var H = d.H; if (H.Top != null) { int q = 17; for (int i = 0; i < d.A.Length; i++) q = q * 31 + Lump(d.A[i] * H.H, d.A[i]) * 97 + Lump(d.B[i] * H.H, d.B[i]); if (q == d.Sg) return; d.Sg = q; _mk.Clear(); LandData.Shape(H, d.A, d.B, _mk); Swap(hi); return; }
        int n = d.A.Length, sg = 17; float cw = H.W / n, D2 = H.D / 2, g = GapW(H) / 2, gh = GapH(H); for (int i = 0; i < n; i++) { float t = MathF.Max(d.A[i], d.B[i]) * H.H; sg = sg * 31 + ((Span(H, i, n) ? t > gh + .4f : t > LOW) ? (int)MathF.Ceiling(t / 1.4f) : 0); } if (sg == d.Sg) return; d.Sg = sg; _mk.Clear();
        int a = -1; float hh = 0; bool sp = false; for (int i = 0; i <= n; i++)
        {
            float t = i < n ? MathF.Max(d.A[i], d.B[i]) * H.H : 0; bool q = i < n && Span(H, i, n), up = i < n && (q ? t > gh + .4f : t > LOW);
            if (a >= 0 && (!up || MathF.Abs(t - hh) > 1.4f || q != sp)) { float x0 = -H.W / 2 + a * cw, x1 = -H.W / 2 + i * cw; if (sp) { if (a == 0 || !Span(H, a - 1, n)) x0 = -g; if (i == n || !Span(H, i, n)) x1 = g; } else if (g > 0) { if (x1 <= 0) x1 = MathF.Min(x1, -g); else if (x0 < g && x0 > -g) x0 = g; else if (x1 > -g && x0 < -g) x1 = -g; } _mk.Add(Mk(H, x0, x1, -D2, D2, hh, sp ? gh : 0)); a = -1; }
            if (!up) continue; if (a < 0) { a = i; hh = t; sp = q; } else hh = MathF.Max(hh, t);
        }
        if (H.K == "cwall" && H.Seg % 4 == 2 && H.Wk is not ("plaster" or "poly" or "inca")) { float t = 0; for (int i = 0; i < n; i++) if ((i + 1) * cw - H.W / 2 > -2.7f && i * cw - H.W / 2 < 2.7f) t = MathF.Max(t, d.A[i]); t *= H.H + 1.4f; if (t > LOW) _mk.Add(Mk(H, -2.7f, 2.7f, D2 - .3f, D2 + 3.1f, t, 0)); } // 凸出去的墩台
        Swap(hi);
    }
    // 房屋 hi 独占的盒子换成 _mk 里这些；编号能不动就不动，因为在飞的弹丸记着编号
    void Swap(int hi) { _slot.Clear(); for (int i = 0; i < Boxes.Count; i++) if (Boxes[i].Hs.Length == 1 && Boxes[i].Hs[0] == hi) _slot.Add(i); for (int i = 0; i < _mk.Count; i++) if (i < _slot.Count) { _mk[i].Id = _slot[i]; Boxes[_slot[i]] = _mk[i]; } else { _mk[i].Id = Boxes.Count; Boxes.Add(_mk[i]); } for (int i = _mk.Count; i < _slot.Count; i++) Kill(_slot[i]); Bin(); }
    void Kill(int i) { var q = Boxes[i]; if (!q.Gone) Boxes[i] = new Box { Id = i, X = q.X, Z = q.Z, C = q.C, S = q.S, W = -1e3f, D = -1e3f, R = -1e3f, Y = -1e4f, Thin = q.Thin, Hs = q.Hs, Pill = q.Pill }; }
    Box Row(List<int> g) { var a = D.Houses[g[0]]; float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, H = 0; foreach (int i in g) { var h = D.Houses[i]; a.Local(h.X, h.Z, out float X, out float Z); x0 = MathF.Min(x0, X - h.W / 2); x1 = MathF.Max(x1, X + h.W / 2); z0 = MathF.Min(z0, Z - h.D / 2); z1 = MathF.Max(z1, Z + h.D / 2); H = MathF.Max(H, h.H); } var b = Mk(a, x0, x1, z0, z1, H + (a.Pr > 0 ? (z1 - z0) * .25f : 0), 0); b.Bar = false; b.Y = D.Bare(b.X, b.Z); b.Hs = g.ToArray(); return b; }

    // ================ 爆炸 ================
    // w 是 TNT 当量千克。半径按装药立方根走；屋里炸更狠：气浪出不去，四面墙一起往外推
    public void Blast(Battle b, Vector3 p, float w, bool inside, int house)
    {
        if (!(w > .02f) || !float.IsFinite(p.X + p.Y + p.Z)) return; float c = MathF.Cbrt(w), small = MathF.Min(1, w * 10), gy = D.Bare(p.X, p.Z), h0 = p.Y - gy; Near(p.X, p.Z, c * 4.5f);
        for (int e = 0; e < _near.Count; e++)
        {
            int id = _near[e]; var q = Boxes[id]; if (q.Gone) continue; float a = p.X - q.X, z = p.Z - q.Z, bx = MathF.Max(0, MathF.Abs(q.C * a - q.S * z) - q.W), bz = MathF.Max(0, MathF.Abs(q.S * a + q.C * z) - q.D), bd = M0.Hyp(bx, bz);
            if (q.Thin) { if (bd < 1.5f * c && h0 < q.H + c) Post(b, id, (.6f * w + .25f) * small, new(a == 0 && z == 0 ? 1 : -a, 0, -z), p); continue; }
            if (q.Pill >= 0) { if (w > 8 && bd < 4 * c) { float R = .55f * c / MathF.Max(1.2f, bd); PillHurt(b, q, MathF.Min(100, 40 * R * R), p); } continue; }                // 只有大炸弹、炸药包伤得着混凝土；炮弹直接打中的在 Bunker 里算
            foreach (int hi in q.Hs) if (_hm[hi] != _sn) { _hm[hi] = _sn; Quake(b, hi, p, w, c, small, inside, house); }                                                                // 城墙塌得高低不平以后一段墙有好几个盒子，也只算一次
        }
        for (int f = 0; f < D.Forts.Length; f++) { var F = D.Forts[f]; if (p.X < F.X0 - 3 || p.X > F.X1 + 3 || p.Z < F.Z0 - 3 || p.Z > F.Z1 + 3 || h0 > 6 + c) continue; var M = FMat(f); FortWear(b, f, p.X, p.Z, 0, M.Bl * c * MathF.Sqrt(small)); if ((Forts[f]?.Fire ?? 0) <= 0 && M.Fi > 0 && Dice(b).P(.05f * .7f * (1 + c) * small * (Damp(b) > 0 ? .3f : 1))) Alight(b, f); }
        if (h0 < 3 + c)                                                                      // 树：炸倒直径 D 米的树贴着要 17.6·D² 千克（工兵手册里的估算式），离远了按距离平方加
        {
            float rm = MathF.Min(24, .5f * MathF.Sqrt(MathF.Max(0, w / (17.6f * .04f) - 1)) + .3f); if (rm > .35f) { int n = (int)(rm / 4) + 1, c0 = D.Index(p.X, p.Z); if (c0 >= 0) for (int j = -n; j <= n; j++) for (int i = -n; i <= n; i++) { int x = c0 % D.Grid + i, z = c0 / D.Grid + j; if (x < 0 || z < 0 || x >= D.Grid || z >= D.Grid) continue; for (int k = D.TrunkHead[z * D.Grid + x]; k >= 0; k = D.TrunkNext[k]) { if (Down(k)) continue; float ex = D.Trunk[k * 3] - p.X, ez = D.Trunk[k * 3 + 1] - p.Z, r = D.Trunk[k * 3 + 2], dd = MathF.Max(0, M0.Hyp(ex, ez) - r); if (w > 70.4f * r * r * (1 + 4 * dd * dd)) Fell(b, k, ex, ez); } } }
            CutWire(b, p.X, p.Z, c * (w > 2 ? 1.3f : .7f)); if (w > .4f) Flatten(b, p.X, p.Z, .8f * c, 0, 0);
        }
    }
    // 附近的盒子，每个一次
    void Near(float x, float z, float r) { _near.Clear(); if (_mark.Length < Boxes.Count) _mark = new int[Boxes.Count + 64]; _sn++; for (int j = Math.Max(0, Bc(z - r)); j <= Math.Min(BN - 1, Bc(z + r)); j++) for (int i = Math.Max(0, Bc(x - r)); i <= Math.Min(BN - 1, Bc(x + r)); i++) for (int k = _bs[j * BN + i]; k < _bs[j * BN + i + 1]; k++) { int q = _bi[k]; if (_mark[q] == _sn) continue; _mark[q] = _sn; _near.Add(q); } }
    void Quake(Battle b, int hi, Vector3 p, float w, float c, float small, bool inside, int house)
    {
        var H = D.Houses[hi]; if (H.Hard || Houses_(hi)) return; H.Local(p.X, p.Z, out float X, out float Z); bool on = MathF.Abs(X) < H.W / 2 && MathF.Abs(Z) < H.D / 2, inn = inside && (house == hi || house < 0 && on); var M = H.Mat; float R = M.Bl * c * (inn ? 1.35f : 1), y = p.Y - H.By;
        float ox = MathF.Max(0, MathF.Abs(X) - H.W / 2), oz = MathF.Max(0, MathF.Abs(Z) - H.D / 2), oy = MathF.Max(0, y - H.H - 2), o = MathF.Sqrt(ox * ox + oz * oz + oy * oy); if (o > R * 1.15f) return; var v = new Vector3(H.X - p.X, 0, H.Z - p.Z); if (v.LengthSquared() > 1e-4f) v = Vector3.Normalize(v);
        if (H.Cored) { Erode(b, hi, X, Z, y, 2.1f * R * R * R * MathF.Max(0, 1 - o / R) * (on ? 1 : .7f) * small, R, v.X, v.Z); return; }
        float up = MathF.Max(0, y - H.H); for (int s = 0; s < 4; s++) { float L = HouseHurt.Len(H, s); int n = Math.Max(1, (int)MathF.Floor(L / 2.2f + .5f)); for (int i = 0; i < n; i++) { float u = ((i + .5f) / n - .5f) * L, ex = ((s & 1) == 0 ? u : s == 1 ? H.W / 2 : -H.W / 2) - X, ez = ((s & 1) == 1 ? u : s == 0 ? H.D / 2 : -H.D / 2) - Z, d2 = MathF.Max(.36f, ex * ex + ez * ez + up * up), ls = MathF.Min(1, R * R / d2 * .62f) * small; if (ls < .01f || Houses[hi] is { } q && q.K[s][i] <= 0) continue; Wear(b, hi, s, i, ls, p, v, 0); if (Houses_(hi)) return; } }
        float ry = R / MathF.Max(1.2f, H.H - y), rl = MathF.Min(.6f, ry * ry * .5f * 20 / (20 + .4f * H.W * H.D)) * small; if (rl > .01f && !H.Ruined && Houses[hi] is not { RoofGone: true }) { Do(b, new Ev { T = EvT.WallHit, A = hi, B = -1, C = -1, P = p, V = v, G = MathF.Max(0, (Houses[hi]?.Roof ?? 1) - rl) }); Lid(b, hi); if (Houses_(hi)) return; }
        if ((Houses[hi]?.Fire ?? 0) <= 0 && Dice(b).P(M.Fi * .7f * (inn ? 1.5f : .7f) * small * (Damp(b) > 0 ? .3f : 1))) Kindle(b, hi);                                              // 碎木、干草、灶火
    }

    // ================ 地面 ================
    // r、d 是坑的半径和深（米）。水里、桥上、屋里不留坑；战壕挨了重炮有六成机会塌方
    public void Dig(Battle b, float x, float z, float r, float d)
    {
        if (!(r >= .35f && MathF.Abs(x) <= D.Radius - 10 && MathF.Abs(z) <= D.Radius - 10) || At(x, z) is 3 or 4 or 7 || InBox(x, z) >= 0) return; int cave = r > 1.3f && D.TrenchId != null && Deep(x, z) > .9f && Dice(b).P(.6f) ? 1 : 0; Do(b, new Ev { T = EvT.Crater, P = new(x, Y(x, z), z), F = r, G = d > 0 ? d : .36f * r + .12f, C = cave }); Touch(x, z, r * 1.8f);
    }
    static float Hs(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + 7 * 144269); h = (h ^ h >> 13) * 1274126177; h = (h ^ h >> 16) * 2246822519; return ((h ^ h >> 15) & 0xffffff) / 16777216f; } }
    static float Noise(float x, float y) { int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float f = x - i, g = y - j, u = f * f * (3 - 2 * f), v = g * g * (3 - 2 * g); return (Hs(i, j) * (1 - u) + Hs(i + 1, j) * u) * (1 - v) + (Hs(i, j + 1) * (1 - u) + Hs(i + 1, j + 1) * u) * v; }
    void Stamp(float x, float z, float r, float dep, bool cave)
    {
        int N = D.Detail; NeedDet(); float Rm = r * 1.75f; int i0 = Math.Max(0, (int)MathF.Floor((x - Rm + D.Radius) * 2)), i1 = Math.Min(N - 1, (int)MathF.Ceiling((x + Rm + D.Radius) * 2)), j0 = Math.Max(0, (int)MathF.Floor((z - Rm + D.Radius) * 2)), j1 = Math.Min(N - 1, (int)MathF.Ceiling((z + Rm + D.Radius) * 2)), sd = (int)(x * 31 + z * 17) & 4095; var X = Det;
        for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                float dx = i * .5f - D.Radius - x, dz = j * .5f - D.Radius - z, d = M0.Hyp(dx, dz) / r * (1 + .22f * (Noise(dx * 1.1f + sd, dz * 1.1f) - .5f)); if (d > 1.75f) continue; ref short o = ref X[j * N + i];
                float d2 = d * d, v = d < 1 ? -dep * (1 - d2) * (1 - .25f * d) + dep * .26f * d2 * d2 * d2 : dep * .26f * MathF.Exp(-(d - 1) * (d - 1) / .1024f), n = v < 0 ? cave && o < -60 ? o * .45f : MathF.Min(o, o * .45f + v * 100) : o < -60 ? o : MathF.Max(o, o * .6f + v * 100); o = (short)Math.Clamp(n, -230, 90); // 塌方：土把沟填浅
            }
        float e = r * 1.8f; if (ReferenceEquals(Crop, D.Crop)) Crop = (byte[])D.Crop.Clone(); for (int j = Math.Max(0, (int)((z - e + D.Border) / 4)); j <= Math.Min(D.Grid - 1, (int)((z + e + D.Border) / 4)); j++) for (int i = Math.Max(0, (int)((x - e + D.Border) / 4)); i <= Math.Min(D.Grid - 1, (int)((x + e + D.Border) / 4)); i++) { _dm[j * D.Grid + i] = true; Crop[j * D.Grid + i] = 0; }
        if (r > .87f) { float kg = MathF.Pow(r / .6f, 1 / .34f); for (int i = 0; i < BagGone.Length; i++) { var g = D.Bags[i]; if (!BagGone[i] && M0.Hyp(g.X - x, g.Z - z) < r + .35f * g.L && Hs(i, Craters.Count) < kg / 14) BagGone[i] = true; } } // 沙袋、拒马：3 千克以上的弹才掀得动，14 千克的必定掀掉。两份状态的坑数一样，所以抽签也一样
        Craters.Add(new Crater(x, z, r, dep, r > 1.3f && (At(x, z) == 5 || _wetc && r > 2))); Version++;
    }
    // 离 (x,z) 走一步要慢多少：1 平地；弹坑的坡、坑底的泥水会拖慢。战壕不算，进出战壕由步兵自己掌握
    public float Going(float x, float z, float x1, float z1)
    {
        if (_dm == null) return 1; int c = D.Index(x1, z1); if (c < 0 || !_dm[c] || D.TrenchId != null && Trench(x1, z1)) return 1; float a = Dt(x, z), b = Dt(x1, z1), l = MathF.Max(.02f, M0.Hyp(x1 - x, z1 - z)), s = (b - a) / l, k = 1 / (1 + 1.6f * MathF.Max(0, s > 0 ? s - .15f : -.5f * s - .15f)); if (b < -.45f && Soggy(x1, z1)) k *= .5f; return MathF.Max(.3f, k);
    }
    bool Trench(float x, float z) { int i = (int)((x + D.Radius) / 4), j = (int)((z + D.Radius) / 4); return i >= 0 && j >= 0 && i < (D.Radius / 2) && j < (D.Radius / 2) && D.TrenchId[j * (D.Radius / 2) + i] >= 0; }
    bool Soggy(float x, float z) => At(x, z) == 5 || _wetc;

    // 铁丝网：r 米以内的几段断开
    public void CutWire(Battle b, float x, float z, float r)
    {
        if (Wire == null) return; float e = r + 3.6f; bool any = false; for (int j = Math.Max(0, (int)((z - e + D.Radius) / 2)); !any && j <= Math.Min(D.Radius - 1, (int)((z + e + D.Radius) / 2)); j++) for (int i = Math.Max(0, (int)((x - e + D.Radius) / 2)); i <= Math.Min(D.Radius - 1, (int)((x + e + D.Radius) / 2)); i++) if (Wire[j * D.Radius + i] == 3) { any = true; break; } if (!any) return;
        any = false; for (int i = 0; i < WireGone.Length && !any; i++) any = !WireGone[i] && M0.Hyp(D.WireSegs[i].X - x, D.WireSegs[i].Z - z) <= r + 1.6f; if (!any) return; Do(b, new Ev { T = EvT.WireCut, P = new(x, Y(x, z), z), F = r }); Touch(x, z, r + 4);
    }
    void Mark(WireSeg e, byte v) { float L = MathF.Max(.01f, M0.Hyp(e.X1 - e.X0, e.Z1 - e.Z0)), nx = -(e.Z1 - e.Z0) / L, nz = (e.X1 - e.X0) / L; for (float a = 0; a <= L; a++) for (float q = -e.W / 2; q <= e.W / 2; q++) { int i = (int)MathF.Floor((e.X0 + (e.X1 - e.X0) * a / L + nx * q + D.Radius) / 2), j = (int)MathF.Floor((e.Z0 + (e.Z1 - e.Z0) * a / L + nz * q + D.Radius) / 2); if (i >= 0 && j >= 0 && i < D.Radius && j < D.Radius) Wire[j * D.Radius + i] = v; } }

    // 矮墙、栅栏、树篱：开出两倍 r 宽的口子（按 4 米格去掉地面代码 9）。壕沟不受影响
    public void Flatten(Battle b, float x, float z, float r, float dx, float dz)
    {
        if (!Fence(x, z, r)) return; bool line = false; foreach (var l in D.Lines) if (l.K is "w" or "f" or "h" && l.L.At(x, z).D < r + 1.5f) { line = true; break; } if (!line) return;
        Do(b, new Ev { T = EvT.WallCut, A = -1, P = new(x, D.Bare(x, z), z), V = new(dx, 0, dz), F = r }); Touch(x, z, r + 3);
    }
    bool Fence(float x, float z, float r) { r *= .7f; return At(x, z) == 9 || At(x - r, z) == 9 || At(x + r, z) == 9 || At(x, z - r) == 9 || At(x, z + r) == 9; }

    // ================ 树、木栅、碉堡 ================
    public void Fell(Battle b, int trunk, float dx, float dz)
    {
        if (Down(trunk)) return; float l = M0.Hyp(dx, dz); if (l < 1e-3f) { dx = 1; dz = 0; l = 1; } float x = D.Trunk[trunk * 3], z = D.Trunk[trunk * 3 + 1]; Do(b, new Ev { T = EvT.TreeFall, A = trunk, P = new(x, Y(x, z), z), V = new(dx / l, 0, dz / l), F = D.Trunk[trunk * 3 + 2] }); Touch(x, z, 3);
    }
    bool Bole(Battle b, in LandHit h, ref Vector3 p, ref Vector3 v, float sp, Vector3 dir, float mass, float cal, float filler)
    {
        if (Down(h.Id)) return false; float r = D.Trunk[h.Id * 3 + 2], t = h.Depth > 0 ? h.Depth : 1.6f * r, d = Depth(mass, cal, sp, WoodA, WoodB); if (cal * 1.3f > 1.1f * r && d > t * .6f) Fell(b, h.Id, dir.X, dir.Z);        // 打断一半多的木头，树就倒
        if (filler > 0 && cal >= .03f || d <= t) return true; v *= MathF.Sqrt(MathF.Max(.02f, 1 - t / d)); p += dir * t; return v.Length() < 20;
    }
    // 木栅：一根根原木。实心弹打断一两根接着飞；断得多了这一段就倒
    bool Pales(Battle b, int id, Vector3 p, ref Vector3 v, float sp, Vector3 dir, float mass, float cal, float filler)
    {
        float d = Depth(mass, cal, sp, WoodA, WoodB); bool he = filler > 0 && cal >= .03f; if (cal >= .03f) Post(b, id, he ? .5f + filler : .16f + cal, dir, p); if (he || d <= .26f) return true; v *= MathF.Sqrt(MathF.Max(.02f, 1 - .26f / d)); return v.Length() < 20;
    }
    void Post(Battle b, int id, float loss, Vector3 dir, Vector3 p) { if (Boxes[id].Gone) return; float k = MathF.Max(0, Stake[id] - loss); dir.Y = 0; float l = dir.Length(); Do(b, new Ev { T = EvT.WallCut, A = id, P = p, V = l > 1e-3f ? dir / l : Vector3.UnitX, G = k }); if (k <= 0) Touch(Boxes[id].X, Boxes[id].Z, 6); }
    // 车、大象、撞木顶在木栅上：force 牛。直径 24 厘米的原木一根约 8 万牛顶断（估计），推倒一段要同时顶开几根
    public void Shove(Battle b, int box, float force, Vector3 dir) { var q = Boxes[box]; if (!q.Thin || q.Gone || force < 3e4f) return; Post(b, box, force / 1.6e5f * C.DT * 4, dir, new(q.X, q.Y, q.Z)); }
    void Bunker(Battle b, Box q, Vector3 p, Vector3 v, float mass, float cal) { float d = Depth(mass, cal, v.Length(), ConA, ConB); if (cal < .03f || d < .05f) return; PillHurt(b, q, mass > 30 ? 46 : mass > 14 ? 17 : mass > 8 ? 8 : cal > .06f ? 5 : 2, p); Occupants(b, q, MathF.Min(.4f, mass * .004f)); } // 每发崩落的混凝土也伤人
    void PillHurt(Battle b, Box q, float loss, Vector3 p) { float o = PillHp[q.Pill]; if (o <= 0 || loss < .5f) return; float g = MathF.Max(0, o - loss); Do(b, new Ev { T = EvT.PillHit, A = q.Pill, P = p, G = g }); if (g <= 0) { Touch(q.X, q.Z, q.R + 3); Occupants(b, q, .7f); } }
    void Occupants(Battle b, Box q, float chance) { foreach (int i in b.Grid.Around(q.X, q.Z, q.R + 1)) if (b.M.Here(i) && q.Has(b.M.X[i], b.M.Z[i], .1f)) { var r = b.Rng(i, Use.House, 3 + _rn++); if (r.P(chance)) b.Hurt(i, r.P(.5f) ? Outcome.Dead : Outcome.Disabled, Cause.Collapse, ByMan, ByUnit, ByFac, q.X, q.Z); } }
    // 重车撞房子：正面碰到的墙板按冲量掉。mass 千克
    public void Ram(Battle b, int box, Vector3 p, Vector3 v, float mass)
    {
        var q = Boxes[box]; if (q.Gone || q.Thin || q.Pill >= 0 || q.Hs.Length == 0) return; int hi = HouseOf(q, p.X, p.Z); var H = D.Houses[hi]; if (H.Hard || H.Cored || Houses_(hi)) return; H.Local(p.X, p.Z, out float X, out float Z); float ex = MathF.Abs(X) - H.W / 2, ez = MathF.Abs(Z) - H.D / 2; int s = ez > ex ? Z > 0 ? 0 : 2 : X > 0 ? 1 : 3; float L = HouseHurt.Len(H, s), u = (s & 1) == 0 ? X : Z; int n = Hurt(hi).K[s].Length, i = Math.Clamp((int)((u / L + .5f) * n), 0, n - 1);
        float ls = 1.3f * mass * M0.Hyp(v.X, v.Z) / (SigJ * (H.Mat.A / 5.4e7f) * MathF.Pow(MathF.Max(.03f, H.Mat.T), 1.5f)); if (ls > .05f) Wear(b, hi, s, i, MathF.Min(1, ls), p, v, 0);
    }

    // ================ 院子（可以驻守的围墙） ================
    public int FortAt(float x, float z, float e = 0) { for (int f = 0; f < D.Forts.Length; f++) { var F = D.Forts[f]; if (x > F.X0 - e && x < F.X1 + e && z > F.Z0 - e && z < F.Z1 + e) return f; } return -1; }
    // 线段穿不穿过院墙（2.2 米高，已经倒了的和南北两面正中的门不算）。Id = −1−院子号，可以直接交给 Smack
    public bool RayFort(Vector3 a, Vector3 to, out LandHit h)
    {
        h = default; float best = 2; var v = to - a; for (int f = 0; f < D.Forts.Length; f++) { var F = D.Forts[f]; if (MathF.Max(a.X, to.X) < F.X0 || MathF.Min(a.X, to.X) > F.X1 || MathF.Max(a.Z, to.Z) < F.Z0 || MathF.Min(a.Z, to.Z) > F.Z1) continue; for (int s = 0; s < 4; s++) { bool zx = (s & 1) == 0; float w = zx ? v.Z : v.X, o = zx ? a.Z : a.X, at = s == 0 ? F.Z1 : s == 1 ? F.X1 : s == 2 ? F.Z0 : F.X0; if (MathF.Abs(w) < 1e-6f) continue; float t = (at - o) / w; if (t < 0 || t > 1 || t >= best) continue; var p = a + v * t; float u = zx ? p.X - (F.X0 + F.X1) / 2 : p.Z - (F.Z0 + F.Z1) / 2; if (MathF.Abs(u) > (zx ? F.X1 - F.X0 : F.Z1 - F.Z0) / 2 || p.Y > D.Bare(p.X, p.Z) + 2.2f || FortOpen(f, s, u)) continue; best = t; h = new LandHit { What = HitWhat.Box, T = t, P = p, N = s switch { 0 => Vector3.UnitZ, 1 => Vector3.UnitX, 2 => -Vector3.UnitZ, _ => -Vector3.UnitX }, Id = -1 - f, Depth = F.T }; } }
        return best <= 1;
    }
    public bool FortOpen(int fort, int side, float u) { var F = D.Forts[fort]; if ((side & 1) == 0 && MathF.Abs(u) < 1.9f) return true; var d = Forts[fort]; if (d == null) return false; var K = d.K[side]; float L = (side & 1) == 0 ? F.X1 - F.X0 : F.Z1 - F.Z0; return K[Math.Clamp((int)((u / L + .5f) * K.Length), 0, K.Length - 1)] <= 0; }
    // 打在院墙上：返回值同 Smack。打穿了接着飞，炮弹钻进去一两米才炸；枪弹打不坏墙，可是布帐、木板挡不住它
    bool HitFort(Battle b, int fort, ref Vector3 p, ref Vector3 v, Vector3 n, float mass, float cal, float filler)
    {
        var M = FMat(fort); float sp = v.Length(), d = Depth(mass, cal, sp, M.A, M.B); var dir = v / sp; float T = D.Forts[fort].T / MathF.Max(.35f, MathF.Abs(Vector3.Dot(dir, n))); if (filler > 0) d = MathF.Min(d, 4 * cal); bool thru = d > T;
        if (cal >= .03f) { float rk = cal * .5f + (thru ? M.Sp * MathF.Min(T, 1) : MathF.Min(d, 1) * M.Sp * .8f); FortWear(b, fort, p.X, p.Z, MathF.Min(.8f, C.PI * rk * rk / 4.5f * 3 * M.Cr * (thru ? 1 : .5f)), 0); }
        if (!thru) return true; v *= MathF.Sqrt(MathF.Max(.02f, 1 - T / d)); p += dir * T; if (filler <= 0) return v.Length() < 20; p += dir * (1.2f + 1.6f * Dice(b).F()); p.Y = MathF.Max(p.Y, D.Bare(p.X, p.Z) + .1f); return true;
    }
    void FortWear(Battle b, int f, float x, float z, float k, float R)
    {
        var d = HurtF(f); var F = d.F; float X = x - (F.X0 + F.X1) / 2, Z = z - (F.Z0 + F.Z1) / 2, w = (F.X1 - F.X0) / 2, h = (F.Z1 - F.Z0) / 2, o = d.Ruin; bool any = false;
        for (int s = 0; s < 4; s++) { var K = d.K[s]; float L = (s & 1) == 0 ? 2 * w : 2 * h, pw = L / K.Length; for (int i = 0; i < K.Length; i++) { if (K[i] <= 0) continue; float u = ((i + .5f) / K.Length - .5f) * L, a = (s & 1) == 0 ? u : s == 1 ? w : -w, c = (s & 1) == 1 ? u : s == 0 ? h : -h, r = M0.Hyp(a - X, c - Z); if (r > pw * .5f + MathF.Max(.8f, R)) continue; float q = R / MathF.Max(.7f, r - pw * .3f), g = K[i] - (R > 0 ? MathF.Min(1, q * q * .6f) : k); any = true; Do(b, new Ev { T = EvT.FortWall, A = f, B = s, C = i, P = new((F.X0 + F.X1) / 2 + a, F.Y, (F.Z0 + F.Z1) / 2 + c), G = g <= .3f ? 0 : g }); if (g <= .3f) Touch((F.X0 + F.X1) / 2 + a, (F.Z0 + F.Z1) / 2 + c, 4); } }
        if (!any) Core(b, f, d.Core - (R > 0 ? R * R * .016f : k * .13f) / MathF.Max(.6f, 4 * w * h / 1600), d.Fire);
        if (o < .35f && d.Ruin >= .35f) b.Say(new Ev { T = EvT.Msg, S = $"{F.Name}的墙被打开了几个大口子", Fac = 255, P = new(F.X, F.Y, F.Z) }); if (o < .75f && d.Ruin >= .75f) b.Say(new Ev { T = EvT.Msg, S = $"{F.Name}快被轰平了", Fac = 255, P = new(F.X, F.Y, F.Z) });
    }
    void Core(Battle b, int f, float core, float fire) { var F = D.Forts[f]; Do(b, new Ev { T = EvT.FortWall, A = f, B = -1, C = -1, P = new((F.X0 + F.X1) / 2, F.Y, (F.Z0 + F.Z1) / 2), F = fire, G = MathF.Max(0, core) }); }
    void Alight(Battle b, int f) { var d = HurtF(f); if (d.Fire > 0) return; Core(b, f, d.Core, .02f); b.Say(new Ev { T = EvT.Msg, S = $"{D.Forts[f].Name}起火了", Fac = 255, P = new(d.F.X, d.F.Y, d.F.Z) }); }

    // ================ 火 ================
    // strength 乘在材料的着火机会上：火箭 .15，燃烧弹、喷火器 1，火把泼油可以更大
    public void Ignite(Battle b, Vector3 p, float strength)
    {
        strength *= Damp(b) > 0 ? .3f : 1; Near(p.X, p.Z, 2); int best = -1; float bd = 1.5f; foreach (int id in _near) { var q = Boxes[id]; if (q.Gone || q.Thin || p.Y > q.Y + q.H + 1.5f) continue; foreach (int hi in q.Hs) { var h = D.Houses[hi]; if (Houses_(hi) || h.Mat.Fi <= 0 || (Houses[hi]?.Fire ?? 0) > 0) continue; h.Local(p.X, p.Z, out float x, out float z); float d = M0.Hyp(MathF.Max(0, MathF.Abs(x) - h.W / 2), MathF.Max(0, MathF.Abs(z) - h.D / 2)); if (d < bd) { bd = d; best = hi; } } }
        if (best >= 0) { if (Dice(b).P(D.Houses[best].Mat.Fi * strength)) Kindle(b, best); return; } int f = FortAt(p.X, p.Z, 1); if (f >= 0 && (Forts[f]?.Fire ?? 0) <= 0 && FMat(f).Fi > 0 && Dice(b).P(.05f * strength)) Alight(b, f);
    }
    void Kindle(Battle b, int hi) { var H = D.Houses[hi]; if (H.Mat.Fi <= 0 || H.Mat.Bs <= 0 || Houses[hi] is { } d && (d.Fire > 0 || d.Razed)) return; Do(b, new Ev { T = EvT.Ignite, A = hi, P = new(H.X, H.By + H.H * .6f, H.Z), F = .02f }); }
    // 每秒一次：草顶一分多钟烧穿，木屋烧塌，砖石屋只剩墙；挨得近的会引着，顺风的先着
    void Burn(Battle b)
    {
        float damp = Damp(b) > 0 ? .5f : 1; for (int n = Burning.Count - 1; n >= 0; n--)
        {
            int hi = Burning[n]; var d = Houses[hi]; var H = d.H; var M = H.Mat; var r = Dice(b); float f = d.Fire + M.Bs * damp * (.8f + .4f * r.F()); Do(b, new Ev { T = EvT.Ignite, A = hi, P = new(H.X, H.By + H.H * .6f, H.Z), F = f });
            if (f > .55f && f < 1.1f && r.P(.048f * M.Fi * (1 + .2f * M0.Hyp(b.Wind.X, b.Wind.Z)))) { int best = -1; float bd = 5; for (int i = 0; i < D.Houses.Length; i++) { var o = D.Houses[i]; float ex = o.X - H.X, ez = o.Z - H.Z; if (i == hi || ex * ex + ez * ez > 3600 || o.Mat.Fi <= .1f || Houses[i] is { } q && (q.Razed || q.Fire > 0)) continue; H.Local(o.X, o.Z, out float x, out float z); float l = MathF.Max(1, M0.Hyp(ex, ez)), g = M0.Hyp(MathF.Max(0, MathF.Abs(x) - H.W / 2), MathF.Max(0, MathF.Abs(z) - H.D / 2)) - MathF.Min(o.W, o.D) / 2 - (ex * b.Wind.X + ez * b.Wind.Z) / l * .4f; if (g < bd) { bd = g; best = i; } } if (best >= 0) Kindle(b, best); }
            if (f > 1 && !d.Razed) { if (M.Wood) Raze(b, hi, b.Wind.X, b.Wind.Z); else { if (!d.RoofGone) { Do(b, new Ev { T = EvT.WallHit, A = hi, B = -1, C = -1, P = new(H.X, H.By + H.H, H.Z), G = 0 }); Lid(b, hi); } for (int s = 0; s < 4; s++) for (int i = 0; i < d.K[s].Length && !d.Razed; i++) if (d.K[s][i] > 0 && r.P(.03f)) Wear(b, hi, s, i, .4f, new(H.X, H.By + 1, H.Z), default, 0); } }
            if (f > 1.9f) Do(b, new Ev { T = EvT.FireOut, A = hi, P = new(H.X, H.By, H.Z) });
        }
        if (Burning.Count > 0) { var M = b.M; for (int i = 0; i < M.N; i++) if (M.In[i] >= 0 && M.In[i] < Houses.Length && Houses[M.In[i]] is { Fire: > .55f and < 1.9f } h && M.Here(i)) { var r = b.Rng(i, Use.Burn, 1); if (r.P(.028f)) b.Hurt(i, r.P(.4f) ? Outcome.Dead : Outcome.Disabled, Cause.Fire, -1, -1, 255, h.H.X, h.H.Z); } }
        for (int f = 0; f < Forts.Length; f++) { var d = Forts[f]; if (d == null || d.Fire <= 0) continue; float n = d.Fire + .009f * damp; Core(b, f, d.Core - .0035f, n > 1.6f ? 0 : n); if (n is > .25f and < 1.1f) foreach (var u in b.Units) if (u.N > 0 && u.Form == Form.Garrison && u.X > d.F.X0 && u.X < d.F.X1 && u.Z > d.F.Z0 && u.Z < d.F.Z1) { u.Dm(Why.Fire, .1f); var r = Dice(b); if (r.P(.05f)) { int i = u.O + r.I(u.N0); if (b.M.Here(i)) b.Hurt(i, Outcome.Disabled, Cause.Fire, -1, -1, 255, d.F.X, d.F.Z); } } }
    }
    partial void StepX(Battle b)
    {
        ByMan = ByUnit = -1; ByFac = 255; if (b.Tick % C.HZ == 7) Burn(b); if (_touch.Count == 0) return; foreach (var q in _touch) { Nav?.Touch(q.X, q.Z, q.Y); Cover?.Ruined(q.X, q.Z, q.Y); } _touch.Clear();
    }

    // ================ 事件 → 状态（模拟和画面共用，这里不许有随机数，也不许看事件以外会变的东西） ================
    partial void ApplyX(in Ev e) => Set(e);
    void Set(in Ev e)
    {
        switch (e.T)
        {
            case EvT.Crater: Stamp(e.P.X, e.P.Z, e.F, e.G, e.C == 1); break;
            case EvT.WireCut: Cuts.Add((e.P.X, e.P.Z, e.F)); for (int i = 0; i < WireGone.Length; i++) if (!WireGone[i] && M0.Hyp(D.WireSegs[i].X - e.P.X, D.WireSegs[i].Z - e.P.Z) <= e.F + 1.6f) { WireGone[i] = true; Mark(D.WireSegs[i], 0); } for (int i = 0; i < WireGone.Length; i++) if (!WireGone[i] && M0.Hyp(D.WireSegs[i].X - e.P.X, D.WireSegs[i].Z - e.P.Z) < e.F + 12) Mark(D.WireSegs[i], 3); break; // 旁边没断的重新画上：两段会占同一格
            case EvT.WallHit: { var d = Hurt(e.A); if (e.B < 0) d.Roof = e.G; else { d.K[e.B][e.C] = e.G; d.Hot[e.B] = e.Time; } if (e.F > 0) { d.H.Local(e.P.X, e.P.Z, out float x, out float z); if (d.Holes.Count >= 60) { d.Holes.RemoveAt(0); d.Thru.RemoveAt(0); } d.Holes.Add(new(x, e.P.Y - d.H.By, z, e.F)); d.Thru.Add(e.Fac != 1); } break; }
            case EvT.PanelFall: { var d = Hurt(e.A); d.K[e.B][e.C] = 0; int n = d.K[0].Length + d.K[1].Length + d.K[2].Length + d.K[3].Length; Lean(d, e.B, e.C, -1); Lean(d, e.B, e.C, 1); if (!d.H.Cored) d.Roof = MathF.Max(0, d.Roof - .7f / n); break; }
            case EvT.RoofFall: { var d = Hurt(e.A); d.Roof = 0; d.RoofGone = true; break; }
            case EvT.Core: { var d = Hurt(e.A); if (d.A == null) break; (e.B == 0 ? d.A : d.B)[e.C] = e.G; if (!d.Razed) CoreBoxes(e.A); break; }
            case EvT.Raze: Rubble(e); break;
            case EvT.Ladder: Ladders.Add(new Ladder { H = e.A, Side = e.B, U = e.F, T = e.G }); break;
            case EvT.Ignite: if (e.A >= 0) { var d = Hurt(e.A); if (d.Fire <= 0) Burning.Add(e.A); d.Fire = e.F; } break;
            case EvT.FireOut: if (e.A >= 0) { Hurt(e.A).Fire = 2; Burning.Remove(e.A); } break;
            case EvT.FortWall: { var d = HurtF(e.A); if (e.B < 0) { d.Core = e.G; d.Fire = e.F; } else d.K[e.B][e.C] = e.G; int f = 0, n = 0; foreach (var K in d.K) foreach (float k in K) { n++; if (k <= 0) f++; } d.Ruin = M0.Clamp01(.6875f * f / n + .6f * (1 - d.Core)); break; }
            case EvT.PillHit: PillHp[e.A] = e.G; if (e.G <= 0) { for (int i = 0; i < Boxes.Count; i++) if (Boxes[i].Pill == e.A) Kill(i); Bin(); } break;
            case EvT.TreeFall: (TrunkGone ??= new bool[D.TrunkNext.Length])[e.A] = true; Felled.Add((e.A, e.Time, e.V.X, e.V.Z)); break;
            case EvT.WallCut: if (e.A >= 0) { Stake[e.A] = e.G; if (e.G <= 0) { Kill(e.A); Bin(); } } else { Gaps.Add((e.P.X, e.P.Z, e.F)); float r = e.F * .7f; for (int i = 0; i < 9; i++) { int c = D.Index(e.P.X + (i % 3 - 1) * r, e.P.Z + (i / 3 - 1) * r); if (c >= 0 && Code[c] == 9) Code[c] = 0; } Version++; } break;
        }
    }
    // 一片墙倒了，旁边的跟着受力。墙角两边也相连
    static void Lean(HouseHurt d, int s, int i, int o)
    {
        int j = i + o; if (j < 0) (s, j) = s switch { 0 => (3, d.K[3].Length - 1), 1 => (2, d.K[2].Length - 1), 2 => (3, 0), _ => (2, 0) }; else if (j >= d.K[s].Length) (s, j) = s switch { 0 => (1, d.K[1].Length - 1), 1 => (0, d.K[0].Length - 1), 2 => (1, 0), _ => (0, 0) };
        if (d.K[s][j] > 0) d.K[s][j] = MathF.Max(.02f, d.K[s][j] - .1f * d.H.Mat.Cr);
    }
    void Rubble(in Ev e)
    {
        var d = Hurt(e.A); if (d.Razed) return; var H = d.H; d.Razed = d.RoofGone = true; d.Roof = 0; d.T0 = e.Time; for (int s = 0; s < 4; s++) Array.Clear(d.K[s]);
        int n = Boxes.Count; for (int i = 0; i < n; i++)
        {
            var q = Boxes[i]; if (q.Gone || Array.IndexOf(q.Hs, e.A) < 0) continue; if (q.Hs.Length == 1) { Kill(i); continue; }
            int at = i; bool used = false; _slot.Clear(); for (int k = 0; k <= q.Hs.Length; k++) { if (k < q.Hs.Length && !Houses_(q.Hs[k])) { _slot.Add(q.Hs[k]); continue; } if (_slot.Count == 0) continue; var b = Row(_slot); _slot.Clear(); if (!used) { used = true; b.Id = at; Boxes[at] = b; } else { b.Id = Boxes.Count; Boxes.Add(b); } } if (!used) Kill(at); // 连排的只塌这一间，两头的还挡着
        }
        for (int j = (int)((H.Z - H.R + D.Border) / 4) - 1; j <= (int)((H.Z + H.R + D.Border) / 4) + 1; j++) for (int i = (int)((H.X - H.R + D.Border) / 4) - 1; i <= (int)((H.X + H.R + D.Border) / 4) + 1; i++) { if (i < 0 || j < 0 || i >= D.Grid || j >= D.Grid) continue; H.Local(2 - D.Border + 4 * i, 2 - D.Border + 4 * j, out float x, out float z); if (MathF.Abs(x) < H.W / 2 && MathF.Abs(z) < H.D / 2 && Code[j * D.Grid + i] is not (3 or 4 or 7)) Code[j * D.Grid + i] = 10; } int c = D.Index(H.X, H.Z); if (c >= 0 && Code[c] is not (3 or 4 or 7)) Code[c] = 10; // 乱石
        Bin();
    }

    // ================ 给步兵、掩体、寻路问的 ================
    public bool Razed(int house) => Houses[house] is { Razed: true };
    // 这面墙的 u 处（沿墙坐标，同 Opening.U）是不是已经倒了，人能走过去
    public bool Breached(int house, int side, float u) { var d = Houses[house]; if (d == null) return false; if (d.Razed) return true; var K = d.K[side]; int i = (int)((u / HouseHurt.Len(d.H, side) + .5f) * (d.A != null ? d.A.Length : K.Length)); if (d.A == null) return K[Math.Clamp(i, 0, K.Length - 1)] <= 0; i = Math.Clamp(i, 0, d.A.Length - 1); return (side & 1) == 0 && !Span(d.H, i, d.A.Length) && MathF.Max(d.A[i], d.B[i]) * d.H.H <= LOW; }
    // 这个门、窗还在不在：墙倒了、房子塌了就不在了
    public bool OpeningOk(int house, in Opening o) => Houses[house] is not { } d || !d.Razed && !(d.RoofGone && o.Y > d.H.H) && !Breached(house, o.Side, o.U);
    public bool WindowOk(int house, RoomPlan.Win w) => Houses[house] is not { } d || !d.Razed && !Breached(house, w.S, w.U) && Room(house, w.R) != RoomSt.Gone;
    public RoomSt Room(int house, int room)
    {
        var d = Houses[house]; if (d == null) return D.Houses[house].Ruined ? RoomSt.Open : RoomSt.Ok; if (d.Razed) return RoomSt.Gone; if (d.Fire is > .55f and < 1.9f) return RoomSt.Burn; var P = d.H.Rooms; if (P == null || room < 0 || room >= P.Rm.Length) return d.RoofGone ? RoomSt.Open : RoomSt.Ok; var r = P.Rm[room]; bool top = r.F == P.Fl.Length - 1; if (d.RoofGone && top && r.F > 0) return RoomSt.Gone; // 屋顶砸穿了顶层楼板
        int n = 0, f = 0; for (int s = 0; s < 4; s++) { if (s == 0 ? r.Z1 < P.Iz - .1f : s == 1 ? r.X1 < P.Ix - .1f : s == 2 ? r.Z0 > -P.Iz + .1f : r.X0 > -P.Ix + .1f) continue; var K = d.K[s]; float L = HouseHurt.Len(d.H, s), a = (s & 1) == 0 ? r.X0 : r.Z0, b = (s & 1) == 0 ? r.X1 : r.Z1; for (int i = 0; i < K.Length; i++) { float u = ((i + .5f) / K.Length - .5f) * L; if (u < a || u > b) continue; n++; if (K[i] <= 0) f++; } }
        return r.F > 0 && n > 0 && f * 3 > n * 2 ? RoomSt.Gone : d.RoofGone && top || n > 0 && f * 2 > n ? RoomSt.Open : RoomSt.Ok;                                          // 楼上三面墙倒了两面，楼板也没了
    }
    // 房屋、城墙现在有哪些走得过去的破口。城墙的两头分别是里外两侧
    public int Breaches(int house, List<Gap> o)
    {
        var d = Houses[house]; if (d == null || d.Razed) return 0; int c0 = o.Count; var H = d.H; bool core = d.A != null; for (int s = 0; s < (core ? 1 : 4); s++) { float L = HouseHurt.Len(H, s); int n = core ? d.A.Length : d.K[s].Length, a = -1; for (int i = 0; i <= n; i++) { bool g = i < n && (core ? !Span(H, i, n) && MathF.Max(d.A[i], d.B[i]) * H.H <= LOW : d.K[s][i] <= 0); if (g && a < 0) a = i; if (g || a < 0) continue; float u = ((a + i) * .5f / n - .5f) * L, w = (i - a) * L / n; Spot(H, s, u, 0, out float x, out float z); Spot(H, s, u, .85f, out float ox, out float oz); float ix, iz; if (core) H.World(u, -H.D / 2 - .85f, out ix, out iz); else Spot(H, s, u, -(H.Mat.T + .62f), out ix, out iz); float l = M0.Hyp(ox - x, oz - z); o.Add(new Gap { House = house, Side = s, U = u, W = w, X = x, Z = z, Nx = (ox - x) / l, Nz = (oz - z) / l, Ox = ox, Oz = oz, Ix = ix, Iz = iz }); a = -1; } }
        return o.Count - c0;
    }
    // 整份状态的指纹：测试里比模拟和画面两份是不是一样
    public ulong Hash()
    {
        ulong h = 14695981039346656037; void U(ulong v) { h = (h ^ v) * 1099511628211; } void F(float v) => U(BitConverter.SingleToUInt32Bits(v)); void Fs(float[] a) { if (a == null) { U(9); return; } foreach (float v in a) F(v); } void By(ReadOnlySpan<byte> a) { var q = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(a); foreach (ulong v in q) U(v); for (int i = q.Length * 8; i < a.Length; i++) U(a[i]); }
        if (Det != null) By(System.Runtime.InteropServices.MemoryMarshal.AsBytes<short>(Det)); By(Code); if (Wire != null) By(Wire); By(Crop); U((ulong)Boxes.Count); foreach (var b in Boxes) { F(b.X); F(b.Z); F(b.C); F(b.S); F(b.W); F(b.D); F(b.H); F(b.R); F(b.Y); F(b.Lo); foreach (int i in b.Hs) U((ulong)i); }
        for (int n = 0; n < Houses.Length; n++) { var d = Houses[n] ?? new HouseHurt(D.Houses[n]); foreach (var k in d.K) Fs(k); Fs(d.Hot); F(d.Roof); F(d.Fire); F(d.T0); U((d.RoofGone ? 1u : 0) + (d.Razed ? 2u : 0)); foreach (var q in d.Holes) { F(q.X); F(q.Y); F(q.Z); F(q.W); } Fs(d.A); Fs(d.B); }
        for (int n = 0; n < Forts.Length; n++) { var d = Forts[n] ?? new FortHurt(D.Forts[n]); foreach (var k in d.K) Fs(k); F(d.Core); F(d.Ruin); F(d.Fire); } Fs(PillHp); Fs(Stake); foreach (var c in Craters) { F(c.X); F(c.Z); F(c.R); F(c.D); U(c.Wet ? 1u : 0); } foreach (var c in Cuts) { F(c.x); F(c.z); F(c.r); } foreach (var c in Gaps) { F(c.x); F(c.z); F(c.r); } foreach (var c in Felled) { U((ulong)c.trunk); F(c.t); F(c.dx); F(c.dz); } foreach (int i in Burning) U((ulong)i); if (TrunkGone != null) foreach (bool q in TrunkGone) U(q ? 1u : 0); foreach (bool q in WireGone) U(q ? 1u : 0); foreach (bool q in BagGone) U(q ? 1u : 0); return h;
    }
}

// 地形、房屋变了，附近的掩体位置要重新看一遍。掩体模块用 partial 实现 RuinedX
public sealed partial class Cover { public void Ruined(float x, float z, float r) => RuinedX(x, z, r); partial void RuinedX(float x, float z, float r); }