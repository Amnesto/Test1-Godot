using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

// 舰空导弹：发现以后要过几秒才能开火，一个照射通道同时管一枚，弹真的飞过去，近炸时再看打不打得掉。通道不记账，每步照池子里还在飞的数一遍，所以怎么结束都还得回来
public sealed partial class SeaSky
{
    sealed class SamS { public SeaMsl D; public short Def; public short[] M; public int Ch, Up, Full; public float Next; public bool Vert; }
    sealed class SamKit { public SamS[] S; public float ShipNext; }
    SamKit[] _sam;

    static short[] Racks(SeaShip s, short def) { var L = new List<short>(); for (int i = 0; i < s.MN; i++) if (s.H.Mounts[i].K is MountK.Rail or MountK.Vls or MountK.Sam && s.H.Mounts[i].Def == def) L.Add((short)i); return [.. L]; }
    void SamStart()
    {
        _sam = new SamKit[_n]; foreach (var s in B.Ships)
        {
            var L = new List<SamS>(); var done = new HashSet<short>(); for (int i = 0; i < s.MN; i++)
            {
                ref readonly var d = ref s.H.Mounts[i]; if (d.K is not (MountK.Rail or MountK.Vls or MountK.Sam) || d.Def < 0 || !B.Db.Msls[d.Def].Sam || !done.Add(d.Def)) continue; var q = B.Db.Msls[d.Def]; int ch = 0; foreach (var g in s.T.Sam) if (g.Key == q.Key) ch += Math.Max(1, g.Channels); var m = Racks(s, d.Def); L.Add(new SamS { D = q, Def = d.Def, M = m, Ch = Math.Max(1, ch), Full = Left(s, m), Vert = d.K == MountK.Vls });
            }
            if (L.Count > 0) _sam[s.Id] = new SamKit { S = [.. L] };
        }
    }
    void SamCount()
    {
        foreach (var k in _sam) if (k != null) foreach (var q in k.S) q.Up = 0; for (int i = 0; i < B.Msls.N; i++) { ref var c = ref B.Msls.A[i]; if (c.Dead || !c.Sam || c.Mount < 0 || c.Ship < 0 || _sam[c.Ship] == null) continue; foreach (var q in _sam[c.Ship].S) if (q.Def == c.Def) { q.Up++; break; } }
    }
    // 从看见到能开火要几秒：搜索雷达报给指挥雷达、截获、算诸元。人熟练、弹的反应快就短
    public static float React(SeaShip s, SeaMsl d) => (5 + MathF.Min(12, .4f * d.Gap)) / MathF.Max(.4f, s.K.N.MslOk * (.6f + .4f * s.K.Skill));

