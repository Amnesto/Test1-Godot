using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim;

// 机上一个人：R 差事（P 飞行员 C 副驾驶 G 射手 O 其他），坐标在机体里
public readonly record struct AirSeat(char R, float X, float Y, float Z);
// 舱门机枪：枪架在哪、朝哪边
public readonly record struct AirDoor(float X, float Y, float Z, float A);

// 一种飞机的外形和内部布置，来自 game.json 的 AIR、AB、LAYA。只读，全程序共用。
// 机体坐标：x 向左，y 向上，z 向前。固定翼的 y=0 是机身中线，直升机的 y=0 是起落架着地的地方
public sealed class AirType
{
    public readonly AirDef D; public readonly string Key; public readonly AirFit Fit; public readonly AirSeat[] S; public readonly Vector3[] Eng; public readonly (Vector3 P, float R)[] Tank; public readonly float Er; public readonly int Pil, Cop;
    public readonly Bx6 Body, Boom, Fin, Tail; public readonly float Half, Zr, Zf, Y0, Y1; public readonly bool Bi, Swept;                                       // 机身、尾梁、垂尾、平尾；机翼：半翼展、后缘前缘、内外高度；双翼机；后掠翼
    public readonly float Rr, Ry; public readonly Vector3[] Hub; public readonly bool Tandem;                                                                      // 旋翼半径、高度、桨毂在哪
    public readonly float R, Mid, Area;                                                                                                                            // 外接球半径、球心高、侧面大概多大
    public readonly float BombCep;
    public readonly int External;
    public readonly (float x, float rear, float front, float h)[] Wing;
    // 固定重型挂架的两列三联装挂位。画面和离架瞬间共用同一组局部坐标。
    public static Vector3 Store(int i) => new(((i & 1) == 0 ? 1 : -1) * (6.8f + (i / 2 % 3 - 1) * .74f), -.37f, i < 6 ? 3.2f : -.95f);
    public readonly float Hp, Wk, Plt, Fsz; public readonly bool OldFuel; public readonly float Stk, Alt, Rear, Cruise, Rad, Roll, Kh, Thr; public readonly int Gun, Flr, Count; public readonly bool Smoke, Flares, Run, Atk; // 结实程度、机翼多脆、装甲挡掉几成、起火容易程度
    public readonly (float x, float z)[] Exit; public readonly AirDoor[] Doors; public readonly bool Ramp; public readonly NoseGun Nose; public readonly float[] Muz;
    public sealed class NoseGun { public float A, H, Y, Z, C, R; public int Per; public bool Cannon; }

    static readonly Dictionary<string, AirType> _all = []; static readonly object _lk = new();
    public static AirType Of(string key) { lock (_lk) { if (!_all.TryGetValue(key, out var t)) _all[key] = t = new AirType(GameDb.Get.Air[key]); return t; } }

