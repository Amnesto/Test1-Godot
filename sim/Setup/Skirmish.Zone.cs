using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim;

// 分队、布阵区、据点放在哪。一共两队：南北各半边，同队的几方从西到东并排；三队以上：绕着战场中心一圈，同队的挨着
public static partial class Skirmish
{
    public const float Ring = 430; const float In0 = 285, Out0 = 575, Apart = 45, Beside = 6;                             // 绕圈摆：阵地当中离战场中心多远；前沿、后沿（米）。离相邻的敌人那条分界线 45 米（两家隔开 90 米），离盟友 6 米

    // 一方的布阵区。算位置用本地坐标：自家在 +z 那头、对面在 −z 那头；绕圈摆的转一个角度，两军对阵时南北两军都不转（South 为 false 的是北军，自家在 −z）
    public sealed class Area
    {
        public readonly float X0, X1, Z0, Z1; public readonly double Sn, Cs = 1; public readonly bool South; public readonly Vector2[] P; readonly (double a, double b, double c)[] _cut; public readonly float Half = 290; // P：地图上的凸多边形；_cut：a·x+b·z≥c；Half：阵列横着摆多宽（半宽）
        public Area(float x0, float x1, float z0, float z1, bool south) { X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; South = south; _cut = []; P = Poly(); }
        // 绕圈的 n 方之一，自家在 phi 方向（0 是南，90 度是东）。lo、hi：离 phi 小的、大的那边邻居的分界线多远。相邻两方的区不重叠，也不出战场
        public Area(double phi, int n, float lo = Beside, float hi = Beside, float pad = 0, bool shore = false)
        {
            South = true; (Sn, Cs) = Math.SinCos(phi); double t = Math.Tan(Math.PI / n), w = Math.Clamp(Ring * t * .9, 110, 300), h = Math.Sqrt(1 + t * t); X0 = (float)-w; X1 = (float)w; Z0 = shore ? In0 : In0 + .7f * pad; Z1 = Out0 + pad; Half = (float)Math.Min(w, (Z0 + 60) * t - Math.Max(lo, hi) * h);
            _cut = [(-1 / h, t / h, hi), (1 / h, t / h, lo), (-Cs, -Sn, -585 - pad), (Cs, Sn, -585 - pad), (Sn, -Cs, -585 - pad), (-Sn, Cs, -585 - pad)]; P = Poly();
        }
        public float Dir => South ? Sn == 0 && Cs == 1 ? C.PI : M0.Wrap((float)Math.Atan2(-Sn, -Cs)) : 0;     // 面朝哪边
        public (float x, float z) Map(double x, double z) => ((float)(x * Cs + z * Sn), (float)(z * Cs - x * Sn));  // 本地 → 地图
        public (double x, double z) Own(double x, double z) => (x * Cs - z * Sn, x * Sn + z * Cs);                   // 地图 → 本地
        // 本地坐标的一块地方（半宽 ex、半深 ez）整个在区里
        public bool In(double x, double z, double ex, double ez) { if (x - ex < X0 || x + ex > X1 || z < Z0 + ez || z > Z1 - ez) return false; foreach (var (a, b, c) in _cut) if (a * x + b * z - Math.Abs(a) * ex - Math.Abs(b) * ez < c) return false; return true; }
        public bool Has(float x, float z, float e = 0) { var (a, b) = Own(x, z); return In(a, b, e, e); }
        public Vector2 Mid { get { var s = Vector2.Zero; foreach (var p in P) s += p; return s / P.Length; } }
        Vector2[] Poly()
        {
            var L = new List<(double x, double z)> { (X0, Z0), (X1, Z0), (X1, Z1), (X0, Z1) }; foreach (var (a, b, c) in _cut) { var o = new List<(double, double)>(); for (int i = 0; i < L.Count; i++) { var p = L[i]; var q = L[(i + 1) % L.Count]; double u = a * p.x + b * p.z - c, v = a * q.x + b * q.z - c; if (u >= 0) o.Add(p); if (u >= 0 != v >= 0) { double t = u / (u - v); o.Add((p.x + (q.x - p.x) * t, p.z + (q.z - p.z) * t)); } } L = o; }
            return L.Select(p => { var (x, z) = Map(p.x, p.z); return new Vector2(x, z); }).ToArray();
        }
    }

