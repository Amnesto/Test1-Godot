using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 海战里的界面：时刻和风、各方还剩多少、快慢、消息、船况、命令、机群、舰队卡、小地图。摆法照陆战的 Hud
public sealed partial class SeaHud : Control
{
    Button _smD, _smF; readonly SeaPlay P; public readonly SeaTags Tags; SeaCards _cards; SeaWingBar _wings; SeaMiniMap _map; SeaBars _bars; Label _clock, _left, _wind, _slowL, _busy, _fol, _name, _sub; WindDial _dial; RichTextLabel _num, _why; SeaTop _top; Control _full, _busyBox, _tools, _tp, _rt; PanelContainer _info, _ban; VBoxContainer _banV, _log; HFlowContainer _ord; Button _pause, _back; readonly List<(Button b, float v)> _sp = []; readonly List<OrdBtn> _btn = []; readonly List<OrdBtn> _wb = []; Tip_ _tip; SeaCoach _coach; Box_ _box; bool _dirty = true; double _slowT, _mid; string _numS = "", _whyS = ""; int _peek = -1; double _peekT; SeaInfo _peekI; bool _peekW;
    public void Dirty() => _dirty = true; public bool Narrow => P.Rig.Size.X < 1400; public void Peek(int u) { if (_peek != u) _peekI = null; _peek = u; _peekT = P.Now + 6; _dirty = true; }

