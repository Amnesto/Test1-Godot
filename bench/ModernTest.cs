using System;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// moderntest [m2] [full] [series] [swap] 或 moderntest maps。
public static partial class ModernTest
{
    static void Check(bool ok, string msg) { if (!ok) throw new InvalidOperationException(msg); }
    public static int Run(string[] a)
    {
        Registry.Init();
        var db = GameDb.Get;
        if (a.Contains("maps")) return WideMaps();
        bool recent = a.Contains("m2");
        string era = recent ? "m2" : "m0";
        var gen = recent ? Gen.Modern20 : Gen.Modern00;
        var nations = recent ? new[] { "ya", "yb", "yr", "yc", "yk", "yp" } : new[] { "ua", "ub", "ur", "uc", "uf", "uq" };
        var plays = Skirmish.Battles(era);
        Check(db.Era[era].Gen == gen && db.SeaEras.Any(e => e.Key == era), "陆海年代");
        Check(nations.SequenceEqual(db.Nations(era).Select(n => n.Key)) && plays.Count == (recent ? 8 : 9), "参战国与推演数量");
        Check(db.Msl["fgm148"].Top && db.Msl["fgm148"].G == "fnf" && db.Arm["jvl"].Aam == "jvl" &&
            db.Arm["drg"].Msl == "drg" && db.Kind["za_rif"].Arms.Contains("drg"), "两种标枪与龙Ⅱ不得混用");
        if (a.Contains("missiles")) { VehTest.ModernRounds(); return 0; }
        foreach (var nat in nations)
        {
            var kinds = db.KindsOf(nat, era).ToArray();
            Check(kinds.Length >= (recent ? 16 : 18) && kinds.All(k => k.Gen == gen && k.Nat == nat && k.Cost > 0), nat + " 编制");
            Check(kinds.Select(k => k.Cls).Distinct().Count() == 4, nat + " 四兵科");
            var ids = kinds.Select(k => k.Id).Append(nat + "_hq").ToArray();
            // 按兵科逐个实例化，避免只验证到自动采购喜欢的兵。
            var b = VehTest.Mk("阿拉曼", 53, ids.Select((k,i) => new VehTest.Who(k, 0, -300 + 70 * (i % 9), 200 + i / 9 * 60, 3,
                Form: db.Kind[k].Cls == Cls.Art ? Form.Battery : Form.Loose)).Append(new VehTest.Who("zr_72", 1, 0, -370, 0)).ToArray());
            for (int i = 0; i < C.HZ; i++) b.Step();
            Check(b.Units.Count(u => u.K.Nat == nat) == ids.Length, nat + " 未全部部署");
            Console.WriteLine($"{nat} 可选 {kinds.Length}，含指挥组部署 {ids.Length} 队");
        }
        VehTest.ModernRounds();
        var mix = new Skirmish.Options { Map = Skirmish.Map("北德平原"), Seed = 813, Rule = Rule.Brawl };
        foreach (var n in nations.Concat(new[] { "za", "zb", "zr", "zc" }).Take(8))
            mix.Sides.Add(new Skirmish.Side { Nation = n, Era = db.Nat[n].Eras[0], Funds = 6000 });
        var m = new Battle(Skirmish.Build(mix)) { Serial = true };
        Check(m.Fac.Count == 8 && m.Units.Select(u => u.K.Nat).Distinct().Count() == 8, "同国跨年代混战");
        for (int i = 0; i < 6 * C.HZ; i++) m.Step();
        Console.WriteLine($"八方跨年代部署 {m.Units.Count} 队");
        bool full = a.Contains("full");
        var seeds = a.Contains("series") ? new uint[] { 142, 45, 279, 1318, 71, 219 } : [142u];
        var jobs = from s in seeds from p in plays select (s, p);
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 5 }, item =>
        {
            var (seed, f) = item;
            Check(f.Hyp && (recent ? f.Year is >= 2020 and <= 2026 : f.Year is >= 2001 and <= 2010) && f.Brief?.Length > 8 && f.Map != null, f.Name);
            foreach (var s in f.No) Check(db.Kind.ContainsKey(s) && f.Nat.Contains(db.Kind[s].Nat), "年代限选 " + s);
            for (int q = 0; q < 2; q++) foreach (var p in Skirmish.Presets(f.Nat[q]))
            {
                var army = Skirmish.HistoricArmy(f, q, 12, 10000, p.key);
                Check(army.Count > 0 && !army.Keys.Intersect(f.No).Any(), $"{f.Year} {p.key} 限选");
            }
            var o = Skirmish.Historic(f, seed);
            Check(o.Sides.All(s => s.Army.Keys.Any(id => J.B(db.Kind[id].Raw, "mbt"))), f.Name + " 默认预算的装甲编组");
            if (a.Contains("swap")) o.Sides.Reverse();
            var b = new Battle(Skirmish.Build(o)) { Serial = true };
            Check(b.Half == LandData.WideRadius && b.Setup.Factions.All(x => x.Zone.Any(v => Math.Abs(v.Y) > C.Half)), f.Name + " 扩展布阵区");
            Check(b.Units.All(u => !f.No.Contains(u.K.Id)) && b.Fac.All(x => x.Cmd != null), f.Name + " 选兵/指挥");
            var ms = Missiles.Of(b);
            int n = full ? (int)(b.Setup.TimeLimit + 5) * C.HZ : 45 * C.HZ;
            for (int i = 0; !b.Over && i < n; i++) b.Step();
            Check(!full || b.Over, f.Name + " 结算");
            Check(b.Units.All(u => float.IsFinite(u.X + u.Z)), f.Name + " 坐标");
            Console.WriteLine($"{seed} {f.Year} {f.Name} {string.Join('/',o.Sides.Select(s => s.Nation))} {b.Units.Count} 队，{b.T:f1} 秒，胜方 {b.Winner}，导弹 {ms.Tally.Sum(x => x.Value.Shot)}");
        });
        return 0;
    }
}

