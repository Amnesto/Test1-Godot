using System;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 每国都真正放飞，另测停火与指定、失控、最后一架和换机间隔。
public static class FpvTest
{
    static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    static Battle Setup(string id, string target = "zr_btr", uint seed = 53)
    {
        var b = VehTest.Mk("阿拉曼", seed, new VehTest.Who(id, 0, 450, 150, 0),
            new VehTest.Who(target, 1, 450, 310, MathF.PI / 2));
        b.Units[1].Will = false;
        return b;
    }
    static void Until(Battle b, float sec, Func<bool> done = null)
    {
        float end = b.T + sec;
        while (b.T < end && !(done?.Invoke() ?? false)) { b.Step(); b.Events.Clear(); }
    }
    public static int Run(string[] args)
    {
        Registry.Init();
        int j = 0;
        foreach (string nat in new[] { "ya", "yk", "yb", "yc", "yr", "yp" })
        {
            var id = nat + "_fpv";
            var k = GameDb.Get.KindsOf(nat, "m2").Single(x => x.Id == id);
            var b = Setup(id); var u = b.Units[0]; var s = (SquadBrain)u.Brain;
            var m = Missiles.Of(b);
            Check(u.N == 3 && k.Cost == 480 && k.Reload == 5 + j && k.Range == 1200 && k.Near == 30 &&
                s.FpvMax == 8 - j && s.FpvStock == s.FpvMax, id + " 兵卡与库存 " + k.Near);
            if (j == 0)
            {
                u.Will = false; Until(b, 3);
                Check(s.FpvStock == 8 && b.Cmd(u, Order.Attack(1)), "停火后指定地面目标");
            }
            Until(b, 6, () => s.FpvBusy);
            Check(s.FpvBusy && s.FpvStock == s.FpvMax - 1 && m.Live.Single().M.Key == "fpv", id + " 起飞");
            bool exploded = false;
            int ammo = b.Ph.Missile("fpv").Id;
            for (int f = 0; f < 14 * C.HZ && s.FpvBusy; f++)
            {
                b.Step();
                exploded |= b.Events.Any(e => e.T == EvT.Boom && e.A == ammo);
                b.Events.Clear();
            }
            Check(exploded, id + " 没有实际爆炸");
            m.Tally.TryGetValue("fpv", out var t);
            Console.WriteLine($"{id} {s.FpvMax} 架 / {k.Reload}s，{b.T:F2}s 投入 {t.Shot} 命中 {t.Hit} 失控 {t.Wild}");
            Check(!s.FpvBusy && t.Shot == 1 && t.Hit == 1 && t.Wild == 0, id + " 飞行与实际碰撞");
            Check(MathF.Abs(s.FpvReady - b.T - k.Reload) < .01f, id + " 换机");
            Until(b, k.Reload - .2f);
            Check(!s.FpvBusy && s.FpvStock == s.FpvMax - 1, id + " 换机时重复放飞");
            j++;
        }
        {
            var b = Setup("yp_fpv", "wd_rif"); var u = b.Units[0]; var s = (SquadBrain)u.Brain;
            var m = Missiles.Of(b);
            Check(b.Cmd(u, Order.Attack(1)), "攻击步兵");
            for (int n = 2; n >= 0; n--)
            {
                Until(b, 16, () => s.FpvBusy);
                Check(s.FpvBusy && s.FpvStock == n, "起飞时未扣减或多扣 " + n);
                u.Sup = 80; Until(b, .2f); u.Sup = 0;
                Check(m.Live.All(x => x.Wild), "压制打断");
                Until(b, 6, () => !s.FpvBusy);
                Check(!s.FpvBusy && m.Tally["fpv"].Wild == 3 - n, "失控后回收");
            }
            Check(u.N == 3, "起飞后立即失控不应引爆伤及操控组");
            Check(u.Order.T == Ord.Hold, "耗尽后保持位置");
            Until(b, 14);
            Check(!s.FpvBusy && s.FpvStock == 0 && m.Tally["fpv"].Shot == 3, "库存耗尽");
        }
        Individual();
        Impact();
        Window();
        Console.WriteLine("FPV 六国编制、出动顺序、压制与库存测试通过");
        return 0;
    }

