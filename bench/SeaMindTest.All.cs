using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 指挥那一组验收清单上的每一条（docs/spec/naval/ai_scen.md 14 节、teams.md 8 mind）
public static partial class SeaMindTest
{
    static SeaBattle Mk(string sides, string map = null, uint seed = 1, bool serial = true, Action<SeaSetup> edit = null, float sep = 0, Action<SeaSkirmish.Options> opt = null) { var o = SeaField.Opt(sides, map, seed, 120, sep); opt?.Invoke(o); var s = SeaSkirmish.Build(o); edit?.Invoke(s); return new SeaBattle(s, serial); }
    static void Put(SeaSetup s, int fac, int i, float x, float z, float deg, float v) { var u = s.Fleets[fac].Ships[i]; u.X = x; u.Z = z; u.Dir = SeaM.Compass(deg); u.V = v; }
    static SeaMapDef MapOf(string name) => SeaDb.Get.Maps.First(m => m.Name == name);

    // 舰长一步的角度：领头的、单打的
    static void Angles()
    {
        Near(Minds.LeadOff(2100, 1000), .12f, .005f, "领头 2.1 倍远"); Near(Minds.LeadOff(1000, 1000), 1.421f, .005f, "领头 正好"); Near(Minds.LeadOff(200, 1000), 2.075f, .005f, "领头 太近"); float b = C.PI / 2;
        Near(Minds.Duel(3000, 1000, b), .25f, .001f, "单打 3 倍远"); Near(Minds.Duel(1700, 1000, b), 1.139f, .002f, "单打 1.7 倍远"); Near(Minds.Duel(800, 1000, b), 1.571f, .002f, "单打 .8 倍远"); Near(Minds.Duel(200, 1000, b), 2.262f, .002f, "单打 .2 倍远");
        for (float d = 50; d < 4000; d += 50) { Ok(MathF.Abs(Minds.LeadOff(d, 1000) - Minds.LeadOff(d + 50, 1000)) < .2f, $"领头的角度在 {d} 米处跳了一下"); Ok(Minds.Duel(d, 1000, b) is >= .24f and <= 2.3f, $"单打的角度在 {d} 米处出了格"); }
    }

