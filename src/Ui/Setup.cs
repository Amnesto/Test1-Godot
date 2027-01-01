using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;
using Rule = Era.Sim.Rule;
using Sky = Era.Sim.Sky;
using Fame = Era.Sim.Skirmish.Fame;

namespace Era.Ui;

// 遭遇战：两边各一栏配兵，中间是战场和打法
public partial class SetupPage : Control
{
    readonly Shell _sh; readonly SkirmishCfg C0; readonly ArmyPane[] _p = new ArmyPane[2]; MapView _mv; HBoxContainer _strip; Label _desc, _goal; readonly List<(Button b, string v)> _rule = [], _pos = []; Control _posRow, _size; Button _hist; OptionButton _sky; uint _seed = (uint)System.Random.Shared.Next(1, 1 << 30);
    static readonly GameDb Db = GameDb.Get;

    public SetupPage(Shell sh)
    {
        _sh = sh; MouseFilter = MouseFilterEnum.Stop; C0 = Prefs.LoadLast<SkirmishCfg>("skirmish"); Check(); var m = this.Add(Look.Margin(14, Prefs.Fps ? 28 : 12, 14, 12)).Full(); var v = m.Add(Look.Col(10)); Head(v); var h = v.Add(Look.Row(12).Fill(true, true)); bool wide = sh.Rig.Size.X > 1700; float pw = wide ? 392 : 340;
        for (int i = 0; i < 2; i++)
        {
            int k = i;
            _p[i] = new ArmyPane(true)
            {
                Say = s => _sh.Say(s), Fill = pre => FillOf(k, Current(k), pre),
                Changed = Save, NatPicked = n => Nation(k, n), CustomMinimumSize = new Vector2(pw, 0)
            };
        }
        h.AddChild(_p[0]); h.AddChild(Middle()); h.AddChild(_p[1]); Era();
    }
    // 存档里的东西可能对不上现在的表：一样一样查
    void Check()
    {
        if (!Db.Era.ContainsKey(C0.Era)) C0.Era = "nap"; C0.Nat ??= new string[2]; if (C0.Nat.Length != 2) C0.Nat = new string[2]; for (int i = 0; i < 2; i++) if (C0.Nat[i] == null || !Db.Nat.TryGetValue(C0.Nat[i], out var n) || !n.Eras.Contains(C0.Era)) C0.Nat[i] = Duo(C0.Era)[i]; if (C0.Army is not { Length: 2 }) C0.Army = new Dictionary<string, int>[2]; if (C0.Rule is not ("open" or "me" or "foe")) C0.Rule = "open"; C0.Me = C0.Me == 1 ? 1 : 0; if (!Enum.TryParse<Sky>(C0.Sky, out _)) C0.Sky = "Clear"; if (!Match.Times.Any(t => t.v == C0.Minutes)) C0.Minutes = 20; if (!Match.FundsL.Any(t => t.v == C0.Funds)) C0.Funds = 10000; if (!Match.Sizes.Any(t => t.v == C0.Size)) C0.Size = 1; if (!Match.Hours.Any(t => t.v == C0.Hour)) C0.Hour = 12; if (!Match.Skills.Any(t => t.v == C0.Skill)) C0.Skill = 1;
        if (!Skirmish.Maps.Any(q => q.Id == C0.Map)) First();
        RestoreTeams();
    }
    static string[] Duo(string era) { var (a, b) = Skirmish.DefaultPair(era); return [a, b]; }
    Fame Now => Skirmish.Battles(C0.Era).FirstOrDefault(f => f.MapId == C0.Map);
    bool IsModernDrill => Db.Era[C0.Era].Gen >= Gen.Modern00 && Now?.Hyp == true;
    void First() { var L = Skirmish.Battles(C0.Era); var f = L.FirstOrDefault(f => f.Nat[0] == C0.Nat[0] && f.Nat[1] == C0.Nat[1]) ?? L.FirstOrDefault(f => f.Nat.Contains(C0.Nat[0]) || f.Nat.Contains(C0.Nat[1])) ?? L[0]; C0.Map = f.MapId; C0.Sky = f.Sky.ToString(); C0.Me = f.South; }
    bool Modern => Db.Era[C0.Era].Modern; float SizeK => Modern ? 1 : C0.Size;
    int Budget(int i) => (int)MathF.Round(C0.Funds * (C0.Rule != "open" && C0.Rule == "me" == (i == 0) ? Now?.Ax ?? 1 : 1));