    static void Individual()
    {
        var b = Setup("ya_fpv", "wd_rif"); var foe = b.Units[1];
        var air = Missiles.Of(b);
        Until(b, 5, () => air.Live.Count > 0);
        var q = air.Live.Single();
        int i = q.Focus;
        Check(i >= foe.O && i < foe.O + foe.N0 && b.M.Here(i), "未选中实际士兵");
        b.M.X[i] += 9; b.Step();
        Check(q.Focus == i && MathF.Abs(q.Ax - b.M.X[i]) < .01f && MathF.Abs(q.Az - b.M.Z[i]) < .01f &&
            MathF.Abs(q.Ax - foe.X) > 3, "追踪了兵牌而非实兵");
        b.Hurt(i, Outcome.Dead, Cause.Bullet, -1, -1, 255, b.M.X[i], b.M.Z[i]);
        b.Step();
        Check(q.Focus != i && q.Focus >= 0 && b.M.Here(q.Focus), "目标倒下未重新选择");
        Console.WriteLine("步兵散开时跟随活人，目标倒下后重新选择");
    }

    // 模拟散兵固定在兵牌两侧，直接量爆点而非只看制导器记录的瞄点。
    static void Impact()
    {
        var b = Setup("ya_fpv", "wd_rif"); var foe = b.Units[1];
        var air = Missiles.Of(b);
        float x = foe.X, z = foe.Z;
        for (int tick = 0; tick < 300; tick++)
        {
            for (int j = foe.O; j < foe.O + foe.N0; j++)
            {
                b.M.X[j] = x + ((j - foe.O) % 2 == 0 ? 12 : -12);
                b.M.Z[j] = z + (j - foe.O) / 2 * 3;
                b.M.Y[j] = b.L.Y(b.M.X[j], b.M.Z[j]);
            }
            int i = air.Live.FirstOrDefault()?.Focus ?? -1;
            b.Step();
            foreach (var e in b.Events)
            {
                if (e.T != EvT.Boom || e.A != b.Ph.Missile("fpv").Id || i < 0) continue;
                float gap = M0.Hyp(e.P.X - b.M.X[i], e.P.Z - b.M.Z[i]);
                float offset = M0.Hyp(e.P.X - foe.X, e.P.Z - foe.Z);
                Check(gap < 2.5f && offset > 6, $"实际爆点离目标 {gap} 米、兵牌 {offset} 米");
                Console.WriteLine($"实测爆点离士兵 {gap:0.00} 米、兵牌 {offset:0.00} 米");
                return;
            }
            b.Events.Clear();
        }
        throw new InvalidOperationException("没有观察到散兵附近的爆点");
    }

    static void Window()
    {
        var b = VehTest.Mk("北德平原", 53, new VehTest.Who("ya_fpv", 0, 0, 0, 0),
            new VehTest.Who("yr_rif", 1, 450, 310, MathF.PI), new VehTest.Who("ya_rif", 0, 450, 260, 0));
        foreach (var u in b.Units) u.Will = false;
        var team = b.Units[0]; var s = (SquadBrain)team.Brain;
        foreach (var h in b.L.D.Houses.Where(h => h.Rooms?.Wins.Length >= 3 && Rooms.Livable(b.L, h.I)).OrderBy(h => Math.Abs(h.X - 250) + Math.Abs(h.Z - 310)))
        {
            s.Put(h.X, h.Z, 0);
            if (Enumerable.Range(team.O, team.N0).All(i => b.M.In[i] == h.I)) break;
        }
        Check(Enumerable.Range(team.O, team.N0).All(i => b.M.In[i] >= 0), "未在房内布置测试小组");
        Check(b.Cmd(team, Order.Attack(b.Units.Single(e => b.Foe(team, e)).Id)), "窗边指定目标");
        Until(b, 8, () => s.FpvBusy);
        Check(s.FpvBusy && s.FpvStock == 7, "窗边未起飞");
        var r = Missiles.Of(b).Live.Single(f => f.M.G == "fpv");
        Check(b.M.In[r.Man] >= 0 && b.L.InBox(r.O.X, r.O.Z) < 0, "起点应在实际窗外");
        Until(b, 2);
        Check(team.N == 3 && b.M.In[r.Man] >= 0 && r.Wy > r.O.Y + 4, "飞行器撞在窗前或操作手离开房间");
        Console.WriteLine("房内从窗口起飞，组员留在室内");
    }
}
