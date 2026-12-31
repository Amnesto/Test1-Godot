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
            Check(u.Order.T == Ord.Hold, "耗尽后保持位置");
            Until(b, 14);
            Check(!s.FpvBusy && s.FpvStock == 0 && m.Tally["fpv"].Shot == 3, "库存耗尽");
        }
        Console.WriteLine("FPV 六国编制、出动顺序、压制与库存测试通过");
        return 0;
    }
}
