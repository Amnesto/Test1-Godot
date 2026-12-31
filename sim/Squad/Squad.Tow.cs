using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim;

// 拉炮：一战的炮和二战的大半火炮用马，二战英美的炮、88、Pak 40 和 1950 年以后的炮用汽车。炮架好了，马和车退到后头隐蔽处歇着；要挪远了才过来挂炮，人坐上去走。
// 规矩照网页版 w1_tow.js、limber.js。网页版没有汽车，这里汽车走同一套动作，换成车的尺寸和速度
public sealed partial class SquadBrain
{
    // 领头的走路线，后头几对马、前车、炮依次踩着它的脚印跟过去
    public sealed class Team
    {
        const float Pitch = 2.75f; const int PN = 192;                                           // 前后两对马隔多远；脚印最多记几个（隔 .3 米以上一个）
        public readonly bool Motor, Lob; public readonly int H, F, Rn; public readonly float Vw, Vr, Lg, SL, Hk, R0, Len;      // 几匹、并排几匹、几排；慢走、快走（米每秒）；炮轴到架尾环；领头的到前车轴；前车轴到挂钩；转弯半径；领头的到炮轴
        public uint Al; public int N; public float X, Z, D, V, Lx, Lz, Ld, HookT = -99, T0, Hd, Kx = float.NaN, Kz, Kd, Fx = float.NaN, Fz, Sit = 1; public byte Md, Tw; public bool On, Plan; // Al 按位：哪几匹还活着；L 前车轴；K 歇脚的地方；F 这条路照哪个炮位算的；Hd 挂好以后往哪走；Md 0 歇着 1 过来挂炮 2 挂上了 3 过不来 4 往家跑；Tw 0 没在拉 1 正在挂 2 拉着走
        public readonly Vector3[] R; public List<Vector2> Q; public int Qi; readonly Vector2[] _p = new Vector2[PN]; int _n, _e;          // R 每排马的 x、z、朝向；Q 要走的曲线，半米一个点

