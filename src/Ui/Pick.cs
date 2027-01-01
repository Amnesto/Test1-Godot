using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 一方的军队：国家、资金条、预设、兵种卡片（点名字展开数值和真实数据）、加减。遭遇战两边各一个，大乱斗在弹窗里用
public partial class ArmyPane : PanelContainer
{
    public Color? Tint;
    public SideCfg S; public int Budget; public Action Changed; public Action<string> NatPicked; public Func<string, Dictionary<string, int>> Fill; public Action<string> Say; public string Who = "我军"; public float Unit = 1;
    Kind[] _ks = []; public readonly VBoxContainer Tools = Look.Col(5); readonly VBoxContainer _nat = Look.Col(6), _list = Look.Col(2); readonly HFlowContainer _pre = Look.Flow(4, 4); readonly Label _title = Look.Text("", 21, null, Look.Serif), _money = Look.Text("", 17, null, Look.Bold), _num = Look.Text("", 13, Look.Dim); readonly Meter _bar = new(5); readonly PanelContainer _head = Look.Panel(Look.Solid, 14, 9, 14, 10);
    readonly Dictionary<string, (Label n, Button sub, Button add, Control row)> _rows = []; string _key; readonly bool _pickNat;
    readonly TextureRect _flag = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(30, 20) };

    public ArmyPane(bool pickNat)
    {
        _pickNat = pickNat; AddThemeStyleboxOverride("panel", Look.Box(Look.Deep)); var v = this.Add(Look.Col(0)); v.AddChild(_head); var h = _head.Add(Look.Col(7)); var title = h.Add(Look.Row(9)); title.AddChild(_flag); title.AddChild(_title); h.AddChild(_nat); _nat.Visible = pickNat; h.AddChild(Tools); var m = v.Add(Look.Margin(14, 9, 14, 6)).Add(Look.Col(7)); var r = m.Add(Look.Row(8)); r.AddChild(_money); r.AddChild(Look.Push()); r.AddChild(_num); m.AddChild(_bar); m.AddChild(_pre); var sc = v.Add(Look.Scroll()); sc.Fill(true, true); sc.Add(Look.Margin(6, 0, 6, 8).Fill()).Add(_list.Fill());
    }
    // ks：本国在所选年代的全部可购兵种
    public void Set(SideCfg s, int budget, Kind[] ks)
    {
        S = s; Budget = budget; _ks = ks; var db = GameDb.Get; var N = db.Nat[s.Nat]; _flag.Texture = Ico.Flag(s.Nat); _flag.Visible = _flag.Texture != null; _title.Text = _pickNat ? Who + "　" + N.Name : N.Name + "　" + db.Era[s.Era].Name; var c = Tint ?? CssCol(N); ((StyleBoxFlat)_head.GetThemeStylebox("panel")).BgColor = c.Darkened(Math.Clamp((c.Luminance - .12f) * 1.1f, .12f, .62f)) with { A = .97f };
        if (_pickNat) { foreach (var q in _nat.GetChildren()) q.QueueFree(); var f = _nat.Add(Look.Flow(3, 3)); var g = new ButtonGroup(); foreach (var n in db.Nations(s.Era)) { var b = Look.Push(n.Short ?? n.Name, null, "Seg", n.Name); b.AddThemeFontSizeOverride("font_size", 13); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = n.Key == s.Nat; var k = n.Key; b.Pressed += () => { if (k != S.Nat) NatPicked?.Invoke(k); }; f.AddChild(b); } }
        var key = s.Nat + "|" + s.Era + "|" + string.Join(",", ks.Select(k => k.Id)); if (key != _key) { _key = key; Rebuild(); } Sync();
    }
    public static Color CssCol(Nation n) { var s = J.S(n.Raw, "css"); return s != null && Color.HtmlIsValid(s) ? new Color(s) : n.Rgb is { Length: > 2 } r ? new Color(r[0], r[1], r[2]).LinearToSrgb() : Look.Earth; }
    void Rebuild()
    {
        foreach (var c in _pre.GetChildren()) c.QueueFree(); foreach (var c in _list.GetChildren()) c.QueueFree(); _rows.Clear(); var db = GameDb.Get; var E = db.Era[S.Era];
        var ks = _ks; foreach (var (k, n) in Skirmish.Presets(S.Nat)) { if (k == "hel" && !ks.Any(q => q.Hel) || k == "veh" && !ks.Any(q => q.Cls == Cls.Veh) || k == "air" && !ks.Any(q => q.Cls == Cls.Air) || k == "cav" && !ks.Any(q => q.Cls == Cls.Cav) || k == "gun" && !ks.Any(q => q.Cls == Cls.Art)) continue; var b = Look.Push(n, () => { S.Pre = k; S.Army = Fill(k); Sync(); Changed?.Invoke(); }, "Seg"); b.AddThemeFontSizeOverride("font_size", 13); _pre.AddChild(b); }
        var clr = Look.Push("清空", () => { S.Army = []; Sync(); Changed?.Invoke(); }, "Seg"); clr.AddThemeFontSizeOverride("font_size", 13); _pre.AddChild(clr);
        foreach (var g in ks.OrderBy(Txt.ClassRank).GroupBy(Txt.ClassName)) { _list.AddChild(Look.Gap(0, 5)); _list.Add(Look.Margin(8, 0, 0, 0)).AddChild(Look.Text(g.Key, 13, Look.Dim)); foreach (var K in g) _list.AddChild(Row(K)); }
    }
    Control Row(Kind K)
    {
        var box = Look.Col(0); var r = box.Add(Look.Row(4)); var nm = new Button { ThemeTypeVariation = "Bare", FocusMode = FocusModeEnum.None, ClipContents = true, TooltipText = "查看编制、装备和兵器数据" }; nm.CustomMinimumSize = new Vector2(0, 46); nm.Fill(); r.AddChild(nm); var hb = nm.Add(Look.Row(9)).Full(); hb.OffsetLeft = 6; hb.OffsetRight = -2;
        hb.AddChild(new TextureRect { Texture = Ico.Get(Ico.Of(K), 24), CustomMinimumSize = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore, SelfModulate = Look.Ink }); var tx = hb.Add(Look.Col(-2).Fill()); tx.Alignment = BoxContainer.AlignmentMode.Center; var l1 = tx.Add(Look.Text(J.S(K.Raw, "shop") ?? K.Label, 15)); l1.ClipText = true; var l2 = tx.Add(Look.Text(K.Tip ?? "", 12, Look.Dim)); l2.ClipText = true; l2.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        var cost = r.Add(Look.Text(Look.Num(K.Cost), 13, Look.Dim)); cost.CustomMinimumSize = new Vector2(42, 0); cost.HorizontalAlignment = HorizontalAlignment.Right; cost.VerticalAlignment = VerticalAlignment.Center; cost.SizeFlagsVertical = SizeFlags.Fill;
        var sub = r.Add(Look.Push("−", () => Step(K, -1))); var n = r.Add(Look.Text("", 16, null, Look.Bold)); n.CustomMinimumSize = new Vector2(22, 0); n.HorizontalAlignment = HorizontalAlignment.Center; var add = r.Add(Look.Push("＋", () => Step(K, 1))); foreach (var b in new[] { sub, add }) { b.CustomMinimumSize = new Vector2(34, 34); b.SizeFlagsVertical = SizeFlags.ShrinkCenter; foreach (var q in new[] { "normal", "hover", "pressed", "disabled" }) b.AddThemeStyleboxOverride(q, Look.Box(q == "hover" ? Look.BtnHi : q == "disabled" ? new Color(Look.Btn, .35f) : Look.Btn, 4, 2, 4, 2)); b.AddThemeColorOverride("font_pressed_color", Look.Ink); }
        Control de = null; nm.Pressed += () => { if (de == null) box.AddChild(de = Detail(K)); else de.Visible = !de.Visible; }; _rows[K.Id] = (n, sub, add, box); return box;
    }
    public static Control Detail(Kind K)
    {
        var p = Look.Panel(new Color(1, 1, 1, .045f), 12, 7, 12, 9); var v = p.Add(Look.Col(6));
        if (K.Gen >= Gen.Modern00)
        {
            if (K.Cls == Cls.Veh || K.Msl != null) v.AddChild(Look.Text("装甲与穿深为游戏估算，受命中位置和角度影响。", 12, Look.Note, null, true));
            string optic = GameDb.Get.NightOptic(K) switch { 1 => "主动红外", 2 => "微光夜视", 3 => "热成像", _ => null };
            if (optic != null) v.AddChild(Look.Text($"夜间观察设备　{optic}", 12, Look.Note));
        }
        v.AddChild(Look.Text(Txt.Desc(K), 13, Look.Body, null, true)); var g = v.Add(new GridContainer { Columns = 4 }); g.AddThemeConstantOverride("h_separation", 8); g.AddThemeConstantOverride("v_separation", 5);
        foreach (var (n, f) in Txt.Bars(K)) { g.AddChild(Look.Text(n, 12, Look.Dim)); var m = new Meter(6) { Value = f, Col = Look.Ink with { A = .8f } }; m.Fill(); m.SizeFlagsVertical = SizeFlags.ShrinkCenter; g.AddChild(m); } var R = Txt.Real(K); if (R.Length > 0) { v.AddChild(Look.Text(K.Gen >= Gen.Modern00 ? "模拟参数" : "真实数据", 12, Look.Note)); foreach (var s in R) v.AddChild(Look.Text(s, 12, Look.Body, null, true)); } return p;
    }
    void Step(Kind K, int d)
    {
        S.Army ??= []; int n = S.Army.GetValueOrDefault(K.Id), max = Match.MaxOf(S.Era); if (Input.IsKeyPressed(Key.Shift)) d *= 3; for (int i = 0; i < Math.Abs(d); i++)
        {
            if (d > 0) { if (Skirmish.CountOf(S.Army) >= max) { Say?.Invoke($"一边最多 {max} 支部队"); break; } int c = Skirmish.CostOf(S.Army) + K.Cost; if (c > Budget) { Say?.Invoke($"{Who}资金不够，还差 {Look.Num(c - Budget)}"); break; } S.Army[K.Id] = ++n; } else { if (n <= 0) break; if (--n == 0) S.Army.Remove(K.Id); else S.Army[K.Id] = n; }
        }
        Sync(); Changed?.Invoke();
    }
    public void Sync() { var a = S.Army ?? []; int c = Skirmish.CostOf(a), n = Skirmish.CountOf(a), max = Match.MaxOf(S.Era); bool over = c > Budget; _money.Text = $"{Look.Num(c)} / {Look.Num(Budget)}"; _money.AddThemeColorOverride("font_color", over ? Look.BadT : Look.Ink); _num.Text = $"{n} 支，{Look.Num(Skirmish.MenOf(a, Unit))} 人"; _bar.Value = Budget > 0 ? (float)c / Budget : 0; _bar.Col = over ? Look.Bad : Look.Ok; foreach (var (k, r) in _rows) { int q = a.GetValueOrDefault(k); r.n.Text = q == 0 ? "0" : Txt.Digits(q); r.sub.Disabled = q == 0; r.add.Disabled = n >= max; r.row.Modulate = q > 0 ? Colors.White : new Color(1, 1, 1, .72f); } }
}

