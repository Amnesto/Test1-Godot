using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 开战前后的规矩：买兵、摆阵和网页版录下来的对不对得上；全部地图上有没有站不得的地方；胜负。
// setuptest [open] [alliedwar] [gold] [maps] [mixed] [many] [rules] [war] [-v]，不写就全跑：gold 和网页版的记录比；maps 131 张图的名仗；mixed 131 张图上两支随机年代的军队；many 131 张图上 2 对 2、1 对 3、4 对 4、三队、八方混战；rules 占点、胜负、战果、给界面的查询；war 用替身打完整场
public static partial class SetupTest
{
    static readonly ParallelOptions P4 = new() { MaxDegreeOfParallelism = 4 }; static int _bad; static void Ok(bool ok, string s) { if (!ok) _bad++; Console.WriteLine((ok ? "  行  " : "  错  ") + s); }

    public static int Run(string[] a)
    {
        _bad = 0; bool v = a.Contains("-v"); var w = a.Where(s => !s.StartsWith('-')).ToArray(); bool On(string s) => w.Length == 0 || w.Contains(s); var sw = Stopwatch.StartNew();
        if (On("open")) OpenRosters();
        if (w.Contains("alliedwar")) AlliedWar();
        if (On("gold")) Gold(v); if (On("maps")) Maps(v); if (On("mixed")) Mixed(v); if (On("many")) Many(v);
        if (On("rules")) { SetupRules.Run(Ok); LastSecond(); }
        if (On("war")) SetupRules.War(Ok); Console.WriteLine(_bad == 0 ? $"全部通过，{sw.Elapsed.TotalSeconds:f1} 秒" : $"{_bad} 项没过，{sw.Elapsed.TotalSeconds:f1} 秒"); return _bad == 0 ? 0 : 1;
    }

    // 正式选兵不套用旧版对照样本的 add/no。联军在模拟里是同队的不同阵营。
    static void OpenRosters()
    {
        var db = GameDb.Get;
        var battles = Skirmish.Eras.SelectMany(e => Skirmish.Battles(e.Key)).ToArray();
        var conflicts = new List<string>();
        var presets = new Dictionary<string, string>
        {
            ["普拉提亚"] = "gs+gk/pe+pe", ["喀罗尼亚"] = "mk+mk/gk+gt",
            ["奥斯特里茨"] = "fr+fr/ru+ao", ["滑铁卢"] = "fr+fr/gb+pr"
        };
        int armies = 0, cards = 0;
        foreach (var f in battles)
        {
            var o = Skirmish.OpenBattle(f, 83, 10000);
            bool valid = Skirmish.WrongSides(o.Sides) == null && Skirmish.Teams(o.Sides) == 2;
            foreach (var s in o.Sides)
            {
                var all = db.KindsOf(s.Nation, s.Era).Where(k => k.Cost > 0 && k.Cls != Cls.Gen);
                valid &= Skirmish.Kinds(s.Nation, s.Era).SequenceEqual(all) && Skirmish.WrongArmy(s) == null;
                armies++;
                foreach (var k in all)
                {
                    var single = new Skirmish.Side { Nation = s.Nation, Era = s.Era, Funds = Math.Max(10000, k.Cost), Army = new() { [k.Id] = 1 } };
                    valid &= Skirmish.WrongArmy(single) == null;
                    cards++;
                }
            }
            if (!valid) conflicts.Add(f.Name);
            if (o.Sides.Count == 2 && !presets.ContainsKey(f.Name)) continue;
            string Teams() => string.Join("/", Enumerable.Range(0, 2).Select(i =>
                string.Join("+", o.Sides.Where(s => s.Team == i).Select(s => s.Nation))));
            Ok(presets.Remove(f.Name, out var expected) && Teams() == expected, f.Name + " 分队 " + Teams());
            Ok(o.Sides.Count == 4 && o.Sides.Select(s => s.Army).Distinct().Count() == 4
                && o.Sides.GroupBy(s => s.Team).All(g => g.Count() == 2), f.Name + " 两队各两方，每一方的编队独立");
            if (f.Name == "滑铁卢")
                Ok(!f.Hyp && f.No.Length == 0 && f.Must.All(a => a == null || a.Count == 0)
                    && f.Units.All(u => u.ValueKind == JsonValueKind.Undefined), "滑铁卢不限定兵种、编队或番号");
            for (int pass = 0; pass < 2; pass++)
            {
                var b = Skirmish.Build(o);
                var found = Skirmish.Famous(o.Map, o.Sides, out int first);
                bool good = found == f && first == o.Sides[0].Team && b.Factions.Count == o.Sides.Count
                    && b.Factions.Select(x => x.Name).Distinct().Count() == o.Sides.Count
                    && b.Factions.All(x => x.Units.All(u => db.Kind[u.Kind].Nat == x.Nation))
                    && b.Factions.Select(x => x.Team).SequenceEqual(Skirmish.TeamOf(o.Sides));
                Ok(good, $"{f.Name} 方向 {pass}，各国独立部署，阵地和同盟关系正确");
                o.Sides.Reverse();
            }
        }
        Ok(presets.Count == 0 && conflicts.Count == 0,
            $"{battles.Length} 场、{armies} 支军队，逐张选购 {cards} 次。异常战例 {string.Join("、", conflicts)}");
    }

