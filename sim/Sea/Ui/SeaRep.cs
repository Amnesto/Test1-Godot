using System;
using System.Collections.Generic;
using System.Linq;

namespace Era.Sim.Sea;

// 战报。在模拟的间隙里从账上抄一份，之后画面怎么翻都不碰仗
public sealed class SeaReport
{
    public sealed class Row { public int Id, N = 1, All, Lost, Kills; public string Name, Type, Full = "", Fate, Note, Icon, Was = ""; public Tone T; public float Cost, Str; public bool Flag; }  // N 几条合成一行（成组的小艇）；Lost 死伤被俘落水；Was 史实的下场，只有特拉法加有；Note 打了多少、打沉了谁、被谁打的
    public sealed class Side { public int Fac, Team, Place, Ships, Sunk, Taken, Fled, Fit, Men, Dead, Hurt, Caught, Shots, Hits, Torps, TorpHits, Msls, MslHits, Killed, Won; public string Name, Nation, Era, By = ""; public float R, G, B, Loss, Str, OutT = -1; public bool Me, Ally, Human, Old = true; public float[] Curve = []; public Row[] Rows = []; public int Lost => Sunk + Taken; }
    public string Head, Sub, Why, Map, Scene; public float T, Hour; public int Me, Teams, Winner; public bool Watch; public Side[] Sides = []; public const float Step = SeaC.CurveEvery * SeaC.DT;

