using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 海战资料自检：数量、引用、和网页版对账（docs/spec/naval/data.md 第 12 节），再查真实的数有没有写错（射程、穿深、排水量、船员、航速）。
// Bench.dll seadatatest            全查一遍
// Bench.dll seadatatest fit        按公开的射程点、穿深反推每种弹的 F 和 P0，写回 phys/sea/ammo.json（改了 kg v r p 以后要重跑）
// Bench.dll seadatatest gun=B15    打印一门炮的射表；ship=xj_yam 打印一条船；dump 列出全部炮
public static partial class SeaDataTest
{
    static int _n, _bad; static void Ok(bool ok, string what) { _n++; if (ok) return; if (_bad++ < 60) Console.WriteLine("    不对：" + what); }
    static void Near(float a, float b, float tol, string what) => Ok(MathF.Abs(a - b) <= tol, $"{what} {a:0.###}，应为 {b:0.###}");
    static JsonElement Doc(string dir, string f) { using var j = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir, "sea", f))); return j.RootElement.Clone(); }

    public static void Run(string[] a)
    {
        var d = SeaDb.Get; if (!d.Real) { Console.WriteLine("没有真数据"); Environment.Exit(1); } if (a.Contains("fit")) { Fit(); return; } foreach (var s in a) { if (s.StartsWith("gun=")) { Table(d, s[4..]); return; } if (s.StartsWith("ship=")) { Print(d, s[5..]); return; } } if (a.Contains("dump")) { foreach (var g in d.Guns) Table(d, g.Key, true); return; }
        var all = new (string, Action<SeaDb>)[] { ("count", Count), ("web", Web), ("price", Price), ("fleet", Fleet), ("names", Names), ("maps", MapsT), ("pairs", Pairs), ("ships", Ships), ("guns", GunsT), ("known", Known), ("under", UnderT), ("air", AirT), ("text", TextT), ("src", SrcT) }; var pick = all.Where(q => a.Contains(q.Item1)).ToArray(); if (pick.Length == 0) pick = all;
        foreach (var (k, f) in pick) { int n = _n, b = _bad; var w = System.Diagnostics.Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(d); Console.WriteLine($"  {k}：{_n - n} 项，{_bad - b} 项不对，{w.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); if (_bad > 0) Environment.Exit(1);
    }

    // ---------- 数量：data.md 第 8 节 ----------
    const string Want = "bz eg3 ht3 my3;ia nv3 el3 cu5;gp gk4 mk4 pe4 qn4;rr ro5 ca4 mk5 se5;re ri5 ga3 de4 ha5;em vk4 ag3 nm3 mf3 um3 tg5;hm cr4 ay4 mo3 sg5;lm en4 fq4 ot3 mg5;dis es5 te6 pt4 fv3 az2 jn4 mi7 ic4;tyw sw3 hr3 sp3 fb3 ec3 nd4;syw ge5 fk4 px3 au2;nap gb12 fr4 pr2 ep7 ao6 ru7 am9;in us5 cs3 pk5 fi4 ah5 bc4 rs4 qb4 bk7;bx bx4 bw5 qg6 jp7 fz6 gz6 uz6;ww wb10 wd11 wf8 wu8 wi8 wr8 wa7;w2 xb15 xf8 xd9 xu14 xi7 xr8 xj14 xc7;c6 va13 vb11 vr17 vc12 vn5 vf2;c8 za12 zb10 zr18 zc11 zf2 zi2;m0 ua8 ub8 ur9 uc9 uf2 uq1;m2 ya8 yb6 yr8 yc9 yk4 yp5";
    static void Count(SeaDb d)
    {
        int sum = 0; foreach (string e in Want.Split(';')) { var w = e.Split(' '); foreach (string q in w[1..]) { var m = Regex.Match(q, @"^([a-z]+)(\d+)$"); int n = d.ShipsOf(m.Groups[1].Value, w[0]).Count(), want = int.Parse(m.Groups[2].Value); sum += n; Ok(n == want, $"{w[0]} {m.Groups[1].Value} 有 {n} 种船，应为 {want}"); Ok(d.NavyOf(m.Groups[1].Value, w[0]) != null, $"{w[0]} 没有 {m.Groups[1].Value} 这支海军"); } }
        int modern = d.Ships.Count(t => t.Eras is ["m0"]);
        int recent = d.Ships.Count(t => t.Eras is ["m2"]);
        Ok(modern == 37 && recent == 40 && sum - modern - recent == 572 + 6, $"至冷战末期 {sum - modern - recent} 种可选，2000 年代 {modern} 种，2020 年代 {recent} 种");
        Ok(d.Ships.Length == 578 + 34 + 40 + 10 + 24 + 8 + 13 + 14 + 27 + 9, "船型 " + d.Ships.Length); string sc = string.Join(" ", d.Ships.Where(s => s.Scenario).Select(s => s.Key).Order()); Ok(sc == "s100 s112 s136 s64 s74 s80", "只给剧本用的船：" + sc); Ok(d.Navies.Length == 97 + 4 + 6 + 2 + 6 + 2 + 3 + 4 + 7 + 5, "海军 " + d.Navies.Length);
        var db = Doc(Paths.Data, "db.json"); int L(string k) => db.GetProperty(k).EnumerateObject().Count(); Ok(L("NAT") == 98 + 4 + 6 + 2 + 6 + 2 + 3 + 4 + 7 + 5, "NAT " + L("NAT")); Ok(L("ENS") == 96 + 4 + 6 + 2 + 6 + 2 + 3 + 4 + 7 + 5, "ENS " + L("ENS")); Ok(L("EV") == 20, "EV"); Ok(L("PAINT") == 13, "PAINT"); foreach (var (k, n) in new[] { ("GUN", 259), ("SSM", 22), ("SAM", 18), ("HEL", 8), ("AC", 23), ("RKT", 6), ("ROC", 4), ("CIW", 3) }) Ok(db.GetProperty("web").GetProperty(k).EnumerateObject().Count() == n, k);
        foreach (var p in db.GetProperty("web").GetProperty("GUN").EnumerateObject()) Ok(d.Gun.ContainsKey(p.Name), "网页版的炮没有真数据：" + p.Name); foreach (var p in db.GetProperty("web").GetProperty("AC").EnumerateObject().Concat(db.GetProperty("web").GetProperty("HEL").EnumerateObject())) Ok(d.Plane.ContainsKey(p.Name), "网页版的飞机没有真数据：" + p.Name); foreach (var p in db.GetProperty("web").GetProperty("SSM").EnumerateObject().Concat(db.GetProperty("web").GetProperty("SAM").EnumerateObject())) Ok(d.Msl.ContainsKey(p.Name), "网页版的导弹没有真数据：" + p.Name);
        var T = db.GetProperty("TRAF").GetProperty("ships").EnumerateArray().ToArray(); Ok(T.Length == 69, "特拉法加 " + T.Length); int one = T.Count(q => J.I(q, "side") == 1); Ok(one == 31, "特拉法加英方 " + one); Ok(T.Any(q => J.I(q, "crew") == 821 && J.S(q, "zh").Contains("胜利")), "胜利号船员应为 821"); var first = T.First(q => J.I(q, "side") == 1); Near(J.F(first, "z"), -1335, 3, "第一条英舰 z"); foreach (var q in T) Ok(d.Ship.ContainsKey(J.S(q, "cls")), "特拉法加的船型 " + J.S(q, "cls"));
    }

    // ---------- 自己重算，和导出的对账 ----------
    static readonly Dictionary<string, float> Dp = Tab("Wb525 1.1 Wb45 1 Wb4 .8 Wf10 .7 Wf130 .4 Wd105 1.05 Wu5 1.35 Wu525 .7 Wi9 .7 Wi10 .6 Wr10 .6 Wj12 .85 Wj127 .2 Wc76 .5 Wu3 .4 Xu54 2.2 Xu45 1.9 Xu3 1.3 Xb45 1.3 Xb8 1.7 Xb3 1.6 Xf10 1.7 Xf127 1.3 Xr13 .5 Xr13a 1.9 Xr10 1.7 Xr10s .8 Xr76 1.2 Xr76a 1.5 Xr15 .1 Xc13 .4 Xc10 .35 Xc10s .5"), Mg = Tab("Xf57 2.2 Xi20 .25 Xu76 3.6 Xr57 2.2 Xr57q 2.6 Xr57d 2.4 Xc57 1.4 Xb40 1.6 Xr45 .8 Xr30 1.2 Xc37 .5 Xr25 .35 Xc25 .35 Xv14 .15");
    static Dictionary<string, float> Tab(string s) { var w = s.Split(' '); var r = new Dictionary<string, float>(); for (int i = 0; i < w.Length; i += 2) r[w[i]] = float.Parse(w[i + 1], CultureInfo.InvariantCulture); return r; }
    static void Web(SeaDb d)
    {
        foreach (var t in d.Ships)
        {
            var e = t.Raw; int groups = 0, barrels = 0; float hi = 0, mid = 0, low = 0; var fam = J.S(e, "fam");
            foreach (var m in t.Mounts) if (m.Style != "aa") { int k = m.Mirror ? 2 : 1, n = m.N * m.At.Length * k; groups += k; barrels += n; hi += Dp.GetValueOrDefault(m.Gun) * n; mid += Mg.GetValueOrDefault(m.Gun) * n; }
            if (J.E(e, "lay") is { ValueKind: JsonValueKind.Array } lay) foreach (var q in lay.EnumerateArray()) if (q.ValueKind == JsonValueKind.Array && q[0].ValueKind == JsonValueKind.String && q[0].GetString() == "aa") { int k = q[1].GetInt32(); bool one = q.GetArrayLength() > 4 && J.B(q[4], "one"); foreach (var p in q[3].EnumerateArray()) { int c = p[1].GetSingle() != 0 && !one ? 2 : 1; if (k == 8) mid += 3.2f * c; else if (k == 4) mid += 4 * c; else if (k == 2) mid += 1.6f * c; else low += (k == 3 ? 1.5f : 1) * c; } }
            if (t.Eras is ["m0" or "m2"])
            {
                // 新舰同样核对导出字段，并检查配舰界面的每组成本和可用舰名。
                Near(SeaShop.Unit(t), t.Web.unit, .01f, t.Key + " 一份的价钱");
                Ok(t.Cost > 0 && t.Max is > 0 and <= 99 && (t.Max == 99 || t.Max * t.Pack <= t.Names.Length), $"{t.Key} 配舰上限 {t.Max}，名单 {t.Names.Length} 艘");
            }
            Ok(groups == t.Web.groups && barrels == t.Web.barrels, $"{t.Key} 炮组 {groups}/{barrels}，网页版 {t.Web.groups}/{t.Web.barrels}"); if (e.TryGetProperty("aaf", out _)) { Near(hi, t.Web.hi, .011f, t.Key + " 防空大口径"); Near(mid, t.Web.mid, .011f, t.Key + " 防空中口径"); Near(low, t.Web.low, .011f, t.Key + " 防空小口径"); }
            if (fam == "iron" && !J.B(e, "nuc")) { float hk = J.F(e, "hk", 0); if (hk > 0) { float hp = MathF.Floor(t.L * t.B * hk + .5f); Ok(MathF.Abs(hp - t.Web.hp) <= 1.01f || J.B(e, "wd") && MathF.Abs(MathF.Floor(hp * .85f + .5f) - t.Web.hp) <= 1.01f, $"{t.Key} 血量 {hp}，网页版 {t.Web.hp}"); } }
            if (!t.Scenario) Near(t.Cost * t.Pack, t.Web.unit, .01f, t.Key + " 一份的价钱"); int max = t.Pack > 1 || e.TryGetProperty("pack", out _) || e.TryGetProperty("nmfL", out _) ? 99 : J.E(e, "nm") is { ValueKind: JsonValueKind.Array } nm && nm.GetArrayLength() > 0 ? nm.GetArrayLength() : 99; if (!t.Scenario) Ok(max == t.Web.max, $"{t.Key} 上限 {max}，网页版 {t.Web.max}");
        }
        void V(string k, float cost, float hp) { var t = d.Ship[k]; Near(t.Cost, cost, .01f, k + " 造价"); if (hp > 0) Near(t.Web.hp, hp, 1, k + " 血量"); } V("wb_qe", 1150, 7965); V("wd_bay", 1200, 8046); V("xj_yam", 2300, 17904); V("xu_iow", 1900, 15616); V("xd_bis", 1580, 14277); V("xb_kgv", 1430, 12550); V("za_nim", 1300, 18107); V("zr_kir", 950, 8143); V("vb_ark", 950, 10241); V("za_spr", 300, 0); V("vn_so1", 30, 0); V("xj_kag", 130, 1101); V("b74", 900, 760); V("b100", 1500, 1050);
        Ok(d.Ship["wb_qe"].Web is { barrels: 22, groups: 8 }, "wb_qe 应为 22 门 8 组"); Ok(d.Ship["xj_kag"].Web.barrels == 6, "xj_kag 6 门"); Ok(d.Ship["za_spr"].Web.barrels == 2, "za_spr 2 门"); void Af(string k, float a, float b, float c) { var w = d.Ship[k].Web; Near(w.hi, a, .01f, k); Near(w.mid, b, .01f, k); Near(w.low, c, .01f, k); } Af("za_spr", 3.8f, 0, 0); Af("va_ada", 4.4f, 0, 0); Af("va_she", 11.8f, 0, 0); Af("vn_so1", 0, 1.4f, 0); Af("xj_kag", 1.2f, 0, 4.5f); Near(d.Ship["b74"].Dr, 6.8f, .001f, "b74 吃水"); Near(d.Ship["b100"].Dr, 7.3f, .001f, "b100 吃水");
        foreach (var (k, m) in new[] { ("mg_bao", 5), ("de_lib", 99), ("ay_har", 99), ("va_ash", 99), ("xr_gan", 3), ("vc_ans", 4), ("es_bri", 99) }) Ok(d.Ship[k].Web.max == m, $"{k} 上限 {d.Ship[k].Web.max}，应为 {m}");
    }
    static void Price(SeaDb d)
    {
        void S(string what, IEnumerable<ShipType> q, int n, float cost, float hp = 0) { var L = q.ToArray(); Ok(L.Length == n, $"{what} {L.Length} 种，应为 {n}"); Near(L.Sum(t => t.Cost), cost, .5f, what + " 造价合计"); if (hp > 0) Near(L.Sum(t => t.Web.hp), hp, 1, what + " 血量合计"); } IEnumerable<ShipType> P(string p) => d.Ships.Where(t => t.Key.StartsWith(p + "_")); IEnumerable<ShipType> E(string e) => d.Ships.Where(t => t.Eras.Contains(e));
        S("一战", E("ww"), 60, 26300, 202419); S("二战", E("w2"), 82, 43990, 384228); S("六十年代美国", P("va"), 13, 4450); S("八十年代美国", P("za"), 12, 5460); S("六十年代英国", P("vb"), 11, 3030); S("八十年代英国", P("zb"), 10, 2980); IEnumerable<ShipType> No(IEnumerable<ShipType> q, string s) => q.Where(t => !s.Split(' ').Contains(t.Key)); S("六十年代苏联主表", No(P("vr"), "vr_osa vr_kom vr_p6 vr_whi vr_fox vr_jul"), 11, 2440); S("八十年代苏联主表", No(P("zr"), "zr_osa zr_nan zr_tar zr_tan zr_kil"), 13, 5140);
        var db = Doc(Paths.Data, "db.json"); foreach (var e in db.GetProperty("POOL").EnumerateObject()) foreach (var n in e.Value.EnumerateObject()) { var a = J.Strs(n.Value); var b = d.ShipsOf(n.Name, e.Name).Select(t => t.Key).ToArray(); var L = J.Strs(db.GetProperty("LIST").GetProperty(n.Name)).Where(k => b.Contains(k)).ToArray(); Ok(a.Order().SequenceEqual(b.Order()), $"{e.Name} {n.Name} 船表对不上"); Ok(a.SequenceEqual(L), $"{e.Name} {n.Name} 次序对不上"); }
    }

    // ---------- 配兵、起名 ----------
    static void Fleet(SeaDb d)
    {
        bool stub = typeof(SeaSkirmish).GetMethod("FillX", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static) == null; if (stub) Console.WriteLine("    自动配兵还是桩（8 组没交），每种最多几份先不查"); // 分部方法没人写就没有这个方法
        foreach (var n in d.Navies) foreach (float money in new[] { 4000f, 6000, 9000, 13000 }) foreach (string pre in new[] { "bal", "big", "lite" }) for (uint seed = 1; seed <= 2; seed++)
                    {
                        var side = new SeaSkirmish.Side { Nation = n.Nat, Era = n.Era, Funds = (int)money, Preset = pre }; var f = SeaSkirmish.Fill(side, [side, side], d.Maps[0], seed); string who = $"{n.Era} {n.Nat} {money} {pre}"; Ok(f.Count > 0, who + " 一条船都没买到"); float cost = f.Sum(q => q.Value * d.Ship[q.Key].Cost * d.Ship[q.Key].Pack); Ok(cost <= money + .5f || f.Values.Sum() == 1, $"{who} 花了 {cost}"); Ok(f.Values.Sum() <= 24, $"{who} {f.Values.Sum()} 组"); Ok(f.Sum(q => q.Value * d.Ship[q.Key].Pack) <= 56, who + " 超过 56 条");
                        foreach (var (k, c) in f) { var t = d.Ship[k]; Ok(!t.OwnOnly && !t.Scenario, $"{who} 自动配了 {k}"); if (!stub) Ok(c <= t.Max, $"{who} {k} {c} 条，上限 {t.Max}"); Ok(t.Nats.Contains(n.Nat) && t.Eras.Contains(n.Era), $"{who} 配了别人的船 {k}"); } if (GameDb.Get.Era[n.Era].I >= 15) Ok(f.Where(q => d.Ship[q.Key].Sub).Sum(q => q.Value) <= 4, who + " 潜艇超过 4");
                    }
    }
    static void Names(SeaDb d)
    {
        foreach (var t in d.Ships.Where(t => !t.Scenario)) { Ok(t.Names.Distinct().Count() == t.Names.Length, $"{t.Key} 名单里有重名：{string.Join(" ", t.Names.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).Take(3))}"); Ok(t.Names.Length > 0 || t.Name.Length > 0, t.Key + " 没有名字"); foreach (string s in t.Names) Ok(!s.Contains('\ufffd') && !s.Contains("undefined") && s.Trim() == s && s.Length > 0, $"{t.Key} 舰名坏了：{s}"); }
        foreach (var n in d.Navies) { var L = d.ShipsOf(n.Nat, n.Era).SelectMany(t => t.Names.Select(s => (s, t.Key))).GroupBy(q => q.s).Where(g => g.Select(q => q.Key).Distinct().Count() > 1).ToArray(); if (L.Length > 0) Console.WriteLine($"    {n.Era} {n.Nat} 两种船用同一个名字：{string.Join("，", L.Take(4).Select(g => g.Key + "（" + string.Join(" ", g.Select(q => q.Key).Distinct()) + "）"))}"); }
        var all = d.Ships.SelectMany(t => t.Names).ToHashSet(); foreach (string s in new[] { "Yūgumo", "Dessiè", "Santísima" }) Ok(all.Any(x => x.Contains(s)) || File.ReadAllText(Path.Combine(Paths.Data, "sea", "db.json")).Contains(s), "重音字母丢了：" + s); foreach (string f in new[] { "db.json", "maps.json", "text.json" }) { var b = File.ReadAllBytes(Path.Combine(Paths.Data, "sea", f)); Ok(!(b[0] == 0xEF && b[1] == 0xBB), f + " 有 BOM"); }
    }

    // ---------- 海图 ----------
    static void MapsT(SeaDb d)
    {
        Ok(d.Maps.Length == 106 + 6 + 8 + 1 + 3 + 1 + 2 + 1 + 3 + 3, "海图 " + d.Maps.Length); Ok(d.Maps[0].Land.Length == 0 && d.Maps[0].Base >= 200, "默认海图应当是没有陆地的深水"); var want = "bz2 ia3 gp7 rr5 re6 em5 hm4 lm5 dis9 tyw4 syw4 nap9 in4 bx3 ww10 w214 c69 c811 m07 m28";
        foreach (var e in GameDb.Get.SeaEras) { int n = d.Maps.Count(m => m.Eras.Length == 1 && m.Eras[0] == e.Key); Ok(want.Split(' ').Any(w => w == e.Key + n), $"{e.Key} 有 {n} 张海图"); }
        foreach (var m in d.Maps)
        {
            string w = m.Key + " " + m.Name; Ok(!string.IsNullOrEmpty(m.Name) && m.Base > 5 && m.Base < 6000, w + " 名字或水深"); Ok(m.WindKt is >= 0 and <= 45 && m.SwellH is >= 0 and <= 9 && m.SwellL is >= 10 and <= 260, $"{w} 风浪 {m.WindKt} {m.SwellH} {m.SwellL}"); Ok(m.Hour is >= 0 and < 24, w + " 钟点"); Ok(m.Vis == 0 || m.Vis is >= 3000 and <= 30000, $"{w} 能见度 {m.Vis}"); Ok(m.Nats.Length == 2 && m.Nats.All(n => n == "" || m.Eras.Length > 1 || d.NavyOf(n, m.Eras[0]) != null), $"{w} 的国家 {string.Join("、", m.Nats)}"); foreach (string s in (m.No0 + "," + m.No1).Split(',', StringSplitOptions.RemoveEmptyEntries)) Ok(d.Ship.ContainsKey(s) || s is "~" or "-" or "+", $"{w} 不许带的船 {s}");
            float r = m.Eras.Length == 1 ? GameDb.Get.Era[m.Eras[0]].I switch { < 8 => 3000, < 12 => 4500, 12 => 5000, 13 => 9000, 14 => 17000, 15 => 20000, 16 => 30000, 17 => 36000, _ => 56000 } : 20000; var g = SeaMap.Get(m, r); Ok(g != null && float.IsFinite(g.Depth(0, 0)), w + " 高度场建不出来"); Ok(g.Depth(0, 0) > 4, $"{w} 正中水深 {g.Depth(0, 0):0.0}"); Ok(!string.IsNullOrEmpty(d.Word("map." + m.Key.Replace('_', '.'))), w + " 没有说明");
        }
    }

    // ---------- 跨年代：任意两个年代各一方都开得起来 ----------
    static void Pairs(SeaDb d)
    {
        var E = GameDb.Get.SeaEras.Select(e => e.Key).ToArray(); int n = 0; for (int i = 0; i < E.Length; i++) for (int j = i; j < E.Length; j++)
            { // 每一对挑几条船，看开火参数、测距误差是不是自己年代的，不许落回默认
                n++; foreach (var (e, k) in new[] { (E[i], 0), (E[j], 1) }) { string nat = SeaField.Nat(e, k); var L = d.ShipsOf(nat, e).Where(t => !t.OwnOnly && !t.LocalOnly).Take(3).ToArray(); Ok(L.Length > 0, $"{e} {nat} 没有船"); foreach (var t in L) { var q = d.KitOf(t, nat, e, 1); Ok(q.Era == e && q.N != null && q.N.Nat == nat && q.N.Era == e, $"{t.Key} 的年代参数不是自己的"); } }
            }
        Ok(n == 210, "年代两两相配 " + n); float last = 0; foreach (string e in E)
        {
            // 80 年代有 406 毫米炮的衣阿华级。后两代逐型核对使用相同主炮的舰。
            if (e is "m0" or "m2")
            {
                string from = e == "m0" ? "za" : "ua", to = e == "m0" ? "ua" : "ya";
                string prev = e == "m0" ? "c8" : "m0";
                string[] types = e == "m0" ? ["tic", "spr"] : ["tic"];
                foreach (string type in types)
                {
                    var before = d.Ship[from + "_" + type];
                    var after = d.Ship[to + "_" + type];
                    Ok(before.Mounts.Select(m => m.Gun).SequenceEqual(after.Mounts.Select(m => m.Gun)), type + " 主炮配置");
                    float oldRange = d.KitOf(before, from, prev, 1).OpenFire;
                    float newRange = d.KitOf(after, to, e, 1).OpenFire;
                    Ok(newRange >= oldRange * .8f, $"{after.Name} 开炮距离 {newRange} 比 {prev} 的 {oldRange} 短");
                }
                continue;
            }
            float w = d.Navies.Where(q => q.Era == e).SelectMany(q => d.ShipsOf(q.Nat, e).Select(t => d.KitOf(t, q.Nat, e, 1).OpenFire)).Max(); Ok(w >= last * .8f, $"{e} 的开火距离 {w} 比前一个年代还近"); last = w;
        }
        foreach (var t in d.Ships) foreach (string e in t.Eras.Length > 0 ? t.Eras : ["nap"]) foreach (string nat in t.Nats.Length > 0 ? t.Nats : ["fr"])
                {
                    var q = d.KitOf(t, nat, e, 1); int i = GameDb.Get.Era[e].I; Ok(q.RangeErr is > 0 and < .3f && q.AimErr is > 0 and < .05f && q.OpenFire > 0 && q.Crowd > 0 && q.EffRange > 0 && q.Skill is > .2f and < 1.2f && q.Pump > 0, $"{t.Key} 的参数 {q.RangeErr} {q.AimErr} {q.OpenFire} {q.Skill} {q.Pump}"); Ok(i >= 14 == q.Radio && i >= 14 == q.Scuttles && i < 13 == q.Grapples, t.Key + " 的无线电、自沉、接舷和年代对不上"); Ok(q.Sensors.Length >= 1 && q.Sensors[0].K == SenseK.Eye, t.Key + " 没有瞭望"); if (i < 15) Ok(!q.Sensors.Any(s => s.K is SenseK.Radar or SenseK.FireRadar or SenseK.Sonar), t.Key + " 太早就有雷达或主动声呐"); Ok(q.Sensors.Any(s => s.K is SenseK.Sonar or SenseK.Listen) == q.SonarK > 0, t.Key + " 声呐本事和设备对不上"); if (i < 16) Ok(q.Ecm == 0 && t.Ssm.Length + t.Sam.Length + t.Ciw.Length == 0, t.Key + " 太早就有导弹或电子战");
                }
    }
}