        public static Team Of(Kind k, Fit f)
        {
            var e = J.E(k.Raw, "tow"); if (e.ValueKind != JsonValueKind.Object) e = J.E(J.E(J.E(GameDb.Get.Raw, "resolved"), k.Id), "tow"); if (e.ValueKind == JsonValueKind.Object) return new Team(false, J.I(e, "h", 6), J.I(e, "f", 2), J.F(e, "v", 2.8f), J.F(e, "r", 4.6f), J.F(e, "lg", 2.4f), k.Lob);
            var w = f?.Main; if (w == null || k.Gen == Gen.Ww1 || k.Rk > 0) return null; float en = .5f * w.Ammo.M * w.Ammo.V0 * w.Ammo.V0; return k.Aag || en > 1e6f ? new Team(true, 1, 1, 4.2f, 8, 3.1f, k.Lob) : null;     // 炮口能量超过一百万焦的炮都重一吨以上，几个人推不远；37、47 毫米战防炮和九二式步兵炮推着走
        }
        Team(bool motor, int h, int f, float v, float r, float lg, bool lob) { Motor = motor; H = h; F = Math.Min(f, h); Rn = (h + F - 1) / F; Vw = v; Vr = r; Lg = lg; Lob = lob; SL = motor ? 3.9f : (Rn - 1) * Pitch + (F == 2 ? 2.42f : 2.02f); Hk = motor ? .95f : .28f; R0 = motor ? 7 : 4.2f; Len = SL + Hk + lg; N = h; Al = (1u << h) - 1; R = new Vector3[Rn]; }
        public bool Ok => N >= Math.Max(1, (int)MathF.Ceiling(H * .34f)); float Pace => Math.Clamp(.3f + .85f * N / H, .4f, 1);
        public void Set(float x, float z, float d) { X = x; Z = z; D = d; _n = _e = 0; for (float q = Len + 8; q > 0; q -= .5f) Mark(x - MathF.Sin(d) * q, z - MathF.Cos(d) * q); Q = null; V = 0; Rows(); }
        void Mark(float x, float z) { _p[_e] = new(x, z); _e = (_e + 1) % PN; if (_n < PN) _n++; }
        Vector2 At(float s) { float x = X, z = Z; for (int i = 1; i <= _n; i++) { var p = _p[(_e - i + PN) % PN]; float l = M0.Hyp(p.X - x, p.Y - z); if (l > 1e-6f && s <= l) return new(x + (p.X - x) * s / l, z + (p.Y - z) * s / l); s -= l; x = p.X; z = p.Y; } return new(x - MathF.Sin(D) * s, z - MathF.Cos(D) * s); }
        public void Rows()
        {
            for (int k = 0; k < Rn; k++) { float s = k * Pitch, d; var p = At(s); if (k == 0) { var b = At(1.1f); d = M0.Hyp(p.X - b.X, p.Y - b.Y) > .05f ? M0.Wrap(D + M0.Wrap(MathF.Atan2(p.X - b.X, p.Y - b.Y) - D) * .5f) : D; } else { var a = At(s - .8f); var b = At(s + .8f); d = MathF.Atan2(a.X - b.X, a.Y - b.Y); } R[k] = new(p.X, p.Y, d); } var w = R[Rn - 1]; var q = At(SL); Lx = q.X; Lz = q.Y; Ld = MathF.Atan2(w.X - q.X, w.Y - q.Y);
        }
        public Vector2 Hook => new(Lx - MathF.Sin(Ld) * Hk, Lz - MathF.Cos(Ld) * Hk);
        void Go(float x, float z, float d) { var q = _p[(_e - 1 + PN) % PN]; if (M0.Hyp(q.X - X, q.Y - Z) > .3f) Mark(X, Z); X = x; Z = z; D = M0.Wrap(d); }
        public void Speed(float w) { V += Math.Clamp(w - V, -(w > V ? 1.1f : 2) * DT, (w > V ? 1.1f : 2) * DT); if (w == 0 && V < .06f) V = 0; }
        public void Coast() { Speed(0); if (V > 0) Go(X + MathF.Sin(D) * V * DT, Z + MathF.Cos(D) * V * DT, D); }
        public void Path(List<Vector2> q) { Q = q; Qi = 0; }
        // 沿画好的曲线走；走完返回 true
        public bool Follow(float vm)
        {
            if (Q == null || Qi >= Q.Count) { Speed(0); Q = null; return true; } float rem = 0, x = X, z = Z, d = D; for (int i = Qi; i < Q.Count && rem <= 24; i++) { rem += M0.Hyp(Q[i].X - x, Q[i].Y - z); x = Q[i].X; z = Q[i].Y; } Speed(MathF.Min(vm * Pace, MathF.Sqrt(2.4f * rem) + .12f)); float s = V * DT; x = X; z = Z; while (s > 0 && Qi < Q.Count) { var q = Q[Qi]; float l = M0.Hyp(q.X - x, q.Y - z); if (l > 1e-5f) d = MathF.Atan2(q.X - x, q.Y - z); if (l <= s) { x = q.X; z = q.Y; s -= l; Qi++; } else { x += (q.X - x) / l * s; z += (q.Y - z) / l * s; s = 0; } } Go(x, z, D + Math.Clamp(M0.Wrap(d - D), -.2f, .2f)); if (Qi < Q.Count) return false; Q = null; return true;
        }
        // 炮挂在后头：炮尾朝前拖着走
        public void Drag(GunPiece g) { var h = Hook; float dx = h.X - g.X, dz = h.Y - g.Z, l = MathF.Max(1e-4f, M0.Hyp(dx, dz)), ox = g.X, oz = g.Z; dx /= l; dz /= l; g.X = h.X - dx * Lg; g.Z = h.Y - dz * Lg; g.Dir = M0.Wrap(MathF.Atan2(dx, dz) + C.PI); g.Odo -= (g.X - ox) * dx + (g.Z - oz) * dz; g.Moving = V > .05f; }
        // 倒下一匹：k 是第几排，−1 随便哪排
        public bool Lose(int k, ref Rand r, out Vector3 at) { int n = 0, i; at = default; for (i = 0; i < H; i++) if ((Al >> i & 1) != 0 && (k < 0 || i / F == k)) n++; if (n == 0) return false; n = r.I(n); for (i = 0; i < H; i++) if ((Al >> i & 1) != 0 && (k < 0 || i / F == k) && n-- == 0) break; Al &= ~(1u << i); N--; var w = R[i / F]; float o = F == 2 ? i % 2 != 0 ? -.56f : .56f : 0; at = new(w.X + MathF.Cos(w.Z) * o, 0, w.Y - MathF.Sin(w.Z) * o); return true; }
    }
    Team _team => A is { Own: var o, T: { Tw: > 0 } t } && o == this ? t : null;

    public string Towing => A?.T is { } t ? $"{(t.Tw == 1 ? "正在挂" : t.Tw == 2 ? "拉着走" : t.Md == 4 ? "往后跑" : "歇着")} {t.N}/{t.H}" : null;      // 界面、测试用