    public static SeaReport Of(SeaBattle b, int me)
    {
        var r = new SeaReport { T = b.T, Hour = b.Setup.Hour, Me = me, Teams = b.Teams, Winner = b.Winner, Why = b.Why ?? "", Map = b.Setup.Title, Watch = me < 0, Scene = b.Setup.Scenario ? SeaOpt.Trafalgar : "" }; int team = me < 0 ? -1 : b.Fac[me].Team;
        r.Sides = [.. b.Fac.Select(f =>
        {
            var q = new Side { Fac = f.I, Team = f.Team, Place = f.Place, Name = f.Name, Nation = f.Nation, Era = f.Era, R = f.R, G = f.G, B = f.B, Str = f.Str, Human = f.Human, Me = f.I == me, Ally = f.I != me && f.Team == team, Curve = [.. f.Curve], Ships = f.Ships.Length, OutT = f.OutAt < 0 ? -1 : f.OutAt * SeaC.DT }; float all = 0, gone = 0; var rows = new List<Row>();
            var by = new Dictionary<Weap, int>(); foreach (int i in f.Ships)
            {
                var s = b.Ships[i]; bool old = SeaShop.Old(s.T), taken = s.Own != s.Fac, struck = s.S is SState.Struck; bool sunk = s.S is SState.Sunk or SState.Sinking or SState.Scuttled; q.Old &= old; all += s.Cost; if (sunk) q.Sunk++; else if (taken || struck) q.Taken++; else if (s.S == SState.Fled) q.Fled++; else q.Fit++; gone += sunk || taken || struck ? s.Cost : s.S == SState.Fled ? s.Cost * .35f : 0; ref var m = ref s.Men; ref var t = ref s.Tally; int lost = m.Dead + m.Hurt + m.Taken + m.Sea;
                q.Men += m.All; q.Dead += m.Dead + m.Sea; q.Hurt += m.Hurt; q.Caught += m.Taken; q.Shots += t.Shots; q.Hits += t.Hits; q.Torps += t.TorpGo; q.TorpHits += t.TorpHit; q.Msls += t.MslGo; q.MslHits += t.MslHit; q.Killed += t.Killed; q.Won += t.Sunk + t.Took; if (sunk || taken || struck) by[t.By] = by.GetValueOrDefault(t.By) + 1;
                string who = (uint)t.ByShip < (uint)b.Ships.Length && t.ByShip != i ? SeaTxt.Nm(b.Ships[t.ByShip]) : "", took = taken ? b.Fac[s.Own].Name : ""; string fate = SeaTxt.Fated(s.S, s.F.Why, old, took, taken);
                rows.Add(new Row { Id = i, Name = SeaTxt.Nm(s), Type = SeaShop.Cut(SeaShop.Name(s.T)), Full = SeaShop.Name(s.T), Icon = SeaShop.Icon(s.T), Fate = fate, T = sunk ? Tone.Bad : taken || struck ? Tone.Warn : s.S == SState.Fled ? Tone.Plain : Tone.Good, All = m.All, Lost = lost, Kills = t.Killed, Cost = s.Cost, Str = sunk || taken || struck ? 0 : s.Str, Flag = f.Flag == i, Was = b.Setup.Scenario ? SeaTxt.W($"fate.{(f.Nation == "gb" ? "gb" : "fr")}.{SeaTxt.Nm(s).TrimEnd('号')}") : "", Note = Note(t, sunk || struck || taken ? who : "", sunk || struck ? SeaTxt.Arm(t.By) : "", old) });
            }
            q.Loss = all > 0 ? gone / all : 0; q.By = string.Join("，", by.Where(k => k.Key != Weap.None).OrderByDescending(k => k.Value).Take(4).Select(k => $"{SeaTxt.Arm(k.Key)} {k.Value}")); q.Rows = Merge(b, rows); return q;
        })];
        // 名次没人写过（提前退出、裁判还没接上）就自己排
        if (r.Sides.All(q => q.Place == 0)) Rank(r.Sides, b.Winner);
        r.Words(); return r;
    }
    static string Note(in SeaTally t, string who, string arm, bool old) => SeaTxt.List([who != "" || arm != "" ? $"{(who != "" ? $"栽在{who}手里" : "")}{(who != "" && arm != "" ? "，" : "")}{arm}" : "", t.Sunk > 0 ? $"打沉 {t.Sunk} 艘" : "", t.Took > 0 ? $"夺下 {t.Took} 艘" : "", t.Shots > 0 ? $"{(old ? "放箭" : "开炮")} {SeaTxt.Num(t.Shots)}，中 {SeaTxt.Num(t.Hits)}" : "", t.TorpGo > 0 ? $"鱼雷 {t.TorpGo}，中 {t.TorpHit}" : "", t.MslGo > 0 ? $"导弹 {t.MslGo}，中 {t.MslHit}" : "", t.Sorties > 0 ? $"出动飞机 {t.Sorties} 架次" : "", t.Rescued > 0 ? $"救起 {t.Rescued} 人" : ""], "；");
    // 裁判没排名次时自己排：赢的那队第一，还在场的比出局的靠前，在场的先比折损、折得一样多再比剩下的战力，出局的谁撑得久谁靠前。一队里最后出局的那一方算这队撑到什么时候
    public static void Rank(Side[] a, int win)
    {
        var T = a.GroupBy(q => q.Team).OrderByDescending(g => g.Key == win).ThenByDescending(g => g.Any(q => q.OutT < 0) ? 1e9f : g.Max(q => q.OutT)).ThenBy(g => g.Sum(q => q.Loss * q.Ships) / Math.Max(1, g.Sum(q => q.Ships))).ThenByDescending(g => g.Average(q => q.Curve is { Length: > 0 } c ? c[^1] : 0)).ToList(); for (int i = 0; i < T.Count; i++) foreach (var q in T[i]) q.Place = i + 1;
    }
    // 成组的小艇，同型同下场的合成一行
    static Row[] Merge(SeaBattle b, List<Row> a) { var o = new List<Row>(); foreach (var r in a) { var s = b.Ships[r.Id]; var k = s.T.Pack > 1 && !r.Flag ? o.Find(q => q.Type == r.Type && q.Fate == r.Fate && !q.Flag) : null; if (k == null) { o.Add(r); continue; } if (k.N == 1) k.Name = SeaShop.Title(SeaShop.Of(s.T), s.T).Split('、')[0]; k.N++; k.All += r.All; k.Lost += r.Lost; k.Kills += r.Kills; k.Cost += r.Cost; k.Note = ""; } return [.. o.OrderByDescending(q => q.T == Tone.Good ? 0 : 1).ThenByDescending(q => q.Cost)]; }

