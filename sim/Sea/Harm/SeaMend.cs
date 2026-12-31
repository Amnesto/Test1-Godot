using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 抢修、堵漏、扶正、自沉，和各部分还剩几成。每秒一次
public sealed partial class SeaDamage
{
    void Mend(SeaShip s, float dt, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; var cs = s.Comps; int n = cs.Length; float hands = Math.Clamp(s.Hands / (float)Math.Max(1, s.Men.All), 0, 1), fix = hands * s.K.N.Repair * dt * (1 - .7f * s.W.Fire); bool alive = s.Alive && s.F.Why != Fate.Scuttle;
        if (alive && hands > .02f)
        {
            // 堵漏：炮弹眼用木塞、铅皮、床垫，从里面够得着才堵得上；几米宽的大口子只能支撑、拉堵漏毯，漏得少一些
            float work = MathF.Max(1, s.Hands * .015f) * s.K.N.Repair * dt / 260; for (int k = 0; k < d.L.Length && work > 0; k++) { ref var l = ref d.L[k]; if (l.A <= 0) continue; int c = k / SeaDmg.PerComp; ref readonly var q = ref H.Comps[c]; float level = q.Y0 + Wet(s, c) * (q.Y1 - q.Y0), one = l.A / MathF.Max(1, l.N); if (level > l.Y + 1.2f || cs[c].Fire > .5f) continue; float low = l.Y > s.F.Draft - H.Dr + .3f ? 1 : .5f; if (l.Big || one > .12f) { if (one > 4) continue; float g = work * .1f * low; l.A *= 1 - MathF.Min(.02f, g * .25f); work *= .7f; if (l.A < .03f) l = default; continue; } float m = MathF.Min(l.N, work * low * MathF.Min(1, .03f / one)); l.A -= one * m; l.N -= m; work -= m / low; if (l.N < .05f || l.A < 1e-4f) l = default; }
            // 炮门：歪了、浪往里灌了就关；关上那一舷打不了是炮手的事
            bool shut = false; if (d.PortY < 90) { var a = Of(s, d.Heel); float low = a.S >= 0 ? -1 : 1; for (int i = 0; i < n && !shut; i++) if (d.Port[i] > 0 && a.Deep(low * H.B * .48f, d.PortY, (H.Comps[i].Z0 + H.Comps[i].Z1) * .5f) > -.5f) shut = true; } d.Shut = Math.Clamp(d.Shut + (shut ? hands * dt / 45 : -dt / 60), 0, 1);
            // 往高的那一侧灌水扶正。没有侧舱的船没这个办法
            bool can = d.Elec > .15f && s.T.Hull is Hull0.Steel or Hull0.Iron; float list = s.F.List; if (!d.Counter && can && MathF.Abs(list) > .045f && !(s.Sub.Depth > 1)) d.Counter = true; else if (d.Counter && (!can || MathF.Abs(list) < .012f || s.F.Free < .15f * H.Fb)) { d.Counter = false; for (int i = 0; i < n; i++) if (d.Ballast(H, i)) d.Valve[i] = 0; } if (d.Counter) for (int i = 0; i < n; i++) { ref readonly var q = ref H.Comps[i]; if (!d.Ballast(H, i)) continue; float x = d.Mid[i] >= 0 ? MathF.Sign(list) * q.X1 * .5f : (q.X0 + q.X1) * .5f; d.Valve[i] = x * list > .15f * H.B * MathF.Abs(list) ? .03f : 0; }
            // 修机器、接电、理帆索
            d.Elec = MathF.Max(d.Elec, MathF.Min(.9f, d.Elec + 6e-4f * fix)); d.Gears = MathF.Max(d.Gears, MathF.Min(.7f, d.Gears + 1.5e-4f * fix)); if (d.Steer > .12f) d.Steer = MathF.Max(d.Steer, MathF.Min(.85f, d.Steer + 8e-4f * fix)); d.Head = MathF.Max(d.Head, MathF.Min(.85f, d.Head + 2.5e-3f * hands * dt)); if (s.W.RudderJam && d.Steer > .3f && B.Tick - d.JamAt > 600 && B.Rng(s.Id, Use.SeaHarm, 99).P(.004f * fix)) { s.W.RudderJam = false; d.Steer = MathF.Max(d.Steer, .5f); o.Say(EvT.RudderOut, s.World(H.Stern), s.Id, 2, f: d.Steer); }
            for (int i = 0; i < n; i++) if (H.Comps[i].K is CompK.Engine or CompK.Boiler && cs[i].Hurt is > .1f and < .8f && Wet(s, i) < .1f && cs[i].Fire <= 0) cs[i].Hurt = MathF.Max(.1f, cs[i].Hurt - 1.2e-4f * fix); for (int i = 0; i < s.Masts.Length; i++) { ref var m = ref s.Masts[i]; if (m.Down == 2) continue; m.SailK = MathF.Max(m.SailK, MathF.Min(m.Down == 1 ? .45f : .8f, m.SailK + 1.2e-4f * fix)); if (m.Down == 0) m.K = MathF.Max(m.K, MathF.Min(.75f, m.K + 3e-5f * fix)); } if (s.W.OarL < .8f && s.W.OarL > .05f) s.W.OarL += 2.5e-4f * fix; if (s.W.OarR < .8f && s.W.OarR > .05f) s.W.OarR += 2.5e-4f * fix;
        }
        else if (d.Counter) { d.Counter = false; for (int i = 0; i < n; i++) if (d.Ballast(H, i)) d.Valve[i] = 0; }
        if ((s.F.Flood > 0 || s.F.Free < 0) && s.S != SState.Sinking) for (int i = 0; i < s.MN; i++) { ref readonly var g = ref H.Mounts[i]; var st = s.Mounts[i].S; if (st > MState.Flooded || st == MState.Out) continue; bool was = st == MState.Flooded; bool wet = (uint)g.Comp < n && g.K is MountK.Port or MountK.Casemate or MountK.Turret or MountK.Tube && Wet(s, g.Comp) > (was ? .3f : .6f) || (uint)g.Mag < n && g.K is MountK.Turret or MountK.Casemate or MountK.Vls && Wet(s, g.Mag) > (was ? .5f : .8f); if (wet == was) continue; ref var h = ref o.Hurt(s.Id, HarmK.Mount, Weap.Self, -1, 255, wet ? 1 : -1); h.Idx = (short)i; h.P = g.P; } // 灌了水的炮位、断了供弹的炮塔
        if (alive && s.Air.Hurt > 0 && s.W.Fire < .3f && B.Due(s.Id, 100)) o.Hurt(s.Id, HarmK.Shock, Weap.Self, -1, 255, 0, 2.2e-3f * fix / MathF.Max(.1f, dt));                                          // 补飞行甲板：木板、钢板盖上去，一处半个多钟头
        Give(s, dt, o); Sum(s, o); if (d.Live && Quiet(s)) d.Live = false;
    }
    // 没有还手能力又跑不掉：会自沉的海军打开海底门、安好炸药，不把船交出去
    void Give(SeaShip s, float dt, SeaOut o)
    {
        var d = s.Dmg; if (s.S != SState.Ok || !s.K.Scuttles || s.F.Why == Fate.Scuttle) return; bool idle = B.Sys.Guns.Power(s) < .04f && (s.W.Engine < .12f || s.W.RudderJam && s.W.Rudder < .3f || s.F.Free < .3f * s.H.Fb) && B.Tick - s.HurtAt < 6000; if (!idle) { d.IdleAt = -1; return; } if (d.IdleAt < 0) { d.IdleAt = B.Tick; return; } if (B.Tick - d.IdleAt < 3000 || s.Hands < 5) return;
        s.F.Why = Fate.Scuttle; s.S = SState.Scuttled; d.ScuttleAt = B.Tick; B.Leave(s); o.Say(EvT.Scuttle, s.A.O, s.Id, s.Tally.By == Weap.None ? -1 : s.Tally.ByShip).Fac = s.Own; float all = .0016f * MathF.Pow(MathF.Max(1, s.Mass0), .667f); int n = 0; for (int i = 0; i < s.CN; i++) if (s.H.Comps[i].K is not (CompK.Void or CompK.Tank)) n++; for (int i = 0; i < s.CN; i++) if (s.H.Comps[i].K is not (CompK.Void or CompK.Tank)) d.Valve[i] = MathF.Max(d.Valve[i], all / n);
    }
    // 没有火、没有水、没有破口了：不用再每步管它
    static bool Quiet(SeaShip s) { var d = s.Dmg; if (d.RoofN > 0 || s.S == SState.Sinking || d.IdleAt >= 0 || s.W.Fire > 0 || d.Top > 0 || s.F.Flood > .01f || MathF.Abs(s.F.List) > .002f || MathF.Abs(s.F.Trim) > .002f || s.W.RudderJam || s.W.Smoke > 0 || s.Air.Hurt > 0 || d.Elec < .89f || d.Gears < .69f || d.Head < .84f || d.Steer is > .12f and < .84f) return false; foreach (ref readonly var l in d.L.AsSpan()) if (l.A > 0) return false; foreach (float v in d.Valve) if (v > 0) return false; foreach (ref readonly var m in s.Masts.AsSpan()) if (m.Down < 2 && m.SailK < .79f) return false; s.F.List = s.F.Trim = 0; s.F.Flood = 0; foreach (ref var c in s.Comps) c.Water = 0; d.ListV = d.TrimV = d.DraftV = 0; return true; }

