using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class AirTest
{
    // 界面和这里共用 Aircraft.FlightOrder。空地没有可锁定的敌人，必须真起飞并观察弹着。
    static void Area()
    {
        foreach (var (id, x, z, heading) in new[]
        {
            ("wb_dh4", 40f, 150f, float.NaN),
            ("xd_stu", -200f, 140f, .65f),
            ("wb_dh4", 750f, -170f, 0f)
        })
        {
            var b = Mk(7, W(id, 0, 0, -500), W("xb_rif", 0, -500, -500), W("xd_rif", 1, -500, 500));
            var u = b.Units[0]; var a = u.Air; var f = a.Ty.Fit;
            bool drag = float.IsFinite(heading);
            var o = drag ? Aircraft.FlightOrder(x, z, 40, heading, true) : Aircraft.FlightOrder(x, z);
            bool ok = o.T == Ord.Bomb && o.Target == -1 && o.HasDir == drag && b.Cmd(u, o)
                && a.Mx == Math.Clamp(x, -b.Half, b.Half) && a.Mz == z && (!drag || a.DirIn == heading);
            int drops = 0, hits = 0; float near = float.PositiveInfinity;
            Steps(b, 150, () =>
            {
                foreach (var e in b.Events)
                {
                    if (e.T == EvT.Bomb && e.A == u.Id) drops++;
                    if (e.T != EvT.Boom || e.A != f.Bomb?.Id && e.A != f.Bomb2?.Id) continue;
                    hits++; near = MathF.Min(near, M0.Hyp(e.P.X - a.Job.X, e.P.Z - a.Job.Z));
                }
            }, () => a.Phase == 2);
            Ok(ok && drops > 0 && hits > 0 && near < 60 && a.Phase == 2,
                $"{id} 飞到空地 ({a.Job.X}, {a.Job.Z})，投下 {drops} 枚，爆炸 {hits} 枚，最近弹着 {near:0.0} 米");
        }

        // 同一敌人在旧的 75 米搜寻范围内，改变选区半径，验证既能排除圈外目标也能打圈内目标。
        foreach (float radius in new[] { 12f, 60f })
        {
            var b = Mk(3, W("wd_fok", 0, 0, -500), W("xd_rif", 1, 42, OZ, C.PI));
            var u = b.Units[0]; var a = u.Air; var foe = b.Units[1]; foe.SeenBy = 1; foe.Will = false;
            bool ok = b.Cmd(u, Aircraft.FlightOrder(0, OZ, radius)) && a.Job.R == radius;
            int fired = 0; bool tracked = false;
            Steps(b, 90, () =>
            {
                foe.SeenBy = 1;
                foreach (var p in a.Planes) tracked |= p.Gt == foe.Id;
                foreach (var e in b.Events)
                {
                    if (e.T != EvT.Shot || e.A != u.Id) continue;
                    var p = a.Planes[e.B - u.O]; fired++;
                    ok &= M0.Hyp(p.Aim.X, p.Aim.Z - OZ) <= radius + .001f;
                }
            }, () => a.Phase == 2);
            Ok(ok && fired > 0 && tracked == (radius > 42), $"扫射半径 {radius} 米，开火 {fired} 刻，锁定 42 米外的敌人 {tracked}");
        }

        var patrol = Aircraft.FlightOrder(0, OZ, patrol: true);
        var attack = Aircraft.FlightOrder(0, OZ, target: 1);
        var fight = Mk(7, W("xf_d52", 0, 0, -500), W("xd_rif", 1, OX, OZ, C.PI));
        var plane = fight.Units[0];
        bool cap = patrol.T == Ord.Cap && fight.Cmd(plane, patrol) && plane.Air.CapOn;
        Steps(fight, 1);
        Ok(cap && attack.T == Ord.Attack && fight.Cmd(plane, attack) && !plane.Air.CapOn &&
            plane.Air.Job.Target == 1 && plane.Air.Mx == fight.Units[1].X && plane.Air.Mz == fight.Units[1].Z,
            "巡逻中的战斗机能改为打指定目标");
    }
}
