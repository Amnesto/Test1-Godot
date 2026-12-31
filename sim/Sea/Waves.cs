using System;
using System.Numerics;

namespace Era.Sim.Sea;

public struct WaveAt { public float Y; public Vector3 N, V; }                                  // 水面高、法线、水面那一点水的速度

// 浪。模拟和画面用同一份：十二道长短、方向固定的浪加起来，一处地方一个时刻的水面高只由（场地参数，时刻）决定，没有状态，哪个线程都能调。
// 每道浪 θ = k·q − ωt + φ，水面上的点 = 静止点 q + S·a·cosθ·方向，高 = Σ a·sinθ（尖顶的摆线浪）。着色器里照同一条式子挪网格，所以两边对得上：
// 画面把 A、Kx、Kz、Dx、Dz 和 Phase(T) 填进着色器；模拟每步算一次 Phase 存在 SeaBattle.Ph 里大家用。
// 时刻用双精度折回 0..2π 再存成单精度：打两个小时浪也不会抖
public sealed class Waves
{
    public const int N = 12, Wind = 9; const float G = 9.81f;                                    // 前 9 道是风浪，后 3 道是涌
    public readonly float[] A = new float[N], K = new float[N], Kx = new float[N], Kz = new float[N], Dx = new float[N], Dz = new float[N], W = new float[N], Fi = new float[N]; // 振幅米、波数、方向、角频率、初相
    public readonly float S, Hs, Top;                                                           // S 往两边挪多少；Hs 有义波高；Top 浪尖最高可能到多高

    public static float Omega(float len) => MathF.Sqrt(G * C.TAU / len);                          // 深水：波长定快慢
    public static float WindHs(float u) => .21f * u * u / G;                                     // 吹透了的风浪有多高
    public static float WindTp(float u) => .73f * MathF.Max(1, u);
    public static float Shoal(float depth) => M0.Ss(0, 6, depth);                                // 岸边水浅，浪矮下去。水面高和横移都乘它

    // wind 风吹去的方向（米每秒，十米高）；涌：高、长、往哪个朝向走（弧度，和船的朝向同一种）。grow 是风浪长成了几成（近岸、刚起风就小）
    public Waves(Vector3 wind, float swellH, float swellL, float swellDir, uint seed, float grow = 1)
    {
        float u = MathF.Sqrt(wind.X * wind.X + wind.Z * wind.Z), wd = u > .01f ? MathF.Atan2(wind.X, wind.Z) : 0, hs = WindHs(u) * grow, wp = C.TAU / WindTp(u), sum = 0; var r = new Rand(seed, 0, 0, Use.SeaWind);
        for (int i = 0; i < Wind; i++)
        {
            float lo = wp * .72f * MathF.Pow(3.4f, i / (float)Wind), hi = wp * .72f * MathF.Pow(3.4f, (i + 1f) / Wind), w = MathF.Sqrt(lo * hi), q = wp / w, e = MathF.Pow(q, 5) * MathF.Exp(-1.25f * q * q * q * q) * (hi - lo);
            float side = ((i * .6180340f) % 1 - .5f) * (.7f + .11f * i); Put(i, MathF.Sqrt(2 * e), w * w / G, wd + side, r.F()); sum += e;                     // 短浪的方向散得更开
        }
        float k = sum > 0 ? hs / 4 / MathF.Sqrt(sum) : 0; for (int i = 0; i < Wind; i++) A[i] *= k;
        float L = MathF.Max(8, swellL); Put(9, swellH * .5f, C.TAU / L, swellDir, r.F()); Put(10, swellH * .24f, C.TAU / (.66f * L), swellDir + .279f, r.F()); Put(11, swellH * .13f, C.TAU / (.43f * L), swellDir - .384f, r.F());
        float ak = 0, v = 0; for (int i = 0; i < N; i++) { ak += A[i] * K[i]; v += A[i] * A[i] * .5f; Top += A[i]; }
        S = MathF.Min(.75f, .6f / MathF.Max(.001f, ak)); Hs = 4 * MathF.Sqrt(v);                                                                             // 横移太大水面会自己打结
    }
    void Put(int i, float a, float k, float dir, float fi) { A[i] = a; K[i] = k; W[i] = MathF.Sqrt(G * k); Dx[i] = MathF.Sin(dir); Dz[i] = MathF.Cos(dir); Kx[i] = k * Dx[i]; Kz[i] = k * Dz[i]; Fi[i] = fi * C.TAU; }