    // 司令什么时候撤：折几成、对面强几倍
    static void Quits()
    {
        var db = SeaDb.Get; foreach (var n in db.Navies)
        {
            string who = n.Era + " " + n.Nat; float q = n.Quit, o = n.QuitOdds, l = n.Last, k = n.LastOdds; Ok(q is >= .24f and <= .7f && l > q && o >= 1.2f && k < o, $"{who} 撤退的线不像话：{q} {o} {l} {k}"); Ok(Minds.Beaten(n, q + .01f, o + .01f), $"{who} 折 {q + .01f:0%}、1:{o + .01f:0.00} 应当撤"); Ok(!Minds.Beaten(n, q + .01f, MathF.Min(o, k) - .01f), $"{who} 折 {q + .01f:0%}、对面没强到 {k} 倍不该撤"); Ok(!Minds.Beaten(n, q - .01f, 9), $"{who} 折不到 {q:0%} 不该撤"); Ok(Minds.Beaten(n, l + .01f, k + .01f), $"{who} 折 {l + .01f:0%}、1:{k + .01f:0.00} 应当撤");
        }
        // 同一仗：电脑带队会全军撤；玩家的舰队打得再惨也没人替他下这个令，交给副官也一样（ai_scen.md 11 节）
        foreach (int who in new[] { 0, 1, 2 }) { bool auto = who == 2; var b = Mk("ep:nap=ep_74*5,gb:nap=b74*9", "nap_6", 3, true, s => s.Fleets[0].Human = who > 0); if (auto) b.Order(new SeaOrder { C = SeaCmd.Auto, Fac = 0, Arg = 1 }); bool said = false; while (!b.Over && b.T < 7100) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Msg && e.S != null && e.S.EndsWith("开始撤退") && e.A == b.Fac[0].Flag) said = true; b.Events.Clear(); } Ok(said == (who == 0), who switch { 0 => "电脑的舰队打成这样该撤，没有撤", 1 => "玩家的舰队不该有人替他下令全军撤退", _ => "交给副官也不该全军撤退" }); }
    }

    // 布阵：大东沟的中心和距离，纵列分几队、间距、旗舰排第几
    static void Forms()
    {
        var map = MapOf("大东沟"); var o = SeaField.Opt("jp:bx,qg:bx", map.Key); SeaSkirmish.Span(o, out float sep, out float r); Near(sep, 6200, 1, "大东沟开场距离"); var s = SeaSkirmish.Build(o); var f = s.Fleets[0]; float k = 3100 / s.R; Near(f.HomeX * k, -1642.7f, 1.5f, "大东沟第一方中心 x"); Near(f.HomeZ * k, 2629, 1.5f, "大东沟第一方中心 z"); Near(s.Fleets[1].HomeX * k, 1642.7f, 1.5f, "大东沟第二方中心 x");
        foreach (var (n, div) in new[] { (3, 1), (5, 1), (9, 1), (10, 2), (18, 2), (19, 3), (28, 4) })
        {
            var b = SeaSkirmish.Build(SeaField.Opt($"fr:nap=f74*{n - 1}+f80*1,gb:nap=b74*1", "nap_6")); var q = b.Fleets[0]; var L = q.Ships.OrderBy(u => u.Group).ThenBy(u => u.Seat).ToList(); Eq(L.Select(u => u.Group).Distinct().Count(), div, $"{n} 条分几队"); int at = L.FindIndex(u => u.Flag); Eq(at, n >= 5 ? 2 : n > 2 ? 1 : 0, $"{n} 条时旗舰排第几"); var db = SeaDb.Get;
            for (int i = 1; i < L.Count; i++) { float want = .5f * (1.75f * db.Ship[L[i].Type].L + 34 + 1.75f * db.Ship[L[i - 1].Type].L + 34); Near(SeaM.Dist(L[i].X, L[i].Z, L[i - 1].X, L[i - 1].Z), want, 2, $"{n} 条纵列第 {i} 个间距"); }
        }
    }

    // 101 张图、每张图自己的两方（没写国家的轮着来），船都摆在够深的水里，不叠在一起，都在战场里
    static void Depths()
    {
        var db = SeaDb.Get; var L = new List<string>(); int ships = 0; var jobs = new List<(SeaMapDef m, string sides, uint seed)>(); foreach (var m in db.Maps) foreach (string e in m.Eras) for (uint k = 1; k <= 3; k++) { string N(int i) => i < m.Nats.Length && !string.IsNullOrEmpty(m.Nats[i]) && db.NavyOf(m.Nats[i], e) != null && k < 3 ? m.Nats[i] : SeaField.Nat(e, i + (int)k); jobs.Add((m, $"{N(0)}:{e},{N(1)}:{e}", k)); }
        jobs.Add((db.Maps[0], "gb:nap,fr:nap,am:nap,ru:nap,ep:nap,ao:nap,pr:nap,gb:nap", 1)); Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j =>
        {
            var o = SeaField.Opt(j.sides, j.m.Key, j.seed); if (SeaSkirmish.Unfit(j.m, o) != null) return; var s = SeaSkirmish.Build(o); var sea = SeaMap.Get(j.m, s.R); var all = s.Fleets.SelectMany(f => f.Ships).ToList(); lock (L) ships += all.Count;
            foreach (var u in all) { var t = db.Ship[u.Type]; float d = sea.Depth(u.X, u.Z), need = 1.5f * t.Dr + 1; if (d < need - .01f) lock (L) L.Add($"{j.m.Name} {j.sides} {t.Name} 水深 {d:0.0} 要 {need:0.0}"); if (M0.Hyp(u.X, u.Z) > s.R) lock (L) L.Add($"{j.m.Name} {t.Name} 摆到战场外面去了"); }
            for (int i = 0; i < all.Count; i++) for (int k = i + 1; k < all.Count; k++) if (SeaM.Dist(all[i].X, all[i].Z, all[k].X, all[k].Z) < 9) lock (L) L.Add($"{j.m.Name} {j.sides} 两条船叠在一起");
        }); foreach (var q in L.Take(20)) Console.WriteLine("  " + q); Ok(L.Count == 0, $"{jobs.Count} 场摆船有 {L.Count} 处不对"); Console.WriteLine($"  {jobs.Count} 场，摆了 {ships} 条船");
    }

    // 选兵：各国 × 四档资金 × 种子
    static void Buys()
    {
        var db = SeaDb.Get; var L = new List<string>(); long done = 0; var open = MapOf("哈利法克斯外海"); var lake = MapOf("特斯科科湖"); var navies = db.Navies.Where(n => db.ShipsOf(n.Nat, n.Era).Any(t => !t.Scenario && !t.Fixed && !t.LocalOnly && t.Cost > 0)).ToArray(); var oceans = db.Maps.Where(m => m.Ocean).GroupBy(m => m.Eras[0]).ToDictionary(g => g.Key, g => g.First());
        Parallel.ForEach(navies, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            float least = db.ShipsOf(n.Nat, n.Era).Where(t => !t.Scenario && !t.Fixed && t.Cost > 0).Min(t => t.Cost * t.Pack); foreach (int funds in new[] { 3000, 4000, 6000, 9000, 13000 }) for (uint seed = 1; seed <= 200; seed++)
            {
                var s = new SeaSkirmish.Side { Nation = n.Nat, Era = n.Era, Funds = funds, Preset = seed % 3 == 0 ? "big" : seed % 3 == 1 ? "bal" : "lite" }; var map = seed % 2 == 0 && oceans.TryGetValue(n.Era, out var oc) ? oc : null; var a = SeaSkirmish.Fill(s, [s, s], map, seed); float cost = 0; int ships = 0, packs = 0, subs = 0; string bad = null;
                foreach (var (k, c) in a) { var t = db.Ship[k]; cost += t.Cost * t.Pack * c; ships += t.Pack * c; packs += c; if (t.Sub) subs += c; if (t.Max > 0 && c > t.Max) bad = $"{t.Name} 买了 {c} 份，最多 {t.Max}"; if (t.Scenario || t.Fixed || t.OwnOnly || t.LocalOnly) bad = t.Name + " 不该自动买"; if (map is { Ocean: true } && !t.Sub && t.L < 45 && db.ShipsOf(n.Nat, n.Era).Any(q => q.L >= 45 && q.Cost > 0 && !q.Scenario && !q.LocalOnly && !(map.No1 ?? "").Split(',').Contains(q.Key))) bad = "远洋图买了小艇 " + t.Name; }
                if (cost > funds + .5f && ships > 1 && cost > least) bad = $"花了 {cost:0}"; if (packs > 24) bad = $"{packs} 组"; if (ships > SeaC.PerFac) bad = $"{ships} 条"; if (ships == 0) bad = "一条没买"; if (GameDb.Get.Era[n.Era].I >= 15 && subs > 4) bad = $"潜艇 {subs} 条"; if (bad != null) lock (L) if (L.Count < 40) L.Add($"{n.Era} {n.Nat} 资金 {funds} 种子 {seed}：{bad}"); System.Threading.Interlocked.Increment(ref done);
            }
        }); foreach (var q in L.Take(12)) Console.WriteLine("  " + q); Ok(L.Count == 0, "选兵有不对的"); for (uint k = 1; k < 20; k++) { var es = new SeaSkirmish.Side { Nation = "es", Era = "dis" }; Eq(SeaSkirmish.Fill(es, [es, es], lake, k).Sum(q => q.Value * db.Ship[q.Key].Pack), 13, "湖战西班牙几条"); } Console.WriteLine($"  买了 {done} 回，{navies.Length} 支海军"); _ = open;
    }
    static void Eq(int got, int want, string what) => Ok(got == want, $"{what}：得到 {got}，应当是 {want}");

    // 对头开来的两条船（自己人），桨船隔 200 米，别的隔七个船长（真船的舵没有网页版那么灵：两条七十四炮舰隔 200 米对开，舵打满也来不及），一百秒里不碰
    static void HeadOn()
    {
        foreach (var (side, v) in new[] { ("gb:nap=b74*2,fr:nap=f74*1", 3f), ("gk:gp=gk_tri*2,pe:gp=pe_tri*1", 3f), ("us:in=us_cas*2,cs:in", 3f), ("jp:bx=jp_yos*2,qg:bx", 6f), ("xb:w2=xb_dd*2,xd:w2", 12f) })
        {
            SeaBattle b; try { b = Mk(side, null, 1, true, s => { Put(s, 0, 0, 0, -100, 180, v); Put(s, 0, 1, 0, 100, 0, v); foreach (var u in s.Fleets[1].Ships) { u.X = 2600; u.Z = 2600; } }); } catch (Exception) { var e = side.Split(',')[0].Split('='); var (n, era) = (e[0].Split(':')[0], e[0].Split(':')[1]); var t = SeaDb.Get.ShipsOf(n, era).First(q => !q.Scenario && !q.Fixed && q.Cost > 0 && !q.Sub && !q.Carrier); b = Mk($"{n}:{era}={t.Key}*2,{side.Split(',')[1].Split('=')[0]}", null, 1, true, s => { Put(s, 0, 0, 0, -100, 180, v); Put(s, 0, 1, 0, 100, 0, v); foreach (var u in s.Fleets[1].Ships) { u.X = 2600; u.Z = 2600; } }); }
            var p = b.Ships[0]; var q2 = b.Ships[1]; float gap = MathF.Max(200, 3.5f * (p.H.L + q2.H.L)); p.P.Z = p.Q.Z = -gap / 2 * MathF.Sign(MathF.Cos(p.P.Dir)); q2.P.Z = q2.Q.Z = -p.P.Z; bool hit = false; var ev = new List<Ev>(); if (Environment.GetEnvironmentVariable("SAY") != null) for (int i = 0; i < 10; i++) { SeaField.Run(b, 10, null, 100, ev); Console.WriteLine($"  {b.T,5:0} 甲 {p.P.X,6:0} {p.P.Z,6:0} 向 {p.P.Dir:0.00}→{p.Plan.Dir:0.00} {p.Plan.Act} 速 {p.Way.V:0.0}/{p.Plan.Speed:0.0} 舵 {p.Way.Turn * 57:0.0}  乙 {q2.P.X,6:0} {q2.P.Z,6:0} 向 {q2.P.Dir:0.00}→{q2.Plan.Dir:0.00} {q2.Plan.Act} 速 {q2.Way.V:0.0}/{q2.Plan.Speed:0.0} 舵 {q2.Way.Turn * 57:0.0}"); } else SeaField.Run(b, 100, null, 100, ev); foreach (var e in ev) if (e.T is EvT.Bump or EvT.Ram && (uint)e.A < 2) Console.WriteLine($"  {side} {e.Time:0.0} {e.T} {e.A} {e.B} {e.F:0.0}"); hit = ev.Any(e => e.T is EvT.Bump or EvT.Ram && (uint)e.A < 2 && (uint)e.B < 2); float far = SeaM.Dist(p.P.X, p.P.Z, q2.P.X, q2.P.Z); Ok(!hit && far > .5f * (p.H.B + q2.H.B), $"{side} 对头开，一百秒后隔 {far:0} 米");
        }
    }

    // 玩家的每条命令都有人照办
    static void Orders()
    {
        var b = Mk("gb:nap=b74*4,fr:nap=f74*4", "nap_6", 2, true, s => s.Fleets[0].Human = true); int[] me = b.Fac[0].Ships, foe = b.Fac[1].Ships; void O(int ship, SeaCmd c, int tgt = -1, byte arg = 0, float x = 0, float z = 0) => b.Order(new SeaOrder { C = c, Fac = 0, Ship = ship, Tgt = tgt, Arg = arg, X = x, Z = z }); var a = b.Ships[me[0]]; float wind = MathF.Atan2(b.Wind.X, b.Wind.Z), gx = a.P.X + MathF.Sin(wind + 1) * 500, gz = a.P.Z + MathF.Cos(wind + 1) * 500;
        O(me[0], SeaCmd.Go, -1, 0, gx, gz); O(me[1], SeaCmd.Stop); O(me[2], SeaCmd.Follow, me[1]); O(me[3], SeaCmd.Attack, foe[0]); SeaField.Run(b, 10); Ok(a.Plan.ByPlayer && a.Plan.Act == Act.Go && a.Plan.HasGo, "去那里"); Ok(b.Ships[me[1]].Plan.Act == Act.Hold && b.Ships[me[1]].Plan.Speed == 0, "停"); Ok(b.Ships[me[2]].Plan.Act == Act.Follow && b.Ships[me[2]].Plan.Mate == me[1], "跟着"); Ok(b.Ships[me[3]].Plan.Tgt == foe[0], "打这条");
        float best = 1e9f; SeaField.Run(b, 420, q => best = MathF.Min(best, SeaM.Dist(a.P.X, a.P.Z, gx, gz)), 10); Ok(best < 60, $"去那里：最近到过 {best:0} 米"); Ok(a.Plan.Act == Act.Hold || a.Plan.HasGo, "到了以后停着"); Ok(MathF.Abs(b.Ships[me[1]].Way.V) < .8f, "停下来了");
        O(me[0], SeaCmd.Free); O(me[1], SeaCmd.Flee); O(me[2], SeaCmd.Board, foe[1]); O(me[3], SeaCmd.Fire, -1, (byte)FireP.Hold); SeaField.Run(b, 5); Ok(!a.Plan.ByPlayer, "自主作战"); Ok(b.Ships[me[1]].Plan.Act == Act.Flee, "撤"); Ok(b.Ships[me[2]].Plan.Act == Act.Board && b.Ships[me[2]].Plan.Tgt == foe[1], "靠帮"); Ok(b.Ships[me[3]].Plan.Fire == FireP.Hold, "不许开火");
        O(foe[0], SeaCmd.Stop); O(me[3], SeaCmd.Attack, me[0]); SeaField.Run(b, 5); Ok(!b.Ships[foe[0]].Plan.ByPlayer, "指挥不了敌人的船"); Ok(b.Ships[me[3]].Plan.Tgt != me[0], "不能打自己人"); O(0, SeaCmd.Auto, -1, 1); SeaField.Run(b, 5); Ok(me.All(i => !b.Ships[i].Plan.ByPlayer), "全交给副官");
        var w = Mk("xd:w2=xd_u*1,xb:w2", null, 1, true, s => s.Fleets[0].Human = true); if (w.Ships[0].T.Sub) { void S(byte g) => w.Order(new SeaOrder { C = SeaCmd.Dive, Fac = 0, Ship = 0, Tgt = -1, Arg = g }); S(0); SeaField.Run(w, 6); Near(w.Ships[0].Plan.Depth, 0, .1f, "浮上来"); S(1); SeaField.Run(w, 6); Near(w.Ships[0].Plan.Depth, 12, 3, "潜望镜深度"); S(2); SeaField.Run(w, 6); Ok(w.Ships[0].Plan.Depth > 50, "深潜"); }
    }

    // 点了一条只有队友看见的敌船：命令不许被悄悄丢掉，要追过去；没撞角的帆船叫它撞，就当成打；十五分钟够得着又打不动，就收场
    static void Named()
    {
        foreach (var (side, foe, cmd, act) in new[] { ("gb:nap=b74*2", "fr:nap=f74*1", SeaCmd.Attack, Act.Fight), ("gb:nap=b74*2", "fr:nap=f74*1", SeaCmd.Board, Act.Board), ("gb:nap=b74*2", "fr:nap=f74*1", SeaCmd.Ram, Act.Fight), ("xb:w2=xb_tri*2", "xd:w2", SeaCmd.Attack, Act.Fight) })
        {
            var b = Mk($"{side},{foe}", null, 1, true, s => { s.Hour = 1; s.Fleets[0].Human = true; float far = .7f * s.R; Put(s, 0, 0, -far, 0, 90, 2); Put(s, 0, 1, far - 700, 0, 90, 2); for (int i = 0; i < s.Fleets[1].Ships.Count; i++) Put(s, 1, i, far + 300 * i, 0, 90, 2); });   // 半夜，隔得远，队友在它跟前
             var me = b.Ships[0]; int t = b.Fac[1].Ships[0]; float d0 = me.To(b.Ships[t]); bool alone = false, sent = false; float lost = 0;
            for (int i = 0; i < 12000 && !b.Over && me.Fights && b.Ships[t].Fights; i++) { b.Step(); b.Events.Clear(); bool knows = b.Sys.Sense.Knows(me, t, out _); if (!sent && b.Of(0, t).Known != 0 && !knows) { alone = sent = true; b.Order(new SeaOrder { C = cmd, Fac = 0, Ship = 0, Tgt = t }); } else if (!sent && knows && b.T > 60) { sent = true; b.Order(new SeaOrder { C = cmd, Fac = 0, Ship = 0, Tgt = t }); } else if (sent && b.Tick % 20 == 0 && me.Plan.Tgt != t) lost += 2; }
            Ok(sent, $"{side} {cmd}：队里一直没有谁看见它"); Ok(lost < 5, $"{side} {cmd}：点了名的敌船丢了 {lost:0} 秒"); Ok(me.To(b.Ships[t]) < .8f * d0 || !b.Ships[t].Fights, $"{side} {cmd}：没有追过去，开头隔 {d0:0} 米，后来 {me.To(b.Ships[t]):0} 米"); Ok(me.M.Told == act || !me.Plan.ByPlayer && !b.Ships[t].Fights, $"{side} {cmd}：办成了 {me.M.Told}"); Console.WriteLine($"  {side} {cmd}：下令时{(alone ? "只有队友" : "自己也")}看得见，{d0:0} 米追到 {me.To(b.Ships[t]):0} 米");
        }
        // 够得着又一刻钟没伤到谁就收场；够不着的不算
        foreach (var (far, end) in new[] { (900f, true), (5200f, false) })
        {
            var q = Mk("us:in=us_mon*1,cs:in=cs_vir*1", null, 1, true, s => { foreach (var f in s.Fleets) f.Human = true; Put(s, 0, 0, 0, 0, 0, 0); Put(s, 1, 0, far, 0, 0, 0); }); for (int i = 0; i < 2; i++) { q.Order(new SeaOrder { C = SeaCmd.Stop, Fac = (byte)i, Ship = i, Tgt = -1 }); q.Order(new SeaOrder { C = SeaCmd.Fire, Fac = (byte)i, Ship = i, Tgt = -1, Arg = (byte)FireP.Hold }); }
            SeaField.Run(q, 100); q.LastHarm = q.Tick; float t0 = q.T; SeaField.Run(q, 1000); Ok(q.Over == end && (!end || q.Why.Contains("脱离") && q.T - t0 is > 895 and < 915), $"隔 {far} 米一千秒没人伤着：{(q.Over ? $"过了 {q.T - t0:0} 秒收场，{q.Why}" : "还在打")}");
        }
    }

    // 古怪的开局：没风、大风、贴脸、隔得极远、没炮的船、没人的船、一开始就沉了的船、只有潜艇、只有火船、八方各一条：都要打得到收场，不出非数，不出错
    static void Odd()
    {
        var db = SeaDb.Get; string One(Func<ShipType, bool> f) { foreach (var n in db.Navies) foreach (var t in db.ShipsOf(n.Nat, n.Era)) if (!t.Scenario && f(t)) return $"{n.Nat}:{n.Era}={t.Key}*2"; return null; }
        string fire = One(t => t.FireShip); var L = new List<(string name, string sides, float sep, Action<SeaSetup> set, Action<SeaBattle> go)>
        {
            ("没风的帆船", "gb:nap=b74*3,fr:nap=f74*3", 0, s => s.Wind = default, null), ("大风", "gb:nap=b74*3,fr:nap=f74*3", 0, s => { s.Wind = new System.Numerics.Vector3(24, 0, 0); s.SwellH = 7; s.SwellL = 160; }, null), ("开场就贴着", "gk:gp=gk_tri*4,pe:gp=pe_tri*4", 60, null, null), ("隔得极远", "wb:ww,wd:ww", 90000, null, null),
            ("没有炮弹的船", "xb:w2=xb_tri*2,xd:w2", 0, null, b => { foreach (int i in b.Fac[0].Ships) foreach (ref var m in b.Ships[i].Mounts) m.Left = 0; }), ("只有火船", fire == null ? null : fire + ",fr:nap=f74*2", 0, null, null), ("只有潜艇", "xd:w2=xd_u*2,gk:gp=gk_tri*3", 0, null, null), ("潜艇对潜艇", "xd:w2=xd_u*2,xb:w2=xb_t*2", 0, null, null),
            ("没人的船", "gb:nap=b74*3,fr:nap=f74*3", 0, null, b => { foreach (var s in b.Ships) if (s.Id % 2 == 0) s.Men.Fit = 0; }), ("一开始就沉了几条", "gb:nap=b74*3,fr:nap=f74*3", 0, null, b => { b.Ships[0].S = SState.Sunk; b.Ships[4].S = SState.Struck; }), ("一方一开始就没船", "gb:nap=b74*2,fr:nap=f74*2", 0, null, b => { foreach (int i in b.Fac[1].Ships) b.Ships[i].S = SState.Sunk; }),
            ("八方各一条", "bz_:x", 0, null, null), ("四队八方混代", "eg:bz/1,gk:gp/2,ca:rr/3,vk:em/4,gb:nap/1,us:in/2,xb:w2/3,za:c8/4", 0, null, null), ("半夜大雾", "xu:w2,xj:w2", 0, s => { s.Hour = 0; s.Vis = 600; }, null),
        };
        string[] eight = ["bz", "gp", "hm", "nap", "in", "bx", "w2", "c8"]; for (int i = 0; i < L.Count; i++) if (L[i].sides == "bz_:x") L[i] = (L[i].name, string.Join(",", eight.Select((e, k) => { string n = SeaField.Nat(e, k); return $"{n}:{e}={db.ShipsOf(n, e).First(t => !t.Scenario && !t.Fixed && t.Cost > 0).Key}*1"; })), 0, null, null);
        var say = new string[L.Count]; Parallel.For(0, L.Count, new ParallelOptions { MaxDegreeOfParallelism = 5 }, i =>
        {
            var q = L[i]; if (q.sides == null) { say[i] = "没有这种船"; return; } try
            {
                var b = Mk(q.sides, null, 3, true, q.set, q.sep); q.go?.Invoke(b); while (!b.Over && b.T < 7300) { b.Step(); b.Events.Clear(); if (b.Tick % 100 == 0) foreach (var s in b.Ships) if (!float.IsFinite(s.P.X + s.P.Z + s.P.Dir + s.Plan.Dir + s.Plan.Speed + s.F.Flood + s.Str)) { say[i] = $"{b.T:0} 秒 {s.Name} 出了非数"; return; } } say[i] = b.Over && b.Why != null ? "" : "打不完"; lock (L) Console.WriteLine($"  {q.name}（{q.sides}）：{b.T:0} 秒，{b.Why}　{string.Join(" ", b.Ships.Where(s => !s.Fights).Take(12).GroupBy(s => $"{s.T.Key} {s.S} {s.F.Why}").Select(g => $"{g.Key}×{g.Count()}"))}");
            }
            catch (Exception e) { say[i] = e.GetType().Name + "：" + e.Message + " @" + e.StackTrace?.Split('\n').FirstOrDefault(x => x.Contains(".cs"))?.Trim(); }
        }); for (int i = 0; i < L.Count; i++) Ok(say[i] == "", $"{L[i].name}（{L[i].sides}）：{say[i]}");
    }

    // 开场一分钟里，每条能打的船都有目标，或者正往哪边走
    static void Busy()
    {
        int all = 0, idle = 0; foreach (var e in GameDb.Get.SeaEras)
        {
            string era = e.Key; var b = Mk($"{SeaField.Nat(era, 0)}:{era},{SeaField.Nat(era, 1)}:{era}", null, 2); var ok = new bool[b.Ships.Length]; SeaField.Run(b, 60, q => { foreach (var s in q.Ships) if (!s.Fights || s.Plan.Tgt >= 0 || MathF.Abs(s.Way.V) > .15f * s.M.Quick || s.T.Sub || s.T.Fixed) ok[s.Id] = true; }, 10); for (int i = 0; i < ok.Length; i++) { all++; if (!ok[i]) { idle++; if (idle < 8) Console.WriteLine($"  {era} {b.Ships[i].Name}（{b.Ships[i].T.Key}）一分钟没目标也没动"); } }
        } Ok(idle == 0, $"{all} 条船里 {idle} 条一分钟没目标也没动");
    }

    // 八方二百条船：指挥每步花多久、分不分配内存
    static void Speed()
    {
        foreach (string eras in new[] { "gp,hm,nap,in,bx,ww,w2,c8", "nap", "w2" })
        {
            var b = Mk(SeaField.Big(8, 200, eras.Split(','))); SeaField.Run(b, 240); var m = b.Sys.Mind; var o = new SeaOut(); var sw = new Stopwatch(); long bytes = 0; int n = 0; var ts = new List<float>(400); for (int i = 0; i < 400 && !b.Over; i++) { b.Step(); b.Events.Clear(); long g = GC.GetAllocatedBytesForCurrentThread(); sw.Start(); m.Begin(); foreach (var s in b.Ships) if (s.Alive) m.Think(s, o); sw.Stop(); ts.Add((float)sw.Elapsed.TotalMilliseconds); sw.Reset(); bytes += GC.GetAllocatedBytesForCurrentThread() - g; n++; }
            ts.Sort(); float ms = ts.Count == 0 ? 0 : ts.Take(ts.Count * 19 / 20).Average(); Console.WriteLine($"  {eras}：{b.Ships.Length} 条，每步 {ms:0.000} 毫秒（一条线程，去掉最慢的二十分之一），最慢一步 {(ts.Count > 0 ? ts[^1] : 0):0.00}，分配 {bytes} 字节"); Ok(ms <= .15f * 1.6f || n == 0, $"{eras} 指挥每步 {ms:0.000} 毫秒"); Ok(bytes == 0, $"{eras} 指挥每步分配内存 {bytes}");
        }
    }

    // 串行并行一样，重放一样
    static void Same()
    {
        foreach (var (sides, sec) in new[] { ("gk:gp,pe:gp", 500f), ("gb:nap,fr:nap,am:nap", 600f), ("wb:ww/1,wd:ww/2,wf:ww/1", 300f), ("za:c8,gk:gp,xj:w2,qg:bx,cu:ia", 300f) }) { ulong x = SeaField.Hashes(Mk(sides, null, 5, true), sec), y = SeaField.Hashes(Mk(sides, null, 5, false), sec); Ok(x == y, $"{sides} 串行 {x:x} 并行 {y:x}"); }
        var t = new SeaSkirmish.Options { Scenario = "trafalgar", Seed = 4 }; Ok(SeaField.Hashes(new SeaBattle(SeaSkirmish.Build(t), true), 2400) == SeaField.Hashes(new SeaBattle(SeaSkirmish.Build(t), false), 2400), "特拉法加串行并行不一样");
    }

    // 胜负：组队、名次、只剩一队就收场
    static void Ends()
    {
        var b = Mk("gb:nap/1=b74*5,am:nap/2=am_slp*1,ep:nap/3=ep_74*1", "nap_6", 2); int outs = 0; while (!b.Over && b.T < 7400) { b.Step(); outs += b.Events.Count(e => e.T == EvT.SideOut); b.Events.Clear(); } Ok(b.Over, "三队混战要收场"); Ok(b.Fac.All(f => f.Place is >= 1 and <= 3), "每方都有名次 " + string.Join("/", b.Fac.Select(f => f.Place))); Ok(b.Winner < 0 || b.Fac.First(f => f.Team == b.Winner).Place == 1, "赢的那一方第一"); Ok(outs == b.Fac.Count(f => f.Out), "退出只报一回");
        var c = Mk("gb:nap/1=b74*3,fr:nap/2=f74*1,am:nap/1=am_slp*2", "nap_6", 2); while (!c.Over && c.T < 7400) { c.Step(); c.Events.Clear(); } Ok(c.Over && c.Teams == 2, "二对一要收场"); if (c.Winner >= 0) Ok(c.Fac.Where(f => f.Team == c.Winner).All(f => f.Place == 1), "赢的一队里每方都是第一");
        foreach (string e in new[] { "bz", "nap", "w2", "c8" }) { var o = SeaField.Opt($"{SeaField.Nat(e, 0)}:{e},{SeaField.Nat(e, 1)}:{e}", null, 9, 10); var d = new SeaBattle(SeaSkirmish.Build(o), true); while (!d.Over && d.T < 700) { d.Step(); d.Events.Clear(); } Ok(d.Over && d.T <= 601, $"{e} 十分钟时限到 {d.T:0} 秒"); }
    }

    // 特拉法加：六十九条船，站位照当年，打得完，联合舰队大败、英国不丢几条
    static void Trafalgar()
    {
        var s = SeaSkirmish.Build(new SeaSkirmish.Options { Scenario = "trafalgar", Seed = 1, Sides = { new SeaSkirmish.Side { Nation = "fr", Era = "nap", Human = false }, new SeaSkirmish.Side { Nation = "gb", Era = "nap" } } }); Ok(s.Fleets[0].Nation == "fr" && s.Fleets[1].Nation == "gb", "玩家选了法国就把法国放前面"); Eq(s.Fleets[0].Ships.Count, 38, "联合舰队几条"); Eq(s.Fleets[1].Ships.Count, 31, "英国几条"); Ok(s.Fleets.All(f => f.Ships.Select(u => u.Name).Distinct().Count() == f.Ships.Count), "同一方不重名"); var sea = SeaMap.Get(SeaDb.Get.Map[s.Map], s.R); foreach (var u in s.Fleets.SelectMany(f => f.Ships)) Ok(sea.Depth(u.X, u.Z) > 1.5f * SeaDb.Get.Ship[u.Type].Dr + 1, u.Name + " 摆得太浅"); Ok(MathF.Abs(s.Hour - 11.75f) < .01f && MathF.Abs(s.Limit - 18900) < 1, "11:45 到 17:00");
        var R = new (float t, int gb, int fr, string why)[4]; Parallel.For(0, 4, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { var b = new SeaBattle(SeaSkirmish.Build(new SeaSkirmish.Options { Scenario = "trafalgar", Seed = (uint)i + 1 }), true); while (!b.Over && b.T < 19000) { b.Step(); b.Events.Clear(); } int Lost(int f) => b.Fac[f].Ships.Count(k => b.Ships[k].H.Mounts.Length > 50 && (b.Ships[k].S is not (SState.Ok or SState.Fled) || b.Ships[k].Own != f)); R[i] = (b.T, Lost(0), Lost(1), b.Why); });
        foreach (var r in R) { Console.WriteLine($"  {r.t:0} 秒　英国失去 {r.gb}　联合舰队失去 {r.fr}（当年 18）　{r.why}"); Ok(r.why != null && r.t < 18950, "特拉法加要收场"); Ok(r.fr >= 9 && r.fr > 2 * r.gb, $"特拉法加 英国失去 {r.gb}，联合舰队失去 {r.fr}"); }
    }
}
