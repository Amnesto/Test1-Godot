using System;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static class HowitzerTest
{
    static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }

    public static int Run(string[] args)
    {
        Registry.Init();
        var kinds = GameDb.Get.Kinds.Where(k => k.Modern && k.Cls == Cls.Art && k.Lob && !k.Mo && k.Rk == 0);
        foreach (var k in kinds.DistinctBy(k => k.GunKey))
        {
            var arc = SquadBrain.MountArc.For(k); var gun = CrewAnim.GunOf(k.GunKey);
            Check(arc.Tube > 0 && MathF.Abs(gun.Pv.Y - arc.Pivot) < .001f &&
                MathF.Abs(gun.Meta.GetProperty("mz")[2].GetSingle() - arc.Tube) < .001f, k.Id + " 耳轴和炮口");
        }
        foreach (string id in new[] { "ua_155", "ya_155" })
        {
            Check(Fire(id, 450, 250) < 45, id + " 近距离应瞄准低弧");
            Check(Fire(id, -750, 1100) < 45, id + " 能直视时优先低弧");
            Check(Fire(id, 450, 1100) is > 45 and <= 71.72f, id + " 地形遮挡应走高弧");
        }
        Fire("ya_155", 0, 2280, true);
        Fire("zr_d30", 450, 850);
        Fire("xd_105", 450, 850);
        // 临近炮架上限时，误差修正不能让炮管在开火瞬间跳过几十度。
        Fire("vb_l5", 450, 660);
        Fire("xr_122", 450, 960);
        Check(Fire("ua_81", 450, 250) > 72, "M252 迫击炮应保留自己的高抛弹道");
        return 0;
    }

    static float Fire(string id, float x, float distance, bool diagonal = false)
    {
        float z = distance * .5f / (diagonal ? MathF.Sqrt(2) : 1), dx = diagonal ? z : 0;
        var b = VehTest.Mk("阿拉曼", 53, new VehTest.Who(id, 0, x - dx, -z, diagonal ? MathF.PI / 4 : 0, Form: Form.Battery),
            new VehTest.Who("wd_rif", 1, -410, 360, MathF.PI));
        var u = b.Units[0]; var g = u.Guns[0]; var arc = SquadBrain.MountArc.For(u.K);
        var o = Order.Of(Ord.Bomb); o.X = x + dx; o.Z = z; o.R = 2;
        Check(b.Cmd(u, o), id + " 下达区域炮击");
        float sent = -1, tof = 0, pitch = 0; bool aimed = false;
        while (b.T < 65)
        {
            float previous = g.Pitch;
            b.Units[1].Will = false; b.Step();
            if (arc.Tube > 0) Check(g.Pitch <= arc.Limit + 1e-5f, id + " 仰角超过炮架上限");
            foreach (var e in b.Events)
            {
                if (e.T == EvT.Gun && e.A == u.Id && sent < 0)
                {
                    pitch = g.Pitch * 180 / MathF.PI; sent = b.T; tof = e.G;
                    if (arc.Tube == 0) continue;
                    var barrel = new Vector3(MathF.Sin(g.Dir) * MathF.Cos(g.Pitch), MathF.Sin(g.Pitch), MathF.Cos(g.Dir) * MathF.Cos(g.Pitch));
                    var muzzle = new Vector3(g.X, g.Y + arc.Pivot, g.Z) + barrel * arc.Tube;
                    Check(aimed && MathF.Abs(g.Pitch - previous) < .1f && g.Roll == 0, id + " 发射前调炮、炮架后坐");
                    Check(Vector3.Distance(muzzle, e.P) < .005f && Vector3.Dot(barrel, Vector3.Normalize(e.V)) > .99999f, id + " 出膛点与炮轴");
                    Check(u.Out.Shots.Any(s => s.P == e.P && s.V == e.V), id + " 弹丸和火光方向");
                }
                if (e.T == EvT.Boom && e.Fac == 0 && sent >= 0)
                {
                    float err = M0.Hyp(o.X - e.P.X, o.Z - e.P.Z);
                    Check(err < distance * .12f + 5 && MathF.Abs(b.T - sent - tof) < 1, id + " 弹着时间或落点");
                    Console.WriteLine($"{id} {distance} 米，仰角 {pitch:0.0}°，飞行 {b.T - sent:0.0} 秒，落点距区域中心 {err:0.0} 米");
                    return pitch;
                }
            }
            if (sent < 0 && MathF.Abs(g.Pitch - previous) > .001f) aimed = true;
            b.Events.Clear();
        }
        throw new InvalidOperationException($"{id} 距离 {distance} 米未正常开火或落地");
    }
}