    // 这一刻每道浪转到哪了：θ = Kx·x + Kz·z − ph
    public void Phase(double t, Span<float> ph) { for (int i = 0; i < N; i++) { double a = W[i] * t - Fi[i]; ph[i] = (float)(a - Math.Floor(a / Math.Tau) * Math.Tau); } }

    // 水面上 (x,z) 这一点原来在哪：把横移倒回去
    public void Rest(float x, float z, ReadOnlySpan<float> ph, out float qx, out float qz)
    {
        qx = x; qz = z; for (int n = 0; n < 5; n++) { float ox = 0, oz = 0; for (int i = 0; i < N; i++) { float c = A[i] * MathF.Cos(Kx[i] * qx + Kz[i] * qz - ph[i]); ox += c * Dx[i]; oz += c * Dz[i]; } qx = x - S * ox; qz = z - S * oz; }
    }
    public float Y(float x, float z, ReadOnlySpan<float> ph) { Rest(x, z, ph, out float qx, out float qz); float y = 0; for (int i = 0; i < N; i++) y += A[i] * MathF.Sin(Kx[i] * qx + Kz[i] * qz - ph[i]); return y; }
    public float Y(float x, float z, double t) { Span<float> ph = stackalloc float[N]; Phase(t, ph); return Y(x, z, ph); }
    public WaveAt At(float x, float z, ReadOnlySpan<float> ph)
    {
        Rest(x, z, ph, out float qx, out float qz); var o = default(WaveAt); float xx = 1, xy = 0, xz = 0, zy = 0, zz = 1;
        for (int i = 0; i < N; i++) { var (s, c) = MathF.SinCos(Kx[i] * qx + Kz[i] * qz - ph[i]); float a = A[i], ak = a * K[i]; o.Y += a * s; xx -= S * ak * s * Dx[i] * Dx[i]; xz -= S * ak * s * Dx[i] * Dz[i]; zz -= S * ak * s * Dz[i] * Dz[i]; xy += ak * c * Dx[i]; zy += ak * c * Dz[i]; o.V += new Vector3(S * a * W[i] * s * Dx[i], -a * W[i] * c, S * a * W[i] * s * Dz[i]); }
        o.N = Vector3.Normalize(Vector3.Cross(new Vector3(xz, zy, zz), new Vector3(xx, xy, xz))); return o;
    }
    // 静止点 q 挪到哪去了：画网格的式子，留给测试核对着色器
    public Vector3 Move(float qx, float qz, ReadOnlySpan<float> ph) { var p = new Vector3(qx, 0, qz); for (int i = 0; i < N; i++) { var (s, c) = MathF.SinCos(Kx[i] * qx + Kz[i] * qz - ph[i]); p += new Vector3(S * A[i] * c * Dx[i], A[i] * s, S * A[i] * c * Dz[i]); } return p; }

    // 船坐在浪上：比船短的浪前后左右抵消掉，船只跟着长浪走。给出水面托着船的高、纵倾（埋首为正）、横倾（右舷下沉为正）。船自己怎么跟上去由航行那一组算。deep 是潜艇的深度：越深浪越小
    public void Ride(float x, float z, float dir, float len, float beam, float deep, ReadOnlySpan<float> ph, out float y, out float pitch, out float roll)
    {
        float fs = MathF.Sin(dir), fc = MathF.Cos(dir), sy = 0, sf = 0, sr = 0;                                                                              // 前 (fs,fc)；左 (fc,−fs)
        for (int i = 0; i < N; i++)
        {
            float kf = Kx[i] * fs + Kz[i] * fc, kr = Kx[i] * fc - Kz[i] * fs, p = kf * len * .30f, q = kr * beam * .35f, a = A[i] / ((1 + p * p) * (1 + q * q)); if (deep > 0) a *= MathF.Exp(-K[i] * deep);
            var (s, c) = MathF.SinCos(Kx[i] * x + Kz[i] * z - ph[i]); sy += a * s; sf += a * kf * c; sr += a * kr * c;
        }
        y = sy; pitch = -MathF.Atan(sf); roll = MathF.Atan(sr);
    }
}