    // 以玩家能得到的普通编队实战到结算。只在显式传 alliedwar 时运行。
    static void AlliedWar()
    {
        var cases = Skirmish.Eras.SelectMany(e => Skirmish.Battles(e.Key))
            .Where(f => f.Allies.Any(team => team.Length > 0)).ToArray();
        var results = cases.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(f =>
        {
            var o = Skirmish.OpenBattle(f, 31, 10000);
            var b = new Battle(Skirmish.Build(o)) { Serial = true };
            while (!b.Over && b.T < 1300) { b.Step(); b.Events.Clear(); }
            string team = string.Join("/", o.Sides.GroupBy(s => s.Team).Select(g => string.Join("+", g.Select(s => s.Nation))));
            bool engaged = b.Units.Any(u => u.N < u.N0);
            return (valid: b.Over && engaged, text: $"{f.Name} {team}，经过 {b.T:F0} 秒，胜队 {b.Winner}，战斗结束 {b.Over}");
        }).ToArray();
        foreach (var result in results) Ok(result.valid, result.text);
    }

    // 网页版录数据用的随机数（_stat.js 的 rnd）
    static Func<double> Web(uint s) => () => { unchecked { s += 0x6D2B79F5; uint t = s; t = (t ^ t >> 15) * (t | 1); t ^= t + (t ^ t >> 7) * (t | 61); return (t ^ t >> 14) / 4294967296.0; } };

    sealed class Row { public int N, Own, League, Fill, U, D1, D10, D40, Bad; public double Dist, Cost, WCost; public readonly double[] C = new double[6], W = new double[6]; }
    static int ClsOf(Kind k) => k.Hel ? 5 : k.Cls switch { Cls.Inf => 0, Cls.Cav => 1, Cls.Art => 2, Cls.Veh => 3, _ => 4 };