    // ---- 画路 ----
    // 杜宾斯曲线：从一个位置、朝向走到另一个位置、朝向，拐弯不小于半径 R 的最短路
    static readonly sbyte[][] Turns = [[1, 0, 1], [-1, 0, -1], [1, 0, -1], [-1, 0, 1], [-1, 1, -1], [1, -1, 1]];
    internal static void Curve(List<Vector2> P, float x0, float z0, float d0, float x1, float z1, float d1, float R)
    {
        static float Mod(float a) => (a % C.TAU + C.TAU) % C.TAU; float dx = (z1 - z0) / R, dy = (x1 - x0) / R, D = M0.Hyp(dx, dy), th = D > 1e-6f ? MathF.Atan2(dy, dx) : 0, a = Mod(d0 - th), b = Mod(d1 - th), sa = MathF.Sin(a), sb = MathF.Sin(b), ca = MathF.Cos(a), cb = MathF.Cos(b), cab = MathF.Cos(a - b), best = 1e9f, p2, u, v, W0 = 0, W1 = 0, W2 = 0; int w = 0;
        void Put(float t, float p, float q, int k) { float l = t + p + q + (Turns[k][2] != -1 && p > .2f ? 1.3f : 0); if (l < best) { best = l; W0 = t; W1 = p; W2 = q; w = k; } }             // 差不多长就都往同一边拐，免得相邻两队撞到一处
        p2 = 2 + D * D - 2 * cab + 2 * D * (sa - sb); if (p2 >= 0) { u = MathF.Atan2(cb - ca, D + sa - sb); Put(Mod(-a + u), MathF.Sqrt(p2), Mod(b - u), 0); }
        p2 = 2 + D * D - 2 * cab + 2 * D * (sb - sa); if (p2 >= 0) { u = MathF.Atan2(ca - cb, D - sa + sb); Put(Mod(a - u), MathF.Sqrt(p2), Mod(-b + u), 1); }
        p2 = -2 + D * D + 2 * cab + 2 * D * (sa + sb); if (p2 >= 0) { v = MathF.Sqrt(p2); u = MathF.Atan2(-ca - cb, D + sa + sb) - MathF.Atan2(-2, v); Put(Mod(-a + u), v, Mod(-Mod(b) + u), 2); }
        p2 = D * D - 2 + 2 * cab - 2 * D * (sa + sb); if (p2 >= 0) { v = MathF.Sqrt(p2); u = MathF.Atan2(ca + cb, D - sa - sb) - MathF.Atan2(2, v); Put(Mod(a - u), v, Mod(b - u), 3); }
        u = (6 - D * D + 2 * cab + 2 * D * (sa - sb)) / 8; if (MathF.Abs(u) <= 1) { v = Mod(C.TAU - MathF.Acos(u)); float t = Mod(a - MathF.Atan2(ca - cb, D - sa + sb) + v / 2); Put(t, v, Mod(a - b - t + v), 4); }
        u = (6 - D * D + 2 * cab + 2 * D * (-sa + sb)) / 8; if (MathF.Abs(u) <= 1) { v = Mod(C.TAU - MathF.Acos(u)); float t = Mod(-a - MathF.Atan2(ca - cb, D + sa - sb) + v / 2); Put(t, v, Mod(Mod(b) - a - t + v), 5); }
        float x = x0, z = z0, d = d0; for (int i = 0; i < 3; i++) { float l = (i == 0 ? W0 : i == 1 ? W1 : W2) * R, k = Turns[w][i] / R; while (l > 1e-4f) { float s = MathF.Min(l, .5f), m = d + k * s / 2; x += MathF.Sin(m) * s; z += MathF.Cos(m) * s; d += k * s; l -= s; P.Add(new(x, z)); } }
    }
    static void Line(List<Vector2> P, float x0, float z0, float x1, float z1) { int n = Math.Max(1, (int)MathF.Ceiling(M0.Hyp(x1 - x0, z1 - z0) / .5f)); for (int i = 1; i <= n; i++) P.Add(new(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n)); }
    bool Bar(float x, float z) => !(B.Nav.Cost(NavC.Gun, x, z) < 1e8f);
    bool ClearQ(List<Vector2> q) { if (q.Count > 300) return false; for (int i = 0; i < q.Count; i += 3) if (Bar(q[i].X, q[i].Y)) return false; return true; }
    // 折线削掉尖角，再每半米一个点
    static List<Vector2> Smooth(float x, float z, List<NavWay> w)
    {
        var p = new List<Vector2> { new(x, z) }; foreach (var q in w) if (M0.Hyp(q.X - p[^1].X, q.Z - p[^1].Y) > .3f) p.Add(new(q.X, q.Z)); for (int k = 0; k < 3; k++) { var m = new List<Vector2>(p.Count * 2) { p[0] }; for (int i = 0; i < p.Count - 1; i++) { var a = p[i]; var b = p[i + 1]; float f = MathF.Min(.25f, 7 / MathF.Max(.01f, Vector2.Distance(a, b))); if (i > 0) m.Add(a + (b - a) * f); if (i < p.Count - 2) m.Add(b - (b - a) * f); } if (p.Count > 1) m.Add(p[^1]); p = m; }
        var o = new List<Vector2>(); for (int i = 1; i < p.Count; i++) Line(o, p[i - 1].X, p[i - 1].Y, p[i].X, p[i].Y); return o;
    }
    static readonly int[] Heads = [16, 28, 44, 10], Tails = [36, 60, 24, 90];
    // 从车队现在的位置走到 (x,z)；给了 D 就要朝着 D 停下，再往前走 l 米才停（让后头的炮正好落在 (x,z)）。走不到返回 null
    List<Vector2> Road(Team T, float x, float z, float D, float l)
    {
        var w = B.Nav.Route(NavC.Gun, T.X, T.Z, x, z, 0, null, false); if (w.Count == 0) return null; if (M0.Hyp(w[^1].X - x, w[^1].Z - z) > 3) { x = w[^1].X; z = w[^1].Z; D = float.NaN; } var S = Smooth(T.X, T.Z, w); int n = S.Count; if (n < 2) return null; bool sharp = MathF.Abs(M0.Wrap(MathF.Atan2(S[1].X - S[0].X, S[1].Y - S[0].Y) - T.D)) > .5f;
        Vector3 At(int i) { var a = S[Math.Max(0, i - 1)]; var b = S[Math.Min(n - 1, i + 1)]; return new(S[i].X, S[i].Y, MathF.Atan2(b.X - a.X, b.Y - a.Y)); }
        List<Vector2> Head(int i) { foreach (int k in Heads) { if (k >= i - 2) continue; var p = At(k); var c = new List<Vector2>(i + 60); Curve(c, T.X, T.Z, T.D, p.X, p.Y, p.Z, T.R0); if (!ClearQ(c)) continue; for (int j = k + 1; j < i; j++) c.Add(S[j]); return c; } return sharp ? null : S.GetRange(0, i); }      // 先拐上路
        if (!float.IsFinite(D)) return Head(n) ?? S; float s = MathF.Sin(D), c = MathF.Cos(D); foreach (int q in Tails) { int i = n - q; if (i < 12) { if (q != 24) continue; var o = new List<Vector2>(); Curve(o, T.X, T.Z, T.D, x, z, D, T.R0); Line(o, x, z, x + s * l, z + c * l); if (ClearQ(o)) return o; continue; } var p = At(i); var h = Head(i); if (h == null) continue; var e = new List<Vector2>(); Curve(e, p.X, p.Y, p.Z, x, z, D, T.R0); Line(e, x, z, x + s * l, z + c * l); if (!ClearQ(e)) continue; h.AddRange(e); return h; }
        var g = Head(n) ?? S; var v = At(n - 1); float r = MathF.Min(l, 9); var tail = new List<Vector2>(); Line(tail, v.X, v.Y, v.X + MathF.Sin(v.Z) * r, v.Y + MathF.Cos(v.Z) * r); foreach (var p in tail) { if (Bar(p.X, p.Y)) break; g.Add(p); } return g;                 // 掉不了头：把炮拖到跟前，剩下的人来推
    }
    // 歇在哪：炮后头二三十米，能挡住对面视线的地方最好
    void Park(Team T, float x, float z, float D)
    {
        float s = MathF.Sin(D), c = MathF.Cos(D), ex = x + s * 170, ez = z + c * 170, bs = -1e9f; T.Kx = x - s * 24; T.Kz = z - c * 24; T.Kd = D; foreach (int d in Backs) foreach (int o in Sides)
            {
                float X = x - s * d + c * o, Z = z - c * d - s * o; if (MathF.Abs(X) > B.Half - 15 || MathF.Abs(Z) > B.Half - 15 || Bar(X, Z) || Bar(X - s * 8, Z - c * 8) || !T.Motor && Bar(X - s * 14, Z - c * 14)) continue; float q = -MathF.Abs(d - 28) * .12f - MathF.Abs(o) * .06f; if (!L.Los(X, Z, 1.6f, ex, ez, 1.4f)) q += 5;
                foreach (var u in B.Units) if (u != U && u.Brain is SquadBrain { A: { T: { } t } }) if (M0.Hyp((float.IsFinite(t.Kx) ? t.Kx : t.X) - X, (float.IsFinite(t.Kx) ? t.Kz : t.Z) - Z) < 9) q -= 6; if (q > bs) { bs = q; T.Kx = X; T.Kz = Z; }
            }
    }
    static readonly int[] Backs = [26, 34, 20, 44], Sides = [0, 9, -9, 18, -18];

