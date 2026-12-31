using System;
using System.Linq;
using Era.Sim.Sea;
using Godot;

namespace Era.Ui.Sea;

// 要开的一场海战：设置、玩家是第几方（−1 观战）、颜色。对应陆战的 Match
public sealed class SeaMatch
{
    public SeaSkirmish.Options O; public int Me; public Color[] Cols; public string Title, When = "", Goal = ""; public bool Brawl; public SeaMeet Meet; public SeaGroups Groups; public bool Scene => O.Scenario != null; // When 标题下面那行：年份或者海名；Meet 从遭遇战页来的，名仗换一方指挥要用
    // 遭遇战页的配置变成一场仗
    public static SeaMatch Of(SeaMeet c, uint seed)
    {
        bool scene = c.Scene != "", r = c.Me == 1; var m = c.MapDef; var q = Era.Ui.Match.Pair(SeaPane.Col(c.Nat[0]), SeaPane.Col(c.Nat[1])); return new SeaMatch { O = c.Opt(seed), Me = c.Me, Meet = c, Cols = r ? [q[1], q[0]] : q, Title = scene ? "特拉法加海战" : m.Name, When = scene ? "1805 年 10 月 21 日" : SeaOpt.When(m), Goal = GoalOf(c) };
    }
    public static string GoalOf(SeaMeet c) => c.Scene != "" ? c.Me == 0 ? "拿下法西舰队。俘获、打沉越多越好，自己的船一艘抵一艘半" : "撑住战线，把尽量多的船带回加的斯" : c.Goal(Foe(c)); public static string Foe(SeaMeet c) { if (SeaOpt.ModernEra(c.Era)) return c.Nat[0] == c.Nat[1] ? "敌方舰队" : SeaShop.NatName(c.Nat[1], c.Era); string a = SeaShop.Short(c.Nat[0], c.Era), b = SeaShop.Short(c.Nat[1], c.Era); return a == b ? "敌方" + b : b; }
    // 自检和开发用的现成一仗
    public static SeaMatch Demo(bool brawl) { if (brawl) { var b = new SeaMelee(); b.Fix(5); return new SeaMatch { O = b.Opt(5), Me = b.Me, Title = "海战", Goal = b.Goal(b.Me), Brawl = true, Cols = [.. b.Sides.Select(s => BrawlPage.Pal[s.Color])] }; } var c = new SeaMeet(); c.Fix(5); return Of(c, 5); }
    // 在后台线程调用
    public SeaBattle Make() { var s = SeaSkirmish.Build(O); for (int i = 0; i < s.Fleets.Count && Cols != null; i++) { var f = s.Fleets[i]; (f.R, f.G, f.B) = (Cols[i].R, Cols[i].G, Cols[i].B); } return new SeaBattle(s); }
    public string Info() { var o = O; return SeaTxt.List([When, SeaOpt.HourName(SeaOpt.HourOf(o.Map, o.Hour)), SeaTxt.SeaSkyName(o.Sky ?? o.Map.Sky), $"限时 {SeaTxt.Mins(o.Minutes * 60)}"], "　"); }
}
