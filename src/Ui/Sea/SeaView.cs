using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.Ui.Sea;

// 海图预览：按现在的配置真的摆一遍船，画出两边从哪来、隔多远。摆船在后台，改得快时只算最后一次
public partial class SeaView : Control
{
    public SeaMini.Plan Now; public Action Loaded; SeaSkirmish.Options _o; Color[] _cols = []; string[] _names = []; int _me = -1, _ask, _got; float _wait = -1; Task<SeaMini.Plan> _t; int _tn; ImageTexture _tex; string _err = ""; public string Err => _err; bool _open = true;
    public SeaView() { ClipContents = true; MouseFilter = MouseFilterEnum.Ignore; }
    public void Show(SeaSkirmish.Options o, Color[] cols, string[] names, int me) { _o = o; _cols = cols; _names = names; _me = me; _ask++; _wait = Now == null ? 0 : .2f; QueueRedraw(); }
    public bool Busy => _got != _ask; public override void _ExitTree() => _open = false;
    public override void _Process(double dt)
    {
        if (_t is { IsCompleted: true }) { var t = _t; _t = null; _got = _tn; if (t.IsFaulted) { _err = t.Exception!.GetBaseException().Message; Now = null; GD.PushWarning("海图预览没搭起来：" + t.Exception.GetBaseException()); } else { _err = ""; Now = t.Result; _tex = ImageTexture.CreateFromImage(Image.CreateFromData(_pw, _ph, false, Image.Format.Rgba8, Now.Px)); } QueueRedraw(); if (_open) Loaded?.Invoke(); }
        if (_t == null && _got != _ask && _o != null && Size.X > 40 && Size.Y > 40 && (_wait -= (float)dt) <= 0) { _tn = _ask; var o = _o; float k = MathF.Min(1, 640 / MathF.Max(Size.X, Size.Y)); int w = _pw = Math.Max(32, (int)(Size.X * k)), h = _ph = Math.Max(32, (int)(Size.Y * k)); _t = Task.Run(() => SeaMini.Build(o, w, h)); }
    }
    int _pw, _ph; public override void _Notification(int what) { if (what == NotificationResized && _o != null && (Now == null || MathF.Abs(Size.X / MathF.Max(1, Size.Y) - (float)_pw / Math.Max(1, _ph)) > .02f)) { _ask++; _wait = .2f; } }
    Vector2 At(float x, float z) { float k = Size.Y / Now.Span; return new Vector2(Size.X / 2 + (x - Now.Cx) * k, Size.Y / 2 + (z - Now.Cz) * k); }
    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size); DrawRect(all, new Color("1b2f3c")); if (Now == null || _tex == null) { Mid(_err != "" ? "这样摆不下：" + _err : "正在摆船", Size / 2, 15, _err != "" ? Look.BadT : Look.Dim); return; } DrawTextureRect(_tex, all, false); float k = Size.Y / Now.Span;
        // 网格和比例尺
        float g = SeaMini.Grid(Now.Span / 1.66f); for (float x = MathF.Ceiling((Now.Cx - Size.X / 2 / k) / g) * g; x < Now.Cx + Size.X / 2 / k; x += g) { float u = At(x, 0).X; DrawLine(new Vector2(u, 0), new Vector2(u, Size.Y), new Color(1, 1, 1, .06f), 1); } for (float z = MathF.Ceiling((Now.Cz - Now.Span / 2) / g) * g; z < Now.Cz + Now.Span / 2; z += g) { float u = At(0, z).Y; DrawLine(new Vector2(0, u), new Vector2(Size.X, u), new Color(1, 1, 1, .06f), 1); }
        foreach (var d in Now.Dots) Ship(this, At(d.x, d.z), d.dir, Math.Clamp(d.len * .1f + 3, 5, 12), C(d.fac), null);
        var put = new List<Rect2>(); for (int i = 0; i < Now.Tags.Count && i < _names.Length; i++) { var t = Now.Tags[i]; string s = _names[i]; bool me = i == _me; float w = Look.Bold.GetStringSize(Lang.T(s), HorizontalAlignment.Left, -1, 14).X + 14; var p = At(t.x, t.z); float cy = Size.Y / 2, y0 = p.Y, y1 = p.Y; foreach (var d in Now.Dots) if (d.fac == i) { float y = At(d.x, d.z).Y; y0 = MathF.Min(y0, y); y1 = MathF.Max(y1, y); } var r = new Rect2(p.X - w / 2, p.Y > cy ? y1 + 9 : y0 - 31, w, 22); for (int q = 0; q < 8 && put.Any(o => o.Intersects(r)); q++) r.Position += new Vector2(0, p.Y > cy ? 24 : -24); r.Position = new Vector2(Math.Clamp(r.Position.X, 4, MathF.Max(4, Size.X - w - 4)), Math.Clamp(r.Position.Y, 4, Size.Y - 26)); put.Add(r); var c = C(i); DrawRect(r, c.Darkened(.25f) with { A = .92f }); if (me) DrawRect(r, Look.Ink, false, 1); DrawString(Look.Bold, r.Position + new Vector2(7, 16), Lang.T(s), HorizontalAlignment.Left, -1, 14, Look.On(c.Darkened(.25f))); }
        // 风从哪来
        var wd = Now.Set.Wind; float wk = SeaTxt.Kt(wd); if (wk >= 1) { string s = SeaTxt.Wind(wd); float w = Look.Sans.GetStringSize(Lang.T(s), HorizontalAlignment.Left, -1, 12).X + 40; DrawRect(new Rect2(6, 6, w, 24), new Color(.07f, .07f, .055f, .74f)); Arrow(new Vector2(20, 18), new Vector2(wd.X, wd.Z).Normalized(), 9, Look.Ink); DrawString(Look.Sans, new Vector2(34, 22), Lang.T(s), HorizontalAlignment.Left, -1, 12, Look.Ink); }
        { string s = $"开场相距 {SeaTxt.Far(Now.Sep)}，一格 {SeaTxt.Far(g)}"; float w = Look.Sans.GetStringSize(Lang.T(s), HorizontalAlignment.Left, -1, 12).X + 14; DrawRect(new Rect2(Size.X - w - 6, Size.Y - 28, w, 22), new Color(.07f, .07f, .055f, .74f)); DrawString(Look.Sans, new Vector2(Size.X - w + 1, Size.Y - 12), Lang.T(s), HorizontalAlignment.Left, -1, 12, Look.Ink); } if (Busy) Mid("正在重摆", new Vector2(Size.X / 2, 20), 12, Look.Dim);
    }
    Color C(int i) => i < _cols.Length ? _cols[i] : BrawlPage.Pal[i % 8]; void Mid(string s, Vector2 p, int size, Color c) { foreach (var line in s.Split('\n')) { float w = Look.Sans.GetStringSize(Lang.T(line), HorizontalAlignment.Left, -1, size).X; DrawString(Look.Sans, p - new Vector2(w / 2, 0), Lang.T(line), HorizontalAlignment.Left, -1, size, c); p.Y += size + 5; } }
    void Arrow(Vector2 o, Vector2 d, float r, Color c) { var n = new Vector2(-d.Y, d.X); DrawLine(o - d * r, o + d * r * .3f, c, 2); DrawColoredPolygon([o + d * r, o + n * r * .55f, o - n * r * .55f], c); }
    // 图上的小船：尖头朝着航向。小地图和战报也用
    public static void Ship(CanvasItem on, Vector2 p, float dir, float len, Color c, Color? edge)
    {
        var (s, k) = MathF.SinCos(dir); var d = new Vector2(s, k); var n = new Vector2(-k, s); float a = len / 2, b = MathF.Max(1.1f, len * .19f); Vector2[] P = [p + d * a, p + d * a * .35f + n * b, p - d * a + n * b * .7f, p - d * a - n * b * .7f, p + d * a * .35f - n * b]; if (edge is { } e) { float q = a + 1.6f, w = b + 1.5f; on.DrawColoredPolygon([p + d * q, p + d * a * .35f + n * w, p - d * q + n * w * .8f, p - d * q - n * w * .8f, p + d * a * .35f - n * w], e); } on.DrawColoredPolygon(P, c);
    }
}