    // ---- 挂、摘 ----
    bool FoeNear(float r, bool seen) { foreach (var q in U.Near) if (q.D < r && (q.L || !seen) && q.E.State == UState.Ok && q.E.Cls != Cls.Air) return true; return false; }
    // 接到出发的命令：套上、卸下一共三四十秒，路够远才划算；近的推过去
    bool Hitch()
    {
        var a = A; var g = a.P; var T = a.T; if (T == null || a.Own != this || a.Broken) return false; if (T.On) { T.Tw = 2; T.Path(null); T.Fx = float.NaN; return true; }
        float v = T.Lob ? .85f : 1.05f, far = Math.Clamp(34 / (1 / v - 1 / (U.Run ? T.Vr : T.Vw)), 48, 95); var w = B.Nav.Route(NavC.Gun, g.X, g.Z, a.Gx, a.Gz, 0, null, false); float l = Nav.Length(w, g.X, g.Z); if (T.Tw == 1 && l > far * .6f) return true; if (!T.Ok || l < far || w.Count == 0 || M0.Hyp(w[^1].X - a.Gx, w[^1].Z - a.Gz) > 40 || U.Sup > 60 || FoeNear(75, false)) { if (T.Tw > 0) Loose(T); return false; }
        T.Tw = 1; T.T0 = B.T; T.Md = 1; T.Path(null); T.Plan = false; float x = a.Gx, z = a.Gz; foreach (var q in w) if (M0.Hyp(q.X - g.X, q.Z - g.Z) > 14) { x = q.X; z = q.Z; break; } T.Hd = MathF.Atan2(x - g.X, z - g.Z); return true;
    }
    void Off(int i, Sol s) { if (!s.Ride) return; s.Ride = false; M.Fl[i] = 0; s.Ab = MathF.Max(s.Ab, B.T + .3f); }
    // 摘钩：人都下来，车队自己去歇着
    void Loose(Team T) { if (T.On) { T.On = false; T.HookT = B.T; A.P.Limbered = false; A.P.Moving = false; } for (int j = 0; j < N0; j++) Off(O + j, S[j]); T.Tw = 0; T.Md = 0; T.Path(null); T.Fx = T.Kx = float.NaN; }
    // 到了，或者半路作罢：剩下的路人来推
    void Unhitch() { if (_team is not { } T) return; Loose(T); if (!Mine || A.Broken || !U.Fights) return; Trundle(); _path = [new(A.Gx, A.Gz)]; _pw = null; _trp = false; Start(.5f); foreach (var s in S) { s.On = false; s.Wi = 9999; } }

