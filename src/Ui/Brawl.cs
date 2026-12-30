using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;
using Rule = Era.Sim.Rule;
using Sky = Era.Sim.Sky;

namespace Era.Ui;

// 大乱斗：二到八方，每方自己的国家、年代、队伍、资金、颜色；任意地图
public partial class BrawlPage : Control
{
    readonly Shell _sh; readonly BrawlCfg C0; VBoxContainer _rows; MapView _mv; Label _desc, _sum, _goal; Button _add, _go; readonly List<(Label num, Label over)> _lab = []; uint _seed = (uint)System.Random.Shared.Next(1, 1 << 30); static readonly GameDb Db = GameDb.Get; static readonly System.Random Rnd = new();
    public static readonly Color[] Pal = Skirmish.Palette.Select(p => new Color(p.r, p.g, p.b)).ToArray(); static readonly string[] PalN = ["蓝", "红", "绿", "黄", "紫", "青", "橙", "白"];

    public BrawlPage(Shell sh)
    {
        _sh = sh; MouseFilter = MouseFilterEnum.Stop; C0 = Prefs.LoadLast<BrawlCfg>("brawl"); Check(); var v = this.Add(Look.Margin(14, Prefs.Fps ? 28 : 12, 14, 12)).Full().Add(Look.Col(10)); var h = v.Add(Look.Row(10)); h.AddChild(Look.Push("返回", () => _sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); h.AddChild(Look.Text("大乱斗", 30, null, Look.Black)); var t = h.Add(Look.Text("二到八方，哪个年代的哪个国家都行，可以重复，也可以结盟", 14, Look.Dim)); t.SizeFlagsVertical = SizeFlags.ShrinkCenter; h.AddChild(Look.Push());
        h.AddChild(Look.Push("随机填满", () => { while (C0.Sides.Count < 8) AddSide(); Build(); }, "Pane", "补到八方，国家和年代随机", "dice", 18)); h.AddChild(Look.Push("全部重抽", () => { int n = Math.Max(2, C0.Sides.Count); var keep = C0.Sides.FirstOrDefault(s => s.Human); C0.Sides.Clear(); if (keep != null) C0.Sides.Add(keep); while (C0.Sides.Count < n) AddSide(); C0.Map = Skirmish.Maps[Rnd.Next(Skirmish.Maps.Length)].Id; Build(); }, "Pane", "除了你自己，各方和地图都重新抽")); h.AddChild(Look.Push("", _sh.Settings, "Pane", "设置", "gear", 20)); h.AddChild(Look.Push("？", _sh.Help, "Pane", "怎么操作"));
        var m = v.Add(Look.Row(12).Fill(true, true)); var l = m.Add(Look.Col(8).Fill(true, true)); l.SizeFlagsStretchRatio = 1.75f; var sc = l.Add(Look.Scroll()); sc.Fill(true, true); _rows = sc.Add(Look.Col(6).Fill()); var lb = l.Add(Look.Row(8)); _add = lb.Add(Look.Push("＋ 加一方", () => { AddSide(); Build(); })); _add.CustomMinimumSize = new Vector2(130, 40); _sum = lb.Add(Look.Text("", 13, Look.Dim)); _sum.VerticalAlignment = VerticalAlignment.Center; _sum.SizeFlagsVertical = SizeFlags.Fill;
        var r = m.Add(Look.Panel(Look.Deep, 14, 12, 14, 12)); r.Fill(true, true); var rc = r.Add(Look.Col(9)); _mv = rc.Add(new MapView()); _mv.Fill(true, true); _mv.CustomMinimumSize = new Vector2(260, 220); _desc = rc.Add(Look.Text("", 13, Look.Body, null, true)); var mb = rc.Add(Look.Row(8)); mb.AddChild(Look.Push("换地图", () => { var L = new MapList(C0.Map); L.On = q => { C0.Map = q.Id; _sh.ClosePop(); Sync(); }; _sh.Pop("挑一张地图", L, 1180, 720); })); mb.AddChild(Look.Push("随机地图", () => { C0.Map = Skirmish.Maps[Rnd.Next(Skirmish.Maps.Length)].Id; Sync(); }, null, null, "dice", 16));
        var g = rc.Add(new GridContainer { Columns = 4 }); g.AddThemeConstantOverride("h_separation", 8); void L(string n, Control o) { var b = g.Add(Look.Col(3).Fill()); b.AddChild(Look.Text(n, 12, Look.Dim)); b.AddChild(o.Fill()); } L("时限", Look.Pick(Match.Times, C0.Minutes, q => { C0.Minutes = q; Sync(); })); L("时间", Look.Pick(Match.Hours, C0.Hour, q => { C0.Hour = q; Sync(); })); L("天气", Look.Pick(Match.Skies, C0.Sky, q => { C0.Sky = q; Sync(); })); L("编制", Look.Pick(Match.Sizes, C0.Size, q => { C0.Size = q; Sync(); })); _goal = rc.Add(Look.Text("", 12, Look.Note, null, true)); _go = rc.Add(Look.Push("进入部署", Go, "Go")); Build();
    }
    void Check()
    {
        C0.Sides ??= []; C0.Sides.RemoveAll(s => s?.Nat == null || s.Era == null || !Db.Nat.TryGetValue(s.Nat, out var n) || !Db.Era.ContainsKey(s.Era) || !n.Eras.Contains(s.Era)); if (C0.Sides.Count > 8) C0.Sides.RemoveRange(8, C0.Sides.Count - 8); if (C0.Sides.Count == 0) { foreach (var (n, e) in new[] { ("fr", "nap"), ("ro", "rr"), ("xd", "w2"), ("jp", "dis") }) if (Db.Nat.TryGetValue(n, out var q) && q.Eras.Contains(e)) C0.Sides.Add(new SideCfg { Nat = n, Era = e, Color = C0.Sides.Count }); C0.Sides[0].Human = true; foreach (var s in C0.Sides) s.Funds = Match.Def(C0.Sides.Count); }
        while (C0.Sides.Count < 2) AddSide(); if (!Skirmish.Maps.Any(m => m.Id == C0.Map)) C0.Map = Skirmish.Maps[Rnd.Next(Skirmish.Maps.Length)].Id; if (!Enum.TryParse<Sky>(C0.Sky, out _)) C0.Sky = "Clear"; if (!Match.Times.Any(t => t.v == C0.Minutes)) C0.Minutes = 20; if (!Match.Hours.Any(t => t.v == C0.Hour)) C0.Hour = 12; if (!Match.Sizes.Any(t => t.v == C0.Size)) C0.Size = 1; foreach (var s in C0.Sides) { s.Color = Math.Clamp(s.Color, 0, 7); s.Team = Math.Clamp(s.Team, -1, 3); if (!Match.FundsL.Any(f => f.v == s.Funds)) s.Funds = Match.Def(C0.Sides.Count); if (s.Army != null) foreach (var k in s.Army.Keys.ToArray()) if (!Db.Kind.ContainsKey(k) || !Db.Nat[s.Nat].Kinds.Contains(k)) s.Army.Remove(k); }
    }
    void AddSide()
    {
        if (C0.Sides.Count >= 8) return; int was = Match.Def(C0.Sides.Count); Era.Sim.Era e; Nation n; int t = 0; do { e = Db.Eras[Rnd.Next(Db.Eras.Length)]; var L = Db.Nations(e.Key).ToArray(); n = L[Rnd.Next(L.Length)]; } while (C0.Sides.Any(s => s.Nat == n.Key && s.Era == e.Key) && ++t < 30); int c = Enumerable.Range(0, 8).First(i => C0.Sides.All(s => s.Color != i)); C0.Sides.Add(new SideCfg { Nat = n.Key, Era = e.Key, Color = c, Human = C0.Sides.Count == 0 }); Refund(was);
    }
    // 方数变了，默认资金跟着变；自己改过的不动
    void Refund(int was) { int d = Match.Def(C0.Sides.Count); foreach (var s in C0.Sides) if (s.Funds == was || s == C0.Sides[^1]) { if (s.Funds != d) s.Army = null; s.Funds = d; } }
    float SizeOf(SideCfg s) => Db.Era[s.Era].Modern ? 1 : C0.Size;
    Skirmish.Side Side(SideCfg s) => new() { Nation = s.Nat, Era = s.Era, Funds = s.Funds, Team = s.Team, Human = s.Human, Skill = s.Skill, Size = SizeOf(s), Preset = s.Pre, Army = s.Army };
    Dictionary<string, int> FillOf(SideCfg s, string pre) { s.Pre = pre; return Match.Fill(s, C0.Sides.Select(Side).ToList(), C0.Sides.IndexOf(s), ++_seed, SizeOf(s)); }

    void Build()
    {
        foreach (var c in _rows.GetChildren()) c.QueueFree(); _lab.Clear(); foreach (var s in C0.Sides) s.Army ??= FillOf(s, s.Pre); for (int i = 0; i < C0.Sides.Count; i++) _rows.AddChild(Row(i)); _add.Disabled = C0.Sides.Count >= 8; Sync();
    }
    Control Row(int i)
    {
        var s = C0.Sides[i]; var N = Db.Nat[s.Nat]; var E = Db.Era[s.Era]; var p = Look.Panel(Look.Deep, 12, 8, 10, 8, Pal[s.Color], 6); var r = p.Add(Look.Row(8)); void B(Control c, float w = 0) { c.SizeFlagsVertical = SizeFlags.ShrinkCenter; if (w > 0) c.CustomMinimumSize = new Vector2(w, c.CustomMinimumSize.Y); r.AddChild(c); }
        var sw = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(30, 30), TooltipText = $"颜色：{PalN[s.Color]}。点一下换" }; foreach (var q in new[] { "normal", "hover", "pressed" }) sw.AddThemeStyleboxOverride(q, Look.Box(Pal[s.Color])); sw.Pressed += () => { int c = s.Color; for (int k = 1; k < 8; k++) { int n = (c + k) % 8; if (C0.Sides.All(x => x.Color != n)) { s.Color = n; break; } } if (s.Color == c) { var o = C0.Sides.First(x => x != s && x.Color == (c + 1) % 8); o.Color = c; s.Color = (c + 1) % 8; } Build(); }; B(sw);
        var nat = new Button { ThemeTypeVariation = "Bare", FocusMode = FocusModeEnum.None, TooltipText = "换国家或年代", CustomMinimumSize = new Vector2(150, 46) }; nat.Fill(); var nb = nat.Add(Look.Col(-2)).Full(); nb.OffsetLeft = 8; nb.Alignment = BoxContainer.AlignmentMode.Center; var l1 = nb.Add(Look.Text(N.Name, 18, null, Look.Serif)); l1.ClipText = true; nb.AddChild(Look.Text($"{E.Name}　{E.Yr}", 12, Look.Dim)); nat.Pressed += () => { var k = new NationPick(s.Nat, s.Era); k.On = (n, e) => { s.Nat = n; s.Era = e; s.Army = FillOf(s, "bal"); _sh.ClosePop(); Build(); }; _sh.Pop("挑国家和年代", k, 960, 640); }; r.AddChild(nat);
        B(Look.Push("", () => { Era.Sim.Era e; Nation n; do { e = Db.Eras[Rnd.Next(Db.Eras.Length)]; var L = Db.Nations(e.Key).ToArray(); n = L[Rnd.Next(L.Length)]; } while (n.Key == s.Nat && e.Key == s.Era); s.Nat = n.Key; s.Era = e.Key; s.Army = FillOf(s, "bal"); Build(); }, "Bare", "随机换一个", "dice", 18));
        var hu = Look.Push(s.Human ? "你" : "电脑", () => { bool on = !s.Human; foreach (var x in C0.Sides) x.Human = false; s.Human = on; Build(); }, "Seg", s.Human ? "你指挥这一方。再点一下交给电脑，你只观战" : "点一下，由你指挥这一方", s.Human ? "person" : "chip", 16); hu.ToggleMode = true; hu.ButtonPressed = s.Human; B(hu, 84); B(Look.Pick(Match.Teams.Select((t, k) => (k - 1, t)).ToArray(), s.Team, q => { s.Team = q; Sync(); }), 92); B(Look.Pick(Match.FundsL, s.Funds, q => { s.Funds = q; s.Army = FillOf(s, s.Pre); Sync(); }), 88); var sk = Look.Pick(Match.Skills, s.Skill, q => { s.Skill = q; Sync(); }); sk.Disabled = s.Human; sk.TooltipText = "电脑打得多厉害"; B(sk, 78);
        var ar = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(150, 42), TooltipText = "看这一方的部队，自己增减" }; var ac = ar.Add(Look.Col(-2)).Full(); ac.OffsetLeft = 10; ac.Alignment = BoxContainer.AlignmentMode.Center; var a = ac.Add(Look.Text("", 14)); var b = ac.Add(Look.Text("", 12, Look.Dim)); _lab.Add((a, b)); ar.Pressed += () => Edit(s); B(ar); B(Look.Push("", () => { if (C0.Sides.Count <= 2) { _sh.Say("至少要有两方"); return; } int was = Match.Def(C0.Sides.Count); C0.Sides.Remove(s); int d = Match.Def(C0.Sides.Count); foreach (var x in C0.Sides) if (x.Funds == was && d != was) { x.Funds = d; x.Army = null; } Build(); }, "Bare", "去掉这一方", "x", 13)); return p;
    }
    void Edit(SideCfg s) { var p = new ArmyPane(false) { Who = "这一方", Say = t => _sh.Say(t), Unit = SizeOf(s), Changed = Sync }; p.Fill = pre => FillOf(s, pre); p.Set(s, s.Funds, null, null); _sh.Pop("部队", p, 560, 760, Sync); }
    void Sync()
    {
        var m = Skirmish.Map(C0.Map); int men = 0, units = 0; bool ok = true; string why = ""; for (int i = 0; i < C0.Sides.Count; i++) { var s = C0.Sides[i]; int n = Match.Count(s.Army), h = Match.Heads(s.Army, SizeOf(s)), c = Match.Cost(s.Army); units += n; men += h; if (i < _lab.Count) { _lab[i].num.Text = $"{n} 支，{Look.Num(h)} 人"; _lab[i].over.Text = c > s.Funds ? $"超支 {Look.Num(c - s.Funds)}" : $"花了 {Look.Num(c)}"; _lab[i].over.AddThemeColorOverride("font_color", c > s.Funds ? Look.BadT : Look.Dim); } if (c > s.Funds) { ok = false; why = "有一方超支了，减几支再打"; } if (n == 0) { ok = false; why = "有一方还没有部队"; } } int teams = C0.Sides.Select((s, i) => s.Team < 0 ? 100 + i : s.Team).Distinct().Count(); if (teams < 2) { ok = false; why = "全都结成一队，没有对手了"; }
        _sum.Text = $"{C0.Sides.Count} 方，{units} 支部队，{Look.Num(men)} 人" + (C0.Sides.Any(s => s.Human) ? "" : "。没有人指挥：你只观战") + (why == "" ? "" : "。" + why); _sum.AddThemeColorOverride("font_color", ok ? Look.Dim : Look.BadT); _go.Disabled = !ok; _go.TooltipText = why; _goal.Text = Txt.Goal(C0.Sides.Count > 2 ? Rule.Brawl : Rule.Meet, "", false, C0.Minutes); _desc.Text = Txt.Map(m.Id) + "。" + m.Text; _mv.N = C0.Sides.Count; _mv.Cols = C0.Sides.Select(s => Pal[s.Color]).ToArray(); _mv.Names = C0.Sides.Select(s => Db.Nat[s.Nat].Short ?? Db.Nat[s.Nat].Name).ToArray(); _mv.Me = C0.Sides.FindIndex(s => s.Human); _mv.Modern = C0.Sides.Any(s => Db.Era[s.Era].Modern); if (_mv.File != m.File) _mv.Set(m); _mv.QueueRedraw(); Prefs.SaveLast("brawl", C0);
    }
    void Go()
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(C0.Map), Seed = (uint)Rnd.Next(1, 1 << 30), Rule = C0.Sides.Count > 2 ? Rule.Brawl : Rule.Meet, Minutes = C0.Minutes, Sky = Enum.Parse<Sky>(C0.Sky), Hour = C0.Hour }; foreach (var s in C0.Sides) o.Sides.Add(Side(s)); var nm = new string[C0.Sides.Count]; for (int i = 0; i < nm.Length; i++) { var s = C0.Sides[i]; string n = Db.Nat[s.Nat].Name; if (C0.Sides.Count(x => x.Nat == s.Nat && x.Era == s.Era) > 1) n += PalN[s.Color]; else if (C0.Sides.Count(x => x.Nat == s.Nat) > 1) n += "（" + Db.Era[s.Era].Name + "）"; nm[i] = n; }
        _sh.Begin(new Match { O = o, Me = C0.Sides.FindIndex(s => s.Human), Title = $"{Txt.Map(o.Map.Id)}　{C0.Sides.Count} 方大乱斗", Goal = Txt.Goal(o.Rule, "", false, C0.Minutes), Cols = C0.Sides.Select(s => Pal[s.Color]).ToArray(), Names = nm, Brawl = true });
    }
}