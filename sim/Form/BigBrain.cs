using System;
using System.Collections.Generic;

namespace Era.Sim;

// 一头象或一辆车占一个兵位。坐骑、乘员共用这个兵位的身体，冲撞和刀轮由 Bodies 处理。
public sealed partial class BigBrain : Brain, ISystem
{
    struct Rider
    {
        public float A, D, Hp, Release, Hit, Crew, MadT, Heading;
        public bool Stomp;
    }
    readonly Rider[] _men;
    readonly KindPhys _p;
    readonly WeaponDef _weapon;
    readonly bool _ele;
    readonly NavC _nav;
    Kind K => U.K;
    float Span => _ele ? 7 : 5.4f;
    bool Shoots => _weapon != null && K.Range > 0 && !U.Spent;
    // 网页版骑射回避用的 hs 包括马拉战车。这里的 Horse 只指骑马的人。
    internal static bool FastMount(Unit e) => (e.Horse || e.Big == BigK.Chariot) && e.Speed > 3;
    int _files, _shocked = -1;
    bool _gaps;
    float _through, _tx, _tz, _kite, _kiteNext, _away;
    List<NavWay> _path;
    float _gx, _gz, _plan;
    int _wp, _version;
    NavFlow _flee;

    public BigBrain(Battle b, Unit u) : base(b, u)
    {
        _men = new Rider[u.N0]; _p = b.Ph.Of(K); _ele = u.Big == BigK.Elephant;
        _nav = _ele ? NavC.Elephant : NavC.Chariot;
        if (_p.Weapon >= 0) _weapon = b.Ph.Weapons[_p.Weapon];
        if (_ele) b.Systems.Add(this); // 最后一头象发狂后，队伍已除名，疯象仍在场
    }

    public override void Deploy()
    {
        if (U.Form != Form.Column) U.Form = Form.Line;
        _files = U.Files > 0 ? U.Files : U.Form == Form.Column ? 3 : U.N0;
        Layout(_files);
        var m = B.M;
        for (int i = U.O; i < U.O + U.N0; i++)
        {
            ref var a = ref _men[i - U.O]; a.Hp = m.Hp[i];
            U.Spot(a.A, a.D, out m.X[i], out m.Z[i]); B.Nav.Snap(_nav, ref m.X[i], ref m.Z[i]);
            m.Dir[i] = U.Dir; m.Mnt[i] = _ele ? Mount.Elephant : Mount.Chariot;
            B.Bodies.DeployTrunks(i);
            if (K.Jn > 0) m.Mag[i] = (short)K.Jn;
        }
        if (K.Jn > 0) U.Ammo = K.Jn;
    }

    void Layout(int files)
    {
        _gaps = false;
        int f = U.Files = Math.Clamp(files, 1, Math.Max(1, U.N)), r = U.Ranks = (U.N + f - 1) / f;
        float depth = _ele ? 9 : 8.5f;
        U.Hw = f * Span / 2; U.Hd = r * depth / 2;
        int n = 0;
        for (int k = 0; k < U.N0; k++)
        {
            int i = _reverse ? U.N0 - 1 - k : k;
            if (U.State != UState.Wait && B.M.Alive[U.O + i] != 1) continue;
            int row = n / f, count = Math.Max(1, Math.Min(f, U.N - row * f));
            _men[i].A = (MathF.Floor((n % f + .5f) * f / count) - (f - 1) * .5f) * Span;
            _men[i].D = ((r - 1) * .5f - row) * depth; n++;
        }
    }

    void Stop()
    {
        if (_gaps) Layout(U.Files);
        U.Order = Order.Of(Ord.Hold); U.Charge = U.Run = false; U.Want = U.Dir;
        _path = null; _through = _kite = 0; _shocked = -1;
    }

