using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 搭一场海战：各组的自检都从这里开场，写法一样，出了错别人照抄一行就能重演。sides 的写法见 SeaSkirmish.Parse，和 sea=1 side=… 是同一个
public static class SeaField
{
    public static SeaSkirmish.Options Opt(string sides, string map = null, uint seed = 1, float min = 120, float sep = 0)
    {
        var db = SeaDb.Get; var o = new SeaSkirmish.Options { Map = map == null ? db.Maps[0] : db.Map[map], Seed = seed, Minutes = min, Sep = sep }; o.Sides.AddRange(SeaSkirmish.Parse(sides)); return o;
    }
    public static SeaBattle Make(string sides, string map = null, uint seed = 1, bool serial = false, float min = 120, float sep = 0) => new(SeaSkirmish.Build(Opt(sides, map, seed, min, sep)), serial);
    // 这个年代有海军、也有船可买的国家里的第 i 个，不够就轮回来（冷战只有四国）：同一国可以有好几方，各自一队
    public static string Nat(string era, int i) { var L = SeaDb.Get.Navies.Where(q => q.Era == era && Buyable(q.Nat, era).Any()).Select(q => q.Nat).ToArray(); return L.Length > 0 ? L[i % L.Length] : throw new Exception($"{era} 没有一国有船"); }
    static IEnumerable<ShipType> Buyable(string nat, string era) => SeaDb.Get.ShipsOf(nat, era).Where(q => !q.Fixed && !q.OwnOnly && !q.LocalOnly);
    // 全场 n 条船、k 方、各方轮着用这几个年代
    public static string Big(int k, int n, params string[] eras) { return string.Join(",", Enumerable.Range(0, k).Select(i => { string e = eras[i % eras.Length], nat = Nat(e, i); var L = Buyable(nat, e).Take(4).ToArray(); int per = n / k; return $"{nat}:{e}=" + string.Join("+", L.Select((t, j) => $"{t.Key}*{(per / L.Length + (j < per % L.Length ? 1 : 0)) / Math.Max(1, t.Pack)}").Where(q => !q.EndsWith("*0"))); })); }
    // 推进 sec 秒。每 every 步叫一次 see（看状态、比哈希）；事件不留就清掉
    public static void Run(SeaBattle b, float sec, Action<SeaBattle> see = null, int every = 100, List<Ev> keep = null) { int n = (int)MathF.Round(sec * SeaC.HZ); for (int i = 0; i < n && !b.Over; i++) { b.Step(); keep?.AddRange(b.Events); b.Events.Clear(); if (see != null && b.Tick % every == 0) see(b); } }
    public static ulong Hashes(SeaBattle b, float sec) { ulong h = 17; Run(b, sec, q => h = h * 1099511628211 ^ q.Hash()); return h * 31 ^ b.Hash(); }
    public static string Line(SeaBattle b) => $"{b.T:0} 秒  " + string.Join("  ", b.Fac.Select(f => $"{f.Name} 剩 {f.Ships.Count(i => b.Ships[i].S == SState.Ok)}/{f.Ships.Length} 战力 {f.Str:0.00}")) + $"  弹 {b.Shots.N} 雷 {b.Torps.N} 机 {b.Planes.N} 导弹 {b.Msls.N}";

    public static string Arg(string[] a, string k, string d) { foreach (var s in a) if (s.StartsWith(k + "=")) return s[(k.Length + 1)..]; return d; }
    public static float Num(string[] a, string k, float d) => float.Parse(Arg(a, k, d.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
}

// 命令行打一场看过程：searun side=fr:nap,gb:nap map=… seed=1 min=60 say=1 stub=guns,mind
public static class SeaRun
{
    public static int Run(string[] a)
    {
        SeaParts.Stubs = SeaField.Arg(a, "stub", ""); var b = SeaField.Make(SeaField.Arg(a, "side", "fr:nap,gb:nap"), SeaField.Arg(a, "map", null), (uint)SeaField.Num(a, "seed", 1), a.Contains("serial"), SeaField.Num(a, "limit", 120), SeaField.Num(a, "sep", 0)); bool say = a.Contains("say=1") || a.Contains("say"); var n = new SortedDictionary<EvT, int>(); var sw = Stopwatch.StartNew(); float to = SeaField.Num(a, "min", 60) * 60;
        Console.WriteLine($"{b.Setup.Title}  半径 {b.R:0} 米  {b.Ships.Length} 条船 {b.Mounts.Length} 座炮 {b.Comps.Length} 个舱"); foreach (var (k, o, stub) in b.Sys.List()) Console.Write($"{k}:{(stub ? "替身" : o.GetType().Name)}  "); Console.WriteLine();
        while (b.T < to && !b.Over) { b.Step(); foreach (var e in b.Events) { n[e.T] = n.GetValueOrDefault(e.T) + 1; if (say && e.T is EvT.Contact or EvT.Taken or EvT.Strike or EvT.Sinking or EvT.Sunk or EvT.Magazine or EvT.TorpHit or EvT.MslHit or EvT.Over or EvT.Msg) Console.WriteLine($"  {e.Time,7:0.0} {e.T} {e.A} {e.B} {e.C} {e.S}"); } b.Events.Clear(); if (b.Tick % 3000 == 0) Console.WriteLine(SeaField.Line(b)); }
        Console.WriteLine(SeaField.Line(b)); Console.WriteLine(b.Over ? $"结束：{(b.Winner < 0 ? "平局" : string.Join("、", b.Fac.Where(f => f.Team == b.Winner).Select(f => f.Name)) + " 胜")}，{b.Why}" : "没打完"); Console.WriteLine(string.Join(" ", n.Select(q => $"{q.Key}:{q.Value}"))); Console.WriteLine($"每步 {sw.Elapsed.TotalMilliseconds / Math.Max(1, b.Tick):0.000} 毫秒"); return 0;
    }
}
