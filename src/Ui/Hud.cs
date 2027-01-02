using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 战斗里的界面：时间、战斗力条、快慢、消息、命令条、信息、卡片、小地图、旗标、提示、引导
public partial class Hud : Control
{
    readonly Play P; public readonly Flags Flags; CardBar _cards; MiniMap _map; StrBar _str; Label _clock, _limit, _point, _name, _sub, _busy, _fol; RichTextLabel _num, _why; Control _info, _cmd, _bottom, _busyBox, _full, _data, _tools; HFlowContainer _ord; PanelContainer _ban; VBoxContainer _banV, _log; readonly List<(OrdBtn b, Btn d)> _btn = []; Button _pause, _auto, _back; readonly List<(Button b, float v)> _sp = []; Tips_ _tip; Coach _coach; BoxDraw _box; bool _dirty = true; double _slow, _mid; string _numS = "", _whyS = ""; int _peek = -1; double _peekT; Kind _dk; bool _dataOn;
    public int HovBanner => _cards?.Hov ?? -1; public List<int> Order() => P.Obs ? Enumerable.Range(0, P.U.Length).Where(P.Live).ToList() : P.Groups.Order.ToList(); public void Dirty() => _dirty = true; public void Peek(int u) { _peek = u; _peekT = P.Now + 3.2; _dirty = true; }

