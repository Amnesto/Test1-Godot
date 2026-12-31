using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 舰长每两秒想一次：先按次序定这会儿听谁的，再按行当打
public sealed partial class Minds
{
    public override void Think(SeaShip s, SeaOut o) { if (B.Due(s.Id, SeaC.CaptainEvery) && s.Fights) Mind(s); }

    static void Go(ref Plan p, Act a, float dir, float v) { p.Act = a; p.Dir = M0.Wrap(dir); p.Speed = v; p.Range = 0; }

    void Mind(SeaShip s)
    {
        if (s.T.Fixed) return; Look(s, out var e); ref var p = ref s.Plan; ref var m = ref s.M; if (m.Smoke) { p.Smoke = false; m.Smoke = false; } if (s.T.Sub && !m.Deep) Depth(s, ref e); if (!p.ByPlayer) { p.Lay = false; if (m.Asw && !s.T.Sub) p.Sonar = m.Trade is Trade.Dd or Trade.Msl or Trade.Boat || e.Sub >= 0; }
        if (p.ByPlayer) { Ordered(s, ref e); if (Dodge(s, false)) p.Range = 0; return; }
        if (Dodge(s, true)) return; if (s.K.N.Shy > 0 && Shun(s)) return; if (m.Screen && s.CanSmoke) Puff(s); if (s.Own != s.Fac && s.Hands < .3f * s.T.Crew) { Away(s, ref e); return; } if (m.Quit) { Away(s, ref e); return; }
        if (_play != null && Script(s, ref e)) return;
        if (s.T.Oars.Length == 0 && Rule(s)) { p.Tgt = e.Tgt; return; } if (m.Mode == 2 && m.Lead >= 0 && B.Ships[m.Lead].Fights) { p.Act = Act.Follow; p.Mate = m.Lead; p.Range = m.Gap; p.Speed = m.Quick; p.Dir = B.Ships[m.Lead].P.Dir; p.Tgt = e.Tgt; return; }
        if (m.Mode == 3 && m.Lead >= 0 && B.Ships[m.Lead].Fights) { Stay(s, B.Ships[m.Lead], m.U, m.V); p.Tgt = e.Tgt; return; }
        if (m.Mode == 1) { Lead(s, ref e); return; }
        Alone(s, ref e);
    }
    // 海上的规矩：自己人两条船船头对船头，两边都往右让，各从对方左舷过去。真船的舵慢，隔着三四个船长就得动手
    bool Rule(SeaShip s)
    {
        if (s.Way.V < .4f || s.Gun.Hooks > 0) return false; Span<int> id = stackalloc int[24]; int n = B.Near(s.P.X, s.P.Z, 8 * s.H.L, id); for (int i = 0; i < n; i++) { var q = B.Ships[id[i]]; if (q == s || !q.Here || B.Foe(s, q) || q.Way.V < .4f || q.Under != s.Under || s.To(q) > 3.6f * (s.H.L + q.H.L) || MathF.Abs(M0.Wrap(q.P.Dir - s.P.Dir)) < 2.2f) continue; float a = s.Bearing(q.P.X, q.P.Z), d = s.To(q), side = MathF.Abs(MathF.Sin(a) * d); if (MathF.Abs(a) > 1 || side > 1.5f * (s.H.B + q.H.B) + .1f * d) continue; int t = s.Plan.Tgt; Go(ref s.Plan, Act.Loose, s.P.Dir - .7f, s.M.Quick); s.Plan.Mate = -1; s.Plan.Tgt = t; return true; }
        return false;
    }

    // 该跟的那条正对着我开过来：先往右让开，错过去再转到它后面
    bool Meeting(SeaShip s, SeaShip l) { float d = s.To(l); if (d > 5 * (s.H.L + l.H.L) || MathF.Abs(s.Bearing(l.P.X, l.P.Z)) > 1.1f || MathF.Abs(M0.Wrap(l.P.Dir - s.P.Dir)) < 2.1f || l.Way.V < .1f * l.M.Quick) return false; Go(ref s.Plan, Act.Loose, SeaM.Head(s.P.X, s.P.Z, l.P.X, l.P.Z) - .65f, .6f * s.M.Quick); s.Plan.Mate = -1; return true; }
    void Puff(SeaShip s) { s.Plan.Smoke = s.M.Smoke = true; }