    void Head(VBoxContainer v)
    {
        var r = v.Add(Look.Row(10)); r.AddChild(Look.Push("返回", () => _sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); r.AddChild(Look.Text("遭遇战", 30, null, Look.Black)); r.AddChild(_sh.LandSeaMeet(false, () => (C0.Era, C0.Nat, C0.Skill))); r.AddChild(Look.Gap(4, 0)); var sc = r.Add(Look.Scroll(true)); sc.Fill(); sc.CustomMinimumSize = new Vector2(0, 50); var g = new ButtonGroup(); var s = sc.Add(Look.Row(3)); Button cur = null; foreach (var e in Db.Eras) { var b = Look.Push("", null, "Pane", MapList.Wrap(e.Tip)); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = e.Key == C0.Era; if (b.ButtonPressed) cur = b; b.CustomMinimumSize = new Vector2(96, 46); var c = b.Add(Look.Col(-3)).Full(); c.Alignment = BoxContainer.AlignmentMode.Center; var t = c.Add(Look.Text(e.Name, 15)); t.HorizontalAlignment = HorizontalAlignment.Center; var y = c.Add(Look.Text(e.Yr, 11, Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; float w = MathF.Max(Look.Sans.GetStringSize(Lang.T(e.Name), HorizontalAlignment.Left, -1, 15).X, Look.Sans.GetStringSize(Lang.T(e.Yr), HorizontalAlignment.Left, -1, 11).X); b.CustomMinimumSize = new Vector2(w + 22, 46); void Ink(bool on) { t.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); y.AddThemeColorOverride("font_color", on ? new Color("5a5547") : Look.Dim); } Ink(b.ButtonPressed); b.Toggled += Ink; var k = e.Key; b.Pressed += () => { if (k == C0.Era) return; C0.Era = k; C0.Nat = Duo(k); First(); ResetTeams(); Era(); }; s.AddChild(b); }
        sc.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } m && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) sc.ScrollHorizontal += ((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? -120 : 120; }; if (cur != null) Callable.From(() => { if (IsInstanceValid(sc) && IsInstanceValid(cur)) sc.EnsureControlVisible(cur); }).CallDeferred(); r.AddChild(Look.Push("", _sh.Settings, "Pane", "设置", "gear", 20)); r.AddChild(Look.Push("？", _sh.Help, "Pane", "怎么操作"));
    }
    Control Middle()
    {
        var v = Look.Col(10).Fill(true, true); var top = v.Add(Look.Row(12).Fill(true, true)); _mv = top.Add(new MapView()); _mv.Loaded = Sync; _mv.Fill(true, true); var r = top.Add(Look.Panel(Look.Deep, 16, 12, 16, 14)); r.SizeFlagsVertical = SizeFlags.ExpandFill; r.CustomMinimumSize = new Vector2(_sh.Rig.Size.X > 1700 ? 380 : 330, 0); var sc = r.Add(Look.Scroll()); var c = sc.Add(Look.Col(9).Fill());
        _desc = c.Add(Look.Text("", 14, Look.Body, null, true)); _hist = c.Add(Look.Push("换成当年的双方", History, null, "两队换成当年的参战国")); _hist.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; c.AddChild(Look.Seg<string>([("open", "遭遇战"), ("me", "我攻敌守"), ("foe", "敌攻我守")], C0.Rule, q => { C0.Rule = q; Sync(); }, _rule)); var ps = Look.Seg<string>([("0", "我在南边"), ("1", "我在北边")], C0.Me.ToString(), q => { C0.Me = q == "1" ? 1 : 0; Sync(); }, _pos); _posRow = ps; c.AddChild(ps);
        _goal = c.Add(Look.Text("", 13, Look.Note, null, true)); var g = c.Add(new GridContainer { Columns = 2 }); g.AddThemeConstantOverride("h_separation", 10); g.AddThemeConstantOverride("v_separation", 8); Control L(string n, Control o) { var b = g.Add(Look.Col(3).Fill()); b.AddChild(Look.Text(n, 12, Look.Dim)); b.AddChild(o.Fill()); return b; }
        L("每方资金", Look.Pick(Match.FundsL, C0.Funds, q => { C0.Funds = q; Trim(); Sync(); })); L("时限", Look.Pick(Match.Times, C0.Minutes, q => { C0.Minutes = q; Sync(); })); L("时间", Look.Pick(Match.Hours, C0.Hour, q => { C0.Hour = q; Sync(); })); _sky = Look.Pick(Match.Skies, C0.Sky, q => { C0.Sky = q; Sync(); }); L("天气", _sky); L("对手", Look.Pick(Match.Skills, C0.Skill, q => { C0.Skill = q; Sync(); })); _size = L("编制", Look.Pick(Match.Sizes, C0.Size, q => { C0.Size = q; Sync(); }));
        var low = v.Add(Look.Panel(Look.Deep, 8, 8, 8, 6)); var lr = low.Add(Look.Row(8)); var ss = lr.Add(Look.Scroll(true)); ss.Fill(); _strip = ss.Add(Look.Row(6)); ss.CustomMinimumSize = new Vector2(0, 150); ss.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } m && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) ss.ScrollHorizontal += ((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? -132 : 132; }; var all = lr.Add(Look.Push("全部\n地图", AllMaps, null, $"从 {Skirmish.Maps.Length} 张地图里挑任意一张")); all.CustomMinimumSize = new Vector2(66, 0);
        var go = v.Add(Look.Push("进入部署", Go, "Go")); go.CustomMinimumSize = new Vector2(300, 52); go.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; return v;
    }
    readonly List<(Button b, Fame f, TextureRect t, Label n, Label y)> _cards = []; int _tick;
    void Era()
    {
        foreach (var c in _strip.GetChildren()) c.QueueFree(); _cards.Clear(); foreach (var f in Skirmish.Battles(C0.Era).OrderBy(f => f.Year)) { var b = new Button { ThemeTypeVariation = "Seg", CustomMinimumSize = new Vector2(116, 144), FocusMode = FocusModeEnum.None, ToggleMode = true, TooltipText = $"{f.Name}　{f.When}\n" + (f.Allies.Any(a => a.Length > 0) ? $"{Lineup(f, 0)} 对 {Lineup(f, 1)}" : $"{f.SideName(0)}对{f.SideName(1)}") }; var v = b.Add(Look.Col(0)).Full(); v.OffsetLeft = v.OffsetTop = 4; v.OffsetRight = v.OffsetBottom = -3; var t = v.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(108, 98), MouseFilter = MouseFilterEnum.Ignore }); var n = v.Add(Look.Text(f.Name, 14)); n.HorizontalAlignment = HorizontalAlignment.Center; n.ClipText = true; n.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; var y = v.Add(Look.Text(f.When, 11, Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; b.Pressed += () => { C0.Map = f.MapId; C0.Rule = f.Rule != Rule.Hold ? "open" : f.Attacker == 0 ? "me" : "foe"; C0.Me = f.South; C0.Sky = f.Sky.ToString(); C0.Any = false; Sync(); }; _strip.AddChild(b); _cards.Add((b, f, t, n, y)); }
        _size.Visible = !Modern; Sync();
    }
    public override void _Process(double dt) { if (++_tick % 5 != 0) return; foreach (var c in _cards) if (c.t.Texture == null) { var m = c.f.Map; if (!Plans.Failed(m.File)) c.t.Texture = Plans.Small(m.File); } }

