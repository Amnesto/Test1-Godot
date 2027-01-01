using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // dev=UiTest scene=gp real noback。先逐个选国，再切换战例，最后部署。
    IEnumerable<float> CityArmies()
    {
        const string era = "gp";
        Prefs.SaveLast("skirmish", new SkirmishCfg { Funds = 10000 });
        foreach (var x in Push("遭遇战")) yield return x;
        yield return 1;
        foreach (var x in Push(GameDb.Get.Era[era].Name)) yield return x;
        yield return .7f;
        var panels = Walk(Sh.Root).OfType<ArmyPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
        Ok(panels.Length == 2 && panels.All(p => p.S.Era == era), "进入城邦与战国选兵页");
        if (panels.Length != 2) yield break;
        string[] keys = ["gs", "gt", "gc", "gv", "gq", "gm", "qn", "zo", "xn", "mk", "pe", "gk"];
        Ok(GameDb.Get.Nations(era).Select(n => n.Key).ToHashSet().SetEquals(keys), "十二方可选");
        foreach (var id in keys)
        {
            var n = GameDb.Get.Nat[id];
            var b = Walk(panels[0]).OfType<Button>().FirstOrDefault(b => b.ToggleMode && b.Text == n.Short);
            if (b == null) { Ok(false, n.Name + "缺少按钮"); continue; }
            foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x;
            yield return .1f;
            var s = panels[0].S;
            Ok(s.Nat == id && s.Army.Count > 0 && s.Army.Keys.All(n.Kinds.Contains), n.Name + "只选本国兵");
        }
        string last = M.Arg("deploy", "印度河渡口");
        var battles = Skirmish.Battles(era);
        Ok(battles.Count == 12 && battles.Any(f => f.MapId == last), "十二张地图");
        foreach (var f in battles.OrderBy(f => f.MapId == last))
        {
            foreach (var x in Push(f.Name)) yield return x;
            yield return .2f;
            foreach (var x in Push(f.Hyp ? "使用推演双方" : "换成当年的双方")) yield return x;
            yield return .35f;
            var cfg = Prefs.LoadLast<SkirmishCfg>("skirmish");
            Ok(cfg.Scenario && cfg.Map == f.MapId && cfg.Nat.SequenceEqual(f.Nat), f.Name + " 选择双方");
            for (int i = 0; i < 2; i++)
            {
                var s = panels[i].S;
                var roster = Skirmish.HistoricKinds(f, i).Select(k => k.Id).ToHashSet();
                Ok(s.Army.Count > 0 && s.Army.Keys.All(roster.Contains) && Skirmish.CostOf(s.Army) <= s.Funds &&
                    (f.Must[i]?.All(p => s.Army.GetValueOrDefault(p.Key) >= p.Value) ?? true), f.Name + " " + f.SideName(i) + " 兵种与预算");
            }
            if (f.MapId == last || f.Name is "喀罗尼亚" or "留克特拉" or "马陵" or "印度河渡口" or "蕲南") Shot("u_" + f.Map.File);
            if (f.MapId != last && f.Name is "喀罗尼亚" or "普拉提亚")
            {
                foreach (var x in Push("恢复自由选兵")) yield return x;
                yield return .2f;
                Ok(panels.All(p => p.S.Army.Keys.All(GameDb.Get.Nat[p.S.Nat].Kinds.Contains)), f.Name + " 恢复自由选兵撤下盟军");
            }
        }
        foreach (var x in Push("进入部署")) yield return x;
        foreach (var x in Loaded()) yield return x;
        Shot("u_deploy");
        Ok(Sh.Play.S.Setup.Factions.Select(f => f.Nation).ToHashSet().SetEquals(battles.Single(f => f.MapId == last).Nat), "进场阵营与所选地图吻合");
        Ky(Key.Space); yield return 1.4f;
        Ok(!Sh.Play.Deploy && Sh.Play.S.T > 0, "开战后模拟推进");
        Shot("u_battle");
    }
}