    // 车队过来挂炮：先画一条绕过炮身、最后顺着要走的方向停下的曲线；停稳了炮手把架尾抬上挂钩
    void Come(Team T, float vm)
    {
        var g = A.P; if (!T.Plan)
        {
            T.Plan = true; float bl = 1e9f, h0 = T.Hd; List<Vector2> best = null; foreach (float da in Veer) { if (best != null) break; float H = T.Hd = M0.Wrap(h0 + da), s = MathF.Sin(H), c = MathF.Cos(H); foreach (float e in Gaps) { var q = new List<Vector2>(80); Curve(q, T.X, T.Z, T.D, g.X + s * e, g.Z + c * e, H, T.R0); if (By(q, q.Count - 4)) continue; Line(q, g.X + s * e, g.Z + c * e, g.X + s * (e + T.Len - 3), g.Z + c * (e + T.Len - 3)); Put(q, e - 3); }               // 直接在架尾那头掉头
            for (int k = 0; k < 2; k++) { float o = k == 0 ? 3.7f : -3.7f, X = g.X + c * o, Z = g.Z - s * o; var q = new List<Vector2>(100); Curve(q, T.X, T.Z, T.D, X, Z, H, T.R0); if (By(q, q.Count)) continue; float e = T.Motor ? 12 : 8.2f; Curve(q, X, Z, H, g.X + s * e, g.Z + c * e, H, T.R0); Line(q, g.X + s * e, g.Z + c * e, g.X + s * (T.Len + e - 1.7f), g.Z + c * (T.Len + e - 1.7f)); Put(q, e - 1.7f + k * 2.5f); } } T.Path(best); if (best == null) T.Md = 3;       // 从炮旁边绕到前面去
            bool By(List<Vector2> q, int n) { float so = MathF.Sin(g.Dir), co = MathF.Cos(g.Dir); for (int i = 0; i < n; i++) { float a = q[i].X - g.X, b = q[i].Y - g.Z, f = a * so + b * co, l = a * co - b * so; if (MathF.Abs(l) < 2.4f && f < 2.4f && f > -4) return true; } return false; }
            void Put(List<Vector2> q, float e) { float l = q.Count * .5f + e * 2; if (l < bl && ClearQ(q)) { bl = l; best = q; } }
        }
        if (T.Md != 1) return; if (T.Q != null) { T.Follow(vm * 1.15f); return; } T.Coast(); var h = T.Hook; if (T.V <= 0 && M0.Hyp(h.X - g.X, h.Y - g.Z) < T.Lg + .09f && MathF.Abs(M0.Wrap(g.Dir - T.Ld - C.PI)) < .12f) { T.On = true; T.HookT = B.T; T.Md = 2; g.Moving = false; g.Limbered = true; g.Set = false; }
    }
    static readonly float[] Gaps = [3.2f, 6, 9], Veer = [0, .5f, -.5f, 1, -1, 1.6f, -1.6f, 2.4f, -2.4f];     // 照要走的方向停不下，就换个方向挂

