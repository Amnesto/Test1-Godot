using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 指挥这一组的自检：seamindtest [组名…]，不写就全跑。seamindtest watch side=gk:gp=gk_tri*1,pe:gp=…*1 [every=100] [to=600] 看几条船一步步怎么走
public static partial class SeaMindTest
{
    static int _n, _bad; static void Ok(bool b, string what) { _n++; if (!b) { _bad++; if (_bad < 40) Console.WriteLine("  不对：" + what); } }
    static void Near(float got, float want, float by, string what) => Ok(MathF.Abs(got - want) <= by, $"{what}：得到 {got:0.###}，应当是 {want:0.###}");

    public static int Run(string[] a)
    {
        if (a.Contains("watch")) return Watch(a); var all = new (string, Action)[] { ("angles", Angles), ("quits", Quits), ("forms", Forms), ("depths", Depths), ("buys", Buys), ("headon", HeadOn), ("orders", Orders), ("named", Named), ("odd", Odd), ("busy", Busy), ("speed", Speed), ("same", Same), ("ends", Ends), ("traf", Trafalgar) }; foreach (var (k, f) in all) if (!all.Any(q => a.Contains(q.Item1)) || a.Contains(k)) { int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); f(); Console.WriteLine($"{k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); } Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }

    static string Why(SeaBattle b, int i) { var s = b.Ships[i]; var c = b.Sys.Harm.Condition(s); return $"（浮 {1 - c.Flood:0.00} 倾 {s.F.List:0.00} 炮 {c.Guns:0.00} 身 {c.Hull:0.00} 火 {s.W.Fire:0.00} 机 {s.W.Engine:0.00} 战力 {s.Str:0.00}）"; }
    static int Watch(string[] a)
    {
        string scene = SeaField.Arg(a, "scene", null); var b = scene != null ? new SeaBattle(SeaSkirmish.Build(new SeaSkirmish.Options { Scenario = scene, Seed = (uint)SeaField.Num(a, "seed", 1) }), !a.Contains("par")) : SeaField.Make(SeaField.Arg(a, "side", "gk:gp,pe:gp"), SeaField.Arg(a, "map", null), (uint)SeaField.Num(a, "seed", 1), true, 120, SeaField.Num(a, "sep", 0)); int every = (int)SeaField.Num(a, "every", 100), who = (int)SeaField.Num(a, "who", -1); float to = SeaField.Num(a, "to", 600), from = SeaField.Num(a, "after", 0);
        if (a.Contains("hulls")) { foreach (var s in b.Ships) Console.WriteLine($"{s.Id,3} {s.Name,-14} {s.T.Id,-8} 宽 {s.T.B:0.0} 排水 {s.T.Disp:0} 吃水 {s.T.Dr:0.0} 干舷 {s.H.Fb:0.0}（资料 {s.T.Fb:0.0}） 炮高 {(s.H.Mounts.Length > 0 ? s.H.Mounts.Min(q => q.P.Y) : 0):0.0}..{(s.H.Mounts.Length > 0 ? s.H.Mounts.Max(q => q.P.Y) : 0):0.0} 船壳 {s.H.Skin * 1000:0} 毫米（木船旧算法 {12 * s.T.B + 100:0}） 舱 {s.Comps.Length} 甲条 {string.Join(" ", s.H.Plates.Take(4).Select(q => $"{q.Place}:{q.Mm:0}@{q.Y0:0.0}..{q.Y1:0.0}"))}"); return 0; }
        if (a.Contains("float")) { int at = 0; foreach (var q in a) if (q.StartsWith("who=")) at = int.Parse(q[4..]); var s = b.Ships[at]; Console.WriteLine($"{s.Name} {s.T.Id} 干舷 {s.H.Fb:0.0} 稳心高 {s.F.Gm:0.00}"); while (b.T < to && !b.Over && s.Here) { b.Step(); if (b.Tick % 300 == 0) { float w = 0, hole = 0, hy = 0; foreach (var c in s.Comps) { w += c.Water; hole += c.Hole; hy += c.Hole * c.HoleY; } Console.WriteLine($"{b.T,6:0} 横倾 {s.F.List * 57.3f,5:0.0}° 吃水 {s.F.Draft:0.00} 余干舷 {s.F.Free,5:0.00} 水 {w,5:0} 吨 洞 {hole:0.000} 平方米（高 {(hole > 0 ? hy / hole : 0):0.00}） 人 {s.Men.Fit:0}/{s.Men.All} 速 {s.Way.V:0.0} {s.S}"); } } return 0; }
        var run = new int[b.Ships.Length]; var note = new string[b.Ships.Length]; var tot = new Dictionary<string, int>(); if (a.Contains("runs")) { while (b.T < to && !b.Over) { b.Step(); foreach (var s in b.Ships) { if (s.M.Run && run[s.Id] == 0 && s.Plan.Tgt >= 0) { run[s.Id] = b.Tick; var q = b.Ships[s.Plan.Tgt]; note[s.Id] = $"距 {s.To(q):0} 我速 {s.Way.V:0.0} 它速 {q.Way.V:0.0} 夹角 {MathF.Abs(M0.Wrap(SeaM.Head(q.P.X, q.P.Z, s.P.X, s.P.Z) - q.P.Dir)):0.0} 气 {s.Way.Puff:0.00}"; } if (!s.M.Run && run[s.Id] > 0) { string how = "空"; if (note[s.Id].Contains('撞')) how = "撞上"; else if (note[s.Id].Contains('碰')) how = "碰"; tot[how] = tot.GetValueOrDefault(how) + 1; Console.WriteLine($"{b.T,6:0} {s.Id,3} {how} {(b.Tick - run[s.Id]) * .1f:0} 秒 {note[s.Id]}  末速 {s.Way.V:0.0}"); run[s.Id] = 0; } } foreach (var e in b.Events) if (e.T is EvT.Ram or EvT.Bump) foreach (int i in new[] { e.A, e.B }) if ((uint)i < run.Length && run[i] > 0) note[i] += (e.T == EvT.Ram && e.A == i ? " 撞" : " 碰") + $"{(e.A == i ? e.B : e.A)}({e.F:0.0},{e.G:0.00})"; b.Events.Clear(); } Console.WriteLine(string.Join(" ", tot)); Console.WriteLine(SeaField.Line(b)); return 0; }
        while (b.T < to && !b.Over) { b.Step(); if (b.T >= from) foreach (var e in b.Events) if (e.T is EvT.Ram or EvT.Bump or EvT.Grapple or EvT.Ungrapple or EvT.Taken or EvT.Sunk or EvT.Strike or EvT.Signal or EvT.TorpGo or EvT.TorpHit or EvT.Aground or EvT.Withdrew && (who < 0 || e.A == who || e.B == who)) Console.WriteLine($"   {b.T,6:0.0} {e.T} {e.A} {e.B} F {e.F:0.0} G {e.G:0.0} {e.S}" + (e.S != null && e.S.EndsWith("战列") ? Why(b, e.A) : "")); b.Events.Clear(); if (b.Tick % every != 0 || b.T < from) continue; if (a.Contains("hist")) { Console.WriteLine($"{b.T,5:0} " + string.Join("  ", b.Ships.Where(s => s.Fights).GroupBy(s => s.S == SState.Prize ? "俘" : s.Gun.Hooks > 0 ? "钩着" : $"{s.Set.Part}{s.Plan.Act}{(s.M.How != Way2.None ? "/" + s.M.How : "")}{(s.M.Tired ? "歇" : s.M.Run ? "冲" : s.M.Out ? "拉开" : "")}").OrderByDescending(g => g.Count()).Select(g => $"{g.Key}:{g.Count()}({g.Average(s => s.Way.V):0.0})")) + $"  力气 {b.Ships.Where(s => s.Fights).Average(s => s.Way.Puff):0.00}"); continue; } foreach (var s in b.Ships) { if (!s.Here || who >= 0 && s.Id != who) continue; ref var p = ref s.Plan; var t = p.Tgt >= 0 ? b.Ships[p.Tgt] : null; Console.WriteLine($"{b.T,5:0} {s.Id,3} {s.T.Key,-8} {s.S} {s.M.Mode} {p.Act,-6} {s.M.How,-5} 冲{(s.M.Run ? 1 : 0)} ({s.P.X,6:0},{s.P.Z,6:0}) 速 {s.Way.V,5:0.0}/{MathF.Min(99, p.Speed),4:0.0} 向 {s.P.Dir * 57.3f,5:0}→{p.Dir * 57.3f,5:0}" + (t == null ? "" : $" 目标 {t.Id} 距 {s.To(t),5:0} 方位 {s.Bearing(t.P.X, t.P.Z) * 57.3f,5:0} 它的方位 {t.Bearing(s.P.X, s.P.Z) * 57.3f,5:0} 它速 {t.Way.V:0.0}") + $" 人 {s.Men.Fit}/{s.Men.All} 力 {s.Str:0.00} 气 {s.Way.Puff:0.0} 水 {s.F.Flood:0}"); } }
        Console.WriteLine(SeaField.Line(b) + (b.Over ? " 结束 " + b.Why : "")); return 0;
    }
}
