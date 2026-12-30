using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Era.Sim;

// 弹丸和战场之间：房屋破坏的入口，LandState 里没有盒子的矮墙、沙袋、石头，还有“这一带多高以上什么都没有”的速查表
public sealed partial class Phys
{
    // ---- 房屋、地面的破坏都从这四个口子出去。动手之前先用 By 报上是谁打的，房子塌了压死的人算他的 ----
    void By(int man, int un, byte fac) { var L = B.L; L.ByMan = man; L.ByUnit = un; L.ByFac = fac; }
    bool Smack(in LandHit h, ref Vector3 p, ref Vector3 v, float mass, float cal, float filler, bool elongated, out bool inside) => B.L.Smack(B, h, ref p, ref v, mass, cal, filler, elongated, out inside);
    void Wreck(Vector3 p, float w, bool inside, int house) => B.L.Blast(B, p, w, inside, house);
    void Dig(float x, float z, float r, float d) => B.L.Dig(B, x, z, r, d);
    void Ignite(Vector3 p, float strength) => B.L.Ignite(B, p, strength);

    // ---- 矮墙、栅栏、沙袋、大石头。尺寸照网页版 house.js 的 line()、w1_field.js 量的；Box.Id 借来放种类 ----
    const int WallK = 0, FenceK = 1, BagK = 2, RockK = 3; readonly List<Box> _obs = []; readonly List<int> _obRef = []; bool[] _obGone; int[] _os, _oi; WallMat[] _yard = [];  const int ON = 176; const float OO = -704; // 8 米一格
    static readonly (float a, float b, float t)[] ObMat = [(4.4e7f, 1.5e-5f, .60f), (1.15e7f, 2e-5f, .05f), (3e6f, 1.2e-4f, .55f), (5.4e7f, 1.5e-5f, 1.2f)];
    void InitObs()
    {
        var L = B.L; var D = L.D; if (D.Forts.Length > 0) { var cm = LandData.Common(Path.Combine(Paths.Data, "land")); _yard = Array.ConvertAll(D.Forts, f => LandData.MatOf(cm, f.Mat)); } bool Open(float x, float z) { foreach (var r in D.Roads) if (r.L.At(x, z).D < r.W + .6f) return true; foreach (var b in D.Bridges) if (M0.Hyp(b.X - x, b.Z - z) < b.L) return true; int c = L.At(x, z); return c is 3 or 4; }
        void Add(float x, float z, float ux, float uz, float half, float thick, float h, int k, int rf) { float y = D.Bare(x, z); _obs.Add(new Box { X = x, Z = z, C = ux, S = -uz, W = half, D = thick, H = h, R = M0.Hyp(half, thick), Y = y, Id = k }); _obRef.Add(rf); }
        foreach (var l in D.Low)                                                                       // 过路、过水的地方留口子
        {
            float st = 2.4f; var p = l.L.Pt(0); for (float s = st; s <= l.L.Len + .01f; s += st) { var q = l.L.Pt(MathF.Min(s, l.L.Len)); float mx = (p.x + q.x) / 2, mz = (p.z + q.z) / 2, dx = q.x - p.x, dz = q.z - p.z, n = M0.Hyp(dx, dz); if (n > .1f && !Open(mx, mz)) Add(mx, mz, dx / n, dz / n, n / 2 + .05f, l.K == "w" ? .30f : .05f, l.K == "w" ? 1.25f : 1.3f, l.K == "w" ? WallK : FenceK, -1); p = q; }
        }
        for (int i = 0; i < D.Bags.Length; i++) { var g = D.Bags[i]; if (g.K != "hog") Add(g.X, g.Z, MathF.Cos(g.A), -MathF.Sin(g.A), g.L / 2, .3f, 1.05f, g.K == "rock" ? RockK : BagK, i); }
        foreach (var k in D.Rocks) if (k.R > .4f && MathF.Abs(k.X) < 690 && MathF.Abs(k.Z) < 690) Add(k.X, k.Z, MathF.Cos(k.Yaw), -MathF.Sin(k.Yaw), k.R * .75f, k.R * .75f, k.R * .9f, RockK, -1);
        _obGone = new bool[_obs.Count]; var o = new List<int>[ON * ON]; for (int i = 0; i < _obs.Count; i++) { var b = _obs[i]; for (int z = Oc(b.Z - b.R); z <= Oc(b.Z + b.R); z++) for (int x = Oc(b.X - b.R); x <= Oc(b.X + b.R); x++) if (x >= 0 && z >= 0 && x < ON && z < ON) (o[z * ON + x] ??= []).Add(i); }
        _os = new int[ON * ON + 1]; var f = new List<int>(); for (int i = 0; i < o.Length; i++) { _os[i] = f.Count; if (o[i] != null) f.AddRange(o[i]); } _os[^1] = f.Count; _oi = f.ToArray();
    }
    static int Oc(float v) => (int)MathF.Floor((v - OO) * .125f);
    // 线段最先碰到哪个矮东西。自己趴着的那道（离枪口 1.6 米以内）不挡自己；seed 是弹丸号，0 表示不算栅栏
    int ObRay(Vector3 a, Vector3 v, Vector3 muzzle, uint seed, ref float best, out Vector3 n)
    {
        n = default; int hit = -1; if (_obs.Count == 0) return -1; int x0 = Oc(MathF.Min(a.X, a.X + v.X)), x1 = Oc(MathF.Max(a.X, a.X + v.X)), z0 = Oc(MathF.Min(a.Z, a.Z + v.Z)), z1 = Oc(MathF.Max(a.Z, a.Z + v.Z));
        for (int z = Math.Max(0, z0); z <= Math.Min(ON - 1, z1); z++) for (int x = Math.Max(0, x0); x <= Math.Min(ON - 1, x1); x++) for (int k = _os[z * ON + x]; k < _os[z * ON + x + 1]; k++)
        {
            int i = _oi[k]; if (_obGone[i]) continue; var b = _obs[i]; if (!LandState.RayBox(b, a, v, out float t0, out _, out var m) || t0 >= best) continue; var p = a + v * t0; if ((p.X - muzzle.X) * (p.X - muzzle.X) + (p.Z - muzzle.Z) * (p.Z - muzzle.Z) < 2.6f) continue;
            if (b.Id == FenceK && (seed == 0 || (Mix32(seed ^ (uint)i * 2654435761u) & 255) > 85)) continue;                 // 栅栏只有三成是木头
            best = t0; hit = i; n = m;
        }
        return hit;
    }
    static uint Mix32(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; return x ^ x >> 16; }
    // 院子的围墙（2.2 米高）：守的人贴着墙从枪眼、墙头往外打，不挡自己；外头打来的枪弹、箭有 5 % 从枪眼、墙头钻进去（网页版 sim.js 里守院子的人挨打的比例），炮弹钻不过去
    static bool Loop(in LandHit h, Vector3 muzzle, uint id, float cal) { float x = h.P.X - muzzle.X, z = h.P.Z - muzzle.Z; return x * x + z * z < 2.6f || cal < .03f && (Mix32(id ^ (uint)h.Id * 40503u) & 255) < 13; }
    // 房屋模块在矮墙、篱笆上开的口子（炸的、车轧的），这里的几段跟着去掉
    int _gapN; void SyncGaps() { var G = B.L.Gaps; for (; _gapN < G.Count; _gapN++) { var g = G[_gapN]; for (int i = 0; i < _obs.Count; i++) { var b = _obs[i]; if (b.Id <= FenceK && M0.Hyp(b.X - g.x, b.Z - g.z) < g.r + b.W * .5f) _obGone[i] = true; } } }
    // 沙袋没有别的模块管，按网页版 w1_sim.js 的 boom 自己算
    void ObBlast(Vector3 p, float w) { if (w < .3f) return; float kg = w * 7, R = 1.35f * MathF.Pow(w, .25f); for (int i = 0; i < _obs.Count; i++) { var b = _obs[i]; if (_obGone[i] || b.Id != BagK || MathF.Abs(b.X - p.X) > 12 || MathF.Abs(b.Z - p.Z) > 12) continue; if (M0.Hyp(b.X - p.X, b.Z - p.Z) < R * 1.4f + b.R * .5f && B.Rng(i, Use.Ruin, 77).P(MathF.Min(1, kg / 14))) _obGone[i] = true; } }

