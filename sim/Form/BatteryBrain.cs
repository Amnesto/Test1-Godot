using System;
using System.Numerics;

namespace Era.Sim;

// 旧式炮连。每六个人守一门炮，队尾不足六人也有自己的炮。
// Tm 是以满员炮班折算的剩余装填秒数。被震晕的人醒来后能接着干。
public sealed partial class BatteryBrain : Brain, ISystem
{
    sealed class Detail
    {
        public int Hands, Gunner, Remaining, InMag, Target = -1, Captor = -1;
        public float Next;
        public Vector3 Point;
    }
    readonly Kind K;
    readonly Men M;
    readonly Fit Fit;
    readonly KindPhys KP;
    readonly Detail[] _crew;
    bool _scan = true, _area, _burst;
    float _lastMorale, _lastBlast = -10;

    public BatteryBrain(Battle b, Unit u) : base(b, u)
    {
        K = u.K;
        M = b.M;
        KP = b.Ph.Of(K);
        Fit = b.Ph.GunOf(K);
        _lastMorale = u.Morale;
        u.Form = Form.Battery;
        u.Guns = new GunPiece[(u.N0 + 5) / 6];
        _crew = new Detail[u.Guns.Length];
        for (int j = 0; j < u.Guns.Length; j++)
        {
            _crew[j] = new Detail();
            u.Guns[j] = new GunPiece { Model = K.GunKey, Crew = Math.Min(6, u.N0 - j * 6),
                Tm = b.Rng(u.Id, Use.Crew, 100 + j).R(4, 12), Dir = u.Dir };
        }
        b.Systems.Add(this); // 炮手全倒下后仍要检查阵地有没有被占
    }

    bool Valid(Unit e) => e.Here && e.RideIn < 0 && e.Cls != Cls.Air && e.Veh?.Dead != true && B.Foe(U, e);

    public override bool Cmd(in Order o)
    {
        _scan = true;
        if (o.T == Ord.Attack)
        {
            if ((uint)o.Target >= B.Units.Count || !Valid(B.Units[o.Target])) return false;
        }
        else if (o.T == Ord.Bomb)
        {
            if (U.Ammo <= 0 || o.House >= B.L.Houses.Length || o.Fort >= B.L.Forts.Length ||
                !float.IsFinite(o.X + o.Z + o.R)) return false;
            foreach (var a in _crew) a.Target = -1;
        }
        else return MoveOrder(o);
        U.Order = o;
        if (o.T == Ord.Bomb && o.House >= 0)
        {
            var h = B.L.D.Houses[o.House]; U.Order.X = h.X; U.Order.Z = h.Z;
        }
        else if (o.T == Ord.Bomb && o.Fort >= 0)
        {
            var f = B.L.D.Forts[o.Fort]; U.Order.X = f.X; U.Order.Z = f.Z;
        }
        U.Run = o.Run;
        return true;
    }

    void Task()
    {
        var o = U.Order;
        if (o.T is not (Ord.Bomb or Ord.Attack)) return;
        var e = o.T == Ord.Attack ? B.Units[o.Target] : null;
        if (U.Ammo <= 0 && !_burst || e != null && (!Valid(e) || B.Sight.Known(U.Fac, e) > 8) ||
            o.House >= 0 && B.L.Razed(o.House) || o.Fort >= 0 && B.L.Forts[o.Fort]?.Ruin > .97f)
        {
            MoveOrder(Order.Of(Ord.Halt));
            return;
        }
        float x = e?.X ?? o.X, z = e?.Z ?? o.Z, d = M0.Hyp(x - U.X, z - U.Z);
        if (d > K.Range || Travelling && d > .94f * K.Range)
        {
            float t = .86f * K.Range / d;
            Travel(x + (U.X - x) * t, z + (U.Z - z) * t);
        }
        else if (Travelling) Halt();
    }

    // 选敌时先避开被友军整队遮住的方向。开火前各炮还要用 Clear 逐人检查炮口。
    bool Screened(float x, float z, float d)
    {
        if (K.Lob || d < 10) return false;
        float sx = (x - U.X) / d, sz = (z - U.Z) / d;
        float y = B.L.Y(U.X, U.Z) + 1.2f, slope = (B.L.Y(x, z) + 1 - y) / d;
        foreach (var f in B.Units)
        {
            if (f == U || !f.Here || f.RideIn >= 0 || f.Form == Form.Garrison || f.Cls == Cls.Air || B.Foe(U, f)) continue;
            float rx = f.X - U.X, rz = f.Z - U.Z, t = rx * sx + rz * sz;
            if (t < 6 || t > d - 4 || MathF.Abs(rx * sz - rz * sx) > f.Hw * .75f + 2) continue;
            if (y + t * slope <= B.L.Y(f.X, f.Z) + 3.4f) return true;
        }
        return false;
    }