    // 舱门、机门枪、尾门：网页版写在模型代码里，不在数据表里
    static readonly Dictionary<string, (float, float)[]> Ex = new() { ["uh1"] = [(1.6f, .3f), (-1.6f, .3f)], ["uh1c"] = [(1.6f, .3f), (-1.6f, .3f)], ["ch47"] = [(0, -7)], ["ch47b"] = [(0, -7)], ["ch47d"] = [(0, -7)], ["uh60"] = [(1.6f, .1f), (-1.6f, .1f)], ["s70"] = [(1.6f, .1f), (-1.6f, .1f)], ["wes"] = [(-1.6f, .7f)], ["sco"] = [(1.3f, -.1f), (-1.3f, -.1f)], ["lyn"] = [(1.5f, .2f), (-1.5f, .2f)], ["mi4"] = [(0, -4.4f), (1.6f, 1.1f)], ["mi4v"] = [(0, -4.4f), (1.6f, 1.1f)], ["z5"] = [(0, -4.4f), (1.6f, 1.1f)], ["mi8"] = [(0, -4.9f), (1.7f, 2.9f)], ["mi8m"] = [(0, -4.9f), (1.7f, 2.9f)], ["mi24"] = [(1.4f, 1), (-1.4f, 1)], ["z9"] = [(1.5f, .1f), (-1.5f, .1f)], ["gz"] = [(1.4f, -.1f), (-1.4f, -.1f)] };
    static readonly Dictionary<string, AirDoor[]> Dg = new() { ["uh1"] = Two(1.18f, 1.42f, -.42f), ["uh1c"] = Two(1.18f, 1.42f, .1f), ["uh60"] = Two(1.18f, 1.42f, 1.45f), ["ch47"] = [new(-1.24f, 1.72f, 3.85f, -C.PI / 2)], ["ch47b"] = [new(-1.24f, 1.72f, 3.85f, -C.PI / 2)], ["ch47d"] = [new(-1.24f, 1.72f, 3.85f, -C.PI / 2)], ["wes"] = [new(-1.02f, 1.62f, 1.02f, -C.PI / 2)], ["mi8"] = [new(1.24f, 1.55f, 2.9f, C.PI / 2)], ["mi8m"] = [new(1.24f, 1.55f, 2.9f, C.PI / 2)] };
    static AirDoor[] Two(float x, float y, float z) => [new(x, y, z, C.PI / 2), new(-x, y, z, -C.PI / 2)];

