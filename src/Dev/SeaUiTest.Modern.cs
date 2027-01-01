using System;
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
    // dev=SeaUiTest scene=m0 或 m2。先在大乱斗里跨年代配舰，再从遭遇战走遍所有海图并开战。
    IEnumerable<float> ModernSea(string key)
    {
        var era = GameDb.Get.Era[key];
        bool latest = key == "m2";
        string[] nations = latest ? ["ya","yb","yr","yc","yk","yp"] : ["ua","ub","ur","uc","uf","uq"];
        string uk = nations[1];
        var home = SeaOpt.Home(era.Key);
        var charts = SeaOpt.Maps(era.Key).Where(SeaOpt.Drill).ToArray();
        Ok(GameDb.Get.SeaEras.Any(e => e.Key == era.Key) && GameDb.Get.SeaEras.Length == 20, "海战年代开放到 2020 年代");
        Ok(charts.Length == (latest ? 8 : 7) && home.Name == (latest ? "菲律宾海" : "西太平洋") && charts.Contains(home), "推演海图与默认值");
        Ok(charts.SelectMany(m => m.Nats).ToHashSet().SetEquals(nations)
            && charts.Select(m => string.Join(",", m.Nats.Order())).Distinct().Count() == charts.Length, "覆盖所有海军且对阵组合不重复");

        IEnumerable<float> Preview(SeaMapDef m)
        {
            var v = All<SeaView>().Single();
            for (int i = 0; i < 200 && v.Busy; i++) yield return .05f;
            Ok(!v.Busy && v.Err == "" && v.Now?.Set?.Map == m.Key && string.IsNullOrEmpty(v.Now.Bad)
                && v.Now.Set.Fleets.Count == 2 && v.Now.Set.Fleets.All(f => f.Ships.Count > 0)
                && Find("开战") is Button { Disabled: false }, m.Name + "预览两支舰队，允许开战");
        }

        foreach (var x in Push("大乱斗")) yield return x;
        yield return .6f;
        if (!Sh.OnSea) foreach (var x in Push("海战")) yield return x;
        yield return .8f;
        foreach (var x in Push("换国家、年代")) yield return x;
        yield return .3f;
        foreach (var x in Push(SeaOpt.ShortEra(era.Key))) yield return x;
        yield return .3f;
        foreach (string nat in nations)
            Ok(Find(SeaShop.NatName(nat, era.Key)) is Button && SeaShop.Has(nat, era.Key), "大乱斗可选 " + nat);
        Look1($"s_{key}_nations");
        foreach (var x in Push(SeaShop.NatName(uk, era.Key))) yield return x;
        yield return .4f;
        foreach (var x in Push("换海图")) yield return x;
        yield return .6f;
        foreach (var x in Push(home.Name)) yield return x;
        yield return .3f;
        var mixed = All<SeaPane>().Select(p => p.S).ToArray();
        Ok(!Sh.HasPop && mixed.Length == 2 && mixed.Any(s => s.Era == era.Key && s.Nat == uk)
            && mixed.Any(s => s.Era != era.Key), "英国现代舰队加入跨年代大乱斗");
        foreach (var x in Preview(home)) yield return x;
        Look1($"s_{key}_brawl");
        foreach (var x in Push("返回")) yield return x;
        yield return .5f;

        foreach (var x in Push("遭遇战")) yield return x;
        yield return .6f;
        if (!Sh.OnSea) foreach (var x in Push("海战")) yield return x;
        yield return .8f;
        foreach (var x in Push(era.Name)) yield return x;
        yield return .4f;
        Ok(Prefs.LoadLast<SeaMeet>("sea_meet").Map == home.Key, "遭遇战选年代后进入默认海图");
        foreach (var m in charts.OrderBy(m => m == home))
        {
            foreach (var x in Push(m.Name)) yield return x;
            yield return .2f;
            var saved = All<SeaPane>().Select(p => (p.S.Nat, Army: new Dictionary<string, int>(p.S.Army))).ToArray();
            foreach (var x in Push("使用推演双方")) yield return x;
            foreach (var x in Preview(m)) yield return x;
            var sides = All<SeaPane>().Select(p => p.S).ToArray();
            Ok(sides.Select(s => s.Nat).SequenceEqual(m.Nats) && sides.All(s => s.Era == era.Key), m.Name + "对阵双方");
            var no = (m.No0 + "," + m.No1).Split(',', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < sides.Length; i++)
            {
                var s = sides[i];
                bool kept = s.Nat == saved[i].Nat;
                Ok(s.Army.Count > 0 && SeaShop.Cost(s.Army) <= s.Funds
                    && (kept ? s.Army.OrderBy(p => p.Key).SequenceEqual(saved[i].Army.OrderBy(p => p.Key))
                             : !s.Army.Keys.Intersect(no).Any()), m.Name + (kept ? "保留本国原编队" : "新加入国按年份初配舰队"));
            }
            if (m == home)
            {
                bool Ready() => charts.All(q => Find(q.Name) is Button card && Walk(card).OfType<TextureRect>().Any(t => t.Texture is ImageTexture));
                for (int i = 0; i < 100 && !Ready(); i++) yield return .05f;
                Ok(Ready(), "换页后所有海图的缩略图都能加载");
            }
            Look1("s_" + m.Key);
        }
        int count = All<SeaPane>().Sum(p => SeaShop.Ships(p.S.Army));
        foreach (var x in Push("开战")) yield return x;
        foreach (var x in Loaded()) yield return x;
        if (P == null) yield break;
        Ok(P.S.Setup.Map == home.Key && P.S.Setup.Fleets.Select(f => f.Nation).SequenceEqual(home.Nats)
            && P.S.Ships.Count() == count,  $"{home.Name}开战，双方共 {count} 艘到场");
        if (P.Paused) Ky(Key.Space);
        yield return 1.5f;
        Ok(P.S.B.T > 0, "现代海战开始推进");
        Pic($"s_{key}_battle");
    }
}
