using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 开战前后的规矩：买兵、摆阵和网页版录下来的对不对得上；127 张地图上有没有站不得的地方；胜负。
// setuptest [gold] [maps] [mixed] [rules] [-v]，不写就全跑
public static class SetupTest
{
    static readonly ParallelOptions P4 = new() { MaxDegreeOfParallelism = 4 }; static int _bad; static void Ok(bool ok, string s) { if (!ok) _bad++; Console.WriteLine((ok ? "  行  " : "  错  ") + s); }

    public static int Run(string[] a)
    {
        _bad = 0; bool v = a.Contains("-v"); var w = a.Where(s => !s.StartsWith('-')).ToArray(); bool On(string s) => w.Length == 0 || w.Contains(s); var sw = Stopwatch.StartNew();
        if (On("gold")) Gold(v); Console.WriteLine(_bad == 0 ? $"全部通过，{sw.Elapsed.TotalSeconds:f1} 秒" : $"{_bad} 项没过，{sw.Elapsed.TotalSeconds:f1} 秒"); return _bad == 0 ? 0 : 1;
    }

    // 网页版录数据用的随机数（_stat.js 的 rnd）
    static Func<double> Web(uint s) => () => { unchecked { s += 0x6D2B79F5; uint t = s; t = (t ^ t >> 15) * (t | 1); t ^= t + (t ^ t >> 7) * (t | 61); return (t ^ t >> 14) / 4294967296.0; } };

    sealed class Row { public int N, Fill, U, D1, D10, D40, Bad; public double Dist, Cost, WCost; public readonly double[] C = new double[6], W = new double[6]; }
    static int ClsOf(Kind k) => k.Hel ? 5 : k.Cls switch { Cls.Inf => 0, Cls.Cav => 1, Cls.Art => 2, Cls.Veh => 3, _ => 4 };