    // 守着相对领头船的位置：u 左 v 前
    void Stay(SeaShip s, SeaShip l, float u, float v)
    {
        ref var p = ref s.Plan; float sn = MathF.Sin(l.P.Dir), cs = MathF.Cos(l.P.Dir), x = l.P.X + cs * u + sn * v, z = l.P.Z - sn * u + cs * v, dir, k; if (_mo != null) _mo.Keep(s, l, x, z, out dir, out k); else { dir = SeaM.Head(s.P.X, s.P.Z, x, z); k = l.Way.V + (SeaM.Dist(s.P.X, s.P.Z, x, z) > s.H.L * 3 ? 2 : 0); }
        p.Act = Act.Follow; p.Mate = l.Id; p.Range = 0; p.Dir = dir; p.Speed = k;
    }

    // 不爱靠帮的（荷兰人）：人比自己多一截的敌船逼近了就扯满帆让开，隔着水用炮打；人差得越多躲得越远
    bool Shun(SeaShip s)
    {
        Span<int> id = stackalloc int[32]; float shy = s.K.N.Shy, x = 0, z = 0, w = 0; if (s.Gun.Hooks > 0) return false; int n = B.Near(s.P.X, s.P.Z, 1.6f * shy + .5f * s.H.L, id); for (int i = 0; i < n; i++) { var q = B.Ships[id[i]]; if (q == s || !q.Fights || !B.Foe(s, q) || q.H.L < 18 || !B.Sys.Sense.Knows(s, q.Id, out var c)) continue; Push(ref c); float d = MathF.Max(1, SeaM.Dist(s.P.X, s.P.Z, c.X, c.Z)), r = q.Men.Fit * (1 + q.K.N.Fist) / (s.Men.Fit * (1 + s.K.N.Fist) + 1), R = shy * (1 + .6f * M0.Clamp01(r - 1.3f)); if (d > R || r < 1.15f) continue; float k = 1 - d / R * .8f; x += (s.P.X - c.X) / d * k; z += (s.P.Z - c.Z) / d * k; w += k; }
        if (w <= 0) return false; float aw = MathF.Atan2(x, z), wd = MathF.Atan2(-B.Wind.X, -B.Wind.Z), b = s.P.Dir, bv = -1e9f; for (int i = 0; i < 24; i++) { float a = i * C.PI / 12, o = MathF.Abs(M0.Wrap(a - wd)), v = MathF.Cos(a - aw) + (s.T.Prop == Prop.Sail ? o < 1.3f ? -3 : o < 1.55f ? -.25f : 0 : 0) + .35f * MathF.Cos(a - s.P.Dir); if (v > bv) { bv = v; b = a; } }
        int t = s.Plan.Tgt; Go(ref s.Plan, Act.Dodge, b, 99); s.Plan.Tgt = t; return true;
    }

    // 躲鱼雷：朝它来的方向或者去的方向摆成一条直线，露出来的最窄；挑转得少的一头
    bool Dodge(SeaShip s, bool act)
    {
        if (s.WarnId < 0 || s.Under || s.F.Draft < 2.4f || s.WarnT > 100 || s.WarnMiss > .75f * s.H.L + 20) return false; float a = Off(s, s.WarnDir) <= Off(s, s.WarnDir + C.PI) ? s.WarnDir : M0.Wrap(s.WarnDir + C.PI); ref var p = ref s.Plan; p.Dir = a; p.Speed = 99; if (act) p.Act = Act.Dodge; return true;
    }

    // 撤：往自己来的那边、背着敌人走
    void Away(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; var f = B.Fac[s.Own]; float hx = f.HomeX * 1.3f - s.P.X, hz = f.HomeZ * 1.3f - s.P.Z, l = MathF.Max(1, M0.Hyp(hx, hz)); hx /= l; hz /= l; if (e.Near >= 0) { float k = e.ND < 3 * s.K.CloseIn ? 1.3f : .7f, d = MathF.Max(1, e.ND); hx += k * (s.P.X - e.NC.X) / d; hz += k * (s.P.Z - e.NC.Z) / d; } float r = M0.Hyp(s.P.X, s.P.Z); if (r > .5f * B.R) { hx += s.P.X / r * .5f; hz += s.P.Z / r * .5f; }
        Go(ref p, Act.Flee, MathF.Atan2(hx, hz), 99); p.Tgt = e.Near; p.HasGo = false; if (s.CanSmoke && e.ND < 9000) Puff(s); if (s.MinesLeft > 0 && !p.ByPlayer && e.ND < 5000 && MathF.Abs(s.Bearing(e.NC.X, e.NC.Z)) > 2) p.Lay = true;
    }

