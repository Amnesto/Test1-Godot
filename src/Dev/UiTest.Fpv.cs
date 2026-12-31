using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // dev=UiTest scene=fpv real noback。用 fly 加测实际右键、起飞和换机。
    IEnumerable<float> FpvDrill()
    {
        var db = GameDb.Get;
        foreach (var nat in new[] { "ya", "yk", "yb", "yc", "yr", "yp" })
        {
            var k = db.Kind[nat + "_fpv"];
            Ok(Ico.Of(k) == "w_fpv" && Ico.Has(Ico.Of(k)) &&
               Txt.Desc(k).Contains($"{J.I(k.Raw, "fpv")} 架 FPV") &&
               Txt.Real(k).Any(t => t.Contains($"{k.Near:0}–{k.Range:0}") && t.Contains($"{k.Reload:0} 秒")),
               db.Nat[nat].Name + "选兵卡有无人机、数量、距离和换机时间");
        }
        var q = Mk("阿拉曼", Rule.Meet, 0, ("ya", "m2", -1), ("yr", "m2", -1));
        q.O.Sides[0].Army = new() { ["ya_fpv"] = 1, ["ya_rif"] = 1 };
        q.O.Sides[1].Army = new() { ["yr_rif"] = 2 };
        Sh.Begin(q);
        foreach (var x in Loaded()) yield return x;
        var p = Sh.Play;
        int id = First(k => k.Id == "ya_fpv"), rifle = First(k => k.Id == "ya_rif"), foe = First(k => k.Id == "yr_rif", false);
        if (id < 0 || rifle < 0 || foe < 0 || p.U[id].Brain is not SquadBrain)
        { Ok(false, "需要实兵 FPV 组和双方步兵班，请加 real"); yield break; }
        USnap Team() => p.S.B.U[id];
        p.Pick(id, false);
        int man = p.U[id].O;
        Sh.Rig.Jump(p.S.B.X[man], p.S.B.Z[man], 18, p.S.B.Dir[man] + 2.1f, .46f);
        yield return .5f;
        To(At(p.S.B.X[man], p.S.B.Z[man], .9f));
        yield return .5f;
        Ok(Team() is { FpvMax: 8, FpvStock: 8, FpvBusy: false, FpvSec: 0 } &&
           p.Tip(id)?.Contains("余机 8/8") == true, "小组快照和悬停余机一致");
        Ok(p.RangeOf(id, out float near) == 1200 && near == 30 && !p.Gunner(id), "显示内外射程，使用普通攻击");
        Ok(p.S.B.U[rifle].FpvMax == 0 && p.Tip(rifle)?.Contains("余机") == false, "普通班不显示无人机");
        var final = Team(); final.FpvBusy = true; final.FpvStock = 0;
        Ok(Txt.FpvState(final) == "操控中", "最后一架飞行中仍显示操控中");
        final.FpvBusy = false;
        Ok(Txt.FpvState(final) == "已用完", "最后一架退出才显示已用完");
        Shot("u_fpv_deploy");
        if (!M.Args.ContainsKey("fly")) yield break;

        // 把两组摆到无遮挡的平地并停火，避免自动出动抢在右键之前。
        float lane = Enumerable.Range(-14, 29).Select(k => 20f * k)
            .First(x => p.S.Ground.Los(x, -65, .6f, x, 65, .6f));
        p.S.Host.Post(b =>
        {
            foreach (var f in b.Fac) f.Cmd = null;
            foreach (var u in b.Units) u.Will = false;
            ((SquadBrain)b.Units[id].Brain).Put(lane, -65, 0);
            ((SquadBrain)b.Units[foe].Brain).Put(lane, 65, Mathf.Pi);
        });
        Ky(Key.Space);
        for (int i = 0; i < 100 && (p.Deploy || !p.S.Shown(foe) || p.S.B.T < 1); i++) yield return .05f;
        Ok(!p.Deploy && p.S.Shown(foe) && Team().FpvStock == 8 && !p.WillOf(id), "双方可见，停火时未自动出动");
        p.Pick(id, false);
        int target = p.U[foe].O;
        Sh.Rig.Jump(p.S.B.X[target], p.S.B.Z[target], 54, Mathf.Pi, .8f);
        yield return .4f;
        foreach (var x in Tap(At(p.S.B.X[target], p.S.B.Z[target], .9f), MouseButton.Right)) yield return x;
        Ok(p.Has("attack") && p.OrderOf(id).Target == foe, "右键敌军下达普通攻击命令");
        for (int i = 0; i < 140 && !Team().FpvBusy; i++) yield return .05f;
        Ok(Team() is { FpvBusy: true, FpvStock: 7, FpvSec: 0 } && p.Tip(id)?.Contains("操控中") == true, "起飞扣一架，换机倒计时尚未开始");
        if (!Team().FpvBusy) yield break;
        To(new Vector2(300, 260));
        Sh.Rig.Jump(lane, 0, 170, Mathf.Pi / 2, .76f);
        yield return .45f;
        Shot("u_fpv_flight");
        for (int i = 0; i < 250 && Team().FpvSec == 0; i++) yield return .05f;
        p.Pause(true);
        yield return .4f;
        int before = Team().FpvSec;
        Ok(before is > 0 and <= 5 && !Team().FpvBusy && p.FireWhy(id).Contains(Txt.Sec(before)), "上一架退出后才开始换机");
        Shot("u_fpv_reload");
        yield return 1.1f;
        Ok(Team().FpvSec == before, "暂停时换机倒计时不走");
        p.Pause(false);
        for (int i = 0; i < 60 && Team().FpvSec == before; i++) yield return .05f;
        Ok(Team().FpvSec < before, "继续后换机倒计时更新");
    }
}
