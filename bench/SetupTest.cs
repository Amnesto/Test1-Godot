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
// setuptest [gold] [maps] [mixed] [rules] [-v]，不写就全跑：gold 和网页版的记录比；maps 127 张图的名仗；mixed 127 张图上两支随机年代的军队；rules 占点、胜负、战果
public static class SetupTest
{
    static readonly ParallelOptions P4 = new() { MaxDegreeOfParallelism = 4 }; static int _bad; static void Ok(bool ok, string s) { if (!ok) _bad++; Console.WriteLine((ok ? "  行  " : "  错  ") + s); }

    public static int Run(string[] a)
    {
        _bad = 0; bool v = a.Contains("-v"); var w = a.Where(s => !s.StartsWith('-')).ToArray(); bool On(string s) => w.Length == 0 || w.Contains(s); var sw = Stopwatch.StartNew();
        if (On("gold")) Gold(v); if (On("maps")) Maps(v); if (On("mixed")) Mixed(v); if (On("rules")) SetupRules.Run(Ok); Console.WriteLine(_bad == 0 ? $"全部通过，{sw.Elapsed.TotalSeconds:f1} 秒" : $"{_bad} 项没过，{sw.Elapsed.TotalSeconds:f1} 秒"); return _bad == 0 ? 0 : 1;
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

    // ---------- 站的地方合不合规矩 ----------
    sealed class Look { public int Sets, Units, Bad, Out, Lap, Cut, LapWeb, Foot, FootBad, See, SeeWeb, SeeN, SeeWebN, Near = 9999, Mixed, Shrunk; public long Men; public double Ms, MsMax, Cold; public readonly List<string> Notes = []; }
    // 占的地方按 6×2 个点抽查：有几成落在深水、墙里
    static (int n, int bad) Under(Skirmish.Field W, UnitSetup u) { var (w, d) = Skirmish.SizeOf(u); int n = 0, bad = 0; for (int e = -5; e <= 5; e += 2) for (int g = -1; g <= 1; g += 2) { n++; int q = W.Bad(u.X + e / 5f * w, u.Z + g * d, 0, u.Fort >= 0); if (q is 2 or 3) bad++; } return (n, bad); }
    static bool Lap(UnitSetup a, UnitSetup b) { var (w, d) = Skirmish.SizeOf(a); var (v, e) = Skirmish.SizeOf(b); return MathF.Abs(a.X - b.X) < w + v - .01f && MathF.Abs(a.Z - b.Z) < d + e - .01f; }
    static void Check(Skirmish.Options o, BattleSetup b, Look r, string what, object lk, bool v)
    {
        var db = GameDb.Get; var W = Skirmish.Field.Of(b.MapFile); int bad = 0, outs = 0, lap = 0, cut = 0, fn = 0, fb = 0, un = 0, near = 9999, men = 0; var notes = new List<string>(); Kind K(UnitSetup u) => db.Kind[u.Kind]; bool Off(UnitSetup u) => K(u).Cls == Cls.Air && !K(u).Hel;
        for (int f = 0; f < 2; f++)
        {
            var z = Skirmish.ZoneOf(o, f); var U = b.Factions[f].Units.Where(u => !Off(u)).ToArray(); foreach (var u in U)
            {
                un++; if (K(u).Cls is not (Cls.Veh or Cls.Air)) men += u.Men; int q = W.Bad(u.X, u.Z, .3f, u.Fort >= 0); if (q != 0) { bad++; notes.Add($"{what} {(f == 0 ? "南" : "北")} {K(u).Label} 在坏地方（{q}）{u.X:f0},{u.Z:f0}"); } if (u.Fort < 0 && !z.Has(u.X, u.Z)) { outs++; notes.Add($"{what} {K(u).Label} 出了布阵区 {u.X:f0},{u.Z:f0}"); }
                if (u.Fort < 0 && !W.Nav.Reach(NavC.Foot, u.X, u.Z, 0, f == 0 ? -300 : 300)) { cut++; notes.Add($"{what} {(f == 0 ? "南" : "北")} {K(u).Label} 走不到对面 {u.X:f0},{u.Z:f0}"); } var (n, m) = Under(W, u); fn += n; fb += m;
            }
            for (int i = 0; i < U.Length; i++) for (int j = 0; j < i; j++) if (U[i].Fort < 0 && U[j].Fort < 0 && Lap(U[i], U[j])) { lap++; notes.Add($"{what} {(f == 0 ? "南" : "北")} {U[i].Name} 和 {U[j].Name} 叠着 {U[i].X:f0},{U[i].Z:f0} {U[j].X:f0},{U[j].Z:f0}"); }
        }
        var (s, sn) = Sees(W, b.Factions[0].Units.Where(u => !Off(u)).Select(u => (u.X, u.Z)).ToArray(), b.Factions[1].Units.Where(u => !Off(u)).Select(u => (u.X, u.Z)).ToArray(), b.Sight); foreach (var p in b.Factions[0].Units.Where(u => !Off(u))) foreach (var q in b.Factions[1].Units.Where(u => !Off(u))) near = Math.Min(near, (int)M0.Hyp(p.X - q.X, p.Z - q.Z));
        lock (lk) { r.Sets++; r.Units += un; r.Bad += bad; r.Out += outs; r.Lap += lap; r.Cut += cut; r.Foot += fn; r.FootBad += fb; r.See += s; r.SeeN += sn; r.Men += men; r.Near = Math.Min(r.Near, near); r.Notes.AddRange(notes); }
    }
    // 开局就看得见对面任何一支的有几支
    static (int, int) Sees(Skirmish.Field W, (float x, float z)[] A, (float x, float z)[] B, float sight) { int n = 0; foreach (var (P, Q) in new[] { (A, B), (B, A) }) foreach (var p in P) foreach (var q in Q) if (M0.Hyp(p.x - q.x, p.z - q.z) < sight && W.Los(p.x, p.z, 1.7f, q.x, q.z, 1.6f)) { n++; break; } return (n, A.Length + B.Length); }
    static BattleSetup Timed(Skirmish.Options o, Look r, object lk) { var sw = Stopwatch.StartNew(); Skirmish.Build(o); double c = sw.Elapsed.TotalMilliseconds; sw.Restart(); var b = Skirmish.Build(o); double w = sw.Elapsed.TotalMilliseconds; lock (lk) { r.Cold += c; r.Ms += w; r.MsMax = Math.Max(r.MsMax, w); } return b; }
    static void Tell(string name, Look r, bool v, int lapMax)
    {
        foreach (var s in r.Notes.OrderBy(s => s).Take(v ? 200 : 8)) Console.WriteLine("   " + s); Console.WriteLine($"  {name}：{r.Sets} 场，{r.Units} 支部队，平均每场 {r.Men / Math.Max(1, r.Sets)} 人；占地抽查 {100.0 * r.FootBad / Math.Max(1, r.Foot):f1}% 压着深水或墙；开局看得见对面的 {100.0 * r.See / Math.Max(1, r.SeeN):f0}%{(r.SeeWebN > 0 ? $"（网页版的位置 {100.0 * r.SeeWeb / r.SeeWebN:f0}%）" : "")}；两军最近 {r.Near} 米；头一次 {r.Cold / r.Sets:f0} 毫秒，再摆一次 {r.Ms / r.Sets:f0} 毫秒（最慢 {r.MsMax:f0}）");
        Ok(r.Bad == 0 && r.Out == 0, $"站在水里、屋里、石头上、场外的 {r.Bad} 支，出了布阵区的 {r.Out} 支"); Ok(r.Cut == 0, $"走不到对面去的 {r.Cut} 支"); Ok(r.Lap <= lapMax, $"叠在一起的 {r.Lap} 对{(r.LapWeb > 0 ? $"（网页版的位置 {r.LapWeb} 对）" : "")}");
    }
    // 127 张地图，照当年的双方
    static void Maps(bool v)
    {
        var r = new Look(); var lk = new object(); string dir = Path.Combine(Paths.Data, "local", "stat"); var web = Directory.Exists(dir) ? Directory.GetFiles(dir, "setup_*.json").SelectMany(f => JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray()).Where(e => J.I(e, "seed") == 1).ToLookup(e => J.S(e, "id")) : null; int none = 0;
        Parallel.ForEach(Skirmish.Maps, P4, m =>
        {
            var F = Skirmish.Battles(m).ToArray(); if (F.Length == 0) { lock (lk) none++; return; } foreach (var f in F)
            {
                var o = Skirmish.Historic(f); var b = Timed(o, r, lk); Check(o, b, r, f.Name, lk, v); var e = web?[m.Id].FirstOrDefault(e => J.S(e, "era") == f.Era) ?? default; if (e.ValueKind != JsonValueKind.Object) continue; var W = Skirmish.Field.Of(b.MapFile); var P = new (float, float)[2][];
                for (int i = 0; i < 2; i++) { var U = J.E(e, "pos")[i].EnumerateArray().Where(u => GameDb.Get.Kind[u[0].GetString()] is var k && (k.Cls != Cls.Air || k.Hel)).ToArray(); P[i] = U.Select(u => (u[2].GetSingle(), u[3].GetSingle())).ToArray(); var S = U.Where(u => u[5].GetString() != "garrison").Select(u => new UnitSetup { Kind = u[0].GetString(), Men = u[1].GetInt32(), X = u[2].GetSingle(), Z = u[3].GetSingle(), Form = u[5].GetString() switch { "column" => Form.Column, "skirm" => Form.Skirm, "battery" => Form.Battery, _ => Form.Line } }).ToArray(); int lap = 0; for (int a = 0; a < S.Length; a++) for (int c = 0; c < a; c++) if (Lap(S[a], S[c])) lap++; lock (lk) r.LapWeb += lap; }
                var (s, n) = Sees(W, P[0], P[1], b.Sight); lock (lk) { r.SeeWeb += s; r.SeeWebN += n; }
            }
        });
        Ok(none == 0, $"127 张地图里没有名仗的 {none} 张"); Tell("当年的双方", r, v, 0);
    }
    // 127 张地图，两边年代、国家、方子都随机，一半是古对今；遭遇、攻守各一场
    static void Mixed(bool v)
    {
        var r = new Look[4]; for (int i = 0; i < 4; i++) r[i] = new Look(); var lk = new object(); var E = Skirmish.Eras; var old = E.Where(e => !e.Modern).ToArray(); var nw = E.Where(e => e.Modern).ToArray(); int same = 0; var hash = new long[Skirmish.Maps.Length];
        Parallel.ForEach(Skirmish.Maps, P4, m =>
        {
            for (int rule = 0; rule < 2; rule++)
            {
                var g = new Rand(77, rule, m.I, Use.Misc); bool mix = (m.I + rule) % 2 == 0; int k = g.I(2); var o = new Skirmish.Options { Map = m, Seed = (uint)(m.I * 2 + rule + 1), Rule = (Rule)rule, Sky = g.P(.2f) ? Sky.Mist : Sky.Clear, Hour = g.P(.2f) ? 22.5f : 12 };
                for (int i = 0; i < 2; i++) { var e = mix ? i == k ? old[g.I(old.Length)] : nw[g.I(nw.Length)] : E[g.I(E.Length)]; var N = Skirmish.Nations(e.Key).ToArray(); var n = N[g.I(N.Length)]; var P = Skirmish.Presets(n.Key).ToArray(); o.Sides.Add(new Skirmish.Side { Nation = n.Key, Era = e.Key, Preset = P[g.I(P.Length)].key, Attacker = rule == 1 && i == k, Size = g.P(.3f) ? 1.4f : 1 }); }
                bool cross = GameDb.Get.Era[o.Sides[0].Era].Modern != GameDb.Get.Era[o.Sides[1].Era].Modern; var q = r[(cross ? 0 : 2) + rule]; var b = Timed(o, q, lk); Check(o, b, q, $"{m.Id} {o.Sides[0].Nation}:{o.Sides[0].Era} 对 {o.Sides[1].Nation}:{o.Sides[1].Era}{(rule == 1 ? " 攻守" : "")}", lk, v); foreach (var f in b.Factions) if (f.Units.Count(u => GameDb.Get.Kind[u.Kind].Cls == Cls.Gen) != 1) lock (lk) q.Notes.Add($"{m.Id} {f.Name} 的主将不合规矩"); int men = 0; foreach (var f in b.Factions) foreach (var u in f.Units) if (GameDb.Get.Kind[u.Kind].Cls is not (Cls.Veh or Cls.Air)) men += u.Men; if (men > 12400 && o.Sides[0].Era != o.Sides[1].Era) lock (lk) q.Notes.Add($"{m.Id} 有 {men} 人，超过 12000");
                for (int i = 0; i < 2; i++) { var s = o.Sides[i]; var a = Skirmish.Fill(s, o.Sides, o.Seed * 31 + (uint)i); s.Army = a; string w = Skirmish.WrongArmy(s, o.Sides[1 - i]); if (w != null) lock (lk) q.Notes.Add($"{m.Id} {s.Nation}:{s.Era} 自动买的军队不合规矩：{w}"); s.Army = null; }
                long h = 17; foreach (var f in b.Factions) foreach (var u in f.Units) h = h * 31 + HashCode.Combine(BitConverter.SingleToInt32Bits(u.X), BitConverter.SingleToInt32Bits(u.Z), u.Men); var c = Skirmish.Build(o); long h2 = 17; foreach (var f in c.Factions) foreach (var u in f.Units) h2 = h2 * 31 + HashCode.Combine(BitConverter.SingleToInt32Bits(u.X), BitConverter.SingleToInt32Bits(u.Z), u.Men); if (h == h2) lock (lk) same++;
            }
        });
        Tell("古对今，遭遇", r[0], v, 0); Tell("古对今，攻守", r[1], v, 0); Tell("都是古、都是今，遭遇", r[2], v, 0); Tell("都是古、都是今，攻守", r[3], v, 0); Ok(same == Skirmish.Maps.Length * 2, $"同样的设置摆两次一模一样：{same}/{Skirmish.Maps.Length * 2}"); Ok(r[0].Sets + r[1].Sets >= 85, $"古对今 {r[0].Sets + r[1].Sets} 场，共 {r.Sum(q => q.Sets)} 场"); Ok(!r.Any(q => q.Notes.Any(s => s.Contains("不合规矩") || s.Contains("超过"))), "自动买的军队都合规矩，人数都在 12000 上下以内");
    }
}
