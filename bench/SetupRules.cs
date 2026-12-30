using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// setuptest rules：部队不会动、不会打，由剧本搬来搬去、扣人数，看占点、读秒、胜负、战果对不对
static class SetupRules
{
    sealed class Still(Battle b, Unit u) : Brain(b, u) { public override void Deploy() { } public override bool Cmd(in Order o) => false; public override void Think() { } }
    static Action<bool, string> Ok;

    static Skirmish.Options Opt(string map, Rule rule, float min, params string[] sides) { var o = new Skirmish.Options { Map = Skirmish.Map(map), Seed = 5, Rule = rule, Minutes = min }; for (int i = 0; i < 2; i++) { var p = sides[i].Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Funds = 4000, Attacker = rule == Rule.Hold && p.Length > 2 }); } return o; }
    static Battle Make(Skirmish.Options o) { var b = new Battle(Skirmish.Build(o)) { Serial = true }; b.Systems.Clear(); foreach (var f in b.Fac) f.Cmd = null; foreach (var u in b.Units) { u.Brain = new Still(b, u); if (u.Cls == Cls.Air) Go(b, u, u.X, u.Z); } b.Events.Clear(); return b; }
    static void Go(Battle b, Unit u, float x, float z) { float dx = x - u.X, dz = z - u.Z; u.X = x; u.Z = z; for (int i = u.O; i < u.O + u.N0; i++) { b.M.X[i] += dx; b.M.Z[i] += dz; } }
    static List<Ev> Run(Battle b, float s) { var E = new List<Ev>(); int n = (int)MathF.Round(s * C.HZ); for (int i = 0; i < n && !b.Over; i++) { b.Step(); E.AddRange(b.Events); b.Events.Clear(); } return E; }
    static void Kill(Battle b, Unit u, int n, int byUnit) { for (int i = u.O; i < u.O + u.N0 && n > 0; i++) if (b.M.Alive[i] == 1) { b.Hurt(i, Outcome.Dead, Cause.Bullet, -1, byUnit, byUnit < 0 ? (byte)255 : b.Units[byUnit].Fac, 0, 0); n--; } }
    static Unit[] Foot(Battle b, int f) => b.Fac[f].Units.Where(u => u.Cls == Cls.Inf && u.Form != Form.Garrison).ToArray();
    // 把一方打剩几成：先毁车，毁到再毁一辆就过头为止，人一个一个扣，扣到刚好不多于这个数
    static void Cut(Battle b, int f, float left)
    {
        var F = b.Fac[f]; int by = b.Fac[1 - f].Units.First(u => u.Cls != Cls.Gen).Id; float S() => b.Strength(F) / F.Str0; foreach (var u in F.Units) if (u.Veh != null && !u.Veh.Dead && S() - u.Cost * (.4f + .6f * u.Veh.Hp) / F.Str0 >= left) { u.Veh.Dead = true; Kill(b, u, u.N, by); } bool any = true; while (any && S() > left) { any = false; foreach (var u in F.Units) if (u.Cls is not (Cls.Gen or Cls.Air) && u.Veh == null && u.N > 0 && S() > left) { Kill(b, u, 1, by); any = true; } }
        foreach (var u in F.Units) if (u.Veh != null && !u.Veh.Dead && S() > left) { u.Veh.Dead = true; Kill(b, u, u.N, by); }
    }

    public static void Run(Action<bool, string> ok)
    {
        Ok = ok; Console.WriteLine("  胜负："); (string n, string a, string d, string map, float lineA, float lineD)[] T = [("古对古", "fr:nap:a", "gb:nap", "滑铁卢", .34f, .34f), ("今对今", "xb:w2:a", "xd:w2", "维莱博卡日", .30f, .30f), ("古攻今", "ro:rr:a", "xd:w2", "高加米拉", .34f, .30f), ("今攻古", "za:c8:a", "eg:bz", "卡迭石", .30f, .34f)];
        foreach (var t in T)
        {
            string map = Skirmish.Maps.Any(m => m.Id == t.map) ? t.map : Skirmish.Maps[7].Id; Take(t.n, Opt(map, Rule.Hold, 20, t.a, t.d)); Lines(t.n, Opt(map, Rule.Meet, 20, t.a, t.d), t.lineA, t.lineD); Clock(t.n, Opt(map, Rule.Hold, 1, t.a, t.d), Opt(map, Rule.Meet, 1, t.a, t.d));
        }
        Yard(); Middle(); Tallies(); Quiet();
    }

    // 攻方占点：20 秒占下，守 60 秒赢；守方回来就停表；守方夺回去清零
    static void Take(string n, Skirmish.Options o)
    {
        var b = Make(o); var g = b.Goals[0]; int def = b.Defender, att = 1 - def; foreach (var u in b.Units) Go(b, u, u.Fac == 0 ? 500 : -500, u.Fac == 0 ? 560 : -560); var A = Foot(b, att); A = A[..((A.Length + 1) / 2)]; var D = Foot(b, def); int own0 = g.Owner; foreach (var u in A) Go(b, u, g.X, g.Z);
        var e = Run(b, 19); bool early = g.Owner == def; float cap = g.Cap; e.AddRange(Run(b, 2)); bool took = g.Owner == att; var c = e.Find(x => x.T == EvT.Capture); bool ev = c.T == EvT.Capture && c.Fac == att && c.F == 60 && c.S == g.Name; Run(b, 20); float h = g.Hold; foreach (var u in D) Go(b, u, g.X + 8, g.Z); var e2 = Run(b, 10); float h2 = g.Hold; bool con = g.Contested && g.Owner == att && e2.Any(x => x.T == EvT.Goal && x.B == 2);
        foreach (var u in D) Go(b, u, 500, 560); Run(b, 60); bool win = b.Over && b.Winner == att; float t = b.T; Ok(own0 == def && early && took && ev && MathF.Abs(h - 20) <= 2 && MathF.Abs(h2 - h) <= 1 && con && win, $"{n}：站了 19 秒占到 {cap * 100:f0}%，21 秒占下 {took}，守 20 秒记 {h}，守方到场停表 {h2}（争夺 {con}），第 {t:f0} 秒攻方赢：{b.Why}");
        b = Make(o); g = b.Goals[0]; foreach (var u in b.Units) Go(b, u, u.Fac == 0 ? 500 : -500, u.Fac == 0 ? 560 : -560); foreach (var u in Foot(b, att)) Go(b, u, g.X, g.Z); Run(b, 40); foreach (var u in Foot(b, att)) Go(b, u, -500, -560); foreach (var u in Foot(b, def)) Go(b, u, g.X, g.Z); float hh = g.Hold; Run(b, 25); Ok(hh > 10 && g.Owner == def && g.Hold == 0 && !b.Over, $"{n}：守方夺回去，读秒 {hh} → {g.Hold}");
    }
    // 垮掉的底线按自己的年代；两边都垮
    static void Lines(string n, Skirmish.Options o, float la, float lb)
    {
        var r = new List<string>(); bool ok = true; for (int f = 0; f < 2; f++) { float l = f == 0 ? la : lb; var b = Make(o); Cut(b, f, l + .03f); Run(b, 1); bool up = !b.Over; float s = b.Fac[f].Str; Cut(b, f, l - .005f); var e = Run(b, 1); ok &= up && b.Over && b.Winner == 1 - f && b.Fac[f].Out && e.Any(x => x.T == EvT.Over && x.A == 1 - f && x.S == b.Why); r.Add($"剩 {s * 100:f1}% 还撑着，剩 {b.Fac[f].Str * 100:f1}% {b.Why}"); }
        var q = Make(o); Cut(q, 0, .2f); Cut(q, 1, .2f); Run(q, 1); ok &= q.Over && q.Winner == -1; r.Add(q.Why); q = Make(o); Cut(q, 0, .25f); Cut(q, 1, .1f); Run(q, 1); ok &= q.Over && q.Winner == 0; r.Add(q.Why); Ok(ok, $"{n}：{string.Join("；", r)}");
    }
    // 到时间：有据点守方赢；没有据点看谁剩得多，差不多就平
    static void Clock(string n, Skirmish.Options hold, Skirmish.Options meet)
    {
        var b = Make(hold); Run(b, 65); bool ok = b.Over && b.Winner == b.Defender && MathF.Abs(b.T - 60) < .1f; var r = new List<string> { b.Why }; b = Make(meet); Run(b, 65); ok &= b.Over && b.Winner == -1; r.Add(b.Why); b = Make(meet); Cut(b, 0, .8f); Run(b, 65); ok &= b.Over && b.Winner == 1; r.Add(b.Why); Ok(ok, $"{n}：{string.Join("；", r)}");
    }
    // 院子：开战时进驻的队伍算守着；打光了换人进去就易主
    static void Yard()
    {
        var m = Skirmish.Maps.First(m => { var D = LandData.Load(m.Path); return D.Forts.Length > 0 && Skirmish.PointOf(D, 1).Fort >= 0; }); int done = 0; foreach (var (a, d) in new[] { ("fr:nap:a", "gb:nap"), ("ro:rr:a", "xd:w2"), ("za:c8:a", "eg:bz") })
        {
            var b = Make(Opt(m.Id, Rule.Hold, 20, a, d)); var g = b.Goals[0]; Run(b, 1); var u = g.Unit >= 0 ? b.Units[g.Unit] : null; bool in0 = u != null && u.Fac == b.Defender && u.Form == Form.Garrison; if (u == null) { Ok(false, $"{m.Id} {a} 对 {d}：没有队伍进驻"); continue; } foreach (var x in b.Units) if (x != u) Go(b, x, x.Fac == 0 ? 500 : -500, x.Fac == 0 ? 560 : -560); Kill(b, u, u.N, Foot(b, 0)[0].Id); Run(b, 1); bool still = g.Owner == b.Defender; var v = Foot(b, 0)[0]; Go(b, v, g.X, g.Z); v.Form = Form.Garrison; var e = Run(b, 2); bool took = g.Owner == 0 && g.Unit == v.Id && e.Any(x => x.T == EvT.Capture && x.Fac == 0); if (in0 && still && took) done++; else Ok(false, $"{m.Id} {a} 对 {d}：开头进驻 {in0}，打光后 {still}，换人进驻立刻占下 {took}");
        }
        Ok(done == 3, $"{m.Id}的院子：开战就有人守，打光以后换一支进去立刻易主，{done}/3");
    }
    // 遭遇战当中的桥、村子、院子：占得住，不直接决定胜负
    static void Middle()
    {
        var c = new int[4]; int maps = 0; foreach (var m in Skirmish.Maps) { var b0 = new BattleSetup { MapFile = m.Path, Rule = Rule.Meet }; for (int i = 0; i < 2; i++) b0.Factions.Add(new FactionSetup { Nation = i == 0 ? "fr" : "gb", Era = "nap" }); if (m.I % 4 != 0) continue; var b = new Battle(b0); maps++; foreach (var g in b.Goals) c[(int)g.K]++; }
        var q = Make(Opt(Skirmish.Maps.First(m => LandData.Load(m.Path).Bridges.Any(b => MathF.Abs(b.Nz) > .6f && MathF.Abs(b.Z) < 120 && MathF.Abs(b.X) < 200)).Id, Rule.Meet, 20, "fr:nap", "xd:w2")); var x = q.Goals.First(g => g.K == GoalK.Cross); foreach (var u in q.Units) Go(q, u, u.Fac == 0 ? 500 : -500, u.Fac == 0 ? 560 : -560); foreach (var u in Foot(q, 1)) Go(q, u, x.X, x.Z); var e = Run(q, 22); Ok(x.Owner == 1 && !q.Over && e.Any(v => v.T == EvT.Goal && v.B == 1), $"遭遇战：{q.Setup.Title}的{x.Name}被{q.Fac[1].Name}占下，仗还在打。抽查 {maps} 张图，院子 {c[1]}、桥和渡口 {c[2]}、村子 {c[3]}");
    }
    // 战果记账
    static void Tallies()
    {
        var b = Make(Opt(Skirmish.Maps[7].Id, Rule.Meet, 20, "fr:nap", "xd:w2")); var a = Foot(b, 0)[0]; var d = Foot(b, 1)[0]; Kill(b, d, 5, a.Id); Kill(b, a, 40, d.Id); Kill(b, a, 3, a.Id); Run(b, 1); var r = b.Report(); var A = r.Sides[0]; var D = r.Sides[1]; Ok(A.Lost == 43 && D.Lost == 5 && A.Kills == 5 && D.Kills == 40 && A.Own == 3 && D.Best[0].Id == d.Id && D.Best[0].Kills == 40 && A.Best[0].Kills == 5 && A.Causes.Sum() == 43 && A.Men == b.Fac[0].Units.Where(u => u.Cls is not (Cls.Veh or Cls.Air)).Sum(u => u.N0),
            $"战果：{A.Name}投入 {A.Men} 人，倒下 {A.Lost}（误伤 {A.Own}），损失价值 {A.CostLost:f0}/{A.Cost:f0}；{D.Name}最好的是{D.Best[0].Name}，打倒 {D.Best[0].Kills}"); Snap s = new(); s.Take(b); Ok(s.Goals.Length == b.Goals.Count && s.Str[0] < 1, $"快照里有 {s.Goals.Length} 处目标，战斗力 {s.Str[0] * 100:f1}% 对 {s.Str[1] * 100:f1}%");
    }
    // 没有主将的试验场不判胜负
    static void Quiet() { var s = new BattleSetup { MapFile = Skirmish.Maps[0].Path }; for (int i = 0; i < 2; i++) { s.Factions.Add(new FactionSetup { Nation = i == 0 ? "fr" : "gb", Era = "nap" }); s.Factions[i].Units.Add(new UnitSetup { Kind = "fr_line", Men = 40, X = 0, Z = i == 0 ? 400 : -400 }); } var b = new Battle(s) { Serial = true }; Kill(b, b.Units[0], 40, 1); Run(b, 2); Ok(!b.Over && b.Fac[0].Str == 0, "没有主将的单挑场子不判胜负"); }
}
