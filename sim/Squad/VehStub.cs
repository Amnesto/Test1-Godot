using System.Numerics;

namespace Era.Sim;

// 占位：载具模块并进来的时候把这个文件整个删掉
public static class Missiles
{
    // 没有制导：照直瞄的弹道打出去
    public static bool Launch(Battle b, Unit u, int man, string mslKey, Vector3 from, int targetUnit, int targetMan)
    {
        var a = b.Ph.Missile(mslKey); if (a == null) return false; var e = b.Units[targetUnit]; var to = e.Veh is { } v ? new Vector3(v.X, v.Y + System.MathF.Max(.8f, v.Hh), v.Z) : new Vector3(b.M.X[targetMan], b.M.Y[targetMan] + .8f, b.M.Z[targetMan]); if (!b.Phys.Aim(a, from, to, default, false, out var q, out _)) return false;
        u.Out.Evs.Add(new Ev { T = EvT.Launch, P = from, V = q, A = u.Id, B = man, C = a.Id, F = 1, Fac = u.Fac }); u.Out.Shots.Add(new Shot { P = from, V = q, Ammo = (short)a.Id, Man = man, Un = u.Id, Fac = u.Fac, Tgt = targetUnit }); return true;
    }
}