    // 每方在第几队，按出现的先后编成 0、1、2…。Team 是 −1 的单独一队
    public static int[] TeamOf(IReadOnlyList<Side> s) { var r = new int[s.Count]; int n = 0; for (int i = 0; i < r.Length; i++) { r[i] = -1; if (s[i].Team >= 0) for (int j = 0; j < i; j++) if (s[j].Team == s[i].Team) { r[i] = r[j]; break; } if (r[i] < 0) r[i] = n++; } return r; }
    public static bool Enemy(Side a, Side b) => !ReferenceEquals(a, b) && (a.Team < 0 || a.Team != b.Team);
    // 一共几方的时候每方给多少钱
    public static int DefaultFunds(int sides) => sides <= 3 ? 10000 : sides <= 5 ? 8000 : 6000;
    // 人数、分队合不合规矩，没有毛病返回 null
    public static string WrongSides(IReadOnlyList<Side> s) => s.Count < 2 ? "至少要有两方" : s.Count > 8 ? "最多八方" : Teams(s) < 2 ? "都在一队，没有对手" : null;

    public static bool Wide(Options o) => o.Sides.Any(s => s.Era is "m0" or "m2");
    static bool New(Era e) => e.Modern;
    static bool AnyNew(Options o) { foreach (var s in o.Sides) if (New(GameDb.Get.Era[s.Era])) return true; return false; }
    static bool Dark(Options o) => o.Hour < 5.5f || o.Hour > 19.5f;
    static float Num(JsonElement e, int i, float d = 0) => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > i && e[i].ValueKind == JsonValueKind.Number ? e[i].GetSingle() : d;
    // 看得多远：白天薄雾 290 米；夜里靠月光、星光
    public static float SightOf(Sky k, bool night, bool wide = false) => night ? k switch { Sky.Sun => 190, Sky.Clear => 165, Sky.Mist => 85, _ => 120 } : k == Sky.Mist ? 290 : wide ? 1600 : 900;

    // 攻守战里守的是哪半边：0 南（第 0 方那一队）1 北，不是攻守战 −1。没有标明攻方就算南边进攻
    public static int Defender(Options o)
    {
        if (o.Rule != Rule.Hold) return -1; var t = TeamOf(o.Sides); bool s = false, n = false; for (int i = 0; i < t.Length; i++) { if (t[i] > 1) return -1; if (o.Sides[i].Attacker) if (t[i] == 0) s = true; else n = true; } return n && !s ? 0 : 1;
    }
    // 守方要守的地方：地图写明的，否则那半边头一个院子，再没有就是阵地当中
    public static Strong PointOf(LandData D, int def)
    {
        int s = def == 0 ? 1 : -1; float cx = J.F(D.Desc, "cx"); var P = J.E(D.Desc, def == 0 ? "ps" : "pn");
        if (P.ValueKind == JsonValueKind.Array) { float x = Num(P, 0), z = Num(P, 1), r = Num(P, 2); int b = -1; if (Num(P, 4) == 0) { float bd = 45; foreach (var f in D.Forts) { float d = M0.Hyp(f.X - x, f.Z - z); if (d < bd) { bd = d; b = f.I; } } } return new Strong(x, z, r > 0 ? r : 85, P.GetArrayLength() > 3 && P[3].ValueKind == JsonValueKind.String ? P[3].GetString() : def == 0 ? "南边阵地" : "北边阵地", b); }
        var F = D.Forts.Where(f => f.Z * s > -70).OrderBy(f => MathF.Abs(f.Z) + MathF.Abs(f.X - cx) * .2f).FirstOrDefault(); return F != null ? new Strong(F.X, F.Z, 82, F.Name ?? "院子", F.I) : new Strong(cx, s * 215, 85, def == 0 ? "南边阵地" : "北边阵地", -1);
    }
    // 三队以上抢的地方：战场正当中附近的院子、桥、村子，都没有就挑一块站得住的平地。离中心近，对各家才公平
    public static Strong Middle(Field W)
    {
        var D = W.D; Fort F = null; float bd = 70; foreach (var f in D.Forts) { float d = M0.Hyp(f.X, f.Z); if (d < bd) { bd = d; F = f; } } if (F != null) return new Strong(F.X, F.Z, 82, F.Name ?? "院子", F.I);
        Strong? S = null; bd = 60; foreach (var b in D.Bridges) { float d = M0.Hyp(b.X, b.Z); if (d < bd) { bd = d; S = new Strong(b.X, b.Z, 60, "桥", -1); } } foreach (var f in D.Fords) { float d = M0.Hyp(f.X, f.Z); if (d < bd && f.River >= 0 && D.Rivers[f.River].Deep) { bd = d; S = new Strong(f.X, f.Z, 60, "渡口", -1); } } if (S != null) return S.Value;
        bd = 80; if (J.E(D.Desc, "vl") is { ValueKind: JsonValueKind.Array } V) foreach (var e in V.EnumerateArray()) { var v = J.Fs(e); float d = M0.Hyp(v[0], v[1]); if (v.Length > 3 && v[3] >= 5 && d < bd) { bd = d; S = new Strong(v[0], v[1], Math.Clamp(v[2], 55, 80), "村子", -1); } } if (S != null) return S.Value;
        for (int q = 0; q < 900; q++) { float a = q * 2.39996f, r = 5.5f * MathF.Sqrt(q), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r; if (W.Bad(x, z, 1) == 0 && W.Nav.Open(NavC.Foot, x, z)) return new Strong(x, z, 65, "战场中央", -1); } return new Strong(0, 0, 65, "战场中央", -1); // 165 米以内都没有干地：那就在水面上立个标，靠两岸的人算
    }

