using System;
using System.Numerics;

namespace Era.Sim;

public sealed partial class BigBrain
{
    void ChooseTarget()
    {
        var u = U; u.Tgt = null; u.TgtD = 0;
        if (!Shoots || !u.Will && u.Order.T != Ord.Attack) return;
        float best = float.NegativeInfinity;
        foreach (var c in u.Near)
        {
            var e = c.E; if (!c.L || !e.Here || e.Air != null || c.D > K.Range + e.Hd || !B.Foe(u, e)) continue;
            if ((_ele || u.Still >= 1) && MathF.Abs(M0.Wrap(MathF.Atan2(e.X - u.X, e.Z - u.Z) - u.Dir)) > 1.35f) continue;
            if (e.Veh != null && B.Phys.Expect(_weapon, e, c.D) < .001f) continue;
            float score = -c.D + (e.Big != BigK.No || e.Horse ? 25 : 0) + (e.Id == u.Order.Target ? 90 : 0) - (e.State == UState.Rout ? 70 : 0);
            if (score > best) { best = score; u.Tgt = e; u.TgtD = c.D; }
        }
    }

    public override void Act()
    {
        var m = B.M; var u = U; if (u.State != UState.Ok) return;
        bool engaged = false;
        for (int i = u.O; i < u.O + u.N0; i++)
        {
            if (m.Alive[i] != 1 || m.Stunned(i, B.T)) continue;
            int j = m.Foe[i]; if (j >= 0 && !m.Here(j)) j = -1;
            if (_ele) Elephant(i, j, false);
            if (j < 0 || M0.Hyp(m.X[i] - m.X[j], m.Z[i] - m.Z[j]) > (_ele ? 4.6f : 3.4f)) continue;
            engaged = true;
            ref var a = ref _men[i - u.O];
            if (K.CrewAtk <= 0 || B.T < a.Crew) continue;
            a.Crew = B.T + 1.1f + B.Rng(i, Use.Crew, 1).F() * .8f;
            short mel = _ele ? (short)B.Ph.MeleeBy["spH"].Id : _p.Melee;
            if (!_ele && u.Charge && !K.Scy && _p.Melee2 >= 0) mel = _p.Melee2;
            Strike(i, j, mel, K.CrewAtk);
            if (!_ele) m.HitT[i] = B.T;
        }
        u.Engaged = engaged ? Math.Clamp(u.Engaged + C.DT * .5f, 1, 3) : MathF.Max(0, u.Engaged - C.DT * .7f);
        u.CanFire = u.Tgt != null && u.Tgt.Here && u.Engaged <= 0 && (_ele ? u.Speed < 2.3f && (!u.Charge || u.Speed < 1.8f) : !u.Charge);
        int left = 0;
        for (int i = u.O; i < u.O + u.N0; i++)
        {
            if (m.Alive[i] != 1) continue;
            ref var a = ref _men[i - u.O];
            if (!u.CanFire || m.Stunned(i, B.T) || K.Jn > 0 && m.Mag[i] <= 0 || u.Ammo <= 0)
            { a.Release = 0; m.Load[i] = 0; m.Aim[i] = -1; }
            else
            {
                if (m.Aim[i] >= 0 && (!m.Here(m.Aim[i]) || m.Un[m.Aim[i]] != u.Tgt.Id)) m.Aim[i] = -1;
                if (a.Release <= 0) a.Release = B.T + K.Rel + m.Rnd[i] * K.Reload * .8f;
                m.Tm[i] = a.Release - B.T; m.Load[i] = (byte)(m.Tm[i] < K.Rel ? 1 : 0);
                if (B.T >= a.Release)
                {
                    a.Release += K.Reload * _p.ReloadK;
                    for (int n = 0; n < Math.Max(1, (int)K.Nsh) && u.Ammo > 0 && (K.Jn <= 0 || m.Mag[i] > 0); n++)
                        if (Loose(i, u.Tgt, n))
                        {
                            m.ShotT[i] = u.ShotT = B.T;
                            if (K.Jn > 0) m.Mag[i]--; else u.Ammo = MathF.Max(0, u.Ammo - 1f / u.N0);
                        }
                }
            }
            left += m.Mag[i];
        }
        if (K.Jn > 0) u.Ammo = (float)left / Math.Max(1, u.N);
        if (u.Ammo <= 0) { u.Spent = true; u.CanFire = false; }
    }