    const float HalfArc = .62f;
    void Targets()
    {
        Unit best = null;
        bool edge = false;
        float score = float.NegativeInfinity, dist = 0;
        var o = U.Order;
        bool bomb = o.T == Ord.Bomb;
        void Try(Unit e)
        {
            if (!Valid(e)) return;
            float x = e.X - U.X, z = e.Z - U.Z, d = M0.Hyp(x, z);
            if (d < K.Near || bomb && (d > 130 || !e.Fights || e.Form == Form.Garrison)) return;
            bool ordered = o.T == Ord.Attack && o.Target == e.Id;
            int arc = ordered && d <= K.Range ? 2 : FormBrain.FireArc(U, e, d, HalfArc, K.Range);
            if (arc == 0) return;
            float s = e.Form switch { Form.Column => 160, Form.Square => 190, Form.Garrison => K.Lob ? 150 : -150, _ => 80 };
            s += -.35f * d + (d < 190 ? 160 : 0) - (e.State == UState.Rout ? 150 : 0)
               - (e.Cls == Cls.Art ? 15 : e.Cls == Cls.Gen ? 130 : 0) + (ordered ? 400 : 0) + (U.Tgt == e ? 25 : 0);
            if (e.Veh != null && B.Phys.Expect(Fit.Main, e, d) < .01f) s -= 220;
            if (s <= score || Screened(e.X, e.Z, d)) return;
            best = e;
            edge = arc == 1;
            dist = d;
            score = s;
        }
        if (K.Lob)
        {
            foreach (var e in B.Units) if (B.Sight.Known(U.Fac, e) < 2.5f) Try(e);
        }
        else foreach (var c in U.Near) if (c.L) Try(c.E);
        _area = bomb && best == null;
        U.Tgt = best;
        U.Edge = edge;
        U.TgtD = _area ? M0.Hyp(o.X - U.X, o.Z - U.Z) : dist;
        if (_area && Screened(o.X, o.Z, U.TgtD)) _area = false;
        _scan = false;
    }

    public override void Think()
    {
        U.CanFire = false;
        Morale();
        if (U.State == UState.Rout)
        {
            var f = B.Fac[U.Fac];
            U.RoutT += C.DT;
            Travel(f.HomeX - 120 * MathF.Sin(f.HomeDir), f.HomeZ - 120 * MathF.Cos(f.HomeDir));
            March();
            if (MathF.Max(MathF.Abs(U.X), MathF.Abs(U.Z)) >= B.Half + 38)
            {
                U.State = UState.Gone;
                for (int i = U.O; i < U.O + U.N0; i++)
                    if (M.Alive[i] == 1) { M.Alive[i] = 0; M.St[i] = Do.Off; M.V[i] = 0; U.N--; }
            }
            return;
        }
        for (int j = 0; j < _crew.Length; j++)
        {
            var a = _crew[j];
            a.Hands = 0;
            int first = U.O + j * 6;
            for (int i = first; i < Math.Min(first + 6, U.O + U.N0); i++)
                if (M.Alive[i] == 1 && !M.Stunned(i, B.T))
                {
                    if (a.Hands == 0) a.Gunner = i;
                    a.Hands++;
                }
        }
        Task();
        March();
        U.Fat = M0.Clamp01(U.Fat + C.DT * (U.Speed > .15f ? U.Run ? .003f : .001f : -.002f));
        if (_scan || (B.Tick + U.Id) % 10 == 0 || U.Tgt != null && !Valid(U.Tgt)) Targets();
        U.CanFire = !Travelling && U.Speed <= .15f && U.Still > 2.5f && U.Engaged <= 0 &&
            !U.Pinned && (U.Ammo > 0 || _burst) && (U.Tgt != null && U.Will || _area) && U.TgtD >= K.Near && (U.Edge || U.TgtD <= K.Range);
    }

    public override void OnLoss(in Loss l)
    {
        TeamLoss(l.Man);
        var g = U.Guns[(l.Man - U.O) / 6];
        if (g.Crew > 0 && --g.Crew == 0) g.Moving = g.Set = false;
        if (!U.Fights) return;
        float loss = 100f / U.N0;
        U.Dm(l.By is Cause.Blast or Cause.Ball ? Why.Gun : Why.Cas,
            loss * KP.CasK * (1 + U.Recent * .012f) * (U.GenNear ? .72f : 1));
        U.Recent += loss;
    }

    public override void OnGeneralDead(Unit g) => U.Dm(Why.Gen, 14);
    public override void OnBreakFriend(Unit f) => U.Dm(Why.Rout, 5.5f);
    public override void OnPress(float v, bool heavy, float fromX, float fromZ, int byUnit)
    {
        bool modern = (uint)byUnit < B.Units.Count && B.Units[byUnit].K.Modern;
        U.Sup = MathF.Min(110, U.Sup + v * KP.SupK * (modern ? .8f : heavy ? .35f : .012f));
        if (!heavy) return;
        U.Shock = MathF.Min(120, U.Shock + .6f * v);
        if (B.T - _lastBlast > .5f) { U.Dm(Why.He, MathF.Min(1.8f, .06f * v)); _lastBlast = B.T; }
    }

