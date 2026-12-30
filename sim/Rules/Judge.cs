using System;

namespace Era.Sim;

// 胜负，每秒判一次。战斗力 = 现在的价值 ÷ 自己开战时的价值；低于自己年代的底线就垮（1914 年以前三成四，以后三成），古今对打不用比价钱
public sealed partial class Battle
{
    public string Why; public bool Drill;                                                       // Why：为什么分出了胜负。Drill：演练，只算战斗力，不判胜负
    public float Line(Faction f) => f.Era.Modern ? .30f : .34f;                                  // 垮掉的底线
    bool? _real; bool Real { get { if (_real == null) { bool a = false, b = false; foreach (var u in Units) if (u.Cls == Cls.Gen) { if (u.Fac == 0) a = true; else b = true; } _real = Fac.Count == 2 && a && b; } return _real.Value; } } // 正式的仗两边都有主将；没有主将的是试枪、单挑的场子

    partial void JudgeX()
    {
        foreach (var f in Fac) f.Str = Share(f); StepStats(); if (Over || Fac.Count != 2) return; StepGoals(); if (Drill || !Real) return;
        var A = Fac[0]; var B = Fac[1]; float a = A.Str, b = B.Str, la = Line(A), lb = Line(B); bool nw = AllNew; int def = Defender; string N(int i) => Fac[i].Name; bool New(int i) => Fac[i].Era.Modern;
        if (a < la && b < lb) { float d = la == lb ? a - b : (a / la - b / lb) * .32f; int w = MathF.Abs(d) < .02f ? -1 : d > 0 ? 0 : 1; End(w, w < 0 ? nw ? "两边都打光了，谁也没能留在阵地上" : "两军都打光了，谁也没能留在战场上" : $"{N(w)}付出惨重代价，守住了{(New(w) ? "阵地" : "战场")}"); }
        else if (a < la || b < lb) { int l = a < la ? 0 : 1; End(1 - l, N(l) + (New(l) ? "撑不住了，全线后撤" : "士气崩溃，全线后撤")); }
        else if (def >= 0 && Goals[0].Hold >= HoldTime) End(1 - def, $"{N(1 - def)}夺下并守住了{Goals[0].Name}");
        else if (Tick >= Setup.TimeLimit * C.HZ)                                                 // 数刻数，T 一路累加有零头
        {
            string t = New(0) || New(1) ? "时间到" : "时限已到"; if (def >= 0) { End(def, (New(def) ? "时间到，" : "") + $"{N(def)}守住了{Goals[0].Name}"); return; }
            float d = a - b; int w = MathF.Abs(d) < (nw ? .04f : .05f) ? -1 : d > 0 ? 0 : 1; End(w, w < 0 ? nw ? "打到天黑，谁也没推动谁" : "天色将晚，两军各自收兵" : $"{t}，{N(w)}剩下的兵力更多");
        }
    }
    void End(int win, string why) { Over = true; Winner = win; Why = why; if (win >= 0) Fac[1 - win].Out = true; Say(new Ev { T = EvT.Over, A = win, S = why, Fac = 255 }); }

    // 还剩几成。只有飞机、只有主将这类没有价值可算的军队，按剩下的人和飞机算
    float Share(Faction f)
    {
        if (f.Str0 > 0) return Strength(f) / f.Str0; int n = 0, n0 = 0; foreach (var u in f.Units) { n0 += u.N0; if (u.State is UState.Ok or UState.Wait) n += u.N; } return n0 > 0 ? (float)n / n0 : 0;
    }
}