    AirType(AirDef d)
    {
        D = d; Key = d.Key; Fit = PhysDb.Get.AirOf(d.Key) ?? new AirFit(); var L = d.Lay; if (L.ValueKind != JsonValueKind.Object) throw new InvalidOperationException($"飞机 {d.Key} 没有内部布置（LAYA）"); var raw = d.Raw; Er = J.F(L, "er", .55f); Pil = J.I(L, "cp"); Cop = J.I(L, "co", -1);
        var s = new List<AirSeat>(); foreach (var q in J.E(L, "S").EnumerateArray()) s.Add(new(J.S(q, "r")[0], J.F(q, "x"), J.F(q, "y"), J.F(q, "z"))); S = s.ToArray(); var e = new List<Vector3>(); foreach (var q in J.E(L, "e").EnumerateArray()) { var f = J.Fs(q); e.Add(new(f[0], f[1], f[2])); } Eng = e.ToArray(); var k = new List<(Vector3, float)>(); foreach (var q in J.E(L, "T").EnumerateArray()) { var f = J.Fs(q); k.Add((new(f[0], f[1], f[2]), f[3])); } Tank = k.ToArray();
        var h = J.Fs(d.Box, "h"); var z = J.Fs(d.Box, "z"); var c = J.Fs(d.Box, "c"); var w = J.Fs(d.Box, "w"); float top = h[2], len = z[1] - z[0]; bool boom = c[1] > z[0] + .5f; float zb = boom ? c[1] : z[0]; Body = new(-h[0], h[0], h[1], h[2], zb, z[1]);
        if (d.Hel)
        {
            Rr = J.F(raw, "rr", d.Span / 2); Tandem = !boom; Ry = top + .75f; Hub = Tandem ? [new(0, Ry, 5.9f), new(0, Ry + .8f, -5.9f)] : [new(0, Ry, 0)]; float ym = h[1] + (h[2] - h[1]) * .55f; Boom = boom ? new(-.24f, .24f, ym - .1f, ym + .55f, z[0], zb) : default; Fin = boom ? new(-.08f, .08f, ym, top + .8f, z[0], z[0] + 1.1f) : new(-.25f, .25f, top, top + 1.5f, z[0], z[0] + 2.2f); Tail = boom ? new(-1.1f, 1.1f, ym + .1f, ym + .2f, z[0] + 1.3f, z[0] + 1.9f) : default;
        }
        else
        {
            Hub = []; Half = w[0]; Zr = w[1]; Zf = w[2]; Y0 = w[3]; Y1 = w[4]; Bi = !d.W2 && !d.Cw && Y1 - Y0 > .9f; Swept = !Bi && (Zf - Zr) / Half >= .45f && d.Jet; float ym = (h[1] + h[2]) * .5f, bw = h[0] * .42f, bh = (h[2] - h[1]) * .3f; Boom = boom ? new(-bw, bw, ym - bh, ym + bh, z[0], zb) : default;
            float tc = .11f * len; Fin = new(-.07f, .07f, ym, h[2] + .11f * len, z[0], z[0] + tc); float th = MathF.Max(1, c[0] * .8f); Tail = new(-th, th, ym + .1f, ym + .24f, z[0], z[0] + tc);
        }
        R = MathF.Max(MathF.Max(Half, d.Hel && !Tandem ? Rr : 0), MathF.Max(MathF.Abs(z[0]), z[1]) + (Tandem ? Rr * .6f : 0)) + .4f; Mid = d.Hel ? (h[1] + h[2]) * .5f : 0; Area = (d.Hel ? 1.25f : 1) * len * (h[2] - h[1]) * .75f + (d.Hel ? 0 : Half * (Zf - Zr) * .5f);
        // 结实程度：网页版的 hp 乘上各档的系数，量纲是“一发步枪弹打中结构算一点五”
        Hp = d.Hp * (d.Hel ? .62f : d.Hv ? .23f : d.Hp > 60 ? .38f : d.W2 && !d.Cw ? (d.Bm ? .93f : 1) * 1.8f : d.Cw ? d.Bm ? .38f : .46f : 2.6f); Wk = d.Cw || d.Hel || d.Hv || d.Hp > 60 ? 1 : 2.6f; Plt = J.F(raw, "plt"); OldFuel = !d.Cw && !d.Hel; Fsz = d.Cw || d.Hel ? 1 : d.W2 ? .6f : .36f;
        External = J.I(raw, "external");
        if (d.Box.TryGetProperty("wing", out var wing))
        {
            Wing = new (float, float, float, float)[wing.GetArrayLength()];
            for (int i = 0; i < Wing.Length; i++)
            {
                var pt = J.Fs(wing[i]); Wing[i] = (pt[0], pt[1], pt[2], pt[3]);
            }
            Fin = Tail = default;
        }
        BombCep = J.F(raw, "cep"); Stk = J.F(raw, "stk"); if (Stk <= 0) Stk = d.Hv ? 320 : d.Big ? 120 : d.Low ? 80 : 60; Alt = d.Alt > 0 ? d.Alt : BombCep > 0 ? 240 : d.Hv ? 430 : d.Big ? 230 : d.Low ? 70 : 150; Rear = J.F(raw, "rea"); if (Rear <= 0) Rear = d.Hel ? 75 : d.Hv ? 240 : d.Bm ? d.Big ? 118 : 96 : 78; Rad = d.V / (MathF.Max(.1f, d.Turn) * .8f); Gun = J.I(raw, "gun"); Atk = d.Atk; Run = J.B(raw, "run"); Count = Math.Max(1, d.Count > 0 ? d.Count : 1);
        Roll = d.Big || d.Hv ? .5f : d.Bm ? 1 : d.W2 || d.Cw ? d.Jet ? 2.2f : 2.5f : 1.6f; Kh = Roll < .6f ? .8f : Roll < 1.5f ? 1.2f : 1.8f; Thr = d.Jet ? 5 : d.W2 || d.Cw ? 4 : 3; Smoke = J.B(raw, "smk"); Flares = J.B(raw, "fl"); Flr = Flares ? 6 : 0; Cruise = d.Hel ? d.Atk ? 26 : 44 : d.V;
        // 同型改装机沿用基型的舱门几何，武器和载员仍取本机数据。
        var doors = J.S(raw, "doorModel") ?? d.Key; Exit = d.Hel ? Ex.GetValueOrDefault(doors) ?? [(1.5f, 0)] : []; Doors = Fit.Door != null ? Dg.GetValueOrDefault(doors) ?? [] : []; Ramp = doors is "ch47" or "ch47b" or "ch47d" or "mi8" or "mi8m" or "mi4" or "mi4v" or "z5";
        if (Fit.Nose != null) { var hw = J.E(raw, "hw"); foreach (var g in hw.EnumerateArray()) if (!g.TryGetProperty("door", out _)) { Nose = new NoseGun { A = J.F(g, "a"), H = J.F(g, "h", .3f), Y = J.F(g, "y", .7f), Z = J.F(g, "z", z[1]), C = J.F(g, "c", 1), R = J.F(g, "r", 520), Per = Fit.Nose.Per, Cannon = J.F(g, "cn") >= 20 }; break; } }
        // 机枪装在哪：一战在机头上面，单发机多半在机翼里，双发的在机头
        bool nose = d.Hel || !d.W2 && !d.Cw || Eng.Length > 1 || d.Jet; Muz = nose ? [.25f, z[1] * .85f, h[2] * .4f] : [Half * .32f, Zf, Y0];
    }

