using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    IEnumerable<float> ModernDrill()
    {
        if (!Prefs.Frozen) { Ok(false, "需要内存存档"); yield break; }
        foreach (var x in Push("遭遇战")) yield return x;
        yield return 1.4f;
        foreach (var x in Push(GameDb.Get.Era["m0"].Name)) yield return x;
        yield return .8f;
        ArmyPane[] Panes() => Walk(Sh.Root).OfType<ArmyPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
        Ok(Panes().Length == 2 && Panes().All(p => p.S.Era == "m0"), "当前双方都使用 2000 年代的兵种");
        foreach (var f in Skirmish.Battles("m0"))
        {
            foreach (var x in Push(f.Name)) yield return x;
            yield return .22f;
            foreach (var x in Push("使用推演双方")) yield return x;
            yield return .35f;
            var now = Prefs.LoadLast<SkirmishCfg>("skirmish");
            Ok(now.Scenario && now.Map == f.MapId && now.Nat.SequenceEqual(f.Nat), f.Name + " 切换双方");
            Ok(Panes().All(p => p.S.Army.Count > 0 && !p.S.Army.Keys.Intersect(f.No).Any()), f.Name + " 限选");
            if (f.Year is 2001 or 2008 or 2010) Shot("u_m" + f.Year);
            if (f.Year == 2001)
            {
                Ok(Find("F-16C · GBU-38") == null && Find("B-52H · GBU-31") == null, "早期山谷推演没有固定翼炸弹");
                foreach (var x in Push("恢复自由选兵")) yield return x;
                yield return .25f;
                Ok(!Prefs.LoadLast<SkirmishCfg>("skirmish").Scenario, "解除年份限制");
            }
        }
        // 在最后一个剧本中点选同型机的不同挂载，验证展开详情、购物筐和实际加载使用同一套数据。
        var left = Panes()[0];
        var reset = Walk(left).OfType<Button>().First(b => b.Text == "清空");
        foreach (var x in Tap(reset.GetGlobalRect().GetCenter())) yield return x;
        foreach (var id in new[] { "ua_rif", "ua_m1", "ua_f16j", "ua_a10j", "ua_b52j" })
        {
            var k = GameDb.Get.Kind[id];
            var row = Walk(left).OfType<Button>().First(c => Walk(c).OfType<Label>().Any(l => l.Text == (J.S(k.Raw, "shop") ?? k.Label)));
            var add = Walk(row.GetParent()).OfType<Button>().First(b => b.Text == "＋");
            for (Node p = add.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(add);
            yield return .15f;
            foreach (var x in Tap(add.GetGlobalRect().GetCenter())) yield return x;
            Ok(left.S.Army.GetValueOrDefault(id) == 1, "已选 " + k.Label);
        }
        foreach (var x in Push("F-16C · GBU-38")) yield return x;
        yield return .5f;
        var last = Find("B-52H · GBU-31");
        for (Node node = last?.GetParent(); node != null; node = node.GetParent())
            if (node is ScrollContainer sc) sc.EnsureControlVisible(last);
        yield return .3f;
        Shot("u_jdam");
        foreach (var x in Push("进入部署")) yield return x;
        foreach (var x in Loaded()) yield return x;
        yield return 1;
        Shot("u_modern_deploy");
        Ok(Sh.Play.U.Count(u => u.K.Ac != null && GameDb.Get.Air[u.K.Ac].Raw.TryGetProperty("cep", out _)) == 3, "部署三种制导挂载");
        Ok(Sh.Play.U.Any(u => u.K.Nat == "ua") && Sh.Play.U.Any(u => u.K.Nat == "ur"), "部署场景包含美俄双方");
    }
}
