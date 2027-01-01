using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.Ui.Sea;

// 舰队卡：每条船一张，按分队摆。放得下就一排，放不下排两排、三排。点选、双击跟过去、拖着换队和换次序，规则同陆战的卡片
public sealed partial class SeaCards : Control
{
    readonly SeaPlay P; readonly Dictionary<int, Card> _c = []; readonly List<(SeaGroups.G g, Rect2 r, HBoxContainer h)> _g = []; int _ver = -1, _rows = 1, _tick, _press = -1, _lastU = -1; float _w = -1, _cw; ulong _whole; List<int> _drag; Vector2 _dm, _dp; (SeaGroups.G g, int at, float x) _to; double _lastT; const float Head = 25, Ch = 41;
    public SeaCards(SeaPlay p) { P = p; MouseFilter = MouseFilterEnum.Ignore; }
    public void Step(bool now) { if (_ver != P.Groups.Ver || MathF.Abs(_w - Size.X) > .5f) Layout(); int n = 0; ulong whole = 0; foreach (var (g, _, _) in _g) { if (P.Whole(g)) whole |= 1ul << n; n++; } if (whole != _whole) { _whole = whole; Heads(); } _tick++; foreach (var c in _c.Values) if (now || (c.U + _tick) % 8 == 0) c.Look_(); }
    static int Cols(int n, int rows) => (n + rows - 1) / rows;
    void Layout()
    {
        _ver = P.Groups.Ver; _w = Size.X; foreach (var (_, _, h) in _g) h.QueueFree(); _g.Clear(); var L = P.Groups.L; if (L.Sum(g => g.Ids.Count) == 0 || _w < 50) return; float gaps = MathF.Max(0, L.Count - 1) * 9; for (_rows = 1; ; _rows++) { _cw = (_w - gaps) / L.Sum(g => Cols(g.Ids.Count, _rows)) - 3; if (_cw >= 62 || _rows == 3) break; } _cw = Math.Clamp(MathF.Floor(_cw), 30, 88);
        float x = 0; var seen = new HashSet<int>(); foreach (var g in L) { int k = 0, cols = Cols(g.Ids.Count, _rows); foreach (int u in g.Ids) { if (!_c.TryGetValue(u, out var c)) { c = new Card(this, u); _c[u] = c; AddChild(c); } seen.Add(u); c.Position = new Vector2(x + k / _rows * (_cw + 3), Head + k % _rows * (Ch + 3)); c.Size = new Vector2(_cw, Ch); c.Key = -1; k++; } float gw = MathF.Max(1, cols) * (_cw + 3) - 3; var h = new HBoxContainer { Position = new Vector2(x, 0), Size = new Vector2(gw, 22), MouseFilter = MouseFilterEnum.Ignore }; h.AddThemeConstantOverride("separation", 2); AddChild(h); _g.Add((g, new Rect2(x, 0, gw, Head + _rows * (Ch + 3) - 3), h)); x += gw + 9; }
        foreach (var (u, c) in _c.ToArray()) if (!seen.Contains(u)) { c.QueueFree(); _c.Remove(u); } float H = Head + _rows * (Ch + 3) - 3; if (CustomMinimumSize.Y != H) CustomMinimumSize = new Vector2(0, H); _whole = ulong.MaxValue;
    }
    // 队名一排；整队选中时出现改名、解散。队名比卡片宽就截短，指着看全
    void Heads()
    {
        int i = 0; foreach (var (g, r, h) in _g)
        {
            foreach (var q in h.GetChildren()) q.QueueFree(); bool on = (_whole >> i & 1) != 0; int k = i + 1; i++; string t = (k <= 9 && r.Size.X > 56 ? $"{k} " : "") + Lang.T(g.Name); int live = g.Ids.Count(P.Mine); var b = Look.Push(t, () => P.PickG(g), "Pane", $"{g.Name}，{live}/{g.Ids.Count} 艘。点一下全选" + (k <= 9 ? $"（{k}），连点两下镜头过去" : "")); b.ToggleMode = true; b.SetPressedNoSignal(on); b.AddThemeFontSizeOverride("font_size", 12); b.ClipText = true; b.CustomMinimumSize = new Vector2(MathF.Min(r.Size.X, Look.Sans.GetStringSize(Lang.T(t), HorizontalAlignment.Left, -1, 12).X + 14), 22); SeaBox.Slim(b, 6, 1); h.AddChild(b);
            if (!on || r.Size.X < 130) continue; var e = Look.Push("改名", () => Rename(g, h), "Pane"); h.AddChild(Small(e)); if (g.Own) h.AddChild(Small(Look.Push("解散", () => { P.Groups.Break(g); P.Hud.Dirty(); }, "Pane", "各回原来的队")));
        }
        static Button Small(Button q) { q.AddThemeFontSizeOverride("font_size", 12); q.AddThemeColorOverride("font_color", Look.Note); return SeaBox.Slim(q, 6, 1); }
    }
    void Rename(SeaGroups.G g, HBoxContainer h) { foreach (var q in h.GetChildren()) ((Control)q).Visible = false; var l = h.Add(new LineEdit { Text = g.Name, MaxLength = 10, CustomMinimumSize = new Vector2(130, 24) }); l.AddThemeFontSizeOverride("font_size", 13); l.SelectAll(); l.GrabFocus(); bool done = false; void End(bool ok) { if (done) return; done = true; if (ok) P.Groups.Name(g, l.Text); else P.Groups.Ver++; } l.TextSubmitted += _ => End(true); l.FocusExited += () => End(true); l.GuiInput += e => { if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { End(false); l.AcceptEvent(); } }; }

