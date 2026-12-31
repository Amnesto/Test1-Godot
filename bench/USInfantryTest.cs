using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 逐人核对手持武器和物理枪号，再分别对步兵、轻装甲车试射。
public static class USInfantryTest
{
    static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    public static int Run(string[] args)
    {
        Registry.Init();
        var pack = Pak.Read(File.ReadAllBytes(Path.Combine(Paths.Data, "proc", "arm_m0.prc")));
        var parts = pack.Json.GetProperty("parts").EnumerateArray()
            .Select(p => (p.GetProperty("k").GetString(), p.GetProperty("q").GetInt32())).ToHashSet();
        foreach (string r in new[] { "mk12", "m110", "m82a1", "m107" })
            Check(parts.Contains(("h_m0_" + r, 0)) && parts.Contains(("m0_" + r, 0)) && parts.Contains(("m0_" + r, 1)), r + " 手持模型");

        foreach (var (id, rifle, ammo, n) in new[] {
            ("ua_ran","mk12","m855",10), ("ua_mar","mk12","m855",13),
            ("ya_ran","m110","m118",10), ("ya_mar","m110","m118",13), ("ya_ng","m110","m118",9),
            ("ua_snp","m82a1","m2ap",2), ("ya_snp","m107","m2ap",2) })
        foreach (bool vehicle in new[] { false, true })
        {
            // 班内人员或地形可能挡住某个射手的射界，换三个朝向检查同一把武器。
            int fired = 0;
            foreach (float yaw in new[] { MathF.PI, MathF.PI / 2, 0f })
                if (Trial(id, rifle, ammo, n, vehicle, yaw)) fired++;
            string shot = $"{id} {(vehicle && n > 2 ? "M72A3" : rifle)} 对{(vehicle ? "装甲车" : "步兵")}开火";
            Console.WriteLine($"{shot} {fired}/3");
            Check(fired > 0, shot);
        }
        return 0;
    }

    static bool Trial(string id, string rifle, string ammo, int n, bool vehicle, float yaw)
    {
        float dx = MathF.Sin(yaw), dz = MathF.Cos(yaw), dist = vehicle ? 65 : 160;
        var b = VehTest.Mk("阿拉曼", 53, new VehTest.Who(id, 0, 450 - dx * 80, 150 - dz * 80, yaw),
            new VehTest.Who(vehicle ? "zr_btr" : "wd_rif", 1, 450 + dx * (dist - 80), 150 + dz * (dist - 80), yaw - MathF.PI / 2));
        var u = b.Units[0]; var k = u.K; var s = (SquadBrain)u.Brain;
        var w = b.Ph.ArmWeapon(rifle, k.Nat); int i = u.O + Array.IndexOf(k.Arms, rifle);
        Check(u.N0 == n && k.Arms.Length == n && k.Arms.SequenceEqual(k.Sq) && k.Arms.Count(x => x == rifle) == 1, id + " 编制");
        Check(b.M.Arm[i] == w.Id && w.Ammo.Key == ammo && k.Range >= w.Range, id + " 射手");
        var tube = b.Ph.Tube(k.Nat);
        if (n == 2) Check(k.Snp && k.FoeV && w.MagN == 10 && k.Arms[1] == (id == "ua_snp" ? "m4car" : "m4a1"), id + " 反器材组");
        else Check(k.Fst == 2 && s.Stock().tube == 2 && tube?.Key == "fst_us8", id + " 反坦克库存");
        bool rocket = vehicle && n > 2, fired = false;
        // 突击班收到进攻令会持续跑动，精确射手需要停稳才瞄准。
        b.Cmd(u, vehicle ? Order.Attack(1) : Order.Of(Ord.Hold));
        while (b.T < 30 && !fired)
        {
            b.Units[1].Will = false; b.Step();
            fired = b.Events.Any(e => e.A == u.Id && (rocket
                ? e.T == EvT.Launch && e.C == tube.Ammo.Id
                : e.T == EvT.Shot && e.B == i && e.C == w.Ammo.Id));
            b.Events.Clear();
        }
        if (fired && rocket) Check(s.Stock().tube == 1, id + " 发射后库存");
        return fired;
    }
}
