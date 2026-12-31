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
    bool Available(int i) => Up(i) && !M.Stunned(i, B.T) && M.Foe[i] < 0 && S[i - O].Pass == 0;
    internal bool Operating => FpvBusy && CanOperate && Available(_pilot);

    public bool FpvBlocked { get; private set; }

    // 从窗台或掩体后探出。先检查起飞点和上方，转向之前留出机身的宽度。
    bool Headroom(Vector3 p)
    {
        if (p.Y < L.Y(p.X, p.Z) + .3f) return false;
        // 竖直射线与树干平行，单独检查机身是否已经和附近的树干重叠。
        var map = L.D;
        int cell = map.Index(p.X, p.Z);
        if (cell < 0) return false;
        for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
        {
            int c = cell + dz * map.Grid + dx;
            if ((uint)c >= map.TrunkHead.Length) continue;
            for (int k = map.TrunkHead[c]; k >= 0; k = map.TrunkNext[k])
            {
                if (L.Down(k)) continue;
                float x = map.Trunk[k * 3], z = map.Trunk[k * 3 + 1], r = map.Trunk[k * 3 + 2];
                if (M0.Hyp(x - p.X, z - p.Z) < r + .24f && p.Y <= map.Bare(x, z) + r * 40) return false;
            }
        }
        for (int j = 0; j < 5; j++)
        {
            var start = p + (j switch { 1 => Vector3.UnitX, 2 => -Vector3.UnitX, 3 => Vector3.UnitZ, 4 => -Vector3.UnitZ, _ => Vector3.Zero }) * .24f;
            var end = start + Vector3.UnitY * 7;
            if (L.InBox(start.X, start.Z) >= 0 || L.Ray(start, end, out _) || L.RayFort(start, end, out _)) return false;
            foreach (var hull in B.Hulls) if (hull.Ray(start, end, -1, out _)) return false;
        }
        return true;
    }

    bool Takeoff(int i, Unit target, out Vector3 origin, out Vector3 dir)
    {
        int house = M.In[i];
        origin = default; dir = Vector3.UnitY;
        var hand = new Vector3(M.X[i], M.Y[i] + 1.45f, M.Z[i]);
        if (house >= 0)
        {
            var h = L.D.Houses[house];
            var (a, b) = Cv.Berths(house);
            float best = float.PositiveInfinity;
            for (int j = a; j < b; j++)
            {
                ref var w = ref Cv.S[j];
                if (w.K != CovK.Win || w.Dead || w.Room != M.Rm[i] || MathF.Abs(Cv.Floor(j) - M.Fl[i]) > .6f) continue;
                var normal = new Vector3(w.Nx, 0, w.Nz);
                var sill = new Vector3(w.X, h.By + Cv.Floor(j) + 1.45f + w.Yy, w.Z);
                float distance = Vector3.Distance(sill, hand);
                if (distance > 4 || distance >= best) continue;
                h.Local(w.X, w.Z, out float x, out float z);
                float offset = (w.Side % 2 == 0 ? h.D * .5f - MathF.Abs(z) : h.W * .5f - MathF.Abs(x));
                var edge = sill + normal * (MathF.Max(0, offset) + .4f);
                if (!Headroom(edge) || !Headroom(edge + normal * .62f)) continue;
                origin = edge; dir = normal; best = distance;
            }
            return float.IsFinite(best);
        }
        float yaw = MathF.Atan2(target.X - hand.X, target.Z - hand.Z);
        int slot = S[i - O].Slot;
        if (slot >= 0 && !Cv.S[slot].Dead) yaw = MathF.Atan2(Cv.S[slot].Nx, Cv.S[slot].Nz);
        // 紧贴树干、沙袋或墙角时，先从背面递出，再试左右手和其余方向。
        for (int j = 0; j < 9; j++)
        {
            float a = yaw + (j switch { 0 => 4, 1 => 2, 2 => -2, 3 => 3, 4 => -3, 5 => 1, 6 => -1, _ => 0 }) * C.PI / 4;
            var p = hand + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * (j == 8 ? 0 : .78f);
            if (L.Ray(hand, p, out _) || L.RayFort(hand, p, out _) || !Headroom(p)) continue;
            origin = p; return true;
        }
        return false;
    }

    void TryFpv()
    {
        FpvBlocked = false;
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
            if (!Takeoff(i, target, out var origin, out var dir)) { FpvBlocked = true; continue; }
            FpvBlocked = false;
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
