using System;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

public static class SeaM0Test
{
    static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }

    public static int Run(string[] args)
    {
        Registry.Init();
        var db = SeaDb.Get;
        bool latest = args.Contains("m2");
        string era = latest ? "m2" : "m0";
        void Wing(string key, params (string model, int n)[] expected)
        {
            var cv = db.Ship[key];
            Check(cv.Carrier && cv.Air.Where(g => g.Role < 3).Select(g => (g.Plane, g.N)).SequenceEqual(expected), key + " 固定翼联队");
            Check(cv.Air.All(g => db.Plane[g.Plane].Look != "f14"), key + " 不应使用雄猫模型");
        }
        Wing("ua_nim", ("f18e", 12), ("a18c", 22), ("f18f", 12));
        Wing("ya_frd", ("f35c", 20), ("f35cb", 24), ("f35cs", 8));
        Wing("yb_qe", ("f35b", 12), ("f35bb", 12));
        Wing("yc_002", ("j15", 16), ("j15b", 8), ("j15s", 8));
        Check(db.Ship["za_nim"].Air.Any(g => g.Plane == "f14"), "保留冷战舰载机");
        var ships = db.Ships.Where(t => t.Eras.Contains(era)).ToArray();
        Check(ships.Length == (latest ? 40 : 37), "舰型总数");
        var charts = db.Maps.Where(m => m.Eras.Contains(era) && m.Year > 0).ToArray();
        Check(charts.Length == (latest ? 8 : 7), "海图总数");
        foreach (var m in charts)
        {
            var sides = string.Join(",", m.Nats.Select(n => n + ":" + era));
            var b = SeaField.Make(sides, m.Key, 47, true);
            Check(b.Fac.Length == 2 && b.Fac.All(f => f.Ships.Length > 0), m.Name + " 配舰");
            Check(m.No0.Length > 0 && m.No0 == m.No1, m.Name + " 年份表");
            foreach (var s in b.Ships)
                Check(!m.No0.Split(',').Contains(s.T.Key), m.Name + " 自动配出 " + s.T.Key);
            SeaField.Run(b, 35);
            Console.WriteLine(m.Name + " " + SeaField.Line(b));
        }
        var all = string.Join(",", ships.GroupBy(t => t.Nats.Single()).Select(g =>
            g.Key + ":" + era + "=" + string.Join("+", g.Select(t => t.Key + "*1"))));
        var battle = SeaField.Make(all, seed: 34, serial: true, min: 5, sep: 22000);
        Check(ships.All(t => battle.Ships.Any(s => s.T == t)), era + " 全舰型同场");
        int ashm = 0, sam = 0, torps = 0;
        SeaField.Run(battle, 330, q =>
        {
            foreach (var s in q.Ships) Check(float.IsFinite(s.P.X + s.P.Z + s.Str), s.T.Key);
            foreach (ref readonly var m in q.Msls.Span) { if (m.Sam) sam++; else ashm++; }
            torps = Math.Max(torps, q.Torps.N);
        }, 10);
        Console.WriteLine(SeaField.Line(battle) + $" 反舰弹观测 {ashm}，防空弹观测 {sam}，鱼雷峰值 {torps}");
        Check(ashm > 0 && sam > 0 && torps > 0 && battle.Over, "水面防空、水下交战和限时结算");
        var mixed = SeaField.Make(latest ? "ya:m2=ya_frd*1,yb:m2=yb_qe*1,yr:m2=yr_kir*1,yc:m2=yc_002*1,yk:m2=yk_sah*1,yp:m2=yp_moj*1,ua:m0=ua_nim*1,za:c8=za_nim*1" : "ua:m0=ua_b2a*1,ub:m0=ub_45*1,ur:m0=ur_kuz*1,uc:m0=uc_052c*1,za:c8=za_tic*1,xj:w2=xj_sho*1,va:c6=va_kit*1,eg:bz=eg_big*1", seed: 71, serial: true);
        SeaField.Run(mixed, 75);
        Check(mixed.Fac.Length == 8 && mixed.Ships.Length >= 8 && mixed.T > 0, "八方混战");
        Console.WriteLine("八方跨年代 " + SeaField.Line(mixed));
        return 0;
    }
}
