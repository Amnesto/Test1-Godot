using System;
using System.Numerics;

namespace Era.Sim;

public sealed partial class BatteryBrain
{
    WeaponDef Round(Unit e, float d, bool wall, ref Rand r)
    {
        if (Fit.Mg) return Fit.Main;
        if (!wall && e?.Veh == null && d < Fit.CanR && Fit[Rd.Can] != null) return Fit[Rd.Can];
        // 炮型共用，随队带的弹不一定一样。按带弹比例抽，在合用的弹里偏向效果好的。
        float Weight(Rd rd, float mix)
        {
            var w = Fit[rd];
            if (w == null || mix <= 0 || wall && rd == Rd.Shr) return 0;
            if (e == null) return mix;
            float effect = B.Phys.ExpectN(w, e, d);
            return mix * (.5f + MathF.Min(2, effect));
        }
        var m = K.Mix;
        float ball = Weight(Rd.Ball, m.ball), shell = Weight(Rd.Shell, m.shell),
              shr = Weight(Rd.Shr, m.shr), he = Weight(Rd.He, m.he);
        float total = ball + shell + shr + he;
        if (total == 0) return Fit.Main;
        float q = total * r.F();
        return q < ball ? Fit[Rd.Ball] : q < ball + shell ? Fit[Rd.Shell] :
               q < ball + shell + shr ? Fit[Rd.Shr] : Fit[Rd.He];
    }

    Vector3 Ground(in Order o, ref Rand r)
    {
        if (o.House >= 0)
        {
            var h = B.L.D.Houses[o.House];
            h.World(r.Tri() * h.W * .45f, r.Tri() * h.D * .45f, out float hx, out float hz);
            return new(hx, h.By + h.H * r.R(.2f, .8f), hz);
        }
        if (o.Fort >= 0)
        {
            var f = B.L.D.Forts[o.Fort];
            float fx = f.X + r.Tri() * f.W * .45f, fz = f.Z + r.Tri() * f.D * .45f;
            return new(fx, B.L.Y(fx, fz) + 1.8f, fz);
        }
        float a = r.F() * C.TAU, l = MathF.Sqrt(r.F()) * Math.Clamp(o.R, 0, 40);
        float x = o.X + l * MathF.Sin(a), z = o.Z + l * MathF.Cos(a);
        return new(x, B.L.Y(x, z) + .4f, z);
    }

    // 瞄准一个兵，直到开火或他离开。加特林等每发换一个人，扫过队列。
    bool AimPoint(Detail a, GunPiece g, Unit e, ref Rand r, out Vector3 to)
    {
        if (e == null) { to = a.Point; return true; }
        if (e.Veh is { } v) { to = v.Pos + new Vector3(0, v.Hh, 0); return true; }
        int i = a.Target;
        if (i < 0 || M.Un[i] != e.Id || !M.Here(i))
        {
            int start = r.I(e.N0);
            i = -1;
            for (int t = 0; t < e.N0; t++)
            {
                int j = e.O + (start + t) % e.N0;
                if (M.Alive[j] != 1 || !M.Here(j)) continue;
                if (U.Edge && (M0.Hyp(M.X[j] - g.X, M.Z[j] - g.Z) > K.Range ||
                    MathF.Abs(M0.Wrap(MathF.Atan2(M.X[j] - U.X, M.Z[j] - U.Z) - U.Dir)) > HalfArc)) continue;
                if (a.Remaining > 0 && MathF.Abs(M0.Wrap(MathF.Atan2(M.X[j] - g.X, M.Z[j] - g.Z) - g.Dir)) > .09f) continue;
                i = j;
                break;
            }
            if (i < 0) { to = default; return false; }
            a.Target = i;
        }
        to = new(M.X[i], M.Y[i] + (e.Big == BigK.Elephant ? 1.65f : e.Horse ? 1.3f : .9f), M.Z[i]);
        return true;
    }

    bool Pals(Vector3 at, float radius)
    {
        foreach (int i in B.Grid.Around(at.X, at.Z, radius))
            if (M.Alive[i] == 1 && !B.Foe(U, B.Units[M.Un[i]]) && M0.Hyp(M.Px[i] - at.X, M.Pz[i] - at.Z) < radius) return true;
        return false;
    }