    void Sams(SeaShip s, SamKit k, int t, bool up, SeaOut o)
    {
        if (!B.Due(s.Id, 3) || s.Under || !RadarOk(s) || Crewed(s) < .1f) return; float now = B.T, eye = MathF.Max(6, s.Eye.RadarHigh * .75f); var me = s.P; bool hold = s.Plan.Fire == FireP.Hold, busy = false; int took = -1, tookN = 0;
        if (up) for (int g = 0; g < k.S.Length; g++)
            {
                var q = k.S[g]; if (Left(s, q.M) == 0) continue; var d = q.D; bool point = d.Range <= 12000; float rx = React(s, d) / MathF.Max(.25f, Crewed(s)), bs = 1e9f; int best = -1; for (int i = 0; i < _fn; i++)
                {
                    ref var f = ref _f[i]; if (f.Team == t || (f.Seen >> t & 1) == 0 || f.Msl && f.V.LengthSquared() < 400 || hold && f.Ship != s.Id) continue; float dx = f.P.X - me.X, dz = f.P.Z - me.Z, d2 = dx * dx + dz * dz; if (d2 > d.Range * d.Range * 3) continue; float flat = MathF.Sqrt(d2), y = MathF.Max(1, f.P.Y), dist = MathF.Sqrt(d2 + y * y); if (flat < 40000) busy = true;
                    if (y > d.CeilY || flat > 4120 * (MathF.Sqrt(eye) + MathF.Sqrt(y)) || dist < d.Min * (f.Msl ? .8f : .6f)) continue; float close = -(dx * f.V.X + dz * f.V.Z) / MathF.Max(1, flat); if (f.Msl) { if (d.PkLow <= .005f || close <= 0) continue; } else if (d.FloorY > 40 && y < .45f * d.FloorY) continue;
                    if (point && f.Msl && f.Ship != s.Id) { if (f.Ship < 0) continue; var w = B.Ships[f.Ship]; if (SeaM.Dist(me.X, me.Z, w.P.X, w.P.Z) > 2200) continue; }
                    float ti = dist / MathF.Max(100, d.V * .85f + close); var p = f.P + f.V * ti; float far = Vector3.Distance(p, new Vector3(me.X, 0, me.Z)); if (far > d.Range || far < d.Min * .4f) continue; ref var since = ref f.Msl ? ref B.Msls.A[f.Idx].Since : ref B.Planes.A[f.Idx].Since; if (since[t] == 0 || (B.Tick - since[t]) * SeaC.DT < rx) continue;
                    int cap = f.Msl ? point ? 2 : 1 : f.Threat < 2 && dist < 14000 ? 2 : 1; if (_on[i] + (took == i ? tookN : 0) >= cap) continue; float u = dist / MathF.Max(60, close) * f.Threat * (f.Ship == s.Id ? .6f : 1); if (u < bs) { bs = u; best = i; }
                }
                if (best < 0 || now < q.Next || q.Up >= q.Ch) continue; { ref var f = ref _f[best]; SamGo(s, q, ref f, -1, o); if (took == best) tookN++; else { took = best; tookN = 1; } }
            }
        // 天上没事、弹还多：能打水面的拿来打船
        if (busy || now < k.ShipNext || hold || s.Plan.Msl == MslP.Hold || !B.Due(s.Id, 21)) return; k.ShipNext = now + 4; foreach (var q in k.S)
        {
            if (q.D.Ammo < 0 || q.Up > 0 || now < q.Next || Left(s, q.M) < .45f * q.Full) continue; int tgt = s.Plan.Tgt; if ((uint)tgt >= _n || !B.Foe(s, B.Ships[tgt]) || !B.Ships[tgt].Fights || !B.Sys.Sense.Knows(s, tgt, out var c) || !B.Fresh(c, 5) || c.Sub) continue; float d = SeaM.Dist(me.X, me.Z, c.X, c.Z); if (d < q.D.Min || d > MathF.Min(.8f * q.D.Range, 18500) || d > SeaM.Horizon(eye, B.Ships[tgt].H.Top * .7f, true) || _wayN[t * _n + tgt] > 0) continue; if (B.Sys.Shots.Effect(B.Db.AmmoOf(q.D.Ammo), B.Ships[tgt], d, 1.2f) < .01f) continue;
            Fl f = default; f.P = new Vector3(c.X, 5, c.Z); SamGo(s, q, ref f, tgt, o); q.Next = now + (q.Next - now) * 1.6f; k.ShipNext = now + 1.4f * q.D.Gap; break;
        }
    }

    // 从还有弹的发射架里挑一座，打一枚
    void SamGo(SeaShip s, SamS q, ref Fl f, int ship, SeaOut o)
    {
        var r = B.Rng(s.Id, Use.SeaMsl, 100 + q.Def); int at = -1, most = 0, ok = 0; var ms = s.Mounts; foreach (short i in q.M) { ref var m = ref ms[i]; if (m.S != MState.Ok || m.Left <= 0) continue; ok++; if (m.Left > most) { most = m.Left; at = i; } } if (at < 0) return; var d = q.D; q.Up++; q.Next = B.T + d.Gap / ok * (.85f + .3f * r.F());
        ref var c = ref ms[at]; c.Left--; c.FiredAt = B.Tick; c.Load = 0; c.TgtPlane = ship < 0 ? f.Id : -1; ref readonly var h = ref s.H.Mounts[at]; var p = s.A.World(h.P + new Vector3(0, 1, 0)); var u = Norm(f.P - p); if (q.Vert) u = Norm(s.A.Y + u * .05f); else { u.Y = MathF.Max(.3f, u.Y + .15f); u = Norm(u); } var l = s.A.UnRot(u); c.Yaw = MathF.Atan2(l.X, l.Z); c.El = MathF.Asin(Cl(l.Y, -1, 1));
        o.Msl.Add(new Msl { Sam = true, P = p, V = u * 25 + s.Vel, Def = q.Def, Fac = s.Own, Ship = s.Id, Plane = -1, Mount = (short)at, Tgt = ship, TgtMsl = ship < 0 && f.Msl ? f.Id : -1, TgtPlane = ship < 0 && !f.Msl ? f.Id : -1, Aim = f.P, Fuel = d.Burn, Far = 1.35f * d.Range, Dir = MathF.Atan2(u.X, u.Z), Hp = 1, Dud = !r.P(d.Reli), Seen = 0 });
        ref var e = ref o.Go(EvT.MslGo, PoolK.Msl, p, s.Id, q.Def, 1); e.V = u * d.V; e.Fac = s.Own; s.Tally.MslGo++;
    }

