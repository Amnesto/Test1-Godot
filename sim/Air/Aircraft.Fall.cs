using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 吊在伞下、弹射出来的机组。St：−1 还没跳 0 自由下落 1 伞开了 2 落地（能跑的交给 Vehicles.Bail） 3 摔死
public sealed class Chute { public float X, Y, Z, Px, Py, Pz, Open, T, H; public Vector3 V; public int Un, Plane, Seat, St = -1; public byte Fac; public bool Ej, Hurt; }

// 打坏了怎么掉、掉在哪、谁能跳伞、迫降以后能不能活着爬出来
public sealed partial class Aircraft
{
    public readonly List<Chute> Chutes = [];                                                   // 画面要画：St 0、1 在空中

    void Kill(AirBrain b, AirRec.Plane p, byte w)
    {
        if (p.Dead) return; var u = b.U; var T = b.T; var r = B.Rng(u.O + p.I, Use.Fall, 9); bool heli = T.D.Hel, boom = w == 6; if (heli) p.Vel = new(p.Vx, p.Vy, p.Vz); p.Why = w; p.Dead = true; p.DeadT = B.T; p.FallT = 0; p.Hp = 0; p.Boomed = false; if (w is 5 or 6 || w is 1 or 3 && r.P(.45f)) p.Burning = true; if (p.Burning && p.FireEnd < B.T + 8) p.FireEnd = B.T + 20 + 30 * r.F();
        if (heli && p.Gear) { p.Vel = default; p.Down = true; Crash(b, p, true, w is 5 or 6 || r.P(.5f)); }
        float s = r.P(.5f) ? 1 : -1, q = r.F(), k; switch (w)
        {
            case 1: k = p.Wl >= p.Wr ? 1 : -1; p.Cut |= k > 0 ? 1u : 2u; p.W = new(0, -.25f - .3f * q, k * (2.6f + 2.2f * r.F())); break;
            case 2: p.Cut |= 4; p.W = new(s * .3f, -1.5f - 1.4f * q, s * .6f * r.F()); break;
            case 3: p.Cut |= heli ? 4u : 1u << r.I(3); p.W = new(s * (.6f + q), -1 - 1.5f * r.F(), s * (1 + 2 * r.F())); break;
            case 6: for (int i = 0; i < 3; i++) if ((!heli || i == 2) && r.P(.75f)) p.Cut |= 1u << i; p.W = new(s * (.6f + q), -1 - 1.5f * r.F(), -s * (1 + 2 * r.F())); B.Phys.Explode(new Boom { P = p.Pos, V = Vector3.UnitY, Burst = (short)B.Ph.BurstBy["heat_m"].Id, Man = -1, Un = -1, In = -1, Fac = 255 }); p.Boomed = true; break;
            case 8: p.Cut |= 8; p.W = new(s * .5f, -.3f - .5f * q, s * (.5f + .6f * r.F())); break;
            case 9: p.Cut |= r.P(.35f) ? 4u : 16u; p.W = new(-(3.2f + 2 * q), 0, 0); break;
            default: p.W = new(s, 0, s * (.5f + .5f * q)); break;
        }
        B.Hurt(u.O + p.I, Outcome.Dead, _bc == Cause.None ? Cause.Crash : _bc, _bm, _bu, _bf, _bx, _bz); u.Dm(Why.Cas, 6); B.Say(new Ev { T = EvT.AirDead, P = p.Pos, V = p.Vel, A = u.Id, B = p.I, C = w, S = WhyS[w], Fac = _bf }); foreach (var f in B.Fac) if (f.I == u.Fac || f.I == _bf) B.Say(new Ev { T = EvT.Msg, S = $"一架{T.D.Name}被击落：{WhyS[w]}", A = u.Id, Fac = f.I, P = p.Pos });
        // 谁跳得出去：弹射座椅、降落伞；一战的飞机和直升机没有。滑降、自旋的留在飞机上
        int pc = J.I(T.D.Raw, "pc", T.D.Jet ? 2 : heli ? 0 : T.D.W2 || T.D.Cw ? 1 : 0); if (pc == 0 || w is 7 or 10 || p.Down) return; float alt = p.Agl(B.L), dl = pc == 2 ? .35f + .7f * r.F() + (w == 4 ? .4f : 0) : .7f + 2.2f * r.F(); for (int j = 0; j < p.Cr.Length; j++)
        {
            if (p.Cr[j] == 0) continue; float ch = pc == 2 ? (alt > 25 ? .82f : .2f) * (boom ? .35f : 1) : alt < 55 ? 0 : MathF.Min(.72f, .30f + alt / 900) * (w is 1 or 3 ? .6f : boom ? .2f : 1); if (!r.P(ch)) continue; Chutes.Add(new Chute { Un = u.Id, Plane = p.I, Seat = j, Fac = u.Fac, Ej = pc == 2, Hurt = p.Cr[j] == 1, T = B.T + dl + .35f * j, Open = pc == 2 ? 1.1f : 1.2f + 1.1f * r.F() }); p.Cr[j] = 0;
        }
    }

