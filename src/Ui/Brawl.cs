using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;
using Rule = Era.Sim.Rule;
using Sky = Era.Sim.Sky;

namespace Era.Ui;

// 大乱斗：二到八方，每方自己的国家、年代、队伍、资金、颜色；任意地图。头一回打开是一对一。
// 一对一时和遭遇战一样，左右各一栏配兵；三方以上一方一行，有队的按队归在一起。只有两队时能选遭遇还是攻守
public partial class BrawlPage : Control
{
    readonly Shell _sh; readonly BrawlCfg C0; HBoxContainer _body; MapView _mv; Label _desc, _sum, _goal; Button _add, _go; Control _ruleRow, _posRow; readonly List<(Button b, string v)> _rule = [], _pos = []; readonly List<(Button b, int n, bool two)> _split = []; readonly List<(Label num, Label over)> _lab = []; readonly List<(Label l, int team)> _heads = []; ArmyPane[] _p; uint _seed = (uint)System.Random.Shared.Next(1, 1 << 30); static readonly GameDb Db = GameDb.Get; static readonly System.Random Rnd = new();
    public static readonly Color[] Pal = Skirmish.Palette.Select(p => new Color(p.r, p.g, p.b)).ToArray(); static readonly string[] PalN = ["蓝", "红", "绿", "黄", "紫", "青", "橙", "白"];
    List<SideCfg> L => C0.Sides; SideCfg Me => L.Find(s => s.Human); bool Wide => _sh.Rig.Size.X > 1700;

