using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 直升机打仗：挑目标、站位、兜圈子、冲过去打火箭、放导弹、舱门机枪和机头炮塔
public sealed partial class Aircraft
{
    static float Side(VehRec v) => v.Ty.Plate(1, false);
    MslDef Atgm(AirBrain b, AirRec.Plane p, out int k) { for (k = 0; k < b.T.Fit.Miss.Length && k < 3; k++) if (p.Ms[k] > 0 && b.T.Fit.Miss[k].M.Pk == null) return b.T.Fit.Miss[k].M; return null; }
    bool Pals(byte fac, float x, float z, float r) { foreach (int i in B.Grid.Around(x, z, r)) if (!B.Foe(fac, B.Units[B.M.Un[i]].Fac) && M0.Hyp(B.M.X[i] - x, B.M.Z[i] - z) < r) return true; return false; }

    // 每秒一次：导弹打坦克，火箭机枪打人；点名要打的优先，旁边有自己人的先不打
    void HelTgt(AirBrain b)
    {
        var a = b.A; var u = b.U; AirRec.Plane p = null; foreach (var q in a.Planes) if (q.On) { p = q; break; } if (p == null) return; var m = Atgm(b, p, out _); var ma = m != null ? B.Ph.Missile(m.Key) : null; bool gn = p.Rk > 0 || p.NoseN > 0, dn = b.T.Doors.Length > 0; float bs = -90; int bi = -1; foreach (var (e, d0, l) in u.Near)
        {
            if (!e.Here || e.RideIn >= 0 || !l && e.Id != a.Job.Target) continue; float d = M0.Hyp(e.X - p.X, e.Z - p.Z), s = -.1f * d; if (e.Cls == Cls.Air) { if (!e.Air.Ty.D.Hel || e.Air.Up == 0 || !gn || d > 700) continue; s += 40; }
            else if (e.Veh is { } v) { if (v.Dead) continue; if (m != null && d > m.R0 * .6f && d < m.R1 * 1.3f) { float pc = Math.Clamp((Vs.Pen(ma, d) / (1.03f * v.Ty.Plate(Vehicles.Face(v, p.X, p.Z), true)) - .82f) / .42f, 0, 1); s += 170 * pc + (B.Ph.VehAa(v.Key) != null ? 90 : 0) + (b.T.D.Cap == 0 ? 30 : 0); } else if ((gn || dn) && d <= 700 && Side(v) <= 40) s += 70 - Side(v) + (B.Ph.VehAa(v.Key) != null ? 60 : 0); else s -= 80; }
            else { if (d > 750 && e.Id != a.Job.Target) continue; s += (e.K.Aam || e.K.Aag ? 110 : e.Guns != null ? 55 : 25) + (e.K.Cn > 0 ? MathF.Min(1, e.K.Cn / 25f) * 40 : 0) - (e.Cover > .5f ? 25 : 0) - (e.State == UState.Rout ? 70 : 0) - (gn || dn ? 0 : 80); }
            if (e.Id == a.Tgt) s += 20; if (e.Id == a.Job.Target && a.Job.T == Ord.Attack) s += 400; if (Pals(u.Fac, e.X, e.Z, 26)) s -= 140; if (s > bs) { bs = s; bi = e.Id; }
        }
        a.Tgt = bi; u.Tgt = bi >= 0 ? B.Units[bi] : null; if (bi >= 0) { u.TgtD = M0.Hyp(u.Tgt.X - u.X, u.Tgt.Z - u.Z); if (a.H == HelSt.Atk && a.CapT < 0 && bi == a.Job.Target) { a.Mx = u.Tgt.X; a.Mz = u.Tgt.Z; } }
    }