    // 一枚防空弹（也包括飞机打的空空弹）走一步
    void SamFly(ref Msl q, SeaMsl d)
    {
        const float dt = SeaC.DT; q.T += dt; var p0 = q.P; float v = q.V.Length(); Vector3 tp = q.Aim, tv = default; bool has = false; int fi = -1; if (q.TgtMsl > 0) fi = FindF(q.TgtMsl, true); else if (q.TgtPlane > 0) fi = FindF(q.TgtPlane, false);
        // 目标在这一步开头的位置（_f 是步头抄的）；同一步里已经被别人打掉的不算
        if (fi >= 0) { ref var f = ref _f[fi]; has = f.Msl ? !B.Msls.A[f.Idx].Dead : !B.Planes.A[f.Idx].Dead && B.Planes.A[f.Idx].S != PlaneS.Fall; tp = f.P; tv = f.V; } else if (q.Tgt >= 0 && B.Ships[q.Tgt] is { Here: true } w) { has = true; tv = w.Vel; tp = w.A0.World(new Vector3(0, w.H.Fb * .7f, 0)); }
        // 半主动、指令制导：照着它的船或飞机没了、雷达坏了，弹就瞎了
        if (has && q.T > 1 && d.Guide is 1 or 3) has = q.Mount >= 0 ? q.Ship >= 0 && B.Ships[q.Ship] is { Fights: true } s && RadarOk(s) : B.Planes.Find(q.Plane) is >= 0 and var j && !B.Planes.A[j].Dead && B.Planes.A[j].S != PlaneS.Fall;
        if (!has) { if (q.Fooled && q.T - q.Fail > 1.2f || q.Mount >= 0 && !q.Fooled && fi < 0 && q.Tgt < 0) { SamEnd(ref q, d, true); return; } if (!q.Fooled) { q.Fooled = true; q.Fail = q.T; } } if (q.Dud && q.T > 1.5f) { q.V.Y -= 20 * dt; q.P += q.V * dt; if (q.P.Y < B.WaterY(q.P.X, q.P.Z)) q.Dead = true; return; }
        if (q.T > 90 || q.Gone0 > q.Far || q.T > q.Fuel && v < 220) { SamEnd(ref q, d, true); return; }
        float dist = Vector3.Distance(tp, q.P); v = q.T < q.Fuel ? MathF.Min(d.V, v + (q.Mount >= 0 ? d.V / 2.6f : 260) * dt) : v * (1 - (q.P.Y > 6000 ? .02f : .045f) * dt); q.Stage = (byte)(q.T < 3 ? 0 : dist < 3000 ? 2 : 1); q.Seek = d.Guide is 0 or 2;
        if (has && q.T > (q.Mount >= 0 ? .5f : .3f)) { float go = dist / MathF.Max(80, v + Vector3.Dot(tv, q.P - tp) / MathF.Max(1, dist)); var a = tp + tv * MathF.Min(go, 60) * .97f; if (dist > 8000) a.Y += MathF.Min(1600, .1f * dist); a.Y = MathF.Max(a.Y, dist > 600 ? 12 : 1.5f); q.Aim = a; q.V = Turn(q.V, a - q.P, q.T < 3 && q.Mount >= 0 ? 1.4f * dt : d.Turn * C.Grav / MathF.Max(150, v) * dt); }
        q.V = Norm(q.V) * v; q.P += q.V * dt; q.Gone0 += v * dt; q.Dir = MathF.Atan2(q.V.X, q.V.Z); if (q.P.Y < 1.5f && q.Tgt < 0) { q.P.Y = 1.5f; q.V.Y = MathF.Max(0, q.V.Y); }
        if (q.Tgt >= 0) { if (Strike(ref q, d, p0)) return; if (q.P.Y < B.WaterY(q.P.X, q.P.Z)) SamEnd(ref q, d, false); return; }
        if (!has || fi < 0) return; var r0 = p0 - tp; var r1 = q.P - (tp + tv * dt); var dr = r1 - r0; float k = Cl(-Vector3.Dot(r0, dr) / MathF.Max(1e-4f, dr.LengthSquared()), 0, 1), miss = (r0 + dr * k).Length(); if (miss > 45 || k >= 1 && miss > 6) return;                          // 还在接近，下一步再说
        ref var g = ref _f[fi]; q.P = p0 + (q.P - p0) * k; var r = B.Rng(q.Id, Use.SeaMsl, 7); float pk = KillP(q, d, g) * MathF.Exp(-miss * miss / 900); if (r.P(pk))
        {
            B.Say(EvT.MslHit, q.P, -1, q.Id, q.Def, d.W, g.Id, fac: q.Fac); if (q.Ship >= 0) B.Ships[q.Ship].Tally.MslHit++; if (g.Msl) MslOff(ref B.Msls.A[g.Idx], q.Ship, EvT.MslDead); else Harmed(ref B.Planes.A[g.Idx], 9, q.Ship, q.Plane); q.Dead = true; return;
        }
        if (!g.Msl && r.P(.12f)) Harmed(ref B.Planes.A[g.Idx], .4f * g.Hp, q.Ship, q.Plane); SamEnd(ref q, d, true);
    }
    void SamEnd(ref Msl q, SeaMsl d, bool bang) { q.Dead = true; if (bang) B.Say(EvT.Airburst, q.P, -1, f: d.W, fac: q.Fac); }
    // 近炸时打掉它的把握。目标飞得越快越难，贴着海面的低于弹的最低高度就更难
    public float KillP(in Msl q, SeaMsl d, in Fl f)
    {
        var n = q.Fac < B.Fac.Length ? B.Fac[q.Fac].Navy : null; float low = f.P.Y < d.FloorY ? MathF.Pow(MathF.Max(.05f, f.P.Y / d.FloorY), .9f) : 1, me = (n?.MslOk ?? 1) * (.6f + .4f * (q.Ship >= 0 && q.Mount >= 0 ? B.Ships[q.Ship].K.Skill : n?.Pilot ?? 1)), v = f.V.Length(); if (f.Msl) { var t = B.Db.Msls[f.Def]; return M0.Clamp01((f.P.Y > 25 ? .35f * d.PkLow + .55f * d.Pk : d.PkLow) * low * me * MathF.Pow(300 / MathF.Max(300, v), d.V > 800 ? .35f : .6f) / MathF.Sqrt(f.Hp)); }
        float ecm = f.Fac < B.Fac.Length ? MathF.Min(1.2f, B.Fac[f.Fac].Navy?.Ecm ?? 0) : 0; if (!B.Db.Planes[f.Def].Jet) ecm = 0; if (q.Mount < 0) { float a = n?.Pilot ?? 1, b = B.Fac[f.Fac].Navy?.Pilot ?? 1; return M0.Clamp01(d.Pk * MathF.Sqrt(a) / MathF.Max(.4f, MathF.Sqrt(b)) * (B.Db.Planes[f.Def].Roles == 1 ? 1 : 1.12f) * (f.P.Y < 60 ? .7f : 1) * (d.Guide == 1 ? 1 - .32f * ecm : 1)); } return M0.Clamp01(d.Pk * me * low * (1 - .32f * ecm) / MathF.Pow(f.Hp, .35f));
    }
    // 把方向 v 朝 want 转，最多转 max 弧度
    static Vector3 Turn(Vector3 v, Vector3 want, float max)
    {
        var a = Norm(v); var b = Norm(want); float c = Cl(Vector3.Dot(a, b), -1, 1), l = v.Length(); if (c > .99999f) return b * l; float an = MathF.Acos(c); if (an <= max) return b * l; var n = Vector3.Cross(a, b); if (n.LengthSquared() < 1e-8f) n = Vector3.Cross(a, MathF.Abs(a.Y) < .9f ? new Vector3(0, 1, 0) : new Vector3(1, 0, 0)); n = Norm(n); var side = Vector3.Cross(n, a); var (sn, cs) = MathF.SinCos(max); return (a * cs + side * sn) * l;
    }
}
