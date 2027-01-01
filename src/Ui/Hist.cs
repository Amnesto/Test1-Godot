using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.Ui.Sea;
using Era.View;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.Ui;

// 历史战役：照当年的地形、兵力和钟点摆好，挑一方来指挥。和遭遇战分开，主菜单上单独一个按钮。
// 陆战的剧本在 sim/Story，海战的在 sim/Sea/Mind/MindScenario.cs；这里只管选、开仗、换一方
public sealed class HistCfg { public float Skill = 1; }
public sealed class HistWar
{
    public string Key, Name, When, Info, Pic, Tell; public bool Sea; public (string name, string card, string tell, string goal)[] Side; // card 按钮的底色
    public static readonly HistWar[] All =
    [
        new()
        {
            Key = "waterloo", Name = "滑铁卢", When = "1815 年 6 月 18 日", Info = "下午 1:50 打到天黑，约十六分钟", Pic = "tex/card_wat.webp",
            Tell = "从下午一点五十打到天黑，约十六分钟。戴尔隆的纵队先上，接着是内伊的骑兵，最后是近卫军；普鲁士人正从东边赶来。援军按当天的钟点到场。",
            Side = [("指挥法军", "CardBlue", "皇帝就在身后的高地上看着。用火炮打散横队，用胸甲骑兵逼出方阵，再让纵队压上去。", "夺下拉海圣农庄和十字路口，守住 80 秒，或者打垮联军"), ("指挥英荷联军", "CardRed", "人少，但占着反斜面。藏住主力，等纵队爬上棱线再开火，重骑兵留给最要紧的一刻。", "守住十字路口和拉海圣，撑到天黑，或者打垮法军")],
        },
        new()
        {
            Key = SeaOpt.Trafalgar, Name = "特拉法加", When = "1805 年 10 月 21 日", Pic = "tex/card_traf.webp", Sea = true,
            Tell = "上午十一点三刻，西班牙外海，微风，长涌。三十三艘法西战列舰排成一条长线向北走，纳尔逊把二十七艘分成两列，正对着它的腰部开过来。六十多艘船全部按当天的舰名、炮数和船员上场。",
            Side = [("指挥英国舰队", "CardRed", "先硬着头皮挨半小时炮，冲进敌线，从船艉后面穿过去。近了，炮手的快手就是你的优势。", "天黑前俘获、打沉得越多越好，自己的船一艘抵一艘半"), ("指挥法西联合舰队", "CardBlue", "船多，炮也多，手却慢。趁他们船头朝着你、还不了手的时候狠狠干，再把前卫早点叫回来。", "撑住战线，把尽量多的船带回加的斯")],
        },
    ];
    public static HistWar Of(string key) => All.First(w => w.Key == key);

    public Match Land(int me, float skill, uint seed)
    {
        var N = GameDb.Get.Nat; var o = new Skirmish.Options { Story = Key, Map = Skirmish.Map("滑铁卢"), Seed = seed, Rule = Rule.Hold, Minutes = 16, Sky = Sky.Dull, Hour = 14 };
        for (int i = 0; i < 2; i++) o.Sides.Add(new Skirmish.Side { Nation = i == 0 ? "fr" : "gb", Era = "nap", Name = i == 0 ? "法军" : "英荷联军", Team = i, Human = i == me, Attacker = i == 0, Skill = i == me ? 1 : skill });
        return new Match { O = o, Me = me, Title = Name, Goal = Side[me].goal, Cols = Match.Pair(ArmyPane.CssCol(N["fr"]), ArmyPane.CssCol(N["gb"])), EnemyMorale = skill < .8f ? -12 : 0 };
    }
    public SeaMatch Fleet(int me, float skill, uint seed)
    {
        var o = new SeaSkirmish.Options { Scenario = Key, Map = SeaOpt.MapOf(SeaOpt.TrafalgarMap), Seed = seed, Minutes = 315, Hour = 11.75f };
        for (int i = 0; i < 2; i++) o.Sides.Add(new SeaSkirmish.Side { Nation = i == 0 ? "gb" : "fr", Era = "nap", Human = i == me, Skill = i == me ? 1 : SeaOpt.SkillOf(skill) });
        return new SeaMatch { O = o, Me = me, Title = Name, When = When, Goal = Side[me].goal, Cols = Era.Ui.Match.Pair(SeaPane.Col("gb"), SeaPane.Col("fr")) };
    }
}