    // ---------- 站位 ----------
    void Assault(AirBrain b, AirRec.Plane p, int k, int n)
    {
        var a = b.A; var T = b.T; float t = B.T, tx = a.Mx, tz = a.Mz; Unit e = a.Tgt >= 0 ? B.Units[a.Tgt] : null; if (e is { Here: true }) { tx = e.X; tz = e.Z; } bool gn = p.Rk > 0 || p.NoseN > 0; var m = Atgm(b, p, out _); float dx = tx - p.X, dz = tz - p.Z, d = M0.Hyp(dx, dz), br = MathF.Atan2(dx, dz), er = M0.Wrap(br - p.H), of = (k - (n - 1) / 2f) * T.Rr * 3.4f; if (!Gunship(b))
        {
            // 只有舱门机枪的：绕着目标兜圈子，舱门一直对着它
            float side = T.Doors[0].A > 0 ? 1 : -1, g = MathF.Atan2(-dx, -dz) - .55f * side; HelTo(b, p, tx + MathF.Sin(g) * 125, tz + MathF.Cos(g) * 125, 40, float.NaN, d < 220 ? .55f * T.D.V : T.D.V); return;
        }
        if (T.Run && (gn || m == null))
        {
            // 冲过去打：对正、边飞边打、拉开、绕回来
            if (p.Leg == 0) { HelTo(b, p, tx + MathF.Cos(br) * of, tz - MathF.Sin(br) * of, 46, float.NaN, T.D.V); if (d < 270 && MathF.Abs(er) > .5f || d < 170) Break(p, b, br, k, t); else if (d < 620 && MathF.Abs(er) < .2f) { p.Leg = 1; p.StepT = t; } }
            else if (p.Leg == 1) { HelTo(b, p, p.X + MathF.Sin(br) * 300, p.Z + MathF.Cos(br) * 300, 24 + .055f * Lim(d - 150, 0, 450), br, T.D.V * .9f); if (d < 150 || MathF.Abs(er) > .8f) Break(p, b, br, k, t); }
            else { float bd = M0.Hyp(p.BrkX - p.X, p.BrkZ - p.Z); HelTo(b, p, p.BrkX, p.BrkZ, 38, float.NaN, T.D.V); if (d > 470 || bd < 40 || t - p.StepT > 17) p.Leg = 0; } return;
        }
        // 悬停着打：导弹站在射程中段，机枪站在三四百米外；挨了打就横着挪；看不见就升高
        bool veh = e?.Veh != null; float R = m != null && veh ? Lim(.62f * m.R1, 1.25f * m.R0, 930) : gn ? p.NoseN > 0 && b.T.Nose is { R: > 520 } ? 520 : 340 : m != null ? Lim(.6f * m.R1, 1.2f * m.R0, 900) : 340; if (float.IsNaN(a.Sx) || M0.Hyp(a.Sx - tx, a.Sz - tz) is var sd && (sd > R + 90 || sd < R - 160)) { a.Sx = Lim(tx - MathF.Sin(br) * R, 35 - B.Half, B.Half - 35); a.Sz = Lim(tz - MathF.Cos(br) * R, 35 - B.Half, B.Half - 35); }
        if (t - a.HitT < 1.2f && t - a.JinkT > 7) { a.JinkT = t; float s = B.Rng(b.U.Id, Use.Fly, 11).P(.5f) ? 62 : -62; a.Sx = Lim(a.Sx + MathF.Cos(br) * s, 35 - B.Half, B.Half - 35); a.Sz = Lim(a.Sz - MathF.Sin(br) * s, 35 - B.Half, B.Half - 35); } if (k == 0 && (B.Tick + b.U.Id) % 10 == 0 && d < R + 160) { float gy = G(tx, tz) + 1.4f; bool see = B.L.LosY(p.X, p.Z, p.Y, tx, tz, gy); a.Pop = Lim(a.Pop + (see ? -.8f : 4.5f), 12, 68); }
        HelTo(b, p, a.Sx + MathF.Cos(br) * of, a.Sz - MathF.Sin(br) * of, d < R + 200 ? a.Pop : T.Cruise, d < R + 220 ? br : float.NaN, T.D.V);
    }
    void Break(AirRec.Plane p, AirBrain b, float br, int k, float t) { p.Leg = 2; p.StepT = t; p.BrkS = ((int)(t * 3) + k) % 2 == 0 ? 1 : -1; float a = br + C.PI - p.BrkS * (1.15f + .35f * (k % 2)); p.BrkX = Lim(p.X + MathF.Sin(a) * 560, 25 - B.Half, B.Half - 25); p.BrkZ = Lim(p.Z + MathF.Cos(a) * 560, 25 - B.Half, B.Half - 25); }

