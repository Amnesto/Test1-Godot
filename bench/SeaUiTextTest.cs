using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 海战界面里不碰画面的那一半：选项、配兵、存档、文字、按钮、射界、编队、战报。seauitexttest [组名…]，非 0 就是没过
public static class SeaUiTextTest
{
    static int _n, _bad; static readonly JsonSerializerOptions Js = new() { IncludeFields = true };
    static void Ok(bool ok, string s) { _n++; if (!ok) { _bad++; if (_bad <= 60) Console.WriteLine("  不对：" + s); } }
    static void Eq<T>(T a, T b, string s) => Ok(EqualityComparer<T>.Default.Equals(a, b), $"{s}：得到 {a}，应当是 {b}"); static void Near(float a, float b, float e, string s) => Ok(MathF.Abs(a - b) <= e, $"{s}：得到 {a}，应当是 {b}");
    // 给玩家看的字：不许空、不许有 NaN、没填的占位、连着的标点、别的语言漏进来的词
    static readonly Regex BadS = new(@"\||NaN|∞|Infinity|undefined|null|\{|\}|，，|、、|。。|，$|、$|^，|^、|\(\)|（）|  |  "); static void Say(string s, string at) => Ok(!string.IsNullOrWhiteSpace(s) && !BadS.IsMatch(s), $"{at}：「{s}」");
    static SeaDb Db => SeaDb.Get; static IEnumerable<(string nat, string era)> All() { foreach (var e in GameDb.Get.SeaEras) foreach (var n in SeaShop.Nations(e.Key)) if (SeaShop.Has(n, e.Key)) yield return (n, e.Key); }

