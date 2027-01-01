using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // dev=UiTest scene=waterloo real=1 noback=1。两个法国席位须能分开编辑和部署。
    IEnumerable<float> Waterloo()
    {
        if (!Prefs.Frozen) { Ok(false, "需要内存存档"); yield break; }
        Prefs.SaveLast("skirmish", new SkirmishCfg { Era = "nap", Nat = ["fr", "ru"], Map = "奥斯特里茨" });
        foreach (var t in Push("遭遇战")) yield return t;
        yield return .9f;
        foreach (var t in Push("滑铁卢")) yield return t;
        yield return .3f;
        var start = Lineup();
        Ok(start.Nat.SequenceEqual(["fr", "ru"]) && start.Allies.All(a => a.Count == 0), "只换地图保留自选双方");
        foreach (var t in Push("换成当年的双方")) yield return t;
        yield return .5f;

        var preset = Lineup();
        bool TwoByTwo(SkirmishCfg c) => c.Nat.SequenceEqual(["fr", "gb"]) &&
            c.Allies[0] is [{ Nat: "fr" }] && c.Allies[1] is [{ Nat: "pr" }];
        Ok(preset.Map == Skirmish.Battles("nap").Single(f => f.Name == "滑铁卢").MapId &&
            TwoByTwo(preset) && preset.Army.All(a => a.Count > 0) && preset.Allies.All(a => a[0].Army.Count > 0),
            "滑铁卢的两支法国军队对阵英国和普鲁士");
        if (!TwoByTwo(preset)) yield break;
        var p = LandPanels();
        var left = p[0]; var right = p[1];
        CheckArmyPane(left, "fr", "nap", "法军第一席");
        CheckArmyPane(right, "gb", "nap", "英军");
        Shot("u_waterloo");
        foreach (var t in ClickIn(right.Tools, "普鲁士")) yield return t;
        CheckArmyPane(right, "pr", "nap", "普鲁士军");
        foreach (var t in ClickIn(left.Tools, "法国 2")) yield return t;
        CheckArmyPane(left, "fr", "nap", "法军第二席");
        Shot("u_waterloo_allies");

        foreach (var t in ClickIn(left, "清空")) yield return t;
        var cleared = Lineup();
        Ok(cleared.Allies[0][0].Army.Count == 0 && SameArmy(cleared.Army[0], preset.Army[0]),
            "清空法国第二席不动第一席");
        foreach (var t in ClickIn(left.Tools, "法国 1 · 你")) yield return t;
        foreach (var t in Push("进入部署")) yield return t;
        yield return .2f;
        Ok(Sh.State == Shell.St.Skirmish && left.S.Army.Count == 0,
            "第二席缺兵时阻止开战并定位到该席");
        if (Sh.State != Shell.St.Skirmish) yield break;
        foreach (string id in new[] { "fr_light", "fr_cuir", "fr_art6", "fr_drag" })
            foreach (var t in AddOne(left, id)) yield return t;
        var second = Lineup().Allies[0][0].Army;
        foreach (var t in ClickIn(left.Tools, "法国 1 · 你")) yield return t;
        foreach (var t in ClickIn(left, "清空")) yield return t;
        foreach (var t in Push("换成当年的双方")) yield return t;
        yield return .2f;
        cleared = Lineup();
        Ok(cleared.Army[0].Count == 0 && SameArmy(cleared.Allies[0][0].Army, second),
            "重选后法国第一席仍为空，第二席保留自配部队");
        foreach (string id in new[] { "fr_line", "fr_line", "fr_guard", "fr_art" })
            foreach (var t in AddOne(left, id)) yield return t;
        var edited = Lineup();
        Ok(edited.Army[0].GetValueOrDefault("fr_line") == 2 && edited.Allies[0][0].Army.GetValueOrDefault("fr_light") == 1 &&
            SameSeats(edited, preset, 1), "两份不同的法军编队互不干扰，英普编队不变");

        // 手动删掉一方时应允许不对称阵容。再次套用战例才补上。
        foreach (var t in ClickIn(right.Tools, "普鲁士")) yield return t;
        foreach (var t in ClickIn(right.Tools, "移除")) yield return t;
        var removed = Lineup();
        Ok(removed.Allies[1].Count == 0 && removed.Nat[1] == "gb" && SameSeats(removed, edited, 0), "手动移除普军后保留二对一");
        foreach (var t in Push("换成当年的双方")) yield return t;
        yield return .2f;
        var restored = Lineup();
        Ok(TwoByTwo(restored) && SameSeats(restored, edited, 0) && SameArmy(restored.Army[1], edited.Army[1]),
            "重新补入普军，保留两支法军与英军");
        foreach (var t in ClickIn(left.Tools, "＋ 盟国")) yield return t;
        Ok(Sh.HasPop, "打开盟国列表");
        foreach (var t in Push("法国")) yield return t;
        yield return .3f;
        var extra = Lineup();
        Ok(extra.Allies[0] is [{ Nat: "fr" }, { Nat: "fr" }] && SameSeats(extra, restored, 1),
            "手动添加第三支法军，英普两席不自动增加");
        Shot("u_waterloo_three");
        foreach (var t in ClickIn(left.Tools, "移除")) yield return t;
        Ok(SameSeats(Lineup(), restored, 0), "移除第三席后保留原有两支法军");

        foreach (var t in Push("我在南边")) yield return t;
        Ok(Lineup().Me == 0, "法军可在南侧");
        foreach (var t in Push("我在北边")) yield return t;
        Sh.Rebuild(); yield return .7f;
        var ready = Lineup();
        Ok(ready.Me == 1 && SameSeats(ready, restored, 0) && SameSeats(ready, restored, 1),
            "换到北侧并重开，四份编队和阵地均保留");
        Shot("u_waterloo_north");
        foreach (var t in Push("进入部署")) yield return t;
        foreach (var t in Loaded()) yield return t;
        if (Sh.State != Shell.St.Battle) yield break;
        CheckDeployment(ready);
        Ok(Sh.Play.Me == 2 && Sh.Play.S.Setup.Factions.Select(f => f.Nation).SequenceEqual(["gb", "pr", "fr", "fr"]),
            "南侧英普联军，北侧两支法军，玩家指挥法国第一席");
        Shot("u_waterloo_deploy");
        Ky(Key.Space);
        yield return 1.5f;
        Ok(!Sh.Play.Deploy && Sh.Play.S.T > 0, "滑铁卢开战后模拟推进");
        Shot("u_waterloo_battle");
    }
}