    // ---------- 玩家的命令 ----------
    void Ordered(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; int t = p.Tgt; switch (m.Told)
        {
            case Act.Hold: p.Act = Act.Hold; p.Speed = 0; if (p.HasFinal && Off(s, p.FinalDir) > .12f) { p.Act = Act.Go; p.Dir = p.FinalDir; p.Speed = .3f * m.Quick; } else p.HasFinal = false; p.Tgt = e.Tgt; break;
            case Act.Go:
                {
                    p.Act = Act.Go; p.Tgt = e.Tgt; float d = SeaM.Dist(s.P.X, s.P.Z, p.X, p.Z), near = MathF.Max(40, .8f * s.H.L); if (d < near || d < 2.5f * near && MathF.Abs(s.Bearing(p.X, p.Z)) > 1.5f) { p.HasGo = false; m.Told = Act.Hold; p.Act = Act.Hold; p.Speed = 0; if (!p.HasFinal) p.Dir = s.P.Dir; break; }
                    bool ok = B.Sys.Motion.Path(s, p.X, p.Z, out float dir, out float left); p.Dir = dir; p.Speed = !ok && d < 3 * near ? 0 : left < 6 * s.H.L ? MathF.Max(1.2f, m.Quick * MathF.Min(1, left / (6 * s.H.L))) : 99; break;
                }
            case Act.Follow: if (p.Mate < 0 || !B.Ships[p.Mate].Fights || B.Foe(s, B.Ships[p.Mate])) { Free(s, true); break; } p.Act = Act.Follow; if (p.Range <= 0) p.Range = .45f * (s.H.L + B.Ships[p.Mate].H.L) + 32; { int mate = p.Mate; float gap = p.Range; p.Speed = 99; if (Meeting(s, B.Ships[mate])) { p.Mate = mate; p.Range = gap; } } p.Tgt = e.Tgt; break;
            case Act.Flee: Away(s, ref e); break;
            default:
                if (t < 0 || !B.Ships[t].Fights || !B.Foe(s, B.Ships[t]) || e.Tgt != t) { Free(s, true); Mind(s); break; }
                switch (m.Told) { case Act.Ram: Ram(s, ref e, true); break; case Act.Fire: Fire(s, ref e); break; case Act.Board: Board(s, ref e); break; default: if (s.T.Carrier) Flattop(s, ref e); else Fight(s, ref e); break; } p.Tgt = t; break;
        }
    }

    // ---------- 领头 ----------
    void Lead(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; p.Tgt = e.Tgt; if (e.Near < 0) { Where(s, out float x, out float z); float d0 = SeaM.Dist(s.P.X, s.P.Z, x, z); Go(ref p, Act.Loose, d0 < 1000 ? s.P.Dir + .3f : SeaM.Head(s.P.X, s.P.Z, x, z), m.Pace); return; }
        bool big = e.Big >= 0 && e.BD < 1.6f * e.ND + 800; ref readonly var c = ref big ? ref e.BC : ref e.NC; float d = big ? e.BD : e.ND, dd = MathF.Max(40, m.Want), off = FireAngle(s, big ? e.Big : e.Near, c, d, dd, true), to = SeaM.Head(s.P.X, s.P.Z, c.X, c.Z); Go(ref p, B.Fac[s.Own].Form is SeaForm.Abreast or SeaForm.Wedge or SeaForm.Ring ? Act.Follow : Act.Fight, off < .2f ? to : Sided(s, to, off, c, .3f, 240), m.Pace); p.Mate = -1; // 横队的领头也算在队形里：左右挨得近，不必处处让着自己人
    }

    // ---------- 各打各的 ----------
    void Alone(SeaShip s, ref View e)
    {
        ref var m = ref s.M; ref var p = ref s.Plan; p.Mate = -1;
        switch (m.Trade) { case Trade.Dd: Greyhound(s, ref e); return; case Trade.Boat: Swift(s, ref e); return; case Trade.Sub: Below(s, ref e); return; case Trade.Cv: Flattop(s, ref e); return; case Trade.Msl: Rocketeer(s, ref e); return; case Trade.Fire: Fire(s, ref e); return; }
        p.Tgt = e.Tgt; if (e.Tgt < 0) { Idle(s, ref e); return; } if (m.Job == Job.Light && Light(s, ref e)) return; Fight(s, ref e);
    }
    // 有目标了，按船的家什打
    void Fight(SeaShip s, ref View e) { switch (s.M.Trade) { case Trade.Sail: Broadside(s, ref e); break; case Trade.Row: Row(s, ref e); break; case Trade.Dd: if (Attack(s, ref e)) break; Turrets(s, ref e, s.M.Near); break; case Trade.Boat: if (!Attack(s, ref e)) Turrets(s, ref e, 1500); break; case Trade.Msl: Rocketeer(s, ref e); break; case Trade.Sub: Below(s, ref e); break; case Trade.Fire: Fire(s, ref e); break; default: Turrets(s, ref e, s.M.Near); break; } }

