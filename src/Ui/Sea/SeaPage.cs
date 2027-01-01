using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.Ui.Sea;

// 海战的遭遇战页：一个年代、两边各一栏舰队，中间是海图和打法。样子同陆战的 SetupPage
public partial class SeaPage : Control
{
    readonly Shell _sh; readonly SeaMeet C0; readonly SeaPane[] _p = new SeaPane[2]; readonly int[] _edit = new int[2]; SeaView _mv; HBoxContainer _strip; Label _desc, _goal, _stat; readonly List<(Button b, string v)> _pos = []; Button _duo, _go, _seen; async void Later(Button b) { for (int i = 0; i < 2; i++) await ToSignal(Engine.GetMainLoop(), SceneTree.SignalName.ProcessFrame); if (IsInstanceValid(b) && b.IsInsideTree() && b.GetParent().GetParent() is ScrollContainer sc) sc.EnsureControlVisible(b); } Control _opts; uint _seed = (uint)System.Random.Shared.Next(1, 1 << 30); readonly List<(Button b, SeaMapDef m, bool scene, TextureRect t, Label n, Label y)> _cards = []; int _tick;
    bool Scene => C0.Scene != ""; float W => _sh.Rig.Size.X;
    public SeaPage(Shell sh)
    {
        _sh = sh; MouseFilter = MouseFilterEnum.Stop; C0 = Prefs.LoadLast<SeaMeet>("sea_meet"); C0.Fix(_seed); var v = this.Add(Look.Margin(14, Prefs.Fps ? 28 : 12, 14, 12)).Full().Add(Look.Col(10)); Head(v); var h = v.Add(Look.Row(12).Fill(true, true)); float pw = SeaPane.Wide(W);
        for (int i = 0; i < 2; i++) { int k = i; var p = _p[i] = new SeaPane(true) { Who = i == 0 ? "我军" : "敌军", Say = s => _sh.Say(s, 2.8), Fill = pre => C0.Fill(k, pre, ++_seed, _edit[k]), Changed = () => { C0.Put(k, _edit[k], _p[k].S); Sync(); }, NatPicked = n => Nation(k, n) }; p.CustomMinimumSize = new Vector2(pw, 0); } h.AddChild(_p[0]); h.AddChild(Middle()); h.AddChild(_p[1]); Strip(); Sync();
    }
    void Head(VBoxContainer v)
    {
        var r = v.Add(Look.Row(10)); r.AddChild(Look.Push("返回", () => _sh.Rebuild2Menu(), "Pane", "回主菜单（Esc）")); r.AddChild(Look.Text("遭遇战", 30, null, Look.Black)); r.AddChild(_sh.LandSeaMeet(true, () => (C0.Era, C0.Nat, C0.Skill))); r.AddChild(Look.Gap(4, 0)); var sc = r.Add(Look.Scroll(true)); sc.Fill(); sc.CustomMinimumSize = new Vector2(0, 50); var g = new ButtonGroup(); var s = sc.Add(Look.Row(3)); Button cur = null;
        foreach (var e in GameDb.Get.SeaEras)
        {
            if (!SeaShop.Nations(e.Key).Any(n => SeaShop.Has(n, e.Key))) continue; var b = Look.Push("", null, "Pane", MapList.Wrap(SeaOpt.EraTip(e.Key))); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = e.Key == C0.Era; if (b.ButtonPressed) cur = b; var c = b.Add(Look.Col(-3)).Full(); c.Alignment = BoxContainer.AlignmentMode.Center; var t = c.Add(Look.Text(e.Name, 15)); t.HorizontalAlignment = HorizontalAlignment.Center; var y = c.Add(Look.Text(e.Yr, 11, Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; float w = MathF.Max(Look.Sans.GetStringSize(e.Name, HorizontalAlignment.Left, -1, 15).X, Look.Sans.GetStringSize(e.Yr, HorizontalAlignment.Left, -1, 11).X); b.CustomMinimumSize = new Vector2(w + 22, 46);
            void Ink(bool on) { t.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); y.AddThemeColorOverride("font_color", on ? new Color("5a5547") : Look.Dim); } Ink(b.ButtonPressed); b.Toggled += Ink; var k = e.Key; b.Pressed += () => { if (k == C0.Era) return; C0.Era = k; C0.Scene = ""; C0.Me = 0; C0.Map = SeaOpt.Home(k).Key; Fresh(); Strip(); Sync(); }; s.AddChild(b);
        }
        Roll(sc, 120); if (cur != null) Callable.From(() => { if (IsInstanceValid(sc) && IsInstanceValid(cur)) sc.EnsureControlVisible(cur); }).CallDeferred(); r.AddChild(Look.Push("", _sh.Settings, "Pane", "设置", "gear", 20)); r.AddChild(Look.Push("？", () => _sh.SeaHelp(C0.Opt(7)), "Pane", "怎么操作"));
    }
    public static void Roll(ScrollContainer sc, int step) => sc.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true } m && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) sc.ScrollHorizontal += ((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? -step : step; };
    Control Middle()
    {
        var v = Look.Col(10).Fill(true, true); var top = v.Add(Look.Row(12).Fill(true, true)); _mv = top.Add(new SeaView()); _mv.Loaded = Told; _mv.Fill(true, true); _mv.CustomMinimumSize = new Vector2(220, 160); var r = top.Add(Look.Panel(Look.Deep, 16, 12, 16, 14)); r.SizeFlagsVertical = SizeFlags.ExpandFill; r.CustomMinimumSize = new Vector2(W > 1700 ? 380 : W > 1450 ? 326 : 300, 0); var c = r.Add(Look.Scroll()).Add(Look.Col(9).Fill());
        _desc = c.Add(Look.Text("", 14, Look.Body, null, true)); _duo = c.Add(Look.Push("", () => { Fresh(true); Sync(); })); _duo.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; c.AddChild(Look.Seg<string>([("0", "我在南边"), ("1", "我在北边")], C0.Me.ToString(), q => Side(q == "1" ? 1 : 0), _pos)); foreach (var (b, _) in _pos) { b.Fill(); b.CustomMinimumSize = new Vector2(20, 0); b.AutowrapMode = TextServer.AutowrapMode.WordSmart; b.SizeFlagsVertical = SizeFlags.Fill; } _goal = c.Add(Look.Text("", 13, Look.Note, null, true));
        var g = c.Add(new GridContainer { Columns = 2 }); _opts = g; g.AddThemeConstantOverride("h_separation", 10); g.AddThemeConstantOverride("v_separation", 8); Rules(g, true); var low = v.Add(Look.Panel(Look.Deep, 8, 8, 8, 6)); var ss = low.Add(Look.Scroll(true)); ss.Fill(); _strip = ss.Add(Look.Row(6)); ss.CustomMinimumSize = new Vector2(0, 150); Roll(ss, 160);
        _stat = v.Add(Look.Text("", 13, Look.Dim)); _stat.HorizontalAlignment = HorizontalAlignment.Center; _stat.ClipText = true; _go = v.Add(Look.Push("开战", Go, "Go")); _go.CustomMinimumSize = new Vector2(300, 52); _go.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; return v;
    }
    OptionButton[] _pk; void Rules(GridContainer g, bool all)
    {
        OptionButton O<T>(string n, (T v, string t)[] L, T cur, Action<T> on, string tip = null) { var b = g.Add(Look.Col(3).Fill()); b.AddChild(Look.Text(n, 12, Look.Dim)); var o = Look.Pick(L, cur, q => { on(q); Sync(); }); o.TooltipText = tip ?? ""; b.AddChild(o.Fill()); return o; }
        _pk = [O("每国资金", SeaOpt.Funds, C0.Funds, q => { C0.Funds = q; C0.Refit(++_seed); }), O("时限", SeaOpt.Times, C0.Minutes, q => C0.Minutes = q), O("时间", SeaOpt.Hours, C0.Hour, q => C0.Hour = q), O("天气", SeaOpt.Skies, C0.Sky, q => C0.Sky = q), O("风", SeaOpt.Wind, C0.Wind, q => C0.Wind = q, "风向由海图决定"), O("开战距离", SeaOpt.Dist, C0.Dist, q => C0.Dist = q), O("对手", SeaOpt.Skills, C0.Skill, q => C0.Skill = q, "只改对手船员的本事，不改他们的炮和船")];
    }
    // 下面一条：这个年代的海图；拿破仑战争最前面是特拉法加那一仗
    void Strip()
    {
        foreach (var c in _strip.GetChildren()) c.QueueFree(); _cards.Clear(); void Card(SeaMapDef m, bool scene, string name, string year, string tip, Action act)
        {
            var b = new Button { ThemeTypeVariation = "Seg", CustomMinimumSize = new Vector2(scene ? 176 : 146, 144), FocusMode = FocusModeEnum.None, ToggleMode = true, TooltipText = tip }; var v = b.Add(Look.Col(0)).Full(); v.OffsetLeft = v.OffsetTop = 4; v.OffsetRight = v.OffsetBottom = -3; var t = v.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(138, 98), MouseFilter = MouseFilterEnum.Ignore }); var n = v.Add(Look.Text(name, 14)); n.HorizontalAlignment = HorizontalAlignment.Center; n.ClipText = true; var y = v.Add(Look.Text(year, 11, scene ? Look.Note : Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; b.Pressed += act; _strip.AddChild(b); _cards.Add((b, m, scene, t, n, y));
        }
        var home = SeaOpt.Home(C0.Era); if (C0.Era == "nap" && SeaShop.Has("gb", "nap") && SeaShop.Has("fr", "nap")) Card(home, true, "特拉法加海战", "名仗　1805 年 10 月 21 日", "英国 27 艘主力舰对法西联合舰队 33 艘。船、船名、站位都照当年", () => { C0.ClearAllies(); Array.Clear(_edit); C0.Scene = SeaOpt.Trafalgar; C0.Me = 0; Side(0); });
        foreach (var m in SeaOpt.Maps(C0.Era).OrderBy(m => m.Eras.Length > 6)) Card(m, false, m.Name, SeaOpt.When(m), $"{m.Name}{(m.Year != 0 ? "　" + SeaOpt.When(m) : "")}\n{MapList.Wrap(SeaOpt.Tip(m))}", () => { bool was = Scene, lake = C0.MapDef.Lake; C0.Scene = ""; C0.Map = m.Key; if (was) { C0.Me = 0; Fresh(); } else if (lake != m.Lake) C0.Refit(++_seed); Sync(); });
    }
    public override void _Process(double dt) { if (++_tick % 5 != 0) return; foreach (var c in _cards) if (c.t.Texture == null) c.t.Texture = SeaPlans.Small(c.m); }
    void Fresh(bool keep = false) { Array.Clear(_edit); C0.Preset(++_seed, keep); }
    // 我在海图的哪一头；名仗里是指挥哪一边
    void Side(int me)
    {
        C0.Me = me; if (Scene) C0.Nat = me == 0 ? ["gb", "fr"] : ["fr", "gb"]; Sync();
    }
    void Nation(int i, string n)
    {
        int j = Array.IndexOf(C0.Members(i), n);
        if (j >= 0) _edit[i] = j;
        else
        {
            j = _edit[i];
            var s = new SeaSide { Nat = n };
            C0.Put(i, j, s);
            s.Army = C0.Fill(i, "bal", ++_seed, j);
            C0.Put(i, j, s);
        }
        Sync();
    }
    void Panel(int i, Color[] colors)
    {
        var pane = _p[i];
        pane.Tools.Visible = !Scene;
        if (Scene) return;
        void Select(int j) { _edit[i] = Math.Max(0, j); Sync(); }
        int j = _edit[i];
        Alliance.Show(pane.Tools, _sh, i == 0, C0.Members(i), j,
            SeaShop.Nations(C0.Era).Where(n => SeaShop.Has(n, C0.Era)), n => SeaShop.Short(n, C0.Era),
            Select, n => Select(C0.Add(i, n, ++_seed)),
            () => { C0.Drop(i, j); Select(0); }, () => { C0.Lead(i, j); Select(0); },
            C0.Total >= SeaC.MaxFac);
        pane.Who = i == 1 ? "敌军" : j == 0 ? "我军" : "盟军";
        pane.Bars = C0.Era;
        pane.Tint = colors[C0.Index(i, j)];
        pane.Set(C0.At(i, j), C0.MapDef.Lake);
    }
    void Sync()
    {
        var m = C0.MapDef;
        var colors = SeaMatch.ColorsOf(C0);
        for (int i = 0; i < 2; i++) Panel(i, colors);
        for (int i = 0; i < 2; i++) { var b = _pos[i].b; b.SetPressedNoSignal(i == C0.Me); b.Text = Scene ? i == 0 ? "指挥英国舰队" : "指挥法西舰队" : "我在" + (m.Pos.Length > i && !string.IsNullOrEmpty(m.Pos[i]) ? m.Pos[i] : i == 0 ? "南边" : "北边"); b.TooltipText = b.Text; } foreach (var c in _cards) { bool on = c.scene ? Scene : !Scene && c.m.Key == C0.Map; c.b.SetPressedNoSignal(on); c.n.AddThemeColorOverride("font_color", on ? Look.Dark : Look.Ink); c.y.AddThemeColorOverride("font_color", on ? new Color("5a5547") : c.scene ? Look.Note : Look.Dim); if (on && _seen != c.b) { _seen = c.b; var b = c.b; Later(b); } }
        bool drill = SeaOpt.Drill(m);
        _duo.Visible = !Scene && (drill || C0.CanDuo);
        _duo.Text = drill ? "使用推演双方" : "换成当年的双方";
        _duo.TooltipText = "切换到本图的交战国家，保留同队已有的舰队。可继续选船或添加盟国。";
        for (int i = 0; i < _pk.Length - 1; i++) ((Control)_pk[i].GetParent()).Visible = !Scene; float hour = SeaOpt.HourOf(m, C0.Hour); bool night = SeaOpt.Night(hour) && !Scene;
        _desc.Text = Scene ? "1805 年 10 月 21 日，西班牙特拉法加角外海。纳尔逊把 27 艘主力舰分成两路，直插法西联合舰队 33 艘排成的长列。西北偏西的微风，浪头很长。" : SeaOpt.Sum(m, C0.Sky, C0.Hour, C0.Wind, C0.Minutes) + "。" + SeaOpt.Tip(m) + (night ? Dark() : ""); _goal.Text = SeaMatch.GoalOf(C0); var o = C0.Opt(7);
        string[] names = C0.Total == 2 ? C0.Me == 1 ? ["敌军", "我军"] : ["我军", "敌军"]
            : [.. o.Sides.Select(s => (s.Human ? "我 · " : s.Team == 0 ? "友 · " : "敌 · ") + s.Name)];
        _mv.Show(o, colors, names, C0.Index(0)); Told(); Prefs.SaveLast("sea_meet", C0);
    }
    string Dark() { bool fly = false, cold = false; foreach (var a in C0.Army.Concat(C0.Allies.SelectMany(g => g).Select(s => s.Army))) if (a != null) foreach (var k in a.Keys) if (SeaDb.Get.Ship.TryGetValue(k, out var t)) { fly |= t.Air.Length > 0; cold |= SeaShop.Cold(t); } return "夜里看不远，开炮的火光会暴露自己" + (cold ? "，雷达照样能发现、能引导导弹" : fly ? "，飞机基本不出动" : "") + "。"; }
    // 预览算完：能不能打、自动排成什么队形、名仗的名单
    void Told()
    {
        var q = _mv.Now; string why = C0.Why(false); if (why == "" && !Scene && !_mv.Busy) why = _mv.Err != "" ? "这样摆不下：" + _mv.Err : q?.Bad is { Length: > 0 } b ? "这片海打不了：" + b : ""; _go.Disabled = why != ""; _go.TooltipText = why; _stat.Text = why != "" ? why : q != null && !_mv.Busy ? $"开场相距 {SeaTxt.Far(q.Sep)}，战场方圆 {SeaTxt.Far(q.Set.R * 2)}。" + (Scene ? "" : "开战后先停着，下好命令再按空格") : ""; _stat.AddThemeColorOverride("font_color", why != "" ? Look.BadT : Look.Dim); if (q == null || _mv.Busy) return;
        for (int i = 0; i < 2 && i < q.Set.Fleets.Count; i++) { int f = C0.Index(i, _edit[i]); if (f >= q.Set.Fleets.Count) continue; var F = q.Set.Fleets[f]; if (Scene) _p[i].Roll((i == 0 ? "我军　" : "敌军　") + F.Name, SeaPane.Col(C0.Nat[i]), List(F)); else if (_p[i].S.Form == 0) _p[i].AutoForm(F.Form); }
    }
    static List<(string, string)> List(SeaFleet f) { var L = new List<(string, string)>(); foreach (var g in f.Ships.GroupBy(s => s.Group).OrderBy(g => g.Key)) { string n = g.Key < f.Groups.Length && !string.IsNullOrEmpty(f.Groups[g.Key]) ? f.Groups[g.Key] : $"第{SeaGroups.Cn[Math.Clamp(g.Key, 0, 23)]}队"; L.Add(($"{n}　{g.Count()} 艘", string.Join("、", g.Select(s => (s.Flag ? "★" : "") + SeaTxt.Nm(s.Name))))); } return L; }
    public override void _ExitTree() => Prefs.SaveLast("sea_meet", C0);

    void Go()
    {
        string why = C0.Why(); if (why != "") { _sh.Say(why, 4); return; } Prefs.SaveLast("sea_meet", C0); _sh.BeginSea(SeaMatch.Of(C0, (uint)System.Random.Shared.Next(1, 1 << 30)));
    }
}