    // 各部分还剩几成，写进 Works
    void Sum(SeaShip s, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; var cs = s.Comps; ref var w = ref s.W; float eng = 0, boil = 0, steer = 1; int ne = 0, nb = 0; for (int i = 0; i < cs.Length; i++) { ref readonly var c = ref cs[i]; var k = H.Comps[i].K; if (k is not (CompK.Engine or CompK.Boiler or CompK.Steering)) continue; float ok = (1 - c.Hurt) * (1 - Terminal.Ramp(Wet(s, i), .15f, .5f)) * (1 - Terminal.Ramp(c.Fire, .25f, .7f)); if (k == CompK.Engine) { eng += ok; ne++; } else if (k == CompK.Boiler) { boil += ok; nb++; } else steer = MathF.Min(steer, .25f + .75f * ok); }
        bool power = s.T.Prop >= Prop.Steam; float e = power ? (ne > 0 ? eng / ne : 1) * (nb > 0 ? MathF.Sqrt(boil / nb) : 1) * d.Gears * d.Flue : 1; w.Engine = power ? e * d.Screw * (s.S is SState.Scuttled ? 0 : 1) : 1; w.Power = power ? Math.Clamp(d.Elec * (.35f + .65f * MathF.Min(1, 2 * e)), 0, 1) : 1; w.Command = d.Head; w.Rudder = d.Steer * steer; float sail = 0, share = 0; for (int i = 0; i < s.Masts.Length; i++) { share += H.Masts[i].Share; sail += H.Masts[i].Share * s.Masts[i].SailK * (s.Masts[i].Down == 2 ? 0 : 1); } w.SailK = share > 0 ? sail / share : 1; float hands = Math.Clamp(s.Hands / (float)Math.Max(1, s.Men.All), 0, 1); w.Pump = power ? .15f * hands + .85f * w.Power * MathF.Min(1, .3f + hands) : hands;
        if (power) { if (w.Engine < .5f && d.EngSaid >= .5f || w.Engine < .04f && d.EngSaid >= .04f) { d.EngSaid = w.Engine; o.Say(EvT.EngineOut, s.World(H.Funnel), s.Id, 0, f: w.Engine); } else if (d.EngSaid < .5f && w.Engine > .6f) { d.EngSaid = w.Engine; o.Say(EvT.EngineOut, s.World(H.Funnel), s.Id, 2, f: w.Engine); } }
        if (w.RudderJam && d.RudSaid > -1) { d.RudSaid = -1; o.Say(EvT.RudderOut, s.World(H.Stern), s.Id, 1, f: w.Rudder); } else if (!w.RudderJam) { if (d.RudSaid < 0) d.RudSaid = w.Rudder; if (w.Rudder < .25f && d.RudSaid >= .25f) { d.RudSaid = w.Rudder; o.Say(EvT.RudderOut, s.World(H.Stern), s.Id, 0, f: w.Rudder); } else if (d.RudSaid < .25f && w.Rudder > .5f) { d.RudSaid = w.Rudder; o.Say(EvT.RudderOut, s.World(H.Stern), s.Id, 2, f: w.Rudder); } }
        if (d.Shell != null) { Girder(s, o); return; }
        if (s.F.Broken || s.S == SState.Sunk || s.T.Fixed) return;
        // 船端弯矩很小，船中弯矩大。逐截比较余量，避免端部的重伤遮掉已经失效的船中截面。
        float worst = 0;
        int at = -1;
        for (int i = 0; i < SeaDmg.Bins; i++)
        {
            if (d.Cut[i] <= 0) continue;
            float excess = d.Cut[i] - Hold(s, i);
            if (excess > worst) { worst = excess; at = i; }
        }
        if (at >= 0) Snap(s, (at + .5f) / SeaDmg.Bins * 2 - 1, s.F.Why == Fate.Magazine ? Fate.Magazine : Fate.Break, o);
    }
    // 这一段的骨架断到几成船就折：中段受弯最大，长而轻的船更脆；头尾断了只掉一截，不算折
    static float Hold(SeaShip s, int i) { float z = MathF.Abs((i + .5f) / SeaDmg.Bins - .5f) * 2, mid = 1 - z * z, sea = MathF.Min(.1f, .02f * s.B.Env.Waves.Hs * (s.H.L < 160 ? 1 : .5f)); float slim = s.H.L / s.H.Dep; return mid < .3f ? 9 : Math.Clamp(1.02f - .014f * slim, .55f, .9f) / MathF.Max(.45f, mid) - sea + (s.Dmg.Wood && s.H.L < 40 ? .1f : 0); }
}