    bool Loose(int i, Unit e, int n)
    {
        var m = B.M; var r = B.Rng(i, Use.Fire, 3 + n); var w = _weapon;
        Vector3 p = new(m.X[i], m.Y[i] + w.MuzzleY, m.Z[i]), q, vel = default;
        if (e.Veh is { } v) q = new(v.X, v.Y + v.Hh, v.Z);
        else
        {
            int k = (int)(r.F() * e.N0), j = -1;
            for (int l = 0; l < e.N0; l++)
            {
                int t = e.O + (k + l) % e.N0;
                if (m.Alive[t] == 1 && m.Here(t) && M0.Hyp(m.X[t] - p.X, m.Z[t] - p.Z) <= K.Range) { j = t; break; }
            }
            if (j < 0) return false;
            m.Aim[i] = j;
            float up = e.Big != BigK.No ? 2 : e.Horse ? 1.5f : m.Sta[j] == Pose.Prone ? .2f : m.Sta[j] == Pose.Crouch ? .7f : 1.1f;
            q = new(m.X[j], m.Y[j] + up, m.Z[j]); vel = new(m.Vx[j], 0, m.Vz[j]);
        }
        float er = w.Er * r.Gauss(); q.X += (q.X - p.X) * er; q.Z += (q.Z - p.Z) * er;
        if (Vector3.DistanceSquared(p, q) < .5f || !B.Phys.Clear(i, p, q, .02f, 6) ||
            !B.Phys.Aim(w.Ammo, p, q, vel, false, out var shot, out _) || shot.LengthSquared() < .01f) return false;
        bool steady = r.P(w.Pa * _p.PaK * (1 - .35f * U.Fat) * (1 - .75f * M0.Clamp01(U.Sup / 100)) * (m.V[i] > 1 && w.WalkF > 0 ? w.WalkF : 1));
        float sd = steady ? w.Sa * _p.SaK : w.Su > 0 ? w.Su : .13f; sd = M0.Hyp(sd, w.Sm);
        float len = shot.Length(), hd = MathF.Atan2(shot.X, shot.Z) + sd * r.Gauss();
        float el = MathF.Asin(Math.Clamp(shot.Y / len, -1, 1)) + sd * r.Gauss() + (steady ? 0 : .05f);
        var (s, c) = MathF.SinCos(el); shot = new Vector3(MathF.Sin(hd) * c, s, MathF.Cos(hd) * c) * len;
        U.Out.Shots.Add(new Shot { P = p, V = shot, Ammo = (short)w.Ammo.Id, Man = i, Un = U.Id, Tgt = e.Id, Fac = U.Fac, SkipBox = -1, SkipVeh = -1 });
        U.Out.Evs.Add(new Ev { T = K.Jn > 0 ? EvT.Throw : EvT.Arrow, A = U.Id, B = i, C = w.Ammo.Id, Fac = U.Fac, P = p, V = shot });
        return true;
    }

    void Strike(int i, int j, short mel, float power)
    {
        var m = B.M; var e = B.Units[m.Un[j]];
        float skill = power / MathF.Max(.05f, B.Ph.Of(e.K).SkD) / MathF.Max(.05f, B.Phys.LandChance(mel));
        U.Out.Blows.Add(new Blow { Man = i, Foe = j, FoeUnit = e.Id, Mel = mel, Skill = skill, VClose = m.V[i] });
    }

    void Elephant(int i, int j, bool mad)
    {
        var m = B.M; ref var a = ref _men[i - U.O]; var (s, c) = MathF.SinCos(m.Dir[i]);
        m.Sw[i] -= C.DT;
        if (a.Hit > 0 && B.T >= a.Hit)
        {
            a.Hit = 0; float l = a.Stomp ? 2.1f : 3.1f, r = a.Stomp ? 1.7f : 2.1f;
            float x = m.X[i] + l * s, z = m.Z[i] + l * c; int count = a.Stomp ? 2 : 3;
            foreach (int k in B.Grid.Around(x, z, r + 1))
            {
                if (i == k || !m.Here(k) || m.In[k] >= 0 || M0.Hyp(x - m.X[k], z - m.Z[k]) > r) continue;
                var e = B.Units[m.Un[k]]; if (!mad && m.Alive[k] != 2 && !B.Foe(U, e)) continue;
                Strike(i, k, a.Stomp ? _p.Melee : _p.Melee2, (e.Big != BigK.No ? .85f : .8f) * (e.Form == Form.Skirm ? .4f : 1) * (e.Pike && !mad ? .45f : 1));
                if (--count == 0 || e.Big != BigK.No) break;
            }
        }
        if (m.Sw[i] > 0 || m.V[i] > 2.6f) return;
        if (mad) foreach (int k in B.Grid.Around(m.X[i], m.Z[i], 6))
            if (i != k && m.Here(k) && M0.Hyp(m.X[k] - m.X[i] - 2.8f * s, m.Z[k] - m.Z[i] - 2.8f * c) < 2.3f) { j = k; break; }
        if (j < 0) return;
        float dx = m.X[j] - m.X[i], dz = m.Z[j] - m.Z[i], d = M0.Hyp(dx, dz);
        if (d > (B.Units[m.Un[j]].Big != BigK.No ? 6 : 4.7f) || MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - m.Dir[i])) >= 1) return;
        var rand = B.Rng(i, Use.Melee, 6); a.Stomp = d < 3.1f && (m.Rnd[i] * 7.7f % 1 + rand.F()) > 1;
        m.HitT[i] = a.Hit = B.T + (a.Stomp ? .8f : .55f); m.Sw[i] = (a.Stomp ? 2.1f : 1.75f) + .9f * rand.F();
        m.St[i] = Do.Melee; m.T0[i] = B.T;
    }
}
