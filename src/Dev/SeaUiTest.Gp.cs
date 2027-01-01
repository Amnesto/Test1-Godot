using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.Ui;
using Era.Ui.Sea;
using Godot;

namespace Era.Dev;

public partial class SeaUiTest
{
    // dev=SeaUiTest scene=allies。两边添加、切换指挥、清空、重配、换海图端点，再打四国海战。
    IEnumerable<float> Allies()
    {
        Prefs.SaveLast("sea_meet", new SeaMeet { Era = "gp", Map = "gp_1" });
        Prefs.SaveLast("meet_at", new Shell.MeetAt { Sea = true });
        foreach (var t in Push("遭遇战")) yield return t;
        yield return 1;
        var panes = All<SeaPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
        Ok(panes.Length == 2 && panes[0].S.Nat == "gk" && panes[1].S.Nat == "gs", "阿吉纽西双方");
        if (panes.Length != 2) yield break;
        IEnumerable<float> Click(int i, string text)
        {
            var b = Walk(panes[i]).OfType<Button>().LastOrDefault(b => b.Text == text);
            Ok(b != null, "找到" + (i == 0 ? "我" : "敌") + "方按钮 " + text);
            if (b == null) yield break;
            Bring(b);
            yield return .08f;
            foreach (var t in Tap(b.GetGlobalRect().GetCenter())) yield return t;
            yield return .15f;
        }
        IEnumerable<float> Add(int i, string name)
        {
            foreach (var t in Click(i, "＋ 盟国")) yield return t;
            Ok(Sh.HasPop, "出现盟国选择");
            foreach (var t in Push(name)) yield return t;
            yield return .15f;
        }
        SeaMeet Last() => Prefs.LoadLast<SeaMeet>("sea_meet");
        foreach (var t in Add(0, "雅典")) yield return t;
        Ok(Last().Members(0).SequenceEqual(["gk", "gk"]) && Last().Count(1) == 1,
            "手选允许两支雅典舰队对一支斯巴达舰队");
        foreach (var t in Click(0, "清空")) yield return t;
        Ok(Last().At(0, 1).Army.Count == 0 && Last().Army[0].Count > 0, "同国舰队各用自己的编队");
        foreach (var t in Click(0, "移除")) yield return t;
        Ok(Last().Total == 2 && panes[0].S.Army.Count > 0, "只移除选中的雅典舰队");
        foreach (var t in Add(0, "底比斯")) yield return t;
        Ok(panes[0].S.Nat == "gt", "编辑底比斯舰队");
        foreach (var t in Click(0, "雅典")) yield return t;
        Ok(Last().Members(0).SequenceEqual(["gk", "gk"]), "国家按钮可以把当前舰队替换为同队已有国家");
        foreach (var t in Click(0, "底比斯")) yield return t;
        foreach (var t in Click(0, "由我指挥")) yield return t;
        foreach (var t in Add(1, "齐国")) yield return t;
        foreach (var t in Click(1, "清空")) yield return t;
        Ok(Find("开战") is Button { Disabled: true } && panes[1].S.Army.Count == 0, "不能空编队入场");
        foreach (var t in Click(1, "均衡")) yield return t;
        foreach (var t in Click(1, "移除")) yield return t;
        Ok(panes[1].S.Nat == "gs" && Prefs.LoadLast<SeaMeet>("sea_meet").Total == 3, "移除后主国不变");
        foreach (var t in Add(1, "齐国")) yield return t;
        foreach (var t in Push("我在西边")) yield return t;
        var v = All<SeaView>().Single();
        for (int i = 0; i < 200 && v.Busy; i++) yield return .05f;
        Ok(!v.Busy && v.Now?.Set?.Fleets.Count == 4 && Find("开战") is Button { Disabled: false }, "两队四国可以开战");
        Look1("s_allies");
        foreach (var t in Push("开战")) yield return t;
        foreach (var t in Loaded()) yield return t;
        if (P == null) yield break;
        var b = P.S.Host.Battle;
        Ok(P.Me == 2 && b.Fac.Select(f => f.Nation).SequenceEqual(["gs", "gq", "gt", "gk"])
            && !b.Foe(0, 1) && !b.Foe(2, 3) && b.Foe(0, 2), "四国分两队，换边后本人指挥底比斯");
        if (P.Paused) Ky(Key.Space);
        yield return 1.3f;
        Ok(P.S.B.T > 0, "海战推进");
        Pic("s_allies_battle");
    }

