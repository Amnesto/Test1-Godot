using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 机上的武器：固定机枪机炮、火箭、空空导弹、空地导弹。每一发都带着飞机自己的速度飞出去，打不打得中看弹道
public sealed partial class Aircraft
{
    // 从正在飞的飞机上打一发：算好提前量和下坠，枪口只能偏离机头 cone 弧度，散布 sig 弧度
    void Bullet(AirBrain b, AirRec.Plane p, AmmoDef a, Vector3 from, Vector3 at, Vector3 vt, float sig, ref Rand r, float cone = 9)
    {
        var d = at - from; float l = d.Length(); if (l < 1) return; float vp = Vector3.Dot(p.Vel, d / l); if (!B.Phys.At(a, l, out _, out _, out float t)) t = l / a.V0; t *= a.V0 / MathF.Max(60, a.V0 + vp); var n = Vector3.Normalize(d + (vt - p.Vel) * t + vt * (C.DT * .5f) + new Vector3(0, .5f * C.Grav * t * t, 0));
        if (cone < 3) { float c = Vector3.Dot(n, p.Az), m = MathF.Cos(cone); if (c < m) { var w = n - p.Az * c; float wl = w.Length(); if (wl > 1e-4f) n = p.Az * m + w * (MathF.Sin(cone) / wl); } }
        n = Vector3.Normalize(n + p.Ax * (sig * r.Gauss()) + p.Ay * (sig * r.Gauss())); B.Phys.Fire(new Shot { P = from, V = n * a.V0 + p.Vel, Ammo = (short)a.Id, Man = -1, Un = b.U.Id, Tgt = -1, Fac = b.U.Fac, SkipVeh = -1, SkipBox = -1 });
    }
    // 固定武器打一刻：每挺都按真实射速，穿甲弹和榴弹轮着来。返回这一刻打没打出子弹
    bool Guns(AirBrain b, AirRec.Plane p, AirType T, Vector3 at, Vector3 vt, float cone)
    {
        var gs = T.Fit.Guns; if (gs.Length == 0 || p.Am <= 0) return false; p.Am -= C.DT; var r = B.Rng(b.U.O + p.I, Use.Fire); AmmoDef last = null; float x = T.Muz[0]; for (int i = 0; i < gs.Length && i < p.Acc.Length; i++)
        {
            var (ap, he, n) = gs[i]; p.Acc[i] += n * C.DT / ap.Cycle; float s = MathF.Sqrt(ap.Sa * ap.Sa + ap.Sm * ap.Sm); while (p.Acc[i] >= 1) { p.Acc[i]--; p.GunN++; var a = he != null && (p.GunN & 1) == 0 ? he.Ammo : ap.Ammo; float sd = (p.GunN >> 1 & 1) == 0 ? 1 : -1; Bullet(b, p, a, p.World(new(sd * x, T.Muz[2], T.Muz[1])), at, vt, s, ref r, cone); last = a; }
        }
        p.ShotT = b.U.ShotT = B.T; if (last != null) B.Say(new Ev { T = EvT.Shot, P = p.World(new(0, T.Muz[2], T.Muz[1])), V = p.Az, A = b.U.Id, B = b.U.O + p.I, C = last.Id, F = last.DRef * 1000, Fac = b.U.Fac }); return last != null;
    }
    // 对地扫射。mode 0 打 p.Aim，1 打机头指着的地面。迎着高射火力冲，手就不稳
    void Strafe(AirBrain b, AirRec.Plane p, AirType T, int mode)
    {
        var to = p.Aim; if (mode == 1) { float h = MathF.Max(8, p.Agl(B.L)), s = MathF.Max(.12f, -p.Az.Y), d = Lim(h / s, 90, 480); to = p.Pos + p.Az * d; to.Y = G(to.X, to.Z) + .6f; } var r = B.Rng(b.U.O + p.I, Use.Aim); float j = B.T - p.FkT < 1.6f ? 6.5f : 2.5f; to.X += r.R(-j, j); to.Z += r.R(-j, j); p.Fired |= Guns(b, p, T, to, default, .1f);
    }