    public BrawlPage(Shell sh)
    {
        _sh = sh; MouseFilter = MouseFilterEnum.Stop; C0 = Prefs.LoadLast<BrawlCfg>("brawl"); Check(); if (sh.TakeSeats() is { } q) Take(q); var v = this.Add(Look.Margin(14, Prefs.Fps ? 28 : 12, 14, 12)).Full().Add(Look.Col(10)); var h = v.Add(Look.Row(10)); h.AddChild(Look.Push("返回", () => _sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); h.AddChild(Look.Text("大乱斗", 30, null, Look.Black)); h.AddChild(sh.LandSea(false, () => L.Select(s => new Era.Sim.Sea.SeaMelee.Seat(s.Team, s.Human, s.Skill, s.Color)).ToList())); h.AddChild(Look.Gap(6, 0));
        // 几方、怎么分队
        var sc = h.Add(Look.Scroll(true)); sc.Fill(); sc.CustomMinimumSize = new Vector2(0, 46); var r = sc.Add(Look.Row(3)); void T(string s) { var l = r.Add(Look.Text(s, 13, Look.Dim)); l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.Fill; r.AddChild(Look.Gap(3, 0)); } void B(string s, int n, bool two, string tip) { var b = r.Add(Look.Push(s, () => Split(n, two), "Pane", tip)); b.ToggleMode = true; b.CustomMinimumSize = new Vector2(58, 42); b.AddThemeFontSizeOverride("font_size", 16); _split.Add((b, n, two)); }
        T("两队对打"); foreach (var k in new[] { 1, 2, 3, 4 }) B($"{k}v{k}", 2 * k, true, k == 1 ? "你和一个对手" : $"两队，每队 {k} 方"); r.AddChild(Look.Gap(16, 0)); T("各打各的"); for (int n = 3; n < 9; n++) B(n + " 方", n, false, $"{n} 方混战，谁也不帮谁");
        h.AddChild(Look.Push("重抽对手", () => { var me = Me; foreach (var s in L) if (s != me) Redraw(s); C0.Map = Skirmish.Maps[Rnd.Next(Skirmish.Maps.Length)].Id; Build(); }, "Pane", "除了你自己，各方和地图都重新抽", "dice", 18)); h.AddChild(Look.Push("", _sh.Settings, "Pane", "设置", "gear", 20)); h.AddChild(Look.Push("？", _sh.Help, "Pane", "怎么操作")); _body = v.Add(Look.Row(12).Fill(true, true)); Build();
    }
    // 存档里的东西可能对不上现在的表：一样一样查
    void Check()
    {
        C0.Sides ??= []; L.RemoveAll(s => s?.Nat == null || s.Era == null || !Db.Nat.TryGetValue(s.Nat, out var n) || !Db.Era.ContainsKey(s.Era) || !n.Eras.Contains(s.Era)); if (L.Count > 8) L.RemoveRange(8, L.Count - 8);
        if (L.Count == 0) { L.Add(new SideCfg { Nat = "fr", Era = "nap", Human = true }); L.Add(new SideCfg { Nat = "ro", Era = "rr", Color = 1 }); C0.Map = "奥斯特里茨"; } while (L.Count < 2) AddSide(); if (!Skirmish.Maps.Any(m => m.Id == C0.Map)) C0.Map = Skirmish.Maps[Rnd.Next(Skirmish.Maps.Length)].Id;
        if (!Enum.TryParse<Sky>(C0.Sky, out _)) C0.Sky = "Clear"; if (!Match.Times.Any(t => t.v == C0.Minutes)) C0.Minutes = 20; if (!Match.Hours.Any(t => t.v == C0.Hour)) C0.Hour = 12; if (!Match.Sizes.Any(t => t.v == C0.Size)) C0.Size = 1; C0.Att = Math.Clamp(C0.Att, -1, 1);
        foreach (var s in L) { s.Color = Math.Clamp(s.Color, 0, 7); s.Team = Math.Clamp(s.Team, -1, 3); if (!Match.FundsL.Any(f => f.v == s.Funds)) s.Funds = Skirmish.DefaultFunds(L.Count); if (!Match.Skills.Any(k => k.v == s.Skill)) s.Skill = 1; if (s.Army != null) foreach (var k in s.Army.Keys.ToArray()) if (s.Army[k] <= 0 || !Db.Kind.ContainsKey(k) || !Db.Nat[s.Nat].Kinds.Contains(k)) s.Army.Remove(k); if (s.Army?.Count == 0) s.Army = null; }
    }

    // ---- 加减各方 ----
    // 从海战那一格换过来：几方、分队、谁指挥、多难、颜色照那边的
    void Take(List<Era.Sim.Sea.SeaMelee.Seat> a) { int was = L.Count; while (L.Count > a.Count) L.RemoveAt(L.Count - 1); if (L.Count < was) Refund(was); while (L.Count < a.Count) AddSide(); for (int i = 0; i < a.Count; i++) { var s = L[i]; s.Team = a[i].Team; s.Human = a[i].Human; s.Skill = a[i].Skill; s.Color = a[i].Color; } }
    void Redraw(SideCfg s) { int t = 0; do { var e = Db.Eras[Rnd.Next(Db.Eras.Length)]; var N = Db.Nations(e.Key).ToArray(); s.Nat = N[Rnd.Next(N.Length)].Key; s.Era = e.Key; } while (L.Any(o => o != s && o.Nat == s.Nat && o.Era == s.Era) && ++t < 30); s.Army = null; s.Pre = "bal"; }
    void AddSide() { if (L.Count >= 8) return; int was = L.Count; var s = new SideCfg { Color = Enumerable.Range(0, 8).First(i => L.All(q => q.Color != i)), Human = L.Count == 0 }; Redraw(s); s.Funds = Skirmish.DefaultFunds(was + 1); L.Add(s); Refund(was); }
    // 方数变了，默认资金跟着变；自己改过的不动
    void Refund(int was) { int a = Skirmish.DefaultFunds(was), b = Skirmish.DefaultFunds(L.Count); if (a != b) foreach (var s in L) if (s.Funds == a) { s.Funds = b; s.Army = null; } }
    // 换成 n 方。two：分成人数一样的两队；不然各打各的。原来的各方尽量留着，原来同队的尽量还在一队
    void Split(int n, bool two)
    {
        int was = L.Count; if (n == 2 && was > 2) { var me = Me ?? L[0]; var foe = L.Find(s => s != me && (s.Team < 0 || s.Team != me.Team)) ?? L.Find(s => s != me); L.RemoveAll(s => s != me && s != foe); } while (L.Count > n) L.Remove(L.FindLast(s => !s.Human)); if (L.Count < was) Refund(was); while (L.Count < n) AddSide();
        if (!two || n == 2) foreach (var s in L) s.Team = -1; else { int[] c = [0, 0]; var rest = new List<SideCfg>(); foreach (var s in L) if (s.Team is 0 or 1 && c[s.Team] < n / 2) c[s.Team]++; else rest.Add(s); foreach (var s in rest) { s.Team = c[0] <= c[1] ? 0 : 1; c[s.Team]++; } } Build();
    }

    // ---- 换成模拟要的设置 ----
    float SizeOf(SideCfg s) => Db.Era[s.Era].Modern ? 1 : C0.Size;
    Skirmish.Side Side(SideCfg s) => new() { Nation = s.Nat, Era = s.Era, Funds = s.Funds, Team = s.Team, Human = s.Human, Skill = s.Human ? 1 : s.Skill, Size = SizeOf(s), Preset = s.Pre, Army = s.Army };
    List<Skirmish.Side> All() => L.Select(Side).ToList(); int Teams => Skirmish.Teams(All()); int[] TeamOf => Skirmish.TeamOf(All());
    Dictionary<string, int> FillOf(SideCfg s, string pre) { s.Pre = pre; var a = All(); var q = a[L.IndexOf(s)]; q.Army = null; return Skirmish.Fill(q, a, ++_seed); }
    Kind[] Stock(SideCfg s) { var a = All(); return Skirmish.Kinds(a[L.IndexOf(s)], a).ToArray(); }
    // ord：第几个阵营是名单里的第几方。两队对打时先列的那一队在南边，选了北边就让另一队先来
    Skirmish.Options Opts(out int[] ord)
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(C0.Map), Seed = (uint)Rnd.Next(1, 1 << 30), Minutes = C0.Minutes, Sky = Enum.Parse<Sky>(C0.Sky), Hour = C0.Hour }; var a = All(); var t = Skirmish.TeamOf(a); bool two = t.Max() == 1; o.Rule = !two ? Rule.Brawl : C0.Att >= 0 ? Rule.Hold : Rule.Meet;
        ord = Enumerable.Range(0, a.Count).OrderBy(i => two && C0.North ? 1 - t[i] : two ? t[i] : 0).ToArray(); foreach (var i in ord) { a[i].Attacker = two && t[i] == C0.Att; o.Sides.Add(a[i]); } return o;
    }

    // ---- 页面 ----
    // 有队的归在一起：甲乙丙丁，然后是单干的
    void Build()
    {
        var s0 = L.Select((s, i) => (s, k: s.Team < 0 ? 100 + i : s.Team)).OrderBy(q => q.k).Select(q => q.s).ToList(); L.Clear(); L.AddRange(s0); foreach (var s in L) s.Army ??= FillOf(s, s.Pre); foreach (var c in _body.GetChildren()) c.QueueFree(); _lab.Clear(); _heads.Clear(); _p = null; _add = null;
        if (L.Count == 2) { _p = new ArmyPane[2]; for (int i = 0; i < 2; i++) _p[i] = Pane(i); _body.AddChild(_p[0]); _body.AddChild(Middle(true)); _body.AddChild(_p[1]); Sync(); return; }
        var l = _body.Add(Look.Col(8).Fill(true, true)); l.SizeFlagsStretchRatio = 1.75f; var sc = l.Add(Look.Scroll()); sc.Fill(true, true); var rows = sc.Add(Look.Col(6).Fill()); var T = TeamOf; bool ally = T.Max() + 1 < L.Count; for (int i = 0; i < L.Count; i++) { if (ally && L[i].Team >= 0 && (i == 0 || L[i - 1].Team != L[i].Team) || ally && L[i].Team < 0 && (i == 0 || L[i - 1].Team >= 0)) { if (i > 0) rows.AddChild(Look.Gap(0, 2)); _heads.Add((rows.Add(Look.Text("", 16, Look.Note, Look.Serif)), L[i].Team)); } rows.AddChild(Row(i)); }
        var lb = l.Add(Look.Row(8)); _add = lb.Add(Look.Push("＋ 加一方", () => { AddSide(); Build(); })); _add.CustomMinimumSize = new Vector2(130, 40); _add.Disabled = L.Count >= 8; _sum = lb.Add(Look.Text("", 13, Look.Dim)); _sum.VerticalAlignment = VerticalAlignment.Center; _sum.SizeFlagsVertical = SizeFlags.Fill; _body.AddChild(Middle(false)); Sync();
    }
    // 地图、打法、天气这些。side：选项放在地图右边（一对一，两边是配兵栏），否则放下面
    Control Middle(bool side)
    {
        var v = Look.Col(10).Fill(true, true); BoxContainer top = side ? Look.Row(12) : Look.Col(9); if (side) v.AddChild(top); else { var p = v.Add(Look.Panel(Look.Deep, 14, 12, 14, 12)); p.Fill(true, true); p.AddChild(top); } top.Fill(true, true); _mv = top.Add(new MapView()); _mv.Loaded = Sync; _mv.Fill(true, true); _mv.CustomMinimumSize = new Vector2(260, 200);
        Container c = top; if (side) { var r = top.Add(Look.Panel(Look.Deep, 16, 12, 16, 14)); r.SizeFlagsVertical = SizeFlags.ExpandFill; r.CustomMinimumSize = new Vector2(Wide ? 380 : 330, 0); c = r.Add(Look.Scroll()).Add(Look.Col(9).Fill()); } _desc = c.Add(Look.Text("", side ? 14 : 13, Look.Body, null, true));
        var mb = c.Add(Look.Row(8)); mb.AddChild(Look.Push("换地图", () => { var m = new MapList(C0.Map); m.On = q => { C0.Map = q.Id; _sh.ClosePop(); Sync(); }; _sh.Pop("挑一张地图", m, 1180, 720); }, null, $"从 {Skirmish.Maps.Length} 张地图里挑")); mb.AddChild(Look.Push("随机地图", () => { C0.Map = Skirmish.Maps[Rnd.Next(Skirmish.Maps.Length)].Id; Sync(); }, null, null, "dice", 16));
        _rule.Clear(); _pos.Clear(); Container w = c; if (!side) w = c.Add(Look.Flow(14, 6)); _ruleRow = w.Add(Look.Seg<string>([("open", "遭遇战"), ("a", ""), ("b", "")], "open", q => { C0.Att = q == "open" ? -1 : q == "a" ? Mine : 1 - Mine; Sync(); }, _rule)); _posRow = w.Add(Look.Seg<string>([("0", ""), ("1", "")], "0", q => { C0.North = q == "1" == (Mine == 0); Sync(); }, _pos)); _goal = c.Add(Look.Text("", 13, Look.Note, null, true));
        var g = c.Add(new GridContainer { Columns = side ? 2 : 4 }); g.AddThemeConstantOverride("h_separation", side ? 10 : 8); g.AddThemeConstantOverride("v_separation", 8); void O(string n, Control o) { var b = g.Add(Look.Col(3).Fill()); b.AddChild(Look.Text(n, 12, Look.Dim)); b.AddChild(o.Fill()); } O("时限", Look.Pick(Match.Times, C0.Minutes, q => { C0.Minutes = q; Sync(); })); O("时间", Look.Pick(Match.Hours, C0.Hour, q => { C0.Hour = q; Sync(); })); O("天气", Look.Pick(Match.Skies, C0.Sky, q => { C0.Sky = q; Sync(); })); O("编制", Look.Pick(Match.Sizes, C0.Size, q => { C0.Size = q; Sync(); }));
        if (side) { _sum = v.Add(Look.Text("", 13, Look.Dim)); _sum.HorizontalAlignment = HorizontalAlignment.Center; } _go = (side ? v : c).Add(Look.Push("进入部署", Go, "Go")); if (side) { _go.CustomMinimumSize = new Vector2(300, 52); _go.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; } return v;
    }
    int Mine { get { int i = L.FindIndex(s => s.Human); return i < 0 ? 0 : TeamOf[i] is 1 ? 1 : 0; } }       // 你在两队里的哪一队；没有你就当第 0 队

    // ---- 一方的几样设置 ---- 一对一的栏里和多方的行里用的是同一套
    Button Swatch(SideCfg s) { var sw = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 30), TooltipText = $"颜色：{PalN[s.Color]}。点一下换", SizeFlagsVertical = SizeFlags.ShrinkCenter }; foreach (var q in new[] { "normal", "hover", "pressed" }) sw.AddThemeStyleboxOverride(q, Look.Box(Pal[s.Color])); sw.Pressed += () => { int c = s.Color; for (int k = 1; k < 8; k++) { int n = (c + k) % 8; if (L.All(x => x.Color != n)) { s.Color = n; break; } } if (s.Color == c) { var o = L.First(x => x != s && x.Color == (c + 1) % 8); o.Color = c; s.Color = (c + 1) % 8; } Build(); }; return sw; }
    void PickNat(SideCfg s) { var k = new NationPick(s.Nat, s.Era); k.On = (n, e) => { s.Nat = n; s.Era = e; s.Army = FillOf(s, "bal"); Refit(); _sh.ClosePop(); Build(); }; _sh.Pop("挑国家和年代", k, 960, 640); }
    // 换了对手，有的兵种就用不了了
    void Refit() { foreach (var s in L) if (s.Army != null) { var ok = Stock(s).Select(k => k.Id).ToHashSet(); foreach (var k in s.Army.Keys.ToArray()) if (!ok.Contains(k)) s.Army.Remove(k); if (s.Army.Count == 0) s.Army = null; } }
    Button Dice(SideCfg s) => Look.Push("", () => { Redraw(s); Refit(); Build(); }, "Bare", "随机换一个", "dice", 18);
    Button Hand(SideCfg s) { var b = Look.Push(s.Human ? "你" : "电脑", () => { bool on = !s.Human; foreach (var x in L) x.Human = false; s.Human = on; Build(); }, "Seg", s.Human ? "你指挥这一方。再点一下交给电脑，你只观战" : "点一下，由你指挥这一方", s.Human ? "person" : "chip", 16); b.ToggleMode = true; b.ButtonPressed = s.Human; return b; }
    OptionButton Money(SideCfg s) { var b = Look.Pick(Match.FundsL, s.Funds, q => { s.Funds = q; s.Army = FillOf(s, s.Pre); if (_p != null) Build(); else Sync(); }); b.TooltipText = "资金"; return b; }
    OptionButton Skill(SideCfg s) { var b = Look.Pick(Match.Skills, s.Skill, q => { s.Skill = q; Sync(); }); b.Disabled = s.Human; b.TooltipText = "电脑打得多厉害"; return b; }

    // 一对一：左右各一栏
    ArmyPane Pane(int i)
    {
        var s = L[i]; var p = new ArmyPane(false) { Who = s.Human ? "我军" : Me != null ? "敌军" : Db.Nat[s.Nat].Name, Say = t => _sh.Say(t), Unit = SizeOf(s), Changed = Sync, Fill = pre => FillOf(s, pre) }; p.CustomMinimumSize = new Vector2(Wide ? 392 : 340, 0); var a = p.Tools.Add(Look.Row(4)); var b = a.Add(Look.Push("换国家、年代", () => PickNat(s), "Seg")); b.Fill(); a.AddChild(Dice(s)); var c = p.Tools.Add(Look.Row(4)); c.AddChild(Swatch(s)); c.AddChild(Hand(s).Fill()); c.AddChild(Money(s).Fill()); if (!s.Human) c.AddChild(Skill(s).Fill()); p.Set(s, s.Funds, Stock(s)); return p;
    }
    Control Row(int i)
    {
        var s = L[i]; var N = Db.Nat[s.Nat]; var E = Db.Era[s.Era]; var p = Look.Panel(Look.Deep, 12, 8, 10, 8, Pal[s.Color], 6); var r = p.Add(Look.Row(8)); void B(Control c, float w = 0) { c.SizeFlagsVertical = SizeFlags.ShrinkCenter; if (w > 0) c.CustomMinimumSize = new Vector2(w, c.CustomMinimumSize.Y); r.AddChild(c); }
        B(Swatch(s)); var nat = new Button { ThemeTypeVariation = "Bare", FocusMode = FocusModeEnum.None, TooltipText = "换国家或年代", CustomMinimumSize = new Vector2(150, 46) }; nat.Fill(); var nb = nat.Add(Look.Col(-2)).Full(); nb.OffsetLeft = 8; nb.Alignment = BoxContainer.AlignmentMode.Center; var l1 = nb.Add(Look.Text(N.Name, 18, null, Look.Serif)); l1.ClipText = true; nb.AddChild(Look.Text($"{E.Name}　{E.Yr}", 12, Look.Dim)); nat.Pressed += () => PickNat(s); r.AddChild(nat);
        B(Dice(s)); B(Hand(s), 84); var tm = Look.Pick(Match.Teams.Select((t, k) => (k - 1, t)).ToArray(), s.Team, q => { s.Team = q; Refit(); Build(); }); tm.TooltipText = "同一队的一起看、一起赢"; B(tm, 92); B(Money(s), 88); B(Skill(s), 78);
        var ar = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 42), TooltipText = "看这一方的部队，自己增减" }; var ac = ar.Add(Look.Col(-2)).Full(); ac.OffsetLeft = 10; ac.Alignment = BoxContainer.AlignmentMode.Center; var a = ac.Add(Look.Text("", 14)); var b = ac.Add(Look.Text("", 12, Look.Dim)); _lab.Add((a, b)); ar.Pressed += () => Edit(s); B(ar); B(Look.Push("", () => { int was = L.Count; L.Remove(s); Refund(was); Build(); }, "Bare", "去掉这一方", "x", 13)); return p;
    }
    void Edit(SideCfg s) { var p = new ArmyPane(false) { Who = "这一方", Say = t => _sh.Say(t), Unit = SizeOf(s), Changed = Sync, Fill = pre => FillOf(s, pre) }; p.Set(s, s.Funds, Stock(s)); _sh.Pop("部队", p, 560, 760, Sync); }

    void Sync()
    {
        var o = Opts(out var ord); int men = 0, units = 0; string why = Skirmish.WrongSides(o.Sides) ?? ""; bool alone = why != ""; var T = TeamOf; bool two = T.Max() == 1;
        for (int i = 0; i < L.Count; i++) { var s = L[i]; int n = Skirmish.CountOf(s.Army), h = Skirmish.MenOf(s.Army, SizeOf(s)), c = Skirmish.CostOf(s.Army); units += n; men += h; if (i < _lab.Count) { _lab[i].num.Text = $"{n} 支，{Look.Num(h)} 人"; _lab[i].over.Text = c > s.Funds ? $"超支 {Look.Num(c - s.Funds)}" : $"花了 {Look.Num(c)}"; _lab[i].over.AddThemeColorOverride("font_color", c > s.Funds ? Look.BadT : Look.Dim); } if (Skirmish.WrongArmy(Side(s)) is { } e) why = $"{Db.Nat[s.Nat].Name}{(n == 0 ? "" : "的部队")}{e}"; }
        foreach (var (l, t) in _heads) { var G = L.Where(s => t < 0 ? s.Team < 0 : s.Team == t).ToList(); l.Text = t < 0 ? "单干的" : $"{Match.Teams[t + 1]}{(G.Any(s => s.Human) ? "（你这边）" : "")}　{G.Count} 方，{Look.Num(G.Sum(s => Skirmish.MenOf(s.Army, SizeOf(s))))} 人"; }
        _sum.Text = (L.Count > 2 ? $"{L.Count} 方{(T.Max() + 1 < L.Count ? $"分 {T.Max() + 1} 队" : "")}，" : "") + $"{units} 支部队，{Look.Num(men)} 人" + (Me != null ? "" : "。没有人指挥：你只观战") + (why == "" ? "" : "。" + why); _sum.AddThemeColorOverride("font_color", why == "" ? Look.Dim : Look.BadT); _go.Disabled = why != ""; _go.TooltipText = why;
        string Tn(int t) => L.Count == 2 ? Db.Nat[L[t].Nat].Short ?? Db.Nat[L[t].Nat].Name : L.Where((_, i) => T[i] == t).First() is { Team: >= 0 } s ? Match.Teams[s.Team + 1] : t == 0 ? "先列的" : "后列的"; int m = Mine; _ruleRow.Visible = _posRow.Visible = two; if (two) { _rule[1].b.Text = Me != null ? "我攻敌守" : Tn(0) + "攻"; _rule[2].b.Text = Me != null ? "敌攻我守" : Tn(1) + "攻"; _pos[0].b.Text = Me != null ? "我在南边" : Tn(0) + "在南边"; _pos[1].b.Text = Me != null ? "我在北边" : Tn(0) + "在北边"; string v = C0.Att < 0 ? "open" : C0.Att == m ? "a" : "b"; foreach (var (b, k) in _rule) b.SetPressedNoSignal(k == v); string w = C0.North == (m == 0) ? "1" : "0"; foreach (var (b, k) in _pos) b.SetPressedNoSignal(k == w); }
        bool even = two && T.Count(t => t == 0) * 2 == L.Count, solo = T.Max() + 1 == L.Count; foreach (var (b, n, q) in _split) { bool on = n == L.Count && (q ? even : solo && n > 2); b.SetPressedNoSignal(on); b.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); }
        var map = o.Map; _desc.Text = Txt.Map(map.Id) + "。" + map.Text; _mv.Show(o, ord.Select(i => Pal[L[i].Color]).ToArray(), ord.Select(i => Db.Nat[L[i].Nat].Short ?? Db.Nat[L[i].Nat].Name).ToArray(), Array.FindIndex(ord, i => L[i].Human)); _goal.Text = alone ? "" : Txt.Goal(o, Array.FindIndex(ord, i => L[i].Human), _mv.Now?.Point?.Name) + Txt.Dim(o); Prefs.SaveLast("brawl", C0);
    }
    void Go()
    {
        var o = Opts(out var ord); int me = Array.FindIndex(ord, i => L[i].Human), t = Skirmish.Teams(o.Sides), n = L.Count; string Nm(int i) => Db.Nat[L[i].Nat].Name; string title = n == 2 ? $"{Nm(0)}对{Nm(1)}" : t == n ? $"{n} 方大乱斗" : t == 2 ? $"{TeamOf.Count(q => q == 0)} 对 {TeamOf.Count(q => q == 1)} 大乱斗" : $"{n} 方分 {t} 队大乱斗";
        _sh.Begin(new Match { O = o, Me = me, Title = title, Goal = _goal.Text, Cols = ord.Select(i => Pal[L[i].Color]).ToArray(), Brawl = true });
    }
}
