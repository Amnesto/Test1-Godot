using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 火和弹药库。火按舱烧：烧起来靠木头、油漆、油，灭下去靠人手和水；烧透了往上层、隔壁窜，烤到弹药库就殉爆
public sealed partial class SeaDamage
{
    const float Grow = .00078f, Quell = .00093f;                                                 // 每秒：火势自己涨多少（火越大越快，见 Up）、满员救火压下去多少。木船上一处火，满员时 .19 以下会灭、以上压不住；没人救的，十来分钟就烧满一个舱
    static float Up(float fire) => Grow * (.43f + 4 * fire);
    static float Smother(in CompDef c, float wet) => 1 - Math.Clamp(wet * 1.4f, 0, 1);
    static float Drown(in CompDef q, float wet) { if (q.Y1 <= 1.5f || q.Y0 >= 0) return wet; float low = -q.Y0 / (q.Y1 - q.Y0); return MathF.Max(0, wet - low) / (1 - low); } // 木船一个舱从舱底通到炮甲板，火在炮甲板上：底舱里有水浇不着它
    // 全船火势 0..1：各舱按大小合起来，加上露天甲板的
    static float Flames(SeaShip s) { var d = s.Dmg; float k = 1 - .5f * d.Top; var cs = s.Comps; for (int i = 0; i < cs.Length; i++) if (cs[i].Fire > .002f) k *= 1 - cs[i].Fire * MathF.Sqrt(Math.Clamp(2 * s.H.Comps[i].Vol / d.Spare, .1f, 1)); return Math.Clamp(1 - k, 0, 1); }