// 细条
public partial class Meter : Control { float _v; Color _c = Look.Ok; public Meter(float h) { CustomMinimumSize = new Vector2(10, h); MouseFilter = MouseFilterEnum.Ignore; } public Color Back = Look.Faint; public float Value { get => _v; set { value = Math.Clamp(value, 0, 1); if (MathF.Abs(value - _v) < .002f) return; _v = value; QueueRedraw(); } } public Color Col { get => _c; set { if (_c == value) return; _c = value; QueueRedraw(); } } public override void _Draw() { DrawRect(new Rect2(Vector2.Zero, Size), Back); if (_v > 0) DrawRect(new Rect2(0, 0, Size.X * _v, Size.Y), _c); } }

// 挑地图：搜索、按样子分类，缩略图滚到哪读到哪
public partial class MapList : VBoxContainer
{
    readonly HFlowContainer _f = Look.Flow(6, 6); readonly ScrollContainer _sc = Look.Scroll(); readonly LineEdit _q = new() { PlaceholderText = "搜地名、说明", ClearButtonEnabled = true }; readonly List<(MapInfo m, Button b, TextureRect t)> _c = []; int _tick; public Action<MapInfo> On; string _cur; readonly Label _n = Look.Text("", 13, Look.Dim); int _kind;
    public MapList(string cur)
    {
        _cur = cur; AddThemeConstantOverride("separation", 8); var h = this.Add(Look.Row(8)); _q.CustomMinimumSize = new Vector2(240, 0); h.AddChild(_q); h.AddChild(Look.Seg<int>([(0, "全部"), (1, "古代和火枪时代"), (2, "近现代")], 0, v => { _kind = v; Filter(); })); h.AddChild(Look.Push()); h.AddChild(_n); this.Add(_sc.Fill(true, true)).Add(_f.Fill()); _q.TextChanged += _ => Filter();
        foreach (var m in Skirmish.Maps) { var b = new Button { CustomMinimumSize = new Vector2(126, 150), FocusMode = FocusModeEnum.None, TooltipText = Wrap(m.Text), ThemeTypeVariation = "Seg", ToggleMode = true, ButtonPressed = m.Id == cur }; var v = b.Add(Look.Col(3)).Full(); v.OffsetLeft = v.OffsetTop = 5; v.OffsetRight = v.OffsetBottom = -5; var t = v.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(116, 116), MouseFilter = MouseFilterEnum.Ignore }); var l = v.Add(Look.Text(Txt.Map(m.Id), 13)); l.ClipText = true; l.HorizontalAlignment = HorizontalAlignment.Center; if (m.Id == cur) l.AddThemeColorOverride("font_color", Look.Dark); b.Pressed += () => On?.Invoke(m); _f.AddChild(b); _c.Add((m, b, t)); } Filter();
    }
    public static string Wrap(string s, int w = 26) { if (string.IsNullOrEmpty(s)) return ""; var o = new System.Text.StringBuilder(); for (int i = 0; i < s.Length; i++) { if (i > 0 && i % w == 0) o.Append('\n'); o.Append(s[i]); } return o.ToString(); }
    void Filter() { var q = _q.Text.Trim(); int n = 0; foreach (var (m, b, _) in _c) { bool ok = (q == "" || m.Id.Contains(q) || (m.Text?.Contains(q) ?? false)) && (_kind == 0 || _kind == 2 == m.Ww); b.Visible = ok; if (ok) n++; } _n.Text = $"{n} 张"; }
    public override void _Process(double dt) { if (++_tick % 6 != 0 || !IsVisibleInTree()) return; var r = _sc.GetGlobalRect().Grow(160); int k = 0; foreach (var (m, b, t) in _c) if (t.Texture == null && b.Visible && r.Intersects(b.GetGlobalRect()) && !Plans.Failed(m.File)) { t.Texture = Plans.Small(m.File); if (++k > 5) break; } }
}

