using System;
using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 海上的外弹道：真飞、射表、瞄准用同一条积分式。阻力、空气都从 Drag 来，这里只把时间积得更准（中点法），所以一步 .1 秒走一次就够，
// 不用像陆战那样切成四小段。瞄准先查射表估一个仰角，再照真的试飞，差多少补多少
public static class SeaArc
{
    public const int NE = 97; const float Half = C.PI / 2, MaxT = 260;                            // 0 到 90 度分 96 格，低处密
    public readonly struct Body // 一种弹飞起来要用的几个数
    {
        public readonly DragShape S; public readonly float Kb, Acc, Burn; public Body(AmmoDef a) { S = a.Shape; Kb = Drag.Kb(a); Acc = a.Thrust > 0 && a.M > 0 ? a.Thrust / a.M : 0; Burn = a.BurnT; }
        // 阻力大的小弹步子小，重弹步子大：一步里阻力吃掉的速度不超过百分之三
        public float Dt(float v0) => Math.Clamp(.03f / MathF.Max(1e-4f, Kb * .3f * v0), .04f, Acc > 0 ? .1f : .4f);
    }

    // 走 h 秒。中点法：先走半步看中间的速度和空气，再用它走完整步。t 是出膛多久了，只有火箭用
    public static void Step(ref Vector3 p, ref Vector3 v, in Body b, Vector3 w, float h, float t = 1e9f)
    {
        Drag.Air(p.Y + v.Y * h * .5f, out float ro, out float sn); float k = b.Kb * ro, c = 1 / sn, half = h * .5f; var q = v - w; float u = q.Length(); var m = v - q * (k * Drag.Cd(b.S, u * c) * u * half); m.Y -= C.Grav * half;
        q = m - w; u = q.Length(); var n = v - q * (k * Drag.Cd(b.S, u * c) * u * h); n.Y -= C.Grav * h; if (t < b.Burn && b.Acc > 0) { var d = v / MathF.Max(1, v.Length()) * (b.Acc * MathF.Min(h, b.Burn - t)); n += d; m += d * .5f; } p += m * h; v = n;
    }
    // 这一步里高度正好是 y（自己也以 vy 上下动）的那一刻，0..h。这一小段当抛物线
    static float Cross(Vector3 p, Vector3 v, Vector3 v2, float h, float y, float vy) { float a = (v2.Y - v.Y) / h * .5f, b = v.Y - vy, c = p.Y - y, t; if (MathF.Abs(a) < 1e-6f) t = b != 0 ? -c / b : 0; else { float d = b * b - 4 * a * c; if (d < 0) d = 0; t = (-b - MathF.Sqrt(d)) / (2 * a); } return Math.Clamp(t, 0, h); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] static Vector3 At(Vector3 p, Vector3 v, Vector3 v2, float h, float t) => p + v * t + (v2 - v) * (t * t * .5f / h);