public static partial class VehTest
{
    public static void ModernRounds()
    {
        foreach (var (gun, target, name) in new[] { ("ua_jav","ur_90","fgm148"), ("ub_jav","uc_99","fgm148"), ("ur_kor","ub_ch2","kornet"), ("uc_h8","ua_m1","hj8") })
        {
            int shots = 0, hits = 0, pens = 0;
            float high = 0;
            for (int i = 0; i < 6; i++)
            {
                var g = Open(Desert, 580, i);
                float dir = MathF.Atan2(g.x1 - g.x0, g.z1 - g.z0);
                var b = Mk(Desert, (uint)(100 + i), new Who(gun, 0, g.x0, g.z0, dir, Form: GameDb.Get.Kind[gun].Cls == Cls.Art ? Form.Battery : Form.Loose),
                    new Who(target, 1, g.x1, g.z1, dir + C.PI));
                b.Units[1].Will = false;
                var ms = Missiles.Of(b);
                b.Cmd(b.Units[0], Order.Attack(1));
                Steps(b, 70, () =>
                {
                    foreach (var r in ms.Live) if (r.M.Key == name) high = MathF.Max(high, r.Wy - r.O.Y);
                    foreach (var e in b.Events)
                    {
                        if (e.T == EvT.Launch && e.A == 0 && e.C == b.Ph.Missile(name).Id) shots++;
                        if (e.T is (EvT.HullHit or EvT.HullPen) && e.A == 1 && e.F > 50) { hits++; if (e.T == EvT.HullPen) pens++; }
                    }
                }, () => b.Units[1].Veh.Dead);
            }
            Console.WriteLine($"{gun} → {target} 6 场，发射 {shots} 命中 {hits} 击穿 {pens} 最高爬升 {high:f1} 米");
            if (shots == 0 || hits == 0 || name == "fgm148" && high < 10) throw new InvalidOperationException(gun + " 未正常发射或命中");
        }
    }
}