    // ---------- 导弹、火箭 ----------
    void HelShoot(AirBrain b, AirRec.Plane p)
    {
        var a = b.A; var T = b.T; float t = B.T; bool rid = b.U.Riders is { Count: > 0 }; if (p.Bad) return; float sp = p.V; if ((B.Tick + p.I) % 8 < 4) for (int i = 0; i < T.Fit.Miss.Length && i < 3; i++) if (T.Fit.Miss[i].M.Pk != null && p.Ms[i] > 0 && t > p.MsT && Aam(b, p, i)) return; if (a.Tgt < 0 && a.CapT < 0) return; Unit e = a.Tgt >= 0 ? B.Units[a.Tgt] : null; if (e != null && (!e.Here || e.RideIn >= 0)) return;
        float tx = e?.X ?? a.Mx, tz = e?.Z ?? a.Mz, dx = tx - p.X, dz = tz - p.Z, d = M0.Hyp(dx, dz), er = M0.Wrap(MathF.Atan2(dx, dz) - p.H); var m = Atgm(b, p, out int k); if (m != null && t > p.MsT && e?.Veh is { Dead: false } v && MathF.Abs(er) < .3f && sp < (T.Run ? T.D.V : 9) && d > m.R0 && d < m.R1)
        {
            var ma = T.Fit.Miss[k].A; int air = 0; if (m.G != "las") foreach (var q in Ms.Live) if (q.Un == b.U.Id && q.Plane == p.I && !q.Wild) air++; if (air == 0 && Vs.Pen(ma, d) > .9f * v.Ty.Plate(Vehicles.Face(v, p.X, p.Z), true) && B.L.LosY(p.X, p.Z, p.Y + 1.5f, v.X, v.Z, v.Y + 1.6f)) { p.Ms[k]--; p.MsT = t + (m.G == "las" ? 6 : m.G == "mclos" ? 13 : 8.5f); var from = p.World(new((p.Ms[k] & 1) == 0 ? 1.6f : -1.6f, .9f, .8f)); var to = v.Pos + new Vector3(0, v.Hh, 0); float h = MathF.Atan2(to.X - from.X, to.Z - from.Z), el = MathF.Atan2(to.Y - from.Y, d) + .04f; Ms.Shoot(b.U, p.I, m, ma, from, new(MathF.Sin(h) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(h) * MathF.Cos(el)), sp, e.Id, -1); p.ShotT = b.U.ShotT = t; return; }
        }
        if (p.Rk <= 0 || t < p.RkT || d < 95 || d > 470 || MathF.Abs(er) > .13f || e?.Cls == Cls.Air || e?.Veh is { } w && Side(w) > 45 || a.H != HelSt.Atk && d > 380) return; if (Pals(b.U.Fac, tx, tz, 30)) return; float gy = G(tx, tz); if (!B.L.LosY(p.X, p.Z, p.Y, tx, tz, gy + 1.4f)) return; var r = B.Rng(b.U.O + p.I, Use.Aim, 21); Rocket(b, p, T, new(tx + r.Tri() * 9, gy + .3f, tz + r.Tri() * 9)); if (++p.RkN % 8 == 0) p.RkT = t + 3.2f;
    }