    public override void Act()
    {
        if (!U.Fights) return;
        if (U.Engaged > 0 && KP.Melee >= 0) Defend();
        for (int j = 0; j < _crew.Length; j++)
        {
            var g = U.Guns[j];
            var a = _crew[j];
            float t = B.T - g.T0;
            if (!Fit.Mg) g.Roll = g.Moving ? 0 : .9f * (M0.Ss(0, .49f, t) - M0.Ss(.95f, 1.95f, t));
            if (g.Dead || !g.Set || g.Limbered || g.Moving || a.Hands == 0 || U.Speed > .15f || U.Engaged > 0)
            { g.Burst = a.Remaining = 0; a.Target = -1; continue; }
            g.Tm = MathF.Max(0, g.Tm - C.DT * (.35f + .65f * MathF.Min(1, a.Hands / 5f)) * (1 - .25f * U.Fat));
            bool burst = a.Remaining > 0;
            // 同一刻前一门可能刚用掉最后一发，已开火的机枪可以打完这轮。
            if (!U.CanFire || !burst && U.Ammo <= 0)
            { g.Burst = a.Remaining = 0; a.Target = -1; continue; }
            if (burst && B.T < a.Next) continue;
            var e = U.Tgt;
            var r = B.Rng(U.Id, Use.Fire, j);
            if (_area && a.Target != -2) { a.Point = Ground(U.Order, ref r); a.Target = -2; }
            if (!AimPoint(a, g, e, ref r, out var to)) { a.Target = -1; g.Burst = a.Remaining = 0; continue; }
            float angle = MathF.Atan2(to.X - g.X, to.Z - g.Z);
            g.Dir = M0.Wrap(M0.To(g.Dir, angle, .45f * C.DT));
            if (g.Tm > 0 && !burst || MathF.Abs(M0.Wrap(angle - g.Dir)) > (burst ? .1f : .06f)) continue;
            if (!Shoot(j, a, g, e, to, angle, ref r))
            { a.Target = -1; g.Burst = a.Remaining = 0; g.Tm = MathF.Max(.5f, g.Tm); }
        }
        _burst = Fit.Mg && Array.Exists(_crew, a => a.Remaining > 0);
    }

    // 敌人冲到炮位时停装，用随身短兵器自卫。是否够得着、能不能破甲交给近战结算。
    void Defend()
    {
        for (int i = U.O; i < U.O + U.N0; i++)
        {
            if (M.Alive[i] != 1 || M.Stunned(i, B.T) || M.Fl[i] > 0 || (M.Sw[i] -= C.DT) > 0) continue;
            float d = B.Ph.Melees[KP.Melee].Reach + .2f;
            int foe = -1;
            foreach (int j in B.Grid.Around(M.X[i], M.Z[i], d + 2))
            {
                var e = B.Units[M.Un[j]];
                if (!M.Here(j) || !B.Foe(U, e) || e.Veh != null || M.In[j] >= 0) continue;
                float dist = M0.Hyp(M.X[i] - M.X[j], M.Z[i] - M.Z[j]) - (e.Big != BigK.No ? 1.6f : e.Horse ? .45f : 0);
                if (dist < d) { foe = j; d = dist; }
            }
            if (foe < 0) continue;
            M.Sw[i] = B.Rng(i, Use.Melee, 1).R(1.35f, 2.05f);
            M.HitT[i] = B.T;
            M.Set(i, Do.Melee, B.T);
            U.Out.Blows.Add(new Blow { Man = i, Foe = foe, FoeUnit = -1, Mel = KP.Melee,
                Skill = KP.SkA / MathF.Max(.05f, B.Ph.Of(B.Units[M.Un[foe]].K).SkD) });
        }
    }