    public Hud(Play p) { P = p; MouseFilter = MouseFilterEnum.Ignore; Flags = new Flags(p, this); TreeExiting += Flags.Free; Build(); }
    void Build()
    {
        float W = P.Rig.Size.X, H = P.Rig.Size.Y; bool narrow = W < 1250; float ms = H < 700 || W < 1100 ? 150 : W > 2000 ? 236 : 204; _full = this.Add(new Control { MouseFilter = MouseFilterEnum.Ignore }).Full(); _box = _full.Add(new BoxDraw { P = P }).Full();
        // 左上：时间
        var tl = _full.Add(Look.Col(6)); tl.Position = new Vector2(12, Prefs.Fps ? 30 : 12); var tp = tl.Add(Look.Panel(Look.Pan, 12, 3, 14, 5)); tp.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; _tp = tp; var tr = tp.Add(Look.Row(10)); _clock = tr.Add(Look.Text("", 22, null, Look.Bold)); _limit = tr.Add(Look.Text("", 12, Look.Dim)); _limit.SizeFlagsVertical = SizeFlags.ShrinkCenter; _log = tl.Add(Look.Col(4)); _log.CustomMinimumSize = new Vector2(narrow ? 280 : 340, 0);
        // 正上：战斗力、要点
        int nf = P.S.Setup.Factions.Count; float sw = P.Teams == 2 ? MathF.Min(nf == 2 ? 520 : 680, W - 600) : MathF.Min(W - 620, nf * 150); sw = MathF.Max(sw, 300); var tc = _full.Add(Look.Col(5)); tc.SetAnchorsPreset(LayoutPreset.CenterTop, true); tc.GrowHorizontal = GrowDirection.Both; tc.OffsetTop = 10; _str = tc.Add(new StrBar(P, sw)); _str.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _point = tc.Add(Look.Text("", 13, Look.Ink)); _point.AddThemeStyleboxOverride("normal", Look.Box(Look.Pan, 10, 3, 10, 4)); _point.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _point.Visible = false; _fol = tc.Add(Look.Text("", 13, Look.Note)); _fol.AddThemeStyleboxOverride("normal", Look.Box(Look.Pan, 10, 3, 10, 4)); _fol.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _fol.Visible = false;
        _ban = tc.Add(Look.Panel(Look.Pan, 20, 12, 20, 14)); _ban.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; _banV = _ban.Add(Look.Col(7)); _banV.Alignment = BoxContainer.AlignmentMode.Center;
        // 右上：快慢、帮助、设置
        var rt = _full.Add(Look.Row(3)); rt.SetAnchorsPreset(LayoutPreset.TopRight, true); rt.GrowHorizontal = GrowDirection.Begin; rt.OffsetTop = 12; rt.OffsetRight = -12; rt.OffsetLeft = -12; _rt = rt; Button T(string s, Action a, string tip, string ic = null) { var b = rt.Add(Look.Push(s, a, "Pane", tip, ic, 18)); b.CustomMinimumSize = new Vector2(42, 38); return b; } _pause = T("", P.Space, "暂停、继续（空格）", "pause"); _pause.ToggleMode = true; foreach (var v in new[] { 1f, 2, 4 }) { var b = T($"{v:0}×", () => P.SetSpeed(v), v == 1 ? "平常快慢（－）" : $"{v:0} 倍快（＋）"); b.ToggleMode = true; _sp.Add((b, v)); } rt.AddChild(Look.Gap(6, 0)); T("？", P.Sh.Help, "怎么操作（F1）"); T("", P.Sh.Settings, "设置（Esc）", "gear");
        // 下边：信息、命令、卡片、小地图
        _bottom = _full.Add(Look.Row(12)); _bottom.SetAnchorsPreset(LayoutPreset.BottomWide, true); _bottom.GrowVertical = GrowDirection.Begin; _bottom.OffsetLeft = 12; _bottom.OffsetRight = -12; _bottom.OffsetBottom = -10; _bottom.OffsetTop = -10; var left = _bottom.Add(Look.Col(8).Fill()); left.Alignment = BoxContainer.AlignmentMode.End; _map = _bottom.Add(new MiniMap(P, ms)); _map.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var r1 = left.Add(Look.Row(8)); r1.SizeFlagsVertical = SizeFlags.ShrinkEnd; var ip = r1.Add(Look.Panel(Look.Pan, 12, 7, 12, 8)); ip.CustomMinimumSize = new Vector2(narrow ? 270 : W < 1500 ? 350 : 384, 0); ip.SizeFlagsVertical = SizeFlags.ShrinkEnd; ip.MouseFilter = MouseFilterEnum.Stop; _info = ip; var iv = ip.Add(Look.Col(2)); var ih = iv.Add(Look.Row(4)); _name = ih.Add(Look.Text("", 17, null, Look.Serif)); _name.ClipText = true; _name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; _name.Fill(); var bd = ih.Add(Look.Push("兵种", () => { _dataOn = !_dataOn; _dirty = true; }, "Bare", "查看兵种介绍和兵器数据")); bd.AddThemeFontSizeOverride("font_size", 12); bd.AddThemeColorOverride("font_color", Look.Note); var bf = ih.Add(Look.Push("跟随", () => { foreach (var i in P.Sel) { if (P.Rig.Follow >= 0) P.Rig.Unfollow(); else P.Focus(i, true); break; } }, "Bare", "双击部队、旗标或兵卡也能跟随（Y）")); bf.AddThemeFontSizeOverride("font_size", 12); bf.AddThemeColorOverride("font_color", Look.Note); _sub = iv.Add(Look.Text("", 13, Look.Dim)); _sub.ClipText = true; _num = iv.Add(Look.Rich(0, 14)); _why = iv.Add(Look.Rich(0, 13)); _num.CustomMinimumSize = new Vector2(100, 21); _why.CustomMinimumSize = new Vector2(100, 19);
        _ord = r1.Add(Look.Flow(3, 3)); _cmd = _ord; _ord.Fill(); _ord.SizeFlagsVertical = SizeFlags.ShrinkEnd; if (!P.Obs) foreach (var d in Play.Btns) { var b = new OrdBtn(d, () => P.Do(d.Id)); _ord.AddChild(b); _btn.Add((b, d)); }
        if (!P.Obs) { var r2 = left.Add(Look.Row(8)); r2.SizeFlagsVertical = SizeFlags.ShrinkEnd; _tools = r2.Add(Look.Col(3)); _tools.SizeFlagsVertical = SizeFlags.ShrinkEnd; _cards = r2.Add(new CardBar(P)); _cards.Fill(); _cards.SizeFlagsVertical = SizeFlags.ShrinkEnd; }
        // 消息以外的浮层
        _data = _full.Add(Look.Col(0)); _data.SetAnchorsPreset(LayoutPreset.BottomLeft, true); _data.GrowVertical = GrowDirection.Begin; _data.OffsetLeft = 12; _data.Visible = false; _busyBox = this.Add(new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }).Full(); _busy = _busyBox.Add(Look.Text("", 18, null, Look.Serif)); _busy.AddThemeStyleboxOverride("normal", Look.Box(Look.Deep, 26, 14, 26, 15)); _busyBox.Visible = false; _back = this.Add(Look.Push("回到战报", () => { P.Gaze(false); P.Sh.BackToReport(); }, "Go")); _back.SetAnchorsPreset(LayoutPreset.CenterTop, true); _back.GrowHorizontal = GrowDirection.Both; _back.OffsetTop = 24; _back.Visible = false;
        _coach = _full.Add(new Coach(P)); _tip = this.Add(new Tips_()); foreach (var m in P.Said) Row(m);
    }

    public void Teach(int at) => _coach.Begin(at);
    // ---- 换阶段：部署、开打、战报 ----
    public void Rebuild()
    {
        bool rep = P.Sh.State == Shell.St.Result; _full.Visible = !rep && !P.Look_; Flags.Visible(!rep && !P.Look_); _back.Visible = P.Look_; if (_tools != null) { foreach (var c in _tools.GetChildren()) c.QueueFree(); void B(string t, Action a, string tip) { var b = _tools.Add(Look.Push(t, a, "Pane", tip)); b.AddThemeFontSizeOverride("font_size", 12); b.CustomMinimumSize = new Vector2(74, 22); foreach (var s in new[] { "normal", "hover", "pressed" }) { var x = (StyleBoxFlat)b.GetThemeStylebox(s, "Pane").Duplicate(); x.ContentMarginTop = x.ContentMarginBottom = 1; b.AddThemeStyleboxOverride(s, x); } } B("全选", P.All, "选中全部能走的部队（Ctrl+A）"); B("编成一队", P.Groups.Create, "把选中的部队编成一队（Ctrl+数字）"); if (P.Deploy) B("恢复布阵", P.Restore, "回到原来的布阵"); else { B("恢复编队", () => { P.Groups.Reset(); }, "回到按兵种分的编队"); } if (Battle.Commanders != null) { B(P.Auto ? "收回指挥" : "副官代管", () => { P.SetAuto(!P.Auto); Rebuild(); }, "交给电脑指挥，随时能收回来"); _auto = (Button)_tools.GetChild(_tools.GetChildCount() - 1); } }
        Banner(); _dirty = true;
    }
    public void Banner()
    {
        foreach (var c in _banV.GetChildren()) c.QueueFree(); bool tale = P.Tale != null && !P.Obs && P.S.T < .1f && P.Paused, dep = P.Deploy || tale, pau = P.Paused && !dep; _ban.Visible = (dep || pau) && !P.Look_; if (_ban.Visible) { var t = _banV.Add(Look.Text(dep ? P.Obs ? "观战" : tale ? P.Q.Title : "部署阶段" : "战斗暂停", 22, null, Look.Black)); t.HorizontalAlignment = HorizontalAlignment.Center; if (dep) { var g = _banV.Add(Look.Text(P.Goal ?? "", 14, Look.Body, null, true)); g.HorizontalAlignment = HorizontalAlignment.Center; g.CustomMinimumSize = new Vector2(MathF.Min(460, P.Rig.Size.X - 700), 0); if (!P.Obs) { var h = _banV.Add(Look.Text(tale ? "各部队已经照当年的位置站好。现在就能下命令，开战后照着走" : "拖着部队挪位置，或者选中后右键点；右键拖一条线排开", 13, Look.Note)); h.HorizontalAlignment = HorizontalAlignment.Center; } } else { var h = _banV.Add(Look.Text("暂停中照样能下命令", 13, Look.Dim)); h.HorizontalAlignment = HorizontalAlignment.Center; } var b = _banV.Add(Look.Push(dep ? "开战（空格）" : "继续（空格）", P.Space, "Go")); b.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; b.AddThemeFontSizeOverride("font_size", 17); } _pause.Icon = Ico.Get(dep || pau ? "play" : "pause", 18); _pause.SetPressedNoSignal(pau); foreach (var (b, v) in _sp) b.SetPressedNoSignal(!dep && !pau && P.Speed == v);
    }
    public void Busy(string t) { _busyBox.Visible = t != null; if (t != null && _busy.Text != t) _busy.Text = t; } public void Chip(int u, string t) => Flags.Chip(u, t);

    // ---- 消息 ---- 新的在上，最多六条，九秒后淡掉；大事多留六秒
    readonly List<(Button b, double t, bool big)> _rows = [];
    public void Log(string t, char k, int u, bool big) { var m = new Play.Said_ { T = t, K = k, U = u, Big = big, At = P.Now }; P.Said.Insert(0, m); if (P.Said.Count > 6) P.Said.RemoveRange(6, P.Said.Count - 6); Row(m, true); }
    void Row(Play.Said_ m, bool top = false)
    {
        var b = new Button { ThemeTypeVariation = "Pane", FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = m.T, SizeFlagsHorizontal = SizeFlags.Fill }; if (m.Big) { b.AddThemeFontSizeOverride("font_size", 15); b.AddThemeFontOverride("font", Look.Bold); } foreach (var s in new[] { "normal", "hover", "pressed" }) { var x = Look.Box(s == "normal" ? Look.Pan : Look.Btn, 10, 4, 10, 5); if (m.K != ' ') { x.BorderWidthLeft = 4; x.BorderColor = m.K == 'b' ? Look.Bad : Look.Ok; } b.AddThemeStyleboxOverride(s, x); } if (m.U >= 0) { int u = m.U; b.TooltipText = "点一下镜头过去"; b.Pressed += () => P.Focus(u); } else b.MouseFilter = MouseFilterEnum.Ignore;
        _log.AddChild(b); if (top) _log.MoveChild(b, 0); _rows.Insert(top ? 0 : _rows.Count, (b, m.At + (m.Big ? 6 : 0), m.Big)); while (_rows.Count > 6) { int k = _rows.FindLastIndex(r => !r.big); if (k < 0) k = _rows.Count - 1; _rows[k].b.QueueFree(); _rows.RemoveAt(k); } // 挤掉最旧的，大事留着
    }

    // ---- 每帧 ----
    public void Step(float dt)
    {
        for (int i = _rows.Count - 1; i >= 0; i--) { double age = P.Now - _rows[i].t; if (age > 10) { _rows[i].b.QueueFree(); _rows.RemoveAt(i); } else if (age > 9) _rows[i].b.Modulate = new Color(1, 1, 1, (float)(10 - age)); } if (!_full.Visible) { _tip.Set(null, default, default); return; }
        if (_peek >= 0 && P.Now > _peekT) { _peek = -1; _dirty = true; } Flags.Step(dt); _map.Step(dt); _box.Step(); bool now = _dirty; _dirty = false; _cards?.Step(now); if (now || P.Now > _mid) { _mid = P.Now + .16; Orders(); Info(); Blocks(); _fol.Visible = P.Rig.Follow >= 0; if (_fol.Visible) _fol.Text = $"镜头跟着 {P.U[P.Rig.Follow].Name}　按 Y 或平移镜头松开"; } if (P.Now > _slow) { _slow = P.Now + .3; Slow(); }
        _tip.Tick(P, dt); _coach.Step();
    }
    // 旗标不画在面板底下
    readonly List<Rect2> _blk = []; Control _tp, _rt; void Blocks() { _blk.Clear(); void A(Control c) { if (c is { Visible: true }) _blk.Add(c.GetGlobalRect()); } A(_tp); A(_rt); A(_point); A(_fol); A(_tools); A(_data); foreach (var (b, _, _) in _rows) A(b); if (Prefs.Fps) _blk.Add(new Rect2(0, 0, 86, 30)); A(_str); A(_ban); A(_info); A(_map); if (_cards != null) A(_cards); if (_ord.Visible) { var r = new Rect2(); foreach (var (b, _) in _btn) if (b.Visible) r = r.Size.X == 0 ? b.GetGlobalRect() : r.Merge(b.GetGlobalRect()); if (r.Size.X > 0) _blk.Add(r); } }
    public bool Under(Rect2 q) { foreach (var b in _blk) if (b.Intersects(q)) return true; return false; }
    void Slow()
    {
        var S = P.S; float lim = S.Setup.TimeLimit; string c = lim > 0 ? Look.Clock(MathF.Max(0, lim - (P.Deploy ? 0 : S.T))) : Look.Clock(S.T), l = lim > 0 ? $"限时 {lim / 60:0} 分" : ""; if (P.Tale is { } tale) { c = Story.Hm(tale.Clock(S.T)); l = "离天黑 " + Look.Clock(MathF.Max(0, lim - S.T)); var (ev, left) = tale.Next(S.T); if (ev != null && left < lim - S.T - 1) l += $"　{ev} {Look.Clock(left)} 后到"; } if (_clock.Text != c) _clock.Text = c; if (_limit.Text != l) _limit.Text = l; _str.Step(); string t = null; if (P.Main is { } g) { t = P.GoalText(g); int f = g.Taker >= 0 ? g.Taker : g.Owner; _point.AddThemeColorOverride("font_color", P.Counts(g) ? Look.Note : f >= 0 ? P.Col(f).Lerp(Colors.White, .5f) : Look.Ink); } _point.Visible = t != null; if (t != null && _point.Text != t) _point.Text = t;
    }
    void Orders()
    {
        if (P.Obs) return; bool any = false; foreach (var i in P.Sel) if (P.Mine(i)) { any = true; break; } bool plane = false; foreach (var u in P.U) if (P.Mine(u.Id) && Play.Plane(u.K)) { plane = true; break; } _ord.Visible = any || plane; if (!_ord.Visible) return; foreach (var (b, d) in _btn) { if (!any && d.Id is not ("call" or "cap")) { b.Visible = false; continue; } P.State(d.Id, out bool show, out bool on, out bool off, out string text); if (b.Visible != show) b.Visible = show; if (!show) continue; b.Set(on, off, text ?? d.Text); }
    }
    void Info()
    {
        int one = -1, n = 0; if (_peek >= 0 && P.Live(_peek)) { one = _peek; n = 1; } else foreach (var i in P.Sel) { if (!P.Live(i)) continue; one = i; n++; } _info.Visible = n > 0; if (n == 0) { Data(null); return; } var S = P.S; if (n > 1)
        {
            int men = 0, veh = 0, air = 0, kills = 0; float mor = 0; int mc = 0; foreach (var i in P.Sel) { if (!P.Live(i)) continue; ref var a = ref S.B.U[i]; var c = P.U[i].Cls; if (c == Cls.Veh) veh++; else if (c == Cls.Air) air++; else { men += a.N; mor += a.Morale; mc++; } kills += P.InfoOf(i).Kills; } Set(_name, $"已选 {n} 支部队"); Set(_sub, "共 " + string.Join("、", new[] { men > 0 ? $"{men} 人" : "", veh > 0 ? $"{veh} 辆战车" : "", air > 0 ? $"{air} 队飞机" : "" }.Where(s => s != ""))); Rich(_num, ref _numS, mc > 0 ? N("平均士气", $"{mor / mc:0}", Look.Morale(mor / mc)) + N("战果", kills.ToString()) : ""); Rich(_why, ref _whyS, ""); Kind k = null; bool same = true; foreach (var i in P.Sel) { if (k == null) k = P.U[i].K; else if (k != P.U[i].K) same = false; } Data(same ? k : null); return;
        }
        var u = P.U[one]; var K = u.K; ref var q = ref S.B.U[one]; ref var I = ref P.InfoOf(one); var (st, sk) = Txt.Stat(S, one, P.OrderOf(one), P.Friend(one)); string f = K.Modern ? "" : Txt.FormName(q.Form, K); if (q.Veh >= 0 && P.Friend(one))
        {
            var v = S.B.Vehs[q.Veh];
            if (v.Opt || v.Gun || v.Ring)
                f = string.Join("、", new[] { v.Gun ? "主炮损坏" : "", v.Ring ? "炮塔卡死" : "", v.Opt ? "瞄准镜受损" : "" }.Where(x => x != ""));
        }
        Set(_name, u.Name); Set(_sub, string.Join("，", new[] { K.Label == u.Name ? "" : K.Label, f, st == f ? "" : st }.Where(s => s != "")));
        string t; if (K.Cls == Cls.Veh) { var v = q.Veh >= 0 ? S.B.Vehs[q.Veh] : default; t = (q.N0 > 1 ? N("乘员", $"{q.N}/{q.N0}") : "") + N("正面装甲", $"{S.Db.Veh[K.Vh].Arm?[0] ?? 0:0} 毫米") + N("车况", $"{v.Hp * 100:0}%", v.Hp > .6f ? null : Look.Warn) + N("战果", I.Kills.ToString()) + (S.Db.Veh[K.Vh].Cap > 0 ? N("车上", $"{Riding(one)}/{S.Db.Veh[K.Vh].Cap}") : "");
            if (v.TrackL > 0 || v.TrackR > 0)
            {
                string track = Math.Max(v.TrackL, v.TrackR) > 1 ? "履带断裂" : "履带受损";
                t = t.TrimEnd() + " " + Look.C(Tongue.Stick(track), Look.BadT);
            }
        }
        else if (K.Cls == Cls.Air) { int b = 0, r = 0; for (int i = q.AirO; i < q.AirO + q.AirN; i++) { b += S.B.Planes[i].Bombs; r += S.B.Planes[i].Rockets; } t = N("架数", Txt.Count(S, one)) + (b > 0 ? N("炸弹", b.ToString()) : "") + (r > 0 ? N("火箭弹", r.ToString()) : "") + N("战果", I.Kills.ToString()) + (S.Db.Air[K.Ac].Cap > 0 ? N("机上", $"{Riding(one)}/{S.Db.Air[K.Ac].Cap}") : ""); }
        else { t = N("兵力", $"{q.N}/{q.N0}") + N("士气", $"{MathF.Max(0, q.Morale):0}", Look.Morale(q.Morale)); t += K.Modern ? N("压制", $"{q.Sup:0}", q.Sup > 60 ? Look.BadT : null) : N("体力", $"{(1 - q.Fat) * 100:0}", q.Fat > .7f ? Look.Warn : null); t += N("战果", I.Kills.ToString()); if (K.Range > 0 || K.Modern) {
                bool belts = K.Cls == Cls.Art && PhysDb.Get.GunOf(K)?.InfiniteBelts == true;
                if (q.FpvMax > 0 && P.Friend(one)) t += N("余机", $"{q.FpvStock}/{q.FpvMax}", q.FpvStock == 0 ? Look.Warn : null);
                else t += N("弹药", belts ? "无限" : K.Cls == Cls.Art && !K.Mg ? $"{MathF.Max(0, q.Ammo):0} 发" : $"{MathF.Max(0, q.Ammo):0}", !belts && q.Low ? Look.BadT : null);
            } }
        Rich(_num, ref _numS, t); if (!P.Friend(one)) { Rich(_why, ref _whyS, ""); Data(K); return; } string w = P.FireWhy(one);
        if (q.Veh >= 0 && S.B.Vehs[q.Veh] is { Impact: true } hit)
        {
            w = hit.Pierced ? "装甲被击穿" : "中弹，未击穿";
            if (hit.Stunned) w += "，乘员受震";
        }
        var (m, c2) = P.MorLine(one); if (P.InfoOf(one).InH >= 0) w = (w == "" ? "" : w + "。") + (P.S.Ground.Top(P.InfoOf(one).InH) ? "守在城墙上" : "守在屋里"); else if (K.Modern && q.Cover > .5f && K.Cls is not (Cls.Veh or Cls.Air)) w = (w == "" ? "" : w + "。") + $"{q.Cover * 100:0}% 的人有掩体"; Rich(_why, ref _whyS, $"[color={Look.Hex(Look.Body)}]{Look.Esc(w)}[/color]" + (m == "" ? "" : (w == "" ? "" : "　") + Look.C(m, c2))); Data(K);
    }
    int Riding(int v) { int n = 0; for (int i = 0; i < P.U.Length; i++) if (P.S.B.U[i].RideIn == v) n += P.S.B.U[i].N; return n; }
    // \u2060、\u00a0：一项不许拆成两行
    static string N(string k, string v, Color? c = null) { v = Lang.T(v).Replace(' ', '\u00a0'); return $"[color={Look.Hex(Look.Dim)}]{Tongue.Stick(k)}[/color]\u00a0[b]{(c is { } q ? Look.C(v, q) : v)}[/b]　"; } static void Set(Label l, string s) { if (l.Text != s) l.Text = s; } static void Rich(RichTextLabel l, ref string was, string s) { if (was == s) return; was = s; l.Text = s; }
    void Data(Kind K) { if (!_dataOn) K = null; if (K == _dk) { if (K != null) Fit(); return; } _dk = K; foreach (var c in _data.GetChildren()) c.QueueFree(); _data.Visible = K != null; if (K == null) return; var p = _data.Add(Look.Panel(Look.Deep, 0, 0, 0, 0)); p.CustomMinimumSize = new Vector2(400, 0); var v = p.Add(Look.Col(0)); var h = v.Add(Look.Margin(12, 6, 8, 0)).Add(Look.Row(6)); h.AddChild(Look.Text(K.Label, 16, null, Look.Serif)); h.AddChild(Look.Push()); h.AddChild(Look.Push("", () => { _dataOn = false; _dirty = true; }, "Bare", "关上", "x", 13)); var d = ArmyPane.Detail(K); v.AddChild(d); Fit(); }
    void Fit() { float b = -(Size.Y - _info.GlobalPosition.Y) - 8; if (_data.OffsetBottom != b) { _data.OffsetBottom = b; _data.OffsetTop = b; } }

    // 命令按钮：上图标、下名字、右上角快捷键
    sealed partial class OrdBtn : Button
    {
        readonly string _k; string _t; readonly string _ic; public OrdBtn(Btn d, Action a) { Name = d.Id; _k = d.KeyT; _t = d.Text; _ic = d.Icon; ThemeTypeVariation = "Pane"; ToggleMode = true; FocusMode = FocusModeEnum.None; CustomMinimumSize = new Vector2(70, 54); Pressed += () => { SetPressedNoSignal(!ButtonPressed); a(); }; Visible = false; }
        public void Set(bool on, bool off, string t) { if (ButtonPressed != on) SetPressedNoSignal(on); if (Disabled != off) Disabled = off; if (_t != t) { _t = t; QueueRedraw(); } }
        public override void _Draw() { var c = ButtonPressed ? Look.Dark : Look.Ink; if (Disabled) c.A = .32f; float w = Size.X; DrawTextureRect(Ico.Get(_ic, 24), new Rect2(w / 2 - 12, 7, 24, 24), false, c); string t = Lang.T(_t); int z = 12; float W() => Look.Sans.GetStringSize(t, HorizontalAlignment.Left, -1, z).X; while (z > 9 && W() > w - 4) z--; DrawString(Look.Sans, new Vector2(MathF.Max(2, (w - W()) / 2), 47), t, HorizontalAlignment.Left, w - 2, z, c); DrawString(Look.Bold, new Vector2(5, 14), Lang.T(_k), HorizontalAlignment.Left, -1, 11, new Color(c, c.A * .62f)); }
    }
    // 框选的框
    sealed partial class BoxDraw : Control { public Play P; bool _was; public BoxDraw() { MouseFilter = MouseFilterEnum.Ignore; } public void Step() { if (P.Boxing || _was) { _was = P.Boxing; QueueRedraw(); } } public override void _Draw() { if (!P.Boxing) return; var r = P.BoxRect; DrawRect(r, new Color(.94f, .92f, .82f, .10f)); DrawRect(r, new Color(.94f, .92f, .82f, .9f), false, 1.5f); } }
    // 跟着鼠标的提示
    sealed partial class Tips_ : PanelContainer
    {
        readonly RichTextLabel _r; string _s; double _t; public Tips_() { MouseFilter = MouseFilterEnum.Ignore; ZIndex = 50; AddThemeStyleboxOverride("panel", Look.Box(new Color(.094f, .090f, .075f, .95f), 11, 7, 11, 8)); _r = this.Add(Look.Rich(0, 13)); Visible = false; }
        public void Set(string s, Vector2 m, Vector2 z) { if (s == null) { if (Visible) Visible = false; _s = null; return; } if (s != _s) { _s = s; float w = 0; foreach (var l in s.Split('\n')) w = MathF.Max(w, Look.Sans.GetStringSize(Lang.T(System.Text.RegularExpressions.Regex.Replace(l, @"\[[^\]]*\]", "")), HorizontalAlignment.Left, -1, 13).X * 1.03f + 4); w = MathF.Min(300, MathF.Ceiling(w)); _r.CustomMinimumSize = new Vector2(w, 0); _r.Size = new Vector2(w, 10); _r.Text = s; Visible = true; ResetSize(); } Vector2 q = Size, p = m + new Vector2(18, 18); if (p.X + q.X > z.X - 8) p.X = MathF.Max(8, m.X - q.X - 14); if (p.Y + q.Y > z.Y - 8) p.Y = MathF.Max(8, m.Y - q.Y - 14); p = p.Round(); if (p != Position) Position = p; }
        Vector2 _lm; public void Tick(Play P, float dt) { var m = P.Mp; if (P.Now > _t) { _t = P.Now + .2; Set(P.Sh.HasPop ? null : P.Tip(P.Hud.HovBanner), m, P.Rig.Size); if (Visible) ResetSize(); } else if (m != _lm && Visible) Set(_s, m, P.Rig.Size); _lm = m; }
    }
}

