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
        for (int i = 0; i < 2; i++) { int k = i; var p = _p[i] = new ArmyPane(true) { Who = i == 0 ? "我军" : "敌军", Say = s => _sh.Say(s), Fill = pre => FillOf(k, pre), Changed = () => { C0.Army[k] = _p[k].S.Army; Sync(); }, NatPicked = n => Nation(k, n) }; p.CustomMinimumSize = new Vector2(pw, 0); } h.AddChild(_p[0]); h.AddChild(Middle()); h.AddChild(_p[1]); Era(false);
    }
    // 存档里的东西可能对不上现在的表：一样一样查
    void Check()
    {
        if (!Db.Era.ContainsKey(C0.Era)) C0.Era = "nap"; C0.Nat ??= new string[2]; if (C0.Nat.Length != 2) C0.Nat = new string[2]; for (int i = 0; i < 2; i++) if (C0.Nat[i] == null || !Db.Nat.TryGetValue(C0.Nat[i], out var n) || !n.Eras.Contains(C0.Era)) C0.Nat[i] = Duo(C0.Era)[i]; if (C0.Army is not { Length: 2 }) C0.Army = new Dictionary<string, int>[2]; if (C0.Rule is not ("open" or "me" or "foe")) C0.Rule = "open"; C0.Me = C0.Me == 1 ? 1 : 0; if (!Enum.TryParse<Sky>(C0.Sky, out _)) C0.Sky = "Clear"; if (!Match.Times.Any(t => t.v == C0.Minutes)) C0.Minutes = 20; if (!Match.FundsL.Any(t => t.v == C0.Funds)) C0.Funds = 10000; if (!Match.Sizes.Any(t => t.v == C0.Size)) C0.Size = 1; if (!Match.Hours.Any(t => t.v == C0.Hour)) C0.Hour = 12; if (!Match.Skills.Any(t => t.v == C0.Skill)) C0.Skill = 1;
        if (!Skirmish.Maps.Any(q => q.Id == C0.Map)) First();
        C0.Scenario = C0.Scenario && UsesRoster && C0.Nat.SequenceEqual(Now.Nat);
        for (int i = 0; i < 2; i++)
        {
            var a = C0.Army[i];
            if (a is { Count: 0 }) continue; // 玩家清空了名单。只有未配兵或旧名单全部失效时才自动配兵。
            var ok = Roster(i).Select(k => k.Id).ToHashSet();
            if (a != null) foreach (var k in a.Keys.ToArray()) if (!ok.Contains(k) || a[k] <= 0) a.Remove(k);
            if (a == null || a.Count == 0) C0.Army[i] = FillOf(i, "bal");
        }
    }
    static string[] Duo(string era) { var (a, b) = Skirmish.DefaultPair(era); return [a, b]; }
    Fame Now => Skirmish.Battles(C0.Era).FirstOrDefault(f => f.MapId == C0.Map);
    // 只在指定场次启用参战名单。退出战例时不让外援留在别国兵卡里。
    bool IsModernDrill => Db.Era[C0.Era].Gen >= Gen.Modern00 && Now?.Hyp == true;
    bool UsesRoster => IsModernDrill || C0.Era == "gp" && Now != null;
    Kind[] Roster(int i)
    {
        if (C0.Scenario) return Skirmish.HistoricKinds(Now, i).ToArray();
        Skirmish.Side[] all = [Side(0), Side(1)];
        return Skirmish.Kinds(all[i], all).ToArray();
    }
    void First() { C0.Scenario = false; var L = Skirmish.Battles(C0.Era); var f = L.FirstOrDefault(f => f.Nat[0] == C0.Nat[0] && f.Nat[1] == C0.Nat[1]) ?? L.FirstOrDefault(f => f.Nat.Contains(C0.Nat[0]) || f.Nat.Contains(C0.Nat[1])) ?? L[0]; C0.Map = f.MapId; C0.Sky = f.Sky.ToString(); C0.Me = f.South; }
    bool Modern => Db.Era[C0.Era].Modern; float SizeK => Modern ? 1 : C0.Size;
    int Budget(int i) => (int)MathF.Round(C0.Funds * (C0.Rule != "open" && C0.Rule == "me" == (i == 0) ? Now?.Ax ?? 1 : 1));
    SideCfg Cfg(int i) => new() { Nat = C0.Nat[i], Era = C0.Era, Funds = Budget(i), Army = C0.Army?[i] };
    Skirmish.Side Side(int i) => new() { Nation = C0.Nat[i], Era = C0.Era, Funds = Budget(i), Size = SizeK, Skill = i == 0 ? 1 : C0.Skill, Army = C0.Army?[i], Attacker = C0.Rule == (i == 0 ? "me" : "foe"), Human = i == 0 };
    // f：照当年的规矩买，去掉当年没有的，带上当年一定在场的
    Dictionary<string, int> FillOf(int i, string pre, Fame f = null) { if (C0.Scenario) f = Now; if (f != null) return Skirmish.HistoricArmy(f, i, ++_seed, Budget(i), pre); Skirmish.Side[] S = [Side(0), Side(1)]; S[i].Preset = pre; S[i].Army = null; return Skirmish.Fill(S[i], S, ++_seed); }

    void Head(VBoxContainer v)
    {
        var r = v.Add(Look.Row(10)); r.AddChild(Look.Push("返回", () => _sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); r.AddChild(Look.Text("遭遇战", 30, null, Look.Black)); r.AddChild(_sh.LandSeaMeet(false, () => (C0.Era, C0.Nat, C0.Skill))); r.AddChild(Look.Gap(4, 0)); var sc = r.Add(Look.Scroll(true)); sc.Fill(); sc.CustomMinimumSize = new Vector2(0, 50); var g = new ButtonGroup(); var s = sc.Add(Look.Row(3)); Button cur = null; foreach (var e in Db.Eras) { var b = Look.Push("", null, "Pane", MapList.Wrap(e.Tip)); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = e.Key == C0.Era; if (b.ButtonPressed) cur = b; b.CustomMinimumSize = new Vector2(96, 46); var c = b.Add(Look.Col(-3)).Full(); c.Alignment = BoxContainer.AlignmentMode.Center; var t = c.Add(Look.Text(e.Name, 15)); t.HorizontalAlignment = HorizontalAlignment.Center; var y = c.Add(Look.Text(e.Yr, 11, Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; float w = MathF.Max(Look.Sans.GetStringSize(e.Name, HorizontalAlignment.Left, -1, 15).X, Look.Sans.GetStringSize(e.Yr, HorizontalAlignment.Left, -1, 11).X); b.CustomMinimumSize = new Vector2(w + 22, 46); void Ink(bool on) { t.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); y.AddThemeColorOverride("font_color", on ? new Color("5a5547") : Look.Dim); } Ink(b.ButtonPressed); b.Toggled += Ink; var k = e.Key; b.Pressed += () => { if (k == C0.Era) return; C0.Era = k; C0.Nat = Duo(k); First(); C0.Army = new Dictionary<string, int>[2]; for (int i = 0; i < 2; i++) C0.Army[i] = FillOf(i, "bal"); Era(true); }; s.AddChild(b); }
        sc.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } m && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) sc.ScrollHorizontal += ((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? -120 : 120; }; if (cur != null) Callable.From(() => { if (IsInstanceValid(sc) && IsInstanceValid(cur)) sc.EnsureControlVisible(cur); }).CallDeferred(); r.AddChild(Look.Push("", _sh.Settings, "Pane", "设置", "gear", 20)); r.AddChild(Look.Push("？", _sh.Help, "Pane", "怎么操作"));
    }
    Control Middle()
    {
        var v = Look.Col(10).Fill(true, true); var top = v.Add(Look.Row(12).Fill(true, true)); _mv = top.Add(new MapView()); _mv.Loaded = Sync; _mv.Fill(true, true); var r = top.Add(Look.Panel(Look.Deep, 16, 12, 16, 14)); r.SizeFlagsVertical = SizeFlags.ExpandFill; r.CustomMinimumSize = new Vector2(_sh.Rig.Size.X > 1700 ? 380 : 330, 0); var sc = r.Add(Look.Scroll()); var c = sc.Add(Look.Col(9).Fill());
        _desc = c.Add(Look.Text("", 14, Look.Body, null, true)); _hist = c.Add(Look.Push("换成当年的双方", History, null, "两边换成当年交战的国家和部队")); _hist.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; c.AddChild(Look.Seg<string>([("open", "遭遇战"), ("me", "我攻敌守"), ("foe", "敌攻我守")], C0.Rule, q => { C0.Rule = q; Trim(); Sync(); }, _rule)); var ps = Look.Seg<string>([("0", "我在南边"), ("1", "我在北边")], C0.Me.ToString(), q => { C0.Me = q == "1" ? 1 : 0; Sync(); }, _pos); _posRow = ps; c.AddChild(ps);
        _goal = c.Add(Look.Text("", 13, Look.Note, null, true)); var g = c.Add(new GridContainer { Columns = 2 }); g.AddThemeConstantOverride("h_separation", 10); g.AddThemeConstantOverride("v_separation", 8); Control L(string n, Control o) { var b = g.Add(Look.Col(3).Fill()); b.AddChild(Look.Text(n, 12, Look.Dim)); b.AddChild(o.Fill()); return b; }
        L("资金", Look.Pick(Match.FundsL, C0.Funds, q => { C0.Funds = q; Trim(); Sync(); })); L("时限", Look.Pick(Match.Times, C0.Minutes, q => { C0.Minutes = q; Sync(); })); L("时间", Look.Pick(Match.Hours, C0.Hour, q => { C0.Hour = q; Sync(); })); _sky = Look.Pick(Match.Skies, C0.Sky, q => { C0.Sky = q; Sync(); }); L("天气", _sky); L("对手", Look.Pick(Match.Skills, C0.Skill, q => { C0.Skill = q; Sync(); })); _size = L("编制", Look.Pick(Match.Sizes, C0.Size, q => { C0.Size = q; Sync(); }));
        var low = v.Add(Look.Panel(Look.Deep, 8, 8, 8, 6)); var lr = low.Add(Look.Row(8)); var ss = lr.Add(Look.Scroll(true)); ss.Fill(); _strip = ss.Add(Look.Row(6)); ss.CustomMinimumSize = new Vector2(0, 150); ss.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } m && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) ss.ScrollHorizontal += ((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? -132 : 132; }; var all = lr.Add(Look.Push("全部\n地图", AllMaps, null, $"从 {Skirmish.Maps.Length} 张地图里挑任意一张")); all.CustomMinimumSize = new Vector2(66, 0);
        var go = v.Add(Look.Push("进入部署", Go, "Go")); go.CustomMinimumSize = new Vector2(300, 52); go.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; return v;
    }
    readonly List<(Button b, Fame f, TextureRect t, Label n, Label y)> _cards = []; int _tick;
    void Era(bool fresh)
    {
        foreach (var c in _strip.GetChildren()) c.QueueFree(); _cards.Clear(); foreach (var f in Skirmish.Battles(C0.Era).OrderBy(f => f.Year)) { var b = new Button { ThemeTypeVariation = "Seg", CustomMinimumSize = new Vector2(116, 144), FocusMode = FocusModeEnum.None, ToggleMode = true, TooltipText = $"{f.Name}　{f.When}\n{f.SideName(0)}对{f.SideName(1)}" }; var v = b.Add(Look.Col(0)).Full(); v.OffsetLeft = v.OffsetTop = 4; v.OffsetRight = v.OffsetBottom = -3; var t = v.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(108, 98), MouseFilter = MouseFilterEnum.Ignore }); var n = v.Add(Look.Text(f.Name, 14)); n.HorizontalAlignment = HorizontalAlignment.Center; n.ClipText = true; var y = v.Add(Look.Text(f.When, 11, Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; b.Pressed += () => { C0.Map = f.MapId; C0.Scenario = false; C0.Rule = f.Rule != Rule.Hold ? "open" : f.Attacker == 0 ? "me" : "foe"; C0.Me = f.South; C0.Sky = f.Sky.ToString(); C0.Any = false; Trim(); Sync(); }; _strip.AddChild(b); _cards.Add((b, f, t, n, y)); }
        _size.Visible = !Modern; Sync();
    }
    public override void _Process(double dt) { if (++_tick % 5 != 0) return; foreach (var c in _cards) if (c.t.Texture == null) { var m = c.f.Map; if (!Plans.Failed(m.File)) c.t.Texture = Plans.Small(m.File); } }
    void Nation(int i, string n)
    {
        C0.Scenario = false; C0.Nat[i] = n; C0.Army[i] = FillOf(i, "bal"); int j = 1 - i;
        if (C0.Army[j] is { Count: > 0 } other)
        {
            var ok = Db.KindsOf(C0.Nat[j], C0.Era, n).Select(k => k.Id).ToHashSet();
            foreach (var k in other.Keys.ToArray()) if (!ok.Contains(k)) other.Remove(k);
            if (other.Count == 0) C0.Army[j] = FillOf(j, "bal");
        }
        Sync();
    }
    // 资金变少了：超支的那边重配
    void Trim() { for (int i = 0; i < 2; i++) if (Skirmish.CostOf(C0.Army[i]) > Budget(i)) C0.Army[i] = FillOf(i, "bal"); }
    void History()
    {
        var f = Now; if (f == null) { _sh.Say("这张图上没有记着哪一仗"); return; }
        if (C0.Scenario) { C0.Scenario = false; Sync(); return; }
        C0.Scenario = UsesRoster; C0.Nat = f.Nat.ToArray(); C0.Me = f.South; C0.Sky = f.Sky.ToString(); C0.Rule = f.Rule != Rule.Hold ? "open" : f.Attacker == 0 ? "me" : "foe"; for (int i = 0; i < 2; i++) C0.Army[i] = FillOf(i, "bal", f); Sync();
    }
    void AllMaps() { var L = new MapList(C0.Map); L.On = m => { C0.Map = m.Id; C0.Scenario = false; C0.Any = Now == null; _sh.ClosePop(); Trim(); Sync(); }; _sh.Pop("挑一张地图", L, 1180, 720); }
    void Sync()
    {
        for (int i = 0; i < 2; i++)
        {
            var s = Cfg(i); var roster = Roster(i);
            if (s.Era == "gp" && !C0.Scenario && s.Army != null)
                foreach (var id in s.Army.Keys.Where(id => !roster.Any(k => k.Id == id)).ToArray()) s.Army.Remove(id);
            _p[i].Unit = SizeK; _p[i].Set(s, Budget(i), roster);
        }
        var f = Now; var m = Skirmish.Map(C0.Map); foreach (var (b, v) in _rule) b.SetPressedNoSignal(v == C0.Rule); foreach (var (b, v) in _pos) b.SetPressedNoSignal(v == C0.Me.ToString()); foreach (var c in _cards) { bool on = c.f.MapId == C0.Map; c.b.SetPressedNoSignal(on); c.n.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); c.y.AddThemeColorOverride("font_color", on ? new Color("5a5547") : Look.Dim); } for (int i = 0; i < Match.Skies.Length; i++) if (Match.Skies[i].v == C0.Sky) _sky.Selected = i;
        _hist.Visible = f != null;
        bool hyp = f?.Hyp == true;
        _hist.Text = C0.Scenario ? "恢复自由选兵" : hyp ? "使用推演双方" : "换成当年的双方";
        _hist.TooltipText = C0.Scenario ? (C0.Era == "gp" ? "撤下盟军，恢复各国自己的兵种" : "保留现有部队，开放整个年代的装备") : hyp ? $"按假想推演配置{f.SideName(0)}和{f.SideName(1)}" : "两边换成当年交战的国家和部队";
        _desc.Text = hyp
            ? $"{f.Name}（{f.When}）" + (IsModernDrill ? " · 1.92 × 1.92 公里" : "") + (f.Brief == null ? "。" + m.Text : $" · {Txt.Map(m.Id, false)}\n{f.Brief}")
            : Txt.Map(m.Id, f == null) + (f != null ? $"（{f.When}）" : "") + "。" + m.Text;
        if (C0.Era == "gp" && f != null)
        {
            if (!hyp && f.Brief != null) _desc.Text += "\n" + f.Brief;
            if (C0.Scenario) _desc.Text += $"\n{f.SideName(0)} 对 {f.SideName(1)}";
        }
        if (IsModernDrill) _desc.Text += C0.Scenario
            ? $"\n当前只可选择 {f.Year} 年本场推演的参演装备。"
            : "\n当前可自由选兵。使用推演双方后按年份限定装备。";
        var c2 = Colors2(); _mv.Show(Opts(), C0.Me == 0 ? [c2[0], c2[1]] : [c2[1], c2[0]], C0.Me == 0 ? ["我军", "敌军"] : ["敌军", "我军"], C0.Me); _goal.Text = Txt.Goal(Opts(), C0.Me, _mv.Now?.Point?.Name) + Txt.Dim(Opts()); Save();
    }

    Color[] Colors2() => Match.Pair(ArmyPane.CssCol(Db.Nat[C0.Nat[0]]), ArmyPane.CssCol(Db.Nat[C0.Nat[1]]));
    void Save() => Prefs.SaveLast("skirmish", C0);
    public override void _ExitTree() => Save();

    // 第 0 方在南边
    Skirmish.Options Opts() { var o = new Skirmish.Options { Map = Skirmish.Map(C0.Map), Seed = (uint)System.Random.Shared.Next(1, 1 << 30), Rule = C0.Rule != "open" ? Rule.Hold : Rule.Meet, Minutes = C0.Minutes, Sky = Enum.Parse<Sky>(C0.Sky), Hour = C0.Hour }; o.Sides.Add(Side(C0.Me)); o.Sides.Add(Side(1 - C0.Me)); return o; }
    void Go()
    {
        for (int i = 0; i < 2; i++) { C0.Army[i] = _p[i].S.Army; if (C0.Army[i] == null || C0.Army[i].Count == 0) { _sh.Say($"{(i == 0 ? "我军" : "敌军")}还没有部队"); return; } if (Skirmish.CostOf(C0.Army[i]) > Budget(i)) { _sh.Say($"{(i == 0 ? "我军" : "敌军")}超支了，减几支再打"); return; } }
        Save(); var o = Opts(); var f = IsModernDrill && !C0.Scenario ? null : Skirmish.Famous(o.Map, o.Sides, out _); var col = Colors2(); string N(int i) => Db.Nat[C0.Nat[i]].Name; if (C0.Nat[0] == C0.Nat[1]) for (int i = 0; i < 2; i++) { bool me = i == C0.Me; o.Sides[i].Name = N(0) + (me ? "（我）" : "（敌）"); }
        _sh.Begin(new Match { O = o, Me = C0.Me, Title = f?.Hyp == true ? $"{f.Name} · 假想推演" : f?.Name ?? $"{N(0)}对{N(1)}", Goal = _goal.Text, Cols = C0.Me == 0 ? col : [col[1], col[0]], EnemyMorale = C0.Skill < .8f ? -12 : 0 });
    }
}