    public SeaHud(SeaPlay p) { P = p; MouseFilter = MouseFilterEnum.Ignore; Theme = Look.Theme; Tags = new SeaTags(p, this); TreeExiting += Tags.Free; Build(); }
    void Build()
    {
        float W = P.Rig.Size.X, H = P.Rig.Size.Y; if (W < 10) (W, H) = (1600, 900); bool narrow = W < 1400, low = H < 800; var mz = low || W < 1300 ? new Vector2(158, 200) : W > 2000 ? new Vector2(238, 300) : new Vector2(190, 240); _full = this.Add(new Control { MouseFilter = MouseFilterEnum.Ignore }).Full(); _box = _full.Add(new Box_ { P = P }).Full();
        // 左上：时刻、风，下面是消息
        var tl = _full.Add(Look.Col(6)); tl.Position = new Vector2(12, Prefs.Fps ? 30 : 12); var tp = tl.Add(Look.Panel(Look.Pan, 12, 3, 14, 5)); tp.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; tp.MouseFilter = MouseFilterEnum.Stop; _tp = tp; var tr = tp.Add(Look.Row(10)); _clock = tr.Add(Look.Text("", 22, null, Look.Bold)); _left = tr.Add(Look.Text("", 12, Look.Dim)); _left.SizeFlagsVertical = SizeFlags.ShrinkCenter; _dial = tr.Add(new WindDial { P = P }); _dial.SizeFlagsVertical = SizeFlags.ShrinkCenter; _wind = tr.Add(Look.Text("", 12, Look.Body)); _wind.SizeFlagsVertical = SizeFlags.ShrinkCenter; _log = tl.Add(Look.Col(4)); _log.CustomMinimumSize = new Vector2(narrow ? 270 : 340, 0);
        // 正上：各方还剩多少
        int nf = P.S.Setup.Fleets.Count; float side = MathF.Max(8 * (narrow ? 36 : 42) + 39, 340) + 24, sw = P.Teams == 2 && nf <= 4 ? MathF.Min(nf == 2 ? 580 : 700, W - 2 * side) : MathF.Min(W - 2 * side, nf * 158); // 居中，两头给时刻和快慢让地方
        sw = MathF.Max(sw, 320); var tc = _full.Add(Look.Col(5)); tc.SetAnchorsPreset(LayoutPreset.CenterTop, true); tc.GrowHorizontal = GrowDirection.Both; tc.OffsetTop = 10; _bars = tc.Add(new SeaBars(P, sw)); _bars.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _fol = tc.Add(Look.Text("", 13, Look.Note)); _fol.AddThemeStyleboxOverride("normal", Look.Box(Look.Pan, 10, 3, 10, 4)); _fol.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _fol.Visible = false; _ban = tc.Add(Look.Panel(Look.Pan, 20, 10, 20, 12)); _ban.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _banV = _ban.Add(Look.Col(7)); _banV.Alignment = BoxContainer.AlignmentMode.Center;
        // 右上：快慢、帮助、设置
        var rv = _full.Add(Look.Col(4)); rv.SetAnchorsPreset(LayoutPreset.TopRight, true); rv.GrowHorizontal = GrowDirection.Begin; rv.OffsetTop = 12; rv.OffsetRight = -12; rv.OffsetLeft = -12; var rt = rv.Add(Look.Row(3)); rt.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; _rt = rt; float bw = narrow ? 36 : 42; Button T(string s, Action a, string tip, string ic = null) { var b = rt.Add(Look.Push(s, a, "Pane", tip, ic, 18)); b.CustomMinimumSize = new Vector2(bw, 38); if (narrow) SeaBox.Slim(b, 5, 6); return b; }
        _pause = T("", P.Space, "暂停、继续（空格）", "pause"); _pause.ToggleMode = true; foreach (float v in SeaC.Speeds) { var b = T($"{v:0}×", () => P.SetSpeed(v), v == 1 ? "和真实一样快（－ 慢一档，＋ 快一档）" : $"{v:0} 倍快"); b.ToggleMode = true; _sp.Add((b, v)); } rt.AddChild(Look.Gap(6, 0)); T("？", () => P.Sh.SeaHelp(null), "怎么操作（F1）"); T("", P.Sh.Settings, "设置（Esc）", "gear"); _slowL = rv.Add(Look.Text("", 12, Look.Warn)); _slowL.AddThemeStyleboxOverride("normal", Look.Box(Look.Pan, 8, 2, 8, 3)); _slowL.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; _slowL.Visible = false;
        // 下边
        var bt = _full.Add(Look.Row(12)); bt.SetAnchorsPreset(LayoutPreset.BottomWide, true); bt.GrowVertical = GrowDirection.Begin; bt.OffsetLeft = 12; bt.OffsetRight = -12; bt.OffsetBottom = -10; bt.OffsetTop = -10; var left = bt.Add(Look.Col(8).Fill()); left.Alignment = BoxContainer.AlignmentMode.End; _map = bt.Add(new SeaMiniMap(P, mz)); _map.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var r1 = left.Add(Look.Row(8)); r1.SizeFlagsVertical = SizeFlags.ShrinkEnd; float iw = narrow ? 372 : 484; _info = r1.Add(Look.Panel(Look.Pan, 12, 7, 12, 8)); _info.CustomMinimumSize = new Vector2(iw, 0); _info.SizeFlagsVertical = SizeFlags.ShrinkEnd; _info.MouseFilter = MouseFilterEnum.Stop; var iv = _info.Add(Look.Col(2)); var ih = iv.Add(Look.Row(4)); _name = ih.Add(Look.Text("", 17, null, Look.Serif)); _name.ClipText = true; _name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; _name.Fill();
        Button Sm(string s, Action a, string tip) { var b = ih.Add(Look.Push(s, a, "Bare", tip)); b.AddThemeFontSizeOverride("font_size", 12); b.AddThemeColorOverride("font_color", Look.Note); return b; } _smD = Sm("资料", Data, "这种船的介绍、火炮和装甲的真实数据"); _smF = Sm("跟随", () => { int u = One(); if (u < 0) { foreach (int w in P.SelW) { int k = P.FindWing(P.Me, w); if (k >= 0) { P.Rig.FollowPlane(P.Wings[k].Lead); return; } } return; } if (P.Rig.Follow == u) P.Rig.Unfollow(); else P.Focus(u, true); }, "镜头跟着它走（双击船也行）");
        _sub = iv.Add(Look.Text("", 13, Look.Dim)); _sub.ClipText = true; _sub.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; _num = iv.Add(Look.Rich(0, 13)); _why = iv.Add(Look.Rich(0, 13)); _num.CustomMinimumSize = _why.CustomMinimumSize = new Vector2(100, 19); _top = iv.Add(new SeaTop(P)); _top.CustomMinimumSize = new Vector2(iw - 24, low ? 112 : narrow ? 138 : 172);
        _ord = r1.Add(Look.Flow(3, 3)); _ord.Fill(); _ord.SizeFlagsVertical = SizeFlags.ShrinkEnd; if (!P.Obs) { foreach (var d in SeaBtns.All) { var b = new OrdBtn("n_c_" + d.Key, d.Name, d.Hot, d.Tip, () => P.Do(d.B)) { B = d.B }; _ord.AddChild(b); _btn.Add(b); } foreach (var d in SeaBtns.Wing) { var b = new OrdBtn(d.Key switch { "stop" => "n_c_circle", "sail" => "n_c_guard", var k => "n_c_" + k }, d.Name, d.Hot, d.Tip, () => P.Do(d.B)); _ord.AddChild(b); _wb.Add(b); } }
        if (!P.Obs) { if (P.Decks.Count > 0) { _wings = left.Add(new SeaWingBar(P)); _wings.Fill(); _wings.SizeFlagsVertical = SizeFlags.ShrinkEnd; } var r2 = left.Add(Look.Row(8)); r2.SizeFlagsVertical = SizeFlags.ShrinkEnd; _tools = r2.Add(Look.Col(3)); _tools.SizeFlagsVertical = SizeFlags.ShrinkEnd; _cards = r2.Add(new SeaCards(P)); _cards.Fill(); _cards.SizeFlagsVertical = SizeFlags.ShrinkEnd; }
        _busyBox = this.Add(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }).Full(); _busy = _busyBox.Add(Look.Text("", 18, null, Look.Serif)); _busy.AddThemeStyleboxOverride("normal", Look.Box(Look.Deep, 26, 14, 26, 15)); _busyBox.Visible = false; _back = this.Add(Look.Push("回到战报", () => { P.Gaze(false); P.Sh.BackToReport(); }, "Go")); _back.SetAnchorsPreset(LayoutPreset.CenterTop, true); _back.GrowHorizontal = GrowDirection.Both; _back.OffsetTop = 24; _back.Visible = false; _coach = _full.Add(new SeaCoach(P)); _tip = this.Add(new Tip_()); foreach (var m in P.Said) Row(m);
    }
    public void Teach(int at) => _coach.Begin(at); int One() { if (_peek >= 0) return _peek; int n = 0, u = -1; foreach (int i in P.Sel) { u = i; n++; } return n == 1 ? u : -1; }
    void Data() { int u = One(); ShipType T = u >= 0 ? P.S.Ships[u].T : P.SelL.Count > 0 ? P.S.Ships[P.SelL[0]].T : null; if (T == null) return; if (u >= 0 && P.Enemy(u) && P.Know(u).Known < 2 && !P.S.SeeAll) { P.Msg("还没认出它是哪一型", ' '); return; } string era = u >= 0 ? P.S.Ships[u].K.Era : P.S.Ships[P.SelL[0]].K.Era; var sc = Look.Scroll(); sc.CustomMinimumSize = new Vector2(0, MathF.Min(560, P.Rig.Size.Y - 200)); sc.Add(SeaPane.Detail(T, era).Fill()); P.Sh.Pop(T.Name, sc, 560); }

    // ---- 换阶段 ----
    public void Rebuild()
    {
        bool rep = P.Sh.State == Shell.St.Result; _full.Visible = !rep && !P.Look_; Tags.Visible(!rep && !P.Look_); _back.Visible = P.Look_; if (_tools != null) { foreach (var c in _tools.GetChildren()) c.QueueFree(); void B(string t, Action a, string tip) { var b = _tools.Add(Look.Push(t, a, "Pane", tip)); b.AddThemeFontSizeOverride("font_size", 12); b.CustomMinimumSize = new Vector2(74, 22); SeaBox.Slim(b, 10, 1); } B("全舰队", P.All, "选中全部还能打的船（Ctrl+A）"); B("编成一队", P.Create, "把选中的船编成一队，第一张卡领头（Ctrl+数字）"); B("恢复编队", () => { P.Groups.Reset(); _dirty = true; }, "回到开场时的分队"); _auto0 = P.Auto; B(P.Auto ? "收回指挥" : "副官代管", () => P.SetAuto(!P.Auto), "整支舰队交给电脑指挥，随时能收回来"); }
        Banner(); _dirty = true;
    }
    bool _auto0;
    public void Banner()
    {
        foreach (var c in _banV.GetChildren()) c.QueueFree(); bool pau = P.Paused, first = !P.Started; _ban.Visible = pau && !P.Look_; float w = MathF.Min(520, P.Rig.Size.X - 660); if (_ban.Visible) { Label L(string s, int z, Color c, Font f = null, bool wrap = false) { var l = Look.Text(s, z, c, f, wrap); l.HorizontalAlignment = HorizontalAlignment.Center; if (wrap) l.CustomMinimumSize = new Vector2(w, 0); return l; } Button Go(string s, int z) { var b = Look.Push(s, P.Space, "Go"); b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; b.SizeFlagsVertical = SizeFlags.ShrinkCenter; b.AddThemeFontSizeOverride("font_size", z); return b; }
            if (first) { _banV.AddChild(L(P.M.Title, 22, Look.Ink, Look.Black)); if (P.M.When != "") _banV.AddChild(L(P.M.When, 13, Look.Dim)); if (!P.Obs) _banV.AddChild(L(P.M.Goal, 14, Look.Body, null, true)); _banV.AddChild(L(P.Obs ? "你在看两边的副官打。各方的船都能点开看" : "先选船下令，命令会等开战才走", 13, Look.Note)); _banV.AddChild(Go("开战（空格）", 17)); }
            else { var r = _banV.Add(Look.Row(14)); r.AddChild(L("战斗暂停", 18, Look.Ink, Look.Black)); if (!P.Obs) { var h = L("停着照样能下命令", 13, Look.Dim); h.SizeFlagsVertical = SizeFlags.ShrinkCenter; r.AddChild(h); } var b = Go("继续（空格）", 15); r.AddChild(b); foreach (var k in new[] { "normal", "hover", "pressed" }) { var x = (StyleBoxFlat)b.GetThemeStylebox(k, "Go").Duplicate(); x.ContentMarginLeft = x.ContentMarginRight = 16; x.ContentMarginTop = x.ContentMarginBottom = 4; b.AddThemeStyleboxOverride(k, x); } } }
        _pause.Icon = Ico.Get(pau ? "play" : "pause", 18); _pause.SetPressedNoSignal(pau); foreach (var (b, v) in _sp) b.SetPressedNoSignal(!pau && P.Speed == v); _ban.ResetSize();
    }
    public void Busy(string t) { _busyBox.Visible = t != null; if (t != null && _busy.Text != t) _busy.Text = t; }

    // ---- 消息 ---- 新的在上，最多七条；大事留得久些
    readonly List<(Button b, double t, double life)> _rows = []; const int Lines = 7; public void Log(string t, char k, int u, bool big) { var m = new SeaPlay.Said_ { T = t, K = k, U = u, Big = big, At = P.Now }; P.Said.Insert(0, m); if (P.Said.Count > Lines) P.Said.RemoveRange(Lines, P.Said.Count - Lines); Row(m, true); }
    void Row(SeaPlay.Said_ m, bool top = false)
    {
        var b = new Button { ThemeTypeVariation = "Pane", FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = m.T, SizeFlagsHorizontal = SizeFlags.Fill }; if (m.Big) { b.AddThemeFontSizeOverride("font_size", 15); b.AddThemeFontOverride("font", Look.Bold); } foreach (var s in new[] { "normal", "hover", "pressed" }) { var x = Look.Box(s == "normal" ? Look.Pan : Look.Btn, 10, 4, 10, 5); if (m.K != ' ') { x.BorderWidthLeft = 4; x.BorderColor = m.K == 'b' ? Look.Bad : Look.Ok; } b.AddThemeStyleboxOverride(s, x); } if (m.U >= 0) { int u = m.U; b.TooltipText = "点一下镜头过去"; b.Pressed += () => P.Focus(u); } else b.MouseFilter = MouseFilterEnum.Ignore;
        _log.AddChild(b); if (top) _log.MoveChild(b, 0); _rows.Insert(top ? 0 : _rows.Count, (b, m.At, m.Big ? 10 : 7)); while (_rows.Count > Lines) { _rows[^1].b.QueueFree(); _rows.RemoveAt(_rows.Count - 1); }
    }

    // ---- 每帧 ----
    public void Step(float dt)
    {
        for (int i = _rows.Count - 1; i >= 0; i--) { double left = _rows[i].life - (P.Now - _rows[i].t); if (left <= 0) { _rows[i].b.QueueFree(); _rows.RemoveAt(i); } else if (left < 1) _rows[i].b.Modulate = new Color(1, 1, 1, (float)left); } if (!_full.Visible) { _tip.Set(null, default, default); return; }
        if (_peek >= 0 && (P.Now > _peekT || P.Sel.Count > 0 && P.Sel.Contains(_peek))) { _peek = -1; _peekI = null; _dirty = true; } if (_warm < 6) { _warm++; Blocks(); } Tags.Step(dt); _map.Step(); _box.Step(); _dial.Step(); bool now = _dirty; _dirty = false; _cards?.Step(now); _wings?.Step(now);
        if (now || P.Now > _mid) { _mid = P.Now + .2; if (P.Auto != _auto0 && _tools != null) Rebuild(); Orders(); Info(); Blocks(); int f = P.Rig.Follow, g = P.Rig.Plane; string ft = f >= 0 ? $"镜头跟着 {P.ShipName(f)}{(P.Rig.Under ? "，在水下" : "")}　移动镜头就松开" : g >= 0 ? "镜头跟着飞机　移动镜头就松开" : null; if (P.Mode is { } md) ft = md switch { SeaBtn.Board => "点一条敌舰去夺", SeaBtn.Ram => "点一条敌舰去撞", _ => "点一条敌舰放鱼雷" } + "　右键或 Esc 算了"; _fol.Visible = ft != null; if (ft != null && _fol.Text != ft) _fol.Text = ft; } if (P.Now > _slowT) { _slowT = P.Now + .3; Slow(); }
        _tip.Tick(P); _coach.Step();
    }
    // 名牌不画在面板底下
    int _warm; readonly List<Rect2> _blk = []; void Blocks() { _blk.Clear(); void A(Control c) { if (c is { Visible: true }) _blk.Add(c.GetGlobalRect()); } A(_tp); A(_rt); A(_slowL); A(_fol); A(_tools); foreach (var (b, _, _) in _rows) A(b); if (Prefs.Fps) _blk.Add(new Rect2(0, 0, 86, 30)); A(_bars); A(_ban); A(_info); A(_map); A(_cards); if (_wings is { Any: true }) _blk.Add(_wings.Used()); A(_coach); if (_ord.Visible) { var r = new Rect2(); foreach (var b in _btn.Concat(_wb)) if (b.Visible) r = r.Size.X == 0 ? b.GetGlobalRect() : r.Merge(b.GetGlobalRect()); if (r.Size.X > 0) _blk.Add(r); } }
    public bool Under(Rect2 q) { foreach (var b in _blk) if (b.Intersects(q)) return true; return false; }
    // 自检用：看得见的几块面板各占哪里
    public IEnumerable<(string n, Rect2 r)> Panels() { foreach (var (n, c) in new (string, Control)[] { ("时刻", _tp), ("快慢", _rt), ("实际倍数", _slowL), ("各方", _bars), ("跟随", _fol), ("暂停牌", _ban), ("船况", _info), ("工具", _tools), ("舰队卡", _cards), ("小地图", _map), ("引导", _coach) }) if (c is { Visible: true } && c.IsVisibleInTree()) yield return (n, c.GetGlobalRect()); if (_wings is { Any: true }) yield return ("机群卡", _wings.Used()); if (_ord.IsVisibleInTree()) foreach (var b in _btn.Concat(_wb)) if (b.Visible) yield return ("命令 " + b.Word, b.GetGlobalRect()); foreach (var (b, _, _) in _rows) yield return ("消息 " + b.Text, b.GetGlobalRect()); }
    void Slow()
    {
        var S = P.S; var su = S.Setup; Set(_clock, SeaTxt.Clock(su.Hour, S.B.T)); float lim = su.Limit - S.B.T; Set(_left, su.Limit > 0 ? P.S.B.Over ? "打完了" : "还剩 " + SeaTxt.Mins(lim) : "不限时"); _tp.TooltipText = (su.Limit > 0 ? $"限时 {SeaTxt.Mins(su.Limit)}，到点比谁剩得多\n" : "") + $"开打 {Txt.Sec(S.B.T)}　{SeaTxt.SeaSkyName(su.Sky)}　{SeaOpt.HourName(su.Hour)}\n风从{SeaTxt.Rose16(SeaTxt.From(S.B.Wind))}吹来，每小时 {SeaTxt.Kt(S.B.Wind) * 1.852f:0} 公里"; Set(_wind, SeaTxt.Wind(S.B.Wind)); _bars.Step(); bool slow = !P.Paused && S.Host.Slow && S.Host.Actual < P.Speed * .93f; _slowL.Visible = slow; if (slow) Set(_slowL, $"电脑算不过来，实际 {S.Host.Actual:0.#} 倍");
    }
    void Orders()
    {
        if (P.Obs) return; bool wing = P.SelW.Count + P.SelH.Count > 0; var L = P.SelShips(); _ord.Visible = wing || L.Count > 0; for (int i = 0; i < _wb.Count; i++) { bool v = wing && (P.SelW.Count > 0 || i <= 1); if (_wb[i].Visible != v) _wb[i].Visible = v; if (v) _wb[i].Set(false, "", P.SelW.Count > 0 ? SeaBtns.Wing[i].Name : i == 0 ? "自主出击" : "听令出击"); }
        foreach (var b in _btn) { bool v = !wing && L.Count > 0 && SeaBtns.Shown(b.B, L, P.Rig.Under); if (b.Visible != v) b.Visible = v; if (v) b.Set(b.B == SeaBtn.Under ? P.Rig.Under : P.Mode == b.B || SeaBtns.Pressed(b.B, L, P.S.B), SeaBtns.Now(b.B, L, P.S.B) ?? "", SeaBtns.Name(b.B, L, P.S.B)); }
    }

    // ---- 左下的船况 ----
    void Info()
    {
        if (_peek >= 0) { Peeked(); return; } if (P.SelW.Count > 0) { WingInfo(); return; } if (P.SelH.Count > 0) { DeckInfo(); return; } int n = 0, one = -1; foreach (int i in P.SelL) if (P.Afloat(i)) { n++; one = i; } if (n == 0) foreach (int i in P.Sel) if (P.Afloat(i)) { n++; one = i; } _info.Visible = n > 0; if (n == 0) return; if (n > 1) { Many(n); return; } _smD.Visible = _smF.Visible = true; Ship(one);
    }
    void Ship(int i)
    {
        var S = P.S; var s = S.Ships[i]; var T = s.T; ref var q = ref S.B.S[i]; bool old = SeaShop.Old(T); var F = S.Setup.Fleets[P.Own0[i]]; bool flag = S.Host.Battle.Fac[P.Own0[i]].Flag == i; Set(_name, SeaTxt.Nm(s)); Set(_sub, SeaTxt.List([SeaShop.Name(T) == SeaTxt.Nm(s) ? "" : SeaShop.Name(T), flag ? "旗舰" : "", P.Obs || S.Setup.Fleets.Count > 2 ? F.Name : "", q.Own != P.Own0[i] ? "被" + P.FacName(q.Own) + "夺下" : ""], "　"));
        string t = N(old ? "人" : "船员", $"{q.Men}/{P.Men0[i]}", q.Men < P.Men0[i] * .5f ? Look.BadT : null) + (q.Dead + q.Sea > 0 ? N("死亡失踪", $"{q.Dead + q.Sea}") : "") + (q.Hurt > 0 ? N("伤", $"{q.Hurt}") : "") + N("航速", SeaTxt.Kn(q.V) + (P.Way0.ship == i && P.Way0.max > .3f ? $" / {SeaTxt.Kn(MathF.Max(P.Way0.max, q.V))}" : "") + " 节"); var (hw, ht) = SeaTxt.Heart(q.Heart); t += N("斗志", hw, Col(ht)); if (SeaShop.Oars(T)) { if (P.Way0.ship == i) { float l = P.Way0.oarL, r = P.Way0.oarR; t += N("桨", l > .995f && r > .995f ? "完好" : $"左剩 {l * 100:0}% 右剩 {r * 100:0}%", MathF.Min(l, r) < .5f ? Look.BadT : MathF.Min(l, r) < .8f ? Look.Warn : null); } t += N("桨手力气", SeaTxt.Pct(q.Puff), q.Puff < .25f ? Look.Warn : null); }
        int gn = 0, ok = 0, an = 0, ak = 0; for (int j = 0; j < s.MN; j++) { ref readonly var m = ref s.H.Mounts[j]; int gk = SeaShop.GunOf(m); if (gk == 0) continue; bool live = S.B.M[s.MO + j].S is MState.Ok or MState.Jam; if (gk == 1) { gn += m.Barrels; if (live) ok += m.Barrels; } else { an += m.Barrels; if (live) ak += m.Barrels; } } if (gn > 0) t += N(old ? "弩炮" : "火炮", (ok == gn ? $"{gn}" : $"{ok}/{gn}") + (old ? " 座" : " 门"), ok < gn * .6f ? Look.Warn : null); if (an > 0) t += N("高射炮", ak == an ? $"{an} 门" : $"{ak}/{an} 门", ak < an * .6f ? Look.Warn : null); if (T.Torp != null && T.Torps > 0) t += N("鱼雷", $"{q.Torps}", q.Torps == 0 ? Look.BadT : null); if (T.Charges > 0) t += N("深弹", $"{q.Charges}"); if (T.Mines > 0 && i < S.B.Unders.Length) t += N("水雷", $"{S.B.Unders[i].Mines}"); if (T.Ssm.Length > 0) t += N("反舰导弹", $"{q.Ssm}", q.Ssm == 0 ? Look.BadT : null); if (T.Sam.Length > 0) t += N("防空导弹", $"{q.Sam}", q.Sam == 0 ? Look.BadT : null); if (T.Sub) t += N("深度", q.Depth < 2 ? "浮在水面" : $"{q.Depth:0} 米") + (T.Nuke ? "" : N("电池", SeaTxt.Pct(q.Battery), q.Battery < .25f ? Look.Warn : null));
        if (T.Air.Length > 0) { int up = 0; for (int k = 0; k < S.B.Planes.N; k++) { ref var c = ref S.B.Planes[k]; if (c.Home == i && !c.Dead && c.S is not (PlaneS.Deck or PlaneS.Taxi)) up++; } string a = ""; foreach (var g in T.Air) { P.Hangar.TryGetValue((i, g.Role), out var h); a += N(S.Db.Plane[g.Plane].Name, $"{h.ready + h.hangar}/{g.N}"); } t += a + (up > 0 ? N("在天上", $"{up}") : ""); } if (P.One is { } k1 && P.SelL.Count > 0 && P.SelL[0] == i && !P.Obs) { if (k1.Shots > 0) t += N("命中", $"{SeaTxt.Num(k1.Hits)}/{SeaTxt.Num(k1.Shots)} 发"); if (k1.Sunk + k1.Took > 0) t += N("战果", SeaTxt.List([k1.Sunk > 0 ? $"击沉 {k1.Sunk}" : "", k1.Took > 0 ? $"夺下 {k1.Took}" : ""], " "), Look.Good); } Rich(_num, ref _numS, t);
        bool hook = false; for (int k = 0; k < S.B.LinkN; k++) { ref var l = ref S.B.Links[k]; if (!l.Dead && l.Corvus && (l.A == i || l.B == i)) hook = true; } string w = Look.C(Look.Esc(SeaTxt.Doing(T, q, q.Plan.Act == Act.Follow ? q.Plan.Mate >= 0 ? P.ShipName(q.Plan.Mate) : "" : q.Plan.Tgt >= 0 ? P.ShipName(q.Plan.Tgt) : "")), Look.Body); foreach (var (x, tn) in SeaTxt.Warn(s, q, S.B.Masts.AsSpan(S.B.MastAt[i], s.H.Masts.Length), hook)) w += "　" + Look.C(Look.Esc(x), Col(tn)); if (i < S.B.Unders.Length) foreach (var (x, tn) in SeaTxt.Below(s, q, S.B.Unders[i])) w += "　" + Look.C(Look.Esc(x), Col(tn)); Rich(_why, ref _whyS, w); _top.Visible = true; _top.Show_(i);
    }
    void Many(int n)
    {
        var S = P.S; int men = 0, men0 = 0, g = 0, g0 = 0, tor = 0, msl = 0; bool old = true; var names = new List<string>(); float slow = 1e9f; foreach (int i in P.SelL) { if (!P.Afloat(i)) continue; var s = S.Ships[i]; ref var q = ref S.B.S[i]; if (names.Count < 9) names.Add(SeaTxt.Short(SeaTxt.Nm(s))); men += q.Men; men0 += P.Men0[i]; old &= SeaShop.Old(s.T); tor += q.Torps; msl += q.Ssm; slow = MathF.Min(slow, s.T.Kt > 0 ? s.T.Kt : s.T.KtOar); for (int j = 0; j < s.MN; j++) { ref readonly var m = ref s.H.Mounts[j]; if (SeaShop.GunOf(m) != 1) continue; g0 += m.Barrels; if (S.B.M[s.MO + j].S is MState.Ok or MState.Jam) g += m.Barrels; } }
        Set(_name, $"选中 {n} 艘"); Set(_sub, "编在一起走时，最慢的一条最快 " + slow.ToString("0.#") + " 节"); Rich(_num, ref _numS, N(old ? "人" : "船员", $"{SeaTxt.Num(men)}/{SeaTxt.Num(men0)}") + (g0 > 0 ? N(old ? "弩炮" : "火炮", $"{g}/{g0} {(old ? "座" : "门")}") : "") + (tor > 0 ? N("鱼雷", tor.ToString()) : "") + (msl > 0 ? N("反舰导弹", msl.ToString()) : "")); Rich(_why, ref _whyS, $"[color={Look.Hex(Look.Body)}]{Look.Esc(string.Join("、", names))}{(n > names.Count ? $" 等 {n} 艘" : "")}[/color]"); _top.Visible = _smD.Visible = _smF.Visible = false;
    }
    void WingInfo()
    {
        int n = 0, k0 = -1, planes = 0, load = 0, ammo = 0, hurt = 0; float fuel = 1e9f; foreach (int w in P.SelW) { int k = P.FindWing(P.Me, w); if (k < 0) continue; k0 = k; n++; ref var q = ref P.Wings[k]; planes += q.N; load += q.Load; ammo += q.Ammo; hurt += q.Hurt; fuel = MathF.Min(fuel, q.Fuel); } _info.Visible = n > 0; if (n == 0) return; ref var a = ref P.Wings[k0]; Set(_name, n > 1 ? $"选中 {n} 队，{planes} 架" : $"{P.Job(a.Role, a.Def)} {planes} 架"); Set(_sub, n > 1 ? "右键点敌舰去打，点海面去巡逻" : $"{P.PlaneName(a.Def)}　{(a.Home >= 0 ? "从" + SeaTxt.Nm(P.S.Ships[a.Home]) + "起飞" : "")}"); Rich(_num, ref _numS, N("还能飞", SeaTxt.Mins(fuel), fuel < 900 ? Look.BadT : null) + (load > 0 ? N("挂弹", load.ToString()) : "") + (ammo > 0 ? N("机枪弹", ammo.ToString()) : load == 0 ? N("弹药", "打光了", Look.BadT) : "") + (hurt > 0 ? N("带伤", $"{hurt} 架", Look.Warn) : "") + (n == 1 ? N("高度", SeaTxt.Far(a.Alt)) + N("时速", $"{a.V * 3.6f:0} 公里\u200b") : "")); Rich(_why, ref _whyS, n == 1 ? Look.C(Look.Esc(P.WingDoing(a)), Look.Body) : ""); _top.Visible = _smD.Visible = false; _smF.Visible = true;
    }
    void DeckInfo() { int r = 0, g = 0; var types = new List<string>(); foreach (var (s, role) in P.SelH) { if (P.Hangar.TryGetValue((s, role), out var h)) { r += h.ready; g += h.hangar; } string t = P.Job(s, role); if (!types.Contains(t)) types.Add(t); } _info.Visible = true; Set(_name, "机库里的" + string.Join("、", types)); Set(_sub, "右键点敌舰、点飞机或点海面，备好的就起飞"); Rich(_num, ref _numS, N("备好了", $"{r} 架", r == 0 ? Look.BadT : null) + N("在整备", $"{g} 架")); Rich(_why, ref _whyS, Look.C("起飞前要顶风，母舰会自己转过去。一架一架放，备好的多就多等一会儿", Look.Body)); _top.Visible = _smD.Visible = _smF.Visible = false; }
    // 点了敌舰或友舰：只写我方知道的
    void Peeked()
    {
        int u = _peek; if (!_peekW && (_peekI == null || P.Now > _peekN)) { _peekW = true; _peekN = P.Now + .5; int me = P.Me; var sel = P.SelL.Where(P.Mine).ToArray(); bool all = P.S.SeeAll; P.S.Host.Ask(b => SeaTip.Of(b, me, u, sel, all), r => { _peekW = false; if (_peek == r.Ship) { _peekI = r; _dirty = true; } }); } _info.Visible = _peekI != null; _smD.Visible = _smF.Visible = true; if (_peekI is not { } I) return; Set(_name, I.Name); Set(_sub, I.Sub); Rich(_num, ref _numS, ""); Rich(_why, ref _whyS, string.Join("\n", I.L.Select(l => Look.C(Look.Esc(l.s), Col(l.t))))); bool full = P.S.SeeAll || P.Friend(u) || P.Know(u).Known >= 2 && P.S.Seen[u]; _top.Visible = full && P.Afloat(u); if (_top.Visible) _top.Show_(u);
    }
    double _peekN; public static Color Col(Tone t) => t switch { Tone.Good => Look.Good, Tone.Warn => Look.Warn, Tone.Bad => Look.BadT, Tone.Out => Look.Dim, _ => Look.Body };
    // 一项不许拆成两行
    static string N(string k, string v, Color? c = null) { v = Lang.T(v).Replace(' ', '\u00a0'); return $"[color={Look.Hex(Look.Dim)}]{Tongue.Stick(k)}[/color]\u00a0[b]{(c is { } q ? Look.C(v, q) : v)}[/b]　"; } static void Set(Label l, string s) { if (l.Text != s) l.Text = s; } static void Rich(RichTextLabel l, ref string was, string s) { l.Visible = s != ""; if (was == s) return; was = s; l.Text = s; }

    // 命令按钮：上图标、中名字、下面现在是哪一档，左上快捷键
    public sealed partial class OrdBtn : Button
    {
        public SeaBtn B; readonly string _k; string _ic; string _t, _s = ""; public string Word => _t; public OrdBtn(string ic, string t, string hot, string tip, Action a) { _k = hot.Replace("Shift+", "⇧"); _t = t; _ic = ic; TooltipText = $"{t}（{hot}）\n{tip}"; ThemeTypeVariation = "Pane"; ToggleMode = true; FocusMode = FocusModeEnum.None; CustomMinimumSize = new Vector2(70, 64); Pressed += () => { SetPressedNoSignal(!ButtonPressed); a(); }; Visible = false; }
        public void Set(bool on, string s, string t) { if (ButtonPressed != on) SetPressedNoSignal(on); if (_t != t || _s != s) { _t = t; _s = s; if (B == SeaBtn.Sail) _ic = t == "帆" ? "n_c_sail" : "n_c_speed"; QueueRedraw(); } }
        public override void _Draw() { var c = ButtonPressed ? Look.Dark : Look.Ink; float w = Size.X; DrawTextureRect(Ico.Get(_ic, 24), new Rect2(w / 2 - 12, 6, 24, 24), false, c); void M(string s, float y, int z, Color k) { s = Lang.T(s); while (z > 9 && Look.Sans.GetStringSize(s, HorizontalAlignment.Left, -1, z).X > w - 4) z--; DrawString(Look.Sans, new Vector2(MathF.Max(2, (w - Look.Sans.GetStringSize(s, HorizontalAlignment.Left, -1, z).X) / 2), y), s, HorizontalAlignment.Left, w - 2, z, k); } M(_t, _s == "" ? 50 : 45, 12, c); if (_s != "") M(_s, 59, 11, ButtonPressed ? new Color("6d5a22") : Look.Note); var kc = new Color(c, c.A * .62f); float kx = 5; if (_k.StartsWith('⇧')) { DrawPolyline([new(8, 13), new(8, 10), new(5.5f, 10), new(9.5f, 5.5f), new(13.5f, 10), new(11, 10), new(11, 13), new(8, 13)], kc, 1.1f, true); kx = 16; } DrawString(Look.Bold, new Vector2(kx, 14), Lang.T(_k.TrimStart('⇧')), HorizontalAlignment.Left, -1, 11, kc); }
    }
    // 风：箭头随镜头转，屏幕上方就是镜头朝着的那边
    sealed partial class WindDial : Control { public SeaPlay P; float _a = 99; public WindDial() { CustomMinimumSize = new Vector2(24, 24); MouseFilter = MouseFilterEnum.Ignore; } public void Step() { var w = P.S.B.Wind; float a = MathF.Atan2(w.X, w.Z) - P.Rig.Yaw; if (MathF.Abs(a - _a) > .01f) { _a = a; QueueRedraw(); } } public override void _Draw() { var c = new Vector2(12, 12); DrawArc(c, 11, 0, MathF.Tau, 24, Look.Line, 1, true); var w = P.S.B.Wind; if (w.X * w.X + w.Z * w.Z < .3f) return; var d = new Vector2(-MathF.Sin(_a), -MathF.Cos(_a)); var n = new Vector2(-d.Y, d.X); DrawLine(c - d * 8, c + d * 3, Look.Ink, 2, true); DrawColoredPolygon([c + d * 10, c + d * 2 + n * 4.5f, c + d * 2 - n * 4.5f], Look.Ink); } }
    sealed partial class Box_ : Control { public SeaPlay P; bool _was; public Box_() { MouseFilter = MouseFilterEnum.Ignore; } public void Step() { if (P.Boxing || _was) { _was = P.Boxing; QueueRedraw(); } } public override void _Draw() { if (!P.Boxing) return; var r = P.BoxRect; DrawRect(r, new Color(.94f, .92f, .82f, .10f)); DrawRect(r, new Color(.94f, .92f, .82f, .9f), false, 1.5f); } }
    // 跟着鼠标的提示
    sealed partial class Tip_ : PanelContainer
    {
        readonly RichTextLabel _r; string _s; double _t; Vector2 _lm; public Tip_() { MouseFilter = MouseFilterEnum.Ignore; ZIndex = 50; AddThemeStyleboxOverride("panel", Look.Box(new Color(.094f, .090f, .075f, .95f), 11, 7, 11, 8)); _r = this.Add(Look.Rich(0, 13)); Visible = false; }
        public void Set(string s, Vector2 m, Vector2 z) { if (s == null) { if (Visible) Visible = false; _s = null; return; } if (s != _s) { _s = s; float w = 0; foreach (var l in s.Split('\n')) w = MathF.Max(w, Look.Bold.GetStringSize(Lang.T(System.Text.RegularExpressions.Regex.Replace(l, @"\[[^\]]*\]", "")), HorizontalAlignment.Left, -1, 13).X * 1.03f + 4); w = MathF.Min(330, MathF.Ceiling(w)); _r.CustomMinimumSize = new Vector2(w, 0); _r.Size = new Vector2(w, 10); _r.Text = s; Visible = true; ResetSize(); } Vector2 q = Size, p = m + new Vector2(18, 18); if (p.X + q.X > z.X - 8) p.X = MathF.Max(8, m.X - q.X - 14); if (p.Y + q.Y > z.Y - 8) p.Y = MathF.Max(8, m.Y - q.Y - 14); p = p.Round(); if (p != Position) Position = p; }
        public void Tick(SeaPlay P) { var m = P.Mp; if (P.Now > _t) { _t = P.Now + .1; Set(P.Sh.HasPop || P.Boxing ? null : Say(P), m, P.Rig.Size); if (Visible) ResetSize(); } else if (m != _lm && Visible) Set(_s, m, P.Rig.Size); _lm = m; }
        static string Say(SeaPlay P)
        {
            if (P.Info is { } I && I.Ship == P.Hov && P.Hov >= 0) { string s = $"[b]{Look.Esc(I.Name)}[/b]" + (I.Sub != "" ? "\n" + Look.C(Look.Esc(I.Sub), Look.Dim) : ""); foreach (var (t, k) in I.L) s += "\n" + Look.C(Look.Esc(t), Col(k)); return s; }
            if (P.HovW >= 0 && P.HovW < P.WingN) { ref var w = ref P.Wings[P.HovW]; string s = $"[b]{P.Job(w.Role, w.Def)} {w.N} 架[/b]\n" + Look.C(P.PlaneName(w.Def) + (P.S.Setup.Fleets.Count > 2 || P.Obs || w.Fac != P.Me ? "　" + P.FacName(w.Fac) : ""), Look.Dim); if (P.Friend0(w.Fac)) s += "\n" + Look.C(Look.Esc(P.WingDoing(w)), Look.Body) + $"\n{Look.C($"还能飞 {SeaTxt.Mins(w.Fuel)}", w.Fuel < 900 ? Look.BadT : Look.Body)}"; else if (P.SelW.Count > 0) s += "\n" + Look.C("右键：派选中的战斗机去拦", Look.Body); return s; } return null;
        }
    }
}

