using System;
using System.IO;
using System.Linq;
using Era.Io;
using Era.Sim;

namespace Era.Bench;

// 城邦与战国新地图的地形、攻守位置和照当年出战的编制。
static class GpMapsTest
{
    public static int Run(string[] args)
    {
        int fail = 0, armies = 0;
        void Check(bool ok, string reason) { if (!ok) { Console.WriteLine("不符  " + reason); fail++; } }
        string[] names = ["斯法克特里亚", "留克特拉", "桂陵", "马陵", "印度河渡口", "蕲南"];
        string[] sides = ["gk,gs", "gt,gs", "gq,gv", "gv,gq", "gm,mk", "qn,gc"];
        string[] points = ["北峰旧垒", null, null, "马陵北口", null, null];
        var db = GameDb.Get;
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            var f = Skirmish.Battles("gp").Single(b => b.Name == name);
            var m = f.Map; var d = LandData.Load(m.Path);
            var view = Pak.Read(File.ReadAllBytes(Path.ChangeExtension(m.Path, ".view")));
            Check(m.File == $"m{131 + i}" && d.Id == name && d.N == m.I && view.Json.GetProperty("id").GetString() == name, name + " 编号");
            Check(d.Houses.Length == m.Houses && d.Hgt.All(float.IsFinite) && view.Get("PLAN").Length > 0, name + " 房屋、高度与预览");
            Check(string.Join(",", f.Nat) == sides[i] && f.Gens.All(x => !string.IsNullOrWhiteSpace(x)) && !string.IsNullOrWhiteSpace(f.Brief), name + " 双方和战况");
            Check(f.Hyp == (i == 4), name + " 推演标记");
            if (i == 0) Check(d.Sea != null && d.Lines.Length >= 3, name + " 海岸和石墙");
            if (i == 1) Check(f.Must[0]["gt_sac"] * db.Kind["gt_sac"].Men == 300, name + " 圣队");
            if (i == 3) Check(d.Trees.Length > 3000 && f.No.Contains("gv_ch") && f.No.Contains("gq_ch"), name + " 林地与战车限制");
            if (i == 4) Check(d.Fords.Length == 3 && d.Bridges.Length == 0 && f.SideNames[1].Contains("塞琉古") && f.Brief.Contains("代演"), name + " 渡口和代演说明");
            if (i == 5) Check(d.Fords.Length == 2 && d.Bridges.Length == 1, name + " 两滩一桥");
            var setup = Skirmish.Build(Skirmish.Historic(f, 23));
            Check(setup.Point?.name == points[i] && setup.Rule == (points[i] == null ? Rule.Meet : Rule.Hold), name + " 攻守目标");
            for (int side = 0; side < 2; side++)
            {
                var faction = setup.Factions[side];
                Check(faction.Nation == f.Nat[side] && faction.Units.Count > 1, name + " 布阵");
                foreach (var (preset, _) in Skirmish.Presets(f.Nat[side]))
                    for (uint seed = 1; seed <= 12; seed++)
                    {
                        var a = Skirmish.HistoricArmy(f, side, seed, 10000, preset);
                        Check(a.Keys.All(k => !f.No.Contains(k)) && f.Must[side].All(k => a.TryGetValue(k.Key, out int n) && n >= k.Value), $"{name} {side} {preset} {seed} 兵种");
                        armies++;
                    }
            }
            Console.WriteLine($"{m.File} {name}  {d.Houses.Length} 栋房屋，{d.Trees.Length} 棵树，{d.Fords.Length} 处浅滩，{d.Bridges.Length} 座桥，{setup.Point?.name ?? "遭遇战"}");
        }
        Console.WriteLine($"六张地图、{armies} 次配兵，{fail} 项不符"); return fail > 0 ? 1 : 0;
    }
}
