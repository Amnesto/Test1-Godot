using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Era.Sim;

namespace Era.Bench;

// 用校准程序的开局追踪每一队的命令和火力。不写校准表。
// battletrace 廊坊 1 [采样间隔秒] [最多秒数]。间隔为 0 时只打印结算。
public static class BattleTrace
{
    sealed class Detail
    {
        public int Shots, Aimed, Ready, Moving, Guns, Can, Duds, Air, Skipped;
        public float First = -1, Break = -1, Distance;
        public readonly Dictionary<int,int> Ammo = [];
    }

    public static int Run(string[] a)
    {
        if (a.Length < 1) { Console.WriteLine("battletrace 地图编号 [种子] [采样间隔秒] [最多秒数]"); return 1; }
        int Arg(int i, int d) => a.Length > i ? int.Parse(a[i]) : d;
        int seed = Arg(1, 1), every = Arg(2, 0), limit = Arg(3, 1205);
        foreach (var file in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "setup_*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var e in doc.RootElement.EnumerateArray())
                if (J.S(e, "id") == a[0] && J.I(e, "seed") == seed)
                {
                    RunOne(new Battle(Calib.SetupOf(e, (uint)seed * 1013 + 7)) { Serial = true }, every, limit);
                    return 0;
                }
        }
        Console.WriteLine($"没有记录 {a[0]} {seed}");
        return 1;
    }

    static void RunOne(Battle b, int every, int limit)
    {
        var row = b.Units.Select(u => new Detail()).ToArray();
        if (every > 0) Console.WriteLine("秒 队 兵种 状态 命令 阵形 x z 余人 士气 压制 目标 距离 累计发射 击倒");
        while (!b.Over && b.Tick < limit * C.HZ)
        {
            b.Step();
            foreach (var ev in b.Events)
            {
                if (ev.T == EvT.Airburst && ev.A >= 0) row[ev.A].Air++;
                if (ev.T == EvT.Gun && ev.S == "can") row[ev.A].Can++;
            }
            b.Events.Clear();
            foreach (var u in b.Units)
            {
                var r = row[u.Id];
                if (u.State is UState.Rout or UState.Gone && r.Break < 0) r.Break = b.T;
                if (u.Fights)
                {
                    if (u.Speed > .15f) r.Moving++;
                    if (u.Tgt != null) r.Aimed++;
                    if (u.CanFire) r.Ready++;
                    if (u.Guns != null) foreach (var g in u.Guns)
                    {
                        if (g.Set && !g.Moving && !g.Dead && g.Crew > 0) r.Guns++;
                        if (u.CanFire && g.Set && g.Tm <= 0 && g.Crew > 0 && !g.Dead && !g.Moving) r.Skipped++;
                    }
                }
                foreach (var s in u.Out.Shots)
                {
                    r.Shots++;
                    if (r.First < 0) r.First = b.T;
                    if (s.Dud) r.Duds++;
                    r.Distance += u.TgtD;
                    r.Ammo[s.Ammo] = r.Ammo.GetValueOrDefault(s.Ammo) + 1;
                }
                if (every > 0 && b.Tick % (every * C.HZ) == 0 && u.Here)
                    Console.WriteLine($"{b.T:0} {u.Id} {u.Kind} {u.State} {u.Order.T} {u.Form} {u.X:0} {u.Z:0} {u.N} {u.Morale:0} {u.Sup:0} {u.Tgt?.Id ?? -1} {u.TgtD:0} {r.Shots} {u.Kills}");
            }
        }
        Console.WriteLine($"{b.Setup.Title} {b.Seed} {b.T:0.0}秒 胜方 {b.Winner} {b.Why}");
        foreach (var f in b.Report().Sides)
            Console.WriteLine($"{f.Nation} 倒下{f.Lost}/{f.Men} 伤因 {string.Join('/', f.Causes)} 误伤友方{f.Own}");
        Console.WriteLine("队 兵种 余人 击倒 误伤 初射秒 溃退秒 移动秒 有目标秒 可射秒 放列门秒 待发门秒 发射 均距 霰弹 哑弹 空炸 弹种");
        foreach (var u in b.Units)
        {
            var r = row[u.Id];
            var ammo = string.Join(' ', r.Ammo.Select(k => $"{b.Ph.Ammo[k.Key].Key}={k.Value}"));
            Console.WriteLine($"{u.Id} {u.Kind} {u.N} {u.Kills} {b.TallyOf(u.Id).Own} {r.First:0.0} {r.Break:0.0} {r.Moving*C.DT:0} {r.Aimed*C.DT:0} {r.Ready*C.DT:0} {r.Guns*C.DT:0} {r.Skipped*C.DT:0} {r.Shots} {r.Distance/Math.Max(1,r.Shots):0} {r.Can} {r.Duds} {r.Air} {ammo}");
        }
    }
}
