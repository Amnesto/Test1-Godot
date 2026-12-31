using System;

namespace Era.Sim;

public sealed partial class BigBrain
{
    // 与 Bodies.Under 的正面冲撞速度界限一致。只在部分车被挡住、其余车仍有冲势时延后补位。
    bool SplitByImpact()
    {
        bool blocked = false, moving = false;
        for (int i = U.O; i < U.O + U.N0; i++)
        {
            if (B.M.Alive[i] != 1) continue;
            if (B.M.V[i] <= 2) blocked = true; else moving = true;
            if (blocked && moving) return true;
        }
        return false;
    }

    public override void OnLoss(in Loss l)
    {
        if (U.State == UState.Ok)
            U.Dm(l.By is Cause.Ball or Cause.Blast or Cause.Frag ? Why.Gun : l.By == Cause.Melee ? Why.Melee : Why.Cas,
                100 * _p.CasK / U.N0 * (U.GenNear ? .72f : 1));
        U.Recent += 100f / U.N0;
        // 穿阵途中有车折损，邻车守住自己的通道，冲出去以后再补空位。
        if (U.N > 0 && _through > B.T && (_gaps || SplitByImpact())) _gaps = true;
        else if (U.N > 0) Layout(U.Files);
    }

    public override void OnHurt(int i, Outcome o, Cause cause)
    {
        var m = B.M; if (o != Outcome.Wounded || m.Alive[i] != 1) return;
        ref var a = ref _men[i - U.O];
        float damage = MathF.Max(0, a.Hp - m.Hp[i]), lost = 1 - m.Hp[i]; a.Hp = m.Hp[i];
        U.Recent += .4f; U.LastHit = B.T;
        U.Dm(cause == Cause.Melee ? Why.Melee : Why.Cas, damage * 36 / U.N0);
        if (!_ele || lost <= .38f || damage <= 0) return;
        // 物理层已经扣过按比例计的伤口。换算到原版伤害单位只用于惊慌概率。
        var r = B.Rng(i, Use.Morale, (int)(lost * 1000));
        if (!r.P(damage * K.Hp * (cause == Cause.Arrow ? .085f : .05f) * lost * (1.35f - U.Morale / 130))) return;
        float away = Home(i); int j = m.Foe[i];
        if (j >= 0 && m.Here(j))
        {
            float h = MathF.Atan2(m.X[i] - m.X[j], m.Z[i] - m.Z[j]);
            away = h + M0.Wrap(away - h) * r.R(.25f, .75f);
        }
        a.MadT = B.T; a.Heading = away + r.R(-.55f, .55f); a.Release = a.Hit = 0;
        m.Alive[i] = 2; m.Aim[i] = m.Foe[i] = -1; U.N--; U.Dm(Why.Mad, 48.4f / U.N0);
        if (U.N == 0) U.State = UState.Gone; else Layout(U.Files);
        B.Say(new Ev { T = EvT.Trumpet, A = U.Id, B = i, Fac = U.Fac, P = new(m.X[i], m.Y[i], m.Z[i]) });
        B.Say(new Ev { T = EvT.Msg, A = U.Id, Fac = U.Fac, S = $"{U.Name} 的战象受惊发狂！" });
    }

    public override void OnBreakFriend(Unit f) => U.Dm(Why.Rout, 5.5f);
    public override void OnGeneralDead(Unit g) => U.Dm(Why.Gen, 14);
    public override void OnPress(float v, bool heavy, float fromX, float fromZ, int byUnit)
    {
        U.Sup = MathF.Min(110, U.Sup + v * _p.SupK);
        if (heavy) U.Shock = MathF.Min(120, U.Shock + v * .6f);
    }

    void Break()
    {
        Stop(); U.State = UState.Rout; U.Run = true; U.Morale = MathF.Max(0, U.Morale);
        U.RoutT = U.Engaged = 0; U.Tgt = null; U.CanFire = false;
        foreach (var f in B.Units)
            if (f.Fights && !B.Foe(U, f) && M0.Hyp(f.X - U.X, f.Z - U.Z) < 100) f.Brain.OnBreakFriend(U);
        B.Say(new Ev { T = EvT.Break, A = U.Id, Fac = U.Fac, P = new(U.X, B.L.Y(U.X, U.Z), U.Z) });
        if (_ele) { var home = B.Fac[U.Fac]; _flee = B.Nav.Flee(_nav, home.HomeX, home.HomeZ); }
    }