// 挑国家和年代：左边年代，右边国家，也能直接搜
public partial class NationPick : HBoxContainer
{
    public Action<string, string> On; string _era, _nat; readonly VBoxContainer _r = Look.Col(8); readonly LineEdit _q = new() { PlaceholderText = "搜国家或年代", ClearButtonEnabled = true }; readonly ScrollContainer _s = Look.Scroll(); VBoxContainer _l;
    public NationPick(string nat, string era)
    {
        _nat = nat; _era = era; AddThemeConstantOverride("separation", 14); var sl = this.Add(Look.Scroll()); sl.CustomMinimumSize = new Vector2(216, 0); _l = sl.Add(Look.Col(2).Fill()); var g = new ButtonGroup(); foreach (var e in new[] { (k: "", n: "全部年代", y: "") }.Concat(GameDb.Get.Eras.Select(e => (k: e.Key, n: e.Name, y: e.Yr)))) { var b = Look.Push("", null, "Seg"); b.CustomMinimumSize = new Vector2(200, 40); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = e.k == _era; if (b.ButtonPressed) Callable.From(() => { if (IsInstanceValid(sl) && IsInstanceValid(b)) sl.EnsureControlVisible(b); }).CallDeferred(); b.Text = e.n + (e.y == "" ? "" : "　" + e.y); b.Alignment = HorizontalAlignment.Left; b.AddThemeFontSizeOverride("font_size", 13); var k = e.k; b.Pressed += () => { _era = k; Build(); }; _l.AddChild(b); }
        var v = this.Add(Look.Col(8).Fill(true, true)); v.AddChild(_q); _q.TextChanged += _ => Build(); v.Add(_s.Fill(true, true)).Add(_r.Fill()); Build();
    }
    void Build()
    {
        foreach (var c in _r.GetChildren()) c.QueueFree(); var db = GameDb.Get; var q = _q.Text.Trim(); int n = 0; foreach (var e in db.Eras) { if (q == "" && _era != "" && e.Key != _era) continue; bool em = q != "" && (e.Name.Contains(q) || (e.Yr?.Contains(q) ?? false)); var L = db.Nations(e.Key).Where(x => q == "" || em || x.Name.Contains(q) || (x.Short?.Contains(q) ?? false)).ToArray(); if (L.Length == 0) continue; n += L.Length; _r.AddChild(Look.Text($"{e.Name}　{e.Yr}", 14, Look.Note, Look.Serif)); var f = _r.Add(Look.Flow(6, 6)); foreach (var x in L) { var b = Look.Push(x.Name, () => On?.Invoke(x.Key, e.Key), null, e.Tip == null ? null : MapList.Wrap(e.Tip)); b.CustomMinimumSize = new Vector2(150, 38); b.Alignment = HorizontalAlignment.Left; var c = ArmyPane.CssCol(x); var s = Look.Box(x.Key == _nat && e.Key == _era ? Look.BtnHi : Look.Btn, 14, 6, 10, 6); s.BorderWidthLeft = 5; s.BorderColor = c; b.AddThemeStyleboxOverride("normal", s); var h = (StyleBoxFlat)s.Duplicate(); h.BgColor = Look.BtnHi; b.AddThemeStyleboxOverride("hover", h); f.AddChild(b); } } if (n == 0) _r.AddChild(Look.Text("没有叫这个名字的", 14, Look.Dim));
    }
    public override void _Ready() => _q.GrabFocus();
}
