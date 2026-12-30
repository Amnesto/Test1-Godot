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

    // 电脑场景两路敌人等距，玩家场景右路更近。比较左翼损失前后援军会选哪一路。
    static void Reinforce()
    {
        foreach (bool player in new[] { false, true })
        foreach (bool weak in new[] { false, true })
        {
            var s = new BattleSetup { MapFile = Skirmish.Map("廊坊").Path };
            for (int i = 0; i < 4; i++)
            {
                float x = i switch { 1 => 0, 3 => player ? 135 : 165, _ => -165 };
                float z = i switch { 0 => 60, 1 => -130, _ => 140 };
                var f = new FactionSetup { Nation = "qg", Era = "bx", Human = i == 0 && player, Team = i / 2, Skill = 1.35f,
                    HomeDir = i < 2 ? 0 : C.PI, HomeX = x, HomeZ = i < 2 ? -680 : 680 };
                for (int j = -1; j <= 1; j++)
                    f.Units.Add(new UnitSetup { Kind = "qg_inf", X = x + 45 * j, Z = z, Dir = f.HomeDir });
                s.Factions.Add(f);
            }
            var b = new Battle(s) { Serial = true };
            var left = (Chief)b.Fac[0].Cmd; var reserve = (Chief)b.Fac[1].Cmd;
            if (weak) b.Fac[0].Str = .65f;
            if (!player) left.Step();
            reserve.Step();
            int known = b.Fac[2].Units.Count(e => b.Sight.Known(1, e) <= 10);
            Ok(known == 3 && left.Foe == (player ? -1 : 2) && reserve.Foe == (weak ? 2 : 3),
                $"{(player ? "玩家" : "电脑")}左翼剩 {b.Fac[0].Str:P0}，援军看见左侧 {known} 支，盟友主攻 {left.Foe}，援军选 {reserve.Foe}（左 2 右 3）");
        }
    }

    // 敌人已守住中央 35 秒，留下能在 55 秒内赶到的步兵。双方停火，观察是否主动进圈阻止读秒。
    static void Contest()
    {
        foreach (bool old in new[] { true, false })
        {
            var s = new BattleSetup { MapFile = Skirmish.Map("廊坊").Path, Rule = Rule.Brawl, Point = (0, -110, 80, "中央") };
            var owner = new FactionSetup { Nation = old ? "gz" : "ro", Era = old ? "bx" : "rr", Human = true, HomeZ = 680, HomeDir = C.PI };
            var ours = new FactionSetup { Nation = old ? "ro" : "xb", Era = old ? "rr" : "w2", HomeZ = -680 };
            var other = new FactionSetup { Nation = "qg", Era = "bx", Human = true, HomeX = 680 };
            s.Factions.AddRange([owner, ours, other]);
            for (int j = -1; j <= 1; j++)
            {
                if (old || j == 0) owner.Units.Add(new UnitSetup { Kind = old ? "gz_sea" : "ro_has", X = j * 50, Z = -55, Dir = C.PI });
                ours.Units.Add(new UnitSetup { Kind = old ? "ro_has" : "xb_rif", X = j * 50, Z = -250 });
            }
            other.Units.Add(new UnitSetup { Kind = "qg_inf", X = 510, Z = 470 });
            var b = StartStation(s); var p = b.Goals[0]; p.Owner = 0; p.Hold = 35;
            foreach (var u in b.Fac[1].Units) u.Will = false;
            var chief = (Chief)b.Fac[1].Cmd;
            bool tactics = false; float bite = 0;
            while (b.Tick < 55 * C.HZ && p.Have[1] <= 0)
            {
                b.Step(); b.Events.Clear(); tactics |= chief.CrossEraTactics; bite = MathF.Max(bite, chief.Odds.bite);
            }
            Ok(tactics && p.Have[1] > 0 && p.Hold < b.HoldTime,
                $"{ours.Era} 争中央，{chief.Mood}，火力估计 {bite:f2}，用过跨代打法 {tactics}，{b.T:f1} 秒在场 {p.Have[1]:f2}，敌方守时 {p.Hold}，最近纵坐标 {b.Fac[1].Units.Max(u => u.Z):f0}");
        }
    }

    // 巴斯托涅南侧有一栋能驻守的房屋。只改控制方、布阵区或攻守关系，比较第零刻位置。
    static void OpeningCover()
    {
        Battle Make(bool human = false, bool narrow = false, bool meet = false, bool mg = false)
        {
            var s = new BattleSetup { MapFile = Skirmish.Map("巴斯托涅").Path, Rule = meet ? Rule.Meet : Rule.Hold };
            if (!meet) s.Point = (10, 215, 95, "外围");
            var zone = new Skirmish.Area(-300, narrow ? -136 : 300, 100, 350, true);
            var f = new FactionSetup { Nation = "xu", Era = "w2", Human = human, HomeZ = 680, HomeDir = C.PI, Zone = zone.P };
            f.Units.Add(new UnitSetup { Kind = mg ? "xu_mg" : "xu_rif", X = -150, Z = 172, Dir = C.PI });
            var enemy = new FactionSetup { Nation = "xd", Era = "w2", Attacker = !meet, HomeZ = -680, Human = true };
            enemy.Units.Add(new UnitSetup { Kind = "xd_rif", Z = -300 });
            s.Factions.AddRange([f, enemy]);
            return new Battle(s) { Serial = true };
        }
        int Inside(Battle b) => Enumerable.Range(0, b.Units[0].N0).Count(i => b.M.In[i] >= 0);
        var guard = Make();
        var u = guard.Units[0];
        Ok(Inside(guard) >= 4 && guard.Tick == 0 && u.Order.T == Ord.Hold && u.X == u.Px && u.Z == u.Pz &&
            Enumerable.Range(0, u.N0).All(i => guard.M.X[i] == guard.M.Px[i] && guard.M.Z[i] == guard.M.Pz[i]),
            $"开局守军驻屋 {Inside(guard)}/{u.N0}，上刻与当前坐标一致");
        var player = Make(human: true);
        ((Chief)player.Fac[0].Cmd).Take(true);
        Ok(Inside(player) == 0 && Inside(Make(narrow: true)) == 0, "不替玩家改部署，不进布阵区外的房屋");
        Ok(Inside(Make(meet: true)) == 0 && Inside(Make(meet: true, mg: true)) > 0, "遭遇战前排步兵保持部署，机枪可提前进屋");
    }

    static void Tactics()
    {
        OpeningCover();
        Reinforce();
        Contest();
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
