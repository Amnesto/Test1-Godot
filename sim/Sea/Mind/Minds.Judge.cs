using System;
using System.Collections.Generic;

namespace Era.Sim.Sea;

// 胜负：谁脱离了、哪一方退出、什么时候收场、排第几
public sealed partial class Minds
{
    public override void Judge()
    {
        bool any = false; foreach (var s in B.Ships) if (s.S is SState.Ok or SState.Prize && (s.Plan.Act == Act.Flee || s.M.Quit)) Slip(s); else s.M.OffAt = 0; Span<float> sum = stackalloc float[SeaC.MaxFac]; foreach (var s in B.Ships) if (s.S == SState.Ok && s.Own == s.Fac) sum[s.Own] += s.Cost * s.Str;
        Span<bool> up = stackalloc bool[B.Teams]; foreach (var f in B.Fac) { f.Str = f.Str0 > 0 ? sum[f.I] / f.Str0 : 0; bool can = false; foreach (var s in B.Ships) if (s.S == SState.Ok && s.Own == f.I && s.Fac == f.I) { can = true; break; } if (!can && !f.Out) { f.Out = true; f.OutAt = B.Tick; any = true; B.Say(EvT.SideOut, default, f.I, 0, f: f.Str, s: f.Name + (Ran(f.Team, f) ? "撤出了战场" : "没有能打的船了")); } if (can) up[f.Team] = true; }
        int left = 0, team = -1; for (int t = 0; t < B.Teams; t++) if (up[t]) { left++; team = t; } if (left <= 1) { string why = "同归于尽，海面上没有一条能打的船"; if (left == 1) { bool ran = false; foreach (var f in B.Fac) if (f.Team != team && Ran(f.Team, f)) ran = true; why = B.Teams > 2 ? "其余各方都退出了战斗" : ran ? "对方撤出了战场" : "对方的船沉的沉、降的降，没有能打的了"; } Finish(left == 1 ? team : -1, why); return; }
        if (B.T >= B.Setup.Limit - .01f) { Finish(Ahead(.12f), "时间到，按剩下的战力算"); return; } if (B.Setup.Scenario && Curtain()) return;
        if (B.Tick % 50 == 0 && !Facing()) _apart = B.Tick; float quiet = (B.Tick - B.LastHarm) * DT; if (B.LastHarm > 0 && !B.Setup.Scenario && (B.Tick - Math.Max(B.LastHarm, _apart)) * DT > 900) { Finish(Ahead(.12f), "够得着，一刻钟谁也伤不着谁，各自脱离"); return; } if (B.T > 1800 && (B.LastHarm > 0 ? quiet > 1400 : B.T > 3600)) Finish(Ahead(.12f), B.LastHarm > 0 ? "二十多分钟谁也没伤到谁，各自脱离" : "一个钟头谁也没够着谁，各自脱离"); _ = any;
    }
    int _apart;                                                                                      // 上一次没有哪两条敌船互相够得着是哪一步
    // 有没有两条敌船在水面上、互相知道对方在哪、有一条够得着：都这样了还一刻钟伤不着人，就是互相打不动
    bool Facing()
    {
        foreach (var s in B.Ships) { if (!s.Fights || s.Own != s.Fac || s.Under || s.T.Sub) continue; float far = MathF.Min(s.K.OpenFire, 25000); if (s.Plan.Tgt is int t && t >= 0) { var q = B.Ships[t]; if (q.Fights && B.Foe(s, q) && !q.Under && !q.T.Sub && s.To(q) < far && B.Sys.Sense.Knows(s, t, out var c) && B.Fresh(c, 60)) return true; } }
        return false;
    }
    // 这一方是跑掉的多，还是沉的、被夺的多
    bool Ran(int team, SeaFac f) { float ran = 0, lost = 0; foreach (int i in f.Ships) { var s = B.Ships[i]; if (s.S == SState.Fled && s.Own == s.Fac) ran += s.Cost; else lost += s.Cost; } return ran > lost; }

    // 跑出去了没有：离战场中心够远、又没有敌人咬着；或者周围早就没有敌人了
    // 开始撤满五分钟才谈得上走脱：下令那一刻正好在海图边上的船，不能一眨眼就没了
    void Slip(SeaShip s)
    {
        if (s.M.OffAt <= 0) s.M.OffAt = B.Tick; if (B.Tick - s.M.OffAt < 300 * SeaC.HZ) return; float r = M0.Hyp(s.P.X, s.P.Z), near = 1e9f; foreach (var q in B.Ships) { if (!q.Fights || !B.Foe(q, s)) continue; float d = q.To(s) - .4f * q.K.CloseIn; if (d < near) near = d; } float clear = MathF.Max(1000, .4f * MathF.Min(s.K.OpenFire, 25000));
        if (r > .98f * B.R && near > 400 || r > .74f * B.R && near > clear) { s.S = SState.Fled; s.Plan.Speed = 0; s.Plan.Tgt = -1; B.Leave(s); B.Say(EvT.Withdrew, s.A.O, s.Id, fac: s.Own); }
    }
    // 剩下的战力谁多：差得不到 by 就算平手（−1）
    int Ahead(float by)
    {
        Span<float> v = stackalloc float[B.Teams], all = stackalloc float[B.Teams]; foreach (var s in B.Ships) { all[B.Fac[s.Fac].Team] += s.Cost; if (s.Fights) v[B.TeamOf(s)] += s.Cost * s.Str * (s.Own == s.Fac ? 1 : .5f); } int best = -1; float a = -1, b = -1; for (int t = 0; t < B.Teams; t++) { float q = v[t] / MathF.Max(1, all[t]); if (q > a) { b = a; a = q; best = t; } else if (q > b) b = q; } return a - b > by ? best : -1;
    }
    void Finish(int team, string why)
    {
        Span<float> sc = stackalloc float[B.Teams]; for (int t = 0; t < B.Teams; t++) { float v = 0, all = 0; int last = 0; bool on = false; foreach (var f in B.Fac) if (f.Team == t) { v += f.Str * f.Str0; all += f.Str0; if (!f.Out) on = true; last = Math.Max(last, f.OutAt); } sc[t] = t == team ? 1e9f : on ? 1e6f + v / MathF.Max(1, all) : last; } foreach (var f in B.Fac) { int up = 1; for (int t = 0; t < B.Teams; t++) if (sc[t] > sc[f.Team]) up++; f.Place = up; } B.End(team, why);
    }
}
