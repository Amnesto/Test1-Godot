using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.View;

// 半米一格的细地形：壕沟断面、胸墙、弹坑。算出每个格点往旁边挪多少（壕壁要竖直）、多高、法线、采光、翻土、积水。照抄网页版 w1_field.js 的 land
sealed class FineLand
{
    readonly int N, bins; readonly float Half; const float Td = 1.95f; // Td 一线壕深，米
    sealed class Seg { public Trench L; public float X, Z, Ux, Uz, Ln, Nx, Nz, W, Dep; public bool Fa; }
    readonly LandData _d; readonly LandState _g; readonly List<Seg>[] _h;

    public FineLand(LandData d, LandState g)
    {
        _d = d; _g = g; Half = d.Radius; N = d.Detail; bins = d.Radius / 2; _h = new List<Seg>[bins * bins]; foreach (var l in d.Trenches)
        {
            var P = l.L; for (int n = 1; n < P.N; n++)
            {
                float vx = P.X[n] - P.X[n - 1], vz = P.Z[n] - P.Z[n - 1], ln = MathF.Max(MathF.Sqrt(vx * vx + vz * vz), 1e-3f), nx = -vz / ln, nz = vx / ln; int fa = l.K == "c" ? 0 : nz * l.To > .45f ? 1 : nz * l.To < -.45f ? -1 : 0, f = fa == 0 ? 1 : fa;
                var s = new Seg { L = l, X = P.X[n - 1], Z = P.Z[n - 1], Ux = vx / ln, Uz = vz / ln, Ln = ln, Nx = nx * f, Nz = nz * f, Fa = fa != 0, W = l.Hw, Dep = l.K == "c" ? Td - .15f : Td }; const float q = 4;
                for (int j = Cl(MathF.Min(P.Z[n - 1], P.Z[n]) - q); j <= Cl(MathF.Max(P.Z[n - 1], P.Z[n]) + q); j++) for (int i = Cl(MathF.Min(P.X[n - 1], P.X[n]) - q); i <= Cl(MathF.Max(P.X[n - 1], P.X[n]) + q); i++) (_h[j * bins + i] ??= []).Add(s);
            }
        }
    }
    int Cl(float v) => Math.Clamp((int)MathF.Floor((v + Half) / 4), 0, bins - 1);
    static float Ss(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }

    // 土桥、通道：壕沟在这里填平
    float Caus(float x, float z) { float f = 1; foreach (var c in _d.Causeways) { float a = x - c.x, b = z - c.z; if (MathF.Abs(a) < 14 && MathF.Abs(b) < 14 && MathF.Abs(a * c.dx + b * c.dz) < 9) { float o = MathF.Abs(a * c.dz - b * c.dx); if (o < 3.4f) f = MathF.Min(f, Ss(2.3f, 3.2f, o)); } } return f; }
    // 胸墙的断面。sd 往迎敌面偏多少，d 离中线多远
    static float Rim(Seg s, float sd, float d) { float p = s.Fa ? sd > 0 ? .32f : .24f : .2f, c = s.W + (s.Fa && sd > 0 ? 1.4f : 1.25f), e = (d - c) / .85f; return MathF.Min(p * MathF.Exp(-e * e) + (d < c ? p * .5f * (1 - (d - s.W - .42f) / (c - s.W - .42f)) : 0), p * 1.02f); }

    float D(int i, int j) => i < 0 || j < 0 || i >= N || j >= N ? 0 : _g.Det[j * N + i] * .01f;

    // 算 [i0,i1)×[j0,j1) 这一块，按行紧排。h 是半精度的米；a：xz 挪动、法线 xz；b：采光、翻土、积水
    public void Fill(int i0, int j0, int i1, int j1, ushort[] h, byte[] a, byte[] b) { int w = i1 - i0; void Row(int j) { for (int i = i0; i < i1; i++) One(i, j, (j - j0) * w + i - i0, h, a, b); } if ((j1 - j0) * w > 20000) Parallel.For(j0, j1, Row); else for (int j = j0; j < j1; j++) Row(j); }

    void One(int i, int j, int k, ushort[] H, byte[] A, byte[] B)
    {
        int o = k * 4; A[o] = A[o + 1] = A[o + 2] = A[o + 3] = 128; B[o] = 255; B[o + 1] = B[o + 2] = 0; B[o + 3] = 255; H[k] = 0; float d0 = D(i, j), l = D(i - 1, j), r = D(i + 1, j), u = D(i, j - 1), v = D(i, j + 1); if (d0 == 0 && MathF.Abs(l) + MathF.Abs(r) + MathF.Abs(u) + MathF.Abs(v) <= .005f) return;
        float x = i * .5f - Half, z = j * .5f - Half, x0 = x, z0 = z, h = d0, soil = 0, wet = 0, ao = 1; Seg q = null; float qe = 2.6f, qd = 0, ex = 0, ez = 0; var S = _h[Cl(z) * bins + Cl(x)];
        if (S != null) foreach (var s in S) { float p = x - s.X, c = z - s.Z, t = Math.Clamp(p * s.Ux + c * s.Uz, 0, s.Ln), gx = p - s.Ux * t, gz = c - s.Uz * t, d = MathF.Sqrt(gx * gx + gz * gz), e = d - s.W; if (e < qe) { qe = e; q = s; qd = d; ex = gx; ez = gz; } }
        if (q != null && !(d0 == 0 && qe > .3f))
        {
            float f = Caus(x, z), dl = d0 - _d.Det[j * N + i] * .01f, sd = ex * q.Nx + ez * q.Nz, hh; // dl 是开战以后又炸掉的
            if (qe < .05f) { hh = -q.Dep; if (qe > -.45f && f > .99f && qd > .02f) { float n = q.W + .10f; x += ex / qd * (n - qd); z += ez / qd * (n - qd); } }
            else if (qe < .30f) { hh = Rim(q, sd, q.W + .42f); if (f > .99f) { float n = q.W + .30f; x += ex / qd * (n - qd); z += ez / qd * (n - qd); } }
            else hh = Rim(q, sd, qd);
            h = hh * q.L.Dug * f + dl; soil = 1 - Ss(.9f, 2.3f, qe) * .9f; if (qe < .05f && f > .5f) { ao = .40f + .12f * (qd / q.W); wet = .34f; }
        }
        else if (d0 != 0) { float e = (D(i - 2, j) + D(i + 2, j) + D(i, j - 2) + D(i, j + 2) + D(i - 2, j - 2) + D(i + 2, j + 2) + D(i - 2, j + 2) + D(i + 2, j - 2)) / 8 - d0; ao = Math.Clamp(1 - MathF.Max(0, e) * .75f, .45f, 1); soil = Ss(.015f, .10f, MathF.Abs(d0)); wet = d0 < -.45f ? .30f : 0; }
        float nx = l - r, nz = u - v, m = 1 / MathF.Sqrt(nx * nx + nz * nz + 1); H[k] = BitConverter.HalfToUInt16Bits((System.Half)h); A[o] = Q((x - x0) / 1.2f); A[o + 1] = Q((z - z0) / 1.2f); A[o + 2] = Q(nx * m * .5f); A[o + 3] = Q(nz * m * .5f); B[o] = (byte)(ao * 255); B[o + 1] = (byte)(soil * 255); B[o + 2] = (byte)(wet * 255);
    }
    static byte Q(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255) + 128, 0, 255);
}