    // 造价在重做版里有意改过的国家，买兵不再和网页版逐一比：晋国加了吴、齐、新巴比伦以后垫底，便宜了约 5%（docs/handoff/ia-three.md）
    static readonly string[] Repriced = ["ji"];
    // 网页仅有“希腊联军”。拆成三个城邦后，这两场要按实际参战的城邦逐队核对。
    static Dictionary<string, int> Coalition(string era, string map, string old) => (era, map, old) switch
    {
        ("gp", "普拉提亚", "gk") => new() { ["gs_spa"] = 3, ["gk_hop"] = 2, ["gs_hop"] = 5, ["gs_ekd"] = 2, ["gs_jav"] = 1, ["gs_arc"] = 1 },
        ("gp", "喀罗尼亚", "gk") => new() { ["gt_sac"] = 2, ["gt_hop"] = 1, ["gk_hop"] = 5, ["gk_pel"] = 3, ["gk_arc"] = 2, ["gk_ekd"] = 1, ["gk_cav"] = 1 },
        _ => null
    };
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
                    var me = Skirmish.Fill(new Skirmish.Buy { Nation = f.Nat[i], Foes = [f.Nat[1 - i]], Era = era, No = f.No, Must = f.Must[i] }, R); var league = Coalition(era, map, nat[i]);
                    var expected = league ?? web;
                    bool same = me.Count == expected.Count && me.All(p => expected.GetValueOrDefault(p.Key) == p.Value);
                    var own = Skirmish.HistoricArmy(f, i, (uint)(seed * 100 + i)); lock (lk) { row.N++; if (same) { row.Fill++; if (league != null) row.League++; } else if (Repriced.Contains(nat[i])) { row.Fill++; row.Own++; } row.Cost += Skirmish.CostOf(own); row.WCost += Skirmish.CostOf(web); foreach (var (k, n) in own) row.C[ClsOf(db.Kind[k])] += db.Kind[k].Cost * n; foreach (var (k, n) in web) row.W[ClsOf(db.Kind[k])] += db.Kind[k].Cost * n; if (!same && v) far.Add($"{era} {map} {f.Nat[i]}：买得不一样 我 {string.Join(" ", me.Select(p => p.Key + p.Value))} 预期 {string.Join(" ", expected.Select(p => p.Key + p.Value))}"); }
                    o.Sides.Add(new Skirmish.Side { Nation = nat[i], Era = era, Army = web, Attacker = def >= 0 && def != i });
                }
                var b = Skirmish.Build(o); if (def >= 0) { var p = J.E(e, "point"); var q = b.Point.Value; if (MathF.Abs(q.x - p[0].GetSingle()) > .1f || MathF.Abs(q.z - p[1].GetSingle()) > .1f || q.r != p[2].GetSingle() || q.name != p[3].GetString()) lock (lk) far.Add($"{era} {map}：据点不一样 {q} {p.GetRawText()}"); } else if (b.Point != null) lock (lk) far.Add($"{map} 不该有据点");
                for (int i = 0; i < 2; i++)
                {
                    var mine = b.Factions[i].Units.ToList(); foreach (var u in pos[i].EnumerateArray().OrderByDescending(u => u[5].GetString() == "garrison" ? 1 : 0)) // 进驻的先对上
                    {
                        string k = u[0].GetString(); float x = u[2].GetSingle(), z = u[3].GetSingle(); if (u[5].GetString() == "garrison") { int at = mine.FindIndex(q => q.Kind == k && q.Fort >= 0 && q.Form == Form.Garrison); if (at < 0) lock (lk) far.Add($"{era} {map} 没进驻 {k}"); else mine.RemoveAt(at); continue; }
                        var m = mine.Where(q => q.Kind == k).MinBy(q => M0.Hyp(q.X - x, q.Z - z)); mine.Remove(m); if (m.Fort >= 0) lock (lk) far.Add($"{era} {map} 多进驻了 {k}"); float d = M0.Hyp(m.X - x, m.Z - z); int bad = db.Kind[k].Cls == Cls.Air ? 0 : Skirmish.Field.Of(b.MapFile, b.Wide).Bad(x, z); lock (lk) { row.U++; if (d < 1) row.D1++; if (d < 10) row.D10++; if (d < 40) row.D40++; row.Dist += d; if (bad != 0) row.Bad++; if (d >= 40 && v) far.Add($"{era} {map} {(i == 0 ? "南" : "北")} {db.Kind[k].Label}：差 {d:f0} 米 网页 {x:f0},{z:f0} 我 {m.X:f0},{m.Z:f0} {(bad != 0 ? "网页站在坏地方 " + bad : "")}"); }
                    }
                }
            }
        });
        foreach (var s in far.OrderBy(s => s)) Console.WriteLine("   " + s); Console.WriteLine("  年代   军队 买得一样  位置：队 1米内 10米内 40米内 平均差  网页站在坏地方  | 花的钱 我/网页 | 步 骑 炮 车 机 直（占比，我/网页）");
        foreach (var e in Skirmish.Eras) { var r = rows[e.Key]; if (r.N == 0) continue; double sc = r.C.Sum(), sw = r.W.Sum(); Console.WriteLine($"  {e.Key,-4} {r.N,5} {100.0 * r.Fill / r.N,6:f0}%  {r.U,7} {100.0 * r.D1 / r.U,5:f0}% {100.0 * r.D10 / r.U,5:f0}% {100.0 * r.D40 / r.U,5:f0}% {r.Dist / r.U,6:f1} {r.Bad,8}  | {r.Cost / r.N,6:f0}/{r.WCost / r.N,-6:f0} | {string.Join("  ", Enumerable.Range(0, 6).Select(i => $"{100 * r.C[i] / sc:f0}/{100 * r.W[i] / sw:f0}"))}"); }
        int n = rows.Values.Sum(r => r.N), fill = rows.Values.Sum(r => r.Fill); var old = Skirmish.Eras.Where(e => !e.Modern).Select(e => rows[e.Key]).ToArray(); var nw = Skirmish.Eras.Where(e => e.Modern).Select(e => rows[e.Key]).ToArray(); Ok(fill == n, $"买兵：{fill - rows.Values.Sum(r => r.Own + r.League)}/{n} 支军队和网页版一致，{rows.Values.Sum(r => r.League)} 支与分城邦后的联军名单一致，另有 {rows.Values.Sum(r => r.Own)} 支是造价有意改过的（{string.Join("、", Repriced.Select(q => db.Nat[q].Name))}）");
        double Sh(Row[] r, Func<Row, int> g) => 100.0 * r.Sum(g) / r.Sum(q => q.U); Ok(Sh(old, r => r.D10) > 90, $"1914 年以前的位置：{Sh(old, r => r.D1):f1}% 差不到 1 米，{Sh(old, r => r.D10):f1}% 不到 10 米"); Ok(Sh(nw, r => r.D40) > 60, $"1914 年以后的位置：{Sh(nw, r => r.D10):f1}% 不到 10 米，{Sh(nw, r => r.D40):f1}% 不到 40 米"); Ok(!far.Any(s => s.Contains("据点") || s.Contains("进驻")), "据点、进驻的队伍和网页版相同");
    }

    // ---------- 站的地方合不合规矩 ----------
    sealed class Look { public int Sets, Units, Bad, Out, Lap, Ally, Cut, LapWeb, Foot, FootBad, See, SeeWeb, SeeN, SeeWebN, Near = 9999, Tight; public long Men; public double Ms, MsMax, Cold, Room, RoomMin = 1; public readonly List<string> Notes = []; public readonly List<double> T = []; }
    static bool Off(UnitSetup u) => GameDb.Get.Kind[u.Kind] is var k && k.Cls == Cls.Air && !k.Hel;
    // 占的地方按 6×2 个点抽查：有几成落在深水、墙里
    static (int n, int bad) Under(Skirmish.Field W, UnitSetup u) { var (w, d) = Skirmish.SizeOf(u); var (s, c) = MathF.SinCos(u.Dir); int n = 0, bad = 0; for (int e = -5; e <= 5; e += 2) for (int g = -1; g <= 1; g += 2) { n++; float a = e / 5f * w, b = g * d; int q = W.Bad(u.X + a * c + b * s, u.Z - a * s + b * c, 0, u.Fort >= 0); if (q is 2 or 3) bad++; } return (n, bad); }
    static void Check(Skirmish.Options o, BattleSetup b, Look r, string what, object lk)
    {
        var db = GameDb.Get; var W = Skirmish.Field.Of(b.MapFile, b.Wide); int bad = 0, outs = 0, lap = 0, ally = 0, cut = 0, fn = 0, fb = 0, un = 0, near = 9999, men = 0, see = 0, N = b.Factions.Count; bool two = b.Rule != Rule.Brawl; var notes = new List<string>(); string Nm(UnitSetup u) => db.Kind[u.Kind].Label; var All = new List<(UnitSetup u, int f)>(); double room = 0, low = 1; var Z = Skirmish.Zones(o);
        for (int f = 0; f < N; f++)
        {
            var F = b.Factions[f]; float q0 = Skirmish.Room(W, Z[f]); room += q0; low = Math.Min(low, q0); if (F.Units.Count(u => db.Kind[u.Kind].Cls == Cls.Gen) != 1) notes.Add($"{what} {F.Name} 的主将不合规矩"); if (F.Name == null || b.Factions.Count(g => g.Name == F.Name) > 1) notes.Add($"{what} {F.Name} 重名，不合规矩"); if (F.Units.Any(u => u.Name == null && db.Kind[u.Kind].Cls != Cls.Gen)) notes.Add($"{what} {F.Name} 有部队没番号，不合规矩");
            foreach (var u in F.Units)
            {
                if (float.IsNaN(u.X + u.Z + u.Dir)) notes.Add($"{what} {Nm(u)} 位置不合规矩"); if (db.Kind[u.Kind].Cls is not (Cls.Veh or Cls.Air)) men += u.Men; if (Off(u)) continue; un++; All.Add((u, f)); if (u.Fort < 0 && Skirmish.WhyNot(b, f, F.Units.IndexOf(u), u.X, u.Z, u.Dir) is { } no) notes.Add($"{what} {F.Name} {Nm(u)} 自动摆的地方，界面说不行，不合规矩：{no}"); int q = W.Bad(u.X, u.Z, .3f, u.Fort >= 0); if (q != 0) { bad++; notes.Add($"{what} {F.Name} {Nm(u)} 在坏地方（{q}）{u.X:f0},{u.Z:f0}"); } if (u.Fort < 0 && !Skirmish.Inside(F.Zone, u.X, u.Z)) { outs++; notes.Add($"{what} {F.Name} {Nm(u)} 出了布阵区 {u.X:f0},{u.Z:f0}"); }
                float tx = two ? 0 : b.Point.Value.x, tz = two ? F.HomeZ > 0 ? -300 : 300 : b.Point.Value.z; if (u.Fort < 0 && db.Kind[u.Kind].Cls != Cls.Air && !W.Nav.Reach(NavC.Foot, u.X, u.Z, tx, tz)) { cut++; notes.Add($"{what} {F.Name} {Nm(u)} 走不到对面 {u.X:f0},{u.Z:f0}"); } var (n, m) = Under(W, u); fn += n; fb += m;
            }
        }
        for (int i = 0; i < All.Count; i++) for (int j = 0; j < i; j++) if (Skirmish.Overlap(All[i].u, All[j].u, -.02f)) { lap++; if (All[i].f != All[j].f) ally++; notes.Add($"{what} {b.Factions[All[i].f].Name} {All[i].u.Name} 和 {b.Factions[All[j].f].Name} {All[j].u.Name} 叠着 {All[i].u.X:f0},{All[i].u.Z:f0} {All[j].u.X:f0},{All[j].u.Z:f0}"); }
        foreach (var (u, f) in All) { bool s = false; foreach (var (v, g) in All) { if (b.Factions[f].Team == b.Factions[g].Team) continue; float d = M0.Hyp(u.X - v.X, u.Z - v.Z); near = Math.Min(near, (int)d); if (!s && d < b.Sight && W.Los(u.X, u.Z, 1.7f, v.X, v.Z, 1.6f)) s = true; } if (s) see++; }
        lock (lk) { r.Sets++; r.Units += un; r.Bad += bad; r.Out += outs; r.Lap += lap; r.Ally += ally; r.Cut += cut; r.Foot += fn; r.FootBad += fb; r.See += see; r.SeeN += un; r.Men += men; r.Near = Math.Min(r.Near, near); r.Room += room / N; r.RoomMin = Math.Min(r.RoomMin, low); if (low < .4) { r.Tight++; notes.Add($"{what} 有一家的布阵区只有 {low * 100:f0}% 站得住"); } r.Notes.AddRange(notes); if (men > 12400) r.Notes.Add($"{what} 有 {men} 人，超过 12000"); }
    }
    static BattleSetup Timed(Skirmish.Options o, Look r, object lk) { var sw = Stopwatch.StartNew(); Skirmish.Build(o); double c = sw.Elapsed.TotalMilliseconds; sw.Restart(); var b = Skirmish.Build(o); double w = sw.Elapsed.TotalMilliseconds; lock (lk) { r.Cold += c; r.Ms += w; r.MsMax = Math.Max(r.MsMax, w); } return b; }
    static void Tell(string name, Look r, bool v)
    {
        foreach (var s in r.Notes.OrderBy(s => s).Take(v ? 200 : 6)) Console.WriteLine("   " + s); Console.WriteLine($"  {name}：{r.Sets} 场，{r.Units} 支部队，每场 {r.Men / Math.Max(1, r.Sets)} 人；布阵区平均 {100 * r.Room / r.Sets:f0}% 站得住（最少 {100 * r.RoomMin:f0}%）；占地抽查 {100.0 * r.FootBad / Math.Max(1, r.Foot):f1}% 压着深水或墙；开局看得见敌人的 {100.0 * r.See / Math.Max(1, r.SeeN):f0}%{(r.SeeWebN > 0 ? $"（网页版的位置 {100.0 * r.SeeWeb / r.SeeWebN:f0}%）" : "")}；敌我最近 {r.Near} 米；头一次 {r.Cold / r.Sets:f0} 毫秒，再摆一次 {r.Ms / r.Sets:f0} 毫秒（最慢 {r.MsMax:f0}）");
        Ok(r.Bad == 0 && r.Out == 0 && r.Cut == 0, $"站在水里、屋里、石头上、场外的 {r.Bad} 支，出了布阵区的 {r.Out} 支，走不到敌人那边的 {r.Cut} 支"); Ok(r.Lap == 0, $"叠在一起的 {r.Lap} 对，其中和别家叠着的 {r.Ally} 对{(r.LapWeb > 0 ? $"（网页版的位置 {r.LapWeb} 对）" : "")}"); if (r.Notes.Any(s => s.Contains("不合规矩") || s.Contains("超过"))) Ok(false, "主将、名字、番号或人数不合规矩");
    }
    static long Hash(BattleSetup b) { long h = 17; foreach (var f in b.Factions) { h = h * 31 + BitConverter.SingleToInt32Bits(f.HomeDir); foreach (var u in f.Units) h = h * 31 + ((long)BitConverter.SingleToInt32Bits(u.X) << 32 ^ (uint)BitConverter.SingleToInt32Bits(u.Z)) + u.Men * 7 + u.Kind.Length; } return h; }
    // 全部地图，照当年的双方
    static void Maps(bool v)
    {
        var r = new Look(); var lk = new object(); string dir = Path.Combine(Paths.Data, "local", "stat"); var web = Directory.Exists(dir) ? Directory.GetFiles(dir, "setup_*.json").SelectMany(f => JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray()).Where(e => J.I(e, "seed") == 1).ToLookup(e => J.S(e, "id")) : null; int none = 0;
        Parallel.ForEach(Skirmish.Maps, P4, m =>
        {
            var F = Skirmish.Battles(m).ToArray(); if (F.Length == 0) { lock (lk) none++; return; } foreach (var f in F)
            {
                var o = Skirmish.Historic(f); var b = Timed(o, r, lk); Check(o, b, r, f.Name, lk); var e = web?[m.Id].FirstOrDefault(e => J.S(e, "era") == f.Era) ?? default; if (e.ValueKind != JsonValueKind.Object) continue; var W = Skirmish.Field.Of(b.MapFile, b.Wide); var P = new UnitSetup[2][];
                for (int i = 0; i < 2; i++) P[i] = J.E(e, "pos")[i].EnumerateArray().Select(u => new UnitSetup { Kind = u[0].GetString(), Men = u[1].GetInt32(), X = u[2].GetSingle(), Z = u[3].GetSingle(), Dir = i == 0 ? C.PI : 0, Form = u[5].GetString() switch { "column" => Form.Column, "skirm" => Form.Skirm, "battery" => Form.Battery, "garrison" => Form.Garrison, _ => Form.Line } }).Where(u => !Off(u)).ToArray();
                int lap = 0, see = 0; foreach (var S in P) for (int a = 0; a < S.Length; a++) for (int c = 0; c < a; c++) if (Skirmish.Overlap(S[a], S[c], -.02f)) lap++; for (int i = 0; i < 2; i++) foreach (var u in P[i]) if (P[1 - i].Any(q => M0.Hyp(u.X - q.X, u.Z - q.Z) < b.Sight && W.Los(u.X, u.Z, 1.7f, q.X, q.Z, 1.6f))) see++; lock (lk) { r.LapWeb += lap; r.SeeWeb += see; r.SeeWebN += P[0].Length + P[1].Length; }
            }
        });
        Ok(none == 0, $"{Skirmish.Maps.Length} 张地图里没有名仗的 {none} 张"); Tell("当年的双方", r, v);
    }
    static Skirmish.Side Any(ref Rand g, Sim.Era[] E, int team, int funds) { var e = E[g.I(E.Length)]; var N = Skirmish.Nations(e.Key).ToArray(); var n = N[g.I(N.Length)]; var P = Skirmish.Presets(n.Key).ToArray(); return new Skirmish.Side { Nation = n.Key, Era = e.Key, Preset = P[g.I(P.Length)].key, Team = team, Size = g.P(.3f) ? 1.4f : 1, Funds = funds }; }
    static readonly Sim.Era[] Old = Skirmish.Eras.Where(e => !e.Modern).ToArray(), Late = Skirmish.Eras.Where(e => e.Modern).ToArray();
    static string Who(Skirmish.Options o) => $"{o.Map.Id} {string.Join(" ", o.Sides.Select(s => $"{s.Nation}:{s.Era}{(s.Team >= 0 ? "/" + s.Team : "")}"))}{(o.Rule == Rule.Hold ? " 攻守" : "")}";
    // 自动买的军队合不合规矩；同样的设置摆两次是不是一模一样
    static void Twice(Skirmish.Options o, BattleSetup b, Look r, object lk, ref int same)
    {
        for (int i = 0; i < o.Sides.Count; i++) { var s = o.Sides[i]; s.Army = Skirmish.Fill(s, o.Sides, o.Seed * 31 + (uint)i); string w = Skirmish.WrongArmy(s, o.Sides); if (w != null) lock (lk) r.Notes.Add($"{Who(o)} {s.Nation}:{s.Era} 自动买的军队不合规矩：{w}"); s.Army = null; } if (Hash(b) == Hash(Skirmish.Build(o))) lock (lk) same++;
    }
    // 全部地图，1 对 1，年代、国家、方子都随机，一半是古对今；遭遇、攻守各一场
    static void Mixed(bool v)
    {
        var r = new Look[4]; for (int i = 0; i < 4; i++) r[i] = new Look(); var lk = new object(); int same = 0;
        Parallel.ForEach(Skirmish.Maps, P4, m =>
        {
            for (int rule = 0; rule < 2; rule++)
            {
                var g = new Rand(77, rule, m.I, Use.Misc); bool mix = (m.I + rule) % 2 == 0; int k = g.I(2), n = 0; var o = new Skirmish.Options { Map = m, Seed = (uint)(m.I * 2 + rule + 1), Rule = (Rule)rule, Sky = g.P(.2f) ? Sky.Mist : Sky.Clear, Hour = g.P(.2f) ? 22.5f : 12 }; for (int i = 0; i < 2; i++) { var s = Any(ref g, mix ? i == k ? Old : Late : Skirmish.Eras, -1, 10000); s.Attacker = rule == 1 && i == k; o.Sides.Add(s); }
                bool cross = GameDb.Get.Era[o.Sides[0].Era].Modern != GameDb.Get.Era[o.Sides[1].Era].Modern; var q = r[(cross ? 0 : 2) + rule]; var b = Timed(o, q, lk); Check(o, b, q, Who(o), lk); Twice(o, b, q, lk, ref n); lock (lk) same += n;
            }
        });
        Tell("1 对 1，古对今，遭遇", r[0], v); Tell("1 对 1，古对今，攻守", r[1], v); Tell("1 对 1，都是古、都是今，遭遇", r[2], v); Tell("1 对 1，都是古、都是今，攻守", r[3], v); Ok(same == Skirmish.Maps.Length * 2, $"同样的设置摆两次一模一样：{same}/{Skirmish.Maps.Length * 2}"); Ok(r[0].Sets + r[1].Sets >= 85, $"古对今 {r[0].Sets + r[1].Sets} 场，共 {r.Sum(q => q.Sets)} 场");
    }
    // 全部地图，每张图五种分法，年代、国家随机
    static readonly (string n, int[] t)[] Splits = [("2 对 2", [0, 0, 1, 1]), ("1 对 3", [0, 1, 1, 1]), ("4 对 4", [0, 1, 0, 1, 0, 1, 0, 1]), ("三队（2、2、1 家）", [0, 1, 2, 0, 1]), ("八方混战", [-1, -1, -1, -1, -1, -1, -1, -1]), ("三方混战", [-1, -1, -1]), ("四方混战", [-1, -1, -1, -1])];
    static void Many(bool v)
    {
        var r = Splits.Select(_ => new Look()).ToArray(); var lk = new object(); int same = 0, sets = 0;
        Parallel.ForEach(Skirmish.Maps, P4, m =>
        {
            for (int s = 0; s < Splits.Length; s++)
            {
                var g = new Rand(99, s, m.I, Use.Misc); var t = Splits[s].t; int n = 0; var o = new Skirmish.Options { Map = m, Seed = (uint)(m.I * 8 + s + 1), Rule = s < 3 && (m.I + s) % 2 == 0 ? Rule.Hold : Rule.Meet, Sky = g.P(.15f) ? Sky.Mist : Sky.Clear, Hour = g.P(.15f) ? 22.5f : 12 }; for (int i = 0; i < t.Length; i++) { var q = Any(ref g, Skirmish.Eras, t[i], Skirmish.DefaultFunds(t.Length)); q.Attacker = o.Rule == Rule.Hold && t[i] == m.I / 2 % 2; o.Sides.Add(q); }
                var b = Timed(o, r[s], lk); Check(o, b, r[s], Who(o), lk); Twice(o, b, r[s], lk, ref n); lock (lk) { same += n; sets++; }
            }
        });
        for (int s = 0; s < Splits.Length; s++) Tell(Splits[s].n, r[s], v); Ok(same == sets, $"同样的设置摆两次一模一样：{same}/{sets}");
    }
}
