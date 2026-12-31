using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;

namespace Era.Sim;

// 瞄准：射表给初值，再用和飞行完全一样的积分器打两三次“试射”修正，所以步长带来的误差互相抵消。见 docs/spec/physics.md 2.4
public sealed partial class Phys
{
    // 一种弹药一档装药的射表：仰角由小到大，落回同一高度时的距离、时间、落角正切、落速。打出地图以外的不再细算
    sealed class Tab { public float V, Rmax, Best; public int Top; public readonly float[] El = new float[NE], R = new float[NE], T = new float[NE], Ds = new float[NE], Ve = new float[NE]; }
    const int NE = 64; const float Far = 2400; static readonly float[] Chg = [.3f, .38f, .47f, .57f, .68f, .8f, .9f, 1]; Tab[] _tab;   // 曲射的装药（弓就是拉几成满）
    Tab Table(int ammo, int c)
    {
        if (_tab == null) Interlocked.CompareExchange(ref _tab, new Tab[_am.Length * Chg.Length], null); ref var o = ref _tab[ammo * Chg.Length + c]; var t = Volatile.Read(ref o); if (t != null) return t;                    // 两个线程同时算也没关系，结果一样
        return BuildTable(ref o, ammo, Db.Ammo[ammo].V0 * Chg[c]);
    }
    Tab BuildTable(ref Tab o, int ammo, float speed)
    {
        var t = new Tab { V = speed }; ref readonly var m = ref _am[ammo]; bool far = false;
        for (int k = 0; k < NE; k++) { float e = t.El[k] = MathF.Pow(k / (NE - 1f), 1.7f) * 1.45f; if (k == 0) { t.Ve[0] = t.V; continue; } if (far && e < .7f) { t.R[k] = Far; t.T[k] = t.T[k - 1]; t.Ds[k] = t.Ds[k - 1]; t.Ve[k] = t.Ve[k - 1]; continue; } Fall(m, Db.Ammo[ammo].BurnT, new(0, MathF.Sin(e) * t.V, MathF.Cos(e) * t.V), out t.R[k], out t.T[k], out t.Ds[k], out t.Ve[k]); far = t.R[k] >= Far; if (t.R[k] > t.Rmax) { t.Rmax = t.R[k]; t.Top = k; t.Best = e; } }
        Volatile.Write(ref o, t); return t;
    }
    static void Fall(in Am m, float burn, Vector3 v, out float r, out float t, out float ds, out float ve)
    {
        Vector3 p = default; t = 0; for (int k = 0; k < 2400; k++) { int n = Drag.Sub(v.Length()); float h = C.DT / n; for (int i = 0; i < n; i++) { var q = p; var o = v; Drag.Step(ref p, ref v, m.Sh, m.Kb, default, t < burn ? m.Acc : 0, h); t += h; if (p.Y < 0 && v.Y < 0 || p.Z >= Far) { float s = p.Y < 0 && q.Y > p.Y ? q.Y / (q.Y - p.Y) : 1; r = MathF.Min(Far, q.Z + (p.Z - q.Z) * s); t -= h * (1 - s); v = o + (v - o) * s; ds = MathF.Max(0, -v.Y / MathF.Max(1, v.Z)); ve = v.Length(); return; } } }
        r = p.Z; ds = 9; ve = v.Length();
    }
    // 曲射用够得着的最小一档装药。目标太近、最小装药也落不下来的榴弹炮，就用最小装药的低弹道
    Tab Charge(AmmoDef a, float d, float dy, ref bool high)
    {
        int c = Chg.Length - 1; if (high && a.M < .2f && a.V0 > 150) high = false; if (!high || a.BurnT > 0) return Table(a.Id, c);                       // 枪弹没有曲射
        for (int k = 0; k < c; k++) { var q = Table(a.Id, k); if (q.Rmax < (d + MathF.Max(0, dy)) * 1.1f + 2) continue; if (d < q.R[NE - 1] * 1.05f + 1 && a.M > .7f && !a.Sticks) high = false; return q; } return Table(a.Id, c);
    }
    // 查表：平射从小仰角往上找，曲射从大仰角往下找
    static bool Look(Tab t, float d, bool high, out float el, out float tof, out float ds, out float ve)
    {
        el = tof = ds = ve = 0; int k; if (d > t.Rmax) { k = t.Top; el = t.El[k]; tof = t.T[k]; ds = t.Ds[k]; ve = t.Ve[k]; return d < t.Rmax * 1.03f; }
        if (!high) { for (k = 1; k < t.Top && t.R[k] < d; k++) ; k--; } else { for (k = NE - 2; k > t.Top && t.R[k] < d; k--) ; if (k == NE - 2 && t.R[NE - 1] > d) { el = t.El[NE - 1]; return false; } }
        float s = M0.Clamp01((d - t.R[k]) / (MathF.Abs(t.R[k + 1] - t.R[k]) < 1e-3f ? 1 : t.R[k + 1] - t.R[k])); el = M0.Mix(t.El[k], t.El[k + 1], s); tof = M0.Mix(t.T[k], t.T[k + 1], s); ds = M0.Mix(t.Ds[k], t.Ds[k + 1], s); ve = M0.Mix(t.Ve[k], t.Ve[k + 1], s); return true;
    }
    // 试射：朝 (ex,ez) 方向走到水平距离 d 时，高度、偏左偏右、用了多久、速度
    bool Trial(in Am m, float burn, Vector3 v, float ex, float ez, float d, out float y, out float lat, out float t, out Vector3 ve)
    {
        Vector3 p = default; t = 0; var w10 = B.Wind; bool wind = w10 != default; float al = 0;
        for (int k = 0; k < 1800; k++)
        {
            int n = Drag.Sub(v.Length()); float h = C.DT / n; var w = wind ? w10 * Drag.Wind(p.Y + 1.5f) : default;
            for (int i = 0; i < n; i++) { var q = p; var o = v; Drag.Step(ref p, ref v, m.Sh, m.Kb, w, t < burn ? m.Acc : 0, h); float a = p.X * ex + p.Z * ez; if (a >= d) { float s = (d - al) / MathF.Max(1e-6f, a - al); q += (p - q) * s; y = q.Y; lat = q.X * ez - q.Z * ex; t += h * s; ve = o + (v - o) * s; return true; } if (a <= al && t > .1f || p.Y < -300) { y = p.Y; lat = 0; ve = v; return false; } al = a; t += h; }
        }
        y = p.Y; lat = 0; ve = v; return false;
    }