    // ---- 每刻（串行，GunSys 调用）：马队、汽车自己怎么走，坐在上头的人跟着走 ----
    public void Teams()
    {
        var a = A; var g = a.P; var T = a.T; float t = B.T, mud = L.At(T.X, T.Z) switch { 3 or 5 => T.Motor ? .42f : .62f, 1 => T.Motor ? .55f : .7f, 13 => T.Motor ? .55f : .8f, _ => 1 }, vw = T.Vw * mud, vr = T.Vr * mud; bool was = T.V > 0 || T.On; if (!Mine || !U.Fights || a.Broken || T.N < 1)
        {
            if (T.On || T.Tw > 0) Loose(T); if (T.N < 1) return; if (T.Md != 4)                    // 炮没人要了：往自己后方跑
            {
                T.Md = 4; float h = B.Fac[U.Fac].HomeDir, hx = -MathF.Sin(h), hz = -MathF.Cos(h), e = MathF.Min(MathF.Abs(hx) > .01f ? (B.Half - 14 - MathF.Sign(hx) * T.X) / MathF.Abs(hx) : 1e9f, MathF.Abs(hz) > .01f ? (B.Half - 14 - MathF.Sign(hz) * T.Z) / MathF.Abs(hz) : 1e9f); T.Path(e > 5 ? Road(T, T.X + hx * e, T.Z + hz * e, float.NaN, 0) : null);
            }
            if (T.Q != null) T.Follow(vr); else T.Coast(); if (was) T.Rows(); Show(g, T); return;
        }
        if (T.Md == 4) { T.Md = 0; T.Kx = float.NaN; T.Path(null); }
        if (T.Tw == 1)
        {
            if (_path == null || !T.Ok || T.Md == 3 || t - T.T0 > 55 || FoeNear(38, true)) { if (_path == null) Halt(); Unhitch(); } else if (!T.On) Come(T, vw); else if (T.Sit >= .99f || t - T.HookT > 16) { T.Tw = 2; T.Path(null); T.Fx = float.NaN; } else T.Coast();
            if (T.Tw == 1 && !T.On && T.Md == 1)                                                 // 等的工夫把炮转过来，架尾对着车
            {
                int n = 0; for (int j = 0; j < N0; j++) if (Up(O + j) && !M.Stunned(O + j, t) && M0.Hyp(M.X[O + j] - g.X, M.Z[O + j] - g.Z) < 3.6f) n++; if (n > 0) { float hd = T.Hd + C.PI, hx = g.X, hz = g.Z; if (T.Q == null && T.V <= 0) { var h = T.Hook; hx = h.X - MathF.Sin(T.Ld) * T.Lg; hz = h.Y - MathF.Cos(T.Ld) * T.Lg; hd = T.Ld + C.PI; } float dx = hx - g.X, dz = hz - g.Z, d = M0.Hyp(dx, dz), k = MathF.Min(d, .9f * DT), r = Math.Clamp(M0.Wrap(hd - g.Dir), -.55f * DT, .55f * DT); if (d > .01f) { g.X += dx / d * k; g.Z += dz / d * k; g.Odo += (dx * MathF.Sin(g.Dir) + dz * MathF.Cos(g.Dir)) / d * k; } g.Dir = M0.Wrap(g.Dir + r); g.Moving = MathF.Abs(r) > .1f * DT || d > .05f; g.Y = L.Y(g.X, g.Z); }
            }
        }
        else if (T.Tw == 2)
        {
            if (!T.Ok || _path == null) { if (T.V > .1f) T.Coast(); else { if (_path == null) Halt(); Unhitch(); } }                              // 马倒得差不多了，或者命令停下
            else { if (!(M0.Hyp(T.Fx - a.Gx, T.Fz - a.Gz) < .5f)) { T.Fx = a.Gx; T.Fz = a.Gz; T.Path(Road(T, a.Gx, a.Gz, MathF.Atan2(a.Nx, a.Nz) + C.PI, T.Len)); } if (T.Follow(U.Run ? vr : vw) && T.V < .1f) Unhitch(); }
        }
        else { if (!(M0.Hyp(T.Kx - g.X, T.Kz - g.Z) < 75)) { Park(T, a.Gx, a.Gz, MathF.Atan2(a.Nx, a.Nz)); T.Path(M0.Hyp(T.Kx - T.X, T.Kz - T.Z) > 3 ? Road(T, T.Kx, T.Kz, float.NaN, 0) : null); } if (T.Q != null) T.Follow(vw); else T.Coast(); }
        if (was || T.V > 0) T.Rows(); if (T.On) { T.Drag(g); g.Y = L.Y(g.X, g.Z); int n = 0, q = 0; for (int j = 0; j < N0; j++) { int i = O + j; var s = S[j]; if (!Up(i) || s.Job < 0) continue; n++; if (M.Foe[i] >= 0) { Off(i, s); continue; } float h = Place(T, g, s.Job, out float x, out float z, out float d); if (!s.Ride && (M0.Hyp(x - M.X[i], z - M.Z[i]) > 2.3f || t < s.Ab || M.Stunned(i, t) || M.In[i] >= 0)) continue; s.Ride = true; q++; M.X[i] = x; M.Z[i] = z; M.Dir[i] = d; M.V[i] = T.V; M.Fl[i] = h; } T.Sit = n > 0 ? (float)q / n : 1; }
        Show(g, T); void Halt() { a.Gx = g.X; a.Gz = g.Z; Threat(g.X, g.Z, Face, out a.Nx, out a.Nz); Face = MathF.Atan2(a.Nx, a.Nz); a.Slot = -1; Places(true); }        // 就地架炮
    }
    static void Show(GunPiece g, Team T) { g.LimX = T.Lx; g.LimZ = T.Lz; g.LimDir = T.Ld; g.Nags = T.Motor ? T.N > 0 ? 1u << 31 : 0 : T.Al; }
    // 坐哪：马拉的三个坐弹箱、三个骑右边的马（马倒了就坐炮架尾上）；汽车的坐车厢。返回离地多高
    float Place(Team T, GunPiece g, int c, out float x, out float z, out float d)
    {
        float s = MathF.Sin(T.Ld), q = MathF.Cos(T.Ld), o, f; d = T.Ld; if (T.Motor) { o = c % 2 == 0 ? .5f : -.5f; f = .1f + .75f * (c / 2); x = T.Lx + q * o + s * f; z = T.Lz - s * o + q * f; return 1.05f; } if (c < 3) { o = (c - 1) * .42f; x = T.Lx + q * o; z = T.Lz - s * o; return .95f; }
        int r = T.Rn - 1 - (c - 3); if (T.F == 2 && r >= 0 && (T.Al >> r * 2 + 1 & 1) != 0) { var p = T.R[r]; d = p.Z; x = p.X - MathF.Cos(d) * .56f; z = p.Y + MathF.Sin(d) * .56f; return 1.2f; } f = -.55f - .5f * (c - 3); x = g.X + MathF.Sin(g.Dir) * f; z = g.Z + MathF.Cos(g.Dir) * f; d = M0.Wrap(g.Dir + C.PI); return .75f;
    }