    float Home(int i)
    {
        var home = B.Fac[U.Fac];
        return MathF.Atan2(home.HomeX - B.M.X[i], home.HomeZ - B.M.Z[i]);
    }

    bool Off(int i)
    {
        var m = B.M; if (MathF.Max(MathF.Abs(m.X[i]), MathF.Abs(m.Z[i])) <= B.Half + 40) return false;
        m.Alive[i] = 0; m.St[i] = Do.Off; m.V[i] = 0; return true;
    }

    void Flee()
    {
        // 驭手也要绕开敌阵，否则已经冲出两翼的车会原路撞回去。
        if (!_ele) _flee = B.FormF.Flee(U);
        U.RoutT += C.DT; float x = 0, z = 0; var m = B.M;
        for (int i = U.O; i < U.O + U.N0; i++)
        {
            if (m.Alive[i] != 1) continue;
            if (Off(i)) { U.N--; continue; }
            x += m.X[i]; z += m.Z[i];
        }
        if (U.N < 1) { U.State = UState.Gone; return; }
        U.X = x / U.N; U.Z = z / U.N; U.Speed = Top; U.Still = 0;
        foreach (var c in U.Near) if (c.D < 150 && c.E.Fights && B.Foe(U, c.E)) return;
        U.Morale = MathF.Min(U.MoraleMax, U.Morale + C.DT * 1.5f);
        if (U.RoutT <= 14 || U.N <= U.N0 * .34f || U.Morale < 30 || U.Rallied >= 2) return;
        U.State = UState.Ok; U.Rallied++; U.Dir = B.Fac[U.Fac].HomeDir; Stop(); Layout(_files);
        B.Say(new Ev { T = EvT.Rally, A = U.Id, Fac = U.Fac, P = new(U.X, B.L.Y(U.X, U.Z), U.Z) });
    }

    bool Friends(int i)
    {
        var m = B.M;
        foreach (int j in B.Grid.Around(m.X[i], m.Z[i], 16))
        {
            var e = B.Units[m.Un[j]];
            if (m.Alive[j] == 1 && e.Big == BigK.No && !B.Foe(U, e) && M0.Hyp(m.Px[j] - m.X[i], m.Pz[j] - m.Z[i]) < 16) return true;
        }
        return false;
    }

    void ISystem.Start() { }
    void ISystem.Think() { }
    void ISystem.After() { }
    void ISystem.Move()
    {
        var m = B.M;
        for (int i = U.O; i < U.O + U.N0; i++)
        {
            if (m.Alive[i] != 2 || Off(i)) continue;
            ref var a = ref _men[i - U.O]; float age = B.T - a.MadT;
            if (K.Chis && age > 5 && B.Rng(i, Use.Crew).P(M0.P20(.012f)) && Friends(i))
            {
                B.Say(new Ev { T = EvT.Msg, A = U.Id, Fac = U.Fac, S = $"{U.Name} 的驭手钉死了发狂的战象" });
                B.Hurt(i, Outcome.Dead, Cause.Forced, -1, -1, 255, m.X[i], m.Z[i]); continue;
            }
            a.Heading += MathF.Sin(.8f * B.T + m.Rnd[i] * 60) * .55f * C.DT;
            if (age > 34)
            {
                float edge = MathF.Abs(m.X[i]) > MathF.Abs(m.Z[i]) ? MathF.CopySign(C.PI * .5f, m.X[i]) : m.Z[i] > 0 ? 0 : C.PI;
                a.Heading = M0.To(a.Heading, edge, .8f * C.DT);
            }
            Drive(i, a.Heading, age > 34 ? 3 : 4.6f, 99, false);
        }
    }
    void ISystem.Act()
    {
        for (int i = U.O; i < U.O + U.N0; i++)
            if (B.M.Alive[i] == 2 && !B.M.Stunned(i, B.T)) Elephant(i, -1, true);
    }
}