    public override bool Cmd(in Order o)
    {
        if (!U.Fights) return false;
        switch (o.T)
        {
            case Ord.Halt or Ord.Hold: Stop(); return true;
            case Ord.Form:
                if (o.Form is not (Form.Line or Form.Column)) return false;
                U.Form = o.Form; Layout(_files = o.Files > 0 ? o.Files : U.Form == Form.Column ? 3 : U.N);
                if (o.HasDir) U.Want = M0.Wrap(o.Dir); return true;
            case Ord.Move:
                Stop(); U.Order = o; U.Run = o.Run;
                U.Order.X = Math.Clamp(o.X, 10 - B.Half, B.Half - 10); U.Order.Z = Math.Clamp(o.Z, -B.Half, B.Half);
                if (o.Files > 0) Layout(_files = o.Files); return true;
            case Ord.Attack:
                if ((uint)o.Target >= B.Units.Count) return false;
                var e = B.Units[o.Target]; if (!e.Here || e.Cls == Cls.Air || !B.Foe(U, e)) return false;
                if (U.Order.T != Ord.Attack || U.Order.Target != o.Target || U.Charge != (o.Charge || !Shoots)) Stop();
                U.Order = o; U.Charge = o.Charge || !Shoots; U.Run = o.Run || U.Charge; return true;
            default: return false;
        }
    }

    public override void Think()
    {
        B.FormF.Step();
        var u = U;
        u.Recent = MathF.Max(0, u.Recent - C.DT * 2); u.Sup = MathF.Max(0, u.Sup - 4 * C.DT);
        u.Shock = MathF.Max(0, u.Shock - 5 * C.DT);
        // 拉开距离时按马队快步行军消耗体力，冲锋和溃逃仍用疾驰消耗。
        float running = !_ele && u.Run && !u.Charge && u.State == UState.Ok ? .0035f : .006f;
        u.Fat = M0.Clamp01(u.Fat + C.DT * (u.Speed > 4 ? running : u.Engaged > 0 ? .003f : u.Speed < .3f ? -.006f : -.001f));
        if (u.State == UState.Ok && u.Morale < 14) Break();
        if (u.State == UState.Rout) { Flee(); return; }
        if (u.Recent <= 0 && u.Engaged <= 0 && u.Sup < 20) u.Morale = MathF.Min(u.MoraleMax, u.Morale + C.DT * .2f);
        if (u.HorseArcher && Shoots && u.Will && u.Order.T == Ord.Hold && u.Engaged <= 0)
            foreach (var c in u.Near)
            {
                if (!c.L || !c.E.Fights || c.E.Cls is Cls.Art or Cls.Air || !B.Foe(u, c.E)) continue;
                if (c.D < (FastMount(c.E) ? 110 : 38) * (K.Jn > 0 ? .55f : 1) * 1.3f) Cmd(Order.Attack(c.E.Id));
                break;
            }
        if (u.Order.T == Ord.Attack && !B.Units[u.Order.Target].Here && _through <= 0) Stop();
        if (u.Order.T == Ord.Attack && !Shoots) u.Charge = true;
        float x = float.NaN, z = 0, face = u.Want;
        if (u.Order.T == Ord.Attack) Attack(B.Units[u.Order.Target], ref x, ref z, ref face);
        else if (u.Order.T == Ord.Move) { x = u.Order.X; z = u.Order.Z; if (u.Order.HasDir) face = u.Order.Dir; }
        March(x, z, face);
        ChooseTarget();
    }