    // dev=SeaUiTest scene=gp [chart=gp_1]。所有地图都验预览，最后进指定海图，默认江关。
    IEnumerable<float> CityFleets(string era)
    {
        bool polis = era == "gp";
        bool middle=era is "em" or "hm" or "lm";
        bool powder=era is "tyw" or "syw" or "nap";
        bool recent=era is "c6" or "c8" or "m0";
        string[] nats = era=="c6" ? ["vf"] : era=="c8" ? ["zf","zi"] : era=="m0" ? ["uf","uq"] : era=="tyw" ? ["pl","tm","tq"] : era=="syw" ? ["sr","ss"] : era=="nap" ? ["no","ni"] :
            era=="em" ? ["eb"] : era=="hm" ? ["hk","hj"] : era=="lm" ? ["lv"] :
            era=="re" ? ["rw","rl","rd"] : !polis ? ["rc","rh"] : ["gs","gt","gc","gv","gq","gm","gk"];
        var charts = SeaOpt.Maps(era).Where(m => m.Eras.Length == 1).ToArray();
        string today=era switch {"c6"=>"c6_8","c8"=>"c8_10",_=>"m0_6"};
        if (recent) {
            charts=charts.Where(m=>m.Key==today).ToArray();
            Ok(charts.Length==1 && SeaOpt.Drill(charts[0]) && charts[0].Nats.SequenceEqual(era=="c6" ? ["vf","vr"] : nats),"现代海上推演 "+today);
        }
        else if (powder) {
            var (chart,a,b)=era switch {
                "tyw"=>("tyw_2","pl","sw"),"syw"=>("syw_3","ss","ge"),_=>("nap_3","ru","no")
            };
            Ok(charts.Any(m=>m.Key==chart && m.Nats.SequenceEqual([a,b])), "海图双方 "+chart);
            if (era=="tyw") Ok(charts.Any(m=>m.Key=="tyw_3" && m.Nats.SequenceEqual(["tm","nd"])),"料罗湾");
        }
        else if (middle) {
            var (map,a,b)=era switch {
                "em"=>("em_1","um","eb"),"hm"=>("hm_0","sg","hj"),_=>("lm_4","lv","ot")
            };
            Ok(charts.Length==(era=="hm"?4:5) && charts.Any(m=>m.Key==map && m.Nats.SequenceEqual([a,b])),
                "海图和当年的双方");
            Ok(!SeaShop.Has("et","em") && !SeaShop.Has("lt","lm"),"突厥和帖木儿只参加陆战");
        }
        else if (era=="re") {
            var rivers=charts.Where(m=>m.Key is "re_4" or "re_5").ToArray();
            Ok(charts.Length==6 && rivers.Length==2 && rivers.All(SeaOpt.Drill) &&
                rivers.SelectMany(m=>m.Nats).ToHashSet().SetEquals(nats), "濡须口、夷陵江面可用魏蜀吴");
        }
        else if (!polis) Ok(charts.Length == 5 && charts.Any(m => m.Key == "rr_4" && SeaOpt.Drill(m) &&
            m.Nats.ToHashSet().SetEquals(nats)), "敖仓为楚汉推演");
        else Ok(charts.Length == 7 && charts[1].Nats.SequenceEqual(["gk","gs"])
            && charts[3].Nats.SequenceEqual(["qn","gc"]), "阿吉纽西是雅典对斯巴达，江关是秦对楚");
        var last = charts.Single(m => m.Key == M.Arg("chart", recent ? today : era=="tyw" ? "tyw_2" : era=="syw" ? "syw_3" : era=="nap" ? "nap_3" : era=="em" ? "em_1" : era=="hm" ? "hm_0" : era=="lm" ? "lm_4" : polis ? "gp_3" : era=="rr" ? "rr_4" : "re_5"));
        foreach (var t in Push("遭遇战")) yield return t;
        yield return .6f;
        if (!Sh.OnSea) foreach (var t in Push("海战")) yield return t;
        yield return .8f;
        foreach (var t in Push(GameDb.Get.Era[era].Name)) yield return t;
        yield return .5f;
        var panes = All<SeaPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
        Ok(panes.Length == 2 && panes.All(p => p.S.Era == era), "进入" + GameDb.Get.Era[era].Name + "配舰页");
        if (panes.Length != 2) yield break;
        foreach (var n in nats)
        {
            string name = SeaShop.Short(n, era);
            var btn = Walk(panes[0]).OfType<Button>().FirstOrDefault(b => b.Text == name && b.ToggleMode);
            Ok(btn != null && !btn.Disabled && SeaShop.Has(n, era), "可点选 " + name);
            if (btn == null) continue;
            Bring(btn); yield return .1f;
            foreach (var t in Tap(btn.GetGlobalRect().GetCenter())) yield return t;
            yield return .15f;
            var s = panes[0].S;
            Ok(s.Nat == n && s.Army.Count > 0 && s.Army.Keys.All(k => SeaDb.Get.Ship[k].Nats.Contains(n))
                && SeaShop.Cost(s.Army) <= s.Funds, name + "选取本国船型");
            if(recent || middle || powder) { yield return .35f; Look1("s_navy_"+n); }
        }
        foreach (var m in charts.OrderBy(m => m == last))
        {
            // 缺少对应舰队的旧图（如希俄斯的罗得岛）沿用玩家原来的两队。
            bool historical = m.Nats.Length == 2 && m.Nats.All(n => n != null && SeaShop.Has(n, era));
            var expected = historical ? m.Nats : panes.Select(p => p.S.Nat).ToArray();
            foreach (var t in Push(m.Name)) yield return t;
            yield return .2f;
            string select = SeaOpt.Drill(m) ? "使用推演双方" : "换成当年的双方";
            if (!historical) Ok(Find(select) == null, m.Name + "缺少历史一方时保持自选");
            if (Find(select) != null) foreach (var t in Push(select)) yield return t;
            var v = All<SeaView>().Single();
            for (int j = 0; j < 200 && (v.Busy || v.Now?.Set?.Map != m.Key); j++) yield return .05f;
            Ok(panes.Select(p => p.S.Nat).SequenceEqual(expected)
                && panes.All(p => p.S.Army.Count > 0 && SeaShop.Cost(p.S.Army) <= p.S.Funds), m.Name + " 配舰双方");
            string[] fleets=SeaOpt.IsTrafalgar(m) ? ["gb","gb","fr","ep"] : expected;
            Ok(!v.Busy && v.Err == "" && v.Now?.Set?.Map == m.Key && string.IsNullOrEmpty(v.Now.Bad)
                && v.Now.Set.Fleets.Select(f => f.Nation).SequenceEqual(fleets)
                && v.Now.Set.Fleets.All(f => f.Ships.Count > 0)
                && Find("开战") is Button { Disabled: false }, m.Name + $"预览 {fleets.Length} 支舰队，允许开战");
            yield return .25f; Look1("s_" + m.Key);
        }
        var purchase=Prefs.LoadLast<SeaMeet>("sea_meet");
        var ordered=Enumerable.Range(0,2).SelectMany(i=>Enumerable.Range(0,purchase.Count(i)).Select(j=>purchase.At(i,j))).ToArray();
        int count=ordered.Sum(s=>SeaShop.Ships(s.Army));
        foreach (var t in Push("开战")) yield return t;
        foreach (var t in Loaded()) yield return t;
        if (P == null) yield break;
        Ok(P.S.Setup.Map == last.Key && P.S.Setup.Fleets.Select(f => f.Nation).SequenceEqual(ordered.Select(s=>s.Nat))
            && P.S.Ships.Count() == count, $"{last.Name}开战，双方共 {count} 艘到场");
        if (P.Paused) Ky(Key.Space);
        yield return 1.5f;
        Ok(P.S.B.T > 0, "海战开始推进");
        Pic("s_" + last.Key + "_battle");
    }
}