// 选图用的小图：后台一张张算，算过的记着。一百多张全算完也只有几兆
public static class SeaPlans
{
    const int W = 144, H = 108; static readonly Dictionary<string, Texture2D> _t = []; static readonly Dictionary<string, Task<byte[]>> _run = [];
    // 没好时返回空，过几帧再来问
    public static Texture2D Small(SeaMapDef m)
    {
        if (_t.TryGetValue(m.Key, out var t)) return t;
        // 切换年代或滚动出视口后，旧卡片不再询问自己的小图。收完其他图的任务，防止三个位置一直被占满。
        foreach (var (key, task) in _run)
        {
            if (!task.IsCompleted) continue;
            _run.Remove(key);
            if (task.IsFaulted)
            {
                GD.PushError($"海图 {key} 的小图没画出来：" + task.Exception!.GetBaseException());
                _t[key] = new PlaceholderTexture2D();
            }
            else _t[key] = ImageTexture.CreateFromImage(Image.CreateFromData(W, H, false, Image.Format.Rgba8, task.Result));
        }
        if (_t.TryGetValue(m.Key, out t)) return t;
        if (_run.Count < 3 && !_run.ContainsKey(m.Key)) _run[m.Key] = Task.Run(() => SeaMini.Thumb(m, Radius(m), W, H));
        return null;
    }
    // 这张图按它自己年代的船来打，战场有多大
    public static float Radius(SeaMapDef m) { string e = m.Eras.FirstOrDefault() ?? "nap"; var o = new SeaSkirmish.Options { Map = m }; string n = SeaShop.Nations(e).FirstOrDefault(k => SeaShop.Has(k, e)) ?? "gb"; for (int i = 0; i < 2; i++) o.Sides.Add(new SeaSkirmish.Side { Nation = n, Era = e }); SeaSkirmish.Span(o, out _, out float r); return r; }
}