// 正上方：各方还能打几艘、折了几成、走脱几艘。两队左右对着排，三队以上一家一格
public sealed partial class SeaBars : Control
{
    struct Cnt { public int All, Fit, Fled; public float Loss, Str; } readonly SeaPlay P; readonly int _n; readonly Cnt[] _c; readonly float[] _cost; readonly List<(int t, List<int> f)> _t = []; readonly bool _two, _many; readonly int _cols; int _key;
    public SeaBars(SeaPlay p, float w)
    {
        P = p; _n = p.S.Setup.Fleets.Count; _c = new Cnt[_n]; _cost = new float[_n]; foreach (var s in p.S.Ships) _cost[p.Own0[s.Id]] += s.Cost; for (int i = 0; i < _n; i++) { int t = p.S.TeamOf(i), k = _t.FindIndex(q => q.t == t); if (k < 0) { k = _t.Count; _t.Add((t, [])); } _t[k].f.Add(i); } _many = _n > 2; _two = _t.Count == 2 && _n <= 4; if (_two && !p.Obs && _t[1].f.Contains(p.Me)) _t.Reverse(); foreach (var (_, f) in _t) if (f.Contains(p.Me)) f.Sort((a, b) => (b == p.Me).CompareTo(a == p.Me));
        _cols = w / _n < 98 ? (_n + 1) / 2 : _n; CustomMinimumSize = new Vector2(w, _two ? _many ? 66 : 46 : _cols < _n ? 98 : 52); MouseFilter = MouseFilterEnum.Pass; TooltipText = "条子是还能打的船占开场几成。折损按船的造价算：沉的、降的、被夺的。走脱的不算沉，但也算折了一部分";
    }
    public void Step()
    {
        Array.Clear(_c); foreach (var s in P.S.Ships) { int f = P.Own0[s.Id]; ref var c = ref _c[f]; ref var q = ref P.S.B.S[s.Id]; c.All++; if (q.S == SState.Ok && q.Own == f) c.Fit++; else if (q.S == SState.Fled) c.Fled++; else c.Loss += s.Cost; } int k = 0; for (int i = 0; i < _n; i++) { _c[i].Loss /= MathF.Max(1, _cost[i]); _c[i].Str = i < P.S.B.Str.Length ? P.S.B.Str[i] : 1; k = k * 31 + _c[i].Fit; k = k * 31 + _c[i].Fled; k = k * 101 + (int)(_c[i].Loss * 100); k = k * 101 + (int)(_c[i].Str * 100); k = k * 3 + (P.S.B.Out[i] ? 1 : 0); } if (k == _key) return; _key = k; QueueRedraw();
    }
    void T(Font f, float x, float y, string s, float w, int z, Color c, bool r = false) => SeaBox.Fit(this, f, s, x, y, w, z, c, r);
    static string Say(in Cnt c) => $"还能打 {c.Fit}　折损 {SeaTxt.Pct(c.Loss)}" + (c.Fled > 0 ? $"　走脱 {c.Fled}" : "");
    string[] _sn; string Sn(int f) { _sn ??= P.M.Meet != null || P.M.Scene ? [.. P.S.Setup.Fleets.Select(q => q.Name)] : SeaShop.Names([.. P.S.Setup.Fleets.Select(q => (q.Nation, q.Era))]); return _sn[f]; }
    public override void _Draw()
    {
        float w = Size.X, h = Size.Y; DrawRect(new Rect2(0, 0, w, h), Look.Pan); if (_two)
        {
            float c = w / 2, bw = c - 14; for (int k = 0; k < 2; k++)
            {
                var F = _t[k].f; bool r = k == 1; var sum = new Cnt(); float cost = 0; foreach (int i in F) { sum.All += _c[i].All; sum.Fit += _c[i].Fit; sum.Fled += _c[i].Fled; sum.Loss += _c[i].Loss * _cost[i]; cost += _cost[i]; } sum.Loss /= MathF.Max(1, cost); var C = P.Col(F[0]).Lerp(Colors.White, .18f); string say = Say(sum); float sw = MathF.Min(bw - 90, Look.Sans.GetStringSize(Lang.T(say), HorizontalAlignment.Left, -1, 12).X + 2); T(Look.Bold, r ? c + 8 + sw : 12, 20, F.Count > 1 ? string.Join("、", F.Select(Sn)) : P.FacName(F[0]), bw - sw - 12, 15, C.Lerp(Colors.White, .45f), r); T(Look.Sans, r ? c + 6 : c - 8 - sw, 20, say, sw, 12, Look.Body, !r);
                float q = (float)sum.Fit / Math.Max(1, sum.All); DrawRect(new Rect2(r ? c + 2 : 12, 30, bw, 8), Look.Faint); DrawRect(new Rect2(r ? c + 2 : c - 2 - bw * q, 30, bw * q, 8), C); if (!_many) continue; float cw = bw / F.Count, x = r ? c + 2 : 12; foreach (int i in F) { bool o = P.S.B.Out[i]; float a = o ? .45f : 1; if (i == P.Me) DrawRect(new Rect2(x, 43, cw - 3, 19), new Color(1, 1, 1, .10f)); DrawRect(new Rect2(x + 4, 48, 8, 8), new Color(P.Col(i), a)); T(Look.Sans, x + 16, 57, Sn(i) + (o ? " 出局" : $" {_c[i].Fit}/{_c[i].All}"), cw - 21, 12, new Color(P.Col(i).Lerp(Colors.White, .55f), a)); x += cw; }
            }
            return;
        }
        // 一排放不下就两排；同队的挨着，队和队之间空一条
        bool flow = _cols < _n; float gap = _t.Count < _n && !flow ? 8 : 0, cw2 = (w - 8 - gap * (_t.Count - 1)) / _cols, X = 4, Y = 0; int at = 0, tk = 0; if (flow) h = 52; foreach (var (_, F) in _t)
        {
            if (F.Count > 1 && !flow) DrawRect(new Rect2(X, 3, cw2 * F.Count, h - 6), new Color(1, 1, 1, .06f)); tk++; foreach (int i in F) { if (flow && at == _cols) { X = 4; Y = 46; } at++; if (flow && F.Count > 1 && tk % 2 == 1) DrawRect(new Rect2(X, Y + 3, cw2, h - 6), new Color(1, 1, 1, .06f)); bool o = P.S.B.Out[i]; var c = P.Col(i); float a = o ? .45f : 1; if (i == P.Me) DrawRect(new Rect2(X, Y + 3, cw2, h - 6), new Color(1, 1, 1, .09f)); DrawRect(new Rect2(X + 6, Y + 10, 9, 9), new Color(c, a)); T(Look.Bold, X + 19, Y + 19, Sn(i) + (i == P.Me ? "（你）" : ""), cw2 - 23, 13, new Color(c.Lerp(Colors.White, .55f), a)); T(Look.Sans, X + 6, Y + 35, o ? "出局" : cw2 > 118 ? $"还能打 {_c[i].Fit}　折 {SeaTxt.Pct(_c[i].Loss)}" : $"{_c[i].Fit}/{_c[i].All} 折 {SeaTxt.Pct(_c[i].Loss)}", cw2 - 9, 12, new Color(Look.Body, a)); float q = o ? 0 : (float)_c[i].Fit / Math.Max(1, _c[i].All); DrawRect(new Rect2(X + 6, Y + 41, cw2 - 12, 4), Look.Faint); DrawRect(new Rect2(X + 6, Y + 41, (cw2 - 12) * q, 4), c.Lerp(Colors.White, .15f)); X += cw2; } X += gap;
        }
    }
}

