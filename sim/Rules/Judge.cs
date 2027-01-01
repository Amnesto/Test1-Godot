using System;
using System.Collections.Generic;

namespace Era.Sim;

// 胜负，每秒判一次。战斗力 = 现在的价值 ÷ 自己开战时的价值；低于自己年代的底线就垮（1914 年以前三成四，以后三成），古今对打不用比价钱。
// 一队的战斗力是各家的平均。哪家垮了哪家退出，剩下的部队溃散；只剩一队就结束。两家对打时和网页版的规矩一模一样
public sealed partial class Battle
{
    public string Why; public bool Drill;                                                       // Why：为什么分出了胜负。Drill：演练，只算战斗力，不判胜负
    public float Line(Faction f) => f.Era.Modern ? .30f : .34f;                                  // 垮掉的底线
    bool? _real; bool Real { get { if (_real == null) { bool all = Teams > 1; foreach (var f in Fac) { bool g = false; foreach (var u in f.Units) g |= u.Cls == Cls.Gen; all &= g; } _real = all; } return _real.Value; } } // 正式的仗各家都有主将；没有主将的是试枪、单挑的场子
    float[] _out; int[] _place; public float OutAt(int fac) => _out?[fac] ?? -1;                   // 几秒垮的，还没垮 −1
    public int PlaceOf(int fac) => _place?[fac] ?? 0;                                             // 名次，1 最好；同队同名次，打平并列第一；还没定 0
    public float TeamStr(int team) { float s = 0; int n = 0; foreach (var f in Fac) if (f.Team == team) { s += f.Str; n++; } return n > 0 ? s / n : 0; }
    bool Lost(int team) { foreach (var f in Fac) if (f.Team == team && !f.Out) return false; return true; }
    int Left() { int n = 0; foreach (var f in Fac) if (First(f) && !Lost(f.Team)) n++; return n; }

