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
    // dev=SeaUiTest scene=gp [chart=gp_1]。所有地图都验预览，最后进指定海图，默认江关。
    IEnumerable<float> CityFleets()
    {
        const string era = "gp";
        string[] nats = ["gs","gt","gc","gv","gq","gm","gk"];
        var charts = SeaOpt.Maps(era).Where(m => m.Eras.Length == 1).ToArray();
        Ok(charts.Length == 7 && charts[1].Nats.SequenceEqual(["gk","gs"])
            && charts[3].Nats.SequenceEqual(["qn","gc"]), "阿吉纽西是雅典对斯巴达，江关是秦对楚");
        var last = charts.Single(m => m.Key == M.Arg("chart", "gp_3"));
        foreach (var t in Push("遭遇战")) yield return t;
        yield return .6f;
        if (!Sh.OnSea) foreach (var t in Push("海战")) yield return t;
        yield return .8f;
        foreach (var t in Push(GameDb.Get.Era[era].Name)) yield return t;
        yield return .5f;
        var panes = All<SeaPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
        Ok(panes.Length == 2 && panes.All(p => p.S.Era == era), "进入城邦与战国配舰页");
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
        }
        foreach (var m in charts.OrderBy(m => m == last))
        {
            foreach (var t in Push(m.Name)) yield return t;
            yield return .2f;
            string select = SeaOpt.Drill(m) ? "使用推演双方" : "换成当年的双方";
            if (Find(select) != null) foreach (var t in Push(select)) yield return t;
            var v = All<SeaView>().Single();
            for (int j = 0; j < 200 && (v.Busy || v.Now?.Set?.Map != m.Key); j++) yield return .05f;
            Ok(panes.Select(p => p.S.Nat).SequenceEqual(m.Nats)
                && panes.All(p => p.S.Army.Count > 0 && SeaShop.Cost(p.S.Army) <= p.S.Funds), m.Name + " 配舰双方");
            Ok(!v.Busy && v.Err == "" && v.Now?.Set?.Map == m.Key && string.IsNullOrEmpty(v.Now.Bad)
                && v.Now.Set.Fleets.Select(f => f.Nation).SequenceEqual(m.Nats)
                && v.Now.Set.Fleets.All(f => f.Ships.Count > 0)
                && Find("开战") is Button { Disabled: false }, m.Name + "预览两支舰队，允许开战");
            yield return .25f; Look1("s_" + m.Key);
        }
        int count = panes.Sum(p => SeaShop.Ships(p.S.Army));
        foreach (var t in Push("开战")) yield return t;
        foreach (var t in Loaded()) yield return t;
        if (P == null) yield break;
        Ok(P.S.Setup.Map == last.Key && P.S.Setup.Fleets.Select(f => f.Nation).SequenceEqual(last.Nats)
            && P.S.Ships.Count() == count, $"{last.Name}开战，双方共 {count} 艘到场");
        if (P.Paused) Ky(Key.Space);
        yield return 1.5f;
        Ok(P.S.B.T > 0, "城邦与战国海战开始推进");
        Pic("s_" + last.Key + "_battle");
    }
}