    // ---------- 往下掉 ----------
    void Fall(AirBrain b, AirRec.Plane p)
    {
        if (p.Down) { if (p.Burning && B.T > p.FireEnd) { p.Burning = false; B.Say(new Ev { T = EvT.FireOut, P = p.Pos, A = -1, B = p.I, C = b.U.Id, Fac = b.U.Fac }); } return; }
        const float dt = C.DT; var T = b.T; bool heli = T.D.Hel; float f = p.FallT += dt, g = G(p.X, p.Z), h = p.Y - g, V = T.D.V, sp = M0.Hyp(p.Vel.X, p.Vel.Z); if (p.Why == 7)
        {
            // 发动机停了：压低机头保持速度，贴着地拉平，肚皮着地滑行
            if (p.Glide) { p.V = MathF.Max(0, p.V - (9 + 3 * (1 - p.V / 30)) * dt); p.P = M0.Mix(p.P, 0, .1f); p.R = M0.Mix(p.R, 0, .08f); var (s1, c1) = MathF.SinCos(p.H); p.Vel = new(s1 * p.V, 0, c1 * p.V); p.X += p.Vel.X * dt; p.Z += p.Vel.Z * dt; p.Y = G(p.X, p.Z) + .75f; int at = B.L.At(p.X, p.Z); if (B.L.InBox(p.X, p.Z, 1) >= 0 || at is 1 or 14 && p.V > 9 || B.L.Wet(p.X, p.Z) && p.V > 14) { Crash(b, p, false, false); return; } if (p.V <= .6f) { Crash(b, p, true, false); return; } p.Frame(); return; }
            float vt = V * (T.D.Jet ? .66f : .62f), sk = h < 14 ? 2.6f : .12f * p.V + 1.5f; p.V += Lim(vt - p.V, -4 * dt, 5 * dt); p.P += Lim((h < 14 ? .03f : -.17f) - p.P, -.35f * dt, .35f * dt); p.R = M0.Mix(p.R, h < 20 ? 0 : MathF.Sin(f * .7f) * .16f, .03f); p.H = M0.Wrap(p.H + p.R * .10f * dt); var (s, c) = MathF.SinCos(p.H); p.Vel = new(s * p.V, -sk, c * p.V); Slide(p); if (p.Y <= G(p.X, p.Z) + .75f) { p.Glide = true; p.Y = G(p.X, p.Z) + .75f; if (MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) > B.Half - 10) p.Gone = true; } else if (House(p)) Crash(b, p, false, false); p.Frame(); return;
        }
        if (p.Why == 10)
        {
            float vy = h < 9 ? -3.2f : -8.5f, k = 1 - (h < 9 ? .9f : .22f) * dt; p.Vel.Y += Lim(vy - p.Vel.Y, -7 * dt, 12 * dt); p.Vel.X *= k; p.Vel.Z *= k; p.P += Lim((h < 9 ? .16f : -.05f) - p.P, -.4f * dt, .4f * dt); p.R = M0.Mix(p.R, 0, .05f); p.Rotor = M0.Mix(p.Rotor, h < 9 ? .55f : .9f, .03f); p.RotA += p.Rotor * 30 * dt; Slide(p);
        }
        else if (p.Why == 9) { float w = Lim(p.W.X * (1 + .35f * f), -7, 7); p.H = M0.Wrap(p.H + w * MathF.Min(1, 1.2f * f) * dt); p.Vel.Y += Lim(-9.5f - p.Vel.Y, -6 * dt, 6 * dt); p.Vel.X *= 1 - .5f * dt; p.Vel.Z *= 1 - .5f * dt; p.P = .16f * MathF.Sin(f * 2.7f); p.R = .22f * MathF.Sin(f * 2.1f + 1); p.RotA += p.Rotor * 30 * dt; Slide(p); }
        else if (p.Why is 4 or 5)
        {
            // 没人把着：慢慢栽头、侧滚，越飞越快
            float s = p.W.X > 0 ? 1 : -1; if (heli) { p.Vel.Y -= 5.5f * dt; p.P += Lim(-.75f - p.P, -.35f * dt, .35f * dt); p.R += Lim(s * .8f - p.R, -.4f * dt, .4f * dt); var (sn, cs) = MathF.SinCos(p.H); p.Vel.X += sn * 6 * dt; p.Vel.Z += cs * 6 * dt; p.RotA += p.Rotor * 30 * dt; }
            else { float rt = .10f + .10f * f; p.P += Lim((p.Why == 5 ? -1f : -.8f) - p.P, -rt * dt, rt * dt); rt = .12f + .07f * f; p.R += Lim(s * 1.25f - p.R, -rt * dt, rt * dt); p.H = M0.Wrap(p.H + Lim(p.R, -1, 1) * T.D.Turn * .8f * dt); p.V = MathF.Min(1.35f * V, p.V + (5 - 9 * MathF.Sin(p.P)) * .6f * dt); var (sn, cs) = MathF.SinCos(p.H); float cp = MathF.Cos(p.P); p.Vel = new(sn * cp * p.V, MathF.Sin(p.P) * p.V, cs * cp * p.V); } Slide(p);
        }
        else
        {
            // 断了翅膀、断了尾巴：翻着跟头掉
            float vt = heli ? 48 : T.D.Big || T.D.Hv ? 95 : 80, v = p.Vel.Length(); p.Vel += new Vector3(0, -C.Grav, 0) * dt - p.Vel * (C.Grav * v / (vt * vt) * dt); float q = MathF.Min(1, 1.6f * f) * (T.D.Hv ? .35f : T.D.Big ? .5f : 1) * dt; p.H = M0.Wrap(p.H + p.W.X * q); p.P += p.W.Y * q; if (p.Why == 1) p.P = MathF.Max(p.P, -1.25f); p.R += p.W.Z * q; p.Rotor = MathF.Max(0, p.Rotor - .25f * dt); p.RotA += p.Rotor * 30 * dt; Slide(p);
        }
        if (p.Burning && !p.Lost2 && B.T > p.FireEnd) { p.Lost2 = true; var r = B.Rng(b.U.O + p.I, Use.Fall, 3); if (r.P(.4f)) p.Cut |= heli ? 4u : 1u << r.I(3); }
        p.V = p.Vel.Length(); p.Frame(); g = G(p.X, p.Z); if (p.Y <= g + (heli ? .05f : .6f) || House(p)) Crash(b, p, p.Why == 10 && p.Vel.Y > -6 && B.L.InBox(p.X, p.Z, 1) < 0 && B.L.At(p.X, p.Z) is not (1 or 4 or 7 or 14), false);
    }
    static void Slide(AirRec.Plane p) { p.X += p.Vel.X * C.DT; p.Y += p.Vel.Y * C.DT; p.Z += p.Vel.Z * C.DT; }
    bool House(AirRec.Plane p) { int i = B.L.InBox(p.X, p.Z, .5f); return i >= 0 && p.Y < B.L.Boxes[i].Y + B.L.Boxes[i].H + .5f; }

    // 落地：摔散、起火、砸着下面的人；肚皮着陆、自旋迫降成功的，机组爬出来往回跑
    void Crash(AirBrain b, AirRec.Plane p, bool ok, bool fire)
    {
        var u = b.U; var T = b.T; bool heli = T.D.Hel; p.Down = true; p.Glide = false; float v = p.Vel.Length(); var r = B.Rng(u.O + p.I, Use.Fall, 5); p.Vel = default; p.V = 0; p.Rotor = 0; if (MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) > B.Half - 10) { p.Gone = true; Cargo(b, p, 1); return; }
        float g = G(p.X, p.Z); p.Y = g + (heli ? .05f : ok ? .75f : .6f); p.P = Lim(p.P, -.2f, .12f); p.R = ok ? 0 : r.R(-.35f, .35f); By(p.ByMan, p.ByUnit, p.ByFac, p.Pos, Cause.Crash); if (!ok)
        {
            for (int i = 0; i < 3; i++) if ((!heli || i == 2) && r.P(heli ? .45f : .6f)) p.Cut |= 1u << i; if (heli) p.Cut |= 8; float bombs = p.Bm * (T.Fit.Bomb?.M ?? 0) + p.Bm2 * (T.Fit.Bomb2?.M ?? 0); string k = bombs > 60 ? "msl_xl" : v > 30 ? "msl_l" : "heat_xl"; B.Phys.Explode(new Boom { P = p.Pos + new Vector3(0, .8f, 0), V = Vector3.UnitY, Burst = (short)B.Ph.BurstBy[k].Id, Man = -1, Un = -1, In = -1, Fac = 255 }); p.Bm = p.Bm2 = 0; p.Show();
            float rr = T.D.Len * .3f; foreach (int i in B.Grid.Around(p.X, p.Z, rr)) { if (M0.Hyp(B.M.X[i] - p.X, B.M.Z[i] - p.Z) < rr && B.M.Alive[i] != 0 && r.P(.75f)) B.Hurt(i, Outcome.Dead, Cause.Crash, -1, -1, 255, p.X, p.Z); }
        }
        if (p.Burning || fire || !ok && r.P(.4f)) { if (!p.Burning) B.Say(new Ev { T = EvT.Fire, P = p.Pos, A = u.Id, B = p.I, F = 3, Fac = u.Fac }); p.Burning = true; p.FireEnd = B.T + 50 + 60 * r.F(); B.Phys.Heat(new HeatSrc { P = p.Pos, R = MathF.Min(8, T.D.Len * .35f), Kw = 45, Dur = 25, Un = -1, Fac = 255 }); }
        B.Say(new Ev { T = EvT.AirDead, P = p.Pos, V = new(0, v, 0), A = u.Id, B = p.I, C = ok ? 101 : 100, F = v, Fac = u.Fac }); p.WreckId = B.Cover.Wreck(p.X, p.Z, p.H, MathF.Min(16, .72f * T.D.Len), heli ? 2.4f : 2.6f, heli ? 2.4f : 1.5f); B.Nav.Touch(p.X, p.Z, T.D.Len); if (ok) Msg(u, $"{u.Name} 一架迫降下来了", p.Pos);
        float live = ok ? .93f : heli ? .28f : .04f; int n = 0; for (int j = 0; j < p.Cr.Length; j++) { if (p.Cr[j] == 0) continue; if (!r.P(live)) { p.Cr[j] = 0; continue; } float a = p.H + (n % 2 == 0 ? C.PI / 2 : -C.PI / 2); Vs.Eject(u, j, p.X + MathF.Sin(a) * 2.2f + MathF.Sin(p.H) * T.S[j].Z * .5f, p.Z + MathF.Cos(a) * 2.2f + MathF.Cos(p.H) * T.S[j].Z * .5f, a, p.Cr[j] == 1 || !ok && r.P(.5f), 1.2f + .9f * n + r.F()); n++; } Cargo(b, p, ok ? .08f : .72f);
    }
    void Cargo(AirBrain b, AirRec.Plane p, float dead) { if (b.U.Riders is { Count: > 0 } && b.A.Left == 0) Vs.Wreckage(b.U, dead, _bc, _bm, _bu, _bf); }

    // ---------- 跳伞的 ----------
    void Jumpers()
    {
        for (int q = 0; q < Chutes.Count; q++)
        {
            var c = Chutes[q]; if (c.St >= 2) continue; float t = B.T; c.Px = c.X; c.Py = c.Y; c.Pz = c.Z; if (c.St < 0)
            {
                var p = B.Units[c.Un].Air.Planes[c.Plane]; if (p.Down || p.Gone) { c.St = 3; continue; } if (t < c.T) continue; var r = B.Rng(q, Use.Fall, 17); c.St = 0; c.T = t; c.X = c.Px = p.X; c.Y = c.Py = p.Y + 1; c.Z = c.Pz = p.Z; c.H = p.H; c.V = p.Vel * .8f + (c.Ej ? new Vector3(0, 17 + 3 * r.F(), 0) : new Vector3(r.Tri() * 3, 2, r.Tri() * 3)); B.Say(new Ev { T = EvT.Eject, P = new(c.X, c.Y, c.Z), V = c.V, A = c.Un, B = c.Plane, C = c.Seat, Fac = c.Fac }); continue;
            }
            float f = t - c.T, open = M0.Clamp01((f - c.Open) / 1.1f), vt = M0.Mix(52, 5.6f, open), v = c.V.Length(); c.St = open > 0 ? 1 : 0; c.V += new Vector3(0, -C.Grav, 0) * C.DT; c.V *= MathF.Max(0, 1 - C.Grav * v / (vt * vt) * C.DT); if (open > 0) { c.V.Y = MathF.Max(c.V.Y, open >= 1 ? -6.5f : -52); c.V.X += (1.4f + B.Wind.X - c.V.X) * .5f * C.DT * open; c.V.Z += (.6f + B.Wind.Z - c.V.Z) * .5f * C.DT * open; }
            c.X += c.V.X * C.DT; c.Y += c.V.Y * C.DT; c.Z += c.V.Z * C.DT; float g = G(c.X, c.Z); if (c.Y > g) continue; c.Y = g; bool safe = open > .6f && MathF.Max(MathF.Abs(c.X), MathF.Abs(c.Z)) < B.Half - 15 && !B.L.Wet(c.X, c.Z); c.St = safe ? 2 : 3; if (safe && B.L.InBox(c.X, c.Z, .4f) < 0) Vs.Eject(B.Units[c.Un], c.Seat, c.X, c.Z, c.H, c.Hurt, 1.6f);
        }
    }
}