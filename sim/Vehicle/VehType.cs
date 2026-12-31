using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Era.Sim;

// 一个座位：R 差事（c 车长 g 炮手 l 装填 d 驾驶…），K 要紧程度（小的先补人），坐标在车身里；Tu ≥0 时坐标在那座炮塔里
public readonly record struct Seat(string R, string Name, int K, float X, float Y, float Z, int Tu)
{
    public bool Drv => R is "d" or "cd"; public bool Cmd => R[0] == 'c';
}
// 车身坐标里的盒子：x 向左，y 向上，z 向前
public readonly record struct Bx6(float X0, float X1, float Y0, float Y1, float Z0, float Z1)
{
    public bool On => X1 > X0; public Bx6 Flip => new(-X1, -X0, Y0, Y1, Z0, Z1);
    // 射线 o+d·t 和盒子：进去的 t（从里头出发是负的）、出来的 t、进的哪根轴、从正面(1)还是负面(−1)
    public bool Slab(in Vector3 o, in Vector3 d, out float t0, out float t1, out int ax, out int sg)
    {
        t0 = -1e9f; t1 = 1e9f; ax = 0; sg = 1; return One(o.X, d.X, X0, X1, 0, ref t0, ref t1, ref ax, ref sg) && One(o.Y, d.Y, Y0, Y1, 1, ref t0, ref t1, ref ax, ref sg) && One(o.Z, d.Z, Z0, Z1, 2, ref t0, ref t1, ref ax, ref sg) && t1 > 0;
    }
    static bool One(float o, float d, float lo, float hi, int k, ref float t0, ref float t1, ref int ax, ref int sg)
    {
        if (MathF.Abs(d) < 1e-6f) return o >= lo && o <= hi; float a = (lo - o) / d, c = (hi - o) / d; int s = -1; if (a > c) { (a, c) = (c, a); s = 1; } if (a > t0) { t0 = a; ax = k; sg = s; } if (c < t1) t1 = c; return t0 <= t1;
    }
}
// 炮塔：座圈在车身里的位置，半宽，盒子在炮塔坐标里；W 跟着哪件武器转
public readonly record struct Cupola(float X, float Y, float Z, float Hw, Bx6 Box, int W);

// 一种车的内部布置，来自 game.json 的 VEH、LAY、BOX。只读，全程序共用
public sealed class VehType
{
    public readonly VehDef V; public readonly string Key; public readonly Seat[] S; public readonly Bx6 Eng, Fuel, Trn, Amm, Ring, Bus, Trk, Up, Low; public readonly Cupola[] U; public readonly Fit[] Fits; public readonly NavC Nav;
    public readonly int[] SeatOf, Loader; public readonly bool[] Needed;             // 第几件武器归哪个座位、谁装弹；这个座位空着要不要补
    public readonly float[] Arm, Ah; public readonly float Cal, Ti, Op, R, Top, Mass, Dit; public readonly char En; public readonly int Dr, Cm, Gun, Msl; public readonly bool HasApc, AaMsl;
    public readonly (float x, float z, float dir)[] Doors;                          // 车身坐标：门口位置，朝外的方向
    public readonly float ReverseMax;

    static readonly Dictionary<string, VehType> _all = []; static readonly object _lk = new();
    public static VehType Of(string key) { lock (_lk) { if (!_all.TryGetValue(key, out var t)) _all[key] = t = new VehType(GameDb.Get.Veh[key]); return t; } }

