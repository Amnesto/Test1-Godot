using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHarmTest
{
    static void SideGuns()
    {
        var battle = SeaField.Make("bc:in=bc_war*1,qb:in=qb_hon*1", null, 1, serial: true, sep: 2700);
        var own = battle.Ships[0]; var target = battle.Ships[1];
        float Estimate(string key, float distance) => battle.Sys.Shots.Effect(battle.Db.AmmoBy[key], target, distance, .5f * C.PI);
        foreach (float d in new float[] { 300, 500, 1000 })
            Ok(Estimate("s68_hol", d) > Estimate("s68_ball", d) && Estimate("a110_rsh", d) > Estimate("a110_bolt", d),
                $"薄木舷上应优先选能在船内起爆的弹，距离 {d} 米");
        // 走真实接敌流程。第一次掠过就要用上近舷火力，不能只靠头尾追击炮打完全程。
        int ports = 0;
        while (battle.T < 540 && !battle.Over && target.S == SState.Ok && ports < 6)
        {
            int first = battle.Shots.Next;
            battle.Step();
            foreach (ref readonly var r in battle.Shots.Span)
                if (r.Id >= first && r.Ship == own.Id && r.Arm == Weap.Gun && r.Mount >= 0
                    && own.H.Mounts[r.Mount].K == MountK.Port) ports++;
            battle.Events.Clear();
        }
        Ok(ports >= 6 || target.S != SState.Ok, $"首次接敌只有 {ports} 门舷炮开火");
    }

    // 双方照常机动射击。只记到一方退出战斗，免得把沉船动画期间的补射算进去。
    // seaharmtest duel side=bc:in=bc_war*1,qb:in=qb_hon*1 sep=2700 n=32
    static void Duel(string[] a)
    {
        string side = SeaField.Arg(a, "side", "bc:in=bc_war*1,qb:in=qb_hon*1");
        int seed = (int)SeaField.Num(a, "seed", 1), n = (int)SeaField.Num(a, "n", 8);
        float sep = SeaField.Num(a, "sep", 2700), stop = SeaField.Num(a, "min", 40) * 60;
        Console.WriteLine("seed\tsec\tfirst\tshots\thits\tstate\tbroken\twater\tholes\tcrew\tback\tself\tloads\tfirstHit\ttenth");
        for (int k = seed; k < seed + n; k++)
        {
            var b = new SeaBattle(SeaSkirmish.Build(SeaField.Opt(side, null, (uint)k, 120, sep)), true);
            if (b.Ships.Length != 2) throw new ArgumentException("duel 限一对一");
            var s = b.Ships[0]; var t = b.Ships[1];
            int last = 0; float first = -1, hit = -1, tenth = -1;
            var loads = new Dictionary<string, int>();
            while (b.T < stop && !b.Over && s.S == SState.Ok && t.S == SState.Ok)
            {
                b.Step();
                if (s.Tally.Shots > 0 && first < 0) first = b.T;
                if (s.Tally.Hits > 0 && hit < 0) hit = b.T;
                if (s.Tally.Shots >= 10 && tenth < 0) tenth = b.T;
                foreach (ref readonly var q in b.Shots.Span)
                {
                    if (q.Id <= last || q.Ship != s.Id || q.Arm != Weap.Gun) continue;
                    string key = b.Db.AmmoOf(q.Ammo).Key;
                    loads[key] = loads.GetValueOrDefault(key) + 1;
                }
                last = b.Shots.Next - 1;
                b.Events.Clear();
            }
            Console.WriteLine($"{k}\t{b.T:0.0}\t{first:0.0}\t{s.Tally.Shots}\t{s.Tally.Hits}\t{t.S}\t{t.F.Broken}\t{t.F.Flood:0.0}\t{t.Tally.Holes:0.00}\t{t.Men.Fit}\t{s.Tally.Holes:0.00}\t{s.S}\t{string.Join(",", loads.Select(q => $"{q.Key}={q.Value}"))}\t{hit:0.0}\t{tenth:0.0}");
        }
    }
}
