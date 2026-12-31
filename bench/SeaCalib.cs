using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 批量打仗。一个进程里几场并排跑，每场单线程，结果和多线程的一样
//   seacalib [eras=nap,syw] [n=2] [seed=1] [par=6] [limit=120] [maps] [say]   同年代：照网页版那 101 张图、那两家打，每图 n 个种子，和 docs/spec/naval/baseline.md 比
//   seacalib pairs [seeds=2] [part=0/4] [funds=2000]                   190 对年代，每对都要打得完
//   seacalib many [n=50] [from=1] [serial]                             2 到 8 方乱凑，查出错、非数、上岸
public static partial class SeaCalib
{
    sealed class Res { public string Who, Why, Err; public uint Seed; public string Map; public float T, First = -1, Ms; public int Win, Ships; public float[] Loss; public int[] End = new int[6]; public float Men; public string More = ""; }
    // 网页版：损失轻、重，六种结局的百分比，时长、首个伤亡（网页秒，换成真秒乘 2）
    static readonly Dictionary<string, float[]> Base = new() { ["bz"] = [37, 94, 22, 0, 6, 45, 2, 25, 1650, 96], ["ia"] = [20, 96, 24, 0, 8, 38, 2, 27, 1208, 100], ["gp"] = [44, 89, 42, 0, 3, 25, 7, 23, 1273, 91], ["rr"] = [45, 90, 19, 0, 4, 50, 5, 21, 1305, 100], ["re"] = [37, 92, 31, 0, 6, 36, 3, 25, 2100, 110], ["em"] = [29, 91, 6, 0, 7, 54, 5, 28, 1265, 107], ["hm"] = [36, 83, 13, 1, 9, 47, 4, 26, 2617, 125], ["lm"] = [39, 83, 6, 0, 11, 59, 5, 19, 2493, 165], ["dis"] = [25, 57, 14, 0, 4, 38, 2, 41, 2702, 257], ["tyw"] = [7, 17, 12, 0, 0, 6, 4, 78, 3600, 421], ["syw"] = [11, 49, 23, 0, 8, 19, 5, 44, 3483, 355], ["nap"] = [21, 54, 42, 0, 3, 10, 5, 40, 3559, 385], ["in"] = [27, 83, 67, 1, 0, 0, 7, 25, 1804, 202], ["bx"] = [24, 75, 65, 3, 0, 0, 13, 19, 1990, 143], ["ww"] = [29, 56, 47, 2, 0, 0, 22, 30, 2033, 43], ["w2"] = [16, 68, 41, 2, 0, 0, 21, 36, 1289, 30], ["c6"] = [11, 81, 59, 1, 0, 0, 8, 32, 930, 32], ["c8"] = [11, 72, 44, 2, 0, 0, 22, 32, 1477, 46] };

    public static int Run(string[] a) { SeaDb.Get.ToString(); return a.Contains("pairs") ? Pairs(a) : a.Contains("many") ? Many(a) : Eras(a); }

