using System;
using System.Collections.Generic;

namespace Era.Sim;

// 给界面用的参谋：选中一支队伍，打谁合算、谁碰不得。只说这一方看得见、知道的敌人；和电脑指挥官看同一张表（Lore）
public enum Odds : byte { Good, Even, Bad, Useless }                      // 合算、差不多、吃亏、打不动
public readonly record struct Tip(Unit E, Odds Odds, float Dist, float Give, float Take, float Reach, bool Melee, string Say); // Give Take：一分钟里放倒对方、自己被放倒几成（车辆是打坏的机会）；Reach 多近才打得动；Melee 靠白刃合算

public static class Advice
{
    // 这支队伍打 e 的账：现在这个距离上对射，或者贴上去打
    public static Tip On(Battle b, Unit u, Unit e)
    {
        var lo = Lore.Of(b); float d = M0.Hyp(u.X - e.X, u.Z - e.Z), reach = lo.Reach(u.K, e.K); bool air = u.Cls == Cls.Air || e.Cls == Cls.Air; if (!air && !lo.Hurts(u, e)) return new(e, Odds.Useless, d, 0, Min(lo.Rate(e, u, d)), 0, false, e.Cls == Cls.Veh ? "打不穿它，躲开或者留给能打装甲的" : "打不动");
        if (air) { bool can = u.Cls == Cls.Air ? e.Cls != Cls.Air || !b.Db.Air[u.K.Ac].Bm : lo.Hurts(u, e); return new(e, can ? Odds.Even : Odds.Useless, d, 0, 0, u.K.Range, false, can ? "够得着就能打" : "够不着天上的"); }
        float at = Math.Max(12, reach > 0 ? Math.Min(d, reach) : d), give = Min(lo.Rate(u, e, at)), take = Min(lo.Rate(e, u, at)), me = Lore.Might(u), it = Lore.Might(e); float flank = MathF.Abs(M0.Wrap(MathF.Atan2(u.X - e.X, u.Z - e.Z) - e.Dir)); bool pike = (e.Pike || e.Spear) && flank < 1.1f && u.Horse && e.State == UState.Ok, sq = e.Form == Form.Square && u.Horse, inn = e.Form == Form.Garrison && u.Horse;
        bool close = u.Cls is Cls.Inf or Cls.Cav && e.Cls != Cls.Veh, mel = close && !pike && !sq && !inn && me > it * 1.15f; float run = u.Horse ? 7 : 2.8f, cost = mel ? Min(lo.Rate(e, u, Math.Min(d, 90))) * .3f * Math.Min(1, d / run / 60) : 0;                                                    // 冲过去这一路上要挨的
        string w; Odds o; if (pike) { w = "正面是长枪，绕到侧后再冲"; o = give > .2f && give > take * 1.4f ? Odds.Even : Odds.Bad; } else if (sq) { w = "结了方阵，马冲不进去"; o = give > .2f && give > take * 1.4f ? Odds.Even : Odds.Bad; } else if (inn) { w = "躲在院子里，马进不去"; o = Odds.Bad; }
        else if (mel && cost < .25f && (give < .15f || me > it * 1.6f)) { w = e.State == UState.Rout ? "已经溃了，追上去砍" : flank > 1.6f ? "从背后冲，正是时候" : "白刃占便宜，冲上去"; o = Odds.Good; } else if (give > .12f && give > take * 1.5f) { w = d > at + 5 ? $"走到 {at:0} 米再打" : "对射占便宜，就在这儿打"; o = Odds.Good; }
        else if (give > .05f && give > take * .6f) { w = "对射差不多，找个掩体再打"; o = Odds.Even; } else if (mel && cost < .5f) { w = "贴上去才有机会，别在开阔地里磨"; o = Odds.Even; } else if (take > .3f) { w = "硬拼吃亏，借着遮挡绕过去"; o = Odds.Bad; } else { w = reach > 0 && d > reach ? $"太远，走到 {reach:0} 米以内" : "占不到便宜"; o = Odds.Bad; }
        return new(e, o, d, give, take, reach, mel, w);
    }
    static float Min(float perSec) => MathF.Min(1, perSec * 60);
    // 按合算的程度排好的目标，最多 max 个
    public static void For(Battle b, Unit u, List<Tip> into, int max = 4)
    {
        into.Clear(); if (!u.Fights) return; foreach (var e in b.Units) { if (!e.Here || e.RideIn >= 0 || !b.Foe(u, e) || e.Cls != Cls.Air && e.N < 1 || e.Veh?.Dead == true || b.Sight.Known(u.Fac, e) > 10) continue; into.Add(On(b, u, e)); }
        into.Sort((p, q) => Score(q).CompareTo(Score(p)) is var c && c != 0 ? c : p.E.Id - q.E.Id); if (into.Count > max) into.RemoveRange(max, into.Count - max); static float Score(in Tip t) => (3 - (int)t.Odds) * 100 + MathF.Min(1, t.Give) * 40 - MathF.Min(1, t.Take) * 30 - t.Dist * .12f;
    }
}
