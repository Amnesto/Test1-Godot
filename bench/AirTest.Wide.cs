using System;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class AirTest
{
    static void Wide()
    {
        foreach (string kind in new[] { "ua_b52j", "ua_b2", "ya_b52j", "ya_b2m", "ya_f35", "yb_ty", "yr_su34", "yk_m29" })
        foreach (var (x, z) in new[] { (792f, 717f), (-773f, -701f) })
        {
            var b = Mk(12, W(kind, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
            var u = b.Units[0]; var a = u.Air; var f = a.Ty.Fit;
            int full = a.Planes.Sum(p => p.Bm), launched = 0, hits = 0;
            bool order = b.Cmd(u, Aircraft.FlightOrder(x, z)) && a.Mx == x && a.Mz == z;
            float max = 0;
            Steps(b, 200, () =>
            {
                foreach (var e in b.Events)
                {
                    if (e.T == EvT.Bomb && e.A == u.Id) launched++;
                    if (e.T != EvT.Boom || e.A != f.Bomb.Id) continue;
                    hits++; max = MathF.Max(max, M0.Hyp(e.P.X - x, e.P.Z - z));
                }
            }, () => a.Phase == 2 && hits == full);
            if (a.Phase != 2) foreach (var plane in a.Planes)
                Say($"{kind} 第 {plane.I} 架 {plane.Ph_} ({plane.X:0}, {plane.Z:0})，在场 {plane.T:0} 秒，返程 {plane.Gone}");
            Ok(order && full > 0 && launched == full && hits == full && max < 4 * a.Ty.BombCep && a.Phase == 2,
                $"{kind} 边界扩展区 ({x}, {z})，投弹 {launched}/{full}，爆点 {hits}，最大偏差 {max:0.0} 米，返场 {a.Phase == 2}");
        }

        var h = Mk(12, W("ya_uh", 0, 660, -640), W("xd_rif", 1, -500, 500));
        var heli = h.Units[0]; var p = heli.Air.Planes[0];
        var o = Order.Of(Ord.Land); o.X = 814; o.Z = -755;
        bool go = h.Cmd(heli, o);
        Steps(h, 60, stop: () => p.Gear && h.T > 4 && p.X > 765);
        Ok(go && p.Gear && p.On && M0.Hyp(p.X - o.X, p.Z - o.Z) < 50, $"扩展区运输机降落 ({p.X:0}, {p.Z:0})");

        foreach (string kind in new[] { "yk_f16", "yp_f14" })
        {
            var b = Mk(9, W(kind, 0, 0, -500), W("xd_rif", 1, -500, 500));
            var u = b.Units[0]; var a = u.Air;
            bool launch = b.Cmd(u, Aircraft.FlightOrder(723, 175, patrol: true));
            Steps(b, 80, stop: () => a.Gx > 0);
            Ok(launch && a.Gx > 0 && a.Up == 2 && a.Planes.All(f => f.Ms[0] == 2 && f.Bm == 0),
                $"{kind} 双机巡逻抵达东侧扩展区，两机保留格斗弹");
        }
        var m = Mk(7, W("yp_ah", 0, 711, -495), W("ur_btr", 1, 711, 80, C.PI));
        var gunship = m.Units[0]; m.Units[1].SeenBy = 1;
        bool attack = m.Cmd(gunship, Order.Attack(1)), fired = false;
        Steps(m, 30, () => fired |= Missiles.Of(m).Live.Any(i => i.Un == gunship.Id && i.M.Key == "toophan"));
        Ok(attack && fired, "伊朗 AH-1J 从东侧扩展区发射图凡导弹");

        var s = Mk(9, W("ua_b2", 0, 0, -500), W("xd_rif", 1, -500, 500));
        var ac = Aircraft.Of(s);
        var q = s.Units[0].Air.Planes[0];
        s.Cmd(s.Units[0], Aircraft.FlightOrder(0, 100));
        Steps(s, 2);
        bool Hit(float x, float z) => ac.Ray(q.World(new Vector3(x, 5, z)), q.World(new Vector3(x, -5, z)), -1, out _);
        bool intact = Hit(16, -5) && Hit(-16, -5) && Hit(9, -9) && !Hit(13.9f, -9) && !Hit(22, 0);
        q.Cut |= 1u;
        Ok(intact && !Hit(16, -5) && Hit(-16, -5), "B-2 飞翼后缘凹口和断翼可穿过，另一侧仍有碰撞");
    }
}