    partial void JudgeX()
    {
        foreach (var f in Fac) f.Str = Share(f); StepStats(); if (Over || Teams < 2) return;
        if (Drill || !Real) { StepGoals(); return; }
        if (_out == null) { _out = new float[Fac.Count]; Array.Fill(_out, -1); _place = new int[Fac.Count]; }
        bool down = false;
        foreach (var f in Fac) if (!f.Out && f.Str < Line(f)) { f.Out = true; _out[f.I] = T; down = true; }
        // 同一秒垮掉的部队不再贡献占点分量，仍在场的盟友可以接防。
        StepGoals();
        int left = down ? Left() : Teams;
        if (left < 2) { Finish(left); return; }
        foreach (var f in Fac) if (f.Out) Fold(f); var P = Goals.Count > 0 && Goals[0].K == GoalK.Point ? Goals[0] : null; int def = DefTeam;
        if (P != null && P.Owner >= 0 && Fac[P.Owner].Team != def && !Lost(Fac[P.Owner].Team) && P.Hold >= HoldTime) { int t = Fac[P.Owner].Team; End(t, Brawl ? $"{TeamName(t)}占住{P.Name}一分半钟" : Setup.Story?.Held ?? $"{TeamName(t)}夺下并守住了{P.Name}"); }
        else if (Tick >= Setup.TimeLimit * C.HZ)                                                 // 数刻数，T 一路累加有零头
        {
            if (def >= 0) { End(def, Setup.Story?.Dark ?? (OldIn(def) ? "" : "时间到，") + $"{TeamName(def)}守住了{P.Name}"); return; }
            float a = -1, b = -1; int w = -1; foreach (var f in Fac) if (First(f) && !Lost(f.Team)) { float s = TeamStr(f.Team); if (s > a) { b = a; a = s; w = f.Team; } else if (s > b) b = s; } bool tie = a - b < (AllNew ? .04f : .05f);
            End(tie ? -1 : w, tie ? AllNew ? Brawl ? "打到天黑，谁也没压倒谁" : "打到天黑，谁也没推动谁" : Brawl ? "天色将晚，各家各自收兵" : "天色将晚，两军各自收兵" : $"{(AnyNew ? "时间到" : "时限已到")}，{TeamName(w)}剩下的兵力{(Brawl ? "最多" : "更多")}", AllNew ? .04f : .05f);
        }
        else if (down) ExitEvents(left);
    }
    // 最后一秒等胜负和名次确定后再通知，避免先报某家退出，战报里它却还在场。
    void ExitEvents(int left = 0)
    {
        if (Fac.Count <= 2) return;
        foreach (var f in Fac) if (_out[f.I] == T)
        {
            if (!Over && Lost(f.Team)) foreach (var g in Fac) if (g.Team == f.Team) _place[g.I] = left + 1;
            string s = f.Name + Fall(f);
            Say(new Ev { T = EvT.SideOut, A = f.I, B = _place[f.I], F = f.Str, Fac = f.I, S = s });
            if (!Over) Say(new Ev { T = EvT.Msg, S = s, Fac = 255, A = -1 });
        }
    }
    bool AnyNew => Mixed || AllNew; static string Fall(Faction f) => f.Era.Modern ? "撑不住了，全线后撤" : "士气崩溃，全线后撤";
    float FallScore(int team)
    {
        float s = 0; int n = 0;
        foreach (var f in Fac) if (f.Team == team) { s += Mixed ? f.Str / (Line(f) / .32f) : f.Str; n++; }
        return s / n;
    }
    // 垮到只剩一队，或者最后几队同一秒一起垮：一起垮的比谁离底线远，差不多就平
    void Finish(int left)
    {
        if (left == 1)
        {
            // 胜方也可能同时损失一名盟友。胜因说的是退场的敌军。
            int win = -1; foreach (var f in Fac) if (!f.Out) { win = f.Team; break; }
            foreach (var f in Fac) if (f.Team != win && _out[f.I] == T)
            {
                End(win, f.Name + Fall(f) + (Brawl ? $"，{TeamName(win)}一方获胜" : "")); return;
            }
        }
        float a = -1, b = -1; int w = -1; foreach (var f in Fac)
        {
            if (!First(f)) continue; bool now = false; foreach (var g in Fac) if (g.Team == f.Team) now |= _out[g.I] == T;
            if (!now) continue; float s = FallScore(f.Team);
            if (s > a) { b = a; a = s; w = f.Team; } else if (s > b) b = s;
        }
        if (a - b < .02f) End(-1, Brawl ? "几家都打光了，谁也没能留在战场上" : AllNew ? "两边都打光了，谁也没能留在阵地上" : "两军都打光了，谁也没能留在战场上", .02f, a);
        else
        {
            // 只有最后几队同秒垮完才按余力保留胜方。盟友仍在场时，不撤销已经发生的退出。
            foreach (var f in Fac) if (f.Team == w && _out[f.I] == T) { f.Out = false; _out[f.I] = -1; }
            End(w, $"{TeamName(w)}付出惨重代价，守住了{(OldIn(w) ? "战场" : "阵地")}");
        }
    }
    // win 是赢的那一队，−1 打平；tie：打平时战斗力差多少以内算并列第一
    void End(int win, string why, float tie = 0, float fallBest = -1)
    {
        Over = true; OverT = T; Why = why; Winner = -1;
        if (win >= 0) foreach (var f in Fac) if (f.Team == win && !f.Out && (Winner < 0 || f.Str > Fac[Winner].Str)) Winner = f.I;
        // 名次：赢的在前，其次还没垮的看剩多少，垮了的看谁撑得久
        float best = 0; foreach (var f in Fac) if (!Lost(f.Team)) best = MathF.Max(best, TeamStr(f.Team)); float Since(int t) { if (!Lost(t)) return 1e6f; float m = -1; foreach (var f in Fac) if (f.Team == t) m = MathF.Max(m, _out[f.I]); return m; }
        bool Tied(int t) => fallBest >= 0 ? Since(t) == T && fallBest - FallScore(t) < tie : !Lost(t) && best - TeamStr(t) < tie;
        bool Ahead(int a, int b)
        {
            if (a == win || b == win) return a == win && b != win;
            if (win < 0) { bool x = Tied(a), y = Tied(b); if (x || y) return x && !y; }
            float p = Since(a), q = Since(b), sa = TeamStr(a), sb = TeamStr(b);
            return p != q ? p > q : sa != sb ? sa > sb : a < b;
        }
        foreach (var f in Fac) { int k = 1; foreach (var g in Fac) if (First(g) && g.Team != f.Team && Ahead(g.Team, f.Team)) k++; _place[f.I] = k; }
        ExitEvents();
        Say(new Ev { T = EvT.Over, A = Winner, S = why, Fac = 255 });
    }
    // 垮了的一家：步兵、骑兵、炮组的士气压到底，由各自的脑子溃散，也不再集合；车开回自家边上，出了战场就算走了；飞机返航
    void Fold(Faction f)
    {
        foreach (var u in f.Units)
        {
            if (u.State == UState.Gone) continue; if (u.State == UState.Wait) { u.State = UState.Gone; continue; } u.Morale = MathF.Min(u.Morale, -20); if (u.Cls != Cls.Veh && u.Cls != Cls.Air || u.State != UState.Ok) continue; float hx = Math.Clamp(f.HomeX, 20 - Half, Half - 20), hz = Math.Clamp(f.HomeZ, 20 - Half, Half - 20);
            if (u.Cls == Cls.Veh && (MathF.Max(MathF.Abs(u.X), MathF.Abs(u.Z)) > Half - 28 || M0.Hyp(u.X - hx, u.Z - hz) < 30)) { u.State = UState.Gone; for (int i = u.O; i < u.O + u.N0; i++) if (M.Alive[i] != 0) M.Set(i, Do.Off, T); } else if ((Tick / C.HZ + u.Id) % 12 == 0 || _out[f.I] == T) Cmd(u, u.Cls == Cls.Air ? Order.Of(Ord.Home) : Order.Move(hx, hz, true));
        }
    }

    // 还剩几成。只有飞机、只有主将这类没有价值可算的军队，按剩下的人和飞机算
    float Share(Faction f)
    {
        if (f.Str0 > 0) return Strength(f) / f.Str0; int n = 0, n0 = 0; foreach (var u in f.Units) { n0 += u.N0; if (u.State is UState.Ok or UState.Wait) n += u.N; } return n0 > 0 ? (float)n / n0 : 0;
    }
}
