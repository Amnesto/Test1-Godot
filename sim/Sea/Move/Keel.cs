using System;
using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim.Sea;

public sealed partial class ShipType
{
    public float TurnD;                                                                            // 真船满舵的战术回转直径（米），资料里有就填，0 按船型估
    byte _paddle; // 明轮船：外形清单里有明轮那一件（nv_iron 的 w）。两边的轮子能一正一反，掉头灵便；轮子怕打
    public bool Paddle { get { if (_paddle == 0) { bool w = false; if (Prop == Prop.Steam && Raw.ValueKind == JsonValueKind.Object && Raw.TryGetProperty("lay", out var lay) && lay.ValueKind == JsonValueKind.Array) foreach (var q in lay.EnumerateArray()) if (q.ValueKind == JsonValueKind.Array && q.GetArrayLength() > 0 && q[0].ValueKind == JsonValueKind.String && q[0].GetString() == "w") w = true; _paddle = (byte)(w ? 2 : 1); } return _paddle == 2; } }
}

// 一种船的水动力：阻力、推力、帆的有效面积、回转、碰撞用的平面轮廓。全从长宽吃水、排水量、真实航速算出来，建好不变，哪个线程都能读。
// 机器有多大力不另外要数据：能跑出真实的最高航速，静水里那个速度的阻力就是它最大的推力（和真船的马力核对过，见 seamovetest power）
public sealed class Keel
{
    public const float Rho = 1025, Air = 1.225f, G = 9.81f, WindTop = 12.9f, WindGal = 8f;            // 海水、空气密度；帆船满帆跑到最高航速要的风（25 节），跑不快的肥船帆面照样不小、又站不住，十五六节风就到头了，桨帆船那面小帆是 15.5 节
    public readonly HullDef H; public readonly ShipType T; public readonly float M, L, B, Dr, Wet, Vm, VSail, VSub, Lat, Iz, Af; // M 千克；Wet 湿面积；Vm 机器或桨最快，VSail 满帆最快，VSub 水下最快（米每秒）；Lat 水下侧面积；Iz 绕竖轴的转动惯量；Af 迎风的正面积
    public readonly float Push, PushSub, Sails, C1, C2, RudMax, RudRate, Turn0, TurnFn, Lag, Arm, Fore, Gale;   // Gale 多大的风（米每秒）里跑到满帆最快，再大就要缩帆； Push 最高航速时的推力（牛）；Sails 满帆的有效面积（平方米）；C1 C2 横着走的阻力系数；舵角最大、每秒转多少；回转半径几个船长、随航速长多少；Lag 走几个船长才转得起来；Arm 两边推力离中线多远；Fore 帆的中心在船中前多少（完好时，算作平衡）
    public readonly bool Oar, Rig; public readonly float Late;                             // Oar 有桨；Rig 靠帆走；Late 三角帆、纵帆占几成
    public readonly Vector2[] Poly; public readonly float Reach, Face, Tough;                       // 平面轮廓（船坐标 x z，凸，从船头起往左舷绕）；桨伸出船舷多远；船头撞上去的那块面积；撞破一平方米船壳要多少焦
    const int NR = 128; readonly float[] _r = new float[NR + 2]; readonly float _dv;

    static readonly ConcurrentDictionary<HullDef, Keel> All = new(); public static Keel Of(HullDef h) => All.GetOrAdd(h, static q => new Keel(q));

    // 剩余阻力系数随弗劳德数：Taylor、ITTC 一类船模试验的平均曲线，按排水长度比 2.2 的细长船写；胖船按 .8 次方放大
    static readonly (float f, float c)[] Wave = [(0, .0003f), (.10f, .0003f), (.15f, .0004f), (.20f, .0006f), (.25f, .0009f), (.30f, .0014f), (.35f, .0021f), (.40f, .0034f), (.45f, .0046f), (.50f, .0052f), (.55f, .0050f), (.60f, .0046f), (.70f, .0038f), (.80f, .0031f), (1, .0023f), (1.3f, .0017f), (1.7f, .0013f)];
    public static float Lerp((float x, float y)[] t, float x) { if (x <= t[0].x) return t[0].y; for (int i = 1; i < t.Length; i++) if (x <= t[i].x) return t[i - 1].y + (t[i].y - t[i - 1].y) * (x - t[i - 1].x) / (t[i].x - t[i - 1].x); return t[^1].y; }

