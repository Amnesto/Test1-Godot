using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.Ui.Sea;

// 一方的舰队：国家、资金条、预设、队形、船型卡片（点名字展开介绍、武器和数值）、加减。对应陆战的 ArmyPane，样子一样
public partial class SeaPane : PanelContainer
{
    public SeaSide S; public Action Changed; public Action<string> NatPicked; public Func<string, Dictionary<string, int>> Fill; public Action<string> Say; public string Who = "我军", Bars = ""; // Bars 数值条和谁比：年代键是和同年代的比，空是全年代一把尺
    public readonly VBoxContainer Tools = Look.Col(5); readonly VBoxContainer _nat = Look.Col(6), _list = Look.Col(2); readonly HFlowContainer _pre = Look.Flow(4, 4); readonly Label _title = Look.Text("", 21, null, Look.Serif), _money = Look.Text("", 17, null, Look.Bold), _num = Look.Text("", 13, Look.Dim); readonly Meter _bar = new(5); readonly PanelContainer _head = Look.Panel(Look.Solid, 14, 9, 14, 10);
    readonly Dictionary<string, (Label n, Button sub, Button add, Control row, ShipType t)> _rows = []; string _key, _natKey; readonly bool _pickNat; bool _lake; ShipType[] _pool = []; OptionButton _form; SeaForm _auto; ScrollContainer _sc; Control _shop; VBoxContainer _roll;

    // 一栏多宽。船名比兵种名长得多，比陆战的宽一点
    public static float Wide(float w) => w > 1700 ? 430 : w > 1450 ? 392 : w > 1350 ? 340 : 316;
    public SeaPane(bool pickNat)
    {
        _pickNat = pickNat; AddThemeStyleboxOverride("panel", Look.Box(Look.Deep)); var v = this.Add(Look.Col(0)); v.AddChild(_head); var h = _head.Add(Look.Col(7)); _title.ClipText = true; h.AddChild(_title); h.AddChild(_nat); _nat.Visible = pickNat; h.AddChild(Tools); _shop = v.Add(Look.Col(0)); _shop.Fill(true, true); var m = _shop.Add(Look.Margin(14, 9, 14, 6)).Add(Look.Col(7)); var r = m.Add(Look.Row(8)); r.AddChild(_money); r.AddChild(Look.Push()); _num.ClipText = false; r.AddChild(_num); m.AddChild(_bar); m.AddChild(_pre);
        var f = m.Add(Look.Row(8)); var fl = f.Add(Look.Text("队形", 13, Look.Dim)); fl.VerticalAlignment = VerticalAlignment.Center; fl.SizeFlagsVertical = SizeFlags.Fill; _form = f.Add(Look.Pick(SeaOpt.Forms, 0, q => { S.Form = q; Tip(); Changed?.Invoke(); })); _form.Fill(); _sc = _shop.Add(Look.Scroll()); _sc.VerticalScrollMode = ScrollContainer.ScrollMode.Reserve; _sc.Fill(true, true); _sc.Add(Look.Margin(6, 0, 6, 8).Fill()).Add(_list.Fill()); _roll = v.Add(Look.Col(0)); _roll.Fill(true, true); _roll.Visible = false;
    }
    public void Set(SeaSide s, bool lake)
    {
        S = s; _shop.Visible = true; _roll.Visible = false; _nat.Visible = _pickNat; string N = SeaShop.NatName(s.Nat, s.Era); _title.Text = _pickNat ? Who + "　" + N : N + "　" + SeaOpt.ShortEra(s.Era); Head(Tint ?? Col(s.Nat));
        string nk = s.Era + s.Nat; if (_pickNat && nk != _natKey) { _natKey = nk; foreach (var q in _nat.GetChildren()) q.QueueFree(); var f = _nat.Add(Look.Flow(3, 3)); var g = new ButtonGroup(); foreach (var n in SeaShop.Nations(s.Era)) { bool ok = SeaShop.Has(n, s.Era); string full = SeaShop.NatName(n, s.Era), shor = GameDb.Get.Nat.TryGetValue(n, out var nn) ? nn.Short ?? nn.Name : full; var b = Look.Push(shor, null, "Seg", ok ? full : SeaShop.NoFleet(n, s.Era)); b.AddThemeFontSizeOverride("font_size", 13); var k = n; if (ok) { b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = n == s.Nat; b.Pressed += () => { if (k != S.Nat) NatPicked?.Invoke(k); }; } else { Grey(b); b.Pressed += () => Say?.Invoke(SeaShop.NoFleet(k, S.Era)); } f.AddChild(b); } }
        _lake = lake; string key = s.Nat + "|" + s.Era + "|" + lake; if (key != _key) { _key = key; _pool = SeaShop.Pool(s.Nat, s.Era, true); Rebuild(); } for (int i = 0; i < SeaOpt.Forms.Length; i++) if (SeaOpt.Forms[i].v == s.Form) _form.Selected = i; Tip(); Sync();
    }
    // 大乱斗里栏头用这一方选的颜色（和海图、战斗里一致），遭遇战用国色；太亮的压暗，白字才看得清
    public Color? Tint; void Head(Color c) => ((StyleBoxFlat)_head.GetThemeStylebox("panel")).BgColor = c.Darkened(Math.Clamp((c.Luminance - .12f) * 1.1f, .12f, .62f)) with { A = .97f };
    // 名仗：船是定死的，只列名单
    public void Roll(string title, Color c, IReadOnlyList<(string head, string body)> L)
    {
        _title.Text = title; Head(c); _shop.Visible = false; _nat.Visible = false; _roll.Visible = true; foreach (var q in _roll.GetChildren()) q.QueueFree(); var sc = _roll.Add(Look.Scroll()); sc.Fill(true, true); var v = sc.Add(Look.Margin(16, 10, 14, 12).Fill()).Add(Look.Col(10).Fill()); foreach (var (h, b) in L) { var d = v.Add(Look.Col(3)); d.AddChild(Look.Text(h, 14, Look.Note, Look.Serif)); d.AddChild(Look.Text(b, 13, Look.Body, null, true)); }
    }
    // 自动会排成什么（摆船的算完才知道）
    public void AutoForm(SeaForm f) { if (f == _auto) return; _auto = f; _form.SetItemText(0, f == SeaForm.Auto ? "自动" : $"自动（{SeaTxt.FormName(f)}）"); }
    void Tip() { bool old = _pool.Length > 0 && _pool.All(SeaShop.Old); _form.TooltipText = MapList.Wrap(SeaTxt.FormTip((SeaForm)S.Form, old), 24); }
    public static void Grey(Button b) { b.AddThemeColorOverride("font_color", new Color(Look.Dim, .5f)); b.AddThemeColorOverride("font_hover_color", new Color(Look.Dim, .75f)); }
    // 国色：海军表里可能有陆战没有的国家，那就用土色
    public static Color Col(string nat) => GameDb.Get.Nat.TryGetValue(nat, out var n) ? ArmyPane.CssCol(n) : Look.Earth;