    // ---- 点和拖 ----
    void Down(int u, InputEventMouseButton b, Vector2 at)
    {
        if (b.ButtonIndex == MouseButton.Right && b.Pressed) { P.Focus(u); return; } if (b.ButtonIndex != MouseButton.Left) return; if (b.Pressed) { _press = u; _dp = at; _drag = null; return; } if (_press < 0) return; Move_(at); _press = -1;
        if (_drag != null) { int n = _drag.Count; var g = P.Groups.Drop(_drag, _to.g, _to.at); if (_to.g == null) P.Msg(g != null ? $"{n} 艘单独编成「{g.Name}」" : $"最多编 {SeaC.Groups} 队", g != null ? 'g' : 'b'); _drag = null; foreach (var c in _c.Values) c.Modulate = Colors.White; QueueRedraw(); P.Hud.Dirty(); return; }
        if (!P.Mine(u)) { if (P.Afloat(u)) P.Focus(u); return; } if (P.Now - _lastT < .35 && _lastU == u) { _lastT = -9; P.Pick(u, false); P.Focus(u, true); return; } _lastU = u; _lastT = P.Now; P.Pick(u, b.ShiftPressed || b.CtrlPressed);
    }
    void Move_(Vector2 p) { if (_press < 0) return; _dm = p; if (_drag == null) { if (_dm.DistanceTo(_dp) < 9) return; _drag = P.Sel.Contains(_press) ? P.Groups.Sorted(P.Sel) : [_press]; foreach (int i in _drag) if (_c.TryGetValue(i, out var c)) c.Modulate = new Color(1, 1, 1, .35f); } _to = (null, 0, _dm.X); foreach (var (g, r, _) in _g) if (_dm.X > r.Position.X - 5 && _dm.X < r.End.X + 5 && _dm.Y > -30) { int cols = Cols(g.Ids.Count, _rows), col = Math.Clamp((int)MathF.Round((_dm.X - r.Position.X) / (_cw + 3)), 0, cols); _to = (g, Math.Min(g.Ids.Count, col * _rows), r.Position.X + col * (_cw + 3) - 2.5f); } QueueRedraw(); }
    public override void _Draw() { if (_drag == null) return; float H = CustomMinimumSize.Y; DrawRect(new Rect2(_to.x - 1, _to.g == null ? -10 : Head, 3, H - Head), new Color("f0d080")); string t = _to.g == null ? "松手：单独编成一队" : $"{_drag.Count} 艘编入「{_to.g.Name}」，排第一的领头"; float w = Look.Sans.GetStringSize(Lang.T(t), HorizontalAlignment.Left, -1, 13).X; var p = _dm + new Vector2(14, -26); p.X = MathF.Min(p.X, Size.X - w - 14); DrawRect(new Rect2(p, new Vector2(w + 14, 22)), Look.Solid); DrawString(Look.Sans, p + new Vector2(7, 16), Lang.T(t), HorizontalAlignment.Left, -1, 13, Look.Ink); }

