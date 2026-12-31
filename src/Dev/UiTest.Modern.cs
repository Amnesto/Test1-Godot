using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // 近看时直接点模型，确保班里的士兵、车辆和飞机走各自的拾取路径。
    IEnumerable<float> FollowDrill()
    {
        var q = Mk("阿拉曼", Rule.Meet, 0, ("ya", "m2", -1), ("yr", "m2", -1));
        q.O.Sides[0].Army = new() { ["ya_rif"] = 1, ["ya_m1"] = 1, ["ya_ah"] = 1 };
        q.O.Sides[1].Army = new() { ["yr_rif"] = 2 };
        Sh.Begin(q);
        foreach (var x in Loaded()) yield return x;
        var p = Sh.Play; var r = Sh.Rig;
        foreach (var id in new[] { "ya_rif", "ya_m1", "ya_ah" })
        {
            int i = First(k => k.Id == id);
            if (i < 0 || !p.Anchor(i, out var at)) { Ok(false, "没有找到 " + id); continue; }
            var u = p.U[i]; bool air = u.Cls == Cls.Air;
            if (air) at.Y -= 4;
            else if (u.Cls == Cls.Veh) at.Y -= 3.2f;
            else at = p.S.Man(u.O) + Vector3.Up * .9f;
            r.Jump(at.X, at.Z, air ? 45 : 22, .6f, .8f); yield return .45f;
            var pix = r.Proj(at); var mouse = new Vector2(pix.X, pix.Y);
            Ok(p.Hud.Flags.At(mouse) < 0, id + " 点击在模型上");
            foreach (var x in Twice(mouse)) yield return x;
            Ok(r.Follow == i && r.FollowAir == air && p.Sel.SetEquals([i]), "双击跟随 " + u.Name);
            yield return .55f;
            Shot("u_follow_" + id);
            r.Pan(2, 0); yield return .1f; Ok(r.Follow < 0 && p.Sel.SetEquals([i]), "平移解除跟随并保留选择");
        }
    }

    // dev=UiTest scene=stance real noback。实际点击底栏和发送数字键，检查模拟快照里每个人的姿势。
    IEnumerable<float> StanceDrill()
    {
        var q = Mk("阿拉曼", Rule.Meet, 0, ("ya", "m2", -1), ("yr", "m2", -1));
        q.O.Sides[0].Army = new() { ["ya_rif"] = 2 };
        q.O.Sides[1].Army = new() { ["yr_rif"] = 2 };
        Sh.Begin(q);
        foreach (var x in Loaded()) yield return x;
        var p = Sh.Play;
        var ids = p.U.Where(u => p.Mine(u.Id) && u.K.Id == "ya_rif").Select(u => u.Id).ToArray();
        if (ids.Length != 2 || p.U[ids[0]].Brain is not SquadBrain) { Ok(false, "需要两个实兵步兵班，请加 real"); yield break; }
        int a = ids[0], b = ids[1], man = p.U[a].O;
        p.Pick(a, false);
        Sh.Rig.Jump(p.S.B.X[man], p.S.B.Z[man], 8, p.S.B.Dir[man] + 2.1f, .25f);
        yield return .4f;
        Button ButtonOf(string id) => Walk(Sh.Root).OfType<Button>().Single(c => c.Name == id);
        bool PoseOf(int u, Pose v) => Enumerable.Range(p.U[u].O, p.U[u].N0).All(i => p.S.B.Sta[i] == v);
        bool Lit(string id) => new[] { "sauto", "scr", "spr", "sst" }.All(k => ButtonOf(k).ButtonPressed == (id == k));
        Ky(Key.Key2); yield return .2f;
        Ok(Lit("scr"), "部署时 2 选中蹲下");
        Ky(Key.Space);
        for (int i = 0; i < 200 && p.Deploy; i++) yield return .05f;
        yield return 1.4f;
        Ok(!p.Deploy && Lit("scr") && PoseOf(a, Pose.Crouch), "开战时保留部署姿势");
        p.Pick(b, true); yield return .2f;
        Ok(Lit(null), "自动和蹲下混选时不高亮某一项");
        Ky(Key.Key2); yield return 1;
        Ok(Lit("scr") && PoseOf(a, Pose.Crouch) && PoseOf(b, Pose.Crouch), "混选后按 2 两班都蹲下");
        Ky(Key.Key2); yield return .4f;
        Ok(Lit("sauto"), "再按 2 恢复自行掩护");
        p.Pick(a, false); yield return .2f;
        foreach (bool mouse in new[] { true, false })
        {
            foreach (var (id, key, pose, name) in new[] { ("scr", Key.Key2, Pose.Crouch, "蹲下"), ("spr", Key.Key3, Pose.Prone, "趴下"), ("sst", Key.Key4, Pose.Stand, "站立") })
            {
                if (mouse) { foreach (var x in Tap(ButtonOf(id).GetGlobalRect().GetCenter())) yield return x; }
                else Ky(key);
                yield return 1.6f;
                Ok(Lit(id) && PoseOf(a, pose), (mouse ? "点击" : "按键 " + (int)(key - Key.Key0)) + " " + name + "，高亮与全班姿势一致");
                if (mouse) Shot("u_stance_" + id);
            }
            if (mouse) { foreach (var x in Tap(ButtonOf("sauto").GetGlobalRect().GetCenter())) yield return x; }
            else Ky(Key.Key1);
            yield return .3f;
            Ok(Lit("sauto"), "切回自行掩护");
        }
    }

    IEnumerable<float> ModernDrill(bool recent)
    {
        string era = recent ? "m2" : "m0";
        if (!Prefs.Frozen) { Ok(false, "需要内存存档"); yield break; }
        Prefs.SaveLast("skirmish", new SkirmishCfg { Funds = 20000 });
        foreach (var x in Push("遭遇战")) yield return x;
        yield return 1.4f;
        foreach (var x in Push(GameDb.Get.Era[era].Name)) yield return x;
        yield return .8f;
        ArmyPane[] Panes() => Walk(Sh.Root).OfType<ArmyPane>().OrderBy(p => p.GlobalPosition.X).ToArray();
        Ok(Panes().Length == 2 && Panes().All(p => p.S.Era == era), "当前双方都使用 " + era);
        foreach (var f in Skirmish.Battles(era))
        {
            foreach (var x in Push(f.Name)) yield return x;
            yield return .22f;
            foreach (var x in Push("使用推演双方")) yield return x;
            yield return .35f;
            var now = Prefs.LoadLast<SkirmishCfg>("skirmish");
            Ok(now.Scenario && now.Map == f.MapId && now.Nat.SequenceEqual(f.Nat), f.Name + " 切换双方");
            Ok(Panes().All(p => p.S.Army.Count > 0 && !p.S.Army.Keys.Intersect(f.No).Any()), f.Name + " 限选");
            if (f.Year is 2001 or 2008 or 2010 or 2020 or 2025 or 2026) Shot("u_m" + f.Year);
            if (f.Year == 2024) Shot("u_" + f.Nat[0]);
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
        foreach (var id in recent ? new[] { "ya_ran", "ya_113", "ya_uh", "ya_ch", "ya_ah", "ya_f35", "ya_b2", "ya_b2m", "ya_b52j" } : new[] { "ua_ran", "ua_mar", "ua_113", "ua_f16j", "ua_b2", "ua_b52j" })
        {
            var k = GameDb.Get.Kind[id];
            var row = Walk(left).OfType<Button>().First(c => Walk(c).OfType<Label>().Any(l => l.Text == (J.S(k.Raw, "shop") ?? k.Label)));
            var add = Walk(row.GetParent()).OfType<Button>().First(b => b.Text == "＋");
            for (Node p = add.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(add);
            yield return .15f;
            foreach (var x in Tap(add.GetGlobalRect().GetCenter())) yield return x;
            Ok(left.S.Army.GetValueOrDefault(id) == 1, "已选 " + k.Label);
        }
        if (!recent) foreach (var x in Push("F-16C · GBU-38")) yield return x;
        yield return .5f;
        var last = Find(recent ? "B-52H · 20 枚" : "B-52H · 12 枚");
        for (Node node = last?.GetParent(); node != null; node = node.GetParent())
            if (node is ScrollContainer sc) sc.EnsureControlVisible(last);
        yield return .3f;
        if (recent)
        {
            foreach (var x in Push("B-2A · GBU-57")) yield return x;
            yield return .3f;
        }
        Shot(recent ? "u_b2" : "u_jdam");
        foreach (var x in Push("进入部署")) yield return x;
        foreach (var x in Loaded()) yield return x;
        yield return 1;
        Shot(recent ? "u_recent_deploy" : "u_modern_deploy");
        Ok(Sh.Play.S.Land.Radius == LandData.WideRadius, "现代地图已扩展");
        Ok(Sh.Play.U.Count(u => u.Fac == Sh.Play.Me && u.K.Ac != null && GameDb.Get.Air[u.K.Ac].Raw.TryGetProperty("cep", out _)) == (recent ? 4 : 3), "部署全部选中的制导挂载");
        Ok(Sh.Play.U.Any(u => u.K.Nat == (recent ? "ya" : "ua")) && Sh.Play.U.Any(u => u.K.Nat == (recent ? "yr" : "ur")), "部署场景包含美俄双方");
        if (!recent) yield break;
        foreach (var id in new[] { "ya_uh", "ya_ch", "ya_ah" })
            Ok(Sh.Play.U.Any(u => u.Fac == Sh.Play.Me && u.K.Id == id), "已部署 " + id);
        var play = Sh.Play;
        Ky(Key.Space);
        for (int i = 0; i < 200 && play.Deploy; i++) yield return .05f;
        int plane = First(k => k.Id == "ya_b52j");
        Ok(plane >= 0 && !play.Deploy, "可指挥 B-52H");
        if (plane < 0) yield break;
        play.Pick(plane, false);
        Sh.Rig.Jump(0, -765, 450, Mathf.Pi, 1.04f);
        yield return .7f;
        Ky(Key.B);
        yield return .2f;
        foreach (var x in Drag(At(0, -765, 0), At(135, -765, 0), MouseButton.Left, false)) yield return x;
        Shot("u_wide_area");
        Bt(MouseButton.Left, false);
        yield return .35f;
        var order = play.OrderOf(plane);
        Ok(order.T == Ord.Bomb && order.Z < -700 && order.R is > 115 and < 155,
            $"扩展区空袭 z={order.Z:0}，半径 {order.R:0} 米");
        if (!M.Args.ContainsKey("rearm")) yield break;

        // 让本次区域空袭实际返航。观察底栏使用的同一份快照，暂停期间倒计时也应暂停。
        string Status() => Txt.Stat(play.S, plane, play.OrderOf(plane)).t;
        play.SetSpeed(4);
        for (int i = 0; i < 340 && !play.Ended && !Status().StartsWith("补弹中"); i++) yield return .1f;
        play.Pause(true);
        yield return .45f;
        string first = Status();
        Ok(first.StartsWith("补弹中") && first.Contains(':'), "返航后的轰炸机卡片 " + first);
        if (!first.StartsWith("补弹中")) yield break;
        Shot("u_rearm");
        yield return 1.2f;
        Ok(first == Status(), "暂停时补弹倒计时不走");
        play.SetSpeed(4);
        yield return 1.2f;
        string later = Status();
        Ok(later.StartsWith("补弹中") && first != later, "继续后卡片倒计时更新为 " + later);
        Shot("u_rearm_tick");
        Ky(Key.T);
        yield return .3f;
        Ok(play.Sel.Count == 1 && play.Sel.All(i => play.S.B.U[i].AirReady && i != plane), "叫飞机只选择可以出动的编队");
    }
}