    // ---- 每 16 米一格：地面、房顶、树、人和牲口最高到哪。弹丸在这之上就什么都不用查 ----
    float[] _ceil; const int CN = 88;
    void InitCeil()
    {
        var L = B.L; var D = L.D; var t = new float[CN * CN]; float man = 2.7f; foreach (var u in B.Units) if (u.Big != BigK.No) man = 4.4f;
        for (int j = 0; j < CN; j++) for (int i = 0; i < CN; i++) { float m = -1e9f; for (int b = 0; b <= 4; b++) for (int a = 0; a <= 4; a++) { float x = Math.Clamp(OO + i * 16 + a * 4, -699, 699), z = Math.Clamp(OO + j * 16 + b * 4, -699, 699); m = MathF.Max(m, D.Bare(x, z) + (L.At(x, z) is 1 or 14 ? 12 : 0)); } t[j * CN + i] = m + man + 1; }
        void Up(float x, float z, float r, float y) { for (int j = Cc(z - r); j <= Cc(z + r); j++) for (int i = Cc(x - r); i <= Cc(x + r); i++) t[j * CN + i] = MathF.Max(t[j * CN + i], y); }
        foreach (var b in L.Boxes) Up(b.X, b.Z, b.R, b.Y + b.H + 1); for (int k = 0; k + 2 < D.Trunk.Length; k += 3) Up(D.Trunk[k], D.Trunk[k + 1], 1, D.Bare(D.Trunk[k], D.Trunk[k + 1]) + D.Trunk[k + 2] * 40 + .5f); foreach (var b in D.Bridges) Up(b.X, b.Z, b.L, MathF.Max(b.Y0, b.Y1) + b.Arch + man + 1);
        _ceil = new float[CN * CN]; for (int j = 0; j < CN; j++) for (int i = 0; i < CN; i++) { float m = -1e9f; for (int b = Math.Max(0, j - 1); b <= Math.Min(CN - 1, j + 1); b++) for (int a = Math.Max(0, i - 1); a <= Math.Min(CN - 1, i + 1); a++) m = MathF.Max(m, t[b * CN + a]); _ceil[j * CN + i] = m; } // 扩一圈：一小步不会超过 16 米太多
    }
    static int Cc(float v) => Math.Clamp((int)((v - OO) * .0625f), 0, CN - 1);
    float Ceil(float x, float z) => _ceil[Cc(z) * CN + Cc(x)];

