using System;
using System.Numerics;

namespace Era.Sim;

public sealed partial class SquadBrain
{
    public int FpvMax { get; }
    public int FpvStock { get; private set; }
    public bool FpvBusy => _pilot >= 0;
    public float FpvReady { get; private set; }
    int _pilot = -1;

    // 一个班同时只能操纵一架。起飞后操作手停火，其余人仍能自卫。
    bool CanOperate => U.Here && U.State == UState.Ok && U.RideIn < 0 && !U.Charge && !U.Pinned
        && U.Sup < 72 && _mv == 0 && U.Speed < .6f && U.Engaged <= 0 && _as == null;
    bool Available(int i) => Up(i) && M.In[i] < 0 && !M.Stunned(i, B.T) && M.Foe[i] < 0 && S[i - O].Pass == 0;
    internal bool Operating => FpvBusy && CanOperate && Available(_pilot);

    void TryFpv()
    {
        bool manual = U.Order.T == Ord.Attack;
        if (!CanOperate || U.Still < 1 || !manual && (!U.Will || U.Order.T != Ord.Hold)) return;
        var air = Missiles.Of(B);
        if (air == null || !B.Db.Msl.TryGetValue("fpv", out var def) || Db.Missile(def.Key) is not { } ammo) return;
        Unit target = null;
        float best = float.PositiveInfinity;
        foreach (var e in B.Units)
        {
            if (manual && U.Order.Target != e.Id || !e.Here || !B.Foe(U, e) || e.Cls == Cls.Air
                || e.RideIn >= 0 || e.Veh?.Dead == true || B.Sight.Known(U.Fac, e) > 1) continue;
            float d = M0.Hyp(e.X - U.X, e.Z - U.Z);
            if (d < def.R0 || d > def.R1 || !manual && air.On(U.Fac, e.Id, -1) > 0) continue;
            float score = d * (e.Cls == Cls.Veh ? .45f : e.Cls == Cls.Art ? .7f : 1);
            if (score < best) { best = score; target = e; }
        }
        if (target == null) return;
        for (int i = O; i < O + N0; i++)
        {
            var s = S[i - O];
            if (!Available(i) || s.Th != 0 || M.V[i] >= .6f) continue;
            var origin = new Vector3(M.X[i], M.Y[i] + 1.6f, M.Z[i]);
            float h = MathF.Atan2(target.X - origin.X, target.Z - origin.Z);
            var dir = new Vector3(.6f * MathF.Sin(h), .8f, .6f * MathF.Cos(h));
            air.Shoot(U, -1, def, ammo, origin, dir, 0, target.Id, -1, i);
            _pilot = i; FpvStock--; s.Bn = 0; s.Exp = false; U.ShotT = B.T;
            return;
        }
    }

    internal void FpvDone()
    {
        _pilot = -1; FpvReady = B.T + K.Reload;
        // 最后一架用完后不沿用无人机的指定攻击命令让步兵徒步追车。
        if (FpvStock == 0 && U.Order.T == Ord.Attack && !U.Charge) U.Order = Order.Of(Ord.Hold);
    }
}
