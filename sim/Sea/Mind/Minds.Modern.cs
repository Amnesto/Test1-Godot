using System;

namespace Era.Sim.Sea;

// 一战以后的行当：驱逐舰、鱼雷艇快艇、潜艇、航母、导弹舰，还有反潜
public sealed partial class Minds
{
    SeaShip Chief1(SeaShip s) { int g = B.Fac[s.Own].Flag; return g >= 0 && g != s.Id && B.Ships[g].Fights && B.Ships[g].Own == s.Own && !B.Ships[g].M.Quit ? B.Ships[g] : null; } // 旗舰；自己就是旗舰、旗舰没了是空

    // 驱逐舰：有潜艇先反潜，奉命就去放雷，敌人的驱逐舰闯过来就拦，平时在旗舰前头当舰幕
    void Greyhound(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; p.Tgt = e.Tgt; if (Hunt(s, ref e, 6500)) return; if (m.Strike && e.Tgt >= 0 && Attack(s, ref e)) return; var l = Chief1(s);
        if (e.Near >= 0 && e.ND < 5600 && B.Ships[e.Near].M.Heft < 3 * m.Heft) { e.Tgt = e.Near; e.TD = e.ND; e.TC = e.NC; p.Tgt = e.Tgt; Turrets(s, ref e, m.Near); return; } if (e.Tgt >= 0 && B.Ships[e.Tgt].Str < .4f && e.TD < 14000 && Attack(s, ref e)) return;
        if (l == null) { if (e.Tgt < 0) Idle(s, ref e); else if (!Attack(s, ref e)) Turrets(s, ref e, m.Near); return; } if (e.Big >= 0 && e.BD < 7500 && e.BD < SeaM.Dist(l.P.X, l.P.Z, e.BC.X, e.BC.Z) - 1500) { float to = SeaM.Head(s.P.X, s.P.Z, e.BC.X, e.BC.Z); Go(ref p, Act.Fight, Sided(s, to, 2.2f, e.BC, .3f, 60), 99); return; } // 离敌人的大炮太近，又没轮到自己出击：往回撤
        Stay(s, l, m.U, m.V);
    }

    // 去放雷：迎到它前头，进到把握够大的距离转开舷侧，管里的一齐放，掉头就走。没雷了返回 false
    bool Attack(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; float reach = B.Sys.Under.TorpReach(s); if (reach <= 0 || e.Tgt < 0) { m.Strike = m.Run = false; return false; } var q = B.Ships[e.Tgt]; ref var c = ref e.TC; bool weak = q.Str < .4f || c.V < 2; float near = m.Trade == Trade.Boat ? s.K.Radio ? 900 : 260 : MathF.Min(MathF.Min(6500, 5200 * MathF.Max(.7f, s.K.N.TorpGo)), .62f * reach); if (weak) near = MathF.Min(near, m.Trade == Trade.Boat ? 500 : 2200); near = MathF.Min(near, .7f * reach); p.Tgt = e.Tgt; float to = SeaM.Head(s.P.X, s.P.Z, c.X, c.Z);
        if (m.Run) { if (B.Tick - m.RunAt > 450 || s.TubeAt > m.RunAt && B.Tick - s.TubeAt > 25) { m.Run = false; m.Rest = B.Tick + (m.Trade == Trade.Boat ? 900 : 2600 + s.Id % 9 * 180); m.Strike = false; } else { Go(ref p, Act.Torp, Sided(s, to, m.Trade == Trade.Boat && s.T.Tubes <= 2 ? .1f : 1.45f, c, .2f, 60), .8f * m.Quick); p.TorpTgt = e.Tgt; return true; } }
        if (B.Tick < m.Rest) { if (e.ND > 1.8f * near && !m.Strike) return false; Go(ref p, Act.Torp, Sided(s, to, 2.5f, c, .2f, 90), 99); if (s.CanSmoke && e.ND < 6000) Puff(s); return true; }
        if (e.TD < near) { m.Run = true; m.RunAt = B.Tick; p.TorpAt = B.Tick; p.TorpTgt = e.Tgt; m.Side = 0; Go(ref p, Act.Torp, Sided(s, to, m.Trade == Trade.Boat && s.T.Tubes <= 2 ? .1f : 1.45f, c, .2f, 60), .8f * m.Quick); return true; }
        float lead = weak ? 0 : MathF.Min(2.5f * near, .35f * e.TD), x = c.X + MathF.Sin(c.Dir) * lead, z = c.Z + MathF.Cos(c.Dir) * lead; Contact a = c; a.X = x; a.Z = z; Go(ref p, Act.Torp, Meet(s.P.X, s.P.Z, a, m.Quick), 99); return true;
    }