    void Rebuild()
    {
        foreach (var c in _pre.GetChildren()) c.QueueFree(); foreach (var c in _list.GetChildren()) c.QueueFree(); _rows.Clear(); foreach (var (k, n, tip) in new[] { ("bal", "均衡", "大舰和护卫舰都有"), ("big", "重舰", "钱多花在大舰上"), ("lite", "轻舰", "多要快船和小船") }) { var b = Look.Push(n, () => { S.Pre = k; S.Army = Fill(k); Sync(); Changed?.Invoke(); }, "Seg", tip); b.AddThemeFontSizeOverride("font_size", 13); _pre.AddChild(b); }
        var clr = Look.Push("清空", () => { S.Army = []; Sync(); Changed?.Invoke(); }, "Seg"); clr.AddThemeFontSizeOverride("font_size", 13); _pre.AddChild(clr); foreach (var g in _pool.GroupBy(SeaShop.Of).OrderBy(g => g.Key)) { _list.AddChild(Look.Gap(0, 5)); _list.Add(Look.Margin(8, 0, 0, 0)).AddChild(Look.Text(SeaShop.Titles(g.Key, g), 13, Look.Dim)); foreach (var t in g) _list.AddChild(Row(t)); }
    }
    Control Row(ShipType t)
    {
        var box = Look.Col(0); var r = box.Add(Look.Row(4)); var nm = new Button { ThemeTypeVariation = "Bare", FocusMode = FocusModeEnum.None, ClipContents = true, TooltipText = SeaShop.Name(t) + "\n" + SeaShop.Row(t) + "\n点一下看介绍、武器和数值" }; nm.CustomMinimumSize = new Vector2(0, 46); nm.Fill(); r.AddChild(nm); var hb = nm.Add(Look.Row(9)).Full(); hb.OffsetLeft = 6; hb.OffsetRight = -2;
        hb.AddChild(new TextureRect { Texture = Ico.Get(SeaShop.Icon(t), 24), CustomMinimumSize = new Vector2(24, 24), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore, SelfModulate = Look.Ink }); var tx = hb.Add(Look.Col(-2).Fill()); tx.Alignment = BoxContainer.AlignmentMode.Center; string name = SeaShop.Brief(t, _pool); tx.AddChild(Look.Text(name, name.Length > 11 ? 14 : 15, null, null, true)); tx.AddChild(Look.Text(t.LocalOnly && !_lake ? "仅限湖泊海图" : SeaShop.Row(t), 12, t.LocalOnly && !_lake ? Look.Note : Look.Dim, null, true)); void High() => nm.CustomMinimumSize = new Vector2(0, MathF.Max(46, tx.GetCombinedMinimumSize().Y + 8)); tx.MinimumSizeChanged += High; // 名字、小字一行放不下就折行，这一行跟着变高
        var cost = r.Add(Look.Text(SeaTxt.Num(SeaShop.Unit(t)), 13, Look.Dim)); cost.CustomMinimumSize = new Vector2(42, 0); cost.HorizontalAlignment = HorizontalAlignment.Right; cost.VerticalAlignment = VerticalAlignment.Center; cost.SizeFlagsVertical = SizeFlags.Fill;
        var sub = r.Add(Look.Push("−", () => Step(t, -1))); var n = r.Add(Look.Text("", 16, null, Look.Bold)); n.CustomMinimumSize = new Vector2(22, 0); n.HorizontalAlignment = HorizontalAlignment.Center; var add = r.Add(Look.Push("＋", () => Step(t, 1))); foreach (var b in new[] { sub, add }) { b.CustomMinimumSize = new Vector2(34, 34); b.SizeFlagsVertical = SizeFlags.ShrinkCenter; foreach (var q in new[] { "normal", "hover", "pressed", "disabled" }) b.AddThemeStyleboxOverride(q, Look.Box(q == "hover" ? Look.BtnHi : q == "disabled" ? new Color(Look.Btn, .35f) : Look.Btn, 4, 2, 4, 2)); b.AddThemeColorOverride("font_pressed_color", Look.Ink); }
        if (t.LocalOnly && !_lake) { add.Disabled = true; add.TooltipText = "这型船只在湖泊海图可用"; }
        Control de = null; nm.Pressed += () => { if (de == null) box.AddChild(de = Detail(t, Bars, name != SeaShop.Name(t))); else de.Visible = !de.Visible; }; _rows[t.Key] = (n, sub, add, box, t); return box;
    }
    public static Control Detail(ShipType t, string era, bool full = false)
    {
        var p = Look.Panel(new Color(1, 1, 1, .045f), 12, 7, 12, 9); var v = p.Add(Look.Col(6)); if (full) v.AddChild(Look.Text(SeaShop.Name(t), 13, Look.Ink, Look.Bold, true)); if (SeaShop.About(t) is { Length: > 0 } ab) v.AddChild(Look.Text(ab, 13, Look.Body, null, true)); int max = SeaShop.Max(t); if (max < 9) v.AddChild(Look.Text(SeaShop.Limit(t, max), 12, Look.Note, null, true)); void L(string k, string s) { if (s == "") return; v.AddChild(Look.Text(k, 12, Look.Note)); v.AddChild(Look.Text(s, 12, Look.Body, null, true)); } L("武器", SeaShop.Arms(t)); L("舰载机", SeaShop.AirOf(t));
        L("尺寸", $"长 {t.L:0.#} 米，宽 {t.B:0.#} 米，吃水 {t.Dr:0.#} 米，{SeaTxt.Num(t.Crew)} 人"); var g = v.Add(new GridContainer { Columns = 3 }); g.AddThemeConstantOverride("h_separation", 8); g.AddThemeConstantOverride("v_separation", 4); foreach (var b in SeaShop.Bars(t, era)) { g.AddChild(Look.Text(b.Name, 12, Look.Dim)); var m = new Meter(6) { Value = b.K, Col = Look.Ink with { A = .8f } }; m.Fill(); m.SizeFlagsVertical = SizeFlags.ShrinkCenter; g.AddChild(m); var q = g.Add(Look.Text(b.Val, 12, Look.Body)); q.HorizontalAlignment = HorizontalAlignment.Right; } return p;
    }
    void Step(ShipType t, int d)
    {
        S.Army ??= []; if (Input.IsKeyPressed(Key.Shift)) d *= 3; for (int i = 0; i < Math.Abs(d); i++) { int n = S.Army.GetValueOrDefault(t.Key); if (d > 0) { string w = SeaShop.CantAdd(S.Army, t, S.Funds, Who); if (w != "") { if (i == 0) Say?.Invoke(w); break; } S.Army[t.Key] = n + 1; } else if (n <= 0) break; else if (n == 1) S.Army.Remove(t.Key); else S.Army[t.Key] = n - 1; } Sync(); Changed?.Invoke();
    }
    public void Sync()
    {
        var a = S.Army ?? []; float c = SeaShop.Cost(a); bool over = c > S.Funds + .01f; _money.Text = $"{SeaTxt.Num(c)} / {SeaTxt.Num(S.Funds)}"; _money.AddThemeColorOverride("font_color", over ? Look.BadT : Look.Ink); _num.Text = $"{SeaShop.Ships(a)} 艘，{SeaTxt.Num(SeaShop.Crew(a))} 人"; _num.TooltipText = SeaShop.Head(a) + $"。一边最多 {SeaShop.MaxU} 组、{SeaShop.MaxN} 艘"; _bar.Value = S.Funds > 0 ? c / S.Funds : 0; _bar.Col = over ? Look.Bad : Look.Ok;
        foreach (var (k, r) in _rows) { int q = a.GetValueOrDefault(k); r.n.Text = q == 0 ? "0" : Txt.Digits(q); r.sub.Disabled = q == 0; r.add.Modulate = SeaShop.CantAdd(a, r.t, S.Funds, Who) == "" ? Colors.White : new Color(1, 1, 1, .4f); r.row.Modulate = q > 0 ? Colors.White : new Color(1, 1, 1, .72f); }
    }
}
