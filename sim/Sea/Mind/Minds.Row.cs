using System;

namespace Era.Sim.Sea;

// 桨船和没有火炮的船：撞、靠帮、隔着水放箭；火船
public sealed partial class Minds
{
    void Row(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; var q = B.Ships[e.Tgt]; if (s.Gun.Hooks > 0 && (e.Near < 0 || e.ND < s.H.L + 60)) { var g = B.Ships[e.Near >= 0 ? e.Near : e.Tgt]; bool win = B.Sys.Guns.BoardOdds(s, g) > .7f; if (win) { p.Tgt = g.Id; Go(ref p, Act.Board, s.P.Dir, 0); } else Go(ref p, Act.Dodge, SeaM.Head(g.P.X, g.P.Z, s.P.X, s.P.Z), 99); return; } // 被钩住了：打得过就打，打不过砍断钩索走
        if (m.HowOf != e.Tgt || B.Tick >= m.HowAt) { if (m.HowOf != e.Tgt) m.Run = false; if (!m.Run) { m.How = Ways(s, q, e.TD); m.HowOf = e.Tgt; m.HowAt = B.Tick + (s.Id % 4 == 0 ? 80 : 600); if (m.How == Way2.Ram && m.Fail > 75 && s.K.Grapples) { m.How = Way2.Board; m.Fail = -90; } } }
        if (m.How == Way2.Ram) { if (!m.Run && B.Tick >= m.Rest && s.Way.Puff > .34f && s.BackTill <= B.Tick) Prey(s, ref e); if (m.Run) m.Fail = 0; else if (e.TD < 260) m.Fail++; Ram(s, ref e, false); return; } if (m.Fail < 0) m.Fail++; if (m.How == Way2.Board) { if (m.Powder && !Dare(s, q, e.TD) && !p.ByPlayer) m.How = Way2.Shoot; else { Board(s, ref e); return; } } Shoot(s, ref e);
    }

    // 想怎么打：撞角有没有劲、桨还在不在、跳上去打得过打不过、弓箭谁多
    Way2 Ways(SeaShip s, SeaShip q, float d)
    {
        var N = s.K.N; float ram = s.T.RamK > 0 && s.T.Prop < Prop.Steam ? s.T.RamK * (.45f + .55f * N.RamSkill) * Math.Clamp(MathF.Sqrt(s.H.L * s.H.B / MathF.Max(1, q.H.L * q.H.B)), .4f, 2) * MathF.Min(1.3f, MathF.Pow(s.M.Heft / q.M.Heft, .25f)) * (q.H.L < 13 ? .3f : 1) * (.55f + .6f * N.Ram) * (s.W.OarL + s.W.OarR >= 1.3f && s.Men.Fit > .5f * s.Men.All ? 1 : .3f) * (q.Way.V < .8f ? 1.25f : 1) : 0;
        float b = s.K.Grapples ? B.Sys.Guns.BoardOdds(s, q) * (.45f + .55f * N.Board) * N.Grab * (q.Gun.Hooks > 0 ? 1.5f : 1) : 0, bow = s.Men.Fit * s.T.BowFrac * N.Small, his = q.Men.Fit * q.T.BowFrac * q.K.N.Small, k = s.M.Quick < .9f * q.M.Quick ? 0 : bow / (his + 4); if (s.K.N.Shy > 0) b *= .6f; if (s.M.Powder && !q.M.Powder) k = MathF.Max(k, 1.3f);
        if (s.T.Corvus) return b > .35f ? Way2.Board : ram > 0 ? Way2.Ram : Way2.Board; if (ram > .38f && ram > .75f * b) return Way2.Ram; if (b > .85f) return Way2.Board; if (k > 1.25f && (s.T.BowFrac >= .5f || s.M.Powder)) return Way2.Shoot; if (b > .55f) return Way2.Board; if (ram > .2f) return Way2.Ram; return k > .6f ? Way2.Shoot : s.K.Grapples ? Way2.Board : Way2.Shoot;
    }