    // 鱼雷艇、快艇：先躲在旗舰背后，等打热闹了再冲；没雷了回大船背后
    void Swift(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; p.Tgt = e.Tgt; float msl = B.Sys.Air.MslReach(s, out int left), torp = B.Sys.Under.TorpReach(s); if (m.Asw && Hunt(s, ref e, 5000)) return; var l = Chief1(s); if (m.WaitTill == 0) { float r = B.Rng(s.Id, Use.SeaMind, 2).F(); m.WaitTill = (int)((s.K.Radio ? 620 + 500 * r : 420 + 420 * r) * SeaC.HZ); }
        if (left > 0 && e.Near >= 0) // 导弹艇：蛇行着靠到射程的七成，太近了掉头
        {
            float want = .72f * msl, to = SeaM.Head(s.P.X, s.P.Z, e.TC.X, e.TC.Z); if (e.Tgt < 0) { e.Tgt = e.Near; e.TD = e.ND; e.TC = e.NC; } p.Tgt = e.Tgt; if (e.ND < .42f * msl) { Go(ref p, Act.Fight, Sided(s, SeaM.Head(s.P.X, s.P.Z, e.NC.X, e.NC.Z), 2.4f, e.NC, .3f, 60), 99); return; } Go(ref p, Act.Fight, e.TD > want ? to + (((B.Tick + s.Id * 170) / 450 & 1) == 0 ? .45f : -.45f) : Sided(s, to, 1.4f, e.TC, .3f, 90), 99); return;
        }
        if (torp <= 0 && s.T.Torp != null || s.T.Ssm.Length > 0 && left == 0) { if (e.Near >= 0 && e.ND < 2.5f * s.K.CloseIn && s.K.Radio) { Go(ref p, Act.Loose, Sided(s, SeaM.Head(s.P.X, s.P.Z, e.NC.X, e.NC.Z), 2.7f, e.NC, .2f, 90), 99); return; } if (l != null) Behind(s, l, s.K.Radio ? 3000 : 900, (m.Seat & 1) == 0 ? 160 : -160); else Idle(s, ref e); return; }
        if (torp > 0 && e.Tgt >= 0 && (m.Strike || B.Tick > m.WaitTill || e.TD < (s.K.Radio ? 5000 : 900) || B.Ships[e.Tgt].Str < .45f || l == null)) { if (Attack(s, ref e)) return; }
        if (torp <= 0 && e.Tgt >= 0) { Turrets(s, ref e, MathF.Max(400, .5f * s.K.EffRange)); return; } if (l != null) { if (s.K.Radio) Stay(s, l, m.U, MathF.Min(m.V, 900)); else Behind(s, l, 420, Swing1(m.Seat) * 160); } else Idle(s, ref e);
    }
    static int Swing1(int i) => (i + 1 >> 1) * ((i & 1) == 1 ? 1 : -1);
    // 躲在大船背着敌人的那一面
    void Behind(SeaShip s, SeaShip l, float far, float wide)
    {
        ref var c = ref _c[s.Own]; float ex, ez; Where(s, out ex, out ez); float a = SeaM.Head(ex, ez, l.P.X, l.P.Z), x = l.P.X + MathF.Sin(a) * far + MathF.Cos(a) * wide, z = l.P.Z + MathF.Cos(a) * far - MathF.Sin(a) * wide, d = SeaM.Dist(s.P.X, s.P.Z, x, z); ref var p = ref s.Plan; Go(ref p, Act.Loose, d < 2 * s.H.L ? l.P.Dir : SeaM.Head(s.P.X, s.P.Z, x, z), d < 2 * s.H.L ? MathF.Max(0, l.Way.V) : MathF.Min(s.M.Quick, l.Way.V + d / 60));
    }