    static Res Play(Func<SeaSkirmish.Options> make, uint seed, string name, bool serial = true, bool check = false)
    {
        var r = new Res { Who = name, Seed = seed }; var sw = Stopwatch.StartNew(); try
        {
            var b = new SeaBattle(SeaSkirmish.Build(make()), serial); r.Ships = b.Ships.Length; r.Map = b.Setup.Map; float limit = b.Setup.Limit + 60; while (!b.Over && b.T < limit)
            {
                b.Step(); if (r.First < 0) foreach (var e in b.Events) if (e.T is EvT.ShipHurt or EvT.ShipHole or EvT.BoardGo or EvT.HitMan) { r.First = b.T; break; } if (r.First < 0 && b.Tick % 10 == 0) foreach (var s in b.Ships) if (s.Men.Dead + s.Men.Hurt > 0) { r.First = b.T; break; } b.Events.Clear();
                if (check && b.Tick % 50 == 0) foreach (var s in b.Ships) if (!float.IsFinite(s.P.X + s.P.Z + s.P.Dir + s.P.Roll + s.P.Pitch + s.Way.V + s.F.Flood + s.W.Fire + s.Plan.Dir + s.Plan.Speed)) throw new Exception($"{b.T:0} 秒 {s.Name}（{s.T.Key}）出了非数"); else if (s.Here && s.Fights && b.Map.Depth(s.P.X, s.P.Z) < .3f * s.T.Dr) throw new Exception($"{b.T:0} 秒 {s.Name}（{s.T.Key}）开上岸了，水深 {b.Map.Depth(s.P.X, s.P.Z):0.0}");
            }
            if (!b.Over) throw new Exception("过了时限还没收场"); r.T = b.T; r.Win = b.Winner; r.Why = b.Why; r.Loss = new float[b.Fac.Length]; float men = 0, all = 0; foreach (var s in b.Ships) { bool own = s.Own == s.Fac; int k = s.S switch { SState.Sunk or SState.Sinking or SState.Scuttled => s.F.Why == Fate.Magazine ? 1 : 0, SState.Struck => 2, SState.Prize => own ? 5 : 3, SState.Fled => own ? 4 : 3, _ => own ? 5 : 3 }; r.End[k]++; if (k < 4) r.Loss[s.Fac] += s.Cost / b.Fac[s.Fac].Str0; men += s.Men.Dead + s.Men.Hurt + s.Men.Sea; all += s.Men.All; } r.Men = men / MathF.Max(1, all);
            var by = new int[20]; foreach (var s in b.Ships) if (s.S is SState.Sunk or SState.Sinking or SState.Scuttled) by[(int)s.F.Why]++; r.More = string.Join(" ", Enumerable.Range(0, 20).Where(i => by[i] > 0).Select(i => $"{(Fate)i}:{by[i]}")) + (b.Ships.Sum(s => s.Tally.Boarded) is > 0 and int bd ? $" 跳帮{bd}" : ""); r.Ms = (float)sw.Elapsed.TotalMilliseconds / Math.Max(1, b.Tick);
        }
        catch (Exception e) { r.Err = e.GetType().Name + "：" + e.Message + " @" + e.StackTrace?.Split('\n').FirstOrDefault(q => q.Contains(".cs"))?.Trim(); }
        return r;
    }
    static List<Res> All(List<Func<Res>> jobs, int par) { var R = new Res[jobs.Count]; Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = par }, i => R[i] = jobs[i]()); return [.. R]; }

    // 照网页版那 101 张海图、那两家来打，每张图 n 个种子；map=名字 只打一张，vs=甲,乙 换两家
    static int Eras(string[] a)
    {
        var db = SeaDb.Get; var eras = SeaField.Arg(a, "eras", string.Join(",", Base.Keys)).Split(','); int n = (int)SeaField.Num(a, "n", 2), par = (int)SeaField.Num(a, "par", 6), bad = 0, near15 = 0, all15 = 0; uint s0 = (uint)SeaField.Num(a, "seed", 1); float limit = SeaField.Num(a, "limit", 120); bool say = a.Contains("say"), maps = a.Contains("maps"); string only = SeaField.Arg(a, "map", null), vs = SeaField.Arg(a, "vs", null); var jobs = new List<Func<Res>>(); var of = new List<int>(); var W = Web.Select(q => q.Split(' ')).ToArray();
        for (int k = 0; k < W.Length; k++) { var w = W[k]; string e = w[0]; if (!eras.Contains(e) || only != null && w[1] != only) continue; var m = db.Maps.First(q => q.Name == w[1] && Array.IndexOf(q.Eras, e) >= 0); string x = vs?.Split(',')[0] ?? w[2], y = vs?.Split(',')[1] ?? w[3], sides = $"{x}:{e},{y}:{e}"; for (int i = 0; i < n; i++) { uint seed = s0 + (uint)i; of.Add(k); jobs.Add(() => Play(() => SeaField.Opt(sides, m.Key, seed, limit), seed, sides)); } }
        var sw = Stopwatch.StartNew(); var R = All(jobs, par); Console.WriteLine($"{jobs.Count} 场 {sw.Elapsed.TotalSeconds:0} 秒。每格是 实测/网页版，时间已把网页秒乘 2"); static bool S(float x, float y) => MathF.Abs(x - y) <= 15;
        foreach (var e in eras)
        {
            var at = Enumerable.Range(0, R.Count).Where(i => W[of[i]][0] == e).ToList(); foreach (int i in at) if (R[i].Err != null) { bad++; Console.WriteLine($"  出错 {R[i].Who} 种子 {R[i].Seed} 图 {R[i].Map}：{R[i].Err}"); } at.RemoveAll(i => R[i].Err != null); if (at.Count == 0) continue; var w = Base[e]; var L = at.ConvertAll(i => R[i]); float lo = L.Average(r => MathF.Min(r.Loss[0], r.Loss[1])) * 100, hi = L.Average(r => MathF.Max(r.Loss[0], r.Loss[1])) * 100; var end = Ends(L);
            foreach (var g in at.GroupBy(i => of[i])) { var M = g.Select(i => R[i]).ToList(); var q = W[g.Key]; var d = Ends(M); if (maps || say) Console.WriteLine($"  {q[1]} {q[2]}-{q[3]}  损失 {M.Average(r => r.Loss[0]) * 100:0}/{q[4]} {M.Average(r => r.Loss[1]) * 100:0}/{q[5]}  沉 {d[0] + d[1]:0}/{q[6]} 降 {d[2]:0}/{q[7]} 夺 {d[3]:0}/{q[8]} 撤 {d[4]:0}/{q[9]} 好 {d[5]:0}/{q[10]}"); if (say) foreach (var r in M) Console.WriteLine($"    {r.Seed,3} {r.T,5:0} 秒 首伤 {r.First,4:0}  损失 {r.Loss[0]:0%}/{r.Loss[1]:0%}  {string.Join("/", r.End)}  人 {r.Men:0%}  {r.Ms:0.00}ms  {r.Why}  {r.More}"); }
            Console.WriteLine($"{e,-4} 损失 {lo:0}/{w[0]} {hi:0}/{w[1]}  沉 {end[0]:0}/{w[2]} 炸 {end[1]:0}/{w[3]} 降 {end[2]:0}/{w[4]} 夺 {end[3]:0}/{w[5]} 撤 {end[4]:0}/{w[6]} 好 {end[5]:0}/{w[7]}  时长 {L.Average(r => r.T):0}/{w[8] * 2} 首伤 {L.Average(r => r.First):0}/{w[9] * 2}  人 {L.Average(r => r.Men):0%}  到时 {L.Count(r => r.Why.Contains("时间到"))} 脱离 {L.Count(r => r.Why.Contains("各自脱离"))}/{L.Count}  {L.Average(r => r.Ms):0.00}ms"); int inn = (S(lo, w[0]) ? 1 : 0) + (S(hi, w[1]) ? 1 : 0) + (S(end[0] + end[1], w[2] + w[3]) ? 1 : 0) + (S(end[3], w[5]) ? 1 : 0); near15 += inn; all15 += 4; if (inn < 4) Console.WriteLine($"     差过 15 点：{(S(lo, w[0]) ? "" : $"轻的一方损失 {lo - w[0]:+0;-0} ")}{(S(hi, w[1]) ? "" : $"重的一方损失 {hi - w[1]:+0;-0} ")}{(S(end[0] + end[1], w[2] + w[3]) ? "" : $"沉没（连炸掉的） {end[0] + end[1] - w[2] - w[3]:+0;-0} ")}{(S(end[3], w[5]) ? "" : $"被夺 {end[3] - w[5]:+0;-0}")}"); // 验收：每个年代四个数，和基准差 15 个百分点以内
        }
        Console.WriteLine($"验收：{all15} 个数里 {near15} 个和基准差 15 点以内"); return bad;
    }
    static float[] Ends(List<Res> L) { var end = new float[6]; float all = MathF.Max(1, L.Sum(r => r.End.Sum())); for (int i = 0; i < 6; i++) end[i] = L.Sum(r => r.End[i]) * 100 / all; return end; }

    static int Pairs(string[] a)
    {
        var eras = GameDb.Get.SeaEras.Select(e => e.Key).ToArray(); int seeds = (int)SeaField.Num(a, "seeds", 2), par = (int)SeaField.Num(a, "par", 6); uint s0 = (uint)SeaField.Num(a, "seed", 1); var part = SeaField.Arg(a, "part", "0/1").Split('/').Select(int.Parse).ToArray(); float limit = SeaField.Num(a, "limit", 120); int funds = (int)SeaField.Num(a, "funds", 0); var jobs = new List<Func<Res>>(); int k = 0;
        for (int i = 0; i < eras.Length; i++) for (int j = i; j < eras.Length; j++) { int me = k++; if (me % part[1] != part[0]) continue; for (int q = 0; q < seeds; q++) { uint seed = s0 + (uint)(q * 1000 + me); string f = funds > 0 ? ":" + funds : "", sides = $"{SeaField.Nat(eras[i], (int)seed)}:{eras[i]}{f},{SeaField.Nat(eras[j], (int)seed / 3 + 1)}:{eras[j]}{f}"; jobs.Add(() => Play(() => SeaField.Opt(sides, null, seed, limit), seed, sides, true, true)); } }
        var sw = Stopwatch.StartNew(); var R = All(jobs, par); int bad = 0; foreach (var r in R) if (r.Err != null) { bad++; Console.WriteLine($"出错 {r.Who} 种子 {r.Seed}：{r.Err}"); } else if (a.Contains("say")) Console.WriteLine($"{r.Who,-22} {r.T,5:0} 秒  损失 {r.Loss[0]:0%}/{r.Loss[1]:0%}  {string.Join("/", r.End)}  {r.Why}"); var ok = R.Where(r => r.Err == null).ToList(); Console.WriteLine($"{R.Count} 场 {sw.Elapsed.TotalSeconds:0} 秒，出错 {bad}；分出胜负 {ok.Count(r => r.Win >= 0)}，到时限 {ok.Count(r => r.Why.Contains("时间到"))}，各自脱离 {ok.Count(r => r.Why.Contains("各自脱离"))}"); return bad;
    }

    static int Many(string[] a)
    {
        var db = SeaDb.Get; int n = (int)SeaField.Num(a, "n", 50), from = (int)SeaField.Num(a, "from", 1), par = (int)SeaField.Num(a, "par", 6); float limit = SeaField.Num(a, "limit", 60); bool two = a.Contains("serial"); var eras = GameDb.Get.SeaEras.Select(e => e.Key).ToArray(); var jobs = new List<Func<Res>>(); for (int i = from; i < from + n; i++) { uint seed = (uint)i; jobs.Add(() => One(seed)); }
        Res One(uint seed)
        {
            var r = new Rand(seed, 0, 0, Use.Ai, 77); int k = 2 + (int)(r.F() * 7), teams = r.P(.5f) ? k : 2 + (int)(r.F() * Math.Min(3, k - 1)); var e0 = (int)(r.F() * eras.Length); bool same = r.P(.5f); var o = new SeaSkirmish.Options { Seed = seed, Minutes = limit }; for (int j = 0; j < k; j++) { string e = eras[same ? Math.Clamp(e0 + (int)(r.F() * 3) - 1, 0, eras.Length - 1) : (int)(r.F() * eras.Length)]; o.Sides.Add(new SeaSkirmish.Side { Era = e, Nation = SeaField.Nat(e, (int)(r.F() * 30)), Team = teams == k ? -1 : j % teams, Funds = 700 + (int)(r.F() * 900) }); }
            string map = ""; for (int q = 0; q < 8; q++) { o.Map = db.Maps[(int)(r.F() * db.Maps.Length)]; if (SeaSkirmish.Unfit(o.Map, o) == null) { map = o.Map.Key; break; } o.Map = db.Maps[0]; } string who = string.Join(",", o.Sides.Select(q => $"{q.Nation}:{q.Era}:{q.Funds}{(q.Team >= 0 ? "/" + q.Team : "")}")); if (!two) return Play(() => o, seed, who, true, true);
            var A = new SeaBattle(SeaSkirmish.Build(o), true); var B1 = new SeaBattle(SeaSkirmish.Build(o)); var res = new Res { Who = who, Seed = seed, Map = map, Loss = [], Why = "单多线程一致" }; for (int t = 0; t < 6000 && !A.Over; t++) { A.Step(); B1.Step(); A.Events.Clear(); B1.Events.Clear(); if (t % 100 == 0 && A.Hash() != B1.Hash()) { res.Err = $"第 {t} 步单线程和多线程不一样"; break; } } return res;
        }
        var sw = Stopwatch.StartNew(); var R = All(jobs, par); int bad = 0; foreach (var r in R) if (r.Err != null) { bad++; Console.WriteLine($"出错 种子 {r.Seed} 图 {r.Map} {r.Who}：{r.Err}"); } else if (a.Contains("say")) Console.WriteLine($"{r.Seed,4} {r.Map,-10} {r.Ships,3} 船 {r.T,5:0} 秒 {r.Ms:0.00}ms {r.Why}  {r.Who}"); Console.WriteLine($"{R.Count} 场 {sw.Elapsed.TotalSeconds:0} 秒，出错 {bad}"); return bad;
    }
}
