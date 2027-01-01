using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 部队卡片条：按编队分组，最多 26 张。放得下就一排大卡片，放不下先变窄，再排成两排小卡片
public partial class CardBar : Control
{
    readonly Play P; readonly Dictionary<int, Card> _c = []; readonly List<(Groups.G g, Rect2 r, HBoxContainer h)> _g = []; int _ver = -1; float _w = -1; bool _two; public int Hov = -1; float _cw, _ch; int _tick; ulong _whole; List<int> _drag; Vector2 _dm, _dp; int _press = -1; (Groups.G g, int at, float x) _to;
    const float Head = 25;
    public CardBar(Play p) { P = p; MouseFilter = MouseFilterEnum.Ignore; }
    // 每 6 帧轮着看一遍，变了的才重画
    public void Step(bool now) { if (P.Obs) return; if (_ver != P.Groups.Ver || MathF.Abs(_w - Size.X) > .5f) Layout(); int n = 0; ulong whole = 0; foreach (var (g, _, _) in _g) { if (P.Groups.Whole(g)) whole |= 1ul << n; n++; } if (whole != _whole) { _whole = whole; Heads(); } _tick++; foreach (var c in _c.Values) if (now || (c.U + _tick) % 6 == 0) c.Look_(); }
    void Layout()
    {
        _ver = P.Groups.Ver; _w = Size.X; foreach (var (_, _, h) in _g) h.QueueFree(); _g.Clear(); var L = P.Groups.L; int n = L.Sum(g => g.Ids.Count); float gaps = MathF.Max(0, L.Count - 1) * 10; if (n == 0) return; float w = (_w - gaps) / n - 3; _two = w < 60; if (_two) { int cols = L.Sum(g => (g.Ids.Count + 1) / 2); w = (_w - gaps) / cols - 3; _cw = Math.Clamp(MathF.Floor(w), 40, 84); _ch = 41; } else { _cw = Math.Clamp(MathF.Floor(w), 60, 80); _ch = 74; }
        float x = 0; var seen = new HashSet<int>(); foreach (var g in L) { int k = 0, rows = _two && g.Ids.Count > 1 ? 2 : 1, cols = (g.Ids.Count + rows - 1) / rows; foreach (var u in g.Ids) { if (!_c.TryGetValue(u, out var c)) { c = new Card(this, u); _c[u] = c; AddChild(c); } seen.Add(u); int col = _two ? k / rows : k, row = _two ? k % rows : 0; c.Position = new Vector2(x + col * (_cw + 3), Head + row * (_ch + 3) + (_two && rows == 1 ? 0 : 0)); c.Size = new Vector2(_cw, _ch); c.Key = -1; k++; } float gw = MathF.Max(1, cols) * (_cw + 3) - 3; var h = new HBoxContainer { Position = new Vector2(x, 0), Size = new Vector2(gw, 22), MouseFilter = MouseFilterEnum.Ignore }; h.AddThemeConstantOverride("separation", 2); AddChild(h); _g.Add((g, new Rect2(x, 0, gw, Head + (_two ? 2 * _ch + 3 : _ch)), h)); x += gw + 10; }
        foreach (var (u, c) in _c.ToArray()) if (!seen.Contains(u)) { c.QueueFree(); _c.Remove(u); } float H = Head + (_two ? 2 * _ch + 3 : _ch); if (CustomMinimumSize.Y != H) CustomMinimumSize = new Vector2(0, H); _whole = ulong.MaxValue;
    }
    // 队名一排；整队选中时出现改名、解散
    void Heads()
    {
        int i = 0; foreach (var (g, r, h) in _g)
        {
            foreach (var q in h.GetChildren()) q.QueueFree(); bool on = (_whole >> i & 1) != 0; int k = i + 1; i++; string t = (k <= 9 && r.Size.X > 92 ? $"⇧{k} " : "") + Lang.T(g.Name); var b = Look.Push(t, () => P.Groups.Pick(g), "Pane", $"{g.Name}，{g.Ids.Count} 支。点一下全选" + (k <= 9 ? $"（Shift+{k}），连点两下镜头过去" : "")); b.ToggleMode = true; b.SetPressedNoSignal(on); b.AddThemeFontSizeOverride("font_size", 12); b.ClipText = true; b.CustomMinimumSize = new Vector2(MathF.Min(r.Size.X, Look.Sans.GetStringSize(Lang.T(t), HorizontalAlignment.Left, -1, 12).X + 16), 22); foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed" }) { var x = (StyleBoxFlat)b.GetThemeStylebox(s, "Pane").Duplicate(); x.ContentMarginLeft = x.ContentMarginRight = 7; x.ContentMarginTop = x.ContentMarginBottom = 1; b.AddThemeStyleboxOverride(s, x); } h.AddChild(b);
            if (!on || !g.Own) continue; var e = Look.Push("改名", () => Rename(g, h), "Pane"); var f = Look.Push("解散", () => P.Groups.Free(g), "Pane", "各回原来的队"); foreach (var q in new[] { e, f }) { q.AddThemeFontSizeOverride("font_size", 12); q.AddThemeColorOverride("font_color", Look.Note); h.AddChild(q); }
        }
    }
    void Rename(Groups.G g, HBoxContainer h) { foreach (var q in h.GetChildren()) ((Control)q).Visible = false; var l = h.Add(new LineEdit { Text = g.Name, MaxLength = 10, CustomMinimumSize = new Vector2(130, 24) }); l.AddThemeFontSizeOverride("font_size", 13); l.SelectAll(); l.GrabFocus(); bool done = false; void End(bool ok) { if (done) return; done = true; if (ok) P.Groups.Name(g, l.Text); else P.Groups.Ver++; } l.TextSubmitted += _ => End(true); l.FocusExited += () => End(true); l.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { End(false); l.AcceptEvent(); } }; }

    // ---- 点和拖 ----
    void Down(int u, InputEventMouseButton b, Vector2 at) // at 是事件自己带的位置：轮询系统鼠标会晚一拍，注入的输入也对不上
    {
        if (b.ButtonIndex == MouseButton.Right && b.Pressed) { P.BreakClick(); P.Focus(u); return; } if (b.ButtonIndex != MouseButton.Left) return; if (b.Pressed) { _press = u; _dp = at; _drag = null; return; } if (_press < 0) return; Move_(at); _press = -1; // 卡顿时最后几下移动和松手挤在同一帧，以松手的位置为准
        if (_drag != null) { P.BreakClick(); P.Groups.Drop(_drag, _to.g, _to.at); _drag = null; foreach (var c in _c.Values) c.Modulate = Colors.White; QueueRedraw(); P.Hud.Dirty(); return; }
        P.UnitClick(u, true, b.ShiftPressed || b.CtrlPressed, b.AltPressed);
    }
    void Move_(Vector2 p) { if (_press < 0) return; _dm = p; if (_drag == null) { if (_dm.DistanceTo(_dp) < 9) return; _drag = P.Sel.Contains(_press) ? P.Groups.Order.Where(P.Sel.Contains).ToList() : [_press]; foreach (var i in _drag) if (_c.TryGetValue(i, out var c)) c.Modulate = new Color(1, 1, 1, .35f); } _to = (null, 0, _dm.X); foreach (var (g, r, _) in _g) if (_dm.X > r.Position.X - 5 && _dm.X < r.End.X + 5 && _dm.Y > -40) { int cols = _two && g.Ids.Count > 1 ? (g.Ids.Count + 1) / 2 : g.Ids.Count, col = Math.Clamp((int)MathF.Round((_dm.X - r.Position.X) / (_cw + 3)), 0, cols); int at = Math.Min(g.Ids.Count, _two && g.Ids.Count > 1 ? col * 2 : col); _to = (g, at, r.Position.X + col * (_cw + 3) - 2.5f); } QueueRedraw(); }
    public override void _Draw() { if (_drag == null) return; float H = CustomMinimumSize.Y; DrawRect(new Rect2(_to.x - 1, _to.g == null ? -10 : Head, 3, H - Head), new Color("f0d080")); string t = _to.g == null ? "松手：单独编成一队" : $"{_drag.Count} 支编入「{_to.g.Name}」"; float w = Look.Sans.GetStringSize(Lang.T(t), HorizontalAlignment.Left, -1, 13).X; var p = _dm + new Vector2(14, -26); DrawRect(new Rect2(p, new Vector2(w + 14, 22)), Look.Solid); DrawString(Look.Sans, p + new Vector2(7, 16), Lang.T(t), HorizontalAlignment.Left, -1, 13, Look.Ink); }

    sealed partial class Card : Control
    {
        readonly CardBar B; public readonly int U; public int Key = -1; Play P => B.P; string _st = ""; char _sk; public Card(CardBar b, int u) { B = b; U = u; MouseFilter = MouseFilterEnum.Stop; MouseEntered += () => B.Hov = u; MouseExited += () => { if (B.Hov == u) B.Hov = -1; }; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton b) { B.Down(U, b, Position + b.Position); if (b.ButtonIndex is MouseButton.Left or MouseButton.Right) AcceptEvent(); } else if (e is InputEventMouseMotion m) B.Move_(Position + m.Position); }
        public void Look_()
        {
            ref var q = ref P.S.B.U[U]; var o = P.OrderOf(U); (_st, _sk) = Txt.Stat(P.S, U, o);
            if (q.FpvMax > 0 && q.State == UState.Ok && q.RideIn < 0 && _sk == ' ' && Txt.FpvState(q, Size.X < 64) is { Length: > 0 } state)
                (_st, _sk) = (state, 'w');
            int k = q.N * 31 + (int)(Math.Clamp(q.Morale / 100, 0, 1.3f) * 40); k = k * 31 + _st.GetHashCode(); if (q.FpvMax > 0) k = k * 31 + q.FpvStock; k = k * 5 + (P.Sel.Contains(U) ? 1 : 0) + (B.Hov == U ? 2 : 0); if (q.Veh >= 0) k = k * 31 + (int)(P.S.B.Vehs[q.Veh].Hp * 50); k = k * 3 + (q.Charge || q.Danger ? 1 : 0) & 0x7fffffff; if (k == Key) return; Key = k; QueueRedraw(); }
        // 英文长，写不下就缩小、压扁；中文照旧
        void Say(string s, float x, float y, float w, int z, Color c) { if (Lang.On) Sea.SeaBox.Fit(this, Look.Sans, s, x, y, w, z, c, false, 9); else DrawString(Look.Sans, new Vector2(x, y), s, HorizontalAlignment.Left, w, z, c); }
        public override void _Draw()
        {
            var u = P.U[U]; ref var q = ref P.S.B.U[U]; bool on = P.Sel.Contains(U), live = P.Live(U); float w = Size.X, h = Size.Y; var bg = on ? Look.CardOn : B.Hov == U ? new Color("35322a") : Look.Pan with { A = .90f }; var ink = on ? Look.Dark : Look.Ink; var dim = on ? new Color("5a5547") : Look.Dim; if (!live) { ink.A = .4f; dim.A = .5f; bg.A *= .7f; } DrawRect(new Rect2(0, 0, w, h), bg); var col = P.Col(u.Fac); if (!live) col.A = .35f; string n = u.Cls is Cls.Veh ? "" : Txt.Count(P.S, U), name = Txt.Card(u); var t = Ico.Get(Ico.Of(u.K), B._two ? 16 : 22); var sc = _sk == 'x' ? on ? new Color("b3341f") : Look.StX : _sk == 'w' ? on ? new Color("94600b") : Look.StW : dim; bool warn = live && _sk is 'x' or 'w';
            // 窄卡写不下整行时，把倒计时放到架数的位置，避免最后几位秒数被截掉。
            bool small = B._two;
            bool split = q.RearmSec > 0 && Look.Sans.GetStringSize(Lang.T(_st), HorizontalAlignment.Left, -1, small ? 11 : 12).X > w - (small ? 6 : 9);
            string status = split ? "补弹中" : _st;
            if (split) n = Txt.Sec(q.RearmSec);
            if (small && q.State == UState.Wait && P.Tale != null) { split = true; n = _st[.._st.IndexOf(' ')]; } // 小卡片只写几点到
            if (live && q.FpvMax > 0)
            {
                // 双排最窄只有 40 像素，保留图标、剩余架数和秒数。
                n = small && w < 48 ? $"{q.FpvStock}" : $"{q.FpvStock}架";
                if (small && w < 55) name = "FPV";
            }
            float left = small ? 20 : 28, space = w - left - (small ? 5 : 7), yTop = small ? 16 : 21;
            int size = split ? small ? 11 : 12 : small ? 13 : 15;
            bool tight = small && n != "" && !split && Look.Bold.GetStringSize(Lang.T(n), HorizontalAlignment.Left, -1, size).X > space; // 最窄的卡片：图标和字号都缩一点，不能把 140 切成 14
            if (tight) { left = 16; space = w - left - 2; while (size > 9 && Look.Bold.GetStringSize(Lang.T(n), HorizontalAlignment.Left, -1, size).X > space) size--; }
            if (split && Look.Bold.GetStringSize(Lang.T(n), HorizontalAlignment.Left, -1, size).X > space)
                DrawString(Look.Bold, new Vector2(2, yTop), Lang.T(n), HorizontalAlignment.Center, w - 4, size, sc);
            else
            {
                DrawTextureRect(t, tight ? new Rect2(3, 5, 12, 12) : small ? new Rect2(4, 3, 16, 16) : new Rect2(6, 5, 22, 22), false, ink);
                if (n != "") DrawString(Look.Bold, new Vector2(left, yTop), Lang.T(n), HorizontalAlignment.Right, space, size, split ? sc : ink);
            }
            if (small) { if (warn) DrawRect(new Rect2(0, 0, 2, h), sc); Say(warn ? status : name, 4, 32, w - 6, 11, warn ? sc : ink); }
            else { Say(name, 6, 43, w - 9, 12, ink); Say(status, 6, 59, w - 9, 12, sc); }
            float b = B._two ? 3 : 4, y = h - b - (B._two ? 1 : 3), x0 = B._two ? 4 : 6, W = w - 2 * x0; DrawRect(new Rect2(x0, y, W, b), on ? new Color(0, 0, 0, .16f) : Look.Faint); float v = q.Veh >= 0 ? P.S.B.Vehs[q.Veh].Hp : u.Cls == Cls.Air ? live ? 1 : 0 : q.Morale / MathF.Max(1, q.MoraleMax); if (live && v > 0) DrawRect(new Rect2(x0, y, W * Math.Min(1, v), b), q.Veh >= 0 ? P.S.B.Vehs[q.Veh].Immobile || P.S.B.Vehs[q.Veh].Burning ? new Color("c98a4a") : new Color("8fb85c") : u.Cls == Cls.Air ? new Color("7fa7c9") : Look.Morale(q.Morale)); DrawRect(new Rect2(0, h - 1, w, 1), new Color(col, .9f));
        }
    }
}

