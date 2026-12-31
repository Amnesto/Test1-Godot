using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 每个年代挑两张有陆地的真海图，两方各二十条真船、真舰长、真瞭望打十分钟：自家撞不撞、搁不搁浅、有没有动不了的、摇得离不离谱
public static partial class SeaMoveTest
{
    static bool Hooked(SeaBattle b, int id) { var g = b.Sys.Guns; for (int i = 0; i < g.LinkN; i++) if (!g.Links[i].Dead && (g.Links[i].A == id || g.Links[i].B == id)) return true; return false; }
    sealed class Cruise { public string Name; public int Friend, Hard, EndFriend, EndHard, Placed, Wreck, Drift, Foe, Ground, Stuck, Still, N; public float Roll, Pitch, Fast, Hit; public bool Bad; public List<string> Say = []; }
    static Cruise Sail(string era, string map, uint seed, float min)
    {
        var b = SeaField.Make(SeaField.Big(2, 40, era), map, seed, true); var c = new Cruise { Name = $"{era} {b.Setup.Map} 半径 {b.R / 1000:0} 公里", N = b.Ships.Length }; var ev = new List<Ev>(); var owner = b.Ships.Select(s => s.Own).ToArray(); var way = new float[b.Ships.Length]; var asked = new int[b.Ships.Length]; var lame = new float[b.Ships.Length]; Array.Fill(lame, 1e9f);
        SeaField.Run(b, min * 60, q => { foreach (var s in q.Ships) { if (lame[s.Id] > 1e8f && (!s.Fights || s.S != SState.Ok || MathF.Max(s.W.Engine, s.T.Prop == Prop.Sail ? s.W.SailK : 0) < .3f || s.W.Rudder < .3f || s.W.RudderJam || s.Hands < .3f * s.Men.All)) lame[s.Id] = q.T; if (!s.Here) continue; if (!float.IsFinite(s.P.X + s.P.Y + s.P.Z + s.P.Dir + s.P.Roll + s.P.Pitch + s.Way.V)) c.Bad = true; way[s.Id] += MathF.Abs(s.Way.V); if (s.Fights && s.Plan.Speed > 1 && !s.Way.Aground && s.W.Engine > .5f && s.W.SailK > .5f && !Hooked(q, s.Id)) asked[s.Id]++; if (s.Fights && MathF.Abs(s.F.List) < .05f) { c.Roll = MathF.Max(c.Roll, MathF.Abs(s.P.Roll)); c.Pitch = MathF.Max(c.Pitch, MathF.Abs(s.P.Pitch)); } float top = MathF.Max(MathF.Max(s.Keel.Vm, s.Keel.VSail), .5f); c.Fast = MathF.Max(c.Fast, MathF.Abs(s.Way.V) / top); } }, 10, ev);
        // 按事件顺序跟踪归属，靠帮后夺到的敌船不能把先前的撞击变成友撞。另报按终局回算的旧值供对照。
        foreach (var e in ev)
        {
            if (e.T == EvT.Taken) { owner[e.A] = e.Fac; continue; }
            if (e.T == EvT.Aground)
            {
                if (e.Time < 5) { c.Placed++; continue; }
                if (e.Time >= lame[e.A] - 1) { c.Wreck++; continue; }
                c.Ground++; if (c.Say.Count < 14) c.Say.Add($"{e.Time:0} 秒 #{e.A} {b.Ships[e.A].T.Name} 搁浅 {e.F:0.0} 米每秒");
            }
            if (e.T is not (EvT.Bump or EvT.Ram) || e.A < 0 || e.B < 0) continue;
            var x = b.Ships[e.A]; var y = b.Ships[e.B]; bool drift = e.Time >= MathF.Min(lame[x.Id], lame[y.Id]) - 1;
            if (!b.Foe(x, y) && !drift) { c.EndFriend++; if (e.F > 2) c.EndHard++; }
            if (b.Foe(owner[e.A], owner[e.B])) { c.Foe++; continue; }
            if (drift) { c.Drift++; continue; }
            c.Friend++; if (e.F > 2) c.Hard++; c.Hit = MathF.Max(c.Hit, e.F);
            if (c.Say.Count < 6) c.Say.Add($"{e.Time:0} 秒 #{x.Id} {x.T.Name} 碰 #{y.Id} {y.T.Name} {e.F:0.0} 米每秒");
        }
        if (b.Ships.Any(s => owner[s.Id] != s.Own)) throw new InvalidOperationException("夺船记录与终局不符");
        foreach (var s in b.Ships) { if (s.Way.Aground) c.Stuck++; if (asked[s.Id] > 200 && way[s.Id] / Math.Max(1, asked[s.Id]) < .3f) { c.Still++; if (c.Say.Count < 6) c.Say.Add($"#{s.Id} {s.T.Name} 想走走不动：{s.Way.V:0.00} 米每秒，要 {s.Plan.Speed:0.0}，舵 {s.Helm.Speed:0.0}，{s.S} {s.Plan.Act}"); } } return c;
    }
    static void Watch(string era, string map, int id, float from = 0, float till = 600, int seed = 5)
    {
        var b = SeaField.Make(SeaField.Big(2, 40, era), map, (uint)seed, true); var m = SeaDb.Get.Map[map]; Console.WriteLine($"  {map} {m.Name} 半径 {b.R:0} 风从 {m.WindFrom:0} 度来 {b.Wind.Length() / SeaC.Knot:0.0} 节 浪 {b.Env.Waves.Hs:0.0} 米 基深 {m.Base:0}");
        { var s = b.Ships[id]; var k = s.Keel; var mo = (Motion)b.Sys.Motion; Console.WriteLine($"  满帆 {k.VSail / SeaC.Knot:0.0} 节，帆 {k.Sails:0} 平米，排水 {k.M / 1000:0} 吨，三角帆 {k.Late:0.00}，逃 {s.NoGo * 57.3f:0} 度；离风 " + string.Join(" ", Enumerable.Range(4, 14).Select(i => $"{i * 10}:{mo.Top(s, MathF.Atan2(-b.Wind.X, -b.Wind.Z) + i * .17453f) / SeaC.Knot:0.00}")) + " 节"); }
        SeaField.Run(b, till, q => { var s = q.Ships[id]; if (q.T >= from) Console.WriteLine($"  {q.T:0} {s.T.Key} ({s.P.X:0},{s.P.Z:0}) 向 {s.P.Dir * 57.3f:0} 风眼 {MathF.Atan2(-q.Wind.X, -q.Wind.Z) * 57.3f:0} 航速 {s.Way.V:0.00} 横 {s.Way.Side:0.00} 转 {s.Way.Turn * 57.3f:0.00} 想去 {s.Plan.Dir * 57.3f:0} {s.Plan.Speed:0.0} {s.Plan.Act}，舵令 {s.Helm.Dir * 57.3f:0} {s.Helm.Speed:0.0} 堵 {s.Helm.Block}，帆 {s.Way.Sail:0.00}/{s.SailTo:0.00} 满 {s.Way.Fill:0.00} 桁 {s.Way.Brace * 57.3f:0} 剩 {s.Canvas:0.00} 逃 {s.NoGo * 57.3f:0} 舷 {s.Tack} 兜 {s.Wear} 水深 {q.Map.Depth(s.P.X, s.P.Z):0.0} 吃水 {s.F.Draft:0.0} 搁 {s.Way.Aground} 离浅 {(s.Roads.Open ? 9999 : s.Roads.Far(s.P.X, s.P.Z)):0} 人 {s.Hands}/{s.Men.All} 帆位 {s.Manned(Post.Sail):0.00}"); }, 300);
    }
    static void Pair(string[] a)
    {
        int i = int.Parse(a[2]), j = int.Parse(a[3]); var b = SeaField.Make(SeaField.Big(2, 40, a[0]), a[1], uint.Parse(a[4]), true); SeaField.Run(b, float.Parse(a[5]), q => { Console.Write($"{q.T,4:0} "); foreach (int n in new[] { i, j }) { var s = q.Ships[n]; Console.Write($"#{n} ({s.P.X,6:0},{s.P.Z,6:0}) 向 {s.P.Dir * 57.3f,4:0} 速 {s.Way.V,4:0.0} 转 {s.Way.Turn * 57.3f,5:0.00} 想 {s.Plan.Dir * 57.3f,4:0} {s.Plan.Speed,4:0.0} 舵 {s.Helm.Dir * 57.3f,4:0} {s.Helm.Speed,4:0.0}{(s.Helm.Block ? "堵" : "")} 气 {s.Way.Puff:0.00} 桨 {s.Way.OarL:0.0}/{s.Way.OarR:0.0} 人 {s.Hands} 邻 {q.Ships.Where(z => z != s && z.Here).Min(z => s.To(z)):0} 深 {q.Map.Depth(s.P.X, s.P.Z),3:0} 离浅 {(s.Roads.Open ? 9999 : s.Roads.Far(s.P.X, s.P.Z)),4:0} | "); } Console.WriteLine($"隔 {q.Ships[i].To(q.Ships[j]):0}"); }, a.Length > 6 ? int.Parse(a[6]) : 60);
    }
    static void Fleets()
    {
        if (Environment.GetCommandLineArgs().FirstOrDefault(q => q.StartsWith("watch=")) is string wt) { var a = wt[6..].Split(','); Watch(a[0], a[1], int.Parse(a[2]), a.Length > 3 ? float.Parse(a[3]) : 0, a.Length > 4 ? float.Parse(a[4]) : 600, a.Length > 5 ? int.Parse(a[5]) : 5); return; }
        if (Environment.GetCommandLineArgs().FirstOrDefault(q => q.StartsWith("pair=")) is string pr) { Pair(pr[5..].Split(',')); return; }
        var db = SeaDb.Get; if (!db.Real) { Console.WriteLine("    没有真资料，跳过"); return; } var jobs = new List<(string era, string map)>(); foreach (var e in GameDb.Get.SeaEras) { if (!db.Navies.Any(n => n.Era == e.Key)) continue; var M = db.Maps.Where(m => Array.IndexOf(m.Eras, e.Key) >= 0 && m.Land.Length > 0).ToArray(); if (M.Length == 0) continue; jobs.Add((e.Key, M[0].Key)); if (M.Length > 1) jobs.Add((e.Key, M[^1].Key)); }
        float len = SeaField.Num(Environment.GetCommandLineArgs(), "min", 10); int more = int.Parse(SeaField.Arg(Environment.GetCommandLineArgs(), "seeds", "1")), nj = jobs.Count; var R = new Cruise[nj * more]; Parallel.For(0, R.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => R[i] = Sail(jobs[i % nj].era, jobs[i % nj].map, (uint)(i % nj + 3 + i / nj * 100), len)); int ships = 0, friend = 0, ground = 0, hard = R.Sum(c => c.Hard);
        foreach (var c in R) { ships += c.N; friend += c.Friend; ground += c.Ground; Console.WriteLine($"    {c.Name}：{c.N} 条，自家碰 {c.Friend}（最快 {c.Hit:0.0}），和敌船碰 {c.Foe}，搁浅 {c.Ground}（还搁着 {c.Stuck}）{(c.Placed > 0 ? $"，开场就摆在浅滩上的 {c.Placed}" : "")}{(c.Wreck + c.Drift > 0 ? $"，打残了的船漂上滩 {c.Wreck}、和自己人碰 {c.Drift}" : "")}，走不动 {c.Still}；最多摇 {c.Roll * 57.3f:0} 度、纵摇 {c.Pitch * 57.3f:0} 度，最快是最高航速的 {c.Fast:0.00}"); foreach (var s in c.Say) Console.WriteLine("        " + s); Ok(!c.Bad, c.Name + " 出了非数"); Ok(c.Still == 0, $"{c.Name} 有 {c.Still} 条船想走走不动"); In(c.Fast, .1, 1.35, c.Name + " 最快是最高航速的几倍"); In(c.Roll * 57.3f, 0, 45, c.Name + " 最多摇几度"); }
        Console.WriteLine($"    按终局阵营回算，自家碰 {R.Sum(c => c.EndFriend)} 次（两米每秒以上的 {R.Sum(c => c.EndHard)}）");
        Ok(friend <= ships * .02f * MathF.Max(1, len / 10), $"{ships} 条船 {len:0} 分钟里自家碰了 {friend} 次"); Ok(ground <= ships * .005f * MathF.Max(1, len / 15), $"搁浅 {ground} 次"); Ok(hard <= ships * .003f * MathF.Max(1, len / 15), $"自家重撞 {hard} 次"); Console.WriteLine($"    一共 {ships} 条船，自家碰 {friend} 次（两米每秒以上的 {hard}），搁浅 {ground} 次；打残了的漂上滩 {R.Sum(c => c.Wreck)} 次、和自己人碰 {R.Sum(c => c.Drift)} 次，摆船就摆在浅滩上的 {R.Sum(c => c.Placed)} 条");
    }
}