    void History()
    {
        var f = Now;
        if (f == null) { _sh.Say("这张图上没有记着哪一仗"); return; }
        C0.Me = f.South;
        C0.Sky = f.Sky.ToString();
        C0.Rule = f.Rule != Rule.Hold ? "open" : f.Attacker == 0 ? "me" : "foe";
        for (int i = 0; i < 2; i++)
        {
            // 同队原有的手选编队（包括空名单）原样保留。新国家按普通规则配兵。
            var old = _teams[i].GroupBy(s => s.Nat).ToDictionary(g => g.Key, g => new Queue<SideCfg>(g));
            _teams[i] = f.Members(i).Select(n => old.TryGetValue(n, out var copies) && copies.TryDequeue(out var member)
                ? member : NewMember(i, n)).ToList();
            _edit[i] = 0;
        }
        Sync();
    }
    void AllMaps() { var L = new MapList(C0.Map); L.On = m => { C0.Map = m.Id; C0.Any = Now == null; _sh.ClosePop(); Sync(); }; _sh.Pop("挑一张地图", L, 1180, 720); }
    void Sync()
    {
        for (int i = 0; i < 2; i++) ShowTeam(i);
        var f = Now; var m = Skirmish.Map(C0.Map); foreach (var (b, v) in _rule) b.SetPressedNoSignal(v == C0.Rule); foreach (var (b, v) in _pos) b.SetPressedNoSignal(v == C0.Me.ToString()); foreach (var c in _cards) { bool on = c.f.MapId == C0.Map; c.b.SetPressedNoSignal(on); c.n.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); c.y.AddThemeColorOverride("font_color", on ? new Color("5a5547") : Look.Dim); } for (int i = 0; i < Match.Skies.Length; i++) if (Match.Skies[i].v == C0.Sky) _sky.Selected = i;
        _hist.Visible = f != null;
        bool hyp = f?.Hyp == true;
        _hist.Text = hyp ? "使用推演双方" : "换成当年的双方";
        if (f != null)
            _hist.TooltipText = $"{Lineup(f, 0)} 对 {Lineup(f, 1)}\n按战例分队，多国对一国时自动补齐单国一方，保留已有编队";
        _desc.Text = hyp
            ? $"{f.Name}（{f.When}）" + (IsModernDrill ? " · 1.92 × 1.92 公里" : "") + (f.Brief == null ? "。" + m.Text : $" · {Txt.Map(m.Id, false)}\n{f.Brief}")
            : Txt.Map(m.Id, f == null) + (f != null ? $"（{f.When}）" : "") + "。" + m.Text;
        if (!hyp && f?.Brief != null) _desc.Text += "\n" + f.Brief;
        if (f != null && f.Allies.Any(a => a.Length > 0))
            _desc.Text += $"\n战例编队　{Lineup(f, 0)} 对 {Lineup(f, 1)}";
        var o = Opts(out int me);
        string[] labels = o.Sides.Count > 2 ? o.Sides.Select(s => s.Name ?? Short(s.Nation)).ToArray()
            : me == 0 ? ["我军", "敌军"] : ["敌军", "我军"];
        _mv.Show(o, ColorsOf(o), labels, me);
        _goal.Text = Txt.Goal(o, me, _mv.Now?.Point?.Name) + Txt.Dim(o);
        Save();
    }

    static string Lineup(Fame f, int i) => string.Join("、", f.Members(i).GroupBy(n => n)
        .Select(g => g.Count() > 1 ? $"{Short(g.Key)} × {g.Count()}" : Short(g.Key)));
    static string Short(string nat) => Db.Nat[nat].Short ?? Db.Nat[nat].Name;

    public override void _ExitTree() => Save();

    void Go()
    {
        var o = Opts(out int me);
        if (Skirmish.WrongSides(o.Sides) is { } error) { _sh.Say(error); return; }
        for (int k = 0; k < o.Sides.Count; k++)
        {
            var side = o.Sides[k];
            if (Skirmish.WrongArmy(side) is not { } why) continue;
            int i = side.Team;
            _edit[i] = Slot(i, k);
            Sync();
            _sh.Say($"{(i == 0 ? "我方" : "敌方")}的{SlotName(i, _edit[i])}{why}");
            return;
        }
        Save();
        var f = Now;
        bool scenario = f != null && Matches(f, 0) && Matches(f, 1);
        string title = scenario ? f.Hyp ? $"{f.Name} · 假想推演" : f.Name
            : o.Sides.Count == 2 ? $"{Db.Nat[C0.Nat[0]].Name}对{Db.Nat[C0.Nat[1]].Name}"
            : $"{o.Map.Id} · {_teams[0].Count} 对 {_teams[1].Count}";
        _sh.Begin(new Match { O = o, Me = me, Title = title, Goal = _goal.Text, Cols = ColorsOf(o), EnemyMorale = C0.Skill < .8f ? -12 : 0 });
    }
}
