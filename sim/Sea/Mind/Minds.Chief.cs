using System;

namespace Era.Sim.Sea;

// 司令：每十秒想一次。看敌情、管各分队的队形、派驱逐舰出击、叫伤重的退下去、全军撤退。玩家没下过命令的船也归它管队形，但玩家的舰队从来不替他撤
public sealed partial class Minds
{
    public override void Chief(SeaFac f)
    {
        Scout(f); if (_play != null) { Script(f); Hurt(f); return; } Troops(f); if (f.Flag >= 0) Strike(f); Hurt(f); Retreat(f);
    }
    bool Mine(SeaFac f, SeaShip s) => s.Fights && s.Own == f.I;
    void Signal(SeaFac f, string s) { if (f.Flag >= 0) B.Say(EvT.Signal, B.Ships[f.Flag].A.O, f.Flag, s: s, fac: f.I); }

    // 敌人的主力在哪一带；旗舰没了换谁
    void Scout(SeaFac f)
    {
        ref var c = ref _c[f.I]; int team = f.Team; if (f.Flag < 0 || !Mine(f, B.Ships[f.Flag]) || B.Ships[f.Flag].M.Quit && !c.Quit) { int at = -1; float best = 0; foreach (int i in f.Ships) { var s = B.Ships[i]; if (Mine(f, s) && !s.M.Quit && s.Cost * s.Str > best) { best = s.Cost * s.Str; at = i; } } if (at >= 0 && at != f.Flag) { int was = f.Flag; f.Flag = at; if (was >= 0 && B.Tick > 0) Signal(f, $"{B.Ships[at].Name}接过指挥"); } }
        float hx = f.HomeX * .4f, hz = f.HomeZ * .4f; if (f.Flag >= 0) { hx = B.Ships[f.Flag].P.X; hz = B.Ships[f.Flag].P.Z; } float X = 0, Z = 0, W = 0, near = 1e9f, r = .3f * B.R; for (int j = 0; j < _n; j++) { var q = B.Ships[j]; if (!q.Fights || B.TeamOf(q) == team) continue; ref var k = ref B.Of(team, j); if (k.At < 0 || !B.Fresh(k, 300) || k.Sub) continue; float d = SeaM.Dist(hx, hz, k.X, k.Z), w = q.Cost / (1 + d * d / (r * r)); if (q.T.Carrier) w *= .3f; X += w * k.X; Z += w * k.Z; W += w; near = MathF.Min(near, d); }
        if (W > 0) { c.X = X / W; c.Z = Z / W; c.SeenAt = B.Tick; c.Dist = near; } else c.Dist = 1e9f;
    }