    sealed partial class Card : Control
    {
        readonly SeaCards B; public readonly int U; public int Key = -1; readonly string _n; readonly bool _flag; SeaPlay P => B.P; string _st = ""; Tone _k; public Card(SeaCards b, int u) { B = b; U = u; _n = SeaTxt.Short(SeaTxt.Nm(b.P.S.Ships[u])); if (Look.Sans.GetStringSize(Lang.T(_n), HorizontalAlignment.Left, -1, 11).X > 82) _n = SeaTxt.Last(_n); _flag = b.P.S.Host.Battle.Fac[b.P.Me].Flag == u; MouseFilter = MouseFilterEnum.Stop; MouseEntered += () => { P.HovC = u; P.Hud.Dirty(); }; MouseExited += () => { if (P.HovC == u) { P.HovC = -1; P.Hud.Dirty(); } }; }
        public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton b) { B.Down(U, b, Position + b.Position); if (b.ButtonIndex is MouseButton.Left or MouseButton.Right) AcceptEvent(); } else if (e is InputEventMouseMotion m) B.Move_(Position + m.Position); }
        public void Look_() { ref var q = ref P.S.B.S[U]; (_st, _k) = SeaTxt.Status(P.S.Ships[U].T, q, (byte)P.Me, P.S.B.Tick); int k = _st.GetHashCode() * 31 + (int)(Math.Clamp(q.Heart, 0, 1) * 50); k = k * 5 + (P.Sel.Contains(U) ? 1 : 0) + (P.HovC == U ? 2 : 0); k = k * 101 + (int)(Math.Clamp(q.Str, 0, 1) * 100) & 0x7fffffff; if (k == Key) return; Key = k; QueueRedraw(); }
        public override void _Draw()
        {
            ref var q = ref P.S.B.S[U]; bool on = P.Sel.Contains(U), live = P.Mine(U); float w = Size.X, h = Size.Y; var bg = on ? Look.CardOn : P.HovC == U ? new Color("35322a") : Look.Pan with { A = .90f }; var ink = on ? Look.Dark : Look.Ink; var dim = on ? new Color("5a5547") : Look.Dim; if (!live) { ink.A = .45f; dim.A = .6f; bg.A *= .7f; } DrawRect(new Rect2(0, 0, w, h), bg); if (_flag) DrawColoredPolygon([new Vector2(w - 9, 0), new Vector2(w, 0), new Vector2(w, 9)], new Color("f0c95a")); var sc = _k switch { Tone.Bad => on ? new Color("b3341f") : Look.StX, Tone.Warn => on ? new Color("94600b") : Look.StW, _ => dim };
            Fit(_n, 4, 15, w - 6, 12, ink); if (!live) DrawLine(new Vector2(4, 11), new Vector2(MathF.Min(w - 4, 4 + Look.Sans.GetStringSize(Lang.T(_n), HorizontalAlignment.Left, -1, 12).X), 11), ink, 1); Fit(_st, 4, 30, w - 6, 11, sc); DrawRect(new Rect2(4, h - 6, w - 8, 3), on ? new Color(0, 0, 0, .16f) : Look.Faint); float v = Math.Clamp(q.Heart, 0, 1); if (live && v > 0) DrawRect(new Rect2(4, h - 6, (w - 8) * v, 3), v > .55f ? Look.Ok : v > .2f ? Look.Warn : Look.Hot); DrawRect(new Rect2(0, h - 1, w, 1), new Color(P.Col(P.Me), live ? .9f : .35f));
        }
        void Fit(string s, float x, float y, float w, int z, Color c) => SeaBox.Fit(this, Look.Sans, s, x, y, w, z, c);
    }
}

