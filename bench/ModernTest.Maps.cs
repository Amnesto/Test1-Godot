using System;
using System.Linq;
using System.Numerics;
using Era.Sim;

namespace Era.Bench;

public static partial class ModernTest
{
    static int WideMaps()
    {
        int tested = 0;
        foreach (var m in Skirmish.Maps)
        {
            var o = new Skirmish.Options { Map = m, Seed = 17 };
            o.Sides.Add(new Skirmish.Side { Nation = "ya", Era = "m2", Army = new() { ["ya_113"] = 1, ["ya_rif"] = 1 } });
            o.Sides.Add(new Skirmish.Side { Nation = "ur", Era = "m0", Army = new() { ["ur_90"] = 1, ["ur_rif"] = 1 } });
            var s = Skirmish.Build(o);
            var wide = Skirmish.Field.Of(m.Path, true);
            var d = wide.D;
            var normal = LandData.Load(m.Path);
            Check(s.Wide && d.Radius == 960 && normal.Radius == 600, m.Id);
            Check(s.Factions.All(f => f.Units.All(u => Math.Max(Math.Abs(u.X), Math.Abs(u.Z)) < d.Radius)), m.Id + " 布阵坐标");
            Check(d.Grid * d.Grid == d.Code.Length && d.Water.Length == d.Code.Length, m.Id + " 水面");
            foreach (float z in new[] { -915, -732, -570, 0, 414, 801, 951 })
            foreach (float x in new[] { -915, -732, -570, 0, 414, 801, 951 })
            {
                Check(float.IsFinite(wide.L.Y(x, z)) && d.Index(x, z) >= 0, m.Id + " 高程");
                if (Math.Max(Math.Abs(x), Math.Abs(z)) < 600)
                    Check(normal.Bare(x, z) == d.Bare(x, z) && normal.Code[LandData.Cell(x,z)] == d.Code[d.Index(x,z)], m.Id + " 中心地形");
            }
            tested++;
        }
        var path = Skirmish.Map("阿拉曼").Path;
        var w = Skirmish.Field.Of(path, true);
        var old = Skirmish.Field.Of(path);
        Check(old.D.Radius == 600 && old.Nav.N == 324 && w.Nav.N == 504, "同一地图的新旧寻路缓存");
        var mask = w.Nav.Avoid([new Vector2(820,810)]);
        var way = w.Nav.Path(NavC.Foot, 0, 0, 850, 850, mask);
        Check(way.Count > 0 && way[^1].X > 700 && way[^1].Y > 700, "走到扩展区");
        var local = new LandState(w.D);
        local.Apply(new Ev { T = EvT.Crater, P = new(812,0,821), F = 4, G = 1.3f });
        Check(local.Deep(812,821) > .4f && w.L.Deep(812,821) == 0 && old.L.Deep(812,821) == 0, "扩展区弹坑与战局隔离");
        Console.WriteLine($"{tested} 张地图双年代混编，中心高程和地表、扩展区部署、寻路、弹坑通过");
        return 0;
    }
}