    // 地面软硬：跳弹的临界角（弧度）和颜色无关，只看地形码和天气
    float RicAngle(float x, float z, bool water) { if (water) return .122f; int c = B.L.At(x, z); return c switch { 12 => .436f, 10 => .40f, 7 or 6 => .30f, 3 or 5 or 13 => .122f, _ => B.Setup.Sky is Sky.Rain ? .14f : B.Setup.Sky is Sky.Snow ? .19f : .244f }; }

    // 房间：点在哪间。没有布局的房子整栋算一间，返回 −1
    int RoomAt(House h, Vector3 p) { if (h.Rooms == null) return -1; h.Local(p.X, p.Z, out float x, out float z); float y = p.Y - h.By; int best = -1; float bd = 1e9f; foreach (var r in h.Rooms.Rm) { if (y < r.Y - .4f || y > r.Y + 3.4f) continue; float d = MathF.Max(0, MathF.Max(r.X0 - x, x - r.X1)) + MathF.Max(0, MathF.Max(r.Z0 - z, z - r.Z1)); if (d < bd) { bd = d; best = r.Id; } } return best; }
    int HouseAt(Vector3 p, float e = .3f) { foreach (int k in B.L.BoxesAt(p.X, p.Z)) foreach (int i in B.L.Boxes[k].Hs) if (i >= 0) { var h = B.L.D.Houses[i]; h.Local(p.X, p.Z, out float x, out float z); if (MathF.Abs(x) < h.W / 2 + e && MathF.Abs(z) < h.D / 2 + e) return i; } return -1; }
}