// 机群卡：虚线框是机库里备着的，实的是已经放出去的一队。一条控件自己画、自己认点在哪张上
public sealed partial class SeaWingBar : Control
{
    struct It { public bool Deck; public byte Role; public bool Heli; public int Wing, K, N, Rest; public string Name, St, Job; public float Bar; public Color C; public bool On; public Rect2 R; public (int ship, byte role)[] Src; }
    readonly SeaPlay P; readonly List<It> _l = []; readonly List<It> _was = []; double _t; int _hov = -1, _key; double _lt; int _lk = -1; const float Ch = 41; public bool Any => Visible && _l.Count > 0; readonly List<It> _base = [];
    public SeaWingBar(SeaPlay p)
    {
        P = p; MouseFilter = MouseFilterEnum.Ignore; CustomMinimumSize = new Vector2(0, Ch); MouseExited += () => { _hov = -1; QueueRedraw(); }; var L = new List<(int s, byte r, string plane)>(); foreach (int i in p.Decks) foreach (var a in p.S.Ships[i].T.Air) L.Add((i, a.Role, a.Plane)); bool merge = L.Count > 6;
        foreach (var g in merge ? L.GroupBy(q => (0, q.r)) : L.GroupBy(q => (q.s + 1, q.r))) { var f = g.First(); var names = g.Select(q => p.S.Db.Plane[q.plane]).Distinct().ToArray(); int ships = g.Select(q => q.s).Distinct().Count(); _base.Add(new It { Deck = true, Role = g.Key.r, Heli = names[0].Heli, Wing = -1, Job = SeaTxt.Job(g.Key.r, names[0].Name), Name = names.Length == 1 ? SeaTxt.Craft(names[0].Name) : SeaTxt.Job(g.Key.r, names[0].Name), Src = [.. g.Select(q => (q.s, q.r)).Distinct()], St = merge && ships > 1 ? $"{ships} 艘上" : SeaTxt.Nm(p.S.Ships[f.s]) }); }
        // 同一种飞机挂不同的东西，名字后面写明是哪一样
        var all = _base.ToArray(); for (int i = 0; i < all.Length; i++) { var q = all[i]; if (all.Count(x => x.Name == q.Name && x.St == q.St) > 1) { q.Name += " " + q.Job; _base[i] = q; } }
    }
    public Rect2 Used() { var r = GetGlobalRect(); float x = 0; foreach (var i in _l) x = MathF.Max(x, i.R.End.X); r.Size = new Vector2(x, r.Size.Y); return r; }
    public void Step(bool now)
    {
        if (!now && P.Now < _t) return; _t = P.Now + .2; _l.Clear(); foreach (var b in _base) { var i = b; int g = 0; bool alive = false; foreach (var (s, r) in b.Src) { if (!P.Mine(s)) continue; alive = true; if (P.Hangar.TryGetValue((s, r), out var h)) { i.N += h.ready; g += h.hangar; } } if (!alive) continue; i.Rest = g; i.On = b.Src.All(P.SelH.Contains); i.C = Look.Dim; _l.Add(i); } _l.Sort((a, b) => a.Role.CompareTo(b.Role));
        int nd = _l.Count; for (int k = 0; k < P.WingN; k++) { ref var w = ref P.Wings[k]; if (w.Fac != P.Me) continue; bool dry = w.Load <= 0 && w.Ammo <= 0; _l.Add(new It { Role = w.Role, Heli = w.Heli, Wing = w.Id, K = k, N = w.N, Name = SeaTxt.Craft(P.PlaneName(w.Def)), Job = P.Job(w.Role, w.Def), St = P.WingDoing(w), Bar = Full(w), On = P.SelW.Contains(w.Id), C = w.Fuel < 600 || dry ? Look.StW : w.S == PlaneS.Attack ? Look.StX : Look.Dim }); } if (_l.Count > nd + 1) _l.Sort(nd, _l.Count - nd, ByW);
        Visible = _l.Count > 0; MouseFilter = MouseFilterEnum.Ignore; if (_l.Count > 0) MouseFilter = MouseFilterEnum.Pass; float W = Size.X; int n = _l.Count, rows = 1; float cw = 0; if (n > 0) { for (; ; rows++) { cw = (W - (nd > 0 && n > nd ? 10 : 0)) / MathF.Ceiling(n / (float)rows) - 3; if (cw >= 78 || rows == 2) break; } cw = Math.Clamp(MathF.Floor(cw), 34, 118); } float H = rows * (Ch + 3) - 3; if (n > 0 && CustomMinimumSize.Y != H) CustomMinimumSize = new Vector2(0, H); int per = Math.Max(1, (n + rows - 1) / rows), key = n; for (int i = 0; i < n; i++) { var q = _l[i]; q.R = new Rect2(i / rows * (cw + 3) + (i >= nd && nd > 0 && rows == 1 ? 10 : 0), i % rows * (Ch + 3), cw, Ch); _l[i] = q; key = key * 31 + q.N * 7 + q.Rest * 3 + q.St.GetHashCode() + (q.On ? 5 : 0) + (int)(q.Bar * 40); key = key * 17 + (int)q.R.Size.X; } if (key != _key) { _key = key; QueueRedraw(); }
    }
    static readonly Comparer<It> ByW = Comparer<It>.Create((a, b) => a.Role != b.Role ? a.Role.CompareTo(b.Role) : a.Wing.CompareTo(b.Wing));
    float Full(in SeaPlay.WingI w) { var d = P.S.Db.Planes[w.Def]; if (w.Role == 0) return w.Ammo > 0 ? 1 : 0; return Math.Clamp(w.Load / (float)Math.Max(1, w.N * Math.Max(1, w.Role == 1 ? d.Bombs : 1)), 0, 1); }
    int At(Vector2 p) { for (int i = 0; i < _l.Count; i++) if (_l[i].R.HasPoint(p)) return i; return -1; } public override bool _HasPoint(Vector2 p) => At(p) >= 0;
    public override string _GetTooltip(Vector2 p) { int i = At(p); if (i < 0) return ""; var q = _l[i]; return q.Deck ? $"{q.Job}：备好了 {q.N} 架，在整备 {q.Rest} 架\n选中以后右键点目标就起飞；{(q.Role == 0 ? "点飞机去拦，点自己的船去护航" : "点敌舰去打")}" : $"{q.Job} {q.N} 架，{q.St}\n双击镜头跟过去"; }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m) { int h = At(m.Position); if (h != _hov) { _hov = h; QueueRedraw(); } return; } if (e is not InputEventMouseButton { Pressed: true } b) return; int i = At(b.Position); if (i < 0) return; var q = _l[i]; AcceptEvent(); bool add = b.ShiftPressed || b.CtrlPressed; if (b.ButtonIndex == MouseButton.Right) { if (q.Deck) P.Focus(q.Src[0].ship); else P.Rig.FollowPlane(P.Wings[Math.Min(q.K, P.WingN - 1)].Lead); return; } if (b.ButtonIndex != MouseButton.Left) return;
        int id = q.Deck ? -1 - i : q.Wing; if (P.Now - _lt < .35 && _lk == id && !add) { if (!q.Deck) { int k = P.FindWing(P.Me, q.Wing); if (k >= 0) P.Rig.FollowPlane(P.Wings[k].Lead); } else P.Focus(q.Src[0].ship); _lt = -9; return; } _lt = P.Now; _lk = id;
        if (!q.Deck) { P.PickW(q.Wing, add); return; } bool on = q.On; if (!add) { P.SelH.Clear(); P.Clear(); } foreach (var s in q.Src) { if (add && on) P.SelH.Remove(s); else if (!P.SelH.Contains(s)) P.PickH(s.ship, s.role, true); } P.Hud.Dirty();
    }
    public override void _Draw()
    {
        for (int i = 0; i < _l.Count; i++)
        {
            var q = _l[i]; var r = q.R; float x = r.Position.X, y = r.Position.Y, w = r.Size.X; var bg = q.On ? Look.CardOn : _hov == i ? new Color("35322a") : Look.Pan with { A = q.Deck ? .62f : .90f }; var ink = q.On ? Look.Dark : Look.Ink; var dim = q.On ? new Color("5a5547") : q.C; DrawRect(r, bg); if (q.Deck) { var c = q.On ? Look.Dark : new Color(Look.Ink, .45f); DrawDashedLine(r.Position, new Vector2(r.End.X, y), c, 1, 4); DrawDashedLine(new Vector2(x, r.End.Y), r.End, c, 1, 4); DrawDashedLine(r.Position, new Vector2(x, r.End.Y), c, 1, 4); DrawDashedLine(new Vector2(r.End.X, y), r.End, c, 1, 4); }
            DrawTextureRect(Ico.Get(SeaPlay.RoleIcon(q.Role, q.Heli), 16), new Rect2(x + 4, y + 3, 16, 16), false, ink); string n = $"{q.N}"; float nw = Look.Bold.GetStringSize(Lang.T(n), HorizontalAlignment.Left, -1, 13).X; DrawString(Look.Bold, new Vector2(r.End.X - nw - 5, y + 16), Lang.T(n), HorizontalAlignment.Left, -1, 13, ink); if (w > 64) Fit(q.Name, x + 23, y + 15, w - 30 - nw, 11, ink); Fit(q.Deck ? q.N > 0 ? w > 90 ? $"待命　{q.St}" : "待命" : q.Rest > 0 ? "装弹" : "空了" : q.St, x + 4, y + 31, w - 7, 11, dim); if (!q.Deck) { DrawRect(new Rect2(x + 4, r.End.Y - 5, w - 8, 3), Look.Faint); DrawRect(new Rect2(x + 4, r.End.Y - 5, (w - 8) * q.Bar, 3), new Color("7fa7c9")); }
        }
    }
    void Fit(string s, float x, float y, float w, int z, Color c) => SeaBox.Fit(this, Look.Sans, s, x, y, w, z, c);
}