    // 撞：先绕到它侧后面，对准了、够近了，满桨冲；没撞上或者撞完了退开歇一阵再来
    void Ram(SeaShip s, ref View e, bool told)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; var q = B.Ships[e.Tgt]; ref var c = ref e.TC; float sum = s.H.L + q.H.L, cruise = Paddle(s, e.TD < 6 * s.H.L ? .7f : 2), from = SeaM.Head(c.X, c.Z, s.P.X, s.P.Z), off = MathF.Abs(M0.Wrap(from - c.Dir)), miss = s.T.Prop >= Prop.Steam ? 1700 : 1300;
        if (s.Way.Puff < .12f) m.Tired = true; else if (s.Way.Puff > .34f || s.T.Prop >= Prop.Steam) m.Tired = false; if (s.BackTill > B.Tick) { if (m.Run) { m.Run = false; m.Rest = B.Tick + 400; } p.Act = Act.Fight; return; }
        if (m.Run) { bool past = e.TD < .4f * sum && MathF.Abs(s.Bearing(c.X, c.Z)) > 1.7f; if (B.Tick - m.RunAt > miss || past) { m.Run = false; m.Rest = B.Tick + (told ? 150 : 400); } else { Go(ref p, Act.Ram, Meet(s.P.X, s.P.Z, c, MathF.Max(2.5f, s.Way.V)), Dash(s, e.TD - .5f * sum)); return; } }
        if (m.Tired && !told) { Breathe(s, ref e); return; } bool still = c.V < .8f || q.Gun.Hooks > 0; if (B.Tick >= m.Rest && e.TD < 1.2f * sum + 120 && off > (still ? .8f : .7f) && (off < 2.85f || c.V < 1.5f) && Lane(s, q, c) && MathF.Abs(s.Bearing(c.X, c.Z)) < .9f && e.TD > MathF.Max(s.Way.V > .7f * m.Quick || told ? 0 : 85, .7f * sum)) { m.Run = true; m.RunAt = B.Tick; Go(ref p, Act.Ram, Meet(s.P.X, s.P.Z, c, MathF.Max(2.5f, s.Way.V)), 99); return; }
        if (e.TD < sum || m.Out && e.TD < sum + 90) { m.Out = true; float back = SeaM.Head(c.X, c.Z, s.P.X, s.P.Z); Go(ref p, Act.Fight, MathF.Abs(s.Bearing(c.X, c.Z)) > 1.2f ? s.P.Dir : back, cruise); return; } m.Out = false; // 太近了绕不过去、也起不了速：直着划出去，拉开了再回头
        float side = M0.Wrap(from - c.Dir) >= 0 ? 1 : -1, r = .55f * sum + 85, t = MathF.Min(120, e.TD / MathF.Max(1.5f, m.Quick)), a = c.Dir + side * 1.75f, x = c.X + MathF.Sin(c.Dir) * c.V * t + MathF.Sin(a) * r, z = c.Z + MathF.Cos(c.Dir) * c.V * t + MathF.Cos(a) * r; Go(ref p, Act.Fight, SeaM.Head(s.P.X, s.P.Z, x, z), cruise);
    }
    // 冲过去划多快：力气留到最后一段，剩下的力气够一路冲到了才拼命划，之前按长划的速度靠近
    static float Dash(SeaShip s, float left) => s.T.Prop is Prop.Oar or Prop.OarSail && left > s.Way.Puff * 60 * s.M.Quick ? .66f * s.M.Quick : 99;
    // 附近有没有哪条敌船正好把腰亮给我：离得够起速、不用怎么转舵、路上没人挡。有就换成它，马上冲
    void Prey(SeaShip s, ref View e)
    {
        ref var m = ref s.M; Span<int> id = stackalloc int[64]; int n = B.Near(s.P.X, s.P.Z, 190, id), at = -1; float best = 420; Contact bc = default; for (int i = 0; i < n; i++) { var q = B.Ships[id[i]]; if (!q.Fights || q.S == SState.Prize || q.Under || !B.Foe(s, q) || !B.Sys.Sense.Knows(s, q.Id, out var c)) continue; Push(ref c); float d = SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z), turn = MathF.Abs(s.Bearing(c.X, c.Z)); if (d < .5f * (s.H.L + q.H.L) + 40 || turn > 1.1f) continue; float h = Meet(s.P.X, s.P.Z, c, .8f * m.Quick), off = MathF.Abs(M0.Wrap(h + C.PI - c.Dir)); if (off < .75f || off > 2.8f && c.V > 1.5f || q.H.L < 13) continue; float v = d + 130 * turn - 60 * MathF.Sin(off) - (c.V < .8f ? 40 : 0) - (q.Gun.Hooks > 0 ? 50 : 0) - (q.Id == e.Tgt ? 40 : 0); if (v < best && Lane(s, q, c)) { best = v; at = q.Id; bc = c; } }
        if (at < 0) return; e.Tgt = at; e.TC = bc; e.TD = SeaM.Dist(s.P.X, s.P.Z, bc.X, bc.Z); s.Plan.Tgt = at; m.HowOf = at; m.Run = true; m.RunAt = B.Tick; m.Tired = m.Out = false;
    }
    // 冲过去的路上有没有别的船挡着
    bool Lane(SeaShip s, SeaShip q, in Contact c) { float dx = c.X - s.P.X, dz = c.Z - s.P.Z, l = MathF.Max(1, M0.Hyp(dx, dz)); dx /= l; dz /= l; Span<int> id = stackalloc int[48]; int n = B.Near(s.P.X, s.P.Z, l + 40, id); for (int i = 0; i < n; i++) { var o = B.Ships[id[i]]; if (o == s || o == q || !o.Here) continue; float x = o.P.X - s.P.X, z = o.P.Z - s.P.Z, on = x * dx + z * dz, side = MathF.Abs(x * dz - z * dx), room = .5f * (s.H.B + o.H.L * MathF.Abs(MathF.Sin(o.P.Dir - s.P.Dir)) + o.H.B) + 13; if (on > -.2f * s.H.L && on < l - .2f * q.H.L && side < room) return false; } return true; }
    // 桨手喘不过气了：停下来歇，桨都不动；只有哪条敌船正冲着我来才把船头转过去迎它（原地掉头也费力气，见谁近就朝谁转，永远歇不过来）
    void Breathe(SeaShip s, ref View e) { ref var c = ref e.NC; float to = e.Near >= 0 ? SeaM.Head(s.P.X, s.P.Z, c.X, c.Z) : s.P.Dir; bool comes = e.Near >= 0 && e.ND < 110 && c.V > 1.2f && MathF.Abs(M0.Wrap(to + C.PI - c.Dir)) < .5f; Go(ref s.Plan, Act.Fight, comes && Off(s, to) > .8f ? to : s.P.Dir, 0); }
    // 桨手的力气要省着用：没到要紧的时候按长划的速度走，力气攒到 full 以上才肯快划。不靠桨的不管
    static float Paddle(SeaShip s, float full) => s.T.Prop is Prop.Oar or Prop.OarSail && s.Way.Puff < full ? s.M.Quick * M0.Mix(.42f, .64f, s.Way.Puff) : 99;

    // 靠帮：从船艉那一边赶上去，贴到它旁边，和它一样快。钩索只在两船隔几米、错得不快时抛得住
    void Board(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; var q = B.Ships[e.Tgt]; ref var c = ref e.TC; float sn = MathF.Sin(c.Dir), cs = MathF.Cos(c.Dir), dx = s.P.X - c.X, dz = s.P.Z - c.Z, lat = dx * cs - dz * sn, along = dx * sn + dz * cs, side = lat >= 0 ? 1 : -1, lane = .5f * (s.H.B + q.H.B) + 2, sum = .5f * (s.H.L + q.H.L); p.Tgt = e.Tgt;
        if (s.Gun.Hooks > 0 && e.TD < sum + 12) { Go(ref p, Act.Board, c.Dir, 0); return; } bool same = MathF.Cos(M0.Wrap(c.Dir - s.P.Dir)) >= -.2f; float h = same || c.V > 1.2f ? c.Dir : M0.Wrap(c.Dir + C.PI);
        if (e.TD > sum + 90) { float t = MathF.Min(300, e.TD / MathF.Max(1.5f, m.Quick)), x = c.X + sn * c.V * t + cs * side * (lane + 14) - sn * .2f * q.H.L, z = c.Z + cs * c.V * t - sn * side * (lane + 14) - cs * .2f * q.H.L; Go(ref p, Act.Board, SeaM.Head(s.P.X, s.P.Z, x, z), Paddle(s, e.TD > 150 ? 2 : .25f)); return; }
        // 最后一段：瞄着它舷侧那条线往里斜，速度比它快一点，横着压过去
        float gap = MathF.Abs(lat) - lane, run = MathF.Cos(M0.Wrap(h - c.Dir)) >= 0 ? 1 : -1, ahead = MathF.Max(12, .6f * s.H.L), px = c.X + cs * side * (lane - 1.5f) + sn * run * (along * run + ahead), pz = c.Z - sn * side * (lane - 1.5f) + cs * run * (along * run + ahead), over = -along * run, v = run * c.V + Math.Clamp(over / 12, -1.2f, 2.6f) + (gap > 12 ? .8f : .2f);
        Go(ref p, Act.Board, MathF.Abs(over) > sum ? SeaM.Head(s.P.X, s.P.Z, c.X + sn * c.V * 10, c.Z + cs * c.V * 10) : SeaM.Head(s.P.X, s.P.Z, px, pz), MathF.Max(.8f, v));
    }

    // 隔着水打：弓箭手多的船隔四十多米横过来；船头有炮的船头朝着它，近了慢下来放
    void Shoot(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; var q = B.Ships[e.Tgt]; ref var c = ref e.TC; float to = SeaM.Head(s.P.X, s.P.Z, c.X, c.Z);
        if (m.Powder && m.Best < .6f)
        {
            float rel = M0.Wrap(SeaM.Head(c.X, c.Z, s.P.X, s.P.Z) - c.Dir), a = MathF.Abs(rel); if (q.M.Powder && q.M.Best > .8f && q.H.L > 30 && e.TD is > 70 and < 900 && a > .75f && a < C.PI - .6f) { float end = a < C.PI / 2 ? 1 : -1, x = c.X + MathF.Sin(c.Dir) * end * (q.H.L + 160), z = c.Z + MathF.Cos(c.Dir) * end * (q.H.L + 160); Go(ref p, Act.Fight, SeaM.Head(s.P.X, s.P.Z, x, z), Paddle(s, .4f)); return; } // 别顶着人家的舷侧炮上，绕到船头船艉去
            Go(ref p, Act.Fight, to, e.TD > 420 ? .8f * m.Quick : e.TD > 130 ? Paddle(s, .5f) : e.TD > 75 ? .35f * m.Quick : 0); return;
        }
        float want = 46 + .5f * (s.H.B + q.H.B); if (e.TD > 2.2f * want + .5f * q.H.L) { Go(ref p, Act.Fight, Meet(s.P.X, s.P.Z, c, m.Quick), Paddle(s, .5f)); return; } float off = e.TD < .6f * want ? 2.1f : e.TD < want ? 1.75f : 1.3f; Go(ref p, Act.Fight, Sided(s, to, off, c, .5f, 60), MathF.Max(1, MathF.Min(m.Quick, c.V + .5f)));
    }

    // 火船：挑大的、挤的、走不动的，直冲过去。点火弃船由炮位那一组办（一百二十米以内自己点）
    void Fire(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; if (s.Gun.LitAt >= 0) { p.Act = Act.Fire; p.Speed = 99; if (e.Tgt >= 0) p.Dir = Meet(s.P.X, s.P.Z, e.TC, MathF.Max(1.5f, s.Way.V)); return; } if (!p.ByPlayer)
        {
            float best = 1e9f; int at = -1; Contact bc = default; int team = B.TeamOf(s); for (int j = 0; j < _n; j++) { var q = B.Ships[j]; if (!q.Fights || B.TeamOf(q) == team || !B.Sys.Sense.Knows(s, j, out var c) || c.Sub) continue; Push(ref c); float d = SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z); if (Upwind(s, SeaM.Head(s.P.X, s.P.Z, c.X, c.Z))) d *= 2.5f; int near = 0; for (int k = 0; k < _n; k++) if (k != j && B.Ships[k].Fights && B.TeamOf(B.Ships[k]) != team && B.Sys.Sense.Knows(s, k, out var o) && SeaM.Dist(o.X, o.Z, c.X, c.Z) < 130) near++; float v = d / (1 + .25f * MathF.Min(4, near)) / MathF.Pow(q.H.L, .5f) * (1 + .35f * c.V); if (j == p.Tgt) v *= .75f; if (v < best) { best = v; at = j; bc = c; } }
            if (at < 0) { Idle(s, ref e); return; } e.Tgt = at; e.TC = bc; e.TD = SeaM.Dist(s.P.X, s.P.Z, bc.X, bc.Z);
        }
        p.Tgt = e.Tgt; Go(ref p, Act.Fire, Meet(s.P.X, s.P.Z, e.TC, MathF.Max(1.5f, s.M.Quick * .7f)), 99);
    }
}
