using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

public static partial class Calib
{
    // setup 只选一次网页部署。seed 是本轮第一个随机序号，后续各局不再重新选兵或摆阵。
    static int Series(Dictionary<string, string> args)
    {
        string Arg(string k, string d = "") => args.GetValueOrDefault(k, d);
        string map = Arg("map"), era = Arg("era");
        if (map == "" || !int.TryParse(Arg("setup", "1"), out int setup) || setup < 0 ||
            !int.TryParse(Arg("seed", "1"), out int first) || first < 0 ||
            !int.TryParse(Arg("count", "20"), out int count) || count < 1 || (long)first + count - 1 > int.MaxValue ||
            !int.TryParse(Arg("n", "4"), out int threads) || threads < 1)
        {
            Console.WriteLine("calib series map=廊坊 [era=bx] [setup=1] [seed=1] [count=20] [n=4] [out=目录]");
            return 1;
        }
        var matches = Rows("setup_*.json").Where(e => J.S(e, "id") == map && J.I(e, "seed") == setup &&
            (era == "" || J.S(e, "era") == era)).Take(2).ToArray();
        if (matches.Length != 1)
        {
            Console.WriteLine(matches.Length == 0 ? $"没有开局 {era} {map} {setup}" : $"同名开局 {map} {setup}，请指定 era");
            return 1;
        }

        var e = matches[0];
        var start = SetupOf(e, BattleSeed(first));
        var sides = start.Factions;
        if (sides.Count != 2) { Console.WriteLine("需要双方会战开局"); return 1; }
        string Name(int i) => GameDb.Get.Nat[sides[i].Nation].Name;
        int Men(int i) => sides[i].Units.Sum(u => u.Men);
        Console.WriteLine($"{J.S(e, "era")} {map} 固定开局 {setup}  随机序号 {first}…{first + count - 1}");
        for (int i = 0; i < 2; i++)
        {
            string role = start.Rule == Rule.Hold ? sides[i].Attacker ? "进攻" : "防守" : "遭遇战";
            Console.WriteLine($"方{i} {Name(i)} {role} {sides[i].Units.Count} 队 {Men(i)} 人");
        }
        var results = new Res[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = threads },
            i => results[i] = Fight(e, first + i, true));
        foreach (var r in results.Where(r => r.Err != null)) Console.WriteLine($"第 {r.Seed} 局出错 {r.Err}");
        if (results.Any(r => r.Err != null)) return 1;

        static string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var csv = new StringBuilder("era,map,setup,seed,battleSeed,nat0,nat1,def,men0,men1,win,t,first,loss0,loss1,own0,own1,shot,gun,melee,tram,other,why\n");
        foreach (var r in results)
        {
            csv.Append($"{r.Era},{Quote(map)},{setup},{r.Seed},{BattleSeed(r.Seed)},{sides[0].Nation},{sides[1].Nation},{r.Def},{Men(0)},{Men(1)},");
            csv.Append($"{r.Win},{N(r.T)},{N(r.First)},{N(r.Loss[0], "0.0000")},{N(r.Loss[1], "0.0000")},{r.Own[0]},{r.Own[1]},");
            csv.Append($"{string.Join(',', r.Cause.Select(x => N(x, "0.0000")))},{Quote(r.Why)}\n");
        }
        string dir = Arg("out", Path.Combine(Paths.Data, "local", "calib"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "series.csv"), csv.ToString(), new UTF8Encoding(true));
        for (int i = 0; i < 2; i++)
            Console.WriteLine($"{Name(i)} 胜 {results.Count(r => r.Win == i)}/{count}  平均减员 {P(Mean(results.Select(r => r.Loss[i])))}  平均误伤 {results.Average(r => r.Own[i]):0.0}");
        Console.WriteLine($"平局 {results.Count(r => r.Win < 0)}  平均时长 {results.Average(r => r.T):0.0} 秒");
        return 0;
    }
}