    // 各方的布阵区，次序和 o.Sides 一样。和买了什么兵无关，开局前就能画给人看
    public static Area[] Zones(Options o)
    {
        if (WrongSides(o.Sides) is { } w) throw new ArgumentException(w); var T = TeamOf(o.Sides); var R = new Area[T.Length]; if (T.Max() > 1) { Circle(o, T, R); return R; } int def = Defender(o); bool any = AnyNew(o); var D = LandData.Load(o.Map.Path, Wide(o));
        for (int h = 0; h < 2; h++) { var H = HalfOf(D, def, any, h, o.Map.Path); int k = T.Count(t => t == h), j = 0; var cut = k > 1 ? Cuts(Field.Of(o.Map.Path, Wide(o)), H, k) : null; for (int i = 0; i < T.Length; i++) if (T[i] == h) { R[i] = k == 1 ? H : new Area(cut[j] + (j > 0 ? 3 : 0), cut[j + 1] - (j < k - 1 ? 3 : 0), H.Z0, H.Z1, H.South); j++; } } return R;
    }
    // 两军对阵时的半边，h 0 南 1 北。只要有一方是近现代，两边都用近现代的远近
    static Area HalfOf(LandData D, int def, bool modern, int h, string file)
    {
        float w = J.F(D.Desc, "zw"), cx = J.F(D.Desc, "cx"); if (w == 0) w = 540; float x0 = MathF.Max(-585, cx - w), x1 = MathF.Min(585, cx + w); Area B(float a, float b) => h == 0 ? new(x0, x1, a, b, true) : new(x0, x1, -b, -a, false); var oz = J.E(D.Desc, "oz"); float n = 200, f = 565; if (oz.ValueKind == JsonValueKind.Array && oz.GetArrayLength() > h) { n = Num(oz[h], 0, n); f = Num(oz[h], 1, f); }
        if (D.Radius > C.Half)
        {
            float extra = D.Radius - C.Half;
            x0 -= extra; x1 += extra;
            // 保留守方对现有据点的部署权，拉开遭遇战和进攻方的起始距离。
            float front = h == def ? MathF.Min(n, MathF.Max(0, MathF.Abs(PointOf(D, def).Z) - 60)) : n + .78f * extra;
            float back = MathF.Min(D.Radius - 15, MathF.Max(front + 200, f + extra));
            var zone = B(front, back);
            // 海滩和岛屿的外侧可能整片是海，向内纳入原来的岸滩，再按实际可通行面积分队。
            if (front > n && Room(Field.Of(file, true), zone) < .5f) return B(n, back);
            return zone;
        }
        if (def < 0 || D.Ww) return B(n, f); var P = PointOf(D, def); int d = def == 1 ? -1 : 1;
        if (modern) { float m = Math.Clamp(P.Z * d - 60, 0, n); return h == def ? B(m, f) : B(MathF.Max(n, MathF.Min(300, 260 - m)), f); }                                       // 老地图上打近现代的攻守：守方的地盘要包住据点，攻方照旧隔开 260 米以上
        float a0 = Math.Clamp(P.Z * d - 165, -40, 230); if (h == def) return B(a0, MathF.Min(565, a0 + 355)); float g = MathF.Max(200, MathF.Min(300, 270 - a0)); var hz = J.E(D.Desc, "hsz"); if (hz.ValueKind == JsonValueKind.Array) g = MathF.Min(g, Num(hz, 1) < 0 ? 250 : g); return B(g, 565);
    }
    // 这一点站不站得住人，而且和外头通着
    static bool Dry(Field W, float x, float z) => W.Price(x, z, 0) < 1e8f && W.Bad(x, z) == 0 && W.Nav.Open(NavC.Foot, x, z);
    // 半边竖着切成 k 条：按站得住人的面积平分，免得哪一家分到一片湖
    static float[] Cuts(Field W, Area H, int k)
    {
        int n = (int)((H.X1 - H.X0) / 8); var s = new float[n + 1]; for (int i = 0; i < n; i++) { int c = 0; float x = H.X0 + 8 * i + 4; for (float z = H.Z0 + 6; z < H.Z1; z += 14) if (Dry(W, x, z)) c++; s[i + 1] = s[i] + c; }
        var r = new float[k + 1]; r[0] = H.X0; r[k] = H.X1; float min = MathF.Min(120, (H.X1 - H.X0) / k * .7f); for (int j = 1, i = 0; j < k; j++) { float v = s[n] * j / k; while (i < n && s[i + 1] < v) i++; float x = s[n] > 0 ? H.X0 + 8 * (i + (v - s[i]) / MathF.Max(.001f, s[i + 1] - s[i])) : H.X0 + (H.X1 - H.X0) * j / k; r[j] = Math.Clamp(x, r[j - 1] + min, H.X1 - (k - j) * min); } return r;
    }