// 挑海图：搜索、按年代分。装不下现在这些船的变灰，指着写原因
public partial class SeaMapList : VBoxContainer
{
    readonly HFlowContainer _f = Look.Flow(6, 6); readonly ScrollContainer _sc = Look.Scroll(); readonly LineEdit _q = new() { PlaceholderText = "搜海名、说明", ClearButtonEnabled = true }; readonly Label _n = Look.Text("", 13, Look.Dim); readonly List<Card> _c = []; string _era; int _tick; public Action<SeaMapDef> On; public Action<string> Say; readonly Func<SeaMapDef, string> _why; Task _job; volatile bool _stop;
    sealed class Card { public SeaMapDef M; public Button B; public TextureRect T; public Label L; public string Why; public bool Told; }
    // era 空：全部海图；why 装不装得下，后台算
    public SeaMapList(string cur, string era, Func<SeaMapDef, string> why)
    {
        _why = why; _era = era; AddThemeConstantOverride("separation", 8); var h = this.Add(Look.Row(8)); _q.CustomMinimumSize = new Vector2(240, 0); h.AddChild(_q); var L = new List<(string v, string t)> { ("", "全部年代") }; foreach (var e in GameDb.Get.SeaEras) if (SeaOpt.Maps(e.Key).Length > 0) L.Add((e.Key, e.Name)); h.AddChild(Look.Pick(L, era, v => { _era = v; Filter(); })); h.AddChild(Look.Push()); h.AddChild(_n); this.Add(_sc.Fill(true, true)).Add(_f.Fill()); _q.TextChanged += _ => Filter();
        foreach (var m in SeaDb.Get.Maps) { var b = new Button { CustomMinimumSize = new Vector2(154, 150), FocusMode = FocusModeEnum.None, ThemeTypeVariation = "Seg", ToggleMode = true, ButtonPressed = m.Key == cur, TooltipText = Tip(m) }; var v = b.Add(Look.Col(2)).Full(); v.OffsetLeft = v.OffsetTop = 5; v.OffsetRight = v.OffsetBottom = -5; var t = v.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(144, 104), MouseFilter = MouseFilterEnum.Ignore }); var l = v.Add(Look.Text(m.Name, 13)); l.ClipText = true; l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.HorizontalAlignment = HorizontalAlignment.Center; var y = v.Add(Look.Text(SeaOpt.When(m), 11, Look.Dim)); y.HorizontalAlignment = HorizontalAlignment.Center; if (m.Key == cur) { l.AddThemeColorOverride("font_color", Look.Dark); y.AddThemeColorOverride("font_color", new Color("5a5547")); } var c = new Card { M = m, B = b, T = t, L = l }; b.Pressed += () => { if (!string.IsNullOrEmpty(c.Why)) { b.SetPressedNoSignal(m.Key == cur); Say?.Invoke(m.Name + "打不了：" + c.Why); } else On?.Invoke(m); }; _f.AddChild(b); _c.Add(c); }
        var all = _c.OrderByDescending(c => c.M.Key == cur).ToArray(); if (why != null) _job = Task.Run(() => { foreach (var c in all) { if (_stop) return; c.Why = _why(c.M) ?? ""; } }); Filter(); if (all.Length > 0 && all[0].M.Key == cur) { var b = all[0].B; Ready += () => Later(b); }
    }
    // 排好版以后滚到现在用的那张
    async void Later(Button b) { for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (IsInstanceValid(b) && IsInsideTree()) _sc.EnsureControlVisible(b); }
    static string Tip(SeaMapDef m) => $"{m.Name}{(m.Year != 0 ? "　" + SeaOpt.When(m) : "")}\n{MapList.Wrap(SeaOpt.Tip(m))}";
    void Filter() { var q = _q.Text.Trim(); int n = 0; foreach (var c in _c) { bool ok = (q == "" ? _era == "" || c.M.Eras.Contains(_era) : (SeaOpt.Has(c.M, q) || Tongue.Has(c.M.Name, q) || Tongue.Has(SeaOpt.Tip(c.M), q))); c.B.Visible = ok; if (ok) n++; } _n.Text = $"{n} 张"; }
    public override void _Process(double dt)
    {
        if (++_tick % 6 != 0 || !IsVisibleInTree()) return; if (_job is { IsFaulted: true }) { GD.PushError("海图装不装得下没算完：" + _job.Exception!.GetBaseException()); _job = null; } var r = _sc.GetGlobalRect().Grow(160); foreach (var c in _c) { if (c.T.Texture == null && c.B.Visible && r.Intersects(c.B.GetGlobalRect())) c.T.Texture = SeaPlans.Small(c.M); if (!c.Told && c.Why != null) { c.Told = true; if (c.Why != "") { c.B.Modulate = new Color(1, 1, 1, .42f); c.B.TooltipText = "打不了：" + MapList.Wrap(c.Why) + "\n" + Tip(c.M); } } }
    }
    public override void _ExitTree() => _stop = true;
}