    // 眼前没有敌人：先捞水里的人，再向旗舰靠拢，再往敌人那边找
    void Idle(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; p.Tgt = -1; if ((e.Near < 0 || e.ND > MathF.Max(1500, 2 * s.K.CloseIn)) && Rescue(s)) return; var f = B.Fac[s.Own]; int g = f.Flag; float far = MathF.Max(900, .06f * B.R); if (g >= 0 && g != s.Id && B.Ships[g].Fights && B.Ships[g].Own == s.Own && s.To(B.Ships[g]) > far) { var l = B.Ships[g]; Go(ref p, Act.Loose, SeaM.Head(s.P.X, s.P.Z, l.P.X + l.Vel.X * 60, l.P.Z + l.Vel.Z * 60), .85f * m.Quick); return; }
        Where(s, out float x, out float z); if (SeaM.Dist(s.P.X, s.P.Z, x, z) < MathF.Max(500, .03f * B.R)) { x = -x + 1; z = -z + 1; } Go(ref p, Act.Loose, SeaM.Head(s.P.X, s.P.Z, x, z), .75f * m.Quick);
    }
    bool Rescue(SeaShip s)
    {
        if (B.Rafts.N == 0 || s.Str < .4f || s.Hands < 10) return false; float reach = s.K.Radio ? 4000 : 1500, best = reach; int at = -1; for (int i = 0; i < B.Rafts.N; i++) { ref var q = ref B.Rafts[i]; if (q.Men <= 0 || q.K == 2) continue; float d = SeaM.Dist(s.P.X, s.P.Z, q.P.X, q.P.Z) + (q.Fac != s.Own && B.Foe(q.Fac, s.Own) ? .4f * reach : 0); if (q.By >= 0 && q.By != s.Id) d += .25f * reach; if (d < best) { best = d; at = i; } }
        if (at < 0) return false; ref var w = ref B.Rafts[at]; float l = SeaM.Dist(s.P.X, s.P.Z, w.P.X, w.P.Z); foreach (int i in B.Fac[s.Own].Ships) { var o = B.Ships[i]; if (i != s.Id && o.Fights && _act[i] == Act.Loose && _tgt[i] < 0 && SeaM.Dist(o.P.X, o.P.Z, w.P.X, w.P.Z) < l - 1) return false; }
        Go(ref s.Plan, Act.Loose, SeaM.Head(s.P.X, s.P.Z, w.P.X, w.P.Z), l < 30 + .35f * s.H.L ? 0 : l < 60 + 2 * s.H.L ? 2.2f : MathF.Min(.8f * s.M.Quick, l / 25)); return true;
    }

