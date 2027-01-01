using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // dev=UiTest scene=hist real=1 [me=0|1] [sea=1] [stop=钟点，到了拍一张就完] [speed=30]：主菜单 → 历史战役 → 开打 → 战报 → 换一方 → 回来
    IEnumerable<float> HistLand()
    {
        Shot("u_hist_menu"); foreach (var x in Push("历史战役")) yield return x; yield return .8f; Ok(Sh.State == Shell.St.Hist && !Sh.OnSea, "进了历史战役页"); Shot("u_hist"); var seats = Walk(Sh.Root).OfType<Button>().Where(b => b.HasMeta("seat")).ToList(); Ok(seats.Count == 4, $"两场各两方可挑（{seats.Count}）");
        var all = new Rect2(Vector2.Zero, Sh.Rig.Size); Ok(seats.All(b => all.Encloses(b.GetGlobalRect())), "四个按钮都在屏幕里"); bool sea = M.Args.ContainsKey("sea"); int me = (int)M.Num("me", 1); var go = seats[(sea ? 2 : 0) + me]; foreach (var x in Tap(go.GetGlobalRect().GetCenter())) yield return x; for (int i = 0; i < 40 && Sh.State != Shell.St.Loading; i++) yield return .02f; yield return .5f; Shot("u_hist_load");
        if (sea) { foreach (var x in HistSea(me)) yield return x; yield break; }
        foreach (var x in Loaded()) yield return x; var P = Sh.Play; if (P == null) yield break; Ok(!P.Deploy && P.Paused && P.S.T == 0 && P.Me == me, "直接站好、停着，没有部署"); Ok(P.S.Setup.Story is Waterloo, "是滑铁卢的剧本"); yield return 2.5f; Shot("u_hist_start");
        Ok(P.Groups.L.Count is > 5 and < 12 && P.Groups.L.Any(g => g.Name == (me == 0 ? "大炮群" : "皮克顿师")), "按当年的师、旅编组：" + string.Join("、", P.Groups.L.Select(g => $"{g.Name}{g.Ids.Count}"))); int late = P.U.Count(u => P.Mine(u.Id) && P.S.B.U[u.Id].State == UState.Wait); Ok(late == (me == 0 ? 11 : 10), $"还在路上的 {late} 支");
        int k = First(q => q.Cls == Cls.Cav); P.Sel.Add(k); var at = P.S.B.U[k]; P.MapOrder(at.X, at.Z + (me == 0 ? -40 : 40)); yield return .4f; Ok(P.OrderOf(k).T == Ord.Move, "停着也能下令"); P.Sel.Clear(); Ky(Key.Space); yield return .5f; Ok(!P.Paused, "空格开打"); foreach (var x in HistRun(P)) yield return x; if (M.Args.ContainsKey("stop")) yield break;
        for (int i = 0; i < 400 && Sh.State != Shell.St.Result; i++) yield return .1f; Ok(Sh.State == Shell.St.Result, "出了战报"); yield return .6f; Shot("u_hist_end"); Ok(Find("换一方指挥") != null && Find("历史战役") != null, "战报上能换一方、能回去"); foreach (var x in Push("换一方指挥")) yield return x; for (int i = 0; i < 100 && Sh.State != Shell.St.Loading; i++) yield return .05f;
        foreach (var x in Loaded()) yield return x; Ok(Sh.Play?.Me == 1 - me, "换到另一方"); yield return 2.5f; Shot("u_hist_flip"); foreach (var x in HistBack()) yield return x;
    }
    IEnumerable<float> HistRun(Play P)
    {
        float stop = M.Num("stop", 0); foreach (var (t, n) in new[] { (110f, "col"), (260f, "late"), (330f, "ney"), (620f, "guard"), (760f, "pru") }) { P.SetSpeed(M.Num("speed", 30)); for (int i = 0; i < 1200 && P.S.T < t && !P.S.B.Over; i++) yield return .05f; P.SetSpeed(1); yield return .5f; Shot("u_hist_" + n); if (P.S.B.Over || stop > 0 && t >= stop) yield break; } P.SetSpeed(M.Num("speed", 30));
    }
    IEnumerable<float> HistBack() { Ky(Key.Escape); yield return .3f; foreach (var x in Push("退出这场战斗")) yield return x; yield return .8f; Ok(Sh.State == Shell.St.Hist && !Sh.OnSea, "退出来还在历史战役页"); Ky(Key.Escape); yield return .5f; Ok(Sh.State == Shell.St.Menu, "Esc 回主菜单"); }
    IEnumerable<float> HistSea(int me)
    {
        for (int i = 0; i < 3000 && Sh.State == Shell.St.Loading; i++) yield return .02f; var P = Sh.SeaPlay; Ok(Sh.State == Shell.St.Battle && P != null, "进了特拉法加"); if (P == null) yield break; Ok(P.Me == me && P.Paused && P.S.Setup.Scenario, "停着，是当年的剧本"); Ok(P.S.Setup.Fleets[0].Ships.Count(s => s.Job == Era.Sim.Sea.Job.Line) == 27 && P.S.Setup.Fleets[1].Ships.Count(s => s.Job == Era.Sim.Sea.Job.Line) == 33, $"27 对 33（连巡防舰 {P.S.Setup.Fleets[0].Ships.Count} 对 {P.S.Setup.Fleets[1].Ships.Count}）"); yield return 2.5f; Shot("u_traf_start");
        Ky(Key.Space); yield return .3f; P.SetSpeed(M.Num("speed", 30)); foreach (var (t, n) in new[] { (900f, "run"), (4200f, "cut") }) { for (int i = 0; i < 4000 && P.S.T < t && !P.S.B.Over; i++) yield return .05f; Shot("u_traf_" + n); if (M.Num("stop", 0) > 0) yield break; }
        P.S.Setup.Limit = P.S.B.T + 60; for (int i = 0; i < 600 && Sh.State != Shell.St.Result; i++) { if (P.Speed < 30 && !P.Ended) P.SetSpeed(30); yield return .1f; } Ok(Sh.State == Shell.St.Result, "出了战报"); yield return .6f; Shot("u_traf_end"); Ok(Find("历史战役") != null, "战报上能回历史战役页"); foreach (var x in Push("换一方指挥")) yield return x; for (int i = 0; i < 100 && Sh.State != Shell.St.Loading; i++) yield return .05f; for (int i = 0; i < 3000 && Sh.State == Shell.St.Loading; i++) yield return .02f; Ok(Sh.SeaPlay?.Me == 1 - me && Sh.SeaPlay.S.Setup.Scenario, "换到另一方"); yield return 2; Shot("u_traf_flip"); foreach (var x in HistBack()) yield return x;
    }
}