    // ---- 射表：每种弹、每半米每秒初速一张，谁先算都一样 ----
    public sealed class Tab
    {
        public readonly float V0; public readonly float[] R = new float[NE], T = new float[NE], V = new float[NE], F = new float[NE], Best = new float[NE]; public readonly int Top; public readonly float Max;   // 落到出膛高度时：多远、多久、多快、落角；Best 仰角不超过这一格最远多远
        public Tab(AmmoDef a, float v0)
        {
            V0 = v0; var b = new Body(a); float h = b.Dt(v0); V[0] = v0;
            for (int i = 1; i < NE; i++)
            {
                float e = Angle(i), t = 0; Vector3 p = default, v = new(MathF.Cos(e) * v0, MathF.Sin(e) * v0, 0); float g = i < 12 ? MathF.Min(h, v.Y / C.Grav * .3f) : h;
                while (true) { var p0 = p; var u0 = v; Step(ref p, ref v, b, default, g, t); if (p.Y < 0 && v.Y < 0 || t > MaxT) { float k = Cross(p0, u0, v, g, 0, 0); var q = At(p0, u0, v, g, k); var u = u0 + (v - u0) * (k / g); R[i] = MathF.Max(0, q.X); T[i] = t + k; V[i] = u.Length(); F[i] = MathF.Atan2(-u.Y, u.X); break; } t += g; }
                Best[i] = MathF.Max(Best[i - 1], R[i]); if (R[i] > R[Top]) Top = i;
            }
            float l = R[Math.Max(0, Top - 1)], m = R[Top], r = R[Math.Min(NE - 1, Top + 1)], c = l - 2 * m + r, x = c < 0 ? .5f * (l - r) / c : 0; Max = m - .25f * (l - r) * x;    // 最高点在两格之间
        }
        public static float Angle(float i) { float x = i / (NE - 1); return Half * x * MathF.Sqrt(x); }
        static float Index(float e) { float x = MathF.Cbrt(Math.Clamp(e / Half, 0, 1)); return x * x * (NE - 1); }
        static float Get(float[] a, float u) { int i = Math.Clamp((int)u, 0, NE - 2); float f = u - i, p1 = a[i], p2 = a[i + 1], p0 = i > 0 ? a[i - 1] : 2 * p1 - p2, p3 = i < NE - 2 ? a[i + 2] : 2 * p2 - p1; return p1 + .5f * f * (p2 - p0 + f * (2 * p0 - 5 * p1 + 4 * p2 - p3 + f * (3 * (p1 - p2) + p3 - p0))); }
        // 打 d 米远在表里第几格；high 走高弹道
        public float Find(float d, bool high = false)
        {
            if (d >= R[Top]) return Top; int a = high ? NE - 1 : 0, b = Top; while (Math.Abs(b - a) > 1) { int m = (a + b) / 2; if (R[m] <= d) a = m; else b = m; }
            float lo = a, hi = b; for (int n = 0; n < 14; n++) { float m = (lo + hi) * .5f; if (Get(R, m) <= d) lo = m; else hi = m; } return (lo + hi) * .5f;
        }
        public float El(float d, bool high = false) => Angle(Find(d, high)); public float Time(float u) => Get(T, u); public float Speed(float u) => Get(V, u); public float Fall(float u) => Get(F, u);
        public float Reach(float el) { float u = Index(el); return u >= Top ? Max : MathF.Max(Get(R, u), Best[(int)u]); }
    }
    static readonly ConcurrentDictionary<(AmmoDef, int), Tab> _all = new(); static readonly Func<(AmmoDef a, int v), Tab> _make = static k => new Tab(k.a, k.v * .5f);
    public static Tab Of(AmmoDef a, float v0) { var k = (a, Math.Max(2, (int)MathF.Round(v0 * 2))); return _all.TryGetValue(k, out var t) ? t : _all.GetOrAdd(k, _make); }

    // ---- 试飞 ----
    // 飞到落回高度 y（目标自己以 vy 上下动）。一直没飞到那么高就返回 false
    static bool Fall(in Body b, Vector3 w, Vector3 p, Vector3 v, float y, float vy, float h, out Vector3 at, out float t)
    {
        t = 0; bool up = p.Y >= y; at = p; while (t < MaxT) { var p0 = p; var u0 = v; Step(ref p, ref v, b, w, h, t); float y1 = y + vy * (t + h); if (p.Y >= y1) up = true; else if (v.Y < vy) { if (!up) { float a = (v.Y - u0.Y) / h, k0 = Math.Clamp(a < 0 ? (vy - u0.Y) / a : 0, 0, h); if (At(p0, u0, v, h, k0).Y < y + vy * (t + k0)) return false; } float k = Cross(p0, u0, v, h, y + vy * t, vy); at = At(p0, u0, v, h, k); t += k; return true; } t += h; } return false;
    }
    // 飞到和目标一样远（沿 dir 量），看那一刻差多少。打天上的东西用
    static bool Pass(in Body b, Vector3 w, Vector3 p, Vector3 v, Vector3 to, Vector3 vt, Vector3 dir, float h, out Vector3 miss, out float t)
    {
        t = 0; miss = default; while (t < 90) { var p0 = p; var u0 = v; Step(ref p, ref v, b, w, h, t); float s1 = Vector3.Dot(p - to - vt * (t + h), dir); if (s1 >= 0) { float s0 = Vector3.Dot(p0 - to - vt * t, dir), k = Math.Clamp(h * -s0 / MathF.Max(1e-4f, s1 - s0), 0, h); for (int n = 0; n < 2; n++) { float s = Vector3.Dot(At(p0, u0, v, h, k) - to - vt * (t + k), dir), r = Vector3.Dot(u0 + (v - u0) * (k / h) - vt, dir); if (r > 1) k = Math.Clamp(k - s / r, 0, h); } miss = At(p0, u0, v, h, k) - to - vt * (t + k); t += k; return true; } t += h; } return false;
    }