    void Blaze(SeaShip s, float dt, SeaOut o)
    {
        var H = s.H; var d = s.Dmg; var cs = s.Comps; int n = cs.Length; float sum = d.Top; for (int i = 0; i < n; i++) sum += cs[i].Fire; bool hot = false; for (int i = 0; i < n; i++) if (d.Hot[i] > 0) hot = true; if (sum <= 0 && !hot) { s.W.Fire = 0; s.W.Smoke = MathF.Max(0, s.W.Smoke - .02f * dt); s.W.Hot = 0; return; }
        var r = B.Rng(s.Id, Use.SeaBurn, 7); bool lost = !s.Alive; float hands = Math.Clamp(s.Hands / (float)Math.Max(1, s.Men.All), 0, 1), crew = hands * (s.S == SState.Struck ? .58f : 1) * (lost ? 0 : 1) * s.K.FireMen * (d.Wood ? 1 : .35f + .65f * d.Elec), wind = 1 + .02f * MathF.Min(20, B.Wind.Length()), hurt = 0;
        for (int i = 0; i < n; i++)
        {
            ref var c = ref cs[i]; if (c.Fire <= 0) continue; ref readonly var q = ref H.Comps[i]; float wet = Drown(q, Wet(s, i)), slow = Math.Clamp(MathF.Pow(400 / MathF.Max(20, q.Vol), .25f), .35f, 1.2f), fuel = MathF.Min(1, d.Fuel[i] * 3.3f), up = slow * Up(c.Fire) * d.Flam[i] * fuel * Smother(q, wet), down = slow * Quell * crew * MathF.Min(1, 1.6f * c.Fire / sum) + (1 - fuel) * .002f + wet * .02f; c.Fire = Math.Clamp(c.Fire + (up - down + (r.F() - .5f) * .0036f) * dt, 0, 1); d.Fuel[i] = MathF.Max(0, d.Fuel[i] - c.Fire * dt / d.BurnT);
            if (c.Fire < .006f) { c.Fire = 0; if (d.Lit[i]) { d.Lit[i] = false; o.Say(EvT.FireOut, s.World(Mid(q)), s.Id, i); } continue; } c.Hurt = MathF.Min(1, c.Hurt + c.Fire * c.Fire * 4e-4f * dt); hurt += 2e-5f * c.Fire * Inside(s, i) / MathF.Max(.05f, d.Share[i]) * MathF.Min(1, .3f + d.Share[i]) * (d.Wood ? 1 : 2); if (c.Fire < .3f) continue;
            // 往旁边窜：往上最容易；弹药库有自己的隔壁和湿毯子，难得多
            float jump = .004f * (c.Fire - .25f) * dt; for (int k = 0; k < 5; k++) { int t = k switch { 0 => q.Up, 1 => q.Fore, 2 => q.Aft, 3 => q.Side, _ => Below(H, i) }; float p = jump * (k == 0 ? 1.6f : k == 4 ? .25f : 1) * (q.Tight && !d.Wood ? .4f : 1) * (t >= 0 && H.Comps[t].K == CompK.Magazine ? .2f : 1); if (t < 0) { if (k == 0 && r.P(p * wind)) Ignite(s, -1, .05f, o); continue; } if (cs[t].Fire < .1f && r.P(p * MathF.Min(1, d.Flam[t]))) Ignite(s, t, .06f + .06f * r.F(), o); }
            if (c.Fire > .4f) for (int k = 0; k < s.MN; k++) { if (H.Mounts[k].Comp != i || s.Mounts[k].S >= MState.Out || !r.P(.0009f * c.Fire * dt)) continue; ref var h = ref o.Hurt(s.Id, HarmK.Mount, Weap.Fire, -1, 255, 0); h.Idx = (short)k; h.P = H.Mounts[k].P; }
            for (int k = 0; k < H.Parts.Length; k++) if (H.Parts[k].Comp == i && H.Parts[k].Fire) Scorch(s, k, c.Fire * 5e-4f * dt, o);
        }
        if (d.Top > 0)
        {
            float fuel = MathF.Min(1, d.TopFuel * 3), up = Up(d.Top) * (d.Wood ? 1 : .45f) * wind * fuel; d.Top = Math.Clamp(d.Top + (up - Quell * 1.25f * crew * MathF.Min(1, 1.6f * d.Top / sum) - (1 - fuel) * .002f + (r.F() - .5f) * .0036f) * dt, 0, 1); d.TopFuel = MathF.Max(0, d.TopFuel - d.Top * dt / (d.Wood ? 3600 : 1200)); if (d.Top < .006f) { d.Top = 0; if (d.LitTop) { d.LitTop = false; o.Say(EvT.FireOut, s.World(new Vector3(0, H.Fb, 0)), s.Id, -1); } }
            hurt += 1.2e-5f * d.Top * Outside(s); if (d.Top > .3f) { for (int i = 0; i < s.Masts.Length; i++) { ref var m = ref s.Masts[i]; if (m.Down == 2) continue; m.SailK = MathF.Max(0, m.SailK - .006f * d.Top * dt); m.K -= 5e-4f * d.Top * dt; if (m.K < .15f) Fell(s, i, 2, H.Masts[i].P, ref r, o, false); } for (int i = 0; i < n; i++) if (H.Comps[i].Up < 0 && cs[i].Fire < .1f && r.P(.0015f * d.Top * dt * MathF.Min(1, d.Flam[i]))) Ignite(s, i, .07f, o); for (int k = 0; k < H.Parts.Length; k++) if (H.Parts[k].Comp < 0 && H.Parts[k].Fire) Scorch(s, k, d.Top * 5e-4f * dt, o); }
        }
        d.Burnt += hurt * dt; if (d.Burnt > 1) { float k = MathF.Floor(d.Burnt); d.Burnt -= k; ref var h = ref o.Hurt(s.Id, HarmK.Men, Weap.Fire, -1, 255, k); }

        // 弹药库：自己着了火很快，隔壁、头顶烧透了慢慢烤热。怕了就放水淹
        float worst = 0; bool any = false; for (int i = 0; i < n; i++)
        {
            ref readonly var q = ref H.Comps[i]; if (q.K != CompK.Magazine || d.Hot[i] < 0) continue; float by = 0; if (q.Up >= 0) by = cs[q.Up].Fire; else by = d.Top; if (q.Fore >= 0) by = MathF.Max(by, cs[q.Fore].Fire); if (q.Aft >= 0) by = MathF.Max(by, cs[q.Aft].Fire); if (q.Side >= 0) by = MathF.Max(by, cs[q.Side].Fire); float wet = Damp(s, i), heat = (MathF.Max(0, cs[i].Fire - .3f) / 2000 + MathF.Max(0, by - .5f) / 4500) * (1 - wet) * (d.Wood ? 1 : .25f);
            d.Hot[i] = heat > 0 ? d.Hot[i] + heat * dt : MathF.Max(0, d.Hot[i] - dt / 1200 - wet * dt / 60); if (d.Valve[i] > 0 && d.Hot[i] <= 0 && s.F.Why != Fate.Scuttle) d.Valve[i] = 0; worst = MathF.Max(worst, d.Hot[i]); if (d.Hot[i] > .12f && s.Alive && hands > .15f && d.Valve[i] <= 0) { d.Told = true; d.Valve[i] = Cap(q) * (q.Y1 > 0 ? Damp0 : 1) / (d.Wood || d.Elec < .15f ? 1200 : 900) / 6; } if (wet > .7f) any = true;
            if (d.Hot[i] >= 1) { ref var h = ref o.Hurt(s.Id, HarmK.Magazine, Weap.Fire, -1, 255, 0, 1e6f); h.Comp = (short)i; h.P = Mid(q); d.Hot[i] = .9f; }
        }
        s.W.Hot = MathF.Min(1, worst); if (any) s.W.MagLost = true; float w = s.W.Fire = Flames(s); s.W.Smoke += (MathF.Min(1, w * 1.3f) - s.W.Smoke) * MathF.Min(1, dt / 15);
        if (s.W.Smoke > .06f && B.Tick - d.SmokeAt >= 60) { d.SmokeAt = B.Tick; float k = MathF.Sqrt(s.W.Smoke), z = 0, m = 0; for (int i = 0; i < n; i++) if (cs[i].Fire > m) { m = cs[i].Fire; z = (H.Comps[i].Z0 + H.Comps[i].Z1) * .5f; } o.Cloud.Add(new Cloud { P = s.World(new Vector3(0, H.Fb + 6 + 10 * k, z)), V = B.Wind * .8f + new Vector3(0, 2 * k, 0), R = 8 + 14 * k, H = 14 + 30 * k, Den = .75f * k, Life = 70 + 80 * k, K = 2, Fac = s.Own, Ship = s.Id }); }
        if (w >= .3f && B.Due(s.Id, 20)) Leap(s, w, 2, o);
        // 整条烧透：木船烧到水线就没了
        if (d.Wood && w > .8f) { if (d.BurnAt < 0) d.BurnAt = B.Tick; float left = 0; for (int i = 0; i < n; i++) left += d.Fuel[i] / n; if (left < .45f && B.Tick - d.BurnAt > 6000) Sink(s, Fate.Fire, o); } else if (w < .6f) d.BurnAt = -1;
    }
    // 火跳到旁边的船上，不分敌我：缠在一起、在下风、芦苇船最容易。别的船只读这一步开头的位置，烧没烧着由它自己结算
    void Leap(SeaShip s, float fire, float dt, SeaOut o)
    {
        Span<int> id = stackalloc int[96]; var c = s.A0.O; int n = B.Near(c.X, c.Z, s.H.Rad + B.RadMax + 45, id); if (n < 2) return; var r = B.Rng(s.Id, Use.SeaBurn, 11); float air = B.Wind.Length(); var g = B.Sys.Guns; for (int k = 0; k < n; k++)
        {
            var t = B.Ships[id[k]]; if (t == s || t.A0.O.Y < -3) continue; Vector3 p = c, q = c; for (int i = 0; i < 4; i++) { q = t.A0.O + t.A0.Rot(Touch(t.H, t.A0.Local(p), t.H.Fb)); p = c + s.A0.Rot(Touch(s.H, s.A0.Local(q), s.H.Fb)); } float gap = SeaM.Dist(p.X, p.Z, q.X, q.Z); if (gap > 45) continue;
            var d = t.A0.O - c; float l = MathF.Sqrt(d.X * d.X + d.Z * d.Z), lee = air > .1f && l > .1f ? (d.X * B.Wind.X + d.Z * B.Wind.Z) / (l * air) : 0; bool tied = false; for (int i = 0; i < g.LinkN && !tied; i++) { ref var z = ref g.Links[i]; tied = !z.Dead && (z.A == s.Id && z.B == t.Id || z.A == t.Id && z.B == s.Id); }
            if (!r.P(.0016f * dt * fire * (tied ? 4 : 1) * MathF.Exp(-gap / 14) * (1 + 1.2f * MathF.Max(0, lee)) * (t.T.Hull == Hull0.Reed ? 2 : 1) * (.6f + .05f * air / SeaC.Knot) * (t.Dmg.Wood ? 1 : .35f))) continue;
            ref var h = ref o.Hurt(t.Id, HarmK.Heat, Weap.Fire, s.Id, s.Own, 7.8e4f); h.P = Touch(t.H, t.A0.Local(p), t.H.Fb);
        }
    }
    void Scorch(SeaShip s, int i, float k, SeaOut o) { ref var u = ref s.Parts[i]; if (u.Down == 2) return; u.K = MathF.Max(0, u.K - k); byte now = u.K <= 0 ? (byte)2 : u.K < .45f ? (byte)1 : (byte)0; if (now > u.Down) Drop(s, i, now, o, false); }
}