    partial void AimX(AmmoDef a, Vector3 from, Vector3 to, Vector3 vTgt, bool high, ref bool ok, ref Vector3 v, ref float tof)
    {
        if (a.V0 <= 1) return;
        var g = to - from; var tab = Charge(a, M0.Hyp(g.X, g.Z), g.Y, ref high);
        AimTab(a, tab, g, vTgt, high, ref ok, ref v, ref tof);
    }
    void AimTab(AmmoDef a, Tab tab, Vector3 g, Vector3 vTgt, bool high, ref bool ok, ref Vector3 v, ref float tof)
    {
        ref readonly var m = ref _am[a.Id]; float d, dy, th = 0, T = 0;
        float V = tab.V, psi = 0, thp = 0, yp = 0, dp = 0; bool prev = false;
        for (int k = 0; k < 2; k++) { var q = g + vTgt * T; d = M0.Hyp(q.X, q.Z); dy = q.Y; if (d < .5f) { float L = q.Length(); if (L < .05f) return; v = q / L * V; tof = L / V; ok = true; return; } if (!Look(tab, high ? d + dy / MathF.Max(.5f, Ds(tab, d)) : MathF.Sqrt(d * d + dy * dy), high, out th, out T, out _, out _)) { if (high || dy >= 0 || d > tab.Rmax * 1.6f) return; } if (!high) th += MathF.Atan2(dy, d); }
        for (int n = 0; n < 14; n++)
        {
            var q = g + vTgt * T; d = M0.Hyp(q.X, q.Z); if (d < .3f) return; float ex = q.X / d, ez = q.Z / d, cp = MathF.Cos(psi), sp = MathF.Sin(psi), ct = MathF.Cos(th), t0 = T; var u = new Vector3((ex * cp + ez * sp) * ct, MathF.Sin(th), (ez * cp - ex * sp) * ct) * V;
            if (!Trial(m, a.BurnT, u, ex, ez, d, out float y, out float lat, out float t, out _)) { if (n > 8) return; th += high ? -.03f : th < tab.Best ? .03f : 0; prev = false; continue; }
            float e = y - q.Y, tol = MathF.Max(.01f, d * 1e-4f); T = t; if (MathF.Abs(e) < tol && MathF.Abs(lat) < tol && vTgt.Length() * MathF.Abs(t - t0) < 5 * tol) { v = u; tof = t; ok = true; return; }
            float s = d / (ct * ct) - C.Grav * t * t * MathF.Tan(th); if (prev && MathF.Abs(th - thp) > 1e-5f && MathF.Abs(d - dp) < 1e-3f * d) { float s2 = (y - yp) / (th - thp); if (s2 * s > 0 || MathF.Abs(s) < d * .3f) s = s2; } if (MathF.Abs(s) < d * .02f) return;                 // 已经在最大射程附近
            thp = th; yp = y; dp = d; prev = true; th = Math.Clamp(th - Math.Clamp(e / s, -.12f, .12f), -1.5f, 1.52f); psi -= lat / d;
        }
    }
    static float Ds(Tab t, float d) { Look(t, d, true, out _, out _, out float s, out _); return s; }