    public static bool Aim(AmmoDef a, float v0, Vector3 from, Vector3 to, Vector3 vt, Vector3 vs, Vector3 wind, bool high, out Vector3 v, out float tof)
    {
        v = default; tof = 0; if (!(v0 > 1)) return false; var tb = Of(a, v0); var b = new Body(a); float dx = to.X - from.X, dz = to.Z - from.Z, dy = to.Y - from.Y, d0 = MathF.Sqrt(dx * dx + dz * dz), far = Vector3.Distance(from, to); if (d0 - (vt - vs).Length() * MaxT > tb.Max) return false;
        float t = tb.Time(tb.Find(far, high)); var rel = vt - vs; bool up = !high && dy > 0 && dy * 2.5f > d0 * MathF.Tan(tb.Fall(tb.Find(MathF.Min(far, tb.Max * .99f)))); if (!up)   // 目标比炮高，弹到那里还在往上走或者几乎平着：找不到“落下来”的那一刻，改成看飞到一样远时差多少
        {
            float ax = to.X + rel.X * t, az = to.Z + rel.Z * t, tol = .3f + 1e-5f * d0, err = 1e9f; for (int n = 0; n < 9; n++)
            {
                float x = ax - from.X, z = az - from.Z, d = MathF.Sqrt(x * x + z * z); if (d < 1e-3f) { z = 1e-3f; d = 1e-3f; } if (d > tb.Max * 1.04f + 20) return false; float el = tb.El(d, high) + (high ? 0 : MathF.Atan2(dy, MathF.Max(1, d))); var (se, ce) = MathF.SinCos(el);
                v = new Vector3(x / d * ce, se, z / d * ce) * v0; if (!Fall(b, wind, from, v + vs, to.Y, vt.Y, MathF.Min(b.Dt(v0), MathF.Max(.01f, t * .25f)), out var p, out tof)) { up = !high; break; }
                float ex = p.X - to.X - vt.X * tof, ez = p.Z - to.Z - vt.Z * tof; err = MathF.Sqrt(ex * ex + ez * ez); if (err < tol) return true; ax -= ex; az -= ez;
            }
            if (!up) return err < 5 + 5e-4f * d0;
        }
        {
            float e0 = tb.El(MathF.Min(far, tb.Max * .98f)) + MathF.Atan2(dy, MathF.Max(1e-3f, d0)), hx = d0 > 1e-3f ? dx / d0 : 0, hz = d0 > 1e-3f ? dz / d0 : 1; var aim = from + new Vector3(hx * MathF.Cos(e0), MathF.Sin(e0), hz * MathF.Cos(e0)) * far + rel * t; float err = 1e9f, h = MathF.Min(b.Dt(v0), MathF.Max(.02f, t * .1f));
            for (int n = 0; n < 9; n++) { var q = aim - from; float l = q.Length(); if (l < 1e-3f) return false; v = q * (v0 / l); var dir = to + vt * t - from; dir /= MathF.Max(1e-3f, dir.Length()); if (!Pass(b, wind, from, v + vs, to, vt, dir, h, out var miss, out tof)) return false; t = tof; err = miss.Length(); if (err < .3f + 1e-5f * far) return true; aim -= miss; }
            return err < 3 + 1e-3f * far;
        }
    }
}