    // ---------- 队形 ----------
    void Troops(SeaFac f)
    {
        int team = f.Team; var row = _row[f.I]; ref var c = ref _c[f.I];
        for (int at = 0; at < row.Length;)
        {
            int g = B.Ships[row[at]].M.Div, end = at; while (end < row.Length && B.Ships[row[end]].M.Div == g) end++; ref var t = ref _t[f.I * G + g]; int lead = -1, prev = -1, n = 0; float slow = 1e9f, puff = 1, want = 0, brk = 0, stand = 0, fly = 0; t.D = 1e9f;
            for (int i = at; i < end; i++)
            {
                var s = B.Ships[row[i]]; ref var m = ref s.M; if (!Mine(f, s) || s.Plan.ByPlayer || m.Quit || m.Loose || m.Job != Job.Line || s.T.Fixed) { if (m.Mode != 0) { m.Mode = 0; m.Lead = -1; s.Plan.Range = 0; } continue; }
                float k = Going(s); if (k < .35f) { m.Mode = 0; m.Lead = -1; continue; } n++; if (lead < 0) lead = s.Id; slow = MathF.Min(slow, m.Quick * k); puff = MathF.Min(puff, s.Way.Puff); want = MathF.Max(want, m.Near); var N = s.K.N; brk = MathF.Max(brk, N.Break > 0 ? N.Break : MathF.Max(110, 1.7f * m.Near)); stand = MathF.Max(stand, N.Stand); fly = MathF.Max(fly, N.Line); prev = s.Id;
                for (int j = 0; j < _n; j++) { var q = B.Ships[j]; if (!q.Fights || B.TeamOf(q) == team) continue; ref var h = ref B.Of(team, j); if (h.At < 0 || h.Sub || !B.Fresh(h, 60)) continue; float d = SeaM.Dist(s.P.X, s.P.Z, h.X, h.Z); if (d < t.D) t.D = d; }
            }
            if (n == 0) { t.Lead = -1; at = end; continue; } var L = B.Ships[lead]; bool line = f.Form is SeaForm.Line or SeaForm.Two or SeaForm.Auto, oar = L.T.Prop is Prop.Oar or Prop.OarSail; if (fly <= 0) fly = 1.15f * want; if (!line) fly = L.K.Radio ? want : L.M.Trade == Trade.Steam && want > 600 ? .8f * want : L.M.Trade == Trade.Steam ? .6f * fly : MathF.Min(fly, 60); if (f.Form == SeaForm.Two && !L.K.Radio) fly = MathF.Min(fly, 60); if (!line && L.K.Radio) stand *= .5f; if (oar) brk = MathF.Max(brk, 220);
            if (t.D < 1.5f * MathF.Max(fly, brk) && t.TouchAt < 0) t.TouchAt = B.Tick; else if (t.D > 3 * MathF.Max(fly, brk)) t.TouchAt = -1;
            if (!t.Melee && (t.D < brk || t.TouchAt >= 0 && (B.Tick - t.TouchAt) * DT > stand)) { t.Melee = true; t.FarAt = B.Tick; if (!t.Was && B.Tick > 0 && t.TouchAt >= 0 && n > 1) { t.Was = true; Signal(f, (g < f.Groups.Length ? f.Groups[g] : "主力") + "：靠上去，各舰自主作战"); } }
            if (t.Melee) { if (t.D < 4 * MathF.Max(fly, brk)) t.FarAt = B.Tick; else if ((B.Tick - t.FarAt) * DT > 90) { t.Melee = false; t.TouchAt = -1; } } // 敌人都远了，重新排起来
            prev = -1; float pace = slow * (L.K.Radio ? .86f : oar ? M0.Mix(.36f, .62f, puff) : .8f), u0 = L.M.U, v0 = L.M.V;
            for (int i = at; i < end; i++)
            {
                var s = B.Ships[row[i]]; ref var m = ref s.M; if (!Mine(f, s) || s.Plan.ByPlayer || m.Quit || m.Loose || m.Job != Job.Line || s.T.Fixed || Going(s) < .35f) continue; m.Pace = pace; m.Want = fly; if (t.Melee) { if (m.Mode != 0) { m.Mode = 0; m.Lead = -1; s.Plan.Range = 0; } continue; }
                if (s.Id == lead) { m.Mode = 1; m.Lead = -1; } else if (line) { m.Mode = 2; m.Lead = prev; } else { m.Mode = 3; m.Lead = lead; if (t.Lead != lead) { m.U -= u0; m.V -= v0; } } prev = s.Id;
            }
            if (!line && t.Lead != lead) { L.M.U = L.M.V = 0; } t.Lead = lead; at = end;
        }
        // 舰幕、护航、快艇守着旗舰：位置按开场时相对旗舰的算
        if (B.Tick <= 0 && f.Flag >= 0) { var l = B.Ships[f.Flag]; float sn = MathF.Sin(l.P.Dir), cs = MathF.Cos(l.P.Dir); foreach (int i in f.Ships) { var s = B.Ships[i]; if (s.M.Job is not (Job.Dd or Job.Arc or Job.Guard or Job.Boat)) continue; float h = f.HomeDir, a = MathF.Sin(h), b = MathF.Cos(h), dx = s.P.X - l.P.X, dz = s.P.Z - l.P.Z; s.M.U = dx * b - dz * a; s.M.V = dx * a + dz * b; if (s.M.Job == Job.Dd) s.M.V = MathF.Min(s.M.V, 1500 - s.M.Seat / 6 * 330); } }
    }
    // 还走得动几成
    static float Going(SeaShip s) => s.T.Prop switch { Prop.Oar => .5f * (s.W.OarL + s.W.OarR), Prop.OarSail => MathF.Max(.5f * (s.W.OarL + s.W.OarR), .7f * s.W.SailK), Prop.Sail => s.W.SailK, _ => s.W.Engine } * (s.Way.Aground ? .2f : 1);

    // ---------- 派驱逐舰出击 ----------
    // 主力开火一阵以后派六成去放雷，隔六到十分钟再派一次；自己这边明显弱的全派上去，放烟掩护主力退
    void Strike(SeaFac f)
    {
        ref var c = ref _c[f.I]; if (c.Quit || c.SeenAt < B.Tick - 600) return; var r = new Rand(B.Seed, B.Tick, f.I, Use.SeaChief, 1); if (c.NextStrike < 0) { if (c.Dist < 12500) c.NextStrike = B.Tick + (int)((300 + 300 * r.F()) * SeaC.HZ); return; } foreach (int i in f.Ships) B.Ships[i].M.Screen = false; if (B.Tick < c.NextStrike) { return; } if (c.Dist > 18000) return; c.NextStrike = B.Tick + (int)((380 + 260 * r.F()) * SeaC.HZ);
        Balance(f, out float a, out float b, out _); bool weak = a < .75f * b; int can = 0, go = 0; foreach (int i in f.Ships) if (Can(B.Ships[i])) can++; if (can == 0) return; int want = weak ? can : (int)MathF.Ceiling(.6f * can); foreach (int i in _row[f.I]) { var s = B.Ships[i]; if (!Can(s)) continue; if (go < want) { s.M.Strike = true; s.M.StrikeAt = B.Tick; go++; } if (weak) s.M.Screen = true; } if (go > 1) Signal(f, weak ? "驱逐舰全部出击，放烟掩护主力" : "驱逐舰出击，抢占阵位放雷");
        bool Can(SeaShip s) => Mine(f, s) && !s.Plan.ByPlayer && !s.M.Quit && s.M.Trade is Trade.Dd or Trade.Boat && s.M.Job is Job.Dd or Job.Boat or Job.Arc && B.Sys.Under.TorpReach(s) > 0 && Mine(f, s) && !s.Plan.ByPlayer && s.Str > .45f;
    }