    // 火箭：带着飞机的速度离架，自己加速一秒左右。先在脑子里飞两遍，把机头抬到刚好
    void Rocket(AirBrain b, AirRec.Plane p, AirType T, Vector3 to)
    {
        var a = T.Fit.Rocket; if (a == null || p.RkT > B.T || p.Rk <= 0) return; p.RkT = B.T + .16f; p.Rk--; p.Show(); var r = B.Rng(b.U.O + p.I, Use.Fire, 130 + p.Rk); float sd = p.Rk % 2 == 0 ? 1 : -1; var from = p.World(new(sd * (T.D.Hel ? 1.6f : T.D.Span * .22f), T.D.Hel ? T.Body.Y0 + .3f : -.9f, .6f)); float j = B.T - p.FkT < 1.6f ? .034f : .017f;
        var n = Loft(a, from, p.Vel, to, p.Az, T.D.Hel ? .16f : .12f); n = Vector3.Normalize(n + p.Ax * (r.Gauss() * j) + p.Ay * (r.Gauss() * j)); var v = n * a.V0 + p.Vel; B.Phys.Fire(new Shot { P = from, V = v, Ammo = (short)a.Id, Man = -1, Un = b.U.Id, Tgt = b.A.Job.Target, Fac = b.U.Fac, SkipVeh = -1, SkipBox = -1 }); B.Say(new Ev { T = EvT.Launch, P = from, V = n, A = b.U.Id, B = -1, C = a.Id, F = a.DRef * 1000, Fac = b.U.Fac }); p.ShotT = b.U.ShotT = B.T;
    }
    // 从运动着的飞机上打无控火箭：离架方向和机头差不超过 cone
    Vector3 Loft(AmmoDef a, Vector3 from, Vector3 vp, Vector3 to, Vector3 az, float cone)
    {
        float kb = Drag.Kb(a), ac = a.BurnT > 0 ? a.Thrust / a.M : 0, D = M0.Hyp(to.X - from.X, to.Z - from.Z), ty = to.Y; var n = Vector3.Normalize(to - from); var aim = to; for (int k = 0; k < 3; k++)
        {
            n = Vector3.Normalize(aim - from); float c = Vector3.Dot(n, az), m = MathF.Cos(cone); if (c < m) { var w = n - az * c; float l = w.Length(); if (l > 1e-4f) n = az * m + w * (MathF.Sin(cone) / l); } var p = from; var v = n * a.V0 + vp; float s = 0; for (int i = 0; i < 160; i++) { Drag.Step(ref p, ref v, a.Shape, kb, B.Wind * Drag.Wind(p.Y - ty), i * .05f < a.BurnT ? ac : 0, .05f); s = M0.Hyp(p.X - from.X, p.Z - from.Z); if (s >= D || p.Y < ty - 40) break; }
            float f = s > 1 ? D / s : 1; var at = from + (p - from) * f; aim += new Vector3(to.X - at.X, to.Y - at.Y, to.Z - at.Z) * (s >= D * .98f ? 1 : .5f);
        }
        return n;
    }

    // 半秒看一次：能不能放导弹
    void Shoots(AirBrain b, AirRec.Plane p)
    {
        if ((B.Tick + b.U.Id * 3 + p.I * 5) % 10 != 0 || p.Ph_ == AirPh.Out && p.Bad || p.MsT > B.T || MathF.Abs(p.P) > .7f) return; var m = b.T.Fit.Miss; for (int i = 0; i < m.Length && i < 3; i++) { if (p.Ms[i] <= 0) continue; if (m[i].M.Pk != null ? Aam(b, p, i) : p.Ph_ != AirPh.Out && Agm(b, p, i)) return; }
    }
    bool Aam(AirBrain b, AirRec.Plane p, int i)
    {
        var (m, a, _) = b.T.Fit.Miss[i]; float cone = m.Asp ? .24f : .5f, bs = 1e9f; AirRec.Plane t = null; Unit tu = null; foreach (var o in All)
        {
            if (!B.Foe(o.U, b.U)) continue; foreach (var q in o.A.Planes) { if (!q.On) continue; var w = q.Pos - p.Pos; float d = w.Length(); if (d < m.R0 || d > m.R1 * .85f || d >= bs || MathF.Abs(q.X) > B.Half + 40 || MathF.Abs(q.Z) > B.Half + 40) continue; if (Vector3.Dot(w / d, p.Az) < MathF.Cos(cone) || m.Asp && MathF.Cos(M0.Wrap(q.H - MathF.Atan2(w.X, w.Z))) < .35f || Ms.On(b.U.Fac, o.U.Id, q.I) > 0) continue; if (!B.L.LosY(p.X, p.Z, p.Y, q.X, q.Z, q.Y)) continue; bs = d; t = q; tu = o.U; }
        }
        if (t == null) return false; var r = B.Rng(b.U.O + p.I, Use.Missile, i); p.Ms[i]--; p.MsT = B.T + 7 + 4 * r.F(); var from = p.World(new((p.Ms[i] & 1) == 0 ? b.T.D.Span * .3f : -b.T.D.Span * .3f, b.T.D.Hel ? 1 : -.4f, 1)); Ms.Shoot(b.U, p.I, m, a, from, Vector3.Normalize(t.Pos - from), p.V, tu.Id, t.I); p.ShotT = b.U.ShotT = B.T; return true;
    }
    bool Agm(AirBrain b, AirRec.Plane p, int i)
    {
        var (m, a, _) = b.T.Fit.Miss[i]; var A = b.A; Unit t = null; float bs = 1e9f; foreach (var e in B.Units)
        {
            if (e.Veh is not { Dead: false } v || !e.Here || !B.Foe(e, b.U) || (e.SeenBy >> b.U.Fac & 1) == 0) continue; float dx = v.X - p.X, dz = v.Z - p.Z, d = M0.Hyp(dx, dz); if (d < m.R0 || d > MathF.Min(900, m.R1) || MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - p.H)) > .3f || M0.Hyp(v.X - A.Mx, v.Z - A.Mz) > (A.Job.T == Ord.Bomb ? A.Job.R : 190) || Ms.On(b.U.Fac, e.Id, -1) > 0) continue; float s = d - (e.Id == A.Job.Target ? 600 : 0) - (B.Ph.VehAa(v.Key) != null ? 300 : 0); if (s >= bs || !B.L.LosY(p.X, p.Z, p.Y, v.X, v.Z, v.Y + 1.6f)) continue; bs = s; t = e;
        }
        if (t == null) return false; var r = B.Rng(b.U.O + p.I, Use.Missile, i); p.Ms[i]--; p.MsT = B.T + 4.5f; var from = p.World(new((p.Ms[i] & 1) == 0 ? b.T.D.Span * .24f : -b.T.D.Span * .24f, -.8f, 1)); var to = t.Veh.Pos + new Vector3(0, t.Veh.Hh, 0); Ms.Shoot(b.U, p.I, m, a, from, Vector3.Normalize(to - from), p.V, t.Id, -1); p.ShotT = b.U.ShotT = B.T; return true;
    }
}
