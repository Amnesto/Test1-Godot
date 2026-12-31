using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 木船的船板、肋骨和船身受力
public static partial class SeaHarmTest
{
    // 一发接一发随机打在船侧，记下第几发以后船就不行了（救不回来、人剩不到四成、船况不到三成）；打满 most 发还行的记 most + 1
    static (float hits, float sunk, float broke, float men, float hull) Batter(string ship, string ammo, int most, int runs, float gap = 4, float hs = .8f, Action<int, Tub> each = null)
    {
        var t = new Tub(ship, hs) { Log = false }; var q = SeaDb.Get.AmmoBy[ammo]; var L = new List<float>(); float sunk = 0, broke = 0, men = 0, hull = 0; for (int i = 0; i < runs; i++)
        {
            t.New(); var s = t.S; var H = s.H; var r = new Rand(7777, i, 0, Use.SeaHarm, 0); int k = 0; bool Out() => s.S != SState.Ok || s.Men.Fit < .4f * s.Men.All || t.D.Condition(s).All < .3f; for (; k < most && !Out(); k++) { float z = r.R(-.42f, .42f) * H.L, y = r.R(-.2f, H.DeckY(z) - .05f); t.Shoot(q, r.R(80, 300), new Vector3(H.HalfAt(z, y) * .9f, y, z), C.PI / 2 + r.R(-.35f, .35f)); t.Go(gap); each?.Invoke(k + 1, t); }
            L.Add(Out() ? k : most + 1); t.Go(900); if (s.S is SState.Sinking or SState.Sunk) sunk++; if (s.F.Broken) broke++; men += 1 - s.Men.Fit / (float)s.Men.All; hull += t.D.Condition(s).Hull;
        }
        return (Med(L), sunk / runs, broke / runs, men / runs, hull / runs);
    }
    // seaharmtest volley ship=my_pen ammo=sb24_ball most=40 n=12 [see=1]
    static void Volley(string[] a)
    {
        foreach (string k in SeaField.Arg(a, "ship", "my_pen,eg_big,nv_big,gk_tri").Split(',')) { bool see = SeaField.Num(a, "see", 0) > 0; int most = (int)SeaField.Num(a, "most", 40), n = (int)SeaField.Num(a, "n", 12); var q = Batter(k, SeaField.Arg(a, "ammo", "sb24_ball"), most, n, SeaField.Num(a, "gap", 4), SeaField.Num(a, "hs", .8f), see ? (i, t) => { if (i % (int)SeaField.Num(a, "step", 5) == 0) Console.WriteLine($"      {i} 发 剩 {t.S.Dmg.Shell?.Worst:0.00} 断 {t.S.Dmg.Shell?.Breaks} 洞 {t.S.Tally.Holes:0.00} 平方米 {t.Line}"); } : null); Console.WriteLine($"    {k,-8} {SeaDb.Get.Ship[k].Name}：中位 {q.hits} 发不行了，沉 {q.sunk * 100:0}% 断 {q.broke * 100:0}% 倒下 {q.men * 100:0}% 船壳剩 {q.hull * 100:0}%"); }
    }
    // 打一仗，看每条船坏成什么样：seaharmtest raid side=gb:nap=b74*1,my:bz=my_pen*3 min=15 sep=700 seed=2
    static void Raid(string[] a)
    {
        var o = SeaField.Opt(SeaField.Arg(a, "side", "gb:nap=b74*1,my:bz=my_pen*3"), null, (uint)SeaField.Num(a, "seed", 2), 120, SeaField.Num(a, "sep", 700)); var b = new SeaBattle(SeaSkirmish.Build(o), true); var n = new Dictionary<(int, EvT), int>(); var y = new Dictionary<int, List<float>>(); int every = (int)(SeaField.Num(a, "every", 120) * SeaC.HZ); for (int i = 1; i <= SeaField.Num(a, "min", 15) * 60 * SeaC.HZ && !b.Over; i++)
        {
            b.Step(); foreach (var e in b.Events) if (e.T is EvT.ShipHole or EvT.Planks or EvT.OarShear or EvT.Breakup or EvT.Split or EvT.Sinking or EvT.Sunk or EvT.Strike or EvT.Taken or EvT.Ram or EvT.HullHit) { int k = e.T == EvT.Ram ? e.B : e.A; n[(k, e.T)] = n.GetValueOrDefault((k, e.T)) + 1; if (e.T == EvT.ShipHole) { if (!y.TryGetValue(k, out var l)) y[k] = l = []; l.Add(e.P.Y); } } b.Events.Clear();
            if (i % every == 0 || b.Over) { Console.WriteLine($"  {b.T:0} 秒 风 {b.Wind.Length():0.0} 浪 {b.Env.Waves.Hs:0.0}"); foreach (var s in b.Ships) { float near = 9e9f; foreach (var q in b.Ships) if (q.Fac != s.Fac && q.Here) near = MathF.Min(near, Vector3.Distance(q.A.O, s.A.O)); Console.WriteLine($"    {s.Id} {s.Name,-8} {s.S} 敌 {near:0} 米 航速 {s.Vel.Length():0.0} 人 {s.Men.Fit}/{s.Men.All} 水 {s.F.Flood:0}/{s.Mass0:0} 吨 干舷 {s.F.Free:0.0} 骨架剩 {s.Dmg.Shell?.Worst ?? 1:0.00} 洞 {s.Tally.Holes:0.00} 况 {b.Sys.Harm.Condition(s).All:0.00} 士气 {s.Men.Heart:0.00} 令 {s.Plan.Act} 射 {s.Tally.Shots} 中 {s.Tally.Hits} | {string.Join(" ", n.Where(q => q.Key.Item1 == s.Id).Select(q => $"{q.Key.Item2} {q.Value}"))}"); } }
        }
        foreach (var (k, l) in y) { l.Sort(); Console.WriteLine($"    {k} 洞的高度：" + string.Join(" ", l.Select(q => q.ToString("0.0")).Take(60))); } if (b.Over) Console.WriteLine("  " + b.Why);
    }
    // seaharmtest timber ship=my_pen：板厚、肋骨、能扛几倍设计浪、切断要多少能量
    static void Timbers(string[] a)
    {
        var keys = SeaField.Arg(a, "ship", "") is { Length: > 0 } one ? one.Split(',') : SeaDb.Get.Ship.Values.Where(t => t.Hull is Hull0.Wood or Hull0.Reed && !t.Fixed).Select(t => t.Key).ToArray(); foreach (string k in keys) { var h = new Tub(k).S.H; var b = Timber.Of(h); int m = b.N / 2; Console.WriteLine($"    {k,-8} {h.T.Name} {h.T.Fam} 长 {h.L:0} 板 {b.T * 1000:0} 毫米 肋骨 {b.Wf * 1000:0}/{b.Sf * 1000:0} 站 {b.N}×{b.Dz:0.00} 板宽 {b.W[m]:0.00} 抗弯 {b.M0[m]:0.000} 立方米 能扛 {b.Safe.Skip(b.N / 5).Take(b.N * 3 / 5).Min():0.0} 倍 切断 {b.Sever / 1e6f:0.0} 兆焦"); }
    }
}