    // 和录下来的 381 场开局比：给同样的随机数，买的兵要一个不差；给同样的兵，位置要对得上
    static void Gold(bool v)
    {
        string dir = Path.Combine(Paths.Data, "local", "stat"); if (!Directory.Exists(dir)) { Console.WriteLine("没有网页版的记录，跳过"); return; }
        var L = Directory.GetFiles(dir, "setup_*.json").OrderBy(f => f).SelectMany(f => JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray()).ToArray(); var db = GameDb.Get; var rows = Skirmish.Eras.ToDictionary(e => e.Key, e => new Row()); var far = new List<string>(); var lk = new object();
        Parallel.ForEach(L.GroupBy(e => J.S(e, "id")), P4, g =>
        {
            foreach (var e in g)
            {
                string era = J.S(e, "era"), map = J.S(e, "map"); var row = rows[era]; var F = Skirmish.Battles(era); int fi = F.ToList().FindIndex(f => f.Name == map); var f = F[fi]; int seed = J.I(e, "seed"), def = J.I(e, "def", -1); var R = Web((uint)(seed * 7919 + fi * 31)); var pos = J.E(e, "pos"); var nat = J.Ss(e, "nat"); var o = new Skirmish.Options { Map = Skirmish.Map(J.S(e, "id")), Seed = 1, Rule = def >= 0 ? Rule.Hold : Rule.Meet };
                for (int i = 0; i < 2; i++)
                {
                    var web = new Dictionary<string, int>(); foreach (var u in pos[i].EnumerateArray()) { var k = db.Kind[u[0].GetString()]; if (k.Cls != Cls.Gen) web[k.Id] = web.GetValueOrDefault(k.Id) + 1; }
                    var me = Skirmish.Fill(new Skirmish.Buy { Nation = nat[i], Foe = nat[1 - i], Era = era, No = f.No, Must = f.Must[i] }, R); bool same = me.Count == web.Count && me.All(p => web.GetValueOrDefault(p.Key) == p.Value);
                    var own = Skirmish.Fill(new Skirmish.Buy { Nation = nat[i], Foe = nat[1 - i], Era = era, No = f.No, Must = f.Must[i] }, (uint)(seed * 100 + i)); lock (lk) { row.N++; if (same) row.Fill++; row.Cost += Skirmish.CostOf(own); row.WCost += Skirmish.CostOf(web); foreach (var (k, n) in own) row.C[ClsOf(db.Kind[k])] += db.Kind[k].Cost * n; foreach (var (k, n) in web) row.W[ClsOf(db.Kind[k])] += db.Kind[k].Cost * n; if (!same && v) far.Add($"{era} {map} {nat[i]}：买得不一样 我 {string.Join(" ", me.Select(p => p.Key + p.Value))} 网页 {string.Join(" ", web.Select(p => p.Key + p.Value))}"); }
                    o.Sides.Add(new Skirmish.Side { Nation = nat[i], Era = era, Army = web, Attacker = def >= 0 && def != i });
                }
                var b = Skirmish.Build(o); if (def >= 0) { var p = J.E(e, "point"); var q = b.Point.Value; if (MathF.Abs(q.x - p[0].GetSingle()) > .1f || MathF.Abs(q.z - p[1].GetSingle()) > .1f || q.r != p[2].GetSingle() || q.name != p[3].GetString()) lock (lk) far.Add($"{era} {map}：据点不一样 {q} {p.GetRawText()}"); } else if (b.Point != null) lock (lk) far.Add($"{map} 不该有据点");
                for (int i = 0; i < 2; i++)
                {
                    var mine = b.Factions[i].Units.ToList(); foreach (var u in pos[i].EnumerateArray().OrderByDescending(u => u[5].GetString() == "garrison" ? 1 : 0)) // 进驻的先对上
                    {
                        string k = u[0].GetString(); float x = u[2].GetSingle(), z = u[3].GetSingle(); if (u[5].GetString() == "garrison") { int at = mine.FindIndex(q => q.Kind == k && q.Fort >= 0 && q.Form == Form.Garrison); if (at < 0) lock (lk) far.Add($"{era} {map} 没进驻 {k}"); else mine.RemoveAt(at); continue; }
                        var m = mine.Where(q => q.Kind == k).MinBy(q => M0.Hyp(q.X - x, q.Z - z)); mine.Remove(m); if (m.Fort >= 0) lock (lk) far.Add($"{era} {map} 多进驻了 {k}"); float d = M0.Hyp(m.X - x, m.Z - z); int bad = db.Kind[k].Cls == Cls.Air ? 0 : Skirmish.Field.Of(b.MapFile).Bad(x, z); lock (lk) { row.U++; if (d < 1) row.D1++; if (d < 10) row.D10++; if (d < 40) row.D40++; row.Dist += d; if (bad != 0) row.Bad++; if (d >= 40 && v) far.Add($"{era} {map} {(i == 0 ? "南" : "北")} {db.Kind[k].Label}：差 {d:f0} 米 网页 {x:f0},{z:f0} 我 {m.X:f0},{m.Z:f0} {(bad != 0 ? "网页站在坏地方 " + bad : "")}"); }
                    }
                }
            }
        });
        foreach (var s in far.OrderBy(s => s)) Console.WriteLine("   " + s); Console.WriteLine("  年代   军队 买得一样  位置：队 1米内 10米内 40米内 平均差  网页站在坏地方  | 花的钱 我/网页 | 步 骑 炮 车 机 直（占比，我/网页）");
        foreach (var e in Skirmish.Eras) { var r = rows[e.Key]; if (r.N == 0) continue; double sc = r.C.Sum(), sw = r.W.Sum(); Console.WriteLine($"  {e.Key,-4} {r.N,5} {100.0 * r.Fill / r.N,6:f0}%  {r.U,7} {100.0 * r.D1 / r.U,5:f0}% {100.0 * r.D10 / r.U,5:f0}% {100.0 * r.D40 / r.U,5:f0}% {r.Dist / r.U,6:f1} {r.Bad,8}  | {r.Cost / r.N,6:f0}/{r.WCost / r.N,-6:f0} | {string.Join("  ", Enumerable.Range(0, 6).Select(i => $"{100 * r.C[i] / sc:f0}/{100 * r.W[i] / sw:f0}"))}"); }
        int n = rows.Values.Sum(r => r.N), fill = rows.Values.Sum(r => r.Fill); var old = Skirmish.Eras.Where(e => !e.Modern).Select(e => rows[e.Key]).ToArray(); var nw = Skirmish.Eras.Where(e => e.Modern).Select(e => rows[e.Key]).ToArray(); Ok(fill == n, $"买兵：{fill}/{n} 支军队和网页版一个不差");
        double Sh(Row[] r, Func<Row, int> g) => 100.0 * r.Sum(g) / r.Sum(q => q.U); Ok(Sh(old, r => r.D10) > 90, $"1914 年以前的位置：{Sh(old, r => r.D1):f1}% 差不到 1 米，{Sh(old, r => r.D10):f1}% 不到 10 米"); Ok(Sh(nw, r => r.D40) > 60, $"1914 年以后的位置：{Sh(nw, r => r.D10):f1}% 不到 10 米，{Sh(nw, r => r.D40):f1}% 不到 40 米"); Ok(!far.Any(s => s.Contains("据点") || s.Contains("进驻")), "据点、进驻的队伍和网页版相同");
    }
}
