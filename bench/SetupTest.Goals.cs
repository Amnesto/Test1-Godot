using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class SetupTest
{
    sealed class Fixed(Battle b, Unit u) : Brain(b, u)
    {
        public override void Deploy() { }
        public override bool Cmd(in Order o) => false;
        public override void Think() { }
    }

    // 每家只有一支百人队计战力，余下人数就是百分数。固定站位，单独检查判胜那一秒。
    static Battle LastFrame(params int[] teams)
    {
        var s = new BattleSetup { MapFile = Skirmish.Map("利尼").Path, Rule = Rule.Brawl, Point = (0, 0, 50, "中央") };
        foreach (int team in teams)
        {
            var f = new FactionSetup { Nation = "fr", Name = $"第{s.Factions.Count + 1}军", Era = "nap", Team = team };
            float x = 200 + s.Factions.Count * 80;
            f.Units.Add(new UnitSetup { Kind = GameDb.Get.Nat["fr"].Gens[0], X = x, Z = 90, Men = 9 });
            f.Units.Add(new UnitSetup { Kind = "fr_line", X = x, Men = 100 });
            s.Factions.Add(f);
        }
        var b = new Battle(s) { Serial = true };
        b.Systems.Clear();
        foreach (var f in b.Fac) f.Cmd = null;
        foreach (var u in b.Units) u.Brain = new Fixed(b, u);
        return b;
    }

    static void LastSecond()
    {
        static void Left(Battle b, int side, int n)
        {
            var u = b.Fac[side].Units[1];
            for (int i = u.O + n; i < u.O + u.N0; i++) b.Hurt(i, Outcome.Dead, Cause.Bullet, -1, -1, 255, 0, 0);
        }
        static void Second(Battle b) { for (int i = 0; i < C.HZ && !b.Over; i++) b.Step(); }
        static bool Consistent(Battle b)
        {
            var r = b.Report();
            var exits = b.Events.Where(e => e.T == EvT.SideOut).ToArray();
            return r.Winner == b.Winner && r.Sides.All(s => b.Fac[s.I].Out == (s.OutAt >= 0) &&
                exits.Count(e => e.A == s.I) == (s.OutAt >= 0 ? 1 : 0)) &&
                exits.All(e => e.Time == r.Sides[e.A].OutAt && e.B == r.Sides[e.A].Place);
        }
        var tie = LastFrame(0, 1, 2);
        Left(tie, 0, 31); Left(tie, 1, 31); Left(tie, 2, 5);
        Second(tie);
        var rank = tie.Report().Teams.Select(t => t.Place).ToArray();
        Ok(tie.Over && tie.Winner == -1 && rank.SequenceEqual([1, 1, 3]) && tie.PlaceOf(2) == 3 && Consistent(tie),
            $"三队同秒垮，剩 31%、31%、5%，名次 {string.Join("、", rank)}");

        var last = LastFrame(0, 1, 2);
        Left(last, 0, 31); Left(last, 1, 20); Left(last, 2, 5);
        Second(last);
        Ok(last.Over && last.Winner == 0 && !last.Fac[0].Out && Consistent(last),
            $"三队同秒垮，剩 31%、20%、5%，只为两队败军记退出，赢家 {last.Winner}");

        var clock = LastFrame(0, 1, 2);
        clock.Setup.TimeLimit = 1;
        Left(clock, 1, 80); Left(clock, 2, 70);
        Second(clock);
        Ok(clock.Over && clock.Winner == 0 && clock.Fac.All(f => !f.Out) && Consistent(clock),
            "到时按战力判胜，未垮的败方不记作已退出");

        var allies = LastFrame(0, 0, 1, 2);
        Left(allies, 0, 31); Left(allies, 2, 20); Left(allies, 3, 5);
        Second(allies);
        Ok(allies.Over && allies.Winner == 1 && allies.Fac[0].Out && allies.PlaceOf(0) == 1 &&
            allies.Why.StartsWith(allies.Fac[2].Name) && Consistent(allies),
            $"盟友与敌方同秒垮，整队获胜，胜因是敌军退场（{allies.Why}）");

        var yard = LastFrame(0, 0, 1, 2);
        var fort = yard.Goals.First(g => g.K == GoalK.Fort);
        var guard = yard.Fac[0].Units[1];
        guard.Form = Form.Garrison; guard.X = fort.X; guard.Z = fort.Z;
        Left(yard, 0, 31);
        Second(yard);
        Ok(!yard.Over && yard.Fac[0].Out && fort.Owner != 0 && fort.Unit < 0 && Consistent(yard),
            $"同秒垮掉的驻军不能占下{fort.Name}");

        foreach (bool help in new[] { false, true })
        {
            var b = LastFrame(0, 0, 1, 2);
            var g = b.Goals[0];
            g.Owner = 0; g.Hold = b.HoldTime - 1;
            b.Fac[0].Units[1].X = 0;
            if (help) b.Fac[1].Units[1].X = 0;
            Left(b, 0, 31);
            Second(b);
            bool out0 = b.Fac[0].Out && b.OutAt(0) > 0 && g.Have[0] == 0;
            bool right = help ? b.Over && b.Winner == 1 && g.Owner == 1 && g.Hold == b.HoldTime &&
                b.PlaceOf(0) == 1 && b.PlaceOf(1) == 1 : !b.Over && g.Hold == b.HoldTime - 2;
            Ok(out0 && right && Consistent(b), $"守了 89 秒的部队垮掉，{(help ? "盟友接防" : "无人接防")}，读秒 {g.Hold}，原守军退出 {out0}，赢家 {b.Winner}");
        }
    }
}