    bool Shoot(int j, Detail a, GunPiece g, Unit e, Vector3 to, float angle, ref Rand r)
    {
        bool wall = e == null ? U.Order.House >= 0 || U.Order.Fort >= 0 : e.Form == Form.Garrison || a.Target >= 0 && M.In[a.Target] >= 0;
        float d = M0.Hyp(to.X - g.X, to.Z - g.Z);
        if (d < MathF.Max(4, K.Near) || d > K.Range * 1.02f) return false;
        var w = Round(e, d, wall, ref r);
        var ammo = w.Ammo;
        bool can = w == Fit[Rd.Can], shr = w == Fit[Rd.Shr], high = w.High;
        var (s, c) = MathF.SinCos(angle);
        var from = new Vector3(g.X + s * w.MuzzleF, g.Y + w.MuzzleY, g.Z + c * w.MuzzleF);
        if (!high && !wall && !B.L.LosY(from.X, from.Z, from.Y, to.X, to.Z, to.Y + .6f)) return false;
        if (!high && !B.Phys.Clear(a.Gunner, from, to, can ? .085f : .016f, MathF.Min(100, d))) return false;
        if (ammo.Burst >= 0 && !can && Pals(to, MathF.Max(5, K.R))) return false;

        // 估距只影响这一次的瞄点，不改初速、阻力或弹丸威力。
        float skill = KP.SaK * (1 + .008f * U.Sup + .25f * U.Fat);
        float error = w.Er * d * skill * r.Gauss();
        // 定时榴霰弹在队列前上方开花。远处按落角和射程给子弹留足展开距离。
        float ahead = shr ? Math.Clamp(d * .07f, 13, 32) : 0;
        error -= ahead;
        to.X += s * error;
        to.Z += c * error;
        if (shr)
        {
            B.Phys.At(ammo, d, out _, out float slope, out _);
            to.Y = B.L.Y(to.X, to.Z) + MathF.Max(5, 1 + ahead * slope);
        }
        else if (!wall && ammo.Burst >= 0 && !can && e?.Veh == null) to.Y = B.L.Y(to.X, to.Z) + .15f;
        Vector3 lead = e == null ? default : new Vector3(e.X - e.Px, 0, e.Z - e.Pz) / C.DT;
        if (lead.LengthSquared() > 2500) lead = default;
        if (!B.Phys.Aim(ammo, from, to, lead, high, out var v, out float tof)) return false;
        bool dud = false;
        float fuse = 0;
        if (!can && ammo.Burst >= 0)
        {
            dud = r.P(K.Dud);
            if (!dud && r.P(K.Tf))
            {
                dud = r.P(.5f);
                if (!dud) fuse = MathF.Max(.1f, tof * (1 - r.R(18, 78) / d));
            }
            else if (!dud && ammo.Fuze == 3) fuse = MathF.Max(.1f, tof * (1 + r.Tri() * 1.6f * K.Fe / d));
        }
        float sa = (Fit.Mg || can) && !r.P(w.Pa * KP.PaK) ? w.Su : w.Sa * skill;
        float sd = MathF.Sqrt(w.Sm * w.Sm + sa * sa);
        float yaw = MathF.Atan2(v.X, v.Z) + r.Gauss() * sd, pitch = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)) + r.Gauss() * sd;
        var (sn, cs) = MathF.SinCos(pitch);
        v = new Vector3(MathF.Sin(yaw) * cs, sn, MathF.Cos(yaw) * cs) * v.Length();
        U.Out.Shots.Add(new Shot { P = from, V = v, Ammo = (short)ammo.Id, Man = Fit.Mg ? a.Gunner : -1,
            Un = U.Id, Tgt = e?.Id ?? -1, Fac = U.Fac, SkipVeh = -1, SkipBox = -1, Fuse = fuse, Dud = dud });
        U.ShotT = M.ShotT[a.Gunner] = B.T;
        g.Pitch = pitch;
        a.Target = -1;
        if (a.Remaining == 0)
        {
            g.T0 = B.T;
            // 机枪的 Cycle 已含本轮点射。每门独立供弹，打完 MagN 轮才另外换弹。
            if (Fit.Mg)
            {
                g.Tm = w.Cycle;
                if (++a.InMag >= w.MagN) { a.InMag = 0; g.Tm += w.Reload * KP.ReloadK; }
                a.Remaining = w.Per;
                a.Next = B.T;
            }
            else g.Tm = K.Reload * KP.ReloadK * r.R(.85f, 1.15f);
            U.Ammo = MathF.Max(0, U.Ammo - (Fit.Mg ? .5f : 1) / _crew.Length);
            U.Spent = U.Ammo <= 0;
            U.Out.Evs.Add(new Ev { T = Fit.Mg ? EvT.Shot : EvT.Gun, A = U.Id, B = Fit.Mg ? a.Gunner : j,
                C = ammo.Id, Fac = U.Fac, P = from, V = v, S = can ? "can" : null,
                F = can ? B.Ph.Bursts[ammo.Burst].BallN : Fit.Mg ? w.Per : ammo.DRef,
                G = Fit.Mg ? w.Cycle / w.Per : high ? tof : 0 });
        }
        if (Fit.Mg) { g.Burst = --a.Remaining; a.Next += w.Cycle / w.Per; }
        return true;
    }
}
