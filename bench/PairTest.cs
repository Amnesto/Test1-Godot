using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 同一年代各国两两对打，等钱，正反两边都打，看有没有哪国一边倒。给网页版里没有对照的新国家用
//   pairtest era=ia [n=种子数 1] [maps=城濮,邲] [nat=gw,qi 只打和这几国有关的] [seed=1] [par=8] [hist=1 改打这个年代的名仗，按史实编成]
static class PairTest
{
    sealed class Row { public string Map, A, B; public uint Seed; public bool Hist; public Skirmish.Fame F; public int Win = -1; public float T; public float[] Loss = new float[2]; public Dictionary<string, (int n0, int n)> K = []; public string Err; }
    public static int Run(string[] a)
    {
        string G(string k, string d) => a.FirstOrDefault(s => s.StartsWith(k + "="))?[(k.Length + 1)..] ?? d; string era = G("era", "ia"); var db = GameDb.Get; var nats = Skirmish.Nations(era).Select(n => n.Key).ToArray(); var only = G("nat", "").Split(',', StringSplitOptions.RemoveEmptyEntries); uint s0 = uint.Parse(G("seed", "1")); int n = int.Parse(G("n", "1"));
        var L = new List<Row>(); var fames = Skirmish.Battles(era).ToArray(); bool Want(string x, string y) => only.Length == 0 || only.Contains(x) || only.Contains(y);
        if (G("hist", "") != "") foreach (var f in fames) for (uint s = 0; s < n; s++) { if (Want(f.Nat[0], f.Nat[1])) L.Add(new Row { Map = f.MapId, A = f.Nat[f.South], B = f.Nat[1 - f.South], Seed = s0 + s, Hist = true, F = f }); }
        else
        {
            var maps = G("maps", string.Join(',', fames.Where(f => f.Rule == Rule.Meet).Select(f => f.MapId).Distinct())).Split(',');
            for (int i = 0; i < nats.Length; i++) for (int j = i + 1; j < nats.Length; j++) if (Want(nats[i], nats[j])) for (uint s = 0; s < n; s++) { var m = maps[(i * 7 + j * 3 + s) % maps.Length]; L.Add(new Row { Map = m, A = nats[i], B = nats[j], Seed = s0 + s }); L.Add(new Row { Map = m, A = nats[j], B = nats[i], Seed = s0 + s }); }
        }
        var sw = Stopwatch.StartNew(); Parallel.ForEach(L, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(G("par", "8")) }, r => Fight(r, era)); foreach (var r in L.Where(r => r.Err != null).Take(5)) Console.WriteLine($"出错 {r.Map} {r.A}-{r.B}：{r.Err}");
        var ok = L.Where(r => r.Err == null).ToArray(); Console.WriteLine($"{ok.Length} 场，{sw.Elapsed.TotalSeconds:0} 秒，平均打 {ok.Average(r => r.T):0} 秒，分出胜负 {ok.Count(r => r.Win >= 0)} 场，南边赢 {100.0 * ok.Count(r => r.Win == 0) / ok.Length:0}%");
        if (G("hist", "") != "") foreach (var g in ok.GroupBy(r => r.Map)) { var r = g.First(); Console.WriteLine($"  {r.Map} {db.Nat[r.A].Short}（南）对{db.Nat[r.B].Short}：南 {g.Count(q => q.Win == 0)} 胜，北 {g.Count(q => q.Win == 1)} 胜；损失 {g.Average(q => q.Loss[0]):P0} 比 {g.Average(q => q.Loss[1]):P0}；{g.Average(q => q.T):0} 秒"); }
        else
        {
            Console.WriteLine("国家        胜率   自己损失 对手损失   对各国的胜场"); foreach (var x in nats) { var q = ok.Where(r => r.A == x || r.B == x).ToArray(); if (q.Length == 0) continue; float W(Row r) => r.Win < 0 ? .5f : (r.Win == 0 ? r.A : r.B) == x ? 1 : 0; Console.WriteLine($"  {x} {db.Nat[x].Short,-5} {q.Average(W),5:P0} {q.Average(r => r.Loss[r.A == x ? 0 : 1]),6:P0} {q.Average(r => r.Loss[r.A == x ? 1 : 0]),6:P0}    {string.Join(' ', nats.Where(y => y != x).Select(y => { var z = q.Where(r => r.A == y || r.B == y).ToArray(); return z.Length == 0 ? "" : $"{y}:{z.Sum(W):0.#}/{z.Length}"; }))}"); }
            var K = ok.SelectMany(r => r.K).GroupBy(q => q.Key).Select(g => (k: g.Key, n0: g.Sum(q => q.Value.n0), n: g.Sum(q => q.Value.n))).ToArray(); foreach (var g in K.GroupBy(q => q.k[..2])) Console.WriteLine($"  {g.Key} 各兵种损失：" + string.Join("  ", g.OrderByDescending(q => q.n0).Select(q => $"{db.Kind[q.k].Label} {1 - (float)q.n / q.n0:P0}")));
        }
        return ok.Length == L.Count ? 0 : 1;
    }
    static void Fight(Row r, string era)
    {
        try
        {
            var o = r.Hist ? Skirmish.Historic(r.F, r.Seed) : new Skirmish.Options { Map = Skirmish.Map(r.Map), Seed = r.Seed }; if (!r.Hist) { o.Sides.Add(new Skirmish.Side { Nation = r.A, Era = era }); o.Sides.Add(new Skirmish.Side { Nation = r.B, Era = era }); }
            var b = new Battle(Skirmish.Build(o)) { Serial = true }; int[] n0 = new int[2], n = new int[2]; while (!b.Over && b.T < 1500) { b.Step(); b.Events.Clear(); }
            foreach (var u in b.Units) { n0[u.Fac] += u.N0; n[u.Fac] += u.N; var k = u.Kind; r.K.TryGetValue(k, out var q); r.K[k] = (q.n0 + u.N0, q.n + u.N); }
            r.T = b.T; r.Win = b.Winner; for (int i = 0; i < 2; i++) r.Loss[i] = 1 - (float)n[i] / n0[i];
        }
        catch (Exception x) { r.Err = x.GetType().Name + " " + x.Message + " " + x.StackTrace?.Split('\n').FirstOrDefault()?.Trim(); }
    }
}