    // ---- 炮手（并行）：帮着挂炮，然后上车上马 ----
    static readonly (float a, float b)[] Hands = [(-1.15f, -1.1f), (1.15f, -1.1f), (-1.15f, -2.3f), (1.15f, -2.3f), (-1.7f, .2f), (1.7f, .2f)], SideL = [(-1.75f, 1), (1.75f, .8f), (-1.8f, -1.2f)], SideT = [(1.7f, .1f), (-1.7f, .1f), (1.7f, .9f), (-1.7f, .9f), (1.7f, 1.7f), (-1.7f, 1.7f)];
    void Walking(int i, Sol s)
    {
        var T = A.T; var g = A.P; int c = Math.Min((int)s.Job, 5); s.On = false; s.Mp = null; M.Up[i] = 0; M.WalkT[i] = -1; if (s.Ride) { Pos(i, Pose.Crouch); Act(i, Do.Ready); return; } float X, Z, D; if (T.On) { var (a, b) = T.Motor ? SideT[c] : c < 3 ? SideL[c] : T.F == 2 && T.Rn > c - 3 ? (-1.35f, 2.42f + (c - 3) * 2.75f) : ((c & 1) != 0 ? -1.2f : 1.2f, -1.9f + (c - 3) * .4f); float n = MathF.Sin(T.Ld), k = MathF.Cos(T.Ld); X = T.Lx + k * a + n * b; Z = T.Lz - n * a + k * b; D = T.Ld; }
        else { var (a, b) = Hands[c]; float n = MathF.Sin(g.Dir), k = MathF.Cos(g.Dir); X = g.X + k * a + n * b; Z = g.Z - n * a + k * b; D = g.Dir + (c < 4 ? 0 : C.PI); } float dx = X - M.X[i], dz = Z - M.Z[i], d = M0.Hyp(dx, dz);
        if (d > 8) { float gx = s.Gx, gz = s.Gz; s.Gx = X; s.Gz = Z; Advance(i, s, false, M.Deep[i]); s.On = false; s.Gx = gx; s.Gz = gz; return; } Pos(i, Pose.Stand); if (Shifting(i) || d < .12f || B.T < s.Ab) { M.V[i] = 0; Act(i, !T.On && c < 4 && g.Moving ? Do.Push : Do.Ready); Face2(i, D, 5); return; }
        float sp = MathF.Min(d > 6 || T.On && T.V > 1.6f ? 3.6f : d > 1.5f ? 2.2f : 1.3f, d / DT), nx = M.X[i] + dx / d * sp * DT, nz = M.Z[i] + dz / d * sp * DT; if (!B.Nav.Wall(M.X[i], M.Z[i], nx, nz)) { M.X[i] = nx; M.Z[i] = nz; } M.V[i] = sp; Face2(i, d < .8f ? D : MathF.Atan2(dx, dz), 7); Act(i, sp > 2.4f ? Do.Run : !T.On && c < 4 && g.Moving && d < .5f ? Do.Push : Do.March);
    }