    Keel(HullDef h)
    {
        H = h; T = h.T; L = h.L; B = h.B; Dr = h.Dr; M = h.Mass * 1000; float vol = MathF.Max(.5f, h.Mass / SeaC.Water), k = SeaC.Knot; bool wood = T.Hull is Hull0.Wood or Hull0.Reed or Hull0.Composite; Oar = T.Prop is Prop.Oar or Prop.OarSail; Rig = T.Prop is Prop.Sail or Prop.OarSail;
        Vm = T.Prop == Prop.Sail ? 0 : MathF.Max(.5f, (Oar ? T.KtOar > 0 ? T.KtOar : T.Kt : T.Kt) * k); VSail = Rig ? MathF.Max(.5f, T.Kt * k) : 0; VSub = T.KtSub * k; float top = MathF.Max(MathF.Max(Vm, VSail), VSub);
        Wet = 1.7f * L * Dr + vol / Dr; Lat = h.Lat > 0 ? h.Lat : L * Dr * .85f; Iz = M * L * L * .0625f; Af = MathF.Max(B * h.Fb * 1.3f, MathF.Min(h.Wind * B / L * 1.4f, B * 22));   // 湿面积按 S = 1.7LT + ∇/T（大英百科 1911 造船条引的式子）
        float rough = T.Hull switch { Hull0.Steel => .0004f, Hull0.Iron => .0008f, Hull0.Reed => .004f, Hull0.Composite => .0008f, _ => .0010f }, fat = Math.Clamp(MathF.Pow(vol / MathF.Pow(L * .1f, 3) / 2.2f, .8f), .6f, 4);
        _dv = top * 1.5f / NR; for (int i = 0; i < NR + 2; i++) { float v = i * _dv; _r[i] = Drag(v, rough, fat); }
        Push = T.Prop == Prop.Sail ? 0 : R(Vm) + Aero(Vm); PushSub = VSub > 0 ? RSub(VSub) : 0; if (Rig) { float sail = 0, lat = 0, z = 0; foreach (ref readonly var m in h.Masts.AsSpan()) { sail += m.Share; z += m.Share * m.P.Z; if (m.Lateen) lat += m.Share; } if (sail > 0) { Late = lat / sail; Fore = z / sail; } }
        Gale = Oar ? WindGal : WindTop * Math.Clamp(VSail / (10.5f * k), .6f, 1); if (Rig) { float best = 0, u = Gale; for (int a = 60; a <= 180; a += 5) { Cloth(u, a * C.PI / 180, VSail, Late, out float fx, out _); best = MathF.Max(best, fx); } Sails = R(VSail) / MathF.Max(1, best); } else if (T.Prop == Prop.Steam) foreach (ref readonly var m in h.Masts.AsSpan()) Sails += m.Sail * .7f;
        float full = vol / (L * B * Dr); C1 = MathF.PI * Dr / L * (Rig ? 1.4f : 1); C2 = Math.Clamp(1.25f - .5f * full, .7f, 1.2f);                                // 水下的船壳当一片很短的翼：升力斜率 π/2·展弦比（2T/L）；横着推时按钝体
        // 回转。帆船 2.55 船长、桨船光用舵 2.2、手摇舵的铁甲舰和木壳汽船 2.1 到 2.35，都是网页版和规格里的数。钢船有蒸汽舵机和平衡舵：资料里的战术直径是富士级八岛 2 倍船长（大英百科 1911）、
        // 衣阿华 814 码合 2.84、驱逐舰 15 节 300 码、30 节 550 码合 3.9 和 7.2（同上，船长按 70 米）、弗莱彻 950 码合 7.7。定常半径大约是战术直径的一半。快船高速时舵跟不上，圈子变大
        bool small = L < 60, fast = T.Dd || small && T.Prop >= Prop.Turbine || T.Dr < 3 && T.Kt > 22; (Turn0, TurnFn) = T.Prop == Prop.Sail ? (2.55f, 0) : Oar ? (2.2f, 0) : T.Hull != Hull0.Steel ? (2.1f + .25f * M0.Ss(70, 95, L), 0) : fast ? (1.85f, 3.6f) : (1.45f, 4f); if (T.Paddle) Turn0 = 1.8f; Lag = Rig || Oar ? .85f : 1.25f;                                                     // 帆船、桨船龙骨深、舵大，应舵快；八岛转九十度用四十九秒半，就是这个数对出来的
        RudMax = T.Hull == Hull0.Steel ? .61f : T.Prop is Prop.Steam or Prop.Turbine ? .44f : .52f; RudRate = Oar ? .20f : T.Prop == Prop.Sail ? .06f : T.Hull == Hull0.Steel ? T.Dd ? .060f : .036f : .018f;
        float n = Oar ? B * .5f + MathF.Min(2.6f, .07f * L) : T.Paddle ? B * .75f : T.Screws >= 2 ? B * .26f : 0; Arm = n; Reach = Oar ? MathF.Min(3.6f, .9f + .065f * L) : 0;
        // 撞：船头那块有多大，撞破一平方米要多少能量。木船按每立方米五兆焦（板连肋骨平均）；铁和钢拿坎伯当号撞维多利亚号核对：吸收约 30 兆焦，破口 100 平方英尺
        Face = T.RamK > 0 ? Math.Clamp(.0045f * B * Dr + .10f, .12f, 1.5f) : T.Hull == Hull0.Steel ? MathF.Max(.25f, .012f * B * Dr) : MathF.Max(.3f, .035f * B * Dr); float skin = h.Skin > 0 ? h.Skin : wood ? .012f * B + .04f : .015f; Tough = wood ? 5e6f * Math.Clamp(skin, .03f, .9f) : 213e6f * Math.Clamp(skin, .006f, .06f);
        Poly = Plan(h);
    }
    // 静水里的阻力（牛）：平板摩擦（ITTC 1957）加粗糙加兴波
    float Drag(float v, float rough, float fat) { if (v < 1e-3f) return 0; float re = MathF.Max(1e5f, v * L / 1.19e-6f), q = MathF.Log10(re) - 2, cf = .075f / (q * q) * 1.1f, c = cf + rough + Lerp(Wave, v / MathF.Sqrt(G * L)) * fat; return .5f * Rho * Wet * v * v * c; }
    public float R(float v) { float a = MathF.Abs(v) / _dv; if (a >= NR) { float r = _r[NR] * (a / NR) * (a / NR); return v < 0 ? -r : r; } int i = (int)a; float y = _r[i] + (_r[i + 1] - _r[i]) * (a - i); return v < 0 ? -y : y; }
    public float RSub(float v) => .5f * Rho * (2.2f * L * (B + Dr) * .5f + 1) * v * MathF.Abs(v) * .0042f;   // 全在水下：没有兴波，指挥台和栏杆多一份
    public float Aero(float v) => .5f * Air * .75f * Af * v * MathF.Abs(v);
    // 回转半径几米：船速高了，圈子变大（到两倍半为止）
    public float Circle(float v, float k0) => k0 * L * (1 + Math.Clamp(TurnFn * (MathF.Abs(v) / MathF.Sqrt(G * L) - .28f), 0, 1.5f));
    // 舵打满时的力矩、船转起来的水阻：由“舵打满正好转那么大的圈”反推，别的力矩（一边桨断了、两舷车一正一反、少了前桅的帆）能把船转多快就有了数
    public float Spin(float n, float v, float circle) { float a = Oar ? .015f : .01f, d1 = .5f * Rho * MathF.Abs(v) * a * L * L * Dr * circle, d2 = .5f * Rho * Dr * L * L * L * L / 32, m = MathF.Abs(n); if (m < 1) return 0; float r = (-d1 + MathF.Sqrt(d1 * d1 + 4 * d2 * m)) / (2 * d2); return n < 0 ? -r : r; }