public partial class Shell
{
    public void Hist() { OnSea = false; Dim(.80f); Swap(new HistPage(this), St.Hist); }
    public void BeginHist(string key, int me)
    {
        var w = HistWar.Of(key); float k = Prefs.LoadLast<HistCfg>("hist").Skill; uint seed = (uint)_rnd.Next(1, 1 << 30);
        try { if (w.Sea) BeginSea(w.Fleet(me, k, seed)); else Begin(w.Land(me, k, seed)); } catch (Exception e) { GD.PushError(e.ToString()); Say("这一仗没能打起来：" + e.Message, 8); }
    }
    // 战报上的“换一方指挥”
    public void Flip() { if (OnSea) BeginHist(_sq.O.Scenario, 1 - _sq.Me); else BeginHist(_match.O.Story, 1 - _match.Me); }
}

// 两张大卡片：上面是图，下面是那一天的情形，底下两个按钮各指挥一方，点了就开打
public partial class HistPage : Control
{
    static readonly Dictionary<string, Texture2D> _pic = [];
    public HistPage(Shell sh)
    {
        MouseFilter = MouseFilterEnum.Stop; var c = Prefs.LoadLast<HistCfg>("hist"); if (!Match.Skills.Any(k => k.v == c.Skill)) c.Skill = 1; float W = sh.GetViewport().GetVisibleRect().Size.X, side = MathF.Max(14, (W - 1480) / 2); var v = this.Add(Look.Margin(side, Prefs.Fps ? 28 : 12, side, 14)).Full().Add(Look.Col(12));
        var h = v.Add(Look.Row(10)); h.AddChild(Look.Push("返回", () => sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); h.AddChild(Look.Text("历史战役", 30, null, Look.Black)); h.AddChild(Look.Push()); var l = h.Add(Look.Text("对手", 13, Look.Dim)); l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.Fill;
        var p = h.Add(Look.Pick(Match.Skills, c.Skill, q => { c.Skill = q; Prefs.SaveLast("hist", c); })); p.TooltipText = "只改对手的本事，兵力和兵器两边都照当年"; p.SizeFlagsVertical = SizeFlags.ShrinkCenter; h.AddChild(Look.Gap(4, 0)); h.AddChild(Look.Push("", sh.Settings, "Pane", "设置", "gear", 20)); h.AddChild(Look.Push("？", sh.Help, "Pane", "怎么操作"));
        var s = v.Add(Look.Scroll()); s.Fill(true, true); var r = s.Add(Look.Row(14)); r.Fill(true, true); foreach (var w in HistWar.All) r.AddChild(Card(sh, w, W < 1250));
    }
    static Control Card(Shell sh, HistWar w, bool narrow)
    {
        var p = Look.Panel(Look.Deep, 0, 0, 0, 0); p.Fill(true, true); var v = p.Add(Look.Col(0)); if (!_pic.TryGetValue(w.Pic, out var t)) _pic[w.Pic] = t = Assets.Tex(w.Pic); var im = v.Add(new TextureRect { Texture = t, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(0, 130), MouseFilter = MouseFilterEnum.Ignore }); im.Fill(true, true);
        int m = narrow ? 14 : 22; var b = v.Add(Look.Margin(m, 14, m, m)).Add(Look.Col(10)); var h = b.Add(Look.Row(12)); h.AddChild(Look.Text(w.Name, 32, null, Look.Black)); var d = h.Add(Look.Text(w.When + (w.Sea ? "　海战" : "　陆战"), 14, Look.Note)); d.SizeFlagsVertical = SizeFlags.ShrinkEnd; d.AddThemeStyleboxOverride("normal", Look.Box(Colors.Transparent, 0, 0, 0, 6));
        b.AddChild(Look.Text(w.Tell, 14, Look.Body, null, true)); b.AddChild(Look.Gap(0, 2)); var r = b.Add(Look.Row(10)); for (int i = 0; i < 2; i++) { int me = i; r.AddChild(Seat(w.Side[i], () => sh.BeginHist(w.Key, me))); } return p;
    }
    // 一个大按钮。字有几行按钮就多高，所以字不放在按钮里面，和按钮叠在同一格
    static Control Seat((string name, string card, string tell, string goal) q, Action act)
    {
        var o = Look.Margin(0, 0, 0, 0); o.Fill(); var b = o.Add(Look.Push("", act, q.card)); b.SetMeta("seat", q.name); var v = o.Add(Look.Margin(16, 12, 16, 14)).Add(Look.Col(6)); v.AddChild(Look.Text(q.name, 20, Colors.White, Look.Serif)); v.AddChild(Look.Text(q.tell, 13, new Color(1, 1, 1, .84f), null, true)); v.AddChild(Look.Push()); v.AddChild(Look.Text("目标：" + q.goal, 13, new Color("ffe9a8"), null, true)); return o;
    }
}
