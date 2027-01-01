using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.Ui.Sea;

// 大乱斗页的海战那一格：二到八方，各选各的国家和年代。版面和 BrawlPage 一样，几方、分队、谁指挥、难度两边共用
public partial class SeaBrawl : Control
{
    readonly Shell _sh; readonly SeaMelee C0; HBoxContainer _body; SeaView _mv; Label _desc, _sum, _goal; Button _add, _go; readonly List<(Button b, int n, bool two)> _split = []; readonly List<(Label num, Label over)> _lab = []; readonly List<(Label l, int team)> _heads = []; SeaPane[] _p; uint _seed = (uint)System.Random.Shared.Next(1, 1 << 30); static readonly string[] PalN = ["蓝", "红", "绿", "黄", "紫", "青", "橙", "白"]; static Color[] Pal => BrawlPage.Pal;
    List<SeaSide> L => C0.Sides; SeaSide Me => L.Find(s => s.Human); float W => _sh.Rig.Size.X;
    public SeaBrawl(Shell sh)
    {
        _sh = sh; MouseFilter = MouseFilterEnum.Stop; C0 = Prefs.LoadLast<SeaMelee>("brawl_sea"); C0.Fix(_seed); if (sh.TakeSeats() is { } q) C0.Take(q, ++_seed); var v = this.Add(Look.Margin(14, Prefs.Fps ? 28 : 12, 14, 12)).Full().Add(Look.Col(10)); var h = v.Add(Look.Row(10)); h.AddChild(Look.Push("返回", () => _sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); h.AddChild(Look.Text("大乱斗", 30, null, Look.Black)); h.AddChild(sh.LandSea(true, () => C0.Seats())); h.AddChild(Look.Gap(4, 0));
        var sc = h.Add(Look.Scroll(true)); sc.Fill(); sc.CustomMinimumSize = new Vector2(0, 46); SeaPage.Roll(sc, 90); var r = sc.Add(Look.Row(3)); void T(string s) { var l = r.Add(Look.Text(s, 13, Look.Dim)); l.VerticalAlignment = VerticalAlignment.Center; l.SizeFlagsVertical = SizeFlags.Fill; r.AddChild(Look.Gap(3, 0)); } void B(string s, int n, bool two, string tip) { var b = r.Add(Look.Push(s, () => { C0.Split(n, two, ++_seed); Build(); }, "Pane", tip)); b.ToggleMode = true; b.CustomMinimumSize = new Vector2(58, 42); b.AddThemeFontSizeOverride("font_size", 16); _split.Add((b, n, two)); }
        T("两队对打"); foreach (var k in new[] { 1, 2, 3, 4 }) B($"{k}v{k}", 2 * k, true, k == 1 ? "你和一个对手" : $"两队，每队 {k} 方"); r.AddChild(Look.Gap(16, 0)); T("各打各的"); for (int n = 3; n < 9; n++) B(n + " 方", n, false, $"{n} 方混战，谁也不帮谁");
        h.AddChild(Look.Push("重抽对手", () => { var me = Me; foreach (var s in L) if (s != me) Redraw(s); var R = new SeaDice(++_seed); C0.Map = SeaDb.Get.Maps[(int)(R.F() * SeaDb.Get.Maps.Length)].Key; Build(); }, "Pane", "除了你自己，各方和海图都重新抽", "dice", 18)); h.AddChild(Look.Push("", _sh.Settings, "Pane", "设置", "gear", 20)); h.AddChild(Look.Push("？", () => _sh.SeaHelp(C0.Opt(7)), "Pane", "怎么操作")); _body = v.Add(Look.Row(12).Fill(true, true)); Build();
    }
    void Redraw(SeaSide s) { var R = new SeaDice(++_seed); (s.Nat, s.Era) = C0.Any(ref R); s.Pre = "bal"; s.Form = 0; s.Army = []; C0.Refill(++_seed); }

    void Build()
    {
        C0.Sort(); C0.Refill(++_seed); foreach (var c in _body.GetChildren()) c.QueueFree(); _lab.Clear(); _heads.Clear(); _p = null; _add = null; if (L.Count == 2) { _p = [Pane(0), Pane(1)]; _body.AddChild(_p[0]); _body.AddChild(Middle(true)); _body.AddChild(_p[1]); Sync(); return; }
        var l = _body.Add(Look.Col(8).Fill(true, true)); l.SizeFlagsStretchRatio = 1.75f; var sc = l.Add(Look.Scroll()); sc.Fill(true, true); var rows = sc.Add(Look.Col(6).Fill()); bool ally = C0.Teams() < L.Count; for (int i = 0; i < L.Count; i++) { if (ally && L[i].Team >= 0 && (i == 0 || L[i - 1].Team != L[i].Team) || ally && L[i].Team < 0 && (i == 0 || L[i - 1].Team >= 0)) { if (i > 0) rows.AddChild(Look.Gap(0, 2)); _heads.Add((rows.Add(Look.Text("", 16, Look.Note, Look.Serif)), L[i].Team)); } rows.AddChild(Row(i)); }
        var lb = l.Add(Look.Row(8)); _add = lb.Add(Look.Push("＋ 加一方", () => { C0.More(++_seed); Build(); })); _add.CustomMinimumSize = new Vector2(130, 40); _add.Disabled = L.Count >= SeaC.MaxFac; _sum = lb.Add(Look.Text("", 13, Look.Dim, null, true)); _sum.VerticalAlignment = VerticalAlignment.Center; _sum.SizeFlagsVertical = SizeFlags.Fill; _body.AddChild(Middle(false)); Sync();
    }
    Control Middle(bool side)
    {
        var v = Look.Col(10).Fill(true, true); BoxContainer top = side ? Look.Row(12) : Look.Col(9); if (side) v.AddChild(top); else { var p = v.Add(Look.Panel(Look.Deep, 14, 12, 14, 12)); p.Fill(true, true); p.AddChild(top); } top.Fill(true, true); _mv = top.Add(new SeaView()); _mv.Loaded = Told; _mv.Fill(true, true); _mv.CustomMinimumSize = new Vector2(side ? 220 : 260, side ? 160 : 200);
        Container c = top; if (side) { var r = top.Add(Look.Panel(Look.Deep, 16, 12, 16, 14)); r.SizeFlagsVertical = SizeFlags.ExpandFill; r.CustomMinimumSize = new Vector2(W > 1700 ? 380 : W > 1450 ? 326 : 300, 0); c = r.Add(Look.Scroll()).Add(Look.Col(9).Fill()); } _desc = c.Add(Look.Text("", side ? 14 : 13, Look.Body, null, true));
        var mb = c.Add(Look.Row(8)); mb.AddChild(Look.Push("换海图", Maps, null, $"从 {SeaDb.Get.Maps.Length} 张海图里挑，不分年代")); mb.AddChild(Look.Push("随机海图", () => { var R = new SeaDice(++_seed); C0.Map = SeaDb.Get.Maps[(int)(R.F() * SeaDb.Get.Maps.Length)].Key; Moved(); Sync(); }, null, null, "dice", 16)); _goal = c.Add(Look.Text("", 13, Look.Note, null, true));
        var g = c.Add(new GridContainer { Columns = side ? 2 : 5 }); g.AddThemeConstantOverride("h_separation", side ? 10 : 8); g.AddThemeConstantOverride("v_separation", 8); void O<T>(string n, (T v, string t)[] A, T cur, Action<T> on) { var b = g.Add(Look.Col(3).Fill()); b.AddChild(Look.Text(n, 12, Look.Dim)); var o = Look.Pick(A, cur, q => { on(q); Sync(); }); o.ClipText = true; b.AddChild(o.Fill()); }
        O("时限", SeaOpt.Times, C0.Minutes, q => C0.Minutes = q); O("时间", SeaOpt.Hours, C0.Hour, q => C0.Hour = q); O("天气", SeaOpt.Skies, C0.Sky, q => C0.Sky = q); O("风", SeaOpt.Wind, C0.Wind, q => C0.Wind = q); O("开战距离", SeaOpt.Dist, C0.Dist, q => C0.Dist = q); if (side) { _sum = v.Add(Look.Text("", 13, Look.Dim)); _sum.HorizontalAlignment = HorizontalAlignment.Center; _sum.ClipText = true; _sum.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; } _go = (side ? v : c).Add(Look.Push("开战", Go, "Go")); if (side) { _go.CustomMinimumSize = new Vector2(300, 52); _go.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; } return v;
    }
    // 从湖上换到海上，只在湖上有的船就没了
    void Moved() { foreach (var s in L) s.Army = SeaShop.Clean(s.Army, s.Nat, s.Era, C0.MapDef.Lake); C0.Refill(++_seed); if (_p != null) for (int i = 0; i < 2; i++) _p[i].Set(L[i], C0.MapDef.Lake); }
    void Maps() { var o = C0.Opt(1); var m = new SeaMapList(C0.Map, "", q => { var x = new SeaSkirmish.Options { Map = q, Seed = 1, Minutes = o.Minutes, Sep = o.Sep }; x.Sides.AddRange(o.Sides); return SeaSkirmish.Unfit(q, x); }) { Say = s => _sh.Say(s, 4) }; m.On = q => { C0.Map = q.Key; _sh.ClosePop(); Moved(); Sync(); }; _sh.Pop("挑一张海图", m, 1180, 720); }

    // ---- 一方的几样设置 ---- 一对一的栏里和多方的行里用的是同一套
    Button Swatch(SeaSide s) { var sw = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 30), TooltipText = $"颜色：{PalN[s.Color]}。点一下换", SizeFlagsVertical = SizeFlags.ShrinkCenter }; foreach (var q in new[] { "normal", "hover", "pressed" }) sw.AddThemeStyleboxOverride(q, Look.Box(Pal[s.Color])); sw.Pressed += () => { int c = s.Color; for (int k = 1; k < 8; k++) { int n = (c + k) % 8; if (L.All(x => x.Color != n)) { s.Color = n; break; } } if (s.Color == c) { var o = L.First(x => x != s && x.Color == (c + 1) % 8); o.Color = c; s.Color = (c + 1) % 8; } Build(); }; return sw; }
    void PickNat(SeaSide s) { var k = new SeaNatPick(s.Nat, s.Era) { Say = t => _sh.Say(t, 4) }; k.On = (n, e) => { s.Nat = n; s.Era = e; s.Pre = "bal"; s.Form = 0; s.Army = []; _sh.ClosePop(); Build(); }; _sh.Pop("挑国家和年代", k, 960, 640); }
    Button Dice(SeaSide s) => Look.Push("", () => { Redraw(s); Build(); }, "Bare", "随机换一个", "dice", 18);
    Button Hand(SeaSide s) { var b = Look.Push(s.Human ? "你" : "电脑", () => { bool on = !s.Human; foreach (var x in L) x.Human = false; s.Human = on; Build(); }, "Seg", s.Human ? "你指挥这一方。再点一下交给电脑，你只观战" : "点一下，由你指挥这一方", s.Human ? "person" : "chip", 16); b.ToggleMode = true; b.ButtonPressed = s.Human; return b; }
    OptionButton Money(SeaSide s) { var b = Look.Pick(SeaOpt.FundsAll, s.Funds, q => { s.Funds = q; int i = L.IndexOf(s); s.Army = C0.Fill(i, s.Pre, ++_seed); if (_p != null) _p[i].Set(s, C0.MapDef.Lake); Sync(); }); b.TooltipText = "资金"; return b; }
    OptionButton Skill(SeaSide s) { var b = Look.Pick(SeaOpt.Skills, s.Skill, q => { s.Skill = q; Sync(); }); b.Disabled = s.Human; b.TooltipText = "电脑打得多厉害。只改船员的本事，不改炮和船"; return b; }
    SeaPane Make(SeaSide s, string who) => new(false) { Tint = Pal[s.Color], Who = who, Bars = "", Say = t => _sh.Say(t, 2.8), Changed = Sync, Fill = pre => { s.Pre = pre; return C0.Fill(L.IndexOf(s), pre, ++_seed); } };
    SeaPane Pane(int i)
    {
        var s = L[i]; var p = Make(s, s.Human ? "我军" : Me != null ? "敌军" : SeaShop.Short(s.Nat, s.Era)); p.CustomMinimumSize = new Vector2(SeaPane.Wide(W), 0); var a = p.Tools.Add(Look.Row(4)); a.Add(Look.Push("换国家、年代", () => PickNat(s), "Seg")).Fill(); a.AddChild(Dice(s)); var c = p.Tools.Add(Look.Row(4)); c.AddChild(Swatch(s)); c.AddChild(Hand(s).Fill()); c.AddChild(Money(s).Fill()); if (!s.Human) c.AddChild(Skill(s).Fill()); p.Set(s, C0.MapDef.Lake); return p;
    }
    Control Row(int i)
    {
        var s = L[i]; var E = GameDb.Get.Era[s.Era]; var p = Look.Panel(Look.Deep, 12, 8, 10, 8, Pal[s.Color], 6); var r = p.Add(Look.Row(8)); void B(Control c, float w = 0) { c.SizeFlagsVertical = SizeFlags.ShrinkCenter; if (w > 0) c.CustomMinimumSize = new Vector2(w, c.CustomMinimumSize.Y); r.AddChild(c); }
        B(Swatch(s)); var nat = new Button { ThemeTypeVariation = "Bare", FocusMode = FocusModeEnum.None, TooltipText = SeaShop.NatName(s.Nat, s.Era) + "。点一下换国家或年代", CustomMinimumSize = new Vector2(150, 46) }; nat.Fill(); var nb = nat.Add(Look.Col(-2)).Full(); nb.OffsetLeft = 8; nb.Alignment = BoxContainer.AlignmentMode.Center; var l1 = nb.Add(Look.Text(SeaShop.NatName(s.Nat, s.Era), 18, null, Look.Serif)); l1.ClipText = true; l1.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; var l2 = nb.Add(Look.Text($"{SeaOpt.ShortEra(s.Era)}　{E.Yr}", 12, Look.Dim)); l2.ClipText = true; nat.Pressed += () => PickNat(s); r.AddChild(nat);
        B(Dice(s)); B(Hand(s), 84); var tm = Look.Pick(Match.Teams.Select((t, k) => (k - 1, t)).ToArray(), s.Team, q => { s.Team = q; Build(); }); tm.TooltipText = "同一队的一起看、一起赢"; B(tm, 92); B(Money(s), 88); B(Skill(s), 78);
        var ar = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 42), TooltipText = "看这一方的船，自己增减、选队形" }; var ac = ar.Add(Look.Col(-2)).Full(); ac.OffsetLeft = 10; ac.Alignment = BoxContainer.AlignmentMode.Center; var a = ac.Add(Look.Text("", 14)); a.ClipText = true; a.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; var b = ac.Add(Look.Text("", 12, Look.Dim)); _lab.Add((a, b)); ar.Pressed += () => { var q = Make(s, "这一方"); q.Set(s, C0.MapDef.Lake); _sh.Pop("舰队", q, 580, 760, Sync); }; B(ar); B(Look.Push("", () => { C0.Drop(s, ++_seed); Build(); }, "Bare", "去掉这一方", "x", 13)); return p;
    }

    int[] Team => C0.TeamOf();
    void Sync()
    {
        for (int i = 0; i < L.Count && i < _lab.Count; i++) { var s = L[i]; float c = SeaShop.Cost(s.Army); bool over = c > s.Funds + .01f; _lab[i].num.Text = $"{SeaShop.Ships(s.Army)} 艘，{SeaTxt.Num(SeaShop.Crew(s.Army))} 人"; _lab[i].over.Text = over ? $"超支 {SeaTxt.Num(c - s.Funds)}" : $"花了 {SeaTxt.Num(c)}"; _lab[i].over.AddThemeColorOverride("font_color", over ? Look.BadT : Look.Dim); }
        foreach (var (l, t) in _heads) { var G = L.Where(s => t < 0 ? s.Team < 0 : s.Team == t).ToList(); l.Text = t < 0 ? "单干的" : $"{Match.Teams[t + 1]}{(G.Any(s => s.Human) ? "（你这边）" : "")}　{G.Count} 方，{G.Sum(s => SeaShop.Ships(s.Army))} 艘"; } var T = Team; int teams = C0.Teams(); bool even = teams == 2 && T.Count(t => t == 0) * 2 == L.Count, solo = teams == L.Count; foreach (var (b, n, q) in _split) { bool on = n == L.Count && (q ? even : solo && n > 2); b.SetPressedNoSignal(on); b.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); }
        var m = C0.MapDef; _desc.Text = SeaOpt.Sum(m, C0.Sky, C0.Hour, C0.Wind, C0.Minutes) + "。" + SeaOpt.Tip(m); _goal.Text = teams < 2 ? "" : C0.Goal(C0.Me); _mv.Show(C0.Opt(7), [.. L.Select(s => Pal[s.Color])], C0.Names(), C0.Me); Told(); Prefs.SaveLast("brawl_sea", C0);
    }
    void Told()
    {
        var q = _mv.Now; string why = C0.Why(false); if (why == "" && !_mv.Busy) why = _mv.Err != "" ? "这样摆不下：" + _mv.Err : q?.Bad is { Length: > 0 } b ? "这片海打不了：" + b : ""; int teams = C0.Teams(); _sum.Text = why != "" ? why : (L.Count > 2 ? $"{L.Count} 方{(teams < L.Count ? $"分 {teams} 队" : "")}，" : "") + $"全场 {C0.Ships} 艘，{SeaTxt.Num(L.Sum(s => SeaShop.Crew(s.Army)))} 人" + (q != null && !_mv.Busy ? $"，开场相距 {SeaTxt.Far(q.Sep)}" : "") + (Me != null ? "" : "。没有人指挥：你只观战"); _sum.TooltipText = _sum.Text; _sum.AddThemeColorOverride("font_color", why == "" ? Look.Dim : Look.BadT); _go.Disabled = why != ""; _go.TooltipText = why; if (_p != null && q != null && !_mv.Busy) for (int i = 0; i < 2 && i < q.Set.Fleets.Count; i++) if (L[i].Form == 0) _p[i].AutoForm(q.Set.Fleets[i].Form);
    }
    public override void _ExitTree() => Prefs.SaveLast("brawl_sea", C0);
    void Go()
    {
        string why = C0.Why(); if (why != "") { _sh.Say(why, 4); return; } int n = L.Count, t = C0.Teams(); var N = C0.Names(); var T = Team; string title = n == 2 ? $"{N[0]}对{N[1]}" : t == n ? $"{n} 方海上大乱斗" : t == 2 ? $"{T.Count(q => q == 0)} 对 {T.Count(q => q == 1)} 海战" : $"{n} 方分 {t} 队海战";
        _sh.BeginSea(new SeaMatch { O = C0.Opt((uint)System.Random.Shared.Next(1, 1 << 30)), Me = C0.Me, Title = title, When = C0.MapDef.Name, Goal = _goal.Text, Cols = [.. L.Select(s => Pal[s.Color])], Brawl = true });
    }
}
