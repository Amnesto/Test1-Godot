using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class VehTest
{
    static void Armor()
    {
        int fired = 0, hit = 0, through = 0, down = 0, part = 0, repeat = 0;
        for (int i = 0; i < 12; i++)
        {
            var g = Open(Desert, 480, i);
            float dir = MathF.Atan2(g.x1 - g.x0, g.z1 - g.z0);
            var b = Mk(Desert, (uint)(30 + i), new Who("za_drg", 0, g.x0, g.z0, dir), new Who(Of("t72"), 1, g.x1, g.z1, dir + C.PI));
            var m = b.Ph.Missile("drg"); var target = b.Units[1]; var v = target.Veh;
            target.Will = false;
            b.Cmd(b.Units[0], Order.Attack(1));
            int strikes = 0;
            Steps(b, 100, () =>
            {
                foreach (var e in b.Events)
                {
                    if (e.T == EvT.Launch && e.A == 0 && e.C == m.Id) fired++;
                    if (e.T is not (EvT.HullHit or EvT.HullPen) || e.A != 1 || e.F < 100 || e.G != 0) continue;
                    hit++; strikes++;
                    if (e.T == EvT.HullPen) through++;
                }
            }, () => v.Dead);
            if (strikes > 1) repeat++;
            if (v.Dead) down++;
            if (v.TrackL + v.TrackR + v.Opt + v.Ring > 0 || v.Wp.Any(p => p.Ko)) part++;
        }
        Console.WriteLine($"  龙式导弹组对静止靶车 12 场，发射 {fired}，正面命中 {hit}，多次命中 {repeat} 场，穿透 {through}，外部件受损 {part}，退出 {down}");
        Ok(hit > 0 && repeat > 0, "实战中应有正面重复命中");
        SameSpot();
        ArmorChecks();
    }

    static void ArmorChecks()
    {
        var b = Mk(Desert, 88, new Who("za_drg", 0, OX, OZ + 100, C.PI), new Who(Of("t72"), 1, OX, OZ, 0));
        var v = b.Units[1].Veh;
        foreach (var u in b.Units) u.Will = false;
        b.Step(); b.Events.Clear();
        var sim = Vehicles.Of(b); var a = b.Ph.Missile("drg");
        var point = v.World(new Vector3(0, v.Hh, v.Hl + 2));
        if (!sim.Ray(point, point - v.Az * 6, 0, out var front)) throw new InvalidOperationException("靶车正面未被射线命中");
        var shot = new Shot { V = -v.Az * a.V0, Ammo = (short)a.Id, Man = -1, Un = 0, Tgt = 1, Fac = 0 };
        // 隔离装甲路径判断，合成单发不能击穿的测试射流，不改实际弹药数据。
        bool Test(float x, float power = .7f, float yaw = 0, int part = 0, int seed = 0)
        {
            b.Events.Clear();
            var h = front; h.P += x * v.Ax; h.Part = part; h.Cos = MathF.Cos(yaw);
            var s = shot; s.P = h.P; s.V = a.V0 * (MathF.Sin(yaw) * v.Ax - h.Cos * v.Az);
            var t = Terminal.Of(a, a.V0); t.P = power * v.Ty.Plate(0, true);
            var r = b.Rng(seed, Use.Wound, 200);
            sim.Hit(h, ref t, s, ref r);
            return b.Events[0].T == EvT.HullPen;
        }
        Ok(!Test(0) && b.Events[0].HullKind == Contact2.Jet && b.Events[0].C == front.Part && v.Soot > 0 && v.Stun > 0,
            "未穿透也要留下射流命中痕迹，部位与弹种各自保留");
        var snap = new Snap();
        snap.Take(b);
        Ok(snap.Vehs[snap.U[1].Veh] is { Impact: true, Pierced: false, Stunned: true }, "受震和未击穿应传给己方车辆面板");
        // 视觉孔表填满、抹去原来的弹痕，局部护甲判定不能随之恢复；新擦痕也不是破甲通道。
        for (int j = 0; j < 14; j++) v.Holes.Add((v.Local(front.P) + .5f * Vector3.UnitX, Vector3.UnitZ, .005f));
        v.Holes.RemoveAt(0);
        Ok(!Test(.5f) && !Test(0, yaw: .65f) && !Test(0, part: 3), "别处、不同入射方向或另一部件不得借用旧通道");
        int turret = v.Ty.U[0].W;
        v.Tur[turret] += .5f;
        Ok(!Test(0, part: 3), "炮塔旋转后不能在车体原位置沿用旧孔");
        v.Tur[turret] -= .5f;
        Ok(Test(0) && b.Events[0].HullKind == Contact2.Jet && v.Pen == 1, "重合通道只抵扣一次已消耗的局部抗力");

        // 让落点不断变化，测通道表占满后的时间与分配。用另一辆没有受损的车。
        var other = Mk(Desert, 88, new Who("za_drg", 0, OX, OZ + 100, C.PI), new Who(Of("t72"), 1, OX, OZ, 0));
        b = other; v = b.Units[1].Veh; sim = Vehicles.Of(b);
        bool gear = false, optics = false;
        for (int i = 0; i < 200; i++)
        {
            byte prev = v.Opt;
            Test(i % 20 * .1f - 1, .1f, seed: i);
            gear |= v.TrackL + v.TrackR > 0;
            if (v.Opt > prev) optics = b.Events.Any(e => e.T == EvT.Msg && e.S.Contains("瞄准镜"));
        }
        Ok(gear && optics && v.Pen == 0 && !v.Dead && v.Alive_ == v.Cs.Length, "未穿透爆震可伤外部件，瞄准镜损伤须报告，不能重复伤到车内");
        const int n = 20000;
        long start = Stopwatch.GetTimestamp(), bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++) Test(i % 20 * .1f - 1, .1f, seed: i);
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Console.WriteLine($"  {n} 次不同落点轮换，{Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.00} 毫秒，分配 {bytes} 字节");
    }

    static void SameSpot()
    {
        var b = Mk(Desert, 88, new Who("za_drg", 0, OX, OZ + 100, C.PI), new Who(Of("t72"), 1, OX, OZ, 0));
        var unit = b.Units[1]; var v = unit.Veh;
        foreach (var u in b.Units) u.Will = false;
        b.Step(); b.Events.Clear();
        var sim = Vehicles.Of(b); var a = b.Ph.Missile("drg");
        var point = v.World(new Vector3(0, v.Hh, v.Hl + 2));
        for (int n = 0; n < 4 && !v.Dead; n++)
        {
            if (!sim.Ray(point, point - v.Az * 6, 0, out var h)) throw new InvalidOperationException("靶车正面未被射线命中");
            var s = new Shot { P = h.P, V = -v.Az * a.V0, Ammo = (short)a.Id, Man = -1, Un = 0, Tgt = 1, Fac = 0 };
            var t = Terminal.Of(a, a.V0);
            var r = b.Rng(n, Use.Wound, 200);
            sim.Hit(h, ref t, s, ref r);
            Console.WriteLine($"  正面同点 {n + 1} 次，部位 {h.Part}，面 {h.Plane}，累计穿透 {v.Pen}，履带 {v.TrackL}/{v.TrackR}，瞄准镜 {v.Opt}，车况 {v.Hp:0.000}");
        }
    }
}
