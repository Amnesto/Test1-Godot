using System;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 一种船体浮在水上的几张表，从半宽表（HullDef.Half）积出来：每一站的横剖面在水下有多大，斜着浮的时候浮力往哪边挪。
// 有了它，船进水以后吃水多深、头尾差多少、歪到几度、歪过了头翻过去，都是重量和浮力自己平衡出来的，不用另外写“进多少水就沉”
public sealed class SeaStab
{
    const int NZ = HullDef.NZ, NY = HullDef.NY, NA = 13, NV = 21, Cut = 28; const float DA = C.PI / 2 / (NA - 1);
    public readonly HullDef H; public readonly float Vmax, Z0, Gm0; readonly float[] _sec = new float[NZ * NY], _kn = new float[NA * NV], _up = new float[NA * NV];           // Vmax 整个船壳到上甲板多少立方米；Z0 好船的浮心（也就是重心）在船长哪里；Gm0 好船的稳心高
    static readonly ConditionalWeakTable<HullDef, SeaStab> _all = []; static readonly ConditionalWeakTable<HullDef, SeaStab>.CreateValueCallback _make = static h => new SeaStab(h); public static SeaStab Of(HullDef h) => _all.GetValue(h, _make);

    // 船两舷中间的天棚离水多高：艏楼、艉楼的甲板，和它们中间敞着的腰部（人和炮一样站在舷墙后面，按两头矮的那个算）
    readonly float[] _roof = new float[NZ]; public float Roof(float z) { float u = Math.Clamp((z / H.L + .5f) * (NZ - 1), 0, NZ - 1.001f); int i = (int)u; return _roof[i] + (_roof[i + 1] - _roof[i]) * (u - i); }

    // 一次平衡里要的几个数：排水体积、对船中的纵向矩、水线面积和它的一次矩二次矩、横向惯性矩
    public struct Bal { public float V, Mz, A, Sz, Iyy, Ixx; }
    public Bal At(float draft, float slope) // slope 是纵倾的正切，埋首为正：船头那边水线高
    {
        var o = default(Bal); float dz = H.L / (NZ - 1), dy = H.Dep / (NY - 1); for (int i = 0; i < NZ; i++) { float z = (i / (NZ - 1f) - .5f) * H.L, t = draft + z * slope; if (t <= 0) continue; float w = (i is 0 or NZ - 1 ? .5f : 1) * dz, a; if (t >= H.Dep) { a = _sec[i * NY + NY - 1]; o.V += a * w; o.Mz += a * z * w; continue; } float u = t / dy; int j = Math.Min((int)u, NY - 2); u -= j; float h0 = H.Half[i * NY + j], h = h0 + (H.Half[i * NY + j + 1] - h0) * u; a = _sec[i * NY + j] + (h0 + h) * u * dy; float b = 2 * h * w; o.V += a * w; o.Mz += a * z * w; o.A += b; o.Sz += b * z; o.Iyy += b * z * z; o.Ixx += 2f / 3 * h * h * h * w; } return o;
    }
    // 第 i 站水下的剖面积，算船身受弯用
    public float Sec(int i, float draft, float slope) { float dy = H.Dep / (NY - 1), z = (i / (NZ - 1f) - .5f) * H.L, t = Math.Clamp(draft + z * slope, 0, H.Dep), u = t / dy; int j = Math.Min((int)u, NY - 2); u -= j; float h0 = H.Half[i * NY + j], h = h0 + (H.Half[i * NY + j + 1] - h0) * u; return _sec[i * NY + j] + (h0 + h) * u * dy; }

    // 横倾 a（弧度，不管哪边）、排水 v 立方米时，浮力作用线离龙骨多远，除以 sin a。直着的时候就是浮心高加稳心半径
    public float Kn(float a, float v)
    {
        float x = Math.Clamp(a / DA, 0, NA - 1.001f), y = Math.Clamp(v / Vmax * (NV - 1), 1, NV - 1.001f); int i = (int)x, j = (int)y; x -= i; y -= j; float p = _kn[i * NV + j] + (_kn[i * NV + j + 1] - _kn[i * NV + j]) * y, q = _kn[(i + 1) * NV + j] + (_kn[(i + 1) * NV + j + 1] - _kn[(i + 1) * NV + j]) * y; return p + (q - p) * x;
    }