    // ---- 反潜 ----
    // 知道有潜艇在附近：离得最近的两三条过去，有反潜火箭的隔远打，靠深弹的从它头上开过去
    bool Hunt(SeaShip s, ref View e, float far)
    {
        ref var m = ref s.M; ref var p = ref s.Plan; if (!m.Asw || e.Sub < 0 || e.SD > far * (m.AswR > 1500 ? 1.7f : 1) || p.ByPlayer || !Left(s)) return false; int nearer = 0; foreach (int i in B.Fac[s.Own].Ships) { var o = B.Ships[i]; if (i == s.Id || !o.Fights || !o.M.Asw || o.M.Trade is Trade.Cv or Trade.Steam || o.M.Quit) continue; float d = SeaM.Dist(o.P.X, o.P.Z, e.SC.X, e.SC.Z); if (d < e.SD || d == e.SD && i < s.Id) nearer++; } if (nearer >= (m.AswR > 1500 ? 2 : 3)) return false;
        p.Tgt = e.Sub; p.Sonar = true; float to = SeaM.Head(s.P.X, s.P.Z, e.SC.X, e.SC.Z); if (m.AswR > 600) { float dd = Math.Clamp(.7f * m.AswR, 400, 4200); if (e.SD < 1.4f * dd && B.Fresh(e.SC, 40)) { Go(ref p, Act.Hunt, Sided(s, to, Duel(e.SD, dd, 1.4f), e.SC, .1f, 90), MathF.Min(m.Quick, 9)); return true; } }
        float err = MathF.Min(1200, e.SC.Err), a = (B.Tick * .0045f + s.Id) % C.TAU; Go(ref p, Act.Hunt, e.SD < err && !B.Fresh(e.SC, 30) ? SeaM.Head(s.P.X, s.P.Z, e.SC.X + MathF.Sin(a) * err, e.SC.Z + MathF.Cos(a) * err) : Meet(s.P.X, s.P.Z, e.SC, 9), e.SD > 2500 ? .9f * m.Quick : MathF.Min(m.Quick, 9.5f)); return true;
    }
    static bool Left(SeaShip s) { var ms = s.Mounts; for (int i = 0; i < ms.Length; i++) if (s.H.Mounts[i].K is MountK.Charge or MountK.Hedgehog or MountK.Rocket && ms[i].Left > 0 && ms[i].S == MState.Ok) return true; return false; }

    // ---- 潜艇 ----
    // 该待多深：平时潜望镜深度；离得远、没人看得见就浮着赶路、充电；被驱逐舰盯上了往深处躲
    void Depth(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; float peri = 12, deep = MathF.Min(s.T.Deep > 0 ? .8f * s.T.Deep : 60, MathF.Max(peri, B.Map.Depth(s.P.X, s.P.Z) - s.H.Dr - 12)); if (s.F.Flood > .22f * s.Mass0) { p.Depth = 0; return; }
        bool hunted = e.Hunter < 1800 || s.WarnId >= 0 || B.Tick - s.HurtAt < 600; if (hunted && B.Tick > m.DeepTill && (B.Tick - s.HurtAt < 600 || s.WarnId >= 0 || e.Hunter < 1100)) m.DeepTill = B.Tick + 1500 + s.Id % 7 * 100; if (B.Tick < m.DeepTill) { p.Depth = deep; return; }
        bool dive = s.T.Nuke || s.Under && s.Keel.VSub > .8f * s.Keel.Vm; float seen = s.K.Computer ? 30000 : 9000; if (!dive && e.ND > seen && (e.Near >= 0 || _c[s.Own].SeenAt < 0 || _c[s.Own].Dist > seen * 1.3f) && B.Planes.N == 0) p.Depth = 0; else p.Depth = s.T.Nuke && e.TD > 9000 ? MathF.Min(deep, 60) : peri;
    }
    void Below(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; p.Tgt = e.Tgt; float vs = MathF.Max(1.5f, s.Under ? s.Keel.VSub : s.Keel.Vm), msl = B.Sys.Air.MslReach(s, out int left), reach = B.Sys.Under.TorpReach(s); if (B.Tick < m.DeepTill) { float from = e.Hunter < 5000 && e.Near >= 0 ? SeaM.Head(e.NC.X, e.NC.Z, s.P.X, s.P.Z) : s.P.Dir; Go(ref p, Act.Dodge, Sided(s, from, .5f, e.NC, 0, 120), MathF.Min(vs, s.T.Nuke ? 5 : 2.4f)); return; }
        if (reach <= 0 && left == 0) { m.Quit = !B.Fac[s.Own].Human || m.Quit; Away(s, ref e); p.Speed = s.Under ? .6f * vs : 99; return; } if (e.Tgt < 0) { Where(s, out float x, out float z); float d = SeaM.Dist(s.P.X, s.P.Z, x, z); Go(ref p, Act.Loose, SeaM.Head(s.P.X, s.P.Z, x, z), d < 3000 ? 2 : s.Under ? .7f * vs : 99); return; }
        ref var c = ref e.TC; float want = left > 0 && reach < msl ? .8f * msl : MathF.Min(m.Near * (B.Ships[e.Tgt].T.L < 70 ? .7f : 1), .5f * reach), to = SeaM.Head(s.P.X, s.P.Z, c.X, c.Z); if (e.TD < .5f * want) { Go(ref p, Act.Torp, Sided(s, to, 2.2f, c, .1f, 120), .6f * vs); return; }
        if (e.TD < 1.3f * want) { bool sharp = MathF.Abs(s.Bearing(c.X, c.Z)) < .5f; Go(ref p, Act.Torp, B.Sys.Under.TorpAim(s, B.Ships[e.Tgt], out float aim, out _, out _) ? aim : to, sharp ? MathF.Min(vs, 2) : .5f * vs); return; } float lead = MathF.Min(e.TD * .6f, 5000); Contact a = c; a.X += MathF.Sin(c.Dir) * lead * (c.V > 2 ? 1 : 0); a.Z += MathF.Cos(c.Dir) * lead * (c.V > 2 ? 1 : 0); Go(ref p, Act.Torp, Meet(s.P.X, s.P.Z, a, vs), e.Hunter < 4000 ? .5f * vs : e.TD < 6000 ? .75f * vs : 99);
    }

