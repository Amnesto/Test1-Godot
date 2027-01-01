using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // 读已经画出的行，不能只检查购物筐。筛掉的兵种和串到别国的卡都要报错。
    static string ShopName(Kind k) => J.S(k.Raw, "shop") ?? k.Label;
    IEnumerable<Button> ShopRows(ArmyPane p) => Walk(p).OfType<Button>().Where(b => b.TooltipText == "查看编制、装备和兵器数据");
    string RowName(Button b) => Walk(b).OfType<Label>().First().Text;
    void CheckArmyPane(ArmyPane p, string nat, string era, string what)
    {
        var kinds = Skirmish.Kinds(nat, era).ToArray();
        var labels = ShopRows(p).Select(RowName).Order();
        Ok(p.S.Nat == nat && p.S.Era == era && labels.SequenceEqual(kinds.Select(ShopName).Order()),
            $"{what} {GameDb.Get.Nat[nat].Name}显示本国全部 {kinds.Length} 张兵卡");
        Ok(p.S.Army.Keys.All(id => kinds.Any(k => k.Id == id)) && Skirmish.CostOf(p.S.Army) <= p.Budget, what + " 编队和预算");
    }
    IEnumerable<float> ClickIn(Node root, string text)
    {
        var b = Walk(root).OfType<Button>().FirstOrDefault(b => b.Text == text && !b.Disabled);
        if (b == null) { Ok(false, "缺少可点的按钮 " + text); yield break; }
        for (Node p = b.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(b);
        yield return .1f;
        foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x;
        yield return .1f;
    }
    IEnumerable<float> AddOne(ArmyPane p, string id)
    {
        var name = ShopName(GameDb.Get.Kind[id]);
        var row = ShopRows(p).FirstOrDefault(b => RowName(b) == name);
        if (row == null) { Ok(false, "缺少兵卡 " + name); yield break; }
        int n = p.S.Army.GetValueOrDefault(id);
        foreach (var x in ClickIn(row.GetParent(), "＋")) yield return x;
        Ok(p.S.Army.GetValueOrDefault(id) == n + 1, "已选 " + name);
    }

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
            Ok(cfg.Map == f.MapId && cfg.Nat.SequenceEqual(f.Nat), f.Name + " 选择双方");
            for (int i = 0; i < 2; i++)
            {
                CheckArmyPane(panels[i], f.Nat[i], era, f.Name);
                Ok(cfg.Army[i].Count > 0 && cfg.Allies[i].Select(s => s.Nat).SequenceEqual(f.Allies[i]), f.Name + " " + f.SideName(i) + " 参战名单");
            }
            if (f.MapId == last || f.Name is "喀罗尼亚" or "留克特拉" or "马陵" or "印度河渡口" or "蕲南") Shot("u_" + f.Map.File);
            if (f.Name is "喀罗尼亚" or "普拉提亚")
            {
                bool mine = f.Name == "普拉提亚";
                int i = mine ? 0 : 1;
                string ally = mine ? "gk" : "gt", card = mine ? "gk_cav" : "gt_sac";
                var p = panels[i];
                foreach (var x in ClickIn(p.Tools, GameDb.Get.Nat[ally].Short)) yield return x;
                CheckArmyPane(p, ally, era, f.Name);
                Shot("u_ally_" + ally);
                foreach (var x in ClickIn(p, "清空")) yield return x;
                foreach (var x in Push("换成当年的双方")) yield return x;
                yield return .2f;
                var saved = Prefs.LoadLast<SkirmishCfg>("skirmish");
                Ok(saved.Allies[i].Single().Army.Count == 0 && saved.Army[i].OrderBy(q => q.Key).SequenceEqual(cfg.Army[i].OrderBy(q => q.Key)),
                    f.Name + " 重选后保留盟军空名单，不更换主国编队");
                foreach (var x in ClickIn(p.Tools, GameDb.Get.Nat[ally].Short)) yield return x;
                foreach (var x in AddOne(p, card)) yield return x;
                if (mine)
                {
                    foreach (var x in ClickIn(p.Tools, "由我指挥")) yield return x;
                    saved = Prefs.LoadLast<SkirmishCfg>("skirmish");
                    Ok(saved.Nat[0] == ally && saved.Allies[0].Single().Nat == "gs" && saved.Army[0].GetValueOrDefault(card) == 1, "雅典接手指挥且保留原编队");
                    foreach (var x in ClickIn(p.Tools, "＋ 盟国")) yield return x;
                    Ok(Sh.HasPop, "选择新的盟国");
                    foreach (var x in Push("楚国")) yield return x;
                    yield return .2f;
                    CheckArmyPane(p, "gc", era, "手动添加");
                    Shot("u_ally_add");
                    foreach (var x in ClickIn(p.Tools, "移除")) yield return x;
                    Sh.Rebuild(); yield return .65f;
                    panels = Walk(Sh.Root).OfType<ArmyPane>().OrderBy(q => q.GlobalPosition.X).ToArray();
                    saved = Prefs.LoadLast<SkirmishCfg>("skirmish");
                    Ok(saved.Nat[0] == ally && saved.Allies[0].Single().Nat == "gs" && saved.Army[0].GetValueOrDefault(card) == 1, "移除楚国并重开，指挥国和配兵不变");
                }
                foreach (var x in Push("换成当年的双方")) yield return x;
                yield return .25f;
                saved = Prefs.LoadLast<SkirmishCfg>("skirmish");
                var army = saved.Allies[i].Single().Army;
                Ok(saved.Nat.SequenceEqual(f.Nat) && army.Count == 1 && army.GetValueOrDefault(card) == 1, f.Name + " 保留盟军自选的单支部队");
                // 恢复正常兵力，方便观察联军部署。
                foreach (var x in ClickIn(panels[i].Tools, GameDb.Get.Nat[ally].Short)) yield return x;
                foreach (var x in ClickIn(panels[i], "均衡")) yield return x;
                foreach (var x in Push("换成当年的双方")) yield return x;
                yield return .2f;
            }
        }
        foreach (var x in Push("进入部署")) yield return x;
        foreach (var x in Loaded()) yield return x;
        Shot("u_deploy");
        var match = battles.Single(f => f.MapId == last);
        var factions = Sh.Play.S.Setup.Factions;
        var nations = match.Nat.Concat(match.Allies.SelectMany(a => a)).ToArray();
        Ok(factions.Count == nations.Length && factions.Select(f => f.Nation).ToHashSet().SetEquals(nations), "进场阵营与所选地图吻合");
        Ok(factions.Single(f => f.Human).Nation == match.Nat[0], "玩家指挥本方主国");
        if (nations.Length > 2)
        {
            var us = factions.Single(f => f.Human);
            Ok(us.Team >= 0 && factions.Where(f => f.Team == us.Team).Select(f => f.Nation).ToHashSet().SetEquals(match.Allies[0].Append(match.Nat[0])) &&
                factions.Select(f => f.Team).Distinct().Count() == 2, "独立参战的各国分为两队");
            Ok(factions.All(f => f.Units.Count > 1 && f.Units.All(u => GameDb.Get.Kind[u.Kind].Nat == f.Nation)), "各国部署自己的将军和部队");
        }
        Ky(Key.Space); yield return 1.4f;
        Ok(!Sh.Play.Deploy && Sh.Play.S.T > 0, "开战后模拟推进");
        Shot("u_battle");
    }
}