    // 每平方米帆的推力和侧推力（牛）。u 真风速，off 船头离风来的方向多少弧度，v 船速。系数按船上觉得到的风向角：离风 46 度以内横帆只会吃背风；三角帆能再逼近 12 度
    static readonly (float, float)[] Drive = [(0, -.30f), (20, -.28f), (36, -.13f), (46, 0), (52, .17f), (60, .44f), (70, .76f), (80, .99f), (90, 1.13f), (105, 1.27f), (120, 1.34f), (135, 1.33f), (150, 1.24f), (165, 1.10f), (180, .98f)], Sway = [(0, 0), (20, .25f), (36, .60f), (46, .92f), (60, 1.12f), (70, 1.05f), (80, .92f), (90, .78f), (105, .55f), (120, .36f), (135, .20f), (150, .09f), (165, .03f), (180, 0)];
    static readonly float[] _cx = Tab(Drive), _cy = Tab(Sway); static float[] Tab((float, float)[] t) { var r = new float[182]; for (int i = 0; i < 182; i++) r[i] = Lerp(t, MathF.Min(180, i)); return r; }
    public static void Cloth(float u, float off, float v, float late, out float fx, out float fy) { var (s, c) = MathF.SinCos(off); Cloth2(u * c + v, u * s, late, out fx, out fy); }
    // ahead 迎面来的风，side 横着来的风（都带符号）；fy 顺着横风的方向
    public static void Cloth2(float ahead, float side, float late, out float fx, out float fy) { float q = .5f * Air * (ahead * ahead + side * side), a = Math.Clamp(MathF.Atan2(MathF.Abs(side), ahead) * (180 / C.PI) + 12 * late, 0, 180); int i = (int)a; float t = a - i; fx = q * (_cx[i] + (_cx[i + 1] - _cx[i]) * t); fy = q * (_cy[i] + (_cy[i + 1] - _cy[i]) * t); if (side < 0) fy = -fy; }