// 挑国家和年代：样子同陆战的 NationPick，没有海军的国家变灰，点了说原因
public partial class SeaNatPick : HBoxContainer
{
    public Action<string, string> On; public Action<string> Say; string _era; readonly string _nat, _era0; readonly VBoxContainer _r = Look.Col(8); readonly LineEdit _q = new() { PlaceholderText = "搜国家或年代", ClearButtonEnabled = true };
    public SeaNatPick(string nat, string era)
    {
        _nat = nat; _era = _era0 = era; AddThemeConstantOverride("separation", 14); var sl = this.Add(Look.Scroll()); sl.CustomMinimumSize = new Vector2(216, 0); var l = sl.Add(Look.Col(2).Fill()); var g = new ButtonGroup(); foreach (var e in new[] { (k: "", n: "全部年代", y: "") }.Concat(GameDb.Get.SeaEras.Select(e => (k: e.Key, n: SeaOpt.ShortEra(e.Key), y: e.Yr)))) { var b = Look.Push(e.n + (e.y == "" ? "" : "　" + e.y), null, "Seg"); b.CustomMinimumSize = new Vector2(200, 40); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = e.k == _era; b.Alignment = HorizontalAlignment.Left; b.AddThemeFontSizeOverride("font_size", 13); var k = e.k; b.Pressed += () => { _era = k; Build(); }; l.AddChild(b); }
        var v = this.Add(Look.Col(8).Fill(true, true)); v.AddChild(_q); _q.TextChanged += _ => Build(); v.Add(Look.Scroll().Fill(true, true)).Add(_r.Fill()); Build();
    }
    void Build()
    {
        foreach (var c in _r.GetChildren()) c.QueueFree(); var q = _q.Text.Trim(); int n = 0; foreach (var e in GameDb.Get.SeaEras) { if (q == "" && _era != "" && e.Key != _era) continue; bool em = q != "" && (Tongue.Has(e.Name, q) || Tongue.Has(e.Yr, q)); var L = SeaShop.Nations(e.Key).Select(k => (k, n: SeaShop.NatName(k, e.Key), ok: SeaShop.Has(k, e.Key))).Where(x => q == "" || em || Tongue.Has(x.n, q)).OrderByDescending(x => x.ok).ToArray(); if (L.Length == 0) continue; n += L.Length; _r.AddChild(Look.Text($"{e.Name}　{e.Yr}", 14, Look.Note, Look.Serif)); var f = _r.Add(Look.Flow(6, 6)); foreach (var x in L) { string why = x.ok ? "" : SeaShop.NoFleet(x.k, e.Key); var b = Look.Push(x.n, () => { if (x.ok) On?.Invoke(x.k, e.Key); else Say?.Invoke(why); }, null, x.ok ? e.Tip == null ? null : MapList.Wrap(SeaOpt.EraTip(e.Key)) : why); b.CustomMinimumSize = new Vector2(150, 38); b.Alignment = HorizontalAlignment.Left; var s = Look.Box(x.k == _nat && e.Key == _era0 ? Look.BtnHi : Look.Btn, 14, 6, 10, 6); s.BorderWidthLeft = 5; s.BorderColor = SeaPane.Col(x.k); b.AddThemeStyleboxOverride("normal", s); var h = (StyleBoxFlat)s.Duplicate(); h.BgColor = Look.BtnHi; b.AddThemeStyleboxOverride("hover", h); if (!x.ok) { SeaPane.Grey(b); b.Modulate = new Color(1, 1, 1, .6f); } f.AddChild(b); } } if (n == 0) _r.AddChild(Look.Text("没有叫这个名字的", 14, Look.Dim));
    }
    public override void _Ready() => _q.GrabFocus();
}