    // ---- 航母 ----
    // 待在主力后头，躲开敌人的水面舰；要放飞、收飞机就转到顶风
    void Flattop(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; float wind = MathF.Atan2(-B.Wind.X, -B.Wind.Z), shy = s.K.Computer ? 19000 : 10500; p.Tgt = p.ByPlayer ? p.Tgt : -1; if (e.Near >= 0 && e.ND < shy) { float to = SeaM.Head(s.P.X, s.P.Z, e.NC.X, e.NC.Z); Go(ref p, Act.Launch, e.ND < .6f * shy ? to + C.PI : Sided(s, to, 2.5f, e.NC, .2f, 180), 99); if (!p.ByPlayer) p.Tgt = e.Near; return; }
        if (s.Air.Mode != 0) { Go(ref p, Act.Launch, wind, .92f * m.Quick); return; } SeaShip l = null; float best = 0; foreach (int i in B.Fac[s.Own].Ships) { var o = B.Ships[i]; if (i != s.Id && o.Fights && o.Own == s.Own && o.M.Trade is Trade.Steam or Trade.Msl && o.M.Job != Job.Guard && !o.M.Quit && o.M.Heft > best) { best = o.M.Heft; l = o; } }
        Where(s, out float ex, out float ez); if (l != null && l.M.Heft > .1f * m.Heft) { Behind(s, l, 5200, Swing1(m.Seat) * 1700 + 850); p.Act = Act.Launch; return; } float d = SeaM.Dist(s.P.X, s.P.Z, ex, ez), dd = _c[s.Own].SeenAt >= 0 ? s.K.Computer ? 60000 : 30000 : 9000; Go(ref p, Act.Launch, Sided(s, SeaM.Head(s.P.X, s.P.Z, ex, ez), Duel(d, dd, 1.5f), default, 0, 300), .7f * m.Quick);
    }

    // ---- 导弹舰 ----
    // 有导弹的保持在射程一半多一点；打光了、本来就没有的按炮和鱼雷打；护航的守着航母和大舰，潜艇来了先反潜
    void Rocketeer(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; p.Tgt = e.Tgt; if (Hunt(s, ref e, 6500)) return; float msl = B.Sys.Air.MslReach(s, out int left); var l = Chief1(s); bool guard = m.Job is Job.Guard or Job.Arc && l != null; if (e.Tgt < 0) { if (guard) Stay(s, l, m.U, m.V); else Idle(s, ref e); return; }
        var q = B.Ships[e.Tgt]; if (guard && (e.ND > 22000 || m.Job == Job.Guard && e.ND > 9000)) { Stay(s, l, m.U, m.V); return; } if (left == 0 && s.T.Torp != null && s.T.Dd && q.Str < .5f && e.TD < 14000 && Attack(s, ref e)) return;
        float gun = MathF.Max(3500, .55f * s.Gun.Far), dd = left > 0 ? MathF.Max(gun, MathF.Min(.55f * msl, 17000)) : MathF.Min(MathF.Max(gun, m.Near), 8000); if (q.T.L < 75) dd = MathF.Min(dd, 9000); Turrets(s, ref e, dd);
    }
}