    void Morale()
    {
        if (!U.Fights) return;
        U.Recent *= .994f;
        U.Sup = MathF.Max(0, U.Sup * .99424f - .01f);
        U.Shock = MathF.Max(0, U.Shock - C.DT * 5);
        U.Pinned = U.Sup > (U.Pinned ? 48 : 75);
        U.Engaged = MathF.Max(0, U.Engaged - C.DT);
        if ((B.Tick + U.Id) % 5 == 0)
            foreach (var g in U.Guns)
            {
                if (g.Crew == 0) continue;
                foreach (int i in B.Grid.Around(g.X, g.Z, 6))
                {
                    var e = B.Units[M.Un[i]];
                    if (M.Alive[i] == 1 && e.Fights && B.Foe(U, e) && M0.Hyp(M.X[i] - g.X, M.Z[i] - g.Z) < 5)
                    { U.Engaged = .5f; break; }
                }
            }
        if ((B.Tick + U.Id) % C.HZ == 0)
        {
            U.MoraleTrend = U.MoraleTrend * .6f + (U.Morale - _lastMorale) * .4f;
            _lastMorale = U.Morale;
            U.GenNear = false;
            foreach (var f in B.Fac[U.Fac].Units)
                if (f.Cls == Cls.Gen && f.Fights && !f.GenDead && M0.Hyp(f.X - U.X, f.Z - U.Z) < 85) U.GenNear = true;
            for (int i = 0; i < U.Ledger.Length; i++) U.Ledger[i] *= .93f;
        }
        if (U.Sup > 45) U.Dm(Why.Sup, (U.Sup - 45) * .035f * C.DT);
        if (U.Engaged > 0) U.Dm(Why.Melee, 7 * C.DT);
        float cap = U.MoraleMax * (1 - .55f * U.Loss);
        if (U.Morale < cap && B.T - U.LastHit > 7) U.Morale = MathF.Min(cap, U.Morale + (U.GenNear ? 1 : .55f) * C.DT);
        if (U.Morale >= 14 && Array.Exists(U.Guns, g => !g.Dead && g.Crew > 0)) return;
        U.State = UState.Rout;
        U.Order = Order.Of(Ord.Hold);
        U.Run = true;
        U.Tgt = null;
        foreach (var g in U.Guns) { g.Crew = g.Burst = 0; g.Moving = g.Set = false; }
        B.Say(new Ev { T = EvT.Break, P = new(U.X, B.L.Y(U.X, U.Z), U.Z), A = U.Id, Fac = U.Fac });
        foreach (var f in B.Fac[U.Fac].Units)
            if (f.Fights && M0.Hyp(f.X - U.X, f.Z - U.Z) < 65) f.Brain.OnBreakFriend(U);
    }

    void ISystem.Start() { }
    void ISystem.Move() { }
    void ISystem.Act() { }
    void ISystem.After()
    {
        if (U.State == UState.Wait) return;
        for (int k = 0; k < B.Events.Count; k++)
        {
            var e = B.Events[k];
            if (e.T != EvT.Boom || e.F < .04f || e.Time != B.T) continue;
            float radius = .45f * MathF.Pow(e.F / .5f, .4f) + .7f;
            for (int j = 0; j < U.Guns.Length; j++)
            {
                var g = U.Guns[j];
                if (g.Dead) continue;
                float d = Vector3.Distance(e.P, new Vector3(g.X, g.Y + .6f, g.Z));
                if (d < radius && B.Rng(U.Id, Use.Blast, 900 + 64 * k + j).P(.75f * (1 - d / radius) + .1f))
                { g.Dead = true; g.Set = g.Moving = false; }
            }
        }
    }

    // 武器留在原地。敌军步兵走到炮旁就缴获，原炮班不能再用，缴获方不凭空增加炮手。
    void ISystem.Think()
    {
        if ((B.Tick + U.Id) % 10 != 0 || U.State == UState.Wait) return;
        for (int j = 0; j < U.Guns.Length; j++)
        {
            var g = U.Guns[j];
            if (g.Dead || g.Crew > 0 || _crew[j].Captor >= 0) continue;
            foreach (int i in B.Grid.Around(g.X, g.Z, 3))
            {
                var e = B.Units[M.Un[i]];
                if (M.Alive[i] != 1 || !e.Fights || e.Cls != Cls.Inf || !B.Foe(U, e) || M.Stunned(i, B.T) ||
                    M0.Hyp(M.X[i] - g.X, M.Z[i] - g.Z) > 3) continue;
                _crew[j].Captor = e.Id;
                B.Say(new Ev { T = EvT.Msg, Fac = e.Fac, P = new(g.X, g.Y, g.Z), A = e.Id, B = j, S = $"{e.Name} 缴获一门{K.Label}" });
                break;
            }
        }
    }
}