    // 牵引榴弹炮的地图缩距档。单独缓存，避免同时改变迫击炮、步枪、舰炮等的常规射表。
    // 按未散布的瞄准距离定档，炮口移动或落点微调时不会在临界处反复切换装药。
    static readonly float[] ShortSpeed = [48, 55, 63, 72, 82, 94, 107, 122, 139, 158, 180, 205];
    Tab[] _shortTab;
    internal bool AimHowitzer(AmmoDef a, Vector3 from, Vector3 to, Vector3 motion, float nominal, bool high, float limit, out Vector3 v, out float tof)
    {
        if (_shortTab == null) Interlocked.CompareExchange(ref _shortTab, new Tab[_am.Length * ShortSpeed.Length], null);
        var g = to - from; float need = Math.Min(Far, (nominal + Math.Max(0, g.Y)) * 1.15f + 2);
        v = default; tof = 0;
        for (int i = 0; i < ShortSpeed.Length; i++)
        {
            float speed = ShortSpeed[i]; if (speed * speed < C.Grav * need) continue;
            ref var entry = ref _shortTab[a.Id * ShortSpeed.Length + i];
            var tab = Volatile.Read(ref entry) ?? BuildTable(ref entry, a.Id, speed);
            if (tab.Rmax < need) continue;
            // 高弧越过炮架极限时求同档低弧。截掉初速向量的仰角会让弹着点跑远。
            for (int arc = high && limit > C.PI * .25f ? 1 : 0; arc >= 0; arc--)
            {
                bool ok = false;
                AimTab(a, tab, g, motion, arc != 0, ref ok, ref v, ref tof);
                if (ok && MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)) <= limit) return true;
            }
        }
        return false;
    }

    // 平射到 d 米时还有多快、落得多陡（正切）、飞多久。装甲毁伤估计、界面显示穿深用
    public bool At(AmmoDef a, float d, out float speed, out float slope, out float tof) => Look(Table(a.Id, Chg.Length - 1), d, false, out _, out tof, out slope, out speed);
}