    // 横倾 a、排水 v 时船中线设计水线那一点比平均水面低多少，加上设计吃水：直着的时候就是吃水
    public float Rise(float a, float v)
    {
        float x = Math.Clamp(a / DA, 0, NA - 1.001f), y = Math.Clamp(v / Vmax * (NV - 1), 1, NV - 1.001f); int i = (int)x, j = (int)y; x -= i; y -= j; float p = _up[i * NV + j] + (_up[i * NV + j + 1] - _up[i * NV + j]) * y, q = _up[(i + 1) * NV + j] + (_up[(i + 1) * NV + j + 1] - _up[(i + 1) * NV + j]) * y; return p + (q - p) * x;
    }

    SeaStab(HullDef h)
    {
        H = h; float dy = h.Dep / (NY - 1); for (int i = 0; i < NZ; i++) for (int j = 1; j < NY; j++) _sec[i * NY + j] = _sec[i * NY + j - 1] + (h.Half[i * NY + j - 1] + h.Half[i * NY + j]) * dy; var all = At(h.Dep, 0); Vmax = MathF.Max(1e-3f, all.V); var b0 = At(h.DraftOf(h.Mass), 0); Z0 = b0.Mz / MathF.Max(1e-3f, b0.V); Gm0 = MathF.Max(.05f, h.At(h.Kb, h.Dr) + h.At(h.Bm, h.Dr) - h.Kg);
        { var up = new float[NZ]; float m = 0; for (int i = 0; i < NZ; i++) { _roof[i] = h.DeckY((i / (NZ - 1f) - .5f) * h.L); m = up[i] = MathF.Max(m, _roof[i]); } m = 0; for (int i = NZ - 1; i >= 0; i--) { m = MathF.Max(m, _roof[i]); _roof[i] = MathF.Max(h.Fb, MathF.Min(up[i], m)); } }
        // 斜着切：每一站分成薄条，条上低于水面的那一段算进去。先按水面高低扫一遍，再换成按排水体积等分的格子
        const int NS = 32; var vs = new float[Cut + 1]; var ls = new float[Cut + 1]; float ds = h.Dep / NS, dz = h.L / (NZ - 1); for (int k = 0; k < NA; k++)
        {
            float a = k * DA; if (k == 0) { for (int j = 0; j < NV; j++) { float v = Vmax * MathF.Max(.5f, j) / (NV - 1), d = h.DraftOf(v * SeaC.Water); _kn[j] = h.At(h.Kb, d) + h.At(h.Bm, d); _up[j] = d; } continue; }
            var (sn, cs) = MathF.SinCos(a); float lo = -h.B * .5f * sn, hi = h.B * .5f * sn + h.Dep * cs; for (int c = 0; c <= Cut; c++)
            {
                float w = lo + (hi - lo) * c / Cut; double V = 0, X = 0, Y = 0; for (int i = 0; i < NZ; i++) { float f = (i is 0 or NZ - 1 ? .5f : 1) * dz * ds; for (int j = 0; j < NS; j++) { float y = (j + .5f) * ds, u = y / dy; int m = Math.Min((int)u, NY - 2); u -= m; float b = h.Half[i * NY + m] + (h.Half[i * NY + m + 1] - h.Half[i * NY + m]) * u, x = Math.Clamp((w - y * cs) / sn, -b, b), l = x + b; if (l <= 0) continue; V += l * f; X += l * f * (x - b) * .5f; Y += l * f * y; } }
                vs[c] = (float)V; ls[c] = V > 0 ? (float)(-(X * cs - Y * sn) / V) / sn : 0;                                                        // 右舷往下歪时浮心往右（−x）挪
            }
            for (int j = 0; j < NV; j++) { float v = Vmax * MathF.Max(.5f, j) / (NV - 1); int c = 1; while (c < Cut && vs[c] < v) c++; float q = Math.Clamp((v - vs[c - 1]) / MathF.Max(1e-6f, vs[c] - vs[c - 1]), 0, 1); _kn[k * NV + j] = vs[c - 1] <= 0 ? ls[c] : ls[c - 1] + (ls[c] - ls[c - 1]) * q; _up[k * NV + j] = lo + (hi - lo) * (c - 1 + q) / Cut + h.Dr * (1 - cs); }
        }
    }
}