    // ---- 挨炸（串行）----
    public void Wrecked(float kg) { var a = A; a.Broken = true; a.P.Dead = true; Tell($"{U.Name} 的{a.K.Label}被打坏了"); if (Armed) Abandon(); }
    // 炮弹落在马队边上：离得越近倒下的机会越大（半千克的炸药伤到六七米外）；汽车要落得近才趴窝
    public void Struck(Vector3 p, float kg, int n)
    {
        var T = A?.T; if (T == null || T.N < 1 || A.Own != this) return; float R = 6.5f * MathF.Pow(MathF.Min(kg, 200) / .6f, 1 / 3f); if (T.Motor) R *= .4f; if (M0.Hyp(p.X - T.Lx, p.Z - T.Lz) > R + T.SL + 2) return; var r = B.Rng(U.Id, Use.Blast, 700 + n * 8); for (int k = 0; k < T.Rn; k++)
        {
            float x = T.Motor ? (T.X + T.Lx) / 2 : T.R[k].X, z = T.Motor ? (T.Z + T.Lz) / 2 : T.R[k].Y, d = M0.Hyp(p.X - x, p.Z - z); if (d > R * 1.1f || MathF.Abs(p.Y - L.Y(x, z)) > R || !r.P(.7f * (1 - d / (R * 1.15f))) || !T.Lose(k, ref r, out var at)) continue; at.Y = L.Y(at.X, at.Z) + 1; if (!T.Motor) B.Say(new Ev { T = EvT.Neigh, P = at, A = U.Id, B = T.N, F = 1, Fac = U.Fac }); if (T.Motor) Tell($"{U.Name} 的牵引车被打坏了"); else if (!T.Ok) Tell($"{U.Name} 的马倒得差不多了");
        }
    }
}