    // 三队以上：n 方等角分布，同队的挨着。整圈转着试，挑敌我开局互相看得见最少、站不住人的地方最少的
    static void Circle(Options o, int[] T, Area[] R)
    {
        int n = T.Length, m = (int)MathF.Round(72f / n), N = n * m; var W = Field.Of(o.Map.Path, Wide(o)); float sight = SightOf(o.Sky, Dark(o), Wide(o)); var ord = Enumerable.Range(0, n).OrderBy(i => T[i]).ToArray(); var A = new Area[N]; var u = new float[N]; var see = new float[N, n]; var E = new (float x, float z)[N][];
        for (int s = 0; s < N; s++)
        {
            var a = A[s] = new Area(C.TAU * s / N, n, pad: W.D.Radius - C.Half); int c = 0, ok = 0; for (int i = 0; i < 9; i++) for (int j = 0; j < 8; j++) { double x = a.X0 + (a.X1 - a.X0) * (i + .5) / 9, z = a.Z0 + (a.Z1 - a.Z0) * (j + .5) / 8; if (!a.In(x, z, 0, 0)) continue; c++; var (X, Z) = a.Map(x, z); if (Dry(W, X, Z)) ok++; }
            u[s] = c > 0 ? (float)ok / c : 0; double h = a.Half * .6; E[s] = [a.Map(-h, a.Z0 + 30), a.Map(0, a.Z0 + 25), a.Map(h, a.Z0 + 30), a.Map(0, a.Z0 + 100)];
        }
        for (int s = 0; s < N; s++) for (int q = 1; q <= n / 2; q++) { int c = 0; foreach (var (x, z) in E[s]) foreach (var (X, Z) in E[(s + q * m) % N]) if (M0.Hyp(X - x, Z - z) < sight && W.Los(x, z, 1.7f, X, Z, 1.6f)) c++; see[s, q] = c / 16f; }
        bool solo = T.Distinct().Count() == n; int best = 0; float bs = 1e9f; for (int r = 0; r < (solo ? m : N); r++)                                                                  // 各打各的，转过一格就和原来一样
        {
            float v = 0, bad = 0, low = 1; int pairs = 0; for (int i = 0; i < n; i++) { int s = (r + i * m) % N; bad += 1 - u[s]; low = MathF.Min(low, u[s]); for (int j = i + 1; j < n; j++) if (T[ord[i]] != T[ord[j]]) { int d = j - i; v += d <= n / 2 ? see[s, d] : see[(r + j * m) % N, n - d]; pairs++; } }
            float k = v / Math.Max(1, pairs) + bad / n * 1.5f + MathF.Max(0, .55f - low) * 6; if (k < bs - 1e-5f) { bs = k; best = r; }
        }
        float Gap(int i, int j) => T[ord[i]] == T[ord[(j + n) % n]] ? Beside : Apart; for (int i = 0; i < n; i++) R[ord[i]] = new Area(C.TAU * ((best + i * m) % N) / N, n, Gap(i, i - 1), Gap(i, i + 1), W.D.Radius - C.Half, u[(best + i * m) % N] < .55f);
    }
    // 给测试看：这块区里站得住人的地方占几成
    public static float Room(Field W, Area a) { int c = 0, ok = 0; for (float x = a.X0 + 5; x < a.X1; x += 10) for (float z = a.Z0 + 5; z < a.Z1; z += 10) if (a.In(x, z, 0, 0)) { c++; var (X, Z) = a.Map(x, z); if (Dry(W, X, Z)) ok++; } return c > 0 ? (float)ok / c : 0; }
}