// 新手引导：做到了就翻下一条，过一阵子自己也会翻
public sealed partial class SeaCoach : PanelContainer
{
    readonly SeaPlay P; List<(string s, SeaHow.Until u, float t)> L; int _i; double _t, _at; float _sim; Label _n, _s; public SeaCoach(SeaPlay p) { P = p; Visible = false; SetAnchorsPreset(LayoutPreset.TopRight, true); GrowHorizontal = GrowDirection.Begin; OffsetRight = -12; OffsetLeft = -12; OffsetTop = 82; CustomMinimumSize = new Vector2(320, 0); AddThemeStyleboxOverride("panel", Look.Box(Look.Deep, 14, 9, 14, 11)); }
    public void Begin(int at) { L ??= SeaHow.Coach([.. P.S.Ships.Where(s => s.Fac == P.Me)], [.. P.S.Ships.Where(s => !P.S.Mate(s.Fac))], P.M.Scene); if (at >= L.Count) return; _i = at; foreach (var c in GetChildren()) c.QueueFree(); var v = this.Add(Look.Col(5)); var h = v.Add(Look.Row(6)); _n = h.Add(Look.Text("", 12, Look.Note)); h.AddChild(Look.Push()); foreach (var (s, a) in new (string, Action)[] { ("知道了", Next), ("跳过引导", End) }) { var b = h.Add(Look.Push(s, a, "Bare")); b.AddThemeFontSizeOverride("font_size", 12); b.AddThemeColorOverride("font_color", Look.Dim); } _s = v.Add(Look.Text("", 14, Look.Ink, null, true)); _s.CustomMinimumSize = new Vector2(292, 0); Visible = true; Show_(); }
    void Show_() { _n.Text = $"{_i + 1} / {L.Count}"; _s.Text = L[_i].s; _at = P.Now; _sim = P.S.B.T; P.CoachAt = _i; ResetSize(); } void End() { Visible = false; P.CoachAt = -1; Prefs.CoachS = false; Prefs.Save(); } void Next() { if (++_i >= L.Count) End(); else Show_(); }
    public void Step() { if (!Visible || P.Now < _t) return; _t = P.Now + .3; if (P.Now - _at < 1.2) return; var (_, u, t) = L[_i]; bool ok = u switch { SeaHow.Until.Pick => P.Has("sel"), SeaHow.Until.Order => P.Has("order") || P.S.B.T - _sim > t, SeaHow.Until.Start => P.Started, _ => P.S.B.T - _sim > t && P.Now - _at > 9 }; if (ok) Next(); }
}