    void Attack(Unit e, ref float x, ref float z, ref float face)
    {
        var u = U;
        float d = M0.Hyp(e.X - u.X, e.Z - u.Z), gap = d - u.Hd - MathF.Min(e.Hw, e.Hd + 3);
        face = MathF.Atan2(e.X - u.X, e.Z - u.Z);
        if (u.Charge)
        {
            if (_through > 0)
            {
                if (B.T < _through && M0.Hyp(_tx - u.X, _tz - u.Z) > 7) { x = _tx; z = _tz; return; }
                _through = 0; _shocked = -1; _path = null;
                if (!e.Here) { Stop(); face = u.Dir; return; }
            }
            if (gap > 60) _shocked = -1;
            bool wall = !_ele && !K.Scy && Blocks(e);
            if (wall && gap < 9)
            {
                float away = face + C.PI + B.Rng(u.Id, Use.Think, 4).R(-.45f, .45f);
                x = Math.Clamp(u.X + MathF.Sin(away) * 130, 10 - B.Half, B.Half - 10);
                z = Math.Clamp(u.Z + MathF.Cos(away) * 130, -B.Half, B.Half);
                var move = Order.Move(x, z, true); move.Dir = M0.Wrap(away + C.PI); move.HasDir = true;
                u.Dm(Why.Square, 9); Cmd(move);
                B.Say(new Ev { T = EvT.Msg, A = u.Id, Fac = u.Fac, S = $"{u.Name} 冲不动敌阵，被迫折返" });
                return;
            }
            if (!wall && gap < 30 && _shocked != e.Id && MathF.Abs(M0.Wrap(face - u.Dir)) < 1)
            {
                _shocked = e.Id; Shock(e);
            }
            x = e.X; z = e.Z;
            if (!_ele && (gap < 2 || d < e.Hd + 7))
            {
                float l = e.Hd + (K.Scy ? 52 : 66);
                x = _tx = Math.Clamp(x + MathF.Sin(u.Dir) * l, 15 - B.Half, B.Half - 15);
                z = _tz = Math.Clamp(z + MathF.Cos(u.Dir) * l, 5 - B.Half, B.Half - 5);
                _through = B.T + 11; _path = null;
            }
            return;
        }
        bool seen = (e.SeenBy & (1u << u.Fac)) != 0;
        if (u.HorseArcher && seen && e.Fights && e.Cls != Cls.Art)
        {
            bool horse = FastMount(e);
            float near = horse ? 115 * (K.Jn > 0 ? .55f : 1) : (e.Speed > 3 ? 62 : 44) * 1.35f * (K.Jn > 0 ? .45f : 1);
            if (B.T >= _kite && d < near + e.Hd && (horse || B.T >= _kiteNext))
            {
                _kite = B.T + 5.5f; _kiteNext = B.T + 9; _away = face + C.PI + B.Rng(u.Id, Use.Move).R(-.35f, .35f);
            }
            if (B.T < _kite)
            {
                u.Run = true; x = Math.Clamp(u.X + MathF.Sin(_away) * 40, 15 - B.Half, B.Half - 15);
                z = Math.Clamp(u.Z + MathF.Cos(_away) * 40, 5 - B.Half, B.Half - 5); return;
            }
        }
        u.Run = u.Order.Run || u.HorseArcher;
        if (!seen || d > MathF.Min(K.Range * .96f, K.Range * (u.HorseArcher ? .72f : .66f) + (u.Still > 1 ? 14 : 0)))
        { x = e.X; z = e.Z; }
    }

    bool Blocks(Unit e)
    {
        if (!e.Fights || e.Dis >= 1.4f || e.Morale <= 32 || e.Cls != Cls.Inf || e.Form is Form.Skirm or Form.Loose) return false;
        if (e.Form == Form.Square) return e.Brain is not FormBrain f || B.T - f.SqT > 5;
        float side = MathF.Abs(M0.Wrap(MathF.Atan2(U.X - e.X, U.Z - e.Z) - e.Dir));
        return e.Pike && side < 1.05f || side < .95f && (e.Spear && e.Still > 2.5f && e.Morale > (K.Atk > 2.3f ? 52 : 42) || FormBrain.Staked(e));
    }

    void Shock(Unit e)
    {
        if (!e.Fights || e.Veh != null) return;
        float p = (_ele ? 12 : 17) * Math.Clamp(9f * U.N / Math.Max(20, e.N), .5f, 1.6f) * (_ele ? 1.35f : K.Scy ? 1.45f : 1) * (U.Morale / 85) * (1 - .7f * U.Fat);
        float side = MathF.Abs(M0.Wrap(MathF.Atan2(U.X - e.X, U.Z - e.Z) - e.Dir));
        if (e.Form is Form.Square or Form.Garrison) p *= _ele ? .7f : .15f;
        else if (e.Form != Form.Loose) p *= side > 1.9f ? 1.9f : side > 1 ? 1.5f : 1;
        if (e.Pike && side < 1.05f) p *= _ele ? .75f : .3f;
        else if (FormBrain.SWall(e) && side < 1.05f) p *= .4f;
        if (!_ele && e.K.Acav && side < 1.05f) p *= .6f;
        // 骑射手或弓车已经主动拉开距离，受冲锋的威慑较小。
        if (!_ele && (e.Brain is BigBrain b && b._kite > B.T || e.Brain is FormBrain fb && fb.Kite > 0)) p *= .2f;
        if (!_ele && e.Brain is FormBrain f) f.Scare = 3;
        e.Dm(Why.Charge, p); e.Shock += p;
        B.Say(new Ev { T = EvT.Charge, P = new(U.X, B.L.Y(U.X, U.Z), U.Z), A = U.Id, B = e.Id, F = p, Fac = U.Fac });
    }
}