    void Words()
    {
        int fac = Me; if (Watch) { var w = Sides.Where(q => q.Team == Winner).ToArray(); Head = Winner < 0 || w.Length == 0 ? "不分胜负" : string.Join("、", w.Select(q => q.Name)) + (w.Length > 1 ? "赢了" : "获胜"); Sub = Why; return; }
        var me = Sides[fac]; var ours = Sides.Where(q => q.Team == me.Team).ToArray(); var them = Sides.Where(q => q.Team != me.Team).ToArray(); float a = Lossy(ours), k = Lossy(them); bool lost = ours.All(q => q.Fit == 0), wipe = them.All(q => q.Fit == 0);
        if (Scene == SeaOpt.Trafalgar) { bool gb = me.Nation == "gb"; float net = gb ? them.Sum(q => q.Lost) - ours.Sum(q => q.Lost) * 1.5f : ours.Sum(q => q.Lost) - them.Sum(q => q.Lost) * 1.5f; (Head, Sub) = Trafalgar(gb, net); return; }
        if (Teams > 2) { Head = me.Place <= 1 ? "你赢了" : $"第 {me.Place} 名"; Sub = $"{Teams} 家里{(me.Place <= 1 ? "留到最后的是你" : $"排在第 {me.Place}")}。{Why}"; return; }
        Head = Rate(a, k, lost, wipe); string lead = Why.Contains("时限") || Why.Contains("时间到") ? "时限到了，" : Why.Contains("脱离") ? "两边脱离了接触，" : ""; int left = wipe ? ours.Sum(q => q.Fit) : them.Sum(q => q.Fit); Sub = wipe && !lost ? $"对面没有能打的船了，你还剩 {left} 艘。" : lost && !wipe ? $"你没有能打的船了，对面还剩 {left} 艘。" : $"{lead}{(ours.Length > 1 ? "你们这一队" : "你")}折了 {SeaTxt.Pct(a)} 的家底，对方折了 {SeaTxt.Pct(k)}。";
    }
    static float Lossy(Side[] L) { float w = 0, s = 0; foreach (var q in L) { float c = q.Rows.Sum(r => r.Cost); w += c; s += c * q.Loss; } return w > 0 ? s / w : 0; }
    // 两队时的评语。a 我方折损、b 对方折损；lost 我方没有能打的了，wipe 对方没有
    public static string Rate(float a, float b, bool lost, bool wipe) { float k = b - a; return lost && !wipe ? a > .93f && b < .35f ? "惨败" : "战败" : wipe && !lost ? a < .25f ? "大获全胜" : "胜利" : k > .35f ? "胜利" : k > .12f ? "小胜" : k > -.12f ? "未分胜负" : k > -.35f ? "失利" : "战败"; }
    // 特拉法加：法西联合舰队失去的减去英国失去的 1.5 倍
    public static (string head, string sub) Trafalgar(bool gb, float net) => gb ? net >= 18 ? ("大获全胜", "俘获不比当年纳尔逊少。") : net >= 10 ? ("胜利", "法西舰队元气大伤，只是当年的战果还要更大。") : net >= 4 ? ("小胜", "敌人跑掉了不少，封锁还得继续。") : net > -2 ? ("未分胜负", "两边都伤得不轻，谁也没压倒谁。") : ("失利", "皇家海军在这里栽了跟头，海峡门户洞开。")
        : net <= 0 ? ("大获全胜", "历史翻了个个儿：英国舰队被打退了。") : net <= 5 ? ("胜利", "战线撑住了，大部分船能回加的斯。") : net <= 11 ? ("虽败犹荣", "比维尔纳夫当年强得多，舰队保住了一大半。") : net <= 17 ? ("失利", "和历史上差不多，舰队折了一半。") : ("惨败", "舰队就此覆没。");
}
