using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// setuptest rules：部队不会动、不会打，由剧本搬来搬去、扣人数，看占点、读秒、胜负、名次、战果对不对
static class SetupRules
{
    sealed class Still(Battle b, Unit u) : Brain(b, u) { public int Orders; public override void Deploy() { } public override bool Cmd(in Order o) { Orders++; return true; } public override void Think() { } }
    static Action<bool, string> Ok;

    // 一方写成 国家:年代[:a][/队]，a 是进攻方
    static Skirmish.Options Opt(string map, Rule rule, float min, params string[] sides) { var o = new Skirmish.Options { Map = Skirmish.Map(map), Seed = 5, Rule = rule, Minutes = min }; foreach (var s in sides) { var q = s.Split('/'); var p = q[0].Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Funds = 4000, Attacker = rule == Rule.Hold && p.Length > 2, Team = q.Length > 1 ? int.Parse(q[1]) : -1 }); } return o; }
    static Battle Make(Skirmish.Options o) { var b = new Battle(Skirmish.Build(o)) { Serial = true }; b.Systems.Clear(); foreach (var f in b.Fac) f.Cmd = null; foreach (var u in b.Units) { u.Brain = new Still(b, u); if (u.Cls == Cls.Air) Go(b, u, u.X, u.Z); } b.Events.Clear(); return b; }
    static void Go(Battle b, Unit u, float x, float z) { float dx = x - u.X, dz = z - u.Z; u.X = x; u.Z = z; for (int i = u.O; i < u.O + u.N0; i++) { b.M.X[i] += dx; b.M.Z[i] += dz; } }
    static void Away(Battle b) { foreach (var u in b.Units) { var f = b.Fac[u.Fac]; float a = f.I * .7f; Go(b, u, MathF.Sin(a) * 560, MathF.Cos(a) * 560); } }          // 都搬到边上去
    static List<Ev> Run(Battle b, float s) { var E = new List<Ev>(); int n = (int)MathF.Round(s * C.HZ); for (int i = 0; i < n && !b.Over; i++) { b.Step(); E.AddRange(b.Events); b.Events.Clear(); } return E; }
    static void Kill(Battle b, Unit u, int n, int byUnit) { for (int i = u.O; i < u.O + u.N0 && n > 0; i++) if (b.M.Alive[i] == 1) { b.Hurt(i, Outcome.Dead, Cause.Bullet, -1, byUnit, byUnit < 0 ? (byte)255 : b.Units[byUnit].Fac, 0, 0); n--; } }
    static Unit[] Foot(Battle b, int f) => b.Fac[f].Units.Where(u => u.Cls == Cls.Inf && u.Form != Form.Garrison).ToArray();
    static Unit[] FootOf(Battle b, Func<Faction, bool> q) => b.Fac.Where(q).SelectMany(f => Foot(b, f.I)).ToArray();
    // 先扣掉整辆车也不会低于目标的部分，剩下的用步兵逐人扣，避免两方都留两成时相差一整辆车。
    static void Cut(Battle b, int f, float left)
    {
        var F = b.Fac[f]; int by = b.Units.First(u => u.Cls != Cls.Gen && b.Foe((byte)f, u.Fac)).Id; float S() => b.Strength(F) / F.Str0;
        foreach (var u in F.Units) if (u.Veh is { Dead: false } v && S() - u.Cost * (.4f + .6f * v.Hp) / F.Str0 >= left) { v.Dead = true; Kill(b, u, u.N, by); }
        bool any = true; while (any && S() > left) { any = false; foreach (var u in F.Units) if (u.Cls is not (Cls.Gen or Cls.Air) && u.Veh == null && u.N > 0 && S() > left) { Kill(b, u, 1, by); any = true; } }
        foreach (var u in F.Units) if (u.Veh != null && !u.Veh.Dead && S() > left) { u.Veh.Dead = true; Kill(b, u, u.N, by); }
    }

    public static void Run(Action<bool, string> ok)
    {
        Ok = ok; Console.WriteLine("  胜负："); (string n, string a, string d, string map, float lineA, float lineD)[] T = [("古对古", "fr:nap:a", "gb:nap", "利尼", .34f, .34f), ("今对今", "xb:w2:a", "xd:w2", "维莱博卡日", .30f, .30f), ("古攻今", "ro:rr:a", "xd:w2", "高加米拉", .34f, .30f), ("今攻古", "za:c8:a", "eg:bz", "卡迭石", .30f, .34f)];
        foreach (var t in T)
        {
            string map = t.map; Take(t.n, Opt(map, Rule.Hold, 20, t.a, t.d)); Lines(t.n, Opt(map, Rule.Meet, 20, t.a, t.d), t.lineA, t.lineD); Clock(t.n, Opt(map, Rule.Hold, 1, t.a, t.d), Opt(map, Rule.Meet, 1, t.a, t.d));
        }
        Take("2 对 2", Opt("高加米拉", Rule.Hold, 20, "ro:rr:a/1", "xd:w2/2", "fr:nap:a/1", "gb:nap/2")); Take("1 攻 3", Opt("利尼", Rule.Hold, 20, "za:c8:a/1", "gb:nap/2", "ro:rr/2", "eg:bz/2")); Pairs(); Five(); Center(); Yard(); Middle(); Tallies(); Quiet(); Asks();
    }

    // 攻方占点：20 秒占下，守 60 秒赢；守方回来就停表；守方夺回去清零。几家一队的，各家的人合在一起算
    static void Take(string n, Skirmish.Options o)
    {
        var b = Make(o); var g = b.Goals[0]; Away(b); var A = FootOf(b, f => !b.Defends(f)); A = A.Where((_, i) => i % 2 == 0).ToArray(); var D = FootOf(b, b.Defends); bool own0 = b.Defends(b.Fac[g.Owner]); foreach (var u in A) Go(b, u, g.X, g.Z); bool Def() => b.Defends(b.Fac[g.Owner]);
        var e = Run(b, 19); bool early = Def(); float cap = g.Cap; e.AddRange(Run(b, 2)); bool took = !Def(); var c = e.Find(x => x.T == EvT.Capture); bool ev = c.T == EvT.Capture && !b.Defends(b.Fac[c.Fac]) && c.F == 60 && c.S == g.Name; Run(b, 20); float h = g.Hold; foreach (var u in D) Go(b, u, g.X + 8, g.Z); var e2 = Run(b, 10); float h2 = g.Hold; bool con = g.Contested && !Def() && e2.Any(x => x.T == EvT.Goal && x.B == 2);
        foreach (var u in D) Go(b, u, 500, 560); Run(b, 60); bool win = b.Over && b.Winner >= 0 && !b.Defends(b.Fac[b.Winner]); float t = b.T; Ok(own0 && early && took && ev && MathF.Abs(h - 20) <= 2 && MathF.Abs(h2 - h) <= 1 && con && win, $"{n}：站了 19 秒占到 {cap * 100:f0}%，21 秒占下 {took}，守 20 秒记 {h}，守方到场停表 {h2}（争夺 {con}），第 {t:f0} 秒攻方赢：{b.Why}");
        b = Make(o); g = b.Goals[0]; Away(b); foreach (var u in FootOf(b, f => !b.Defends(f))) Go(b, u, g.X, g.Z); Run(b, 40); foreach (var u in FootOf(b, f => !b.Defends(f))) Go(b, u, -500, -560); foreach (var u in FootOf(b, b.Defends)) Go(b, u, g.X, g.Z); float hh = g.Hold; Run(b, 25); Ok(hh > 10 && Def() && g.Hold == 0 && !b.Over, $"{n}：守方夺回去，读秒 {hh} → {g.Hold}");
    }
    // 垮掉的底线按自己的年代；两边都垮
    static void Lines(string n, Skirmish.Options o, float la, float lb)
    {
        var r = new List<string>(); bool ok = true; for (int f = 0; f < 2; f++) { float l = f == 0 ? la : lb; var b = Make(o); Cut(b, f, l + .03f); Run(b, 1); bool up = !b.Over; float s = b.Fac[f].Str; Cut(b, f, l - .005f); var e = Run(b, 1); ok &= up && b.Over && b.Winner == 1 - f && b.Fac[f].Out && !b.Fac[1 - f].Out && b.PlaceOf(f) == 2 && b.PlaceOf(1 - f) == 1 && e.Any(x => x.T == EvT.Over && x.A == 1 - f && x.S == b.Why); r.Add($"剩 {s * 100:f1}% 还撑着，剩 {b.Fac[f].Str * 100:f1}% {b.Why}"); }
        var q = Make(o); Cut(q, 0, .2f); Cut(q, 1, .2f); Run(q, 1); ok &= q.Over && q.Winner == -1 && q.PlaceOf(0) == 1 && q.PlaceOf(1) == 1; r.Add(q.Why); q = Make(o); Cut(q, 0, .25f); Cut(q, 1, .1f); Run(q, 1); ok &= q.Over && q.Winner == 0 && !q.Fac[0].Out && q.PlaceOf(1) == 2; r.Add(q.Why); Ok(ok, $"{n}：{string.Join("；", r)}");
    }
    // 到时间：有据点守方赢；没有据点看谁剩得多，差不多就平
    static void Clock(string n, Skirmish.Options hold, Skirmish.Options meet)
    {
        var b = Make(hold); Run(b, 65); bool ok = b.Over && b.Defends(b.Fac[b.Winner]) && MathF.Abs(b.T - 60) < .1f; var r = new List<string> { b.Why }; b = Make(meet); Run(b, 65); ok &= b.Over && b.Winner == -1; r.Add(b.Why); b = Make(meet); Cut(b, 0, .8f); Run(b, 65); ok &= b.Over && b.Winner == 1; r.Add(b.Why); Ok(ok, $"{n}：{string.Join("；", r)}");
    }
    // 2 对 2：一家垮了仗还在打，两家都垮才算输；到时间比的是两家的平均
    static void Pairs()
    {
        string[] s = ["ro:rr/3", "xd:w2/5", "fr:nap/3", "za:c8/5"]; var b = Make(Opt("高加米拉", Rule.Brawl, 20, s)); bool two = b.Setup.Rule == Rule.Meet && b.Teams == 2 && !b.Brawl && b.Fac[0].Team == b.Fac[2].Team && b.Fac[0].HomeZ > 0 && b.Fac[2].HomeZ > 0 && b.Fac[1].HomeZ < 0; Cut(b, 0, .3f); var e = Run(b, 3); bool one = b.Fac[0].Out && !b.Over && e.Any(x => x.T == EvT.SideOut && x.A == 0) && b.Fac[0].Units.All(u => u.State == UState.Gone || u.Morale <= -20) && b.Fac[2].Units.All(u => u.State == UState.Gone || u.Morale > 0); float m = b.TeamStr(b.Fac[0].Team); Cut(b, 2, .33f); e = Run(b, 1);
        bool end = b.Over && b.Fac[b.Winner].Team == b.Fac[1].Team && b.PlaceOf(0) == 2 && b.PlaceOf(2) == 2 && b.PlaceOf(1) == 1 && b.PlaceOf(3) == 1; Ok(two && one && end, $"2 对 2：{b.Fac[0].Name}先垮，仗还在打（这一队平均还剩 {m * 100:f0}%），{b.Fac[2].Name}也垮了才结束：{b.Why}；赢的是{b.TeamName(b.Fac[b.Winner].Team)}");
        b = Make(Opt("高加米拉", Rule.Meet, 1, s)); Cut(b, 0, .5f); Cut(b, 1, .86f); Cut(b, 3, .86f); Run(b, 61); bool avg = b.Over && b.Winner is 1 or 3; string w = b.Why; b = Make(Opt("高加米拉", Rule.Meet, 1, s)); Cut(b, 0, .3f); Cut(b, 2, .9f); Cut(b, 1, .55f); Cut(b, 3, .5f); Run(b, 61); Ok(avg && b.Over && b.Winner == 2 && b.Fac[0].Out && !b.Fac[2].Out, $"2 对 2 到时间：（50%、100%）对（86%、86%）：{w}；（30% 已垮、90%）对（55%、50%）：{b.Why}");
    }
    // 五队六家：一家一家垮，名次、最后一队赢、同一秒一起垮、到时间
    static void Five()
    {
        string[] s = ["fr:nap/1", "ro:rr", "gb:nap/1", "xd:w2", "eg:bz", "za:c8"]; var o = Opt("利尼", Rule.Meet, 20, s); var b = Make(o); bool ok = b.Setup.Rule == Rule.Brawl && b.Brawl && b.Teams == 5 && b.Goals[0].K == GoalK.Point; var r = new List<string>(); void Down(int f, bool team, int place) { Cut(b, f, .28f); var e = Run(b, 2); bool q = b.Fac[f].Out && e.Any(x => x.T == EvT.SideOut && x.A == f) && b.PlaceOf(f) == (team ? place : 0) && !b.Over; if (!q) ok = false; r.Add($"{b.Fac[f].Name}{(team ? $"第 {b.PlaceOf(f)}" : "垮了，盟友还在")}"); }
        Down(4, true, 5); Down(0, false, 0); Down(3, true, 4); Down(2, true, 3); Cut(b, 1, .5f); Cut(b, 5, .25f); Run(b, 1); int[] pl = Enumerable.Range(0, 6).Select(b.PlaceOf).ToArray(); ok &= b.Over && b.Winner == 1 && pl.SequenceEqual([3, 1, 3, 4, 5, 2]); var R = b.Report(); ok &= R.Teams.Length == 5 && R.Teams[0].Place == 1 && R.Teams[0].Team == b.Fac[1].Team && R.Teams[2].Sides.Length == 2 && R.Teams.Select(t => t.Place).SequenceEqual([1, 2, 3, 4, 5]) && R.Sides[4].OutAt > 0 && R.Sides[1].OutAt < 0; Ok(ok, $"五队：{string.Join("；", r)}；{b.Why}；战报里的名次 {string.Join("、", R.Teams.Select(t => $"{t.Place} {t.Name}"))}");
        b = Make(o); Cut(b, 4, .2f); Run(b, 5); for (int f = 0; f < 6; f++) if (f != 4) Cut(b, f, f == 1 ? .2f : .05f); Run(b, 1); bool all = b.Over && b.Winner == 1 && b.PlaceOf(1) == 1 && b.PlaceOf(4) == 5 && !b.Fac[1].Out; string w1 = b.Why; b = Make(Opt("利尼", Rule.Meet, 1, s)); Cut(b, 4, .2f); Cut(b, 0, .6f); Cut(b, 2, .6f); Cut(b, 1, .7f); Cut(b, 3, .9f); Cut(b, 5, .5f); Run(b, 61); bool time = b.Over && b.Winner == 3 && Enumerable.Range(0, 6).Select(b.PlaceOf).SequenceEqual([3, 2, 3, 1, 5, 4]); string w2 = b.Why;
        b = Make(Opt("利尼", Rule.Meet, 1, s)); Cut(b, 4, .2f); Cut(b, 0, .6f); Run(b, 61); bool tie = b.Over && b.Winner == -1 && b.PlaceOf(1) == 1 && b.PlaceOf(3) == 1 && b.PlaceOf(5) == 1 && b.PlaceOf(0) == 4 && b.PlaceOf(4) == 5; Ok(all && time && tie, $"五队：四队同一秒一起垮，{w1}；到时间，{w2}；三队一样多，{b.Why}（名次 {string.Join(" ", Enumerable.Range(0, 6).Select(b.PlaceOf))}）");
    }
    // 三队以上抢正中央：分量按占自己家底的几成算；要比其余加起来多 1.7 倍；占下以后守满 90 秒；压不住停表，走了倒退
    static void Center()
    {
        var b = Make(Opt("利尼", Rule.Meet, 20, "fr:nap", "ro:rr", "xd:w2", "eg:bz")); var g = b.Goals[0]; Away(b); void Send(int f, bool on, float share = 1) { float s = 0; foreach (var u in b.Fac[f].Units) if (u.Cls is not (Cls.Gen or Cls.Air)) { bool go = on && s < share * b.Fac[f].Str0; if (go) s += u.Cost; float a = f * .7f; Go(b, u, go ? g.X : MathF.Sin(a) * 560, go ? g.Z : MathF.Cos(a) * 560); } }
        Send(2, true, .5f); Run(b, 21); bool took = g.Owner == 2; float w2 = g.Have[2]; Run(b, 30); float h1 = g.Hold; Send(0, true, .25f); Send(1, true, .25f); var e = Run(b, 10); float h2 = g.Hold; bool con = g.Contested && e.Any(x => x.T == EvT.Goal && x.B == 2); Send(0, false); Send(1, false); Send(2, false); Run(b, 10); float h3 = g.Hold; Send(2, true, .5f); Run(b, 95); bool win = b.Over && b.Winner == 2; Ok(took && con && MathF.Abs(h1 - 30) < 3 && MathF.Abs(h2 - h1) <= 1 && MathF.Abs(h2 - h3 - 10) <= 1 && win, $"四家抢{g.Name}（{g.X:f0},{g.Z:f0}）：{b.Fac[2].Name}来了家底的 {w2 * 100:f0}%，占下 {took}，守 30 秒记 {h1}；两家各来两成半，停表 {h2}；都走了 10 秒退到 {h3}；第 {b.T:f0} 秒 {b.Why}");
        b = Make(Opt("利尼", Rule.Meet, 20, "fr:nap", "ro:rr", "xd:w2", "eg:bz")); g = b.Goals[0]; Away(b); Send(2, true, .5f); Run(b, 60); float h = g.Hold; Send(2, false); Send(3, true, 1); Run(b, 22); bool other = g.Owner == 3 && g.Hold < 4; Cut(b, 3, .2f); Run(b, 2); Ok(h > 30 && other && g.Owner == -1 && b.Fac[3].Out && !b.Over, $"换了一家占下，读秒从 {h} 重来；占着的那家垮了，据点又没人占");
        int d = 0, wet = 0; float far = 0; foreach (var m in Skirmish.Maps) { var W = Skirmish.Field.Of(m.Path); var q = Skirmish.Middle(W); far = MathF.Max(far, M0.Hyp(q.X, q.Z)); if (q.Name == "战场中央") d++; if (q.Fort < 0 && q.Name is not ("桥" or "渡口" or "村子") && W.Bad(q.X, q.Z) != 0) wet++; } Ok(far < 170 && wet == 0, $"127 张图的中央据点：{127 - d} 张落在院子、桥、村子上，离正中心最远 {far:f0} 米，立在水里的 {wet} 张");
    }
    // 院子：开战时进驻的队伍算守着；打光了换人进去就易主
    static void Yard()
    {
        var m = Skirmish.Maps.First(m => { var D = LandData.Load(m.Path); return D.Forts.Length > 0 && Skirmish.PointOf(D, 1).Fort >= 0; }); int done = 0; foreach (var (a, d) in new[] { ("fr:nap:a", "gb:nap"), ("ro:rr:a", "xd:w2"), ("za:c8:a", "eg:bz") })
        {
            var b = Make(Opt(m.Id, Rule.Hold, 20, a, d)); var g = b.Goals[0]; Run(b, 1); var u = g.Unit >= 0 ? b.Units[g.Unit] : null; bool in0 = u != null && b.Defends(b.Fac[u.Fac]) && u.Form == Form.Garrison; if (u == null) { Ok(false, $"{m.Id} {a} 对 {d}：没有队伍进驻"); continue; } foreach (var x in b.Units) if (x != u) Go(b, x, x.Fac == 0 ? 500 : -500, x.Fac == 0 ? 560 : -560); Kill(b, u, u.N, Foot(b, 0)[0].Id); Run(b, 1); bool still = g.Owner == 1; var v = Foot(b, 0)[0]; Go(b, v, g.X, g.Z); v.Form = Form.Garrison; var e = Run(b, 2); bool took = g.Owner == 0 && g.Unit == v.Id && e.Any(x => x.T == EvT.Capture && x.Fac == 0); if (in0 && still && took) done++; else Ok(false, $"{m.Id} {a} 对 {d}：开头进驻 {in0}，打光后 {still}，换人进驻立刻占下 {took}");
        }
        Ok(done == 3, $"{m.Id}的院子：开战就有人守，打光以后换一支进去立刻易主，{done}/3");
        var c = Make(Opt(m.Id, Rule.Hold, 20, "fr:nap:a/1", "gb:nap/2", "ro:rr/2", "eg:bz/2")); int gar = c.Units.Count(u => u.Form == Form.Garrison), at = c.Units.FindIndex(u => u.Form == Form.Garrison); Ok(gar == 1 && c.Defends(c.Fac[c.Units[at].Fac]), $"{m.Id} 1 攻 3：守方三家里只有离院子最近的{c.Fac[c.Units[at].Fac].Name}派兵进驻");
    }
    // 遭遇战当中的桥、村子、院子：占得住，不直接决定胜负
    static void Middle()
    {
        var c = new int[4]; int maps = 0; foreach (var m in Skirmish.Maps) { var b0 = new BattleSetup { MapFile = m.Path, Rule = Rule.Meet }; for (int i = 0; i < 2; i++) b0.Factions.Add(new FactionSetup { Nation = i == 0 ? "fr" : "gb", Era = "nap" }); if (m.I % 4 != 0) continue; var b = new Battle(b0); maps++; foreach (var g in b.Goals) c[(int)g.K]++; }
        var q = Make(Opt(Skirmish.Maps.First(m => LandData.Load(m.Path).Bridges.Any(b => MathF.Abs(b.Nz) > .6f && MathF.Abs(b.Z) < 120 && MathF.Abs(b.X) < 200)).Id, Rule.Meet, 20, "fr:nap", "xd:w2")); var x = q.Goals.First(g => g.K == GoalK.Cross); Away(q); foreach (var u in Foot(q, 1)) Go(q, u, x.X, x.Z); var e = Run(q, 22); Ok(x.Owner == 1 && !q.Over && e.Any(v => v.T == EvT.Goal && v.B == 1), $"遭遇战：{q.Setup.Title}的{x.Name}被{q.Fac[1].Name}占下，仗还在打。抽查 {maps} 张图，院子 {c[1]}、桥和渡口 {c[2]}、村子 {c[3]}");
    }
    // 战果记账
    static void Tallies()
    {
        var b = Make(Opt(Skirmish.Maps[7].Id, Rule.Meet, 20, "fr:nap", "xd:w2")); var a = Foot(b, 0)[0]; var d = Foot(b, 1)[0]; Kill(b, d, 5, a.Id); Kill(b, a, 40, d.Id); Kill(b, a, 3, a.Id); Run(b, 11); var r = b.Report(); var A = r.Sides[0]; var D = r.Sides[1]; Ok(A.Lost == 43 && D.Lost == 5 && A.Kills == 5 && D.Kills == 40 && A.Own == 3 && D.Best[0].Id == d.Id && D.Best[0].Kills == 40 && A.Best[0].Kills == 5 && A.Causes.Sum() == 43 && A.Course.Length == 3 && A.Course[0] == 1 && A.Course[2] < 1 && A.Men == b.Fac[0].Units.Where(u => u.Cls is not (Cls.Veh or Cls.Air)).Sum(u => u.N0),
            $"战果：{A.Name}投入 {A.Men} 人，倒下 {A.Lost}（误伤 {A.Own}），损失价值 {A.CostLost:f0}/{A.Cost:f0}；{D.Name}最好的是{D.Best[0].Name}，打倒 {D.Best[0].Kills}"); Snap s = new(); s.Take(b); Ok(s.Goals.Length == b.Goals.Count && s.Str[0] < 1, $"快照里有 {s.Goals.Length} 处目标，战斗力 {s.Str[0] * 100:f1}% 对 {s.Str[1] * 100:f1}%");
        b = Make(Opt("利尼", Rule.Meet, 20, "fr:nap/1", "ro:rr/2", "gb:nap/1")); a = Foot(b, 0)[0]; d = Foot(b, 2)[0]; var c = Foot(b, 1)[0]; Kill(b, d, 7, a.Id); Kill(b, c, 9, a.Id); r = b.Report(); Ok(b.Fac[0].Kills == 9 && r.Sides[0].Kills == 9 && r.Sides[0].Own == 7 && r.Teams.First(t => t.Team == b.Fac[0].Team).Kills == 9 && r.Teams.First(t => t.Team == b.Fac[0].Team).Lost == 7, $"打倒盟友不算战果：打倒敌人 {r.Sides[0].Kills}，误伤 {r.Sides[0].Own}");
    }
    // 没有主将的试验场不判胜负
    static void Quiet() { var s = new BattleSetup { MapFile = Skirmish.Maps[0].Path }; for (int i = 0; i < 2; i++) { s.Factions.Add(new FactionSetup { Nation = i == 0 ? "fr" : "gb", Era = "nap" }); s.Factions[i].Units.Add(new UnitSetup { Kind = "fr_line", Men = 40, X = 0, Z = i == 0 ? 400 : -400 }); } var b = new Battle(s) { Serial = true }; Kill(b, b.Units[0], 40, 1); Run(b, 2); Ok(!b.Over && b.Fac[0].Str == 0, "没有主将的单挑场子不判胜负"); }

    // 给界面的查询：每个年代、国家、方子买出来的都合规矩；手摆时哪些地方不行
    static void Asks()
    {
        int n = 0, bad = 0, eras = 0; foreach (var e in Skirmish.Eras) { eras++; foreach (var a in Skirmish.Nations(e.Key)) foreach (var p in Skirmish.Presets(a.Key)) { var x = Skirmish.Eras[(eras * 7 + n) % Skirmish.Eras.Length]; var o = new Skirmish.Options { Map = Skirmish.Maps[n % 127] }; o.Sides.Add(new Skirmish.Side { Nation = a.Key, Era = e.Key, Preset = p.key }); o.Sides.Add(new Skirmish.Side { Nation = Skirmish.DefaultPair(x.Key).b, Era = x.Key }); o.Sides.Add(new Skirmish.Side { Nation = Skirmish.DefaultPair(e.Key).a, Era = e.Key }); var s = o.Sides[0]; s.Army = Skirmish.Fill(s, o.Sides, (uint)n); n++; if (Skirmish.WrongArmy(s, o.Sides) is { } w) { bad++; Console.WriteLine($"   {e.Key} {a.Key} {p.key}：{w}"); } } }
        Ok(bad == 0 && eras == 20 && Skirmish.Maps.All(m => Skirmish.Battles(m).Any()), $"{eras} 个年代、每国每个方子，对手有同年代也有别的年代，共买 {n} 支军队，不合规矩的 {bad} 支；每张图都有名仗");
        var q = Opt("奇佩瓦", Rule.Meet, 20, "fr:nap", "xd:w2", "gb:nap", "ro:rr"); var b = Skirmish.Build(q); var W = Skirmish.Field.Of(b.MapFile, b.Wide); var F = b.Factions[0]; int k = F.Units.FindIndex(u => GameDb.Get.Kind[u.Kind].Cls == Cls.Inf), k2 = F.Units.FindIndex(k + 1, u => GameDb.Get.Kind[u.Kind].Cls == Cls.Inf); var r = new SortedDictionary<string, int>(); int free = 0; void Ask(float x, float z) { var w = Skirmish.WhyNot(b, 0, k, x, z); if (w == null) free++; else { w = w.StartsWith('和') ? "和别的部队挤在一起" : w; r[w] = r.GetValueOrDefault(w) + 1; } }
        for (float x = -600; x <= 600; x += 8) for (float z = -600; z <= 600; z += 8) Ask(x, z); bool own = Skirmish.WhyNot(b, 0, k, F.Units[k].X, F.Units[k].Z, F.Units[k].Dir) == null, on = Skirmish.WhyNot(b, 0, k, F.Units[k2].X, F.Units[k2].Z)?.StartsWith('和') == true, far = Skirmish.WhyNot(b, 0, k, b.Factions[1].Units[1].X, b.Factions[1].Units[1].Z) == "出了布阵区"; Ok(own && on && far && free > 50 && r.ContainsKey("水太深"), $"手摆一个营：原地可以 {own}，压着友军 {on}，摆到敌人那边 {far}；全图 {free} 处能摆，不能摆的：{string.Join("，", r.Select(p => $"{p.Key} {p.Value}"))}");
        q = Opt("瓦格拉姆", Rule.Meet, 20, "ji:ia", "gk:gp", "ro:rr", "fr:nap", "cu:ia", "pe:gp", "ca:rr", "xd:w2"); int Heads(BattleSetup s, int f) => s.Factions[f].Units.Sum(u => u.Men); int All(BattleSetup s) => s.Factions.SelectMany(x => x.Units).Where(u => GameDb.Get.Kind[u.Kind].Cls is not (Cls.Veh or Cls.Air)).Sum(u => u.Men); foreach (var s in q.Sides) { s.Funds = 10000; s.Size = 1; } var small = Skirmish.Build(q); foreach (var s in q.Sides) s.Size = 3; var big = Skirmish.Build(q); int want = q.Sides.Sum(s => Skirmish.MenOf(big.Factions[q.Sides.IndexOf(s)].Units.Where(u => GameDb.Get.Kind[u.Kind].Cls != Cls.Gen).GroupBy(u => u.Kind).ToDictionary(g => g.Key, g => g.Count()), s.Size)); Ok(want > 13000 && All(big) <= 12100 && All(big) > 10500 && Heads(big, 7) == Heads(small, 7), $"八方各 10000、编队放大三倍，本该 {want} 人，压到 {All(big)} 人，近现代那一家还是 {Heads(big, 7)} 人");
        Skirmish.Side S(int t) => new() { Nation = "fr", Era = "nap", Team = t }; bool thrown = false; try { var o = new Skirmish.Options { Map = Skirmish.Maps[0] }; o.Sides.Add(S(1)); o.Sides.Add(S(1)); Skirmish.Zones(o); } catch (ArgumentException) { thrown = true; } var one = Skirmish.WrongSides([S(-1)]); var nine = Skirmish.WrongSides(Enumerable.Range(0, 9).Select(_ => S(-1)).ToArray()); var same = Skirmish.WrongSides([S(1), S(1)]); Ok(one != null && nine != null && same != null && thrown && Skirmish.WrongSides([S(-1), S(-1)]) == null, $"分队不对时说得出原因：{one}；{nine}；{same}");
    }

    // 替身：朝最近的敌人走，60 米内按人数互相扣人，掉一成人掉一截士气，士气没了就溃散、跑回自家边上。只用来把整场仗走完，数字没有意义
    sealed class Dummy(Battle b, Unit u) : Brain(b, u)
    {
        public override void Deploy() { int w = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(U.N0 * 3))); for (int i = 0; i < U.N0; i++) U.Spot((i % w - (w - 1) / 2f) * .9f, -(i / w) * 1.2f, out B.M.X[U.O + i], out B.M.Z[U.O + i]); }
        public override bool Cmd(in Order o) => true;
        void Step(float x, float z, float v) { float dx = x - U.X, dz = z - U.Z, d = MathF.Max(.01f, M0.Hyp(dx, dz)), s = MathF.Min(v * C.DT, d) / d; Go(B, U, Math.Clamp(U.X + dx * s, -590, 590), Math.Clamp(U.Z + dz * s, -590, 590)); }
        public override void Think()
        {
            var f = B.Fac[U.Fac]; if (U.State == UState.Rout) { Step(f.HomeX, f.HomeZ, 7); if (MathF.Max(MathF.Abs(U.X), MathF.Abs(U.Z)) > 575) U.State = UState.Gone; return; } if (U.State != UState.Ok || U.Cls is Cls.Gen or Cls.Air) return; if (U.Morale <= 0) { U.State = UState.Rout; return; }
            Unit q = null; float bd = 1e9f; foreach (var v in B.Units) if (B.Foe(U, v) && v.State == UState.Ok && v.N > 0 && v.Cls is not (Cls.Gen or Cls.Air) && M0.Hyp(v.X - U.X, v.Z - U.Z) is var d && d < bd) { bd = d; q = v; } if (q == null) return; if (bd > 55) Step(q.X, q.Z, 9); if (bd > 60 || (B.Tick + U.Id) % 10 != 0) return;
            var r = B.Rng(U.Id, Use.Misc); int n = Math.Min(q.N, 1 + (int)(q.N0 * (.03f + .05f * r.F()))); if (q.Veh != null) { if (r.P(.12f)) { q.Veh.Dead = true; Kill(B, q, q.N, U.Id); } } else { Kill(B, q, n, U.Id); q.Morale -= 9; }
        }
    }
    static Battle Play(Skirmish.Options o, bool serial, List<Ev> E, out long hash)
    {
        var b = new Battle(Skirmish.Build(o)) { Serial = serial }; b.Systems.Clear(); foreach (var f in b.Fac) f.Cmd = null; foreach (var u in b.Units) { u.Brain = new Dummy(b, u); u.Brain.Deploy(); } b.Events.Clear(); long h = 17; while (!b.Over && b.T < b.Setup.TimeLimit + 2) { b.Step(); foreach (var e in b.Events) if (e.T is EvT.Goal or EvT.Capture or EvT.SideOut or EvT.Over or EvT.Msg) { E.Add(e); h = h * 31 + e.A * 7 + (int)e.T + BitConverter.SingleToInt32Bits(e.Time); } b.Events.Clear(); if (b.Tick % 100 == 0) foreach (var f in b.Fac) h = h * 31 + BitConverter.SingleToInt32Bits(f.Str); } hash = h; return b;
    }
    // 整场打完：几方几队、有古有今，结局、名次、战报都说得通；单线程和多线程一样；每秒判一次胜负不产生垃圾
    public static void War(Action<bool, string> ok)
    {
        Ok = ok; (string n, string map, Rule r, string[] s)[] T = [("1 对 1", "马拉松", Rule.Meet, ["gk:gp", "xd:w2"]), ("2 对 2 攻守", "鄢陵", Rule.Hold, ["fr:nap:a/1", "za:c8/2", "ro:rr:a/1", "eg:bz/2"]), ("五队六家", "利尼", Rule.Meet, ["fr:nap/1", "ro:rr", "gb:nap/1", "xd:w2", "eg:bz", "za:c8"]), ("八方混战", "莱比锡", Rule.Meet, ["fr:nap", "ro:rr", "gb:nap", "xd:w2", "eg:bz", "za:c8", "sw:tyw", "wb:ww"])];
        foreach (var t in T)
        {
            var E = new List<Ev>(); var b = Play(Opt(t.map, t.r, 8, t.s), true, E, out long h1); var b2 = Play(Opt(t.map, t.r, 8, t.s), false, [], out long h2); var R = b.Report(); int win = b.Winner < 0 ? -1 : b.Fac[b.Winner].Team; var pl = R.Teams.Select(q => q.Place).ToArray(); bool rank = pl[0] == 1 && pl.All(p => p >= 1 && p <= b.Teams) && pl.SequenceEqual(pl.OrderBy(p => p)) && R.Teams.All(q => pl.Count(p => p < q.Place) == q.Place - 1), who = win < 0 ? pl.Count(p => p == 1) > 1 : R.Teams[0].Team == win && pl.Count(p => p == 1) == 1 && !b.Fac[b.Winner].Out;
            bool late = true; for (int i = 1; i < R.Teams.Length; i++) { float Last(TeamReport q) => q.Sides.Any(s => s.OutAt < 0) ? 1e6f : q.Sides.Max(s => s.OutAt); if (R.Teams[i - 1].Team != win && Last(R.Teams[i - 1]) < Last(R.Teams[i])) late = false; } int over = E.Count(e => e.T == EvT.Over), so = E.Count(e => e.T == EvT.SideOut), outs = R.Sides.Count(s => s.OutAt >= 0); bool books = R.Sides.Sum(s => s.Kills + s.Own) == R.Sides.Sum(s => s.Lost), flee = b.Fac.Where(f => f.Out && f.Team != win && b.T - b.OutAt(f.I) > 3).All(f => f.Units.All(u => u.State != UState.Ok || u.Cls is Cls.Veh or Cls.Air or Cls.Gen));
            Ok(b.Over && rank && who && late && over == 1 && (b.Fac.Count == 2 || so >= outs) && books && flee && h1 == h2 && b.T == b2.T, $"{t.n}：第 {b.T:f0} 秒结束，{b.Why}；{string.Join("，", R.Teams.Select(q => $"{q.Place} {q.Name} {q.Str * 100:f0}%{(q.Sides.All(s => s.OutAt >= 0) ? $"（{q.Sides.Max(s => s.OutAt):f0} 秒垮）" : "")}"))}；单线程、多线程一样 {h1 == h2}{(rank && who && late && books && flee ? "" : $" 名次 {rank} 赢家 {who} 先后 {late} 账 {books} 溃散 {flee} {over} {so}/{outs}")}");
        }
        var c = Make(Opt("利尼", Rule.Meet, 20, "fr:nap", "ro:rr", "gb:nap", "xd:w2", "eg:bz", "za:c8", "sw:tyw", "wb:ww")); Run(c, 5); long judge = 0, rest = 0; double ms = 0; for (int i = 0; i < 400; i++) { var sw = System.Diagnostics.Stopwatch.StartNew(); long m = GC.GetAllocatedBytesForCurrentThread(); c.Step(); m = GC.GetAllocatedBytesForCurrentThread() - m; c.Events.Clear(); if (c.Tick % C.HZ == 0) { judge += m; ms += sw.Elapsed.TotalMilliseconds; } else if (c.Tick % 10 == 0) { rest += m; ms -= sw.Elapsed.TotalMilliseconds; } } Ok(judge - rest < 400, $"八方、{c.Units.Count} 支部队：判胜负每次多分配 {(judge - rest) / 20.0:f0} 字节，多花 {ms / 20:f2} 毫秒");
    }
}
