using System;
using Era.Sim;

namespace Era.Bench;

// treetest：用平地上的真树检查第一次显示的坐标，不能依赖开战后才发生的身体碰撞。
public static class TreeTest
{
    public static int Run(string[] args)
    {
        int failed = 0;
        void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "通过 " : "失败 ") + what);
            if (!ok) failed++;
        }
        var file = Paths.Map(21);
        var d = LandData.Load(file);
        const int k = 5958; // m021 (-49.4, 383.9)，周围 8 米没有别的树
        float x = d.Trunk[k * 3], z = d.Trunk[k * 3 + 1], r = d.Trunk[k * 3 + 2];
        Check(d.Code[LandData.Cell(x, z)] == 0, "树在林地外");
        Battle Place(string id, int n = 1, Form form = Form.Line, float dx = 0, float dz = 0)
        {
            var kind = GameDb.Get.Kind[id];
            var setup = new BattleSetup { MapFile = file, Seed = 7, TimeLimit = 60 };
            var f = new FactionSetup { Nation = kind.Nat ?? PhysDb.NatOf(kind), Era = "nap", Human = true };
            f.Units.Add(new UnitSetup { Kind = id, Men = n, Form = form, X = x + dx, Z = z + dz, Dir = 0 });
            setup.Factions.Add(f);
            return new Battle(setup) { Serial = true };
        }
        void Touch(Battle b, int i, float radius, string label)
        {
            var m = b.M;
            float dist = M0.Hyp(m.X[i] - x, m.Z[i] - z), min = r + .75f * radius;
            Check(MathF.Abs(dist - min) < .0001f && m.Px[i] == m.X[i] && m.Pz[i] == m.Z[i],
                $"{label} 首帧到树心 {dist:F4} 米，应为 {min:F4} 米，前后帧位置一致");
        }
        var line = Place("fr_line", 3);
        Touch(line, 1, .36f, "横队中间一人");
        var a = line.M;
        Check(a.X[0] == x - .78f && a.X[2] == x + .78f && a.Z[0] == z && a.Z[2] == z, "没有碰树的两翼原位不动");
        // 16 人方阵正面第二个兵的相对坐标为 (-.405, 1.62)，让他偏离树心 .125 米。
        var square = Place("fr_line", 16, Form.Square, .405f, .125f - 1.62f);
        Check(square.Units[0].Form == Form.Square, "方阵未改变队形");
        Touch(square, 1, .36f, "方阵");
        Touch(Place("fr_cuir"), 0, .75f, "骑兵");
        Touch(Place("se_ele"), 0, 1.7f, "战象");
        Touch(Place("el_ch"), 0, 1.9f, "战车");

        var single = Place("fr_line");
        var m = single.M;
        float sx = m.X[0], sz = m.Z[0];
        single.Units[0].Brain.Deploy();
        Check(m.X[0] == sx && m.Z[0] == sz, "重复部署选择同一方向");
        m.Px[0] = m.X[0] = x;
        m.Pz[0] = m.Z[0] = z;
        single.Bodies.Step();
        Check(float.IsFinite(m.X[0]) && float.IsFinite(m.Z[0]) && m.X[0] == sx && m.Z[0] == sz &&
            MathF.Abs(M0.Hyp(sx - x, sz - z) - (r + .75f * .36f)) < .0001f,
            $"静止在树心时碰撞解算与开局一致，坐标 ({m.X[0]}, {m.Z[0]})");
        single.L.TrunkGone = new bool[d.TrunkNext.Length];
        single.L.TrunkGone[k] = true;
        single.Units[0].Brain.Deploy();
        Check(m.X[0] == x && m.Z[0] == z, "树已倒下时，原阵位不动");
        return failed;
    }
}