    // ---------- 机枪 ----------
    // 打一个编队里的谁：随便挑一个还站着的；车打车身
    bool Body(Unit e, ref Rand r, out Vector3 to, out Vector3 vt) { vt = default; to = default; if (e.Veh is { } v) { to = v.Pos + new Vector3(0, v.Hh, 0); vt = new(v.X - v.Px, 0, v.Z - v.Pz); vt /= C.DT; return !v.Dead; } if (e.Air is { } a) { foreach (var q in a.Planes) if (q.On) { to = q.Pos + new Vector3(0, a.Ty.Mid, 0); vt = q.Vel; return true; } return false; } var M = B.M; int s = r.I(e.N0); for (int k = 0; k < e.N0; k++) { int i = e.O + (s + k) % e.N0; if (!M.Here(i)) continue; to = new(M.X[i], M.Y[i] + .8f, M.Z[i]); vt = new(M.Vx[i], 0, M.Vz[i]); return true; } return false; }
    int GunTgt(AirBrain b, AirRec.Plane p, Vector3 pv, float yaw, float arc, float range, int now, bool nose)
    {
        float bs = 1e9f; int bi = -1; foreach (var (e, d0, l) in b.U.Near) { if (!l || !e.Here || e.RideIn >= 0 || e.Veh is { Dead: true }) continue; bool air = e.Cls == Cls.Air; if (air && (!nose || !e.Air.Ty.D.Hel || e.Air.Up == 0)) continue; float dx = e.X - pv.X, dz = e.Z - pv.Z, d = M0.Hyp(dx, dz); if (d > range || MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - p.H - yaw)) > arc) continue; if (e.Veh is { } v && v.Exposed < .15f && Side(v) > (nose && b.T.Nose.Cannon ? 45 : 11)) continue; float s = d - (e.Id == b.A.Job.Target ? 300 : 0) - (e.K.Aam || e.K.Aag || e.K.Mg ? 60 : 0) + (e.State == UState.Rout ? 150 : 0) - (e.Id == now ? 40 : 0) - (air ? 200 : 0); if (s >= bs || Pals(b.U.Fac, e.X, e.Z, 14) || !B.L.LosY(pv.X, pv.Z, pv.Y, e.X, e.Z, (air ? e.Air.Planes[0].Y : G(e.X, e.Z)) + 1.2f)) continue; bs = s; bi = e.Id; } return bi;
    }
    void HelGuns(AirBrain b, AirRec.Plane p)
    {
        var T = b.T; float t = B.T; const float dt = C.DT; if (T.Fit.Door is { } dw) for (int k = 0; k < T.Doors.Length && k < 2; k++)
            {
                // 舱门射手：左门、右门各一个，人没了枪就哑了
                var g = T.Doors[k]; int seat = -1, n = 0; for (int i = 0; i < T.S.Length; i++) if (T.S[i].R == 'G' && n++ == k) seat = i; if (seat >= 0 && p.Cr[seat] == 0) continue; var pv = p.World(new(g.X, g.Y, g.Z)); if ((B.Tick + b.U.Id + k * 5) % 10 == 0) p.DrG[k] = GunTgt(b, p, pv, g.A, 1.12f, 470, p.DrG[k], false); int ti = p.DrG[k]; p.DrT[k] -= dt; if (ti < 0) { p.DrN[k] = 0; continue; } var e = B.Units[ti]; float want = Lim(M0.Wrap(MathF.Atan2(e.X - pv.X, e.Z - pv.Z) - p.H - g.A), -1.12f, 1.12f); p.DrA[k] += Lim(want - p.DrA[k], -1.9f * dt, 1.9f * dt); if (p.DrN[k] <= 0) { if (p.DrT[k] > 0 || MathF.Abs(want - p.DrA[k]) > .07f) continue; p.DrN[k] = dw.Per; var q = B.Rng(b.U.O + p.I, Use.Fire, 90 + k); p.DrT[k] = dw.Cycle * (.8f + .5f * q.F()) * (seat >= 0 && p.Cr[seat] == 1 ? 1.5f : 1); }
                var r = B.Rng(b.U.O + p.I, Use.Fire, 92 + k); if (!Body(e, ref r, out var to, out var vt)) { p.DrN[k] = 0; continue; } p.DrN[k]--; Burst(b, p, dw.Ammo, pv, to, vt, .012f + (p.V > 15 ? .006f : 0), ref r);
            }
        if (T.Nose is { } ng && p.NoseN > 0)
        {
            var pv = p.World(new(0, ng.Y, ng.Z)); if ((B.Tick + b.U.Id + 7) % 10 == 0) p.NoseTg = GunTgt(b, p, pv, ng.A, ng.H, ng.R, p.NoseTg, true); p.NoseT -= dt; int ti = p.NoseTg; if (ti < 0) { p.NosePl = 0; return; } var e = B.Units[ti]; float want = Lim(M0.Wrap(MathF.Atan2(e.X - pv.X, e.Z - pv.Z) - p.H - ng.A), -ng.H, ng.H); p.NoseH += Lim(want - p.NoseH, -1.7f * dt, 1.7f * dt); if (p.NosePl <= 0) { if (p.NoseT > 0 || MathF.Abs(want - p.NoseH) > .06f) return; p.NosePl = ng.Per; p.NoseN--; var q = B.Rng(b.U.O + p.I, Use.Fire, 95); p.NoseT = MathF.Max(ng.C, .3f) * (.85f + .4f * q.F()); }
            var r = B.Rng(b.U.O + p.I, Use.Fire, 96); if (!Body(e, ref r, out var to, out var vt)) { p.NosePl = 0; return; } p.Acc[7] += MathF.Max(1, ng.Per / (.7f * MathF.Max(ng.C, .3f)) * dt); while (p.Acc[7] >= 1 && p.NosePl > 0) { p.Acc[7]--; p.NosePl--; var am = T.Fit.Nose.Ammo; Burst(b, p, am, pv, to, vt, .0055f + (p.V > 15 ? .003f : 0), ref r); }
        }
    }
    void Burst(AirBrain b, AirRec.Plane p, AmmoDef a, Vector3 pv, Vector3 to, Vector3 vt, float sig, ref Rand r) { Bullet(b, p, a, pv, to, vt, sig, ref r); p.ShotT = b.U.ShotT = B.T; B.Say(new Ev { T = EvT.Shot, P = pv, V = Vector3.Normalize(to - pv), A = b.U.Id, B = b.U.O + p.I, C = a.Id, F = a.DRef * 1000, Fac = b.U.Fac }); }
}