    static Bx6 B6(JsonElement e) { var f = J.Fs(e); return f is { Length: >= 6 } ? new(f[0], f[1], f[2], f[3], f[4], f[5]) : default; }
    VehType(VehDef v)
    {
        V = v; Key = v.Key; var L = v.Lay; if (L.ValueKind != JsonValueKind.Object) throw new InvalidOperationException($"车 {v.Key} 没有内部布置（LAY）"); var P = J.E(L, "P"); var Cw = J.E(L, "C"); var h = J.Fs(L, "h"); Arm = v.Arm; Ah = v.Ah ?? v.Arm; Cal = J.F(L, "cal"); Ti = J.F(L, "ti"); float yt = J.F(L, "yt"); Op = J.F(L, "op"); En = (J.S(L, "en") ?? "R")[0]; Dr = J.I(L, "dr", -1); Cm = J.I(L, "cm", -1);
        var s = new List<Seat>(); foreach (var q in J.E(L, "S").EnumerateArray()) s.Add(new(J.S(q, "r"), J.S(q, "n"), J.I(q, "k"), J.F(q, "x"), J.F(q, "y"), J.F(q, "z"), J.I(q, "tu", -1))); S = s.ToArray();
        Eng = B6(J.E(P, "eng")); Fuel = B6(J.E(P, "fuel")); Trn = B6(J.E(P, "trn")); Amm = B6(J.E(P, "amm")); Ring = B6(J.E(P, "ring")); Bus = B6(J.E(L, "bus")); Up = new(-h[0], h[0], yt, h[2], h[3], h[4]); Low = new(-Ti, Ti, h[1], yt, h[3], h[4]);
        var t = J.Fs(v.Box, "t"); Trk = t is { Length: >= 5 } ? new(t[0], t[1], .03f, t[2], t[3], t[4]) : new(Ti, h[0], .03f, .9f, h[3] + .2f, h[4] - .2f);
        // 炮塔跟着第一件装在炮塔上的武器转；两座炮塔的各跟各的
        var tw = new List<int>(); for (int i = 0; i < v.W.Length; i++) if (v.W[i].Tur != 0) tw.Add(i); var u = new List<Cupola>(); if (J.E(L, "U").ValueKind == JsonValueKind.Array) foreach (var q in J.E(L, "U").EnumerateArray()) { var f = J.Fs(q); int k = u.Count; u.Add(new(f[0], f[1], f[2], f[3], new(-f[3], f[3], f[4], f[5], f[6], f[7]), tw.Count == 0 ? -1 : k < tw.Count ? tw[k] : tw[0])); } U = u.ToArray(); if (U.Length == 1 && tw.Count > 0) U[0] = U[0] with { W = tw[0] };
        int nw = v.W.Length; SeatOf = new int[nw]; Loader = new int[nw]; Array.Fill(Loader, -1); var w = J.Fs(Cw, "w") ?? []; for (int i = 0; i < nw; i++) SeatOf[i] = i < w.Length ? (int)w[i] : 0; if (J.E(Cw, "ld").ValueKind == JsonValueKind.Object) foreach (var p in J.E(Cw, "ld").EnumerateObject()) { int i = int.Parse(p.Name); if (i < nw) Loader[i] = p.Value.GetInt32(); }
        Needed = new bool[S.Length]; for (int k = 0; k < S.Length; k++) Needed[k] = S[k].Drv || S[k].Cmd || nw == 0 || Array.IndexOf(SeatOf, k) >= 0 || Array.IndexOf(Loader, k) >= 0;
        Fits = PhysDb.Get.VehGuns(v.Key); Gun = Array.FindIndex(v.W, q => q.K == 'g'); Msl = Array.FindIndex(v.W, q => q.K == 'r'); Nav = v.Whl ? NavC.Wheel : v.Tr > 2.6f ? NavC.TankBig : NavC.Tank; Mass = v.Wt * 1000;
        AaMsl = J.B(v.Aa, "msl"); float r = M0.Hyp(MathF.Max(h[0], v.Wid / 2), MathF.Max(MathF.Abs(h[3]), h[4])), top = h[2]; foreach (var q in U) { r = MathF.Max(r, M0.Hyp(q.X, q.Z) + M0.Hyp(q.Hw, MathF.Max(MathF.Abs(q.Box.Z0), q.Box.Z1))); top = MathF.Max(top, q.Y + q.Box.Y1); } R = r + .1f; Top = top;
        // 掉进战壕出不来的机会：长车身跨得过去，前后悬空的（圣沙蒙、A7V）容易栽进去。网页版的数
        Dit = v.Key switch { "mk5" or "mk5f" => .02f, "whi" or "ft" or "ftm" => .07f, "sch" => .17f, "a7v" => .2f, _ => v.W2 || v.Cw ? .06f : .3f };
        ReverseMax = J.F(v.Raw, "reverseMax", float.PositiveInfinity);
        Doors = v.Whl && !J.B(v.Raw, "rearRamp") ? [(v.Wid / 2 + .65f, .1f, C.PI / 2), (-v.Wid / 2 - .65f, .1f, -C.PI / 2)] : [(0, -v.Len / 2 - .75f, C.PI)];
    }
    // 这种车挨打的一面有多厚（正着打，轧制装甲毫米）：0 正 1 侧 2 背 3 顶 4 底
    public float Plate(int face, bool jet) { var a = jet ? Ah : Arm; return face >= 3 ? a[2] * .45f : a[face]; }
}