    // 平面轮廓：水线和舷边取宽的，拉成凸的；最宽处不窄于船宽（桨架伸在船壳外面也算）。带撞角的船头往前伸一点
    static Vector2[] Plan(HullDef h)
    {
        Span<float> at = stackalloc float[] { -.5f, -.47f, -.40f, -.28f, -.10f, .10f, .26f, .36f, .43f, .475f, .5f }; int n = at.Length; Span<Vector2> p = stackalloc Vector2[n]; Span<float> wide = stackalloc float[n]; float most = .01f; for (int i = 0; i < n; i++) { float z = at[i] * h.L; wide[i] = MathF.Max(h.HalfAt(z, 0), h.HalfAt(z, h.Fb * .7f)); most = MathF.Max(most, wide[i]); } float k = MathF.Max(1, .5f * h.B / most); for (int i = 0; i < n; i++) { float z = at[i] * h.L, x = wide[i] * k; p[i] = new Vector2(MathF.Max(x, i is 0 or 10 ? .02f * h.B : .06f * h.B), z); }
        if (h.T.RamK > 0) p[n - 1].Y += .015f * h.L + .3f; Span<Vector2> c = stackalloc Vector2[n]; int m = 0; for (int i = 0; i < n; i++) { while (m >= 2 && (c[m - 1].X - c[m - 2].X) * (p[i].Y - c[m - 2].Y) - (c[m - 1].Y - c[m - 2].Y) * (p[i].X - c[m - 2].X) <= 0) m--; c[m++] = p[i]; }
        var r = new Vector2[m * 2]; for (int i = 0; i < m; i++) { r[i] = c[m - 1 - i]; r[m * 2 - 1 - i] = new Vector2(-c[m - 1 - i].X, c[m - 1 - i].Y); } return r;
    }
}
