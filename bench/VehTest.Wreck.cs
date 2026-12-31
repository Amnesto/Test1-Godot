using System;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class VehTest
{
    static void WreckLifetime()
    {
        var b = Mk(Desert, 41, new Who(Of("s222"), 0, OX, OZ - 90, 0),
            new Who(Of("t34"), 1, OX, OZ, 0), new Who(Of("su76"), 1, OX - 35, OZ, 0),
            new Who(Of("t34"), 1, OX + 35, OZ, 0), new Who(Of("s222"), 1, OX + 70, OZ, 0),
            new Who(Of("s222"), 2, -540, 490, 0), new Who(Of("s222"), 3, -540, -490, 0));
        b.Fac[2].Team = b.Fac[0].Team;
        foreach (var u in b.Units) u.Will = false;
        var lost = b.Fac[1].Units.Select(u => u.Veh).ToArray();
        // 从已下达弃车命令的状态开始，指定两处延迟殉爆，后续全走正常的车组、爆炸和灭火逻辑。
        foreach (var v in lost) v.OutT = 0;
        foreach (var v in lost.Take(3)) { v.FirT = v.FireT = 0; v.Burning = true; v.FirS = 1; }
        b.Step();
        var dead = b.Events.Where(e => e.T == EvT.HullDead).ToArray();
        Ok(dead.Length == 4 && dead.Count(e => e.C == 2 && e.G == 1) == 3 && dead.Count(e => e.C == 4 && e.G == -1) == 1, "三辆烧毁，一辆普通弃车，只有起火的残骸触发火焰");
        lost[0].CookT = lost[1].CookT = 2;
        lost[2].CookT = -1;
        int cook = 0, extinguished = 0;
        void Count()
        {
            foreach (var e in b.Events)
                if (e.T == EvT.Cookoff) cook++;
                else if (e.T == EvT.FireOut && e.A < 0) extinguished++;
        }
        Steps(b, 8, Count);
        var s = new Snap(); s.Take(b);
        VSnap At(VehRec v) => s.Vehs[s.U[v.U.Id].Veh];
        Ok(cook == 2 && At(lost[0]).TossT > 2 && lost[1].Ty.U.Length == 0 && At(lost[1]).TossT < 0 &&
            At(lost[2]).TossT < 0 && lost.Take(3).All(v => At(v).Burning), "坦克殉爆抛塔，无炮塔的 SU-76 殉爆和单纯燃烧都不抛塔");
        var target = lost[0].U;
        Ok(s.U[target.Id].SeenBy == 7 && b.Units.All(u => u.Near.All(n => n.E != target)), "目击方和盟友保留残骸，远处第三方未知，接敌名单排除残骸");
        // 第三方后来才到场，看过一次就撤回远处。
        var scout = b.Fac[3].Units[0];
        void Observe(float x, float z)
        {
            scout.X = scout.Veh.X = b.M.X[scout.O] = x;
            scout.Z = scout.Veh.Z = b.M.Z[scout.O] = z;
            scout.Veh.Y = b.L.Y(x, z); scout.Veh.Frame();
            Steps(b, 1, Count);
        }
        Observe(OX, OZ + 50);
        Ok(!b.Sight.Hidden(target, scout.Fac) && scout.Near.All(n => n.E != target), "靠近后首次发现残骸，不会把它当成可攻击的敌人");
        Observe(-540, -490);
        var initial = lost.Select(At).ToArray();
        Steps(b, 1790, Count);
        s.Take(b);
        Ok(b.Tick >= 1800 * C.HZ && s.U[target.Id].SeenBy == 15 && b.Sight.Known(scout.Fac, target) > 1700 &&
            lost.Select(At).Zip(initial).All(p => p.First.Dead && p.First.Un == p.Second.Un && p.First.X == p.Second.X &&
                p.First.Z == p.Second.Z && p.First.TossT == p.Second.TossT && p.First.DeadT == p.Second.DeadT),
            "实走半小时，侦察车离开后仍能看到残骸，车体位置、损毁和抛塔时刻保持不变");
        Ok(extinguished == 3 && lost.Take(3).All(v => !At(v).Burning && At(v).FireT == 0 && At(v).Soot == 1) &&
            !At(lost[3]).Burning && At(lost[3]).FireT < 0 && At(lost[3]).Soot == 0, "熄火后仍有焦黑痕迹，普通弃车不会被误判为烧毁");
        var vehicles = Vehicles.Of(b);
        var slots = Enumerable.Range(0, b.Cover.N).Where(i => b.Cover.From(i) == Cover.Src.Wreck && !b.Cover.S[i].Dead)
            .Select(i => b.Cover.S[i].Ref).ToHashSet();
        Ok(lost.All(v => slots.Contains(v.WreckId) && !b.Nav.Stand(v.X, v.Z) &&
            vehicles.Ray(v.Pos + Vector3.UnitY * 6, v.Pos - Vector3.UnitY, -1, out var h) && h.Un == v.U.Id),
            "四处残骸仍提供掩体、阻挡通行和弹道");
    }

    static void WreckCount()
    {
        const int n = 256;
        var k = Of("t34");
        var b = Mk(Desert, 45, [.. Enumerable.Range(0, n).Select(i => new Who(k, 0, i % 16 * 20 - 150, i / 16 * 20 - 150, 0))]);
        // 分两批弃车，验证新生成的残骸不会挤掉旧的。
        foreach (var u in b.Units) u.Veh.OutT = u.Id < n / 2 ? 0 : 2;
        Steps(b, 1);
        var s = new Snap(); s.Take(b);
        var first = s.Vehs.Where(v => v.Dead).ToArray();
        Steps(b, 1799);
        s.Take(b);
        Ok(first.Length == n / 2 && s.Vehs.Count == n && s.Vehs.All(v => v.Dead && v.TossT < 0) &&
            first.All(v => s.Vehs[s.U[v.Un].Veh].DeadT == v.DeadT) && b.Units.Select(u => u.Veh.WreckId).Distinct().Count() == n,
            $"两批共 {n} 辆车，{b.Tick} 刻后全部保留独立残骸和快照");
    }

    static void WreckFromAir()
    {
        var db = GameDb.Get;
        string plane = db.Kinds.First(k => k.Cls == Cls.Air && k.Ac != null && !db.Air[k.Ac].Hel).Id;
        var b = Mk(Desert, 48, new Who(plane, 0, OX, OZ - 150, 0, 1), new Who(Of("t34"), 1, OX, OZ, 0));
        var pilot = b.Units[0]; var target = b.Units[1];
        bool Survey(bool present)
        {
            foreach (var p in pilot.Air.Planes)
            {
                p.Gone = !present; p.Gear = false;
                p.X = OX; p.Z = OZ - 100; p.Y = b.L.Y(p.X, p.Z) + 80;
            }
            b.Sight.Step();
            return !b.Sight.Hidden(target, pilot.Fac);
        }
        bool live = Survey(true);
        Survey(false);
        target.Veh.OutT = 0;
        Steps(b, 6);
        Ok(live && target.Veh.Dead && !Survey(false), "空中曾见过活车，离场后未目击车辆损毁，旧情报按时过期");
        bool found = Survey(true);
        Survey(false);
        Steps(b, 6);
        Ok(found && Survey(false) && pilot.Near.Count == 0, "空中发现残骸后离场，仍保留残骸且不将它列为目标");
    }
}