    public static int Run(string[] a)
    {
        (string, Action)[] G = [("count", Count), ("m0", () => Modern("m0")), ("m2", () => Modern("m2")), ("keys", Keys), ("texts", Texts), ("gen", Gen), ("buy", Buy), ("saves", Saves), ("form", Formula), ("status", Status), ("rate", Rate), ("btns", Btns), ("groups", GroupsT), ("arcs", Arcs), ("tip", Tips), ("how", How), ("chart", Chart), ("split", Splits), ("field", Fields), ("pairs", Pairs), ("pace", Pace), ("rep", Rep), ("known", KnownT), ("shells", ShellsT)];
        if (a.Contains("split!")) { _hard = true; a = ["split"]; } foreach (var (k, f) in G) { if (a.Length > 0 && !a.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = System.Diagnostics.Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(); Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对{(Db.Real ? "" : "（样船样图，真资料到了再跑一遍）")}"); return _bad;
    }

    static void Count()
    {
        Eq(GameDb.Get.SeaEras.Length, 20, "海战年代");
        Ok(GameDb.Get.SeaEras.Any(e => e.Key == "m0") && GameDb.Get.SeaEras.Any(e => e.Key == "m2"), "2000 和 2020 年代均开放海战");
        foreach (var e in GameDb.Get.Eras.Where(e => J.B(e.Raw, "landOnly")))
        {
            Ok(!GameDb.Get.SeaEras.Contains(e), $"{e.Name} 混入海战选项");
            Ok(!Db.Maps.Any(m => m.Eras.Contains(e.Key)), $"{e.Name} 混入海图");
            Ok(!Db.Navies.Any(n => n.Era == e.Key), $"{e.Name} 混入舰队");
        }
        Eq(SeaBtns.All.Length, (int)SeaBtn.Count, "命令按钮"); Eq(SeaBtns.Wing.Length, (int)WingBtn.Count, "机群命令"); for (int i = 0; i < SeaBtns.All.Length; i++) Eq((int)SeaBtns.All[i].B, i, "按钮次序"); Ok(SeaBtns.All.Select(d => d.Hot).Distinct().Count() == SeaBtns.All.Length, "两个按钮一个键"); Ok(SeaBtns.Wing.Select(d => d.Hot).Distinct().Count() == 4, "两个机群命令一个键");
        foreach (var d in SeaBtns.All) Ok(!new[] { "Q", "E", "W", "A", "S", "D" }.Contains(d.Hot), $"{d.Name} 占了镜头的键 {d.Hot}"); foreach (var (n, l) in new[] { (4, SeaOpt.Funds.Length), (3, SeaOpt.Dist.Length), (4, SeaOpt.Wind.Length), (5, SeaOpt.Hours.Length), (7, SeaOpt.Skies.Length), (3, SeaOpt.Times.Length), (3, SeaOpt.Skills.Length), (5, SeaOpt.Forms.Length) }) Eq(l, n, "选项个数");
        Ok(SeaOpt.Times.Select(q => q.v * 60f).SequenceEqual(SeaC.Limits), "时限和合同里的不一样"); Ok(SeaC.Speeds.SequenceEqual([1, 5, 10, 20, 30]), "倍速"); foreach (var q in SeaOpt.Skies.Skip(1)) Ok(Enum.TryParse<Sky>(q.v, out _), "天气 " + q.v);
        if (!Db.Real) return; (string e, int n)[] M = [("bz", 2), ("ia", 3), ("gp", 7), ("rr", 5), ("re", 6), ("em", 5), ("hm", 4), ("lm", 5), ("dis", 9), ("tyw", 4), ("syw", 4), ("nap", 9), ("in", 4), ("bx", 3), ("ww", 10), ("w2", 14), ("c6", 9), ("c8", 11), ("m0", 7), ("m2", 8)]; Ok(Db.Maps.Length >= 134, $"海图 {Db.Maps.Length} 张，网页版 101，通用 5，2000 年代 6，2020 年代 8，春秋战国补充 4，楚汉补充 1，三国补充 2，加里波利 1，三十年战争 2，七年战争 1，法伊补充 3"); foreach (var e in GameDb.Get.SeaEras) { var m = M.FirstOrDefault(q => q.e == e.Key); int k = SeaOpt.Maps(e.Key).Length; Ok(k > 0, $"{e.Name} 没有海图"); if (m.n > 0) Ok(k >= m.n, $"{e.Name} 海图 {k} 张，应至少有 {m.n} 张"); }
    }
    // 假想图换边、三档开场距离都要摆得下。自动配舰受年份约束，玩家手选可以跨年。
    static void Modern(string era)
    {
        if (!Db.Real) return;
        bool recent = era == "m2";
        int count = recent ? 8 : 7;
        string[] nats = recent ? ["ya", "yb", "yr", "yc", "yk", "yp"] : ["ua", "ub", "ur", "uc", "uf", "uq"];
        var charts = SeaOpt.Maps(era).Where(SeaOpt.Drill).ToArray();
        Eq(charts.Length, count, era + " 推演图");
        Ok(charts.SelectMany(m => m.Nats).ToHashSet().SetEquals(nats), era + " 推演涵盖各参战国");
        Eq(charts.Select(m => string.Join(",", m.Nats.Order())).Distinct().Count(), count, era + " 每张图对阵不同");
        foreach (var m in charts)
        {
            Ok((recent ? m.Year is >= 2020 and <= 2026 : m.Year is >= 2001 and <= 2010) && SeaOpt.When(m).Contains("假想推演"), m.Name + " 标明假想推演和年份");
            Ok(m.No0 == m.No1 && m.No0.Length > 0, m.Name + " 换边后按同一年份配舰");
            string[] no = m.No0.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (string k in no) Ok(Db.Ship[k].Eras is [var only] && only == era, m.Name + " 年份限制中有其他年代的船 " + k);
            foreach (int me in new[] { 0, 1 })
            {
                var c = new SeaMeet { Era = era, Map = m.Key, Me = me };
                c.Fix(23);
                Ok(c.Nat.SequenceEqual(me == 0 ? m.Nats : m.Nats.Reverse()), m.Name + " 交换推演双方");
                foreach (string pre in new[] { "bal", "lite", "big" })
                    for (int side = 0; side < 2; side++)
                    {
                        var fleet = c.Fill(side, pre, 5);
                        Ok(fleet.Count > 0 && !fleet.Keys.Intersect(no).Any(), $"{m.Name} {c.Nat[side]} {pre} 年份");
                    }
                foreach (var (dist, name) in SeaOpt.Dist)
                {
                    c.Dist = dist;
                    var opt = c.Opt(7);
                    SeaSkirmish.Span(opt, out float sep, out float r);
                    Near(opt.Sep > 0 ? opt.Sep : sep, (recent ? 60000 : 48000) * m.Sep * dist, 1, $"{m.Name} {name} 开场距离");
                    Ok(r >= (recent ? 70000 : 56000) && c.Why() == "", $"{m.Name} {name} 战场半径 {r} 米，能开战");
                    var field = SeaSkirmish.Build(opt);
                    Ok(field.Fleets.Select(f => f.Nation).SequenceEqual(m.Nats)
                        && field.Fleets.All(f => f.Ships.Count > 0 && !f.Ships.Any(s => no.Contains(s.Type))), m.Name + " 双方部署");
                }
            }
        }
        var early = charts.First(m => m.Year == (recent ? 2020 : 2001));
        string type = recent ? "ya_frd" : "ub_45", nation = recent ? "ya" : "ub";
        Ok(early.No0.Split(',').Contains(type) && SeaShop.Pool(nation, era, false).Any(t => t.Key == type),
            $"{early.Year} 年自动配舰排除 {type}，保留手选");
    }
    // 代码里写到的字，表里都有。写错键时会悄悄用备用的词，所以直接扫源码
    static void Keys()
    {
        string root = Path.GetDirectoryName(Path.GetFullPath(Paths.Data)); var seen = new HashSet<string>(); foreach (var d in new[] { Path.Combine(root, "sim", "Sea", "Ui"), Path.Combine(root, "src", "Ui", "Sea") }) if (Directory.Exists(d)) foreach (var f in Directory.EnumerateFiles(d, "*.cs")) { string s = File.ReadAllText(f); foreach (Match m in Regex.Matches(s, "(?:W|T|Put)\\((?:\"[^\"]*\", )?(?:[^()\"]*\\? )?\"((?:ACT|FL|OFL|AL|ML|SL|SM|HL|ORD|WB|TUT|NOFLEET|NOPE|FORM|how|tut)\\.[^\"]+)\"")) seen.Add(m.Groups[1].Value); foreach (Match m in Regex.Matches(s, "\"((?:how|tut|TUT|HL|AL|ACT)\\.[^\"{]+)\"")) seen.Add(m.Groups[1].Value); }
        Ok(seen.Count > 80, $"只找到 {seen.Count} 个键"); foreach (var k in seen) if (!k.EndsWith('.')) Ok(Db.Word(k, null) != null, "表里没有 " + k);
        string[] pref(string p) { var o = new List<string>(); foreach (var k in Words()) if (k.StartsWith(p)) o.Add(k); return [.. o]; } Eq(pref("NOFLEET.").Length, 11, "NOFLEET"); Eq(pref("NOPE.").Length, 9, "NOPE"); Eq(pref("FORM.").Select(k => k.Split('.')[1]).Distinct().Count(), 4, "FORM"); Eq(pref("ACT.").Length, 16, "ACT"); Eq(pref("TUT.").Length, 6, "特拉法加引导"); Eq(pref("HOME.").Length, 20, "默认海图"); Eq(SeaOpt.Home("m2").Name, "菲律宾海", "2020 年代默认海图"); Eq(SeaOpt.Home("m0").Name, "西太平洋", "2000 年代默认海图");
        foreach (var p in SeaBtns.Pace) { Ok(p == "stop" || Db.Word("SL." + p, null) != null, "SL." + p); Ok(p == "stop" || Db.Word("SM." + p, null) != null, "SM." + p); } foreach (var p in SeaBtns.FireK) { Ok(Db.Word("FL." + p, null) != null, "FL." + p); Ok(Db.Word("OFL." + p, null) != null, "OFL." + p); } foreach (var p in SeaBtns.MslK) Ok(Db.Word("ML." + p, null) != null, "ML." + p);
        foreach (var k in Words()) if (k.StartsWith("how.") || k.StartsWith("tut.")) Ok(seen.Contains(k), $"表里的 {k} 没有地方用到");
    }
    static string[] Words() { using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Data, "sea", "text_ui.json"))); return [.. d.RootElement.EnumerateObject().Select(p => p.Name)]; }
    static void Texts()
    {
        using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Data, "sea", "text_ui.json"))); foreach (var p in d.RootElement.EnumerateObject()) { string s = p.Value.GetString(); Say(s, p.Name); Ok(Regex.Matches(s, @"\[b\]").Count == Regex.Matches(s, @"\[/b\]").Count, p.Name + " 粗体没配对"); }
        foreach (var t in Db.Ships) { Say(SeaShop.Name(t), t.Key + " 名"); Say(SeaShop.Row(t), t.Key + " 小字"); if (t.Nats.Length > 0) Say(SeaShop.About(t), t.Key + " 说明"); Say(SeaShop.Title(SeaShop.Of(t), t), t.Key + " 组"); if (t.Mounts.Length > 0 || t.Bats.Length > 0 || t.Torp != null) Say(SeaShop.Arms(t), t.Key + " 武器"); if (t.Air.Length > 0) Say(SeaShop.AirOf(t), t.Key + " 飞机"); foreach (string e in new[] { "" }.Concat(t.Eras)) foreach (var b in SeaShop.Bars(t, e)) { Say(b.Name + b.Val, $"{t.Key} {e} 条"); Ok(b.K is >= 0 and <= 1, $"{t.Key} {b.Name} 条长 {b.K}"); } Ok(SeaShop.Max(t) >= 1, t.Key + " 上限"); }
        foreach (var m in Db.Maps) { Say(SeaOpt.Sum(m, "", -1, -1, 120), m.Key); Say(SeaOpt.Tip(m), m.Key + " 说明"); Say(m.Name, m.Key); } foreach (var e in GameDb.Get.SeaEras) foreach (var n in SeaShop.Nations(e.Key)) { Say(SeaShop.NatName(n, e.Key), n + e.Key); if (!SeaShop.Has(n, e.Key)) Say(SeaShop.NoFleet(n, e.Key), n + " 没有海军"); }
        foreach (SeaForm f in Enum.GetValues<SeaForm>()) { Say(SeaTxt.FormName(f), "队形"); Say(SeaTxt.FormTip(f, false), "队形"); Say(SeaTxt.FormTip(f, true), "队形"); } foreach (Fate f in Enum.GetValues<Fate>()) foreach (SState s in Enum.GetValues<SState>()) Say(SeaTxt.Fated(s, f, false, "", false), "结局"); foreach (Weap w in Enum.GetValues<Weap>()) if (w != Weap.None) Say(SeaTxt.Arm(w), "兵器");
    }
    // 说法按装备分（SeaShop.Old、Ww2、Cold），不看年代。这里拿船型写的年代来对：对不上的要么是资料漏了装备，要么是分法不对。六十年代还有不少只带火炮的驱逐舰（鞍山级、快速级），所以只要求它有高炮
    static void Gen()
    {
        int R(string k) => Array.FindIndex(GameDb.Get.SeaEras, e => e.Key == k); int w2 = R("w2"), c6 = R("c6"), tyw = R("tyw"); int miss = 0; foreach (var t in Db.Ships) { if (t.Eras.Length == 0) continue; int lo = t.Eras.Min(R), hi = t.Eras.Max(R); if (SeaShop.Cold(t) && hi < c6 || SeaShop.Ww2(t) && hi < w2 - 1 || SeaShop.Old(t) && lo > tyw && t.L > 20 || !SeaShop.Ww2(t) && lo >= c6 && t.L > 60) { miss++; if (Db.Real) Ok(false, $"{t.Key} {t.Name}（{string.Join(" ", t.Eras)}）古 {SeaShop.Old(t)} 高炮 {SeaShop.Ww2(t)} 导弹 {SeaShop.Cold(t)}"); } } Console.WriteLine($"    {Db.Ships.Length} 种船，和年代对不上的 {miss}");
    }
    static void Buy()
    {
        int n = 0, thin = 0; foreach (var (nat, era) in All()) foreach (var (f, _) in SeaOpt.Funds) foreach (string pre in new[] { "bal", "big", "lite" })
                {
                    var m = new SeaMeet { Era = era, Funds = f }; m.Map = SeaOpt.Home(era).Key; var d = m.Duo(); m.Nat = [nat, d[0] == nat ? d[1] : d[0]]; var a = m.Fill(0, pre, 7); var b = m.Fill(0, pre, 7); string at = $"{nat}:{era} {f} {pre}"; n++; Ok(a.Count > 0, at + " 一条都没配"); Ok(SeaShop.Cost(a) <= f + .01f, $"{at} 花了 {SeaShop.Cost(a)}"); Ok(SeaShop.Packs(a) <= SeaShop.MaxU, $"{at} {SeaShop.Packs(a)} 组"); Ok(SeaShop.Ships(a) <= SeaShop.MaxN, $"{at} {SeaShop.Ships(a)} 艘"); foreach (var (k, c) in a) Ok(c <= SeaShop.Max(Db.Ship[k]), $"{at} {k} {c} 超过上限"); if (era is "w2" or "c6" or "c8" or "m0" or "m2") Ok(a.Where(q => Db.Ship[q.Key].Sub).Sum(q => q.Value) <= 4, at + " 潜艇太多"); Ok(a.OrderBy(q => q.Key).SequenceEqual(b.OrderBy(q => q.Key)), at + " 两次不一样"); if (SeaShop.Cost(a) < f * .5f && SeaShop.Packs(a) < SeaShop.MaxU && SeaShop.Ships(a) < SeaShop.MaxN * .8f) thin++;
                    var P = SeaShop.Pool(nat, era, false); foreach (var t in P.Take(3)) { string w = SeaShop.CantAdd(a, t, f, "我军"); if (w == "") Ok(SeaShop.Cost(a) + SeaShop.Unit(t) <= f + .02f, at + " 能加却超支"); else Say(w, at); }
                }
        Console.WriteLine($"    {n} 种配法，花不到一半的 {thin}");
    }
    static void AlliedFleets()
    {
        var m = new SeaMeet { Era = "gp", Map = "gp_1" };
        m.Fix(5);
        Eq(m.Add(0, "gt", 11), 1, "底比斯加入雅典");
        Eq(m.Add(1, "gq", 12), 1, "齐国加入斯巴达");
        Eq(m.Add(0, "gt", 13), 2, "同国再次加入会新增舰队");
        m.At(0, 2).Army.Clear();
        Ok(m.Count(0) == 3 && m.Count(1) == 2 && m.At(0, 1).Army.Count > 0 && m.Why(false).Contains("底比斯 2"), "重复舰队独立清空，按编号提示");
        m.Drop(0, 2);
        Eq(m.Add(0, "zo", 14), -1, "无海军不能加入");
        Eq(m.Add(0, "ya", 15), -1, "不同年代不能加入");
        m.At(0, 1).Form = (int)SeaForm.Line;
        m.Lead(0, 1); m.Me = 1;
        var a = m.Opt(8).Sides;
        Ok(m.Total == 4 && m.Index(0) == 2 && a.Select(s => s.Nation).SequenceEqual(["gs", "gq", "gt", "gk"])
            && a.Select(s => s.Team).SequenceEqual([1, 1, 0, 0])
            && a.Count(s => s.Human) == 1 && a[2].Human && a[2].Form == SeaForm.Line, "换边后指挥新主国，队形随国");
        for (int i = 0; i < a.Count; i++)
            Ok(a[i].Fleet.Count > 0 && a[i].Fleet.Keys.All(k => Db.ShipsOf(a[i].Nation, m.Era).Any(t => t.Key == k))
                && SeaShop.Cost(a[i].Fleet) <= m.Funds, a[i].Nation + "独立配舰");
        Go("两队四国", m.Opt(8), m.Why());
        m.At(1, 1).Army.Clear();
        var back = JsonSerializer.Deserialize<SeaMeet>(JsonSerializer.Serialize(m, Js), Js); back.Fix(7);
        Ok(back.Total == 4 && back.At(1, 1).Army.Count == 0 && back.Why(false).Contains("齐国")
            && SeaMini.Build(back.Opt(7), 64, 64).Set.Fleets[1].Ships.Count == 0, "盟国清空后存档、预览均保留空编队，开战说明哪个盟国缺船");
        back.Drop(1, 1);
        Eq(back.Why(false), "", "移除空盟国后可以开战");
        back.Drop(0, 0);
        Ok(back.Nat[0] == "gk" && back.Total == 2, "移除指挥国后由另一国接替");
        for (int i = 0; i < 6; i++) back.Add(0, "gk", 22);
        Ok(back.Total == 8 && back.Add(1, "gs", 13) < 0, "重复国家仍受两队八方上限约束");
        var eight = back.Opt(42);
        Eq(eight.Sides.Select(s => s.Name).Distinct().Count(), 8, "七支雅典舰队与一支斯巴达舰队各有队名");
        for (int j = 0; j < 7; j++)
            back.Put(0, j, new SeaSide { Nat = "gk", Era = "gp", Army = new() { [a[3].Fleet.Keys.First()] = 1 } });
        Go("同队七支雅典舰队", back.Opt(42), back.Why());
        back.Me = 0; back.Army[0] = new() { [a[3].Fleet.Keys.First()] = 1 };
        back.Preset(90, true);
        Ok(back.Total == 2 && back.Nat.SequenceEqual(["gk", "gs"]) && back.Army[0].Values.SequenceEqual([1]),
            "切回战例时只留参战国家，保留本国手选舰队");
        var era = SeaOpt.Recent;
        var early = SeaOpt.Maps(era).First(q => q.Year == 2020 && q.Nats[0] == "yr");
        var drill = new SeaMeet { Era = era, Map = early.Key };
        drill.Fix(5); drill.Army[0] = new() { ["yr_885"] = 1 };
        drill.Preset(75, true);
        Ok(early.No0.Split(',').Contains("yr_885") && drill.Opt(75).Sides[0].Fleet.ContainsKey("yr_885"), "按推演切换双方时保留手选的其他年份舰型");
    }
    static void TrafalgarFleets()
    {
        static SeaMeet Reload(SeaMeet src)
        {
            var copy = JsonSerializer.Deserialize<SeaMeet>(JsonSerializer.Serialize(src, Js), Js);
            copy.Fix(32);
            return copy;
        }
        var map = Db.Maps.Single(SeaOpt.IsTrafalgar);
        Eq(map.Name, "特拉法加角", "使用普通海图");
        foreach (int me in new[] { 0, 1 })
        {
            var m = new SeaMeet { Scene = SeaOpt.Trafalgar, Map = "nap_0", Era = "nap", Me = me };
            m.Fix(52);
            int franco = 1 - me;
            Ok(m.Scene == "" && m.Map == map.Key && !m.CanDuo && m.Total == 4
                && m.Members(me).SequenceEqual(["gb", "gb"]) && m.Members(franco).SequenceEqual(["fr", "ep"]),
                $"旧版特拉法加存档换成两支英国舰队对法国和西班牙，我在第 {me + 1} 端");
            var opt = m.Opt(7);
            Ok(opt.Scenario == null && opt.Sides.Select(s => s.Nation).SequenceEqual(["gb", "gb", "fr", "ep"])
                && opt.Sides.Single(s => s.Human).Nation == (me == 0 ? "gb" : "fr")
                && opt.Sides[0].Team == opt.Sides[1].Team && opt.Sides[0].Team != opt.Sides[2].Team
                && opt.Sides[2].Team == opt.Sides[3].Team && opt.Sides[0].Name == "英国 1" && opt.Sides[1].Name == "英国 2",
                "保留旧档指挥一方，两支英国舰队分名同队");
            foreach (var s in opt.Sides)
                Ok(s.Fleet.Count > 0 && SeaShop.Cost(s.Fleet) <= m.Funds &&
                    s.Fleet.Keys.All(k => SeaShop.Pool(s.Nation, "nap", false).Any(t => t.Key == k)), s.Nation + " 本国可选船");
            var live = SeaSkirmish.Build(opt);
            Ok(!live.Scenario && live.Fleets.Count == 4 && live.Fleets.All(f => f.Ships.Count > 0)
                && live.Fleets.Select(f => f.Name).Distinct().Count() == 4, "普通特拉法加角四支独立舰队部署");
            Go("特拉法加角自由编队", opt, m.Why());
            m.Army[me] = new() { [opt.Sides[0].Fleet.Keys.First()] = 1 };
            m.At(me, 1).Army.Clear();
            m.At(me, 1).Form = (int)SeaForm.Line;
            m = Reload(m);
            Ok(m.Total == 4 && m.MemberName(me, 1) == "英国 2" && m.At(me, 1).Army.Count == 0
                && m.Army[me].Count == 1 && m.At(me, 1).Form == (int)SeaForm.Line, "重复舰队独立存取编队和队形");
            m.Lead(franco, 1);
            m.Army[franco] = new() { [opt.Sides[3].Fleet.Keys.First()] = 1 };
            m.At(franco, 1).Army.Clear();
            m.Add(me, "gb", 7);
            Ok(m.CanDuo, "切换指挥国和添加盟国后可恢复参战国");
            m.Preset(9, true);
            Ok(!m.CanDuo && m.Total == 4 && m.At(franco, 1).Army.Values.SequenceEqual([1])
                && m.Army[franco].Count == 0 && m.Why(false) != "", "重选后保留西班牙的手选编队和法国的空名单");
            Ok(m.At(me, 1).Army.Count == 0 && m.Army[me].Count == 1 && m.At(me, 1).Form == (int)SeaForm.Line,
                "重选按顺序保留英国前两队，空名单不补船");
            m.Me = franco; m.Preset(12, true);
            Ok(m.Members(franco).SequenceEqual(["gb", "gb"]) && m.Army[franco].Count == 1
                && m.At(franco, 1).Army.Count == 0 && m.Army[me].Count == 0 && m.At(me, 1).Army.Count == 1,
                "换边重选时英军两支舰队各自保留");
            m.Drop(franco, 1); m = Reload(m);
            Ok(m.Total == 3 && m.CanDuo && m.Army[me].Count == 0, "旧版一对二手选阵容不补齐");
            m.Preset(14, true);
            Ok(m.Count(franco) == 2 && m.At(franco, 1).Army.Count > 0 && m.Army[franco].Count == 1,
                "手选一对二重选预设只补缺少的英国舰队");
            m.At(franco, 1).Army.Clear();
            Ok(m.Army[franco].Count == 1, "同国舰队独立编辑");
        }
        var simple = new SeaMeet { Map = map.Key }; simple.Fix(36);
        Ok(simple.Total == 4 && simple.Members(0).SequenceEqual(["gb", "gb"]), "首次进入特拉法加角可指挥英国对阵法西");
        simple.Scene = "old"; simple.Fix(8);
        Ok(simple.Scene == "" && simple.Opt(8).Scenario == null, "不再让旧剧本字段接管编队");
    }
    static void Saves()
    {
        if (Db.Real) AlliedFleets();
        // 遭遇战：null 是未配兵，空字典是玩家清空。存读和海图预览都要分清两者。
        var clear = new SeaMeet { Map = "nap_0" }; clear.Fix(5);
        int foe = SeaShop.Ships(clear.Army[1]);
        clear.Army[0] = [];
        clear = JsonSerializer.Deserialize<SeaMeet>(JsonSerializer.Serialize(clear, Js), Js);
        clear.Fix(5);
        Ok(clear.Army[0].Count == 0 && foe > 0 && SeaShop.Ships(clear.Army[1]) == foe, "空舰队存读后不自动恢复，也不改动对方");
        Eq(clear.Why(false), "我军还没有船", "空舰队不能开战");
        var preview = SeaMini.Build(clear.Opt(1), 64, 64);
        Ok(preview.Set.Fleets[0].Ships.Count == 0 && preview.Set.Fleets[1].Ships.Count == foe, "海图不会替空舰队随机买船");
        clear.Army[1] = [];
        Eq(SeaMini.Build(clear.Opt(1), 64, 64).Dots.Count, 0, "双方清空后海图没有船");
        clear.Army[0] = clear.Fill(0, "bal", 7);
        Eq(clear.Why(false), "敌军还没有船", "只恢复一边仍不能开战");
        clear.Army[1] = clear.Fill(1, "lite", 8);
        Eq(clear.Why(false), "", "两边重新选好船后可以开战");
        string[] bad = ["{}", """{"Era":"xx","Nat":["zz","qq"],"Funds":-5}""", """{"Era":"nap","Nat":["gb"],"Army":[{"zzz":1000}]}""", """{"Era":"nap","Nat":["gb","fr"],"Army":[{"b74":1000,"s_74":1000},null],"Hour":99,"Dist":-3}""", """{"Era":"w2","Map":"trafalgar","Me":7,"Form":[99,-4]}""", """{"Era":null,"Map":null,"Nat":null,"Army":null,"Form":null}""", """{"Era":"c8","Nat":["gb","gb"],"Minutes":1,"Wind":1e9,"Skill":0}""", """{"Era":"ww","Scene":"nothing","Sky":"Frogs"}""", """{"Era":"bz","Army":[{"s_tri":-7},{"s_tri":0}],"Funds":2147483647}""", """{"Era":"dis","Nat":["tk","tk"],"Skill":1.35,"Hour":22.5}"""];
        foreach (var s in bad) { var m = JsonSerializer.Deserialize<SeaMeet>(s, Js); m.Fix(5); Go("遭遇战 " + s, m.Opt(3), m.Why()); m.Fix(5); Eq(m.Nat.Length, 2, "两边"); m.Me = 1; Go("换边 " + s, m.Opt(3), m.Why()); }
        string[] badM = ["{}", """{"Sides":null,"Map":"x"}""", """{"Sides":[null,null,null]}""", """{"Sides":[{"Nat":"gb","Era":"nap"}]}""", """{"Sides":[{"Nat":"gb","Era":"nap","Team":2},{"Nat":"fr","Era":"nap","Team":2}]}""", """{"Sides":[{"Nat":"gb","Era":"nap","Human":true,"Color":3,"Funds":7},{"Nat":"fr","Era":"nap","Human":true,"Color":3,"Skill":9}]}""", """{"Sides":[{"Nat":"zz","Era":"nap"},{"Nat":"gb","Era":"qq"},{"Nat":"wd","Era":"ww","Army":{"s_bb":500}}]}""", $$"""{"Sides":[{{string.Join(",", Enumerable.Repeat("""{"Nat":"gb","Era":"nap"}""", 30))}}]}""", """{"Dist":-1,"Minutes":-9,"Hour":-7,"Sky":null}""", """{"Sides":[{"Nat":"us","Era":"c8","Form":77,"Pre":"zzz"},{"Nat":"us","Era":"w2","Team":-9}]}"""];
        foreach (var s in badM) { var m = JsonSerializer.Deserialize<SeaMelee>(s, Js); m.Fix(5); Ok(m.Sides.Count is >= 2 and <= SeaC.MaxFac, "几方 " + s); Ok(m.Sides.Count(q => q.Human) <= 1, "两个人 " + s); Eq(m.Sides.Select(q => q.Color).Distinct().Count(), m.Sides.Count, "颜色重了"); Go("大乱斗 " + s, m.Opt(3), m.Ships > SeaC.MaxShips ? "" : m.Why()); var back = JsonSerializer.Deserialize<SeaMelee>(JsonSerializer.Serialize(m, Js), Js); string x = JsonSerializer.Serialize(m, Js); back.Fix(5); Eq(JsonSerializer.Serialize(back, Js), x, "存了再读变样 "); }
        var z = new SeaMelee(); z.Fix(1); Eq(z.Sides.Count, 2, "默认一对一"); Ok(z.Sides[0].Human && !z.Sides[1].Human, "默认我对电脑"); var seats = new List<SeaMelee.Seat> { new(0, false, .55f, 4), new(1, true, 1, 2), new(0, false, 1.35f, 7), new(1, false, 1, 1), new(-1, false, 1, 0) }; z.Take(seats, 9); Ok(z.Seats().SequenceEqual(seats), "从陆战换过来：几方、分队、谁是人、难度"); z.Fix(9); Ok(z.Seats().SequenceEqual(seats), "换过来再修还是一样"); Eq(z.Me, 1, "我是第几方"); while (z.Sides.Count < 8) z.Grow(4); Go("八方", z.Opt(1), z.Ships > SeaC.MaxShips ? "" : z.Why());
        if (Db.Real) TrafalgarFleets();
    }
    static void Go(string at, SeaSkirmish.Options o, string why)
    {
        if (at.Length > 90) at = at[..90]; Ok(why == "" || why.StartsWith("这片海打不了"), $"{at} 修完还是开不了：{why}"); if (why != "") return; try { var q = SeaSkirmish.Build(o); Ok(q.Fleets.All(f => f.Ships.Count > 0), at + " 有一方没船"); var b = new SeaBattle(q, true); for (int i = 0; i < 20; i++) b.Step(); foreach (var s in b.Ships) Ok(float.IsFinite(s.X + s.Z + s.Dir), at + " 位置坏了"); } catch (Exception e) { Ok(false, $"{at} 开不了：{e.GetType().Name} {e.Message}"); }
    }
    static void Formula()
    {
        Eq(SeaTxt.Wind(285, 12), "西北偏西风 4 级", "风"); Eq(SeaTxt.Rose16(0), "北", "北"); Eq(SeaTxt.Rose16(359), "北", "359 度"); Eq(SeaTxt.Rose8(-45), "西北", "−45 度"); Eq(SeaTxt.Force(0), 0, "风级"); Eq(SeaTxt.Force(28), 7, "风级"); Eq(SeaTxt.Clock(23.99f, 120), "0:01", "钟过半夜"); Eq(SeaTxt.Mins(7200), "2 小时", "时限"); Eq(SeaTxt.Mins(4800), "1 小时 20 分", "时限"); Eq(SeaTxt.Mins(-5), "0 分钟", "时限");
        Eq(SeaTxt.Far(87), "87 米", "距离"); Eq(SeaTxt.Far(1284), "1280 米", "距离"); Eq(SeaTxt.Far(3200), "3.2 公里", "距离"); Eq(SeaTxt.Far(23400), "23 公里", "距离"); Eq(SeaTxt.Kn(SeaC.Knot * 12.5f), "12.5", "航速"); Eq(SeaTxt.Tons(72800), "7.3 万吨", "吨位"); Eq(SeaTxt.Tons(3504), "3,500 吨", "吨位"); Eq(SeaTxt.Short("五列桨第十二舰"), "五列桨 12", "短名"); Eq(SeaTxt.Short("第三舰"), "第三舰", "短名"); Eq(SeaTxt.Short("胜利"), "胜利", "短名"); Eq(SeaTxt.Nm("胜利|Victory"), "胜利", "只要中文名"); Eq(SeaTxt.Nm("半人马级航空母舰（竞技神号，1982 年）2"), "半人马级航空母舰 2", "船型名加号数"); Eq(SeaTxt.Nm("六列桨旗舰4"), "六列桨旗舰 4", "号数前空一格"); Eq(SeaTxt.Job(2, "「海鹞」FRS.1（带海鹰导弹）"), "导弹机", "什么机"); Eq(SeaTxt.Job(2, "TBF"), "鱼雷机", "什么机"); Eq(SeaTxt.Job(0, null), "战斗机", "什么机"); Eq(SeaTxt.Nm("U-47"), "U-47", "洋文编号不动"); Eq(SeaTxt.Short("尼罗河口战船一号"), "尼罗河口战船 1", "短名"); Eq(SeaTxt.Cn("二十四"), 24, "数"); Eq(SeaTxt.Cn("十"), 10, "数");
        // 风：从 285 度来，吹去 105 度
        for (int d = 0; d < 360; d += 15) { float to = SeaM.Compass(d + 180); var w = new System.Numerics.Vector3(MathF.Sin(to) * 6, 0, MathF.Cos(to) * 6); float got = SeaTxt.From(w), e = MathF.Abs((got - d + 540) % 360 - 180); Ok(e < .1f, $"风向 {d} 说成 {got}"); }
        Eq(SeaMini.Mark(10), 3.4f, "图上船长"); Eq(SeaMini.Mark(30), 5f, "图上船长"); Eq(SeaMini.Mark(60), 7f, "图上船长"); Eq(SeaMini.Mark(200), 9f, "图上船长"); Eq(SeaMini.Grid(20000), 5000f, "格子"); Eq(SeaMini.Grid(4000), 1000f, "格子"); Near(SeaOpt.SkillOf(.55f), .86f, 0, "难度"); Near(SeaOpt.SkillOf(1.35f), 1.12f, 0, "难度"); Eq(SeaOpt.DefFunds(2), 6000, "两方资金"); Eq(SeaOpt.DefFunds(4), 4000, "四方资金"); Eq(SeaOpt.DefFunds(8), 3000, "八方资金");
    }
    // 三十来种状态叠在一起，只说最要紧的那一个：从坏到好一件件去掉，看说的是不是下一件
    static void Status()
    {
        var bb = Db.Ships.First(t => t.Prop >= Prop.Steam && !t.Sub && t.Air.Length == 0); var cv = Db.Ships.First(t => t.Air.Length > 0); int tick = 90000, n = 0;
        ShipSnap A() => new() { S = SState.Ok, Own = 0, Sink = .7f, Flood = .5f, Fire = .4f, DeckHurt = .97f, Plan = new Plan { Act = Act.Dodge }, FoeDeck = 9, Smoking = true, Heart = .1f, Engine = .01f, List = .3f, Aground = true, FiredAt = tick - 5 }; void C(ShipType t, ShipSnap a, string s) { n++; Eq(SeaTxt.Status(t, a, 0, tick).s, s, "状态"); }
        foreach (var (s, w, r) in new[] { (SState.Sunk, Fate.Magazine, "炸沉"), (SState.Sinking, Fate.Magazine, "炸沉"), (SState.Sunk, Fate.Capsize, "翻沉"), (SState.Sunk, Fate.Break, "断成两截"), (SState.Sunk, Fate.Fire, "烧毁"), (SState.Sunk, Fate.Flood, "沉没"), (SState.Scuttled, Fate.Scuttle, "自沉"), (SState.Sinking, Fate.Flood, "正在沉"), (SState.Fled, Fate.None, "已脱离"), (SState.Struck, Fate.None, "降旗") }) { var a = A(); a.S = s; a.Why = w; C(bb, a, r); } { var a = A(); a.Own = 1; C(bb, a, "被夺"); }
        { var a = A(); C(bb, a, "在下沉"); a.Sink = 0; C(bb, a, "在下沉"); a.Flood = .13f; C(bb, a, "着火"); C(cv, a, "着火"); a.Fire = .1f; C(bb, a, "躲避"); C(cv, a, "甲板毁了"); a.DeckHurt = .5f; C(cv, a, "抢修甲板"); a.DeckHurt = 0; a.DeckMode = 1; C(cv, a, "躲避"); a.Plan.Act = Act.Fight; C(cv, a, "放飞"); a.DeckMode = 2; C(cv, a, "收飞机"); C(bb, a, "白刃战"); a.FoeDeck = 0; C(bb, a, "放烟幕"); a.Smoking = false; C(bb, a, "快撑不住"); a.Heart = .8f; C(bb, a, "开不动了"); a.Engine = 1; C(bb, a, "倾斜"); a.List = -.2f; C(bb, a, "倾斜"); a.List = 0; C(bb, a, "进水"); a.Flood = 0; C(bb, a, "搁浅"); a.Aground = false; C(bb, a, "交战"); a.FiredAt = 0; C(bb, a, "接敌"); }
        foreach (Act k in Enum.GetValues<Act>()) { var a = new ShipSnap { Heart = 1, Engine = 1, FiredAt = -99999 }; a.Plan.Act = k; Say(SeaTxt.Status(bb, a, 0, tick).s, "状态 " + k); foreach (string to in new[] { "", "胜利号" }) foreach (bool me in new[] { true, false }) { a.Plan.ByPlayer = me; Say(SeaTxt.Doing(bb, a, to), "在做 " + k); } }
        { var a = new ShipSnap { Heart = 1, Engine = 1, Depth = 40, FiredAt = -99999 }; C(bb, a, "潜航"); } Console.WriteLine($"    {n} 种组合"); var f = SeaField.Make("fr:nap,gb:nap"); var snap = A(); snap.Hot = .9f; snap.Jam = snap.Broken = true; var L = SeaTxt.Warn(f.Ships[0], snap, [new MastS { Down = 1 }], true); Ok(L.Count >= 7, "警告少了"); foreach (var (s, _) in L) Say(s, "警告"); foreach (float h in new[] { .9f, .6f, .3f, .1f }) Say(SeaTxt.Heart(h).s, "士气");
        foreach (var (deg, w) in new[] { (0f, "正前方"), (40f, "右前方"), (90f, "右侧"), (-90f, "左侧"), (120f, "右后方"), (-150f, "左后方"), (180f, "正后方"), (-360f, "正前方"), (405f, "右前方") }) Eq(SeaTxt.Side(deg * MathF.PI / 180), w, "哪一边"); Eq(SeaTxt.Found(By.Eye, "MTB 34"), "瞭望看见 MTB 34", "洋文前空一格"); Eq(SeaTxt.Found(By.Radar, "一个目标"), "雷达发现一个目标", "发现"); { var d = new ShipSnap(); d.Plan.Act = Act.Fight; Eq(SeaTxt.Doing(bb, d, "U-47"), "在打 U-47 ", "在打谁"); Eq(SeaTxt.Doing(bb, d, "胡德"), "在打胡德", "在打谁"); }
        { var g = SeaField.Make("xb:w2,xd:w2"); var sub = SeaField.Make($"xb:w2,xd:w2={Db.Ships.First(t => t.Sub && !t.Nuke && t.Eras.Contains("w2") && t.Nats.Contains("xd")).Key}").Ships.First(s => s.T.Sub); var a = new ShipSnap { S = SState.Ok, Depth = 40 }; a.P.Dir = MathF.PI / 2; var u = new UnderSnap { WarnId = 3, WarnDir = MathF.PI, WarnT = 37.6f, Air = .15f }; var B = SeaTxt.Below(g.Ships[0], a, u); Eq(B.Count, 1, "水面船只说鱼雷"); Eq(B[0].s, "左侧有鱼雷，约 38 秒后到", "鱼雷从哪边来"); B = SeaTxt.Below(sub, a, u); Eq(B.Count, 2, "潜艇还说空气"); Eq(B[1].s, "空气剩 15%", "空气"); u.WarnId = -1; u.Snort = true; B = SeaTxt.Below(sub, a, u); Eq(B.Count == 1 && B[0].s.Contains("通气管"), true, "通气管"); a.S = SState.Sinking; Eq(SeaTxt.Below(sub, a, u).Count, 0, "正在沉的不说"); }
    }
    static void Rate()
    {
        void C(float a, float b, bool l, bool w, string s) => Eq(SeaReport.Rate(a, b, l, w), s, $"评语 {a} {b}"); C(.94f, .34f, true, false, "惨败"); C(.92f, .34f, true, false, "战败"); C(.94f, .36f, true, false, "战败"); C(.24f, 1, false, true, "大获全胜"); C(.26f, 1, false, true, "胜利"); C(.1f, .46f, false, false, "胜利"); C(.1f, .44f, false, false, "小胜"); C(.1f, .23f, false, false, "小胜"); C(.1f, .21f, false, false, "未分胜负"); C(.21f, .1f, false, false, "未分胜负"); C(.23f, .1f, false, false, "失利"); C(.44f, .1f, false, false, "失利"); C(.46f, .1f, false, false, "战败");
        foreach (var (n, s) in new[] { (18f, "大获全胜"), (17.9f, "胜利"), (10, "胜利"), (9.9f, "小胜"), (4, "小胜"), (3.9f, "未分胜负"), (-1.9f, "未分胜负"), (-2, "失利") }) Eq(SeaReport.Trafalgar(true, n).head, s, $"英国 {n}"); foreach (var (n, s) in new[] { (0f, "大获全胜"), (.1f, "胜利"), (5, "胜利"), (5.1f, "虽败犹荣"), (11, "虽败犹荣"), (11.1f, "失利"), (17, "失利"), (17.1f, "惨败") }) Eq(SeaReport.Trafalgar(false, n).head, s, $"法西 {n}");
    }
    // 每种船单选时有哪些按钮；几种混着选时谁会的都在；每个按钮按得动、按完说得清
    static void Btns()
    {
        SeaBtn[] Of(List<SeaShip> L) => [.. SeaBtns.All.Select(d => d.B).Where(b => SeaBtns.Shown(b, L, false))]; var by = new Dictionary<string, List<string>>(); foreach (var t in Db.Ships)
        {
            if (t.Scenario || t.Fixed || t.Eras.Length == 0 || Db.Navies.FirstOrDefault(n => t.Eras.Contains(n.Era) && Db.ShipsOf(n.Nat, n.Era).Contains(t)) is not { } nv) continue; var b = SeaField.Make($"{nv.Nat}:{nv.Era}={t.Key}*1,{nv.Nat}:{nv.Era}"); var L = new List<SeaShip> { b.Ships[0] }; var B = Of(L); bool old = SeaShop.Old(t); string at = t.Key; foreach (var k in new[] { SeaBtn.Free, SeaBtn.Line, SeaBtn.Stop, SeaBtn.Sail, SeaBtn.Flee }) Ok(B.Contains(k), $"{at} 少了 {k}");
            Eq(B.Contains(SeaBtn.Dive), t.Sub, at + " 下潜"); Eq(B.Contains(SeaBtn.Fly), t.Air.Length > 0, at + " 舰载机"); Eq(B.Contains(SeaBtn.Recall), t.Air.Length > 0, at + " 召回"); Eq(B.Contains(SeaBtn.Msl), t.Ssm.Length > 0, at + " 导弹"); Eq(B.Contains(SeaBtn.Shot), SeaBtns.Shells(t).Count > 1, at + " 炮弹"); if (t.Bats.Length > 0) Ok(B.Contains(SeaBtn.Shot), at + " 舷炮船没有炮弹按钮"); Eq(B.Contains(SeaBtn.Torp), t.Torp != null && t.Torps > 0, at + " 鱼雷"); if (t.RamK > 0 || t.FireShip) Ok(B.Contains(SeaBtn.Ram), at + " 撞"); if (SeaShop.Cold(t)) Ok(!B.Contains(SeaBtn.Board) && !B.Contains(SeaBtn.Ram), at + " 导弹舰不该跳帮撞击"); if (t.Mine == null) Ok(!B.Contains(SeaBtn.Mine), at + " 布雷");
            var S = new SeaSnap(); S.Take(b); foreach (var k in B) { Say(SeaBtns.Name(k, L, S), $"{at} {k} 名"); string now = SeaBtns.Now(k, L, S); if (SeaBtns.All[(int)k].Cycle) Say(now, $"{at} {k} 档"); else Eq(now, "", $"{at} {k} 不是换档的"); var o = SeaBtns.Next(k, L, S); if (SeaBtns.All[(int)k].Cycle) Ok(o.C != SeaCmd.Free, $"{at} {k} 按了没用"); _ = SeaBtns.Pressed(k, L, S); }
            string key = string.Join(" ", B); if (!by.TryGetValue(key, out var l)) by[key] = l = []; l.Add(t.Key);
        }
        Console.WriteLine($"    {by.Count} 种组合"); var pick = new[] { Db.Ships.First(t => t.RamK > 0 || SeaShop.Old(t)), Db.Ships.First(t => t.Dd), Db.Ships.First(t => t.Air.Length > 0) }; var mix = new List<SeaShip>(); foreach (var t in pick) { var nv = Db.Navies.First(n => t.Eras.Contains(n.Era) && Db.ShipsOf(n.Nat, n.Era).Contains(t)); mix.Add(SeaField.Make($"{nv.Nat}:{nv.Era}={t.Key}*1,{nv.Nat}:{nv.Era}").Ships[0]); } var M = Of(mix); foreach (var k in new[] { SeaBtn.Board, SeaBtn.Ram, SeaBtn.Smoke, SeaBtn.Fly }) Ok(M.Contains(k), "混着选少了 " + k); Eq(Of([]).Length, 0, "没选船");
        // 换档转得回来
        { var b = SeaField.Make("fr:nap,gb:nap"); var L = b.Ships.Where(s => s.Fac == 0).ToList(); var S = new SeaSnap(); foreach (var k in new[] { SeaBtn.Sail, SeaBtn.Fire, SeaBtn.Shot, SeaBtn.Aim }) { if (!SeaBtns.Shown(k, L, false)) continue; S.Take(b); string first = SeaBtns.Now(k, L, S); var seen = new HashSet<string> { first }; for (int i = 0; i < 9; i++) { var o = SeaBtns.Next(k, L, S); foreach (var s in L) { var c = o; c.Ship = s.Id; c.Fac = 0; b.Order(c); } b.Step(); S.Take(b); string now = SeaBtns.Now(k, L, S); if (now == first) break; Ok(seen.Add(now), $"{k} 转到 {now} 两次"); } Eq(SeaBtns.Now(k, L, S), first, k + " 转不回来"); Ok(seen.Count >= 3, k + " 只有两档"); } }
    }
    static void GroupsT()
    {
        var g = new SeaGroups(Enumerable.Range(0, 12).Select(i => (i, i / 4)), ["前队", null, "后队"]); Eq(g.L.Count, 3, "开局几队"); Eq(g.L[1].Name, "第二队", "没名字的"); var q = g.Create([1, 5, 9]); Eq(g.L.Count, 4, "新编"); Eq(q.Name, "编队一", "新编的名字"); Ok(g.L.SelectMany(x => x.Ids).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, 12)), "船不多不少"); Eq(g.L.Select(x => x.No).Distinct().Count(), 4, "队号重了"); g.Put(1, [5, 8]); Ok(g.L[0].Ids.SequenceEqual([0, 2, 3, 5, 8]), "编进第一队"); g.Drop([3], g.L[1], 0); Eq(g.L[1].Ids[0], 3, "拖到最前"); g.Drop([3], g.L[1], 99); Eq(g.L[1].Ids[^1], 3, "拖到最后"); g.Break(g.L[0]); Ok(g.L.SelectMany(x => x.Ids).OrderBy(i => i).SequenceEqual(Enumerable.Range(0, 12)), "解散以后不多不少"); Ok(g.Changed0, "动过了"); g.Reset(); Eq(g.L.Count, 3, "恢复"); Ok(!g.Changed0, "恢复了就不算动过"); g.Name(g.L[0], "  "); Eq(g.L[0].Name, "前队", "空名字不收"); g.Name(g.L[0], "一二三四五六七八九十十一"); Eq(g.L[0].Name.Length, 10, "名字太长");
        var big = new SeaGroups(Enumerable.Range(0, 56).Select(i => (i, 0)), null); for (int i = 0; i < 40; i++) big.Create([i]); Ok(big.L.Count <= SeaC.Groups, $"编了 {big.L.Count} 队"); Eq(big.L.Sum(x => x.Ids.Count), 56, "二十四队满了也不丢船"); Eq(big.L.Select(x => x.No).Distinct().Count(), big.L.Count, "队号重了");
    }
    // 画出来的射界和真能不能打对得上
    static void Arcs()
    {
        int n = 0, bad = 0; foreach (var side in Sample()) { var b = SeaField.Make(side); for (int i = 0; i < 30; i++) b.Step(); var ids = b.Ships.Where(s => s.Fac == 0).GroupBy(s => s.T).Select(g => g.First().Id).ToList(); foreach (var a in SeaFan.Of(b, 0, ids)) { var s = b.Ships[a.Ship]; if (!s.Gun.Armed) { Ok(a.Far.All(f => f == a.Far[0]), $"{s.T.Key} 没有炮，弓箭四面都一样远"); continue; } for (int i = 0; i < SeaFan.N; i++) { n++; bool can = false; float dir = SeaFan.Dir(i); for (int j = 0; j < s.MN; j++) { ref readonly var m = ref s.H.Mounts[j]; if (m.Gun >= 0 && s.Mounts[j].S == MState.Ok && s.Mounts[j].Left > 0 && m.Can(dir) && s.Gun.Bats.Any(q => q.Far > 0 && Array.IndexOf(s.Gun.List, (short)j, q.At, q.N) >= 0)) can = true; } if (can != a.Far[i] > 0 && !s.Under) { if (bad++ < 3) Console.WriteLine($"    {side} {s.T.Key} {dir * 57.3f:0} 度：炮位说{(can ? "能" : "不能")}，射程 {a.Far[i]:0}"); } Ok(float.IsFinite(a.Far[i] + a.Load[i]) && a.Good[i] <= a.Far[i] + .01f && a.Load[i] is >= 0 and <= 1, $"{s.T.Key} 射界 {i}"); } } } Eq(bad, 0, "射界和炮位对不上的方向"); Console.WriteLine($"    {n} 个方向");
    }
    static IEnumerable<string> Sample() { foreach (var e in GameDb.Get.SeaEras) { var L = SeaShop.Nations(e.Key).Where(k => SeaShop.Has(k, e.Key)).ToArray(); if (L.Length == 0) continue; yield return $"{L[0]}:{e.Key},{L[^1]}:{e.Key}"; } }
    static void Tips()
    {
        int n = 0; foreach (var side in Sample().Concat(["gb:nap,wd:ww", "za:c8,my:bz", "xb:w2,va:c6,fr:nap"])) { var b = SeaField.Make(side, sep: 900); foreach (int t in new[] { 0, 60, 240 }) { while (b.T < t && !b.Over) { b.Step(); b.Events.Clear(); } var mine = b.Ships.Where(s => s.Fac == 0 && s.Fights).Select(s => s.Id).Take(6).ToList(); foreach (var s in b.Ships) foreach (int me in new[] { 0, -1 }) { var o = SeaTip.Of(b, me, s.Id, me < 0 ? [] : mine, me < 0); n++; Say(o.Name, side + " 名"); if (o.Sub != "") Say(o.Sub, side + " 二行"); foreach (var (l, _) in o.L) Say(l, $"{side} {s.T.Key}"); if (me == 0) Ok(o.Mine == (s.Own == 0), "是不是我的"); } } } Console.WriteLine($"    {n} 张提示");
    }
    static void How()
    {
        int n = 0; foreach (var side in Sample().Concat(["gb:nap,wd:ww", "za:c8,my:bz,gb:nap"])) { var b = SeaField.Make(side); var H = SeaHow.Help(b.Ships, b.Fac.Select(f => f.Era).Distinct().Count() > 1); Ok(H.Count >= 1, side + " 没有说明"); foreach (var (sec, p) in H) { Say(sec, side); Ok(p.Count > 0, $"{side} {sec} 是空的"); foreach (var (t, s) in p) { Say(t, side); Say(s, side + t); } } var C = SeaHow.Coach([.. b.Ships.Where(s => s.Fac == 0)], [.. b.Ships.Where(s => s.Fac != 0)], false); Ok(C.Count >= 4, $"{side} 引导只有 {C.Count} 步"); foreach (var (s, _, _) in C) Say(s, side + " 引导"); n += H.Sum(h => h.p.Count); } Eq(SeaHow.Coach([], [], true).Count, 6, "特拉法加引导"); foreach (var (k, v) in SeaHow.Keys.Concat(SeaHow.Orders).Concat(SeaHow.Wings)) { Say(k, "键"); Say(v, "键"); } Console.WriteLine($"    {n} 段说明");
    }
    static void Chart()
    {
        foreach (var m in Db.Maps.Take(12)) { var o = new SeaSkirmish.Options { Map = m, Seed = 1 }; string e = m.Eras.FirstOrDefault(k => SeaShop.Nations(k).Any(n => SeaShop.Has(n, k))) ?? "nap"; var L = SeaShop.Nations(e).Where(n => SeaShop.Has(n, e)).ToArray(); o.Sides.AddRange(SeaSkirmish.Parse($"{L[0]}:{e},{L[^1]}:{e}")); if (SeaSkirmish.Unfit(m, o) is { Length: > 0 }) continue; var p = SeaMini.Build(o, 160, 100); Eq(p.Px.Length, 160 * 100 * 4, m.Key + " 图大小"); Ok(p.Sep > 50 && p.Span > p.Sep, $"{m.Key} 开场 {p.Sep}，图宽 {p.Span}"); foreach (var d in p.Dots) Ok(MathF.Abs(d.x - p.Cx) < p.Span * .8f && MathF.Abs(d.z - p.Cz) < p.Span * .5f, m.Key + " 有船画到图外"); }
    }
    // 2 到 8 方在各张图上摆船：不重叠、水够深、不出战场；摆不开的图选图时就是灰的
    // 别的组的钩子接上了没有：没实现的 partial 方法编译时整个去掉，查得出来
    static bool Has(Type t, string hook) => t.GetMethod(hook, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) != null;
    static void Fields()
    {
        bool real = Has(typeof(SeaSkirmish), "DeployX"); int dry = 0; var maps = Db.Maps; int n = 0, gray = 0; for (int k = 2; k <= SeaC.MaxFac; k++) foreach (var m in maps.Where((_, i) => maps.Length < 12 || i % 7 == k % 7)) for (uint seed = 1; seed <= 3; seed++) { var q = new SeaMelee { Map = m.Key }; q.Fix(seed * 7 + (uint)k); while (q.Sides.Count < k) q.Grow(seed * 131 + (uint)q.Sides.Count); foreach (var s in q.Sides) { s.Funds = SeaOpt.DefFunds(k); s.Army = []; } q.Fix(seed); string at = $"{m.Name} {k} 方 种子 {seed}（{string.Join(" ", q.Sides.Select(s => s.Nat + ":" + s.Era))}）"; if (q.Ships > SeaC.MaxShips) { Say(q.Why(), at); continue; } if (q.Why() != "") { Say(q.Why(), at); gray++; continue; } n++; var b = new SeaBattle(SeaSkirmish.Build(q.Opt(seed)), true); foreach (var s in b.Ships) { Ok(MathF.Sqrt(s.X * s.X + s.Z * s.Z) < b.R, $"{at} {s.Name} 出了战场"); bool wet = b.Map.Depth(s.X, s.Z) > s.T.Dr; if (!wet) dry++; if (real) Ok(wet, $"{at} {SeaTxt.Nm(s)} 水只有 {b.Map.Depth(s.X, s.Z):0.0} 米"); } for (int i = 0; i < b.Ships.Length; i++) for (int j = i + 1; j < b.Ships.Length; j++) { var x = b.Ships[i]; var y = b.Ships[j]; float d = x.To(y); if (d < (x.T.B + y.T.B) * .5f + 1) Ok(false, $"{at} {x.Name} 和 {y.Name} 叠在一起，隔 {d:0} 米"); } _n++; } Console.WriteLine($"    摆了 {n} 场，打不了的 {gray}" + (real ? "" : $"；按水深摆船的规则（指挥组 DeployX）还没接上，摆在陆地或浅水里的 {dry} 艘，这一条没查"));
    }
    // 不同年代随便配对，各打五分钟：没有异常，字都写得全
    static void Pairs()
    {
        var A = All().ToArray(); var R = new SeaDice(77); int n = 0; for (int i = 0; i < 200; i++) { var x = A[(int)(R.F() * A.Length)]; var y = A[(int)(R.F() * A.Length)]; string at = $"{x.nat}:{x.era}:3000,{y.nat}:{y.era}:3000"; try { var b = SeaField.Make(at, seed: (uint)i + 1); while (b.T < 300 && !b.Over) { b.Step(); b.Events.Clear(); } var S = new SeaSnap(); S.Take(b); foreach (var s in b.Ships) { Ok(float.IsFinite(s.X + s.Z + s.Dir + s.Way.V + s.Str), $"{at} {s.Name} 坏数"); Say(SeaTxt.Status(s.T, S.S[s.Id], (byte)s.Fac, S.Tick).s, at); } foreach (int me in new[] { 0, 1 }) { var o = SeaTip.Of(b, me, b.Ships.First(s => s.Fac != me).Id, [b.Ships.First(s => s.Fac == me).Id], false); Say(o.Name, at); foreach (var (l, _) in o.L) Say(l, at); } n++; } catch (Exception e) { Ok(false, $"{at}：{e.GetType().Name} {e.Message}"); } } Console.WriteLine($"    {n} 对");
    }
    // 选了好几条船下一道命令，每条领到什么（ui.md 13 节第 5、6 条）。拆法是指挥那一组的 SplitX，没接上时只说一声不查；带 split! 硬查，看这一组自检本身有没有毛病
    static bool _hard; static void Splits()
    {
        if (!_hard && !Has(typeof(SeaOrders), "SplitX")) { Console.WriteLine("    拆命令的规则（指挥组 SplitX）还没接上，横排、领头、分头打这几条没查"); return; }
        string K(string nat, string era, Func<ShipType, bool> f) => Db.Ships.First(t => t.Nats.Contains(nat) && t.Eras.Contains(era) && t.Pack <= 1 && f(t)).Key;
        (SeaBattle b, SeaSnap s) F(string side, float sep = 700) { var b = SeaField.Make(side, sep: sep); for (int i = 0; i < 20; i++) { b.Step(); b.Events.Clear(); } var s = new SeaSnap(); s.Take(b); return (b, s); }
        List<SeaOrder> Do(SeaBattle b, SeaSnap s, int[] sel, SeaOrder o) { var to = new List<SeaOrder>(); SeaOrders.Split(s, b.Ships, b.Map, 0, sel, o, to); foreach (var q in to) Ok(sel.Contains(q.Ship) && float.IsFinite(q.X + q.Z + q.Dir), "拆出来的命令给了没选中的船，或者有坏数"); return to; }
        {   // 十四条桨船往前开 600 米：头一排 12 条，第二排 2 条，左右和前后都按船的大小留空
            string k = K("gk", "gp", t => t.Prop == Prop.Oar && t.L > 30); var (b, s) = F($"gk:gp={k}*14,pe:gp"); var T = Db.Ship[k]; var f = b.Fac[0]; float cx = f.Ships.Average(i => b.Ships[i].X), cz = f.Ships.Average(i => b.Ships[i].Z), d = f.HomeDir; var to = Do(b, s, f.Ships, new SeaOrder { C = SeaCmd.Go, X = cx + MathF.Sin(d) * 600, Z = cz + MathF.Cos(d) * 600, Dir = d, HasDir = true }); Eq(to.Count(q => q.C == SeaCmd.Go), 14, "桨船每条都有去处");
            var P = to.Where(q => q.C == SeaCmd.Go).Select(q => (f: q.X * MathF.Sin(d) + q.Z * MathF.Cos(d), r: q.X * MathF.Cos(d) - q.Z * MathF.Sin(d))).OrderByDescending(p => p.f).ToList(); if (P.Count == 14) { var a = P.Take(12).OrderBy(p => p.r).ToList(); Ok(P[0].f - P[11].f < T.L, "头一排 12 条"); Near(P[0].f - P[13].f, MathF.Max(46, 2 * T.L), T.L * .5f, "排距"); for (int i = 1; i < 12; i++) Near(a[i].r - a[i - 1].r, 2.4f * T.B + 18, T.B, "左右间距"); }
        }
        {   // 风帆船：卡片上第一条领头，后面的一条跟一条
            var (b, s) = F("gb:nap,fr:nap"); var sel = b.Fac[0].Ships; var to = Do(b, s, sel, new SeaOrder { C = SeaCmd.Go, X = 0, Z = 0 }); Ok(to.Any(q => q.Ship == sel[0] && q.C == SeaCmd.Go), "第一张卡领头"); Eq(to.Count(q => q.Ship != sel[0] && q.C == SeaCmd.Follow), sel.Length - 1, "别的都跟着"); for (int i = 1; i < sel.Length; i++) { int me = sel[i], before = sel[i - 1]; Ok(to.Any(q => q.Ship == me && q.C == SeaCmd.Follow && q.Tgt == before), $"第 {i + 1} 条跟着第 {i} 条"); }
        }
        {   // 九条大船打一条，旁边还有三条：3、2、2、2。夺船只有前两条去
            string k = K("gb", "nap", t => t.L > 50); var (b, s) = F($"gb:nap={k}*9,fr:nap={K("fr", "nap", t => t.L > 50)}*4"); int tgt = b.Fac[1].Ships[0]; var to = Do(b, s, b.Fac[0].Ships, new SeaOrder { C = SeaCmd.Attack, Tgt = tgt }); Eq(string.Join(",", to.Where(q => q.C == SeaCmd.Attack).GroupBy(q => q.Tgt).OrderByDescending(g => g.Key == tgt).ThenByDescending(g => g.Count()).Select(g => g.Count())), "3,2,2,2", "分头打"); to = Do(b, s, b.Fac[0].Ships, new SeaOrder { C = SeaCmd.Board, Tgt = tgt }); Eq(to.Count(q => q.C == SeaCmd.Board), 2, "几条去接舷");
        }
        {   // 十条小船：前六条打点中的那条
            var small = Db.Ships.FirstOrDefault(t => t.L < 20 && t.Pack <= 1 && t.Nats.Length > 0 && t.Eras.Any(e => SeaShop.Has(t.Nats[0], e))); if (small == null) Console.WriteLine("    没有单条卖的小船，小船分头打没查"); else { string e = small.Eras.First(x => SeaShop.Has(small.Nats[0], x)); var (b, s) = F($"{small.Nats[0]}:{e}={small.Key}*10,gb:nap", 300); int tgt = b.Fac[1].Ships[0]; Eq(Do(b, s, b.Fac[0].Ships, new SeaOrder { C = SeaCmd.Attack, Tgt = tgt }).Count(q => q.C == SeaCmd.Attack && q.Tgt == tgt), 6, "小船几条打点中的"); }
        }
    }
    // 同一场仗、同样的命令，界面开 1 倍、开 30 倍、单线程跑，打到同一刻必须一模一样
    static void Pace()
    {
        const int N = 900; foreach (var side in new[] { "fr:nap,gb:nap", "xb:w2,xj:w2", "eg:bz,ro:rr,za:c8" })
        {
            SeaOrder[] O(SeaBattle b) { int me = b.Fac[0].Ships[0], foe = b.Fac[1].Ships[0]; return [new SeaOrder { C = SeaCmd.Attack, Fac = 0, Ship = me, Tgt = foe }, new SeaOrder { C = SeaCmd.Go, Fac = 0, Ship = b.Fac[0].Ships[^1], X = b.Ships[foe].X, Z = b.Ships[foe].Z }]; }
            ulong Host(float speed) { var b = SeaField.Make(side, sep: 900); var h = new SeaHost(b) { Speed = speed, Paused = true }; foreach (var o in O(b)) h.Order(o); void Idle() { System.Threading.SpinWait.SpinUntil(() => h.Idle, 20000); } for (int i = 0; i < 3; i++) { h.Frame(.05f); Idle(); } h.Paused = false; while (b.Tick < N - 40) { h.Frame(.1f); Idle(); if (h.Fault != null) throw h.Fault; } h.Stop(); while (b.Tick < N) { b.Step(); b.Events.Clear(); } return b.Hash(); }
            ulong One() { var b = SeaField.Make(side, sep: 900, serial: true); foreach (var o in O(b)) b.Order(o); b.Obey(); while (b.Tick < N) { b.Step(); b.Events.Clear(); } return b.Hash(); }
            ulong a = Host(1), c = Host(30), d = One(); Eq(c, a, side + " 1 倍和 30 倍"); Eq(d, a, side + " 单线程");
        }
    }
    // 只知道个大概的敌船：提示、按钮不许漏出真名、旗舰、真位置
    static void KnownT()
    {
        var b = SeaField.Make("us:c8,su:c8".Split(',').All(s => SeaShop.Has(s.Split(':')[0], "c8")) ? "us:c8,su:c8" : "za:c8,zr:c8", sep: 6000); for (int i = 0; i < 600; i++) { b.Step(); b.Events.Clear(); } int n = b.Ships.Length, me = 0, team = b.Fac[0].Team, foe = b.Fac[1].Flag >= 0 ? b.Fac[1].Flag : b.Fac[1].Ships[0]; int[] mine = [.. b.Fac[0].Ships]; var s = b.Ships[foe]; string real = SeaTxt.Nm(s);
        for (byte known = 0; known <= 3; known++) foreach (bool eye in new[] { true, false }) foreach (bool sub in new[] { false, true })
                {
                    ref var c = ref b.Of(team, foe); c.Known = known; c.EyeAt = eye ? b.Tick : -99999; c.At = b.Tick - 300; c.By = eye ? By.Eye : By.Radar; c.Sub = sub; c.Depth = sub ? 40 : 0; c.Err = 800; c.V = 5; c.X = b.Ships[mine[0]].X + 30000; c.Z = b.Ships[mine[0]].Z; var o = SeaTip.Of(b, me, foe, mine, false); string all = o.Name + o.Sub + string.Concat(o.L.Select(l => l.s)), at = $"认出 {known} 级 {(eye ? "看得见" : "只有消息")}{(sub ? " 在水下" : "")}"; Say(o.Name, at); foreach (var (l, _) in o.L) Say(l, at);
                    if (known < 3) { Ok(!all.Replace(SeaShop.Name(s.T), "").Contains(real), $"{at} 漏了船名 {real}：{all}"); Ok(!all.Contains("旗舰"), at + " 漏了旗舰"); } else Ok(o.Name.Contains(real), at + " 认出来了不写名字"); Eq(o.Ghost, !eye, at + " 是不是标记"); if (!eye) { Ok(o.L.Any(l => l.s.Contains("大约 3") || l.s.Contains("大约 2")), $"{at} 离多远该按消息里的位置说：{all}"); }
                }
        // 两条风帆船挨着：没认出型号时不许说跳帮有几成胜算、打不打得穿
        { var g = SeaField.Make("gb:nap=b74*1,fr:nap=f74*1", sep: 300); g.Step(); int e = g.Fac[1].Ships[0]; bool Odds(byte known) { ref var c = ref g.Of(g.Fac[0].Team, e); c.Known = known; c.EyeAt = g.Tick; c.At = g.Tick; return SeaTip.Of(g, 0, e, g.Fac[0].Ships, false).L.Any(l => l.s.StartsWith("跳帮：")); } Ok(!Odds(1), "没认出型号还说了跳帮胜算"); Ok(Odds(2) && Odds(3), "认出来了该说跳帮胜算"); }
        // 每一种来源：记号和字对得上，一种一个，合着几种来源时挑最确切的
        { var seen = new Dictionary<string, int>(); for (int by = 0; by < 64; by++) { int k = SeaTxt.Src((By)by); string t = SeaTxt.Seen((By)by); if (seen.TryGetValue(t, out int was)) Eq(k, was, "来源的记号 " + t); else { Ok(!seen.ContainsValue(k), "两种来源用了同一个记号 " + t); seen[t] = k; } } Eq(seen.Count, 7, "几种来源"); }
        // 没有选船、选的船都沉了也不出错
        _ = SeaTip.Of(b, me, foe, [], false); foreach (int i in mine) b.Ships[i].S = SState.Sunk; Ok(SeaTip.Of(b, me, foe, mine, false).L.Count > 0, "选中的都沉了"); Ok(n > 0, "有船");
        // 木桨船对铁甲舰：该说撞不动、射不穿
        var old = Db.Ships.First(t => t.RamK > 0 && SeaShop.Old(t) && SeaBtns.Arrows(t) && SeaShop.Has(t.Nats[0], t.Eras[0])); var iron = Db.Ships.First(t => t.Hull == Hull0.Steel && t.L > 60 && t.L < 120 && t.Eras.Contains("w2") && !t.Sub && SeaShop.Has(t.Nats[0], "w2")); var q = SeaField.Make($"{old.Nats[0]}:{old.Eras[0]}={old.Key}*1,{iron.Nats[0]}:w2={iron.Key}*1", sep: 120); q.Step(); { var me0 = q.Ships[q.Fac[0].Ships[0]]; var foe0 = q.Ships[q.Fac[1].Ships[0]]; foe0.P.X = me0.P.X; foe0.P.Z = me0.P.Z + 120; } var tip = SeaTip.Of(q, 0, q.Fac[1].Ships[0], q.Fac[0].Ships, false); string w = string.Join("；", tip.L.Select(l => l.s)); Ok(w.Contains("撞不动") || w.Contains("自己碎"), $"{old.Name}撞{iron.Name}：{w}"); Ok(w.Contains("射不穿"), $"{old.Name}射{iron.Name}：{w}"); Console.WriteLine("    " + w);
    }
    // 能挑哪几种弹：挑得到的弹药库里都真有；一换一圈转得回来；按钮上写的是按下去要换成的那一档
    static void ShellsT()
    {
        var by = new SortedDictionary<string, List<string>>(); foreach (var t in Db.Ships)
        {
            var A = SeaBtns.Shells(t); Eq(A[0], ShellP.Auto, t.Key + " 头一档"); Eq(A.Distinct().Count(), A.Count, t.Key + " 弹种重了"); Ok(A.Count != 2 && (A.Count == 1 || t.Bats.Length + t.Mounts.Length > 0), $"{t.Key} 只有一种弹不该让人挑"); var guns = t.Bats.Select(x => x.Gun).Concat(t.Mounts.Where(m => (m.Roles & Role.Ship) != 0).SelectMany(m => new[] { m.Gun, m.Gun2 })).Where(g => g != null && Db.Gun.ContainsKey(g)).SelectMany(g => Db.Gun[g].Shells).Select(x => Db.ShellOf(x)).ToHashSet(); if (A.Contains(ShellP.Ap)) Ok(guns.Contains(ShellK.Ap) || guns.Contains(ShellK.Sap), t.Key + " 没有穿甲弹"); if (A.Contains(ShellP.He)) Ok(guns.Contains(ShellK.He), t.Key + " 没有榴弹"); if (A.Contains(ShellP.Shell)) Ok(guns.Contains(ShellK.Shell) || guns.Contains(ShellK.Fire), t.Key + " 没有爆破弹");
            string k = string.Join(" ", A.Skip(1).Select(SeaBtns.ShellName)); if (!by.TryGetValue(k, out var l)) by[k] = l = []; l.Add(t.Key);
        }
        foreach (var (k, l) in by) Console.WriteLine($"    {(k == "" ? "没得挑" : k)}：{l.Count} 种船，如 {string.Join(" ", l.Take(4))}");
        var sub = Db.Ships.First(t => t.Sub && t.Eras.Contains("w2") && SeaShop.Has(t.Nats[0], "w2")); var b = SeaField.Make($"{sub.Nats[0]}:w2={sub.Key}*1,xb:w2"); var L = new List<SeaShip> { b.Ships[0] }; var S = new SeaSnap(); S.Take(b); foreach (var (d, name, arg, now) in new[] { (0f, "下潜", 1, "水面"), (14f, "深潜", 2, "潜望镜深度"), (80f, "上浮", 0, "深处") }) { S.S[0].Plan.Depth = d; Eq(SeaBtns.Name(SeaBtn.Dive, L, S), name, $"{d} 米按钮写什么"); Eq((int)SeaBtns.Next(SeaBtn.Dive, L, S).Arg, arg, $"{d} 米按下去"); Eq(SeaBtns.Now(SeaBtn.Dive, L, S), now, $"{d} 米小字"); }
        // 搜海图：海名和说明都搜得到
        var m = Db.Maps.First(x => SeaOpt.Tip(x)?.Length > 12); string q = SeaOpt.Tip(m).Substring(4, 5); Ok(SeaOpt.Has(m, q) && SeaOpt.Has(m, m.Name), $"搜“{q}”找不到 {m.Name}"); Ok(!Db.Maps.Any(x => SeaOpt.Has(x, "没有这个词")), "什么都搜得到");
    }
    static void Rep()
    {
        // 名次：三方出局、两方还在，另有一队两方
        { SeaReport.Side Q(int team, float outT, float loss, int ships = 4) => new() { Fac = team, Team = team, OutT = outT, Loss = loss, Ships = ships }; var a = new[] { Q(0, 180, 1), Q(1, 1260, 1), Q(2, -1, .3f), Q(3, 840, 1), Q(4, -1, .1f) }; SeaReport.Rank(a, -1); Eq(string.Join(",", a.Select(q => q.Place)), "5,3,2,4,1", "没人赢时的名次"); SeaReport.Rank(a, 2); Eq(a[2].Place, 1, "赢的排第一"); { var e = new[] { Q(0, -1, 0), Q(1, -1, 0), Q(2, -1, .4f) }; e[0].Curve = [1, .13f]; e[1].Curve = [1, .7f]; e[2].Curve = [1, .9f]; SeaReport.Rank(e, -1); Eq(string.Join(",", e.Select(q => q.Place)), "2,1,3", "都没沉船就比剩下的战力"); } var t = new[] { Q(0, 100, 1), Q(0, 900, 1), Q(1, 500, 1), Q(2, -1, .5f) }; SeaReport.Rank(t, 2); Eq(string.Join(",", t.Select(q => q.Place)), "2,2,3,1", "结盟的名次"); }
        foreach (var side in new[] { "fr:nap,gb:nap", "gb:nap,wd:ww", "xb:w2,va:c6,fr:nap,gb:nap" }) { var b = SeaField.Make(side, sep: 700); SeaField.Run(b, 900); for (int me = -1; me < b.Fac.Length; me++) { var r = SeaReport.Of(b, me); Say(r.Head, side + " 标题"); if (r.Sub != "") Say(r.Sub, side + " 副题"); Eq(r.Sides.Length, b.Fac.Length, "几方"); foreach (var q in r.Sides) { Eq(q.Rows.Sum(x => x.N), q.Ships, $"{side} {q.Name} 明细的船数"); Eq(q.Sunk + q.Taken + q.Fled + q.Fit, q.Ships, $"{side} {q.Name} 四样加起来"); Ok(q.Loss is >= 0 and <= 1.0001f, "折损"); Ok(q.Place >= 1 && q.Place <= b.Teams, $"名次 {q.Place}"); Ok(q.Curve.Length >= 1 && q.Curve.All(v => v is >= 0 and <= 1.001f), $"{side} 折线"); Eq(q.Rows.Sum(x => x.All), q.Men, "人数"); foreach (var x in q.Rows) { Say(x.Name, side); Say(x.Fate, side); if (x.Note != "") Say(x.Note, side); } } } }
    }
}