    // ---------- 伤重的退下去 ----------
    // 斗志高的伤得更重才肯退。钢船着了火照样打，木船火大了炮舱要灌水、弹药全没，得赶紧离开
    void Hurt(SeaFac f)
    {
        if (f.Human && !f.Auto) return; bool two = B.Teams == 2; foreach (var s in B.Ships)
        {
            if (!Mine(f, s) || s.M.Quit || s.Plan.ByPlayer || s.T.Fixed || s.T.FireShip || s.Gun.Hooks > 0 && !s.M.Powder || Going(s) < .25f) continue; var c = B.Sys.Harm.Condition(s); float list = MathF.Abs(s.F.List); bool steel = s.K.Radio || s.M.Trade == Trade.Steam;
            float grit = Math.Clamp(1.9f - .5f * s.K.N.Will * s.K.N.Heart, .45f, 1.3f); bool bad = (s.T.Sub ? s.F.Flood > .15f * s.Mass0 : c.Flood > .72f - .1f * grit) || list > (steel ? .24f : .16f) || c.Hull < .2f * grit || s.M.Powder && s.Gun.Weight > 0 && c.Guns < .3f * grit || s.W.Fire > (steel ? 1.1f : .6f) - .1f * grit || s.W.MagLost && s.M.Powder || s.M.Trade == Trade.Cv && s.Air.Hurt > .55f && !steel; if (!s.M.Powder && s.T.Prop < Prop.Steam && !(c.Flood > .75f || c.Hull < .15f)) continue; if (!bad || !B.Rng(s.Id, Use.SeaMind, 3).P(.3f)) continue;
            s.M.Quit = true; s.M.Mode = 0; s.M.Strike = false; s.Plan.Range = 0; if (s.S == SState.Ok) B.Say(EvT.Signal, s.A.O, s.Id, s: $"{s.Name}伤重，退出战列", fac: s.Own);
        }
    }

    // ---------- 全军撤退 ----------
    // 两边还剩多少（按造价和战力），自己这一队折了几成（跑掉的算一半）
    void Balance(SeaFac f, out float mine, out float foes, out float lost)
    {
        mine = foes = 0; float all = 0, gone = 0; foreach (var s in B.Ships) { bool us = B.Fac[s.Fac].Team == f.Team; float v = s.Cost * s.Str; if (us) { all += s.Cost; if (s.S == SState.Fled) gone += .5f * s.Cost; else if (s.S != SState.Ok || s.Own != s.Fac && B.Fac[s.Own].Team != f.Team) gone += s.Cost; else gone += .5f * s.Cost * MathF.Max(0, 1 - s.Str); } if (!s.Fights || s.M.Quit) continue; if (B.TeamOf(s) == f.Team) mine += v; else foes += v; } lost = all > 0 ? gone / all : 1;
    }
    // 该不该撤：lost 折了几成，odds 对面是我们的几倍
    public static bool Beaten(Navy n, float lost, float odds) => lost > n.Quit && odds > n.QuitOdds || lost > n.Last && odds > n.LastOdds;
    void Retreat(SeaFac f)
    {
        ref var c = ref _c[f.I]; if (c.Quit || f.Human || f.Navy == null) return; Balance(f, out float a, out float b, out float lost); bool go = B.Teams == 2 ? Beaten(f.Navy, lost, b / MathF.Max(1, a)) : f.Str < f.Navy.Brink && b > a; if (!go) return; int runs = 0; foreach (var s in B.Ships) { if (!Mine(f, s)) continue; float k = Going(s); if (k < .15f) continue; if (s.T.FireShip || s.Gun.Hooks > 0) continue; s.M.Quit = true; s.M.Mode = 0; s.M.Strike = false; s.Plan.Range = 0; s.M.Screen = true; runs++; }
        c.Quit = true; c.QuitAt = B.Tick; Signal(f, runs > 0 ? "全军撤退，各舰自行脱离" : "走不脱了，打到底"); B.Say(EvT.Msg, default, f.Flag, s: $"{f.Name}开始撤退", fac: 255);
    }
}