// 各队战斗力。两队：从中间往两边长，一队有几家的，下面再一家一小格；三队以上：一家一格，同队的挨着，最下面一条合起来的
public partial class StrBar : Control
{
    readonly Play P; readonly float[] _v; readonly int _n; bool _out; readonly List<(int t, List<int> f)> _t = []; readonly bool _two, _ally;
    public StrBar(Play p, float w)
    {
        P = p; _n = p.S.Setup.Factions.Count; _v = new float[_n]; Array.Fill(_v, -1); for (int i = 0; i < _n; i++) { int k = _t.FindIndex(q => q.t == p.Team(i)); if (k < 0) { k = _t.Count; _t.Add((p.Team(i), [])); } _t[k].f.Add(i); } _two = _t.Count == 2; _ally = _t.Count < _n; if (_two && !p.Obs && _t[1].f.Contains(p.Me)) _t.Reverse();
        CustomMinimumSize = new Vector2(w, !_two ? 50 : _ally ? 62 : 44); MouseFilter = MouseFilterEnum.Pass; TooltipText = (_two ? _ally ? "两队" : "双方" : "各方") + "现在的战斗力和开战时比。掉到底就" + (_two && !_ally ? "垮" : "退出战场") + (_ally ? "；一队的战斗力是各家的平均" : "");
    }
    float Low(int f) => P.S.Db.Era[P.S.Setup.Factions[f].Era].Modern ? .30f : .34f; bool Out(int i) => P.FacN != null && i < P.FacN.Length && P.FacN[i].gone;
    public void Step() { bool d = false; for (int i = 0; i < _n; i++) { float v = i < P.S.B.Str.Length ? P.S.B.Str[i] : 1; if (MathF.Abs(v - _v[i]) > .003f) { _v[i] = v; d = true; } } bool o = false; for (int i = 0; i < _n; i++) o |= Out(i); if (d || o != _out) { _out = o; QueueRedraw(); } }
    static string Pc(float v) => $"{Math.Clamp(v, 0, 1) * 100:0}%"; void T(Font f, float x, float y, string s, float w, int z, Color c, bool right = false) => DrawString(f, new Vector2(x, y), Lang.T(s), right ? HorizontalAlignment.Right : HorizontalAlignment.Left, w, z, c);
    public override void _Draw()
    {
        float w = Size.X, h = Size.Y; DrawRect(new Rect2(0, 0, w, h), Look.Pan); if (_two)
        {
            float c = w / 2, bw = c - 14, y = 29; for (int k = 0; k < 2; k++)
            {
                var F = _t[k].f; bool r = k == 1; float v = 0, lo = 0; foreach (var i in F) { v += _v[i] / F.Count; lo += Low(i) / F.Count; } float q = Math.Clamp((v - lo) / (1 - lo), 0, 1); var C = P.Col(F[0]).Lerp(Colors.White, .18f); var flag = F.Count == 1 && c >= 175 ? Ico.Flag(P.S.Setup.Factions[F[0]].Nation) : null;
                if (flag != null) DrawTextureRect(flag, new Rect2(r ? w - 36 : 12, 6, 24, 16), false);
                float pad = flag != null ? 30 : 0;
                T(Look.Bold, r ? c + 62 : 12 + pad, 20, P.TeamName(_t[k].t), c - 74 - pad, 15, C.Lerp(Colors.White, .45f), r); T(Look.Bold, r ? c + 10 : c - 60, 20, Pc(v), 50, 14, Look.Ink, !r); DrawRect(new Rect2(r ? c + 2 : 12, y, bw, 8), Look.Faint); DrawRect(new Rect2(r ? c + 2 : c - 2 - bw * q, y, bw * q, 8), C); if (!_ally) continue;
                float cw = bw / F.Count, x = r ? c + 2 : 12; foreach (var i in F) { bool o = Out(i); float a = o ? .4f : 1; var K = P.Col(i); if (i == P.Me && !P.Obs) DrawRect(new Rect2(x, 40, cw - 3, 18), new Color(1, 1, 1, .10f)); DrawRect(new Rect2(x + 4, 45, 8, 8), new Color(K, a)); T(Look.Sans, x + 16, 54, P.ShortName(i) + (o ? " 出局" : " " + Pc(_v[i])), cw - 20, 12, new Color(K.Lerp(Colors.White, .55f), a)); x += cw; }
            }
            return;
        }
        float gap = _ally ? 8 : 0, cw2 = (w - 8 - gap * (_t.Count - 1)) / _n, sum = 0, X = 4; for (int i = 0; i < _n; i++) if (!Out(i)) sum += MathF.Max(0, _v[i]); foreach (var (_, F) in _t)
        {
            if (_ally && F.Count > 1) DrawRect(new Rect2(X, 3, cw2 * F.Count, 31), new Color(1, 1, 1, .06f)); foreach (var i in F) { bool o = Out(i); var c = P.Col(i); float a = o ? .38f : 1; if (i == P.Me && !P.Obs) DrawRect(new Rect2(X, 3, cw2, 31), new Color(1, 1, 1, .09f)); DrawRect(new Rect2(X + 6, 9, 9, 9), new Color(c, a)); bool ally = !P.Obs && i != P.Me && P.SameTeam(i, P.Me); T(Look.Sans, X + 19, 18, P.ShortName(i), cw2 - 22, 12, new Color(c.Lerp(Colors.White, .55f), a)); T(Look.Bold, X + 19, 31, o ? "出局" : Pc(_v[i]) + (ally ? " 盟" : ""), cw2 - 22, 12, new Color(Look.Ink, a)); X += cw2; } X += gap;
        }
        X = 6; float W = w - 12 - gap * (_t.Count - 1) / 2; if (sum > 0) foreach (var (_, F) in _t) { foreach (var i in F) { if (Out(i)) continue; float q = W * MathF.Max(0, _v[i]) / sum; DrawRect(new Rect2(X, 39, MathF.Max(0, q - 1), 6), P.Col(i)); X += q; } X += gap / 2; }
    }
}