    // ---- 舷侧炮的帆船：抢到它旁边，隔着贴近距离并排打；人多胆大就靠上去 ----
    void Broadside(SeaShip s, ref View e)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; if (Dare(s, B.Ships[e.Tgt], e.TD)) { Board(s, ref e); return; } if (RamTry(s, ref e)) return;
        if (!p.ByPlayer && e.TD > 600 && e.ND < 260 && e.Near != e.Tgt) { e.Tgt = e.Near; e.TD = e.ND; e.TC = e.NC; p.Tgt = e.Tgt; } var q = B.Ships[e.Tgt]; ref var c = ref e.TC; float gap = MathF.Max(m.Near, .5f * (s.H.B + q.H.B) + 8) * (s.H.L < 40 ? .8f : 1) + (s.K.N.Shy > 0 ? .4f * s.K.N.Shy : 0), sn = MathF.Sin(c.Dir), cs = MathF.Cos(c.Dir), dx = s.P.X - c.X, dz = s.P.Z - c.Z, lat = dx * cs - dz * sn, along = dx * sn + dz * cs, side = lat >= 0 ? 1 : -1;
        if (e.TD > 330 + gap)
        {
            float t = Math.Clamp(e.TD / MathF.Max(1, s.Way.V), 0, 420) * .75f, tx = c.X + sn * c.V * t, tz = c.Z + cs * c.V * t; if (along < 0 && MathF.Abs(lat) < 60 && c.V > .5f) { tx -= sn * (.5f * q.H.L + 45); tz -= cs * (.5f * q.H.L + 45); } else { tx += cs * side * (gap + 30) - sn * 20; tz += -sn * side * (gap + 30) - cs * 20; }
            Go(ref p, Act.Fight, SeaM.Head(s.P.X, s.P.Z, tx, tz), e.TD > 900 ? 99 : .8f * m.Quick); return;
        }
        float d = MathF.Abs(lat); bool same = MathF.Cos(M0.Wrap(c.Dir - s.P.Dir)) >= -.15f; float h = same ? c.Dir : M0.Wrap(c.Dir + C.PI), turn = MathF.Abs(along) > 90 ? .6f : Math.Clamp((d - gap) / 110, -.45f, 1) * .75f, left = same ? 1 : -1; // 靠过去是往目标那一侧转：同向时目标在右手（lat 为正），往右转角度变小
        float dir = M0.Wrap(h - side * left * turn), v = same ? Math.Clamp(.75f - along / 110, .1f, 1) * m.Quick : .7f * m.Quick; if (same && c.V > .5f) v = MathF.Min(v, c.V + MathF.Max(.4f, -along / 40)); if (c.V < .6f) v = d < gap * 1.5f && MathF.Abs(along) < .4f * q.H.L ? 0 : MathF.Min(v, 1.5f + e.TD / 90); if (same && MathF.Abs(along) > 90) dir = M0.Wrap(along > 0 ? h : h - side * left * Math.Clamp((d - gap) / 110, -.45f, 1) * .75f);
        Go(ref p, Act.Fight, dir, v);
    }

    // 敢不敢靠上去：两边白刃的力量，加上旁边帮手，乘上这国人爱不爱靠帮
    bool Dare(SeaShip s, SeaShip q, float d)
    {
        if (!s.K.Grapples || s.H.L > 26 && q.H.L < 14 || q.Under || s.M.Trade == Trade.Boat || s.Men.Fit < 12) return false; if (s.K.N.Shy > 0 && d > 60) return false; float k = B.Sys.Guns.BoardOdds(s, q), f = 0; foreach (int i in B.Fac[s.Own].Ships) if (i != s.Id && _tgt[i] == q.Id && B.Ships[i].Fights && B.Ships[i].To(q) < 260) f += B.Ships[i].Men.Fit; f /= MathF.Max(8, q.Men.Fit); float b = s.K.N.Board * s.K.N.Grab, need = s.Plan.Act == Act.Board && s.Plan.Tgt == q.Id ? .48f : .62f; return (k + .7f * f) * b > need && k > .5f || q.Men.Stress > .75f && k * b > .2f;
    }

    // ---- 蒸汽舰、战列舰：到了想打的距离，把火力最足的舷角对过去 ----
    // 蒸汽舷炮舰在到达交战距离前就要转向。按舵效滞后和转弯进距预留空间，领舰和脱离队列后都适用。
    // Best 是火力足够的最前射界，一直贴着这条边追会让目标穿过船首，近舷整排炮都开不了火。
    float FireAngle(SeaShip s, int target, in Contact c, float d, float dd, bool lead)
    {
        ref var m = ref s.M;
        if (m.Trade != Trade.Steam || !m.Beam)
            return lead ? LeadOff(d, dd) : Duel(d, dd, m.Best > 0 ? m.Best : .3f);
        var k = s.Keel;
        float speed = MathF.Max(0, s.Way.V), radius = B.Sys.Motion.TurnR(s, speed);
        float ahead = MathF.Max(0, MathF.Cos(s.Bearing(c.X, c.Z)));
        float advance = k.Lag * k.L + .5f * speed * k.RudMax / k.RudRate + radius;
        dd = MathF.Max(dd, MathF.Min(radius, .5f * s.Gun.Far));
        // 小艇的舷高还小于瞄具的角误差时，驶近横切一次，避免在打不准的距离上绕圈。
        if (c.Known > 0 && s.K.AimErr > 0)
        {
            var t = B.Ships[target];
            float range = MathF.Max(t.H.Fb, t.Gun.Tall) / s.K.AimErr;
            dd = MathF.Min(dd, MathF.Max(range, s.H.L + .5f * t.H.L));
        }
        if (d > dd) d = MathF.Max(dd, d - advance * ahead);
        return lead ? LeadOff(d, dd) : Duel(d, dd, .5f * C.PI);
    }

    void Turrets(SeaShip s, ref View e, float dd)
    {
        ref var p = ref s.Plan; ref var m = ref s.M; if (RamTry(s, ref e)) return; var q = B.Ships[e.Tgt]; if (s.M.Heft > 0 && !s.K.Radio) { if (s.T.Armour.Length > 0 && q.T.Armour.Length == 0) dd *= .75f; else if (q.M.Heft > 1.5f * m.Heft) dd *= 1.15f; } if (q.T.Small && dd > 2000) dd *= .6f; if (q.Str < .4f) dd *= .7f;
        float off = FireAngle(s, e.Tgt, e.TC, e.TD, dd, false), to = off < .3f ? Meet(s.P.X, s.P.Z, e.TC, m.Quick) : SeaM.Head(s.P.X, s.P.Z, e.TC.X, e.TC.Z), v = e.TD > 1.5f * dd ? 99 : e.TC.V < .8f && dd < 400 ? .55f * m.Quick : .85f * m.Quick; Go(ref p, Act.Fight, off < .1f ? to : Sided(s, to, off, e.TC, .35f, 90), v);
    }
    // 铁甲舰的撞角：近了、对着它、它横着或者慢，舰长一咬牙就撞
    bool RamTry(SeaShip s, ref View e)
    {
        ref var m = ref s.M; ref var p = ref s.Plan; if (s.T.RamK <= 0 || s.T.Prop < Prop.Steam || s.K.Radio) return false; var q = B.Ships[e.Tgt];
        if (m.Run) { if (B.Tick - m.RunAt > 1700 || m.HowOf != e.Tgt || s.BackTill > B.Tick) { m.Run = false; m.Rest = B.Tick + 2600; return false; } Go(ref p, Act.Ram, Meet(s.P.X, s.P.Z, e.TC, MathF.Max(2, s.Way.V)), 99); return true; }
        if (B.Tick < m.Rest || s.W.Engine < .6f || e.TD < 1.5f * s.H.L || e.TD > (m.Near > 600 ? 900 : 560) || q.H.L < 48 || MathF.Abs(s.Bearing(e.TC.X, e.TC.Z)) > 1.1f) return false; bool slow = e.TC.V < 2 || q.W.Engine < .3f; float cross = MathF.Abs(MathF.Sin(M0.Wrap(e.TC.Dir - SeaM.Head(s.P.X, s.P.Z, e.TC.X, e.TC.Z)))), k = s.K.N.Ram * (.25f + .75f * cross) * (slow ? 1.6f : 1) * (s.Str < .4f ? 3.5f : 1); if (m.Near > 600 && s.Str >= .4f && !slow) k *= .08f;
        if (!B.Rng(s.Id, Use.SeaMind, 1).P(MathF.Min(1, .032f * k * 2))) return false; m.Run = true; m.RunAt = B.Tick; m.HowOf = e.Tgt; Go(ref p, Act.Ram, Meet(s.P.X, s.P.Z, e.TC, MathF.Max(2, s.Way.V)), 99); return true;
    }
    // 巡洋舰和轻快船：不去惹大它一倍以上的主力，专找小的打；没有小的就守在旗舰前头
    bool Light(SeaShip s, ref View e)
    {
        ref var m = ref s.M; ref var p = ref s.Plan; if (!s.K.Radio || e.Big < 0 || B.Ships[e.Big].M.Heft < 2 * m.Heft || e.BD > 10500) { var f = B.Fac[s.Own]; if (s.K.Radio && e.ND > 13000 && f.Flag >= 0 && f.Flag != s.Id && B.Ships[f.Flag].Fights) { Stay(s, B.Ships[f.Flag], (m.Seat % 2 == 0 ? 1 : -1) * (900 + m.Seat / 2 * 500), 2600); return true; } return false; }
        float to = SeaM.Head(s.P.X, s.P.Z, e.BC.X, e.BC.Z); Go(ref p, Act.Fight, Sided(s, to, Duel(e.BD, 11500, MathF.Max(1.2f, m.Best)), e.BC, .35f, 90), .95f * m.Quick); return true;
    }
}
