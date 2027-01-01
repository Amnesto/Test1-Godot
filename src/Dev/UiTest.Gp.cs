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
        yield return .20f;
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

    ArmyPane[] LandPanels() => Walk(Sh.Root).OfType<ArmyPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
    static SkirmishCfg Lineup() => Prefs.LoadLast<SkirmishCfg>("skirmish");
    static bool SameArmy(Dictionary<string, int> a, Dictionary<string, int> b) =>
        a.OrderBy(q => q.Key).SequenceEqual(b.OrderBy(q => q.Key));
    static bool SameSeats(SkirmishCfg a, SkirmishCfg b, int team) =>
        a.Nat[team] == b.Nat[team] && SameArmy(a.Army[team], b.Army[team]) &&
        a.Allies[team].Count == b.Allies[team].Count && a.Allies[team].Zip(b.Allies[team])
            .All(s => s.First.Nat == s.Second.Nat && SameArmy(s.First.Army, s.Second.Army));

    // 按南北两侧、各侧席位依次核对。同一国家的两支军队也应各自有编号、颜色和编队。
    void CheckDeployment(SkirmishCfg saved)
    {
        var factions = Sh.Play.S.Setup.Factions;
        int count = 2 + saved.Allies.Sum(team => team.Count);
        Ok(factions.Count == count && factions.Select(f => (f.R, f.G, f.B)).Distinct().Count() == count,
            $"进场 {count} 个独立阵营，各用一色");
        if (factions.Count != count) return;
        int pos = 0;
        foreach (int i in new[] { saved.Me, 1 - saved.Me })
        {
            var lead = new SideCfg { Nat = saved.Nat[i], Army = saved.Army[i] };
            foreach (var seat in saved.Allies[i].Prepend(lead))
            {
                var f = factions[pos];
                bool human = i == 0 && seat == lead;
                var actual = f.Units.Where(u => GameDb.Get.Kind[u.Kind].Cls != Cls.Gen)
                    .GroupBy(u => u.Kind).ToDictionary(g => g.Key, g => g.Count());
                Ok(f.Team == (i == saved.Me ? 0 : 1) && f.Nation == seat.Nat && f.Human == human && (Sh.Play.Me == pos) == human &&
                    actual.Count > 0 && SameArmy(actual, seat.Army), $"阵营 {pos + 1} {f.Name} 的队伍、指挥权和各兵种数量与选兵页一致");
                pos++;
            }
        }
    }

    // dev=UiTest scene=gp real noback。先逐个选国，再切换战例，最后部署。
    IEnumerable<float> CityArmies(string era)
    {
        bool polis = era == "gp";
        bool recent=era is "c6" or "c8" or "m0";
        Prefs.SaveLast("skirmish", new SkirmishCfg { Funds = recent ? 20000 : 10000 });
        foreach (var x in Push("遭遇战")) yield return x;
        yield return 1;
        foreach (var x in Push(GameDb.Get.Era[era].Name)) yield return x;
        yield return .7f;
        var panels = LandPanels();
        Ok(panels.Length == 2 && panels.All(p => p.S.Era == era), "进入" + GameDb.Get.Era[era].Name + "选兵页");
        if (panels.Length != 2) yield break;
        bool middle = era is "em" or "hm" or "lm";
        bool powder = era is "tyw" or "syw" or "nap";
        string[] keys = era=="c6" ? ["vf","va","vb","vc","vr","vn"] :
            era=="c8" ? ["zf","zi","za","zb","zr","zc"] :
            era=="m0" ? ["uf","uq","ua","ub","ur","uc"] : era=="tyw" ? ["pl","tm","tq","sw","hr","sp","fb","ec","nd"] :
            era=="syw" ? ["sr","ss","px","au","fk","ge"] :
            era=="nap" ? ["no","ni","fr","gb","pr","ao","ep","ru","am"] :
            era=="em" ? ["eb","et","mf","um","vk","ag","nm","tg"] :
            era=="hm" ? ["hj","hk","cr","ay","mo","sg"] :
            era=="lm" ? ["lt","lv","en","fq","ot","mg","mo"] :
            era=="re" ? ["ri","ha","ga","de","pa","xn","rw","rl","rd"] : !polis ? ["rc", "rh", "ro", "ca", "se", "ga", "mk"] : ["gs", "gt", "gc", "gv", "gq", "gm", "qn", "zo", "xn", "mk", "pe", "gk"];
        Ok(GameDb.Get.Nations(era).Select(n => n.Key).ToHashSet().SetEquals(keys), $"{keys.Length} 方可选");
        foreach (var id in keys)
        {
            var n = GameDb.Get.Nat[id];
            var b = Walk(panels[0]).OfType<Button>().FirstOrDefault(b => b.ToggleMode && b.Text == n.Short);
            if (b == null) { Ok(false, n.Name + "缺少按钮"); continue; }
            foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x;
            yield return .1f;
            var s = panels[0].S;
            Ok(s.Nat == id && s.Army.Count > 0 && s.Army.Keys.All(n.Kinds.Contains), n.Name + "只选本国兵");
            if (recent || middle || powder) CheckArmyPane(panels[0],id,era,n.Name);
            if (id is "vf" or "zf" or "zi" or "uf" or "uq" or "eb" or "et" or "hj" or "hk" or "lt" or "lv" or "pl" or "tq" or "tm" or "sr" or "ss" or "no" or "ni")
            {
                foreach (var x in ClickIn(panels[0], "清空")) yield return x;
                foreach (var k in n.Kinds)
                    foreach (var x in AddOne(panels[0],k)) yield return x;
                Ok(s.Army.Count==n.Kinds.Length && s.Army.Values.All(q=>q==1), n.Name+"可自选全兵表");
                yield return .12f;
                Shot("u_"+id);
                foreach (var x in ClickIn(panels[0], "均衡")) yield return x;
            }
            if (id=="ri")
            {
                CheckArmyPane(panels[0], id, era, n.Name);
                foreach (var x in ClickIn(panels[0], "清空")) yield return x;
                foreach (var k in new[]{"ri_leg", "ri_eq", "ri_cav"})
                    foreach (var x in AddOne(panels[0], k)) yield return x;
                Ok(panels[0].S.Army.GetValueOrDefault("ri_eq")==1 && panels[0].S.Army.GetValueOrDefault("ri_cav")==1,
                    "军团骑兵和辅助骑兵可独立购买");
                Shot("u_equites");
            }
        }
        string last = M.Arg("deploy", era=="c6" ? "运河西岸" : era=="c8" ? "沙丘遭遇" : era=="m0" ? "沙漠公路" : era=="tyw" ? "萨尔浒" : era=="syw" ? "库讷斯多夫" : era=="nap" ? "阿萨耶" : era=="em" ? "雅尔穆克" : era=="hm" ? "博多湾" : era=="lm" ? "安卡拉" : polis ? "印度河渡口" : era=="rr" ? "垓下" : "夷陵");
        var battles = Skirmish.Battles(era);
        Ok(battles.Any(f => f.MapId == last) && (recent ? battles.Count==(era=="m0" ? 9 : 8) : powder ? battles.Count==(era=="tyw" ? 10 : era=="syw" ? 4 : 16) : middle ? battles.Count == (era=="em" ? 6 : 5) : polis ? battles.Count == 12 : battles.Count==7 && battles.Any(f => f.MapId == (era=="rr" ? "彭城":"街亭"))), "地图齐全");
        foreach (var f in battles.OrderBy(f => f.MapId == last))
        {
            foreach (var x in Push(f.Name)) yield return x;
            yield return .2f;
            foreach (var x in Push(f.Hyp ? "使用推演双方" : "换成当年的双方")) yield return x;
            yield return .35f;
            var cfg = Lineup();
            Ok(cfg.Map == f.MapId && cfg.Nat.SequenceEqual(f.Nat), f.Name + " 选择双方");
            for (int i = 0; i < 2; i++)
            {
                CheckArmyPane(panels[i], f.Nat[i], era, f.Name);
                Ok(cfg.Army[i].Count > 0 && cfg.Allies[i].Select(s => s.Nat).Prepend(cfg.Nat[i]).SequenceEqual(f.Members(i)),
                    f.Name + " " + f.SideName(i) + " 参战名单");
            }
            if (recent && f.Nat.Any(n=>n is "vf" or "zf" or "zi" or "uf" or "uq") || middle || powder && f.Map.File is "m147" or "m148" or "m149" or "m150" or "m151" or "m152" || f.MapId == last || f.Name is "夷陵" or "街亭" or "彭城" or "喀罗尼亚" or "留克特拉" or "马陵" or "印度河渡口" or "蕲南") Shot("u_" + f.Map.File);
            if (f.Name is "喀罗尼亚" or "普拉提亚")
            {
                bool mine = f.Name == "普拉提亚";
                int i = mine ? 0 : 1;
                var repeated = mine ? "pe" : "mk";
                Ok(cfg.Allies[1 - i].Count == 1 && cfg.Allies[1 - i][0].Nat == repeated && cfg.Nat[1 - i] == repeated,
                    f.Name + " 两队各有两席，单一国家的一方补齐同国第二席");
                if (mine)
                {
                    var persia = panels[1];
                    foreach (var x in ClickIn(persia, "清空")) yield return x;
                    foreach (var x in AddOne(persia, "pe_imm")) yield return x;
                    foreach (var x in ClickIn(persia.Tools, "波斯 2")) yield return x;
                    CheckArmyPane(persia, "pe", era, "波斯第二席");
                    foreach (var x in ClickIn(persia, "清空")) yield return x;
                    foreach (var x in AddOne(persia, "pe_ch")) yield return x;
                    cfg = Lineup();
                    Ok(SameArmy(cfg.Army[1], new() { ["pe_imm"] = 1 }) && SameArmy(cfg.Allies[1].Single().Army, new() { ["pe_ch"] = 1 }),
                        "两支波斯军分开选不死军、刀轮战车");
                    Shot("u_persia_two");
                }
                string ally = mine ? "gk" : "gt", card = mine ? "gk_cav" : "gt_sac";
                var p = panels[i];
                foreach (var x in ClickIn(p.Tools, GameDb.Get.Nat[ally].Short)) yield return x;
                CheckArmyPane(p, ally, era, f.Name);
                Shot("u_ally_" + ally);
                foreach (var x in ClickIn(p, "清空")) yield return x;
                foreach (var x in Push("换成当年的双方")) yield return x;
                yield return .2f;
                var saved = Lineup();
                Ok(saved.Allies[i].Single().Army.Count == 0 && SameArmy(saved.Army[i], cfg.Army[i]),
                    f.Name + " 重选后保留盟军空名单，不更换主国编队");
                foreach (var x in ClickIn(p.Tools, GameDb.Get.Nat[ally].Short)) yield return x;
                foreach (var x in AddOne(p, card)) yield return x;
                if (mine)
                {
                    foreach (var x in ClickIn(p.Tools, "由我指挥")) yield return x;
                    saved = Lineup();
                    Ok(saved.Nat[0] == ally && saved.Allies[0].Single().Nat == "gs" && saved.Army[0].GetValueOrDefault(card) == 1, "雅典接手指挥且保留原编队");
                    foreach (var x in ClickIn(p.Tools, "＋ 盟国")) yield return x;
                    Ok(Sh.HasPop, "选择新的盟国");
                    foreach (var x in Push("楚国")) yield return x;
                    yield return .2f;
                    CheckArmyPane(p, "gc", era, "手动添加");
                    Shot("u_ally_add");
                    foreach (var x in ClickIn(p.Tools, "移除")) yield return x;
                    Sh.Rebuild(); yield return .65f;
                    panels = LandPanels();
                    saved = Lineup();
                    Ok(saved.Nat[0] == ally && saved.Allies[0].Single().Nat == "gs" && saved.Army[0].GetValueOrDefault(card) == 1, "移除楚国并重开，指挥国和配兵不变");
                    Ok(SameSeats(saved, cfg, 1), "重开后两支波斯军仍保留不同的编队");
                }
                foreach (var x in Push("换成当年的双方")) yield return x;
                yield return .25f;
                saved = Lineup();
                var army = saved.Allies[i].Single().Army;
                Ok(saved.Nat.SequenceEqual(f.Nat) && army.Count == 1 && army.GetValueOrDefault(card) == 1, f.Name + " 保留盟军自选的单支部队");
                // 恢复正常兵力，方便观察联军部署。
                foreach (var x in ClickIn(panels[i].Tools, GameDb.Get.Nat[ally].Short)) yield return x;
                foreach (var x in ClickIn(panels[i], "均衡")) yield return x;
                foreach (var x in Push("换成当年的双方")) yield return x;
                yield return .2f;
                Ok(SameSeats(Lineup(), cfg, 1 - i), f.Name + " 重选不覆盖同国第二席的兵单");
            }
        }
        var ready = Lineup();
        foreach (var x in Push("进入部署")) yield return x;
        foreach (var x in Loaded()) yield return x;
        Shot("u_deploy");
        CheckDeployment(ready);
        Ky(Key.Space); yield return 1.4f;
        Ok(!Sh.Play.Deploy && Sh.Play.S.T > 0, "开战后模拟推进");
        Shot("u_battle");
    }
}