// 新手引导：做到了就翻下一条
public partial class Coach : PanelContainer
{
    readonly Play P; readonly List<(string t, Func<bool> ok)> L = []; int _i; double _t, _at; Label _n, _s; public Coach(Play p) { P = p; Visible = false; SetAnchorsPreset(LayoutPreset.TopRight, true); GrowHorizontal = GrowDirection.Begin; OffsetRight = -12; OffsetLeft = -12; OffsetTop = 62; CustomMinimumSize = new Vector2(320, 0); AddThemeStyleboxOverride("panel", Look.Box(Look.Deep, 14, 9, 14, 11)); }
    public void Begin(int at = 0)
    {
        if (L.Count == 0) Fill(); _i = at; if (_i >= L.Count) return; foreach (var c in GetChildren()) c.QueueFree(); var v = this.Add(Look.Col(5)); var h = v.Add(Look.Row(6)); _n = h.Add(Look.Text("", 12, Look.Note)); h.AddChild(Look.Push()); var b = h.Add(Look.Push("跳过引导", () => End(true), "Bare")); b.AddThemeFontSizeOverride("font_size", 12); b.AddThemeColorOverride("font_color", Look.Dim); _s = v.Add(Look.Text("", 14, Look.Ink, null, true)); Visible = true; Show_();
    }
    void Show_() { _n.Text = $"{_i + 1} / {L.Count}"; _s.Text = L[_i].t; _at = P.Now; P.CoachAt = _i; } void End(bool all) { Visible = false; P.CoachAt = -1; if (P.Modern) Prefs.CoachW = false; else Prefs.Coach = false; Prefs.Save(); }
    public void Step() { if (!Visible || P.Now < _t) return; _t = P.Now + .3; if (P.Now - _at < 1.2 || !L[_i].ok()) return; if (++_i >= L.Count) End(false); else Show_(); }
    void Fill()
    {
        bool Long(double s) => P.Now - _at > s; bool Any(Func<Kind, bool> f) => P.U.Any(u => P.Mine(u.Id) && f(u.K)); var pt = P.Main; bool def = P.DefT == P.Team(P.Me); if (P.Modern)
        {
            L.Add(("现在是部署阶段。点一张卡片，或在战场上拖框，选中几个班", () => P.Sel.Count > 0 || !P.Deploy)); L.Add(("右键点白框里面，人会自己躲进附近的战壕、弹坑、沙袋后；鼠标停着，圆点就是每个人的位子，绿的最好", () => P.Has("move") || !P.Deploy)); L.Add(("按住右键拖出一条线，几个班沿线排开。摆好按空格开战", () => !P.Deploy)); L.Add(("炮弹、机枪会打掉士气，挨得多了撑不住才会卧倒。先用机枪和迫击炮压住对面，再让突击班往前跳", () => Long(16))); L.Add(("右键移动默认是突进：一口气冲过去，不用拉栓的枪边跑边打，打不太准。按 R 换成端枪行进，慢一点，打得准一点。3 趴下，4 站着，1 恢复自行掩护", () => P.Has("run") || P.Has("spr") || P.Has("sst") || P.Has("scr") || Long(18)));
            if (P.S.Land.Runs.Length > 0) L.Add(("右键点城墙，步兵从台阶上去，躲在垛墙后头打。墙上有敌人时，步兵会扛着梯子爬上去夺", () => P.Has("house") || P.Has("storm") || Long(24))); if (P.S.Land.Houses.Any(h => h.Rooms is { Hull: false })) L.Add(("右键点房子，班组分到各层窗口守着；里头有敌人就破门、扔手榴弹、逐屋清。G 选守楼上还是底层", () => P.Has("house") || P.Has("storm") || Long(20))); if (Any(Play.Plane)) L.Add(("按 T 叫飞机，点目标，按住拖动定进场方向；打光弹药它会飞回去补。战斗机按 V 可以改成空优巡逻", () => P.Has("air") || Long(20))); if (P.U.Any(u => P.Mine(u.Id) && P.Carrier(u.Id))) L.Add(("右键点自己的运兵车或直升机，选中的班就坐进去；选着车右键点一个班，它去接。Z 就近上车，U 下车", () => P.Has("ride") || Long(22))); if (Any(k => k.Hel)) L.Add(("运输直升机右键点哪儿就落在哪儿放人；武装直升机右键点敌人就去打。L 起飞或降落，J 飞回去补弹", () => Long(18))); if (P.U.Any(u => u.K.Cls == Cls.Veh)) L.Add(("坦克能压平铁丝网，跟在后面走；敌人的坦克用火炮直瞄、反坦克武器，或贴上去扔手榴弹", () => Long(14)));
        }
        else
        {
            if (P.Tale != null) { L.Add(("部队已经照当年的位置站好，时间停着。点一张部队卡片，或在战场上拖框，选中几个营", () => P.Sel.Count > 0 || !P.Paused)); L.Add(("右键点地面行军，点敌人交战；按住右键拖动，画出战线的宽度和朝向", () => P.Has("move") || !P.Paused)); L.Add(("下好命令就按空格开战。卡片上写着钟点的部队还在路上，到时候自己进场", () => !P.Paused)); }
            else { L.Add(("现在是部署阶段。点一张部队卡片，或在战场上拖框，选中几个营", () => P.Sel.Count > 0 || !P.Deploy)); L.Add(("右键点白框里面，部队直接到位；按住右键拖动，画出战线的宽度和朝向", () => P.Has("move") || !P.Deploy)); L.Add(("摆好了就按空格开战。火炮放高处，步兵别挡在炮口前", () => !P.Deploy)); } if (P.S.Land.Runs.Length > 0) L.Add(("右键点城墙，弓弩和火枪手从台阶上去守；敌人在墙上，刀矛步兵会扛着梯子爬上去", () => P.Has("house") || P.Has("storm") || Long(24))); L.Add(def ? ("守住就行，别急着冲出去。骑兵冲来，长矛兵站住别动；没有长枪的就结方阵（3）", () => P.Has("square") || Long(30)) : ("纵队（2）走得快，横队（1）火力大。快到射程时换成横队", () => P.Has("line") || P.Has("column") || Long(40))); L.Add(("白色弧线是射程，红色那段被自己人挡着。旗标带橙框的敌军现在就打得着；鼠标停上去，能看到是正面还是侧翼", () => Long(14))); L.Add(("士气归零前部队就会溃退。选中一支部队，左下角会写明士气为什么在掉", () => Long(14)));
        }
        if (P.Tale != null) L.Add(("这一仗的目标：" + P.Goal, () => Long(14))); else if (pt is { } p) L.Add((P.Teams > 2 ? $"正中间的{p.Name}谁都能占：站满二十秒占下来，再守一分半钟就赢。有人来夺，读秒就停" : def ? $"守住{p.Name}，熬到时间就赢" : $"站在{p.Name}的圈里二十秒把它占下来，再守一分钟就赢", () => Long(14)));
    }
}
