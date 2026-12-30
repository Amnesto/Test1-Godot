using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

public static partial class AiTest
{
    // 守军原地不还击，单独看攻方判断，不用特定战役的胜负作断言。
    static BattleSetup Station(bool ancient = false)
    {
        var s = new BattleSetup { MapFile = Skirmish.Map("廊坊").Path, Rule = Rule.Hold, Point = (-10, 215, 85, "车站") };
        s.Factions.Add(new FactionSetup { Nation = "gz", Era = "bx", Human = true, HomeZ = 680, HomeDir = C.PI });
        s.Factions.Add(new FactionSetup { Nation = ancient ? "ro" : "qg", Era = ancient ? "rr" : "bx", Attacker = true, HomeZ = -680 });
        return s;
    }

    static Battle StartStation(BattleSetup s)
    {
        var b = new Battle(s) { Serial = true };
        foreach (var u in b.Fac[0].Units) u.Will = false;
        return b;
    }

    static void Tactics()
    {
        foreach (bool ancient in new[] { false, true })
        {
            var s = Station(ancient);
            for (int i = -1; i <= 1; i++)
            {
                s.Factions[0].Units.Add(new UnitSetup { Kind = "gz_art", Form = Form.Battery, X = i * 72, Z = 60, Dir = C.PI });
                s.Factions[0].Units.Add(new UnitSetup { Kind = "gz_sea", X = i * 72, Z = 130, Dir = C.PI });
            }
            s.Factions[1].Units.Add(new UnitSetup { Kind = ancient ? "ro_has" : "qg_dao", Z = -250 });
            var b = StartStation(s);
            var chief = (Chief)b.Fac[1].Cmd;
            bool dash = false;
            for (int i = 0; i < 8 * C.HZ; i++) { b.Step(); b.Events.Clear(); dash |= chief.CrossEraTactics; }
            Ok(dash == ancient && chief.Odds.grim > .42f, $"{(ancient ? "跨代" : "同代")} 刀矛步兵对火炮，火力估计 {chief.Odds.grim:f2}，采用跨代打法 {dash}");
        }
        foreach (int d in new[] { 70, 160 })
        {
            var s = Station();
            s.Factions[0].Units.Add(new UnitSetup { Kind = "gz_sea", Z = 220, Form = Form.Garrison, Fort = 0, Dir = C.PI });
            s.Factions[0].Units.Add(new UnitSetup { Kind = "gz_sea", Z = 90, Dir = C.PI });
            s.Factions[1].Units.Add(new UnitSetup { Kind = "qg_inf", Z = 90 - d });
            var b = StartStation(s); var gun = b.Units[2];
            while (b.Tick < 13 * C.HZ) { b.Step(); b.Events.Clear(); }
            bool order = b.Cmd(gun, Order.Attack(0)); int fired = 0;
            while (b.Tick < 22 * C.HZ)
            {
                b.Step(); b.Events.Clear();
                if (gun.Tgt == b.Units[1]) fired += gun.Out.Shots.Count;
            }
            Ok(order && b.Goals[0].Unit == 0 && fired > 0 && gun.Order.Target != 0,
                $"攻院途中有 {d} 米外的前哨，向前哨开火 {fired} 发，当前命令 {gun.Order.T} 目标 {gun.Order.Target}");
        }
        foreach (bool manual in new[] { false, true })
        {
            var s = Station();
            s.Factions[0].Units.Add(new UnitSetup { Kind = "gz_sea", Z = 90, Dir = C.PI });
            s.Factions[1].Units.Add(new UnitSetup { Kind = "qg_gat", Z = -270, Form = Form.Battery });
            var b = StartStation(s); var gun = b.Units[1];
            if (manual) Ok(b.Cmd(gun, Order.Move(0, -185, false)), "接受指定移防位置");
            bool moved = false; int fired = 0;
            while (!b.Over && b.Tick < 100 * C.HZ)
            {
                b.Step(); b.Events.Clear();
                moved |= gun.Speed > .15f;
                fired += gun.Out.Shots.Count;
                if (fired > 0) break;
            }
            Ok(moved && fired > 0 && (manual ? MathF.Abs(gun.Z + 185) < 3 : gun.Z < -212),
                $"{(manual ? "指定移防" : "向前找射界")}，起点 -270，开火位置 {gun.Z:f1}，{b.T:f1} 秒，{fired} 发");
        }
    }
}