    // 在 v 米/秒、离地 h 米平飞着丢下去的炸弹大概往前走多远（不算阻力）：排进场航线时用
    public float Fall(float v, float h) => v * MathF.Sqrt(2 * MathF.Max(1, h) / C.Grav);
}

// 平面上最短的转弯-直飞-转弯航线（Dubins）：只算两头同向、反向的四种。R 是转弯半径，朝向按 (sin, cos)
public struct Dubins
{
    public float L, T, P, Q; public int S, E; public bool Ok;                                 // 总长；第一个弯的弧度、直线长、第二个弯的弧度；两个弯往左 1 往右 −1
    static float M2(float a) { a %= C.TAU; if (a < 0) a += C.TAU; return a > C.TAU - .05f ? 0 : a; }
    void Put(float t, float p, float q, int s, int e, float r) { float l = (t + p + q) * r; if (Ok && l >= L) return; Ok = true; L = l; T = t; P = p * r; Q = q; S = s; E = e; }
    public static Dubins Of(float x0, float z0, float h0, float x1, float z1, float h1, float r)
    {
        var o = new Dubins(); float X = (z1 - z0) / r, Y = (x1 - x0) / r, D = M0.Hyp(X, Y), th = MathF.Atan2(Y, X), a = h0 - th, b = h1 - th, sa = MathF.Sin(a), sb = MathF.Sin(b), ca = MathF.Cos(a), cb = MathF.Cos(b), cd = MathF.Cos(a - b), u, w, p;
        u = 2 + D * D - 2 * cd + 2 * D * (sa - sb); if (u >= 0) { w = MathF.Atan2(cb - ca, D + sa - sb); o.Put(M2(w - a), MathF.Sqrt(u), M2(b - w), 1, 1, r); } u = 2 + D * D - 2 * cd + 2 * D * (sb - sa); if (u >= 0) { w = MathF.Atan2(ca - cb, D - sa + sb); o.Put(M2(a - w), MathF.Sqrt(u), M2(w - b), -1, -1, r); }
        u = -2 + D * D + 2 * cd + 2 * D * (sa + sb); if (u >= 0) { p = MathF.Sqrt(u); w = MathF.Atan2(-ca - cb, D + sa + sb) - MathF.Atan2(-2, p); o.Put(M2(w - a), p, M2(w - b), 1, -1, r); } u = -2 + D * D + 2 * cd - 2 * D * (sa + sb); if (u >= 0) { p = MathF.Sqrt(u); w = MathF.Atan2(ca + cb, D - sa - sb) - MathF.Atan2(2, p); o.Put(M2(a - w), p, M2(b - w), -1, 1, r); }
        return o;
    }
}