// 小地图：俯视图打底；部队、镜头范围每秒重画十次。左键移镜头，右键下令
public partial class MiniMap : Control
{
    readonly Play P; readonly TextureRect _bg; double _t; bool _drag; readonly Vector2[] _cam = new Vector2[5]; bool _camOk; string _file; Vector2[] _pt = new Vector2[2400]; Color[] _pc = new Color[2400]; int[] _ix = new int[3600]; int _n;
    public MiniMap(Play p, float s) { P = p; CustomMinimumSize = Size = new Vector2(s, s); ClipContents = true; MouseFilter = MouseFilterEnum.Stop; _file = p.Q.O.Map.File; _bg = this.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps, Modulate = new Color(.86f, .84f, .80f) }).Full(); }
    float Span => Plans.Span(P.S.Setup.Wide);
    Vector2 Px(float x, float z) => new Vector2(x + Span / 2, z + Span / 2) * (Size.X / Span); void At(Vector2 m, out float x, out float z) { x = m.X / Size.X * Span - Span / 2; z = m.Y / Size.Y * Span - Span / 2; }
    public void Step(float dt) { if (_bg.Texture == null && !Plans.Failed(_file)) _bg.Texture = Plans.Big(_file, P.S.Setup.Wide); if (P.Now < _t) return; _t = P.Now + .1; Cam(); QueueRedraw(); }
    // 画面四角落在地上的位置
    void Cam() { var R = P.Rig; float y = R.H(R.X, R.Z); _camOk = true; for (int i = 0; i < 4; i++) { var d = R.Ray(new Vector2(i is 0 or 3 ? 0 : R.Size.X, i < 2 ? 0 : R.Size.Y)); float t = d.Y < -.02f ? (y - R.Pos.Y) / d.Y : 1e9f; float h = MathF.Sqrt(d.X * d.X + d.Z * d.Z), m = MathF.Min(t, (P.S.Land.Radius + 200) / MathF.Max(.05f, h)); _cam[i] = Px(R.Pos.X + d.X * m, R.Pos.Z + d.Z * m); } _cam[4] = _cam[0]; }
    void Quad(Vector2 c, float dir, float w, float d, Color col, Color edge) { for (int pass = 0; pass < 2; pass++) { if (_n * 4 + 4 > _pt.Length) return; float a = pass == 0 ? w + 1 : w, b = pass == 0 ? d + 1 : d; var (s, k) = MathF.SinCos(dir); var r = new Vector2(k, -s) * a; var f = new Vector2(s, k) * b; int o = _n * 4, i = _n * 6; _pt[o] = c - r - f; _pt[o + 1] = c + r - f; _pt[o + 2] = c + r + f; _pt[o + 3] = c - r + f; for (int j = 0; j < 4; j++) _pc[o + j] = pass == 0 ? edge : col; _ix[i] = o; _ix[i + 1] = o + 1; _ix[i + 2] = o + 2; _ix[i + 3] = o; _ix[i + 4] = o + 2; _ix[i + 5] = o + 3; _n++; } }
    public override void _Draw()
    {
        var S = P.S; float k = Size.X / Span; var dark = new Color(.05f, .05f, .04f, .85f); if (P.Deploy) for (int i = 0; i < P.Zones.Length; i++) { var z = P.Zones[i]; if (z == null) continue; var c = P.Col(i); var p = new Vector2[z.P.Length + 1]; for (int q = 0; q < z.P.Length; q++) p[q] = Px(z.P[q].X, z.P[q].Y); p[^1] = p[0]; DrawColoredPolygon(p[..^1], new Color(c, .26f)); DrawPolyline(p, new Color(c.Lerp(Colors.White, .4f), .9f), i == P.Me ? 2 : 1); }
        if (P.Main is { } pt) { var c = Px(pt.X, pt.Z); float r = MathF.Max(6, pt.R * k); DrawArc(c, r, 0, MathF.Tau, 28, dark, 4); DrawArc(c, r, 0, MathF.Tau, 28, pt.Owner >= 0 ? P.Col(pt.Owner).Lerp(Colors.White, .3f) : new Color("ffe9a8"), 2); if (pt.Taker >= 0) DrawArc(c, r + 3, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * pt.Cap, 28, P.Col(pt.Taker).Lerp(Colors.White, .3f), 3); } foreach (var f in S.Land.Forts) DrawRect(new Rect2(Px(f.X0, f.Z0), Px(f.X1, f.Z1) - Px(f.X0, f.Z0)), new Color("ffe9a8", .7f), false, 1);
        _n = 0; for (int pass = 0; pass < 2; pass++) for (int i = 0; i < P.U.Length; i++) { bool sel = P.Sel.Contains(i); if (sel != (pass == 1) || !P.Live(i) || !S.Shown(i)) continue; ref var q = ref S.B.U[i]; var col = P.Col(P.U[i].Fac).Lerp(Colors.White, .12f); if (q.State == UState.Rout) col.A = .5f; if (P.U[i].Cls == Cls.Air) { for (int j = q.AirO; j < q.AirO + q.AirN; j++) { var a = S.B.Planes[j]; if (!a.Gone && !a.Dead) { Quad(Px(a.X, a.Z), a.H, 1.6f, 5, col, sel ? Colors.White : dark); Quad(Px(a.X, a.Z), a.H, 5, 1.4f, col, sel ? Colors.White : dark); } } continue; } if (q.RideIn >= 0) continue; bool dot = P.U[i].K.Modern; Quad(Px(q.X, q.Z), q.Dir, dot ? 2.6f : MathF.Max(3, q.Hw * k), dot ? 2.6f : MathF.Max(2.2f, q.Hd * k), col, sel ? Colors.White : dark); }
        if (_n > 0) { Array.Clear(_ix, _n * 6, _ix.Length - _n * 6); RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _ix, _pt, _pc); } for (int i = 0; i < P.U.Length && !P.Obs; i++) { ref var l = ref P.LastOf(i); if (!l.On) continue; var c = Px(l.X, l.Z); DrawRect(new Rect2(c - new Vector2(3, 3), new Vector2(6, 6)), new Color(P.Col(P.U[i].Fac).Lerp(Colors.White, .2f), 1 - (S.T - l.T) / 60), false, 1.5f); }
        var m = P.Mark_; if (P.Now - m.t < 1.2) DrawArc(Px(m.x, m.z), 4 + (float)(P.Now - m.t) * 9, 0, MathF.Tau, 20, new Color(m.foe ? Look.StX : Colors.White, 1 - (float)(P.Now - m.t) / 1.2f), 1.5f); if (_camOk) { DrawPolyline(_cam, new Color(0, 0, 0, .45f), 3, true); DrawPolyline(_cam, new Color(1, 1, 1, .9f), 1.3f, true); } DrawStringOutline(Look.Bold, new Vector2(Size.X - 16, 14), Look.North, HorizontalAlignment.Left, -1, 11, 4, new Color(0, 0, 0, .7f)); DrawString(Look.Bold, new Vector2(Size.X - 16, 14), Look.North, HorizontalAlignment.Left, -1, 11, Look.Ink);
    }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton b) { if (b.ButtonIndex == MouseButton.Left) { _drag = b.Pressed; if (b.Pressed) Go(b.Position); AcceptEvent(); } else if (b.ButtonIndex == MouseButton.Right && b.Pressed) { At(b.Position, out float x, out float z); P.MapOrder(x, z); AcceptEvent(); } else if (b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && b.Pressed) { P.Rig.Wheel(b.ButtonIndex == MouseButton.WheelUp ? -100 : 100, P.Rig.Size / 2); AcceptEvent(); } } else if (e is InputEventMouseMotion m && _drag) Go(m.Position);
    }
    void Go(Vector2 m) { At(m, out float x, out float z); P.Rig.Unfollow(); P.Rig.Tx = x; P.Rig.Tz = z; P.Rig.Moved = true; _t = 0; }
}
