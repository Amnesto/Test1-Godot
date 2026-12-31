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
        var ships = db.Ships.Where(t => t.Eras.Contains("m0")).ToArray();
        Check(ships.Length == 34, "舰型总数");
        var charts = db.Maps.Where(m => m.Eras.Contains("m0") && m.Year is >= 2001 and <= 2010).ToArray();
        Check(charts.Length == 6, "海图总数");
        foreach (var m in charts)
        {
            var sides = string.Join(",", m.Nats.Select(n => n + ":m0"));
            var b = SeaField.Make(sides, m.Key, 47, true);
            Check(b.Fac.Length == 2 && b.Fac.All(f => f.Ships.Length > 0), m.Name + " 配舰");
            Check(m.No0.Length > 0 && m.No0 == m.No1, m.Name + " 年份表");
            foreach (var s in b.Ships)
                Check(!m.No0.Split(',').Contains(s.T.Key), m.Name + " 自动配出 " + s.T.Key);
            SeaField.Run(b, 35);
            Console.WriteLine(m.Name + " " + SeaField.Line(b));
        }
        var all = string.Join(",", ships.GroupBy(t => t.Nats.Single()).Select(g =>
            g.Key + ":m0=" + string.Join("+", g.Select(t => t.Key + "*1"))));
        var battle = SeaField.Make(all, seed: 34, serial: true, min: 5, sep: 22000);
        Check(ships.All(t => battle.Ships.Any(s => s.T == t)), "34 型同场");
        int ashm = 0, sam = 0, torps = 0;
        SeaField.Run(battle, 330, q =>
        {
            foreach (var s in q.Ships) Check(float.IsFinite(s.P.X + s.P.Z + s.Str), s.T.Key);
            foreach (ref readonly var m in q.Msls.Span) { if (m.Sam) sam++; else ashm++; }
            torps = Math.Max(torps, q.Torps.N);
        }, 10);
        Console.WriteLine(SeaField.Line(battle) + $" 反舰弹观测 {ashm}，防空弹观测 {sam}，鱼雷峰值 {torps}");
        Check(ashm > 0 && sam > 0 && torps > 0 && battle.Over, "水面防空、水下交战和限时结算");
        var mixed = SeaField.Make("ua:m0=ua_b2a*1,ub:m0=ub_45*1,ur:m0=ur_kuz*1,uc:m0=uc_052c*1,za:c8=za_tic*1,xj:w2=xj_sho*1,va:c6=va_kit*1,eg:bz=eg_big*1", seed: 71, serial: true);
        SeaField.Run(mixed, 75);
        Check(mixed.Fac.Length == 8 && mixed.Ships.Length >= 8 && mixed.T > 0, "八方混战");
        Console.WriteLine("八方跨年代 " + SeaField.Line(mixed));
        return 0;
    }
}
