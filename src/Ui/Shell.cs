using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.Ui;

// 界面总管：主菜单 → 遭遇战、大乱斗设置或历史战役 → 载入 → 部署 → 战斗 → 战报。弹窗、提示、帧数、界面缩放也归它
public partial class Shell : CanvasLayer
{
    public enum St { Menu, Skirmish, Brawl, Hist, Loading, Battle, Result }
    public Main M; public St State; public Control Root, Screen; public Play Play; public CameraRig Rig; public Loader Load; public bool Test; readonly List<ILoad> _drop = []; readonly List<(Control c, Action off)> _pops = []; Label _fps, _say; double _ft, _sayT; int _fn; Vector2I _size; Report _rep;
    public Loader Back; float _bT, _bA, _bAge; int _bLook = -1; double _bWait = .6; TextureRect _cover; ColorRect _black; Control _shade; string _bMap; static readonly Random _rnd = new();
    // 界面在主循环前处理输入和镜头；旗标、面板要等画面走完这一帧再动
    sealed partial class Late : Node { public Shell S; public override void _Process(double dt) => S.After(dt); }

    public void Start(Main m)
    {
        M = m; Layer = 10; ProcessPriority = -10; Prefs.Load(); Look.Init(); Test = m.Args.ContainsKey("shot") || m.Args.ContainsKey("bench") || m.Args.ContainsKey("dev"); Prefs.Frozen = Test; if (m.Args.TryGetValue("lang", out var lg)) Prefs.Speak = lg; else if (Test) Prefs.Speak = Era.Sim.Lang.Zh; Tongue.Set(Prefs.Speak, GetWindow()); Prefs.ApplyWindow(GetWindow(), Test); RenderingServer.SetDefaultClearColor(new Color("14130f")); Rig = new CameraRig(m.Cam); AddChild(new Late { S = this, ProcessPriority = 10 }); GetWindow().MinSize = new Vector2I(960, 600);
        Root = this.Add(new Control { Theme = Look.Theme, MouseFilter = Control.MouseFilterEnum.Ignore }).Full(); _cover = Root.Add(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore }).Full(); _black = Root.Add(new ColorRect { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore }).Full();
        _fps = new Label { Position = new Vector2(12, 5), MouseFilter = Control.MouseFilterEnum.Ignore, ZIndex = 100 }; _fps.AddThemeFontSizeOverride("font_size", 14); _fps.AddThemeFontOverride("font", Look.Bold); _fps.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .85f)); _fps.AddThemeConstantOverride("shadow_offset_x", 1); _fps.AddThemeConstantOverride("shadow_offset_y", 1); _fps.AddThemeConstantOverride("shadow_outline_size", 3); Root.AddChild(_fps);
        _say = Look.Text("", 15); _say.ZIndex = 90; _say.HorizontalAlignment = HorizontalAlignment.Center; _say.AddThemeStyleboxOverride("normal", Look.Box(new Color("2a2822") with { A = .96f }, 18, 9, 18, 10)); _say.SetAnchorsPreset(Control.LayoutPreset.CenterBottom, true); _say.GrowHorizontal = Control.GrowDirection.Both; _say.GrowVertical = Control.GrowDirection.Begin; _say.OffsetBottom = -96; _say.Visible = false; Root.AddChild(_say); _size = GetWindow().Size; Menu();
    }
    public override void _ExitTree() { if (Test) Tongue.Report(M); Play?.Close(); Play = null; SeaPlay?.Close(); SeaPlay = null; foreach (var l in _drop.Append(Load).Append(Back).Append(SeaLoad)) l?.Kill(); _drop.Clear(); Load = Back = null; SeaLoad = null; if (M != null) { M.Stage = null; M.Sea = null; } }
    public IPlay Now => (IPlay)Play ?? SeaPlay;                                    // 正在打的那一场，陆战海战都行；海战的部分见 Sea/ShellSea.cs

    public bool Dropping => _drop.Count > 0;
    // ---- 换画面 ----
    void Swap(Control c, St s) { foreach (var p in _pops) p.c.QueueFree(); _pops.Clear(); Screen?.QueueFree(); State = s; Screen = c; c.Theme = Look.Theme; Root.AddChild(c.Full()); Root.MoveChild(c, 2); }
    public void Rebuild() { Rig.Size = GetViewport().GetVisibleRect().Size; _say.Visible = false; if (OnSea && State != St.Menu) { RebuildSea(); return; } switch (State) { case St.Menu: Menu(); break; case St.Skirmish: Skirm(); break; case St.Brawl: Brawl(); break; case St.Hist: Hist(); break; case St.Loading: LoadingScreen(); break; case St.Result: Play.Rebuild(); Result(_rep); break; case St.Battle: Play.Rebuild(); break; } }
    public void Skirm() { OnSea = false; Dim(.80f); Swap(new SetupPage(this), St.Skirmish); }
    public void Rebuild2Menu() => Menu();
    public void Brawl() { OnSea = false; Dim(.80f); Swap(new BrawlPage(this), St.Brawl); }

    public void Say(string t, double sec = 2.6) { _say.Text = t; _say.Visible = true; _sayT = sec; }
    // 弹窗。w、h 是界面单位，h 为 0 按内容
    public void Pop(string title, Control body, float w, float h = 0, Action off = null)
    {
        var o = new ColorRect { Color = new Color(0, 0, 0, .5f), MouseFilter = Control.MouseFilterEnum.Stop, Theme = Look.Theme }; var cc = o.Add(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Pass }).Full(); o.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ClosePop(); }; var vp = Rig.Size; w = MathF.Min(w, vp.X - 40); var p = cc.Add(Look.Panel(Look.Solid, 22, 16, 22, 20)); p.CustomMinimumSize = new Vector2(w, h > 0 ? MathF.Min(h, vp.Y - 40) : 0);
        var v = p.Add(Look.Col(12)); var r = v.Add(Look.Row(8)); r.AddChild(Look.Text(title, 20, null, Look.Serif)); r.AddChild(Look.Push()); r.AddChild(Look.Push("", ClosePop, "Bare", "关闭（Esc）", "x", 16)); v.AddChild(body); if (h > 0) body.Fill(true, true); _pops.Add((o, off)); Root.AddChild(o.Full());
    }
    public void ClosePop() { if (_pops.Count == 0) return; var (c, off) = _pops[^1]; _pops.RemoveAt(_pops.Count - 1); c.QueueFree(); off?.Invoke(); }
    public bool HasPop => _pops.Count > 0;

    // ---- 主菜单 ----
    void Dim(float a) { _black.Color = new Color(new Color("14130f"), a); }
    // 换界面语言：存下来，整个界面重建一遍
    void Speak(string lang) { if (lang == Prefs.Speak) return; Prefs.Speak = lang; Prefs.Save(); Tongue.Set(lang, GetWindow()); Rebuild(); }
    void Menu()
    {
        OnSea = false; Dim(0); var s = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; s.AddChild(Shade(true)); s.AddChild(Shade(false)); var v = s.Add(Look.Col(0)); v.SetAnchorsPreset(Control.LayoutPreset.LeftWide, true); v.OffsetLeft = 84; v.OffsetRight = 1124; v.OffsetTop = 0; v.OffsetBottom = -64; v.Alignment = BoxContainer.AlignmentMode.End; bool low = GetWindow().Size.Y / Look.Scale < 720;
        var t = v.Add(Look.Text("千年战阵", low ? 64 : 84, new Color("f7f2e4"), Look.Black)); t.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, .55f)); t.AddThemeConstantOverride("shadow_outline_size", 12); v.AddChild(Look.Text("从青铜时代打到 21 世纪初", 26, new Color("e8e0cc"), Look.Serif)); v.AddChild(Look.Gap(0, low ? 24 : 46));
        var r = v.Add(Look.Row(14)); float cw = Math.Clamp((GetViewport().GetVisibleRect().Size.X - 84 - 24 - 28) / 3, 220, 330); Button Card(string a, string b, string k, Action act) { var q = Shell.Card(a, b, k, act); q.CustomMinimumSize = new Vector2(cw, cw < 300 ? 176 : 152); return q; } r.AddChild(Card("遭遇战", "两军或者两支舰队对阵。挑年代、国家和战场，自己配兵", "CardEarth", SkirmLast)); r.AddChild(Card("大乱斗", "任挑两个年代的军队对打，也能拉上最多八方，结盟或者各打各的，陆海都行", "CardBlue", BrawlLast)); r.AddChild(Card("历史战役", "照当年的地形、兵力和时间摆好，挑一方来指挥。滑铁卢，1815；特拉法加，1805", "CardRed", Hist)); v.AddChild(Look.Gap(0, 20));
        var l = v.Add(Look.Row(22)); l.AddChild(Look.Push("怎么操作", Help, "Link")); l.AddChild(Look.Push("设置", Settings, "Link")); var (lk, ln) = Era.Sim.Lang.All[(Array.FindIndex(Era.Sim.Lang.All, q => q.k == Prefs.Speak) + 1) % Era.Sim.Lang.All.Length]; var lb = l.Add(Look.Push(ln, () => CallDeferred(nameof(Speak), lk), "Link")); lb.Name = "Speak"; lb.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled; l.AddChild(Look.Push("退出游戏", () => GetTree().Quit(), "Link")); foreach (var b in l.GetChildren()) ((Button)b).AddThemeFontSizeOverride("font_size", 16); Swap(s, St.Menu);
    }
    static Control Shade(bool left) { var g = new Gradient { Offsets = left ? [0, .55f, 1] : [0, .42f, 1], Colors = left ? [new Color(.063f, .059f, .047f, .70f), new Color(.063f, .059f, .047f, .14f), new Color(.063f, .059f, .047f, 0)] : [new Color(.063f, .059f, .047f, .74f), new Color(.063f, .059f, .047f, 0), new Color(.063f, .059f, .047f, 0)] }; var t = new GradientTexture2D { Gradient = g, FillFrom = left ? new Vector2(0, 0) : new Vector2(0, 1), FillTo = left ? new Vector2(1, 0) : new Vector2(0, 0), Width = left ? 256 : 4, Height = left ? 4 : 256 }; return new TextureRect { Texture = t, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore }.Full(); }
    static Button Card(string t, string d, string kind, Action act) { var b = new Button { ThemeTypeVariation = kind, CustomMinimumSize = new Vector2(330, 152), FocusMode = Control.FocusModeEnum.None }; b.Pressed += act; var v = b.Add(Look.Col(8)).Full(); v.OffsetLeft = 24; v.OffsetTop = 18; v.OffsetRight = -24; v.OffsetBottom = -16; v.AddChild(Look.Text(t, 28, Colors.White, Look.Serif)); v.AddChild(Look.Text(d, 15, new Color(1, 1, 1, .86f), null, true)); return b; }

    // ---- 载入 ----
    MapView _lm; Label _lt; Meter _lb; Match _match;
    public void Begin(Match q) { _match = q; Quit3D(); Load = new Loader(M, q); LoadingScreen(); }
    void LoadingScreen()
    {
        Dim(.90f); _cover.Texture = Plans.Big(_match.O.Map.File, Skirmish.Wide(_match.O)); var s = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; var c = s.Add(new CenterContainer()).Full(); var v = c.Add(Look.Col(12)); float h = MathF.Min(520, Rig.Size.Y - 330); var o = _match.O; v.AddChild(Mid(Look.Text(_match.Title, 38, null, Look.Black))); v.AddChild(Mid(Look.Text(o.Story != null ? HistWar.Of(o.Story) is var w ? w.When + "　" + w.Info : "" : $"{Txt.Map(o.Map.Id)}　{Match.HourName(o.Hour)}　{Match.SkyName(o.Sky.ToString())}　限时 {o.Minutes:0} 分", 15, Look.Dim))); _lm = v.Add(new MapView()).Min(h, h); _lm.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; _lm.Show(o, _match.Cols, o.Sides.Select(x => x.Name ?? GameDb.Get.Nat[x.Nation].Short ?? GameDb.Get.Nat[x.Nation].Name).ToArray(), _match.Me);
        var g = Mid(Look.Text(_match.Goal, 15, Look.Body)); v.AddChild(g); _lb = v.Add(new Meter(3) { Col = Look.Ink }); _lb.CustomMinimumSize = new Vector2(560, 3); _lb.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; _lt = v.Add(Mid(Look.Text("", 13, Look.Dim))); v.Add(Mid(Look.Text(Tips[(int)(o.Seed % (uint)Tips.Length)], 13, Look.Note))); Swap(s, St.Loading);
    }
    static Label Mid(Label l) { l.HorizontalAlignment = HorizontalAlignment.Center; return l; }
    static readonly string[] Tips = ["暂停的时候照样能下命令。", "士气比人数先垮：侧翼、背后挨打掉得最快。", "按住右键拖一条线，部队就照这条线排开、面朝前方。", "鼠标停在敌人身上，会写明打不打得着、是正面还是侧翼。", "Ctrl 加数字把选中的部队编成一队，Shift 加数字选回来。", "火炮放高处，别让自己人挡在炮口前。", "双击部队、旗标或兵卡，镜头就会跟着走。按 Y 松开。", "按住 Alt 单击部队或兵卡，选中同类部队。", "旗标带橙框的敌人，选中的部队现在就打得着。", "骑兵冲完一次就累了，拉回来歇一歇再用。", "山脊背面炮弹打不着。"];
    void Fight() { Rig.Free = true; M.Stage = Load.Stage; var p = Play = new Play(this, Load); Load = null; Dim(0); _cover.Texture = null; Swap(p.Hud, St.Battle); p.Open(); }
    // 离开战斗：卸掉画面，回到配兵或主菜单
    void Quit3D() { DropReport(); QuitSea(); if (Play != null) { Play.Close(); Play = null; } if (Load != null) { _drop.Add(Load); Load = null; } if (Back != null) { if (M.Stage == Back.Stage) M.Stage = null; _drop.Add(Back); Back = null; } _bWait = .6; Prefs.Render(GetViewport(), new Quality { Scale = 1 }); }
    public void Leave(bool menu = false) { if (OnSea) { LeaveSea(menu); return; } bool br = _match?.Brawl ?? false; Quit3D(); if (menu) Menu(); else if (_match?.O.Story != null) Hist(); else if (br) Brawl(); else Skirm(); }
    public void Again() { if (OnSea) { AgainSea(); return; } var q = _match; q.O.Seed = q.O.Seed * 7 + 13; Begin(q); }
    public void Finish(Report r) { _rep = r; Result(r); }

    // ---- 主菜单背后的战斗：两家电脑自己打，镜头慢慢绕 ----
    void BackStep(double dt)
    {
        bool want = Prefs.Backdrop && State is St.Menu or St.Skirmish or St.Brawl or St.Hist && !M.Args.ContainsKey("noback"); if (_bMap == null) NextBack(); if (_cover.Texture == null && _bA < 1 && _backQ != null) _cover.Texture = Plans.Big(_backQ.O.Map.File); if (_cover.Texture != null) { _cover.Modulate = new Color(.62f, .60f, .55f, 1 - _bA); _cover.Visible = _bA < .995f && Now == null; float z = 1.12f + .05f * MathF.Sin((float)(Time.GetTicksMsec() % 1000000) * .00006f); _cover.PivotOffset = Rig.Size / 2; _cover.Scale = new Vector2(z, z); }
        if (!want) { if (Back != null && Play == null) { if (M.Stage == Back.Stage) M.Stage = null; _drop.Add(Back); Back = null; _bA = 0; } return; }
        if (Back == null) { if ((_bWait -= dt) > 0 || _drop.Count > 0) return; if (State != St.Menu) return; Back = new Loader(M, _backQ); _bAge = 0; return; } if (Back.Err != null) { _drop.Add(Back); Back = null; _bWait = 1e9; return; }
        if (!Back.Ready) { Back.Step(6); if (Back.Ready) { M.Stage = Back.Stage; Back.Stage.SeeAll = true; Back.Stage.Host.Paused = false; _bLook = -1; _bT = 0; Rig.Free = false; Rig.Ground = Back.Stage.Ground; BackLook(true); Prefs.ApplyView(GetViewport(), Back.Stage.Q); } return; }
        _bA = MathF.Min(1, _bA + (float)dt / 1.6f); _bAge += (float)dt; _bT += (float)dt; if (_bT > 26) BackLook(false); Rig.Tyaw += (float)dt * .035f; Rig.Step((float)dt); if (_bAge > 420 || Back.Stage.B.Over) { M.Stage = null; _drop.Add(Back); Back = null; _bA = 0; _bWait = 1; NextBack(); }
    }
    Match _backQ;
    void NextBack()
    {
        var db = GameDb.Get; var E = db.Eras[_rnd.Next(db.Eras.Length)]; var L = Skirmish.Battles(E.Key); var f = L[_rnd.Next(L.Count)]; var o = Skirmish.OpenBattle(f, (uint)_rnd.Next(1, 1 << 30), 7000); o.Rule = Rule.Meet; o.Hour = _rnd.Next(3) switch { 0 => 6, 1 => 18.6f, _ => 12 }; o.Minutes = 30; _bMap = f.MapId; _cover.Texture = null; _bA = 0; _backQ = new Match { O = o, Me = -1, Title = f.Name, Cols = o.Sides.Count > 2 ? BrawlPage.Pal.Take(o.Sides.Count).ToArray() : Match.Pair(ArmyPane.CssCol(db.Nat[o.Sides[0].Nation]), ArmyPane.CssCol(db.Nat[o.Sides[1].Nation])) };
    }
    // 镜头对准打得最近的一处
    void BackLook(bool cut)
    {
        _bT = 0; var s = Back.Stage; int best = -1; float bd = 1e9f; for (int i = 0; i < s.B.U.Length; i++) { ref var a = ref s.B.U[i]; if (a.N < 1 || a.State != UState.Ok || s.Units[i].Cls is Cls.Air or Cls.Art or Cls.Gen || i == _bLook) continue; for (int j = 0; j < s.B.U.Length; j++) { ref var b = ref s.B.U[j]; if (b.Fac == a.Fac || b.N < 1 || b.State != UState.Ok || s.Units[j].Cls == Cls.Air) continue; float d = M0.Hyp(a.X - b.X, a.Z - b.Z) * (.7f + .6f * (float)_rnd.NextDouble()); if (d < bd) { bd = d; best = i; } } }
        if (best < 0) return; _bLook = best; ref var u = ref s.B.U[best]; float r = MathF.Max(6, u.Hw), D = Math.Clamp(r * 1.5f + 6, 16, 42), yaw = u.Dir + .7f + 1.2f * (float)_rnd.NextDouble(); if (cut) Rig.Jump(u.X, u.Z, D * 1.4f, yaw, .12f); Rig.Go(u.X, u.Z, D, yaw, .07f + .08f * (float)_rnd.NextDouble());
    }

    // ---- 每帧 ----
    public override void _Process(double dt)
    {
        var w = GetWindow(); if (w.Size != _size || MathF.Abs(w.ContentScaleFactor - Look.Scale) > .001f) { _size = w.Size; if (Prefs.ApplyScale(w)) CallDeferred(nameof(Rebuild)); } Rig.Size = GetViewport().GetVisibleRect().Size; Rig.Cam.KeepAspect = Camera3D.KeepAspectEnum.Height;
        _fps.Visible = Prefs.Fps; _ft += dt; _fn++; if (_ft >= .5) { _fps.Text = "帧数 " + Txt.Digits((int)Math.Round(_fn / _ft)); _ft = 0; _fn = 0; } if (_say.Visible && (_sayT -= dt) <= 0) _say.Visible = false; for (int i = _drop.Count - 1; i >= 0; i--) if (_drop[i].Drop()) _drop.RemoveAt(i);
        if (State == St.Loading && Load != null) { if (_drop.Count == 0) Load.Step(14); _lb.Value = Load.P; _lt.Text = Load.What; if (_cover.Texture == null) _cover.Texture = Plans.Big(_match.O.Map.File, Skirmish.Wide(_match.O)); if (Load.Ready) Fight(); else if (Load.Err != null) { Say("这一仗没能打起来：" + Load.Err.Message, 8); _drop.Add(Load); Load = null; Leave(); } }
        else if (OnSea && StepSea(dt)) { } else if (Now is { } p) p.Frame(dt); else BackStep(dt);
    }
    void After(double dt) => Now?.After(dt);
    public override void _Notification(int what) { if (what == NotificationWMMouseExit && Only < 0) Mouse = new Vector2(-1, -1); if (what == NotificationApplicationFocusOut && Now != null && !Test && GetWindow().Mode == Window.ModeEnum.Minimized) Now.Pause(true); }
    // 鼠标位置自己记：GetMousePosition 问的是系统的真鼠标，注入输入的测试里会串。Only ≥ 0 时只认这个设备号
    public int Only = -1; public Vector2 Mouse = new(-1, -1);
    public override void _Input(InputEvent e)
    {
        if (Only >= 0 && e.Device != Only) return; if (e is InputEventMouse mm) Mouse = mm.Position;
        if (e is InputEventKey { Pressed: true, Echo: false } k) { if (k.Keycode == Key.Escape && _pops.Count > 0) { ClosePop(); GetViewport().SetInputAsHandled(); } else if (k.Keycode == Key.Escape && State is St.Skirmish or St.Brawl or St.Hist && k.Keycode == Key.Escape) { Menu(); GetViewport().SetInputAsHandled(); } else if (k.Keycode == Key.F11 || k.Keycode == Key.Enter && k.AltPressed) { Prefs.Window = Prefs.Window == 0 ? 1 : 0; Prefs.Save(); Prefs.ApplyWindow(GetWindow(), false); GetViewport().SetInputAsHandled(); } }
    }
    public override void _UnhandledInput(InputEvent e) { if (Now != null && State == St.Battle && _pops.Count == 0) Now.Input(e); }
    public void QualityChanged() { if (Now != null) Now.Requality(); else if (Back is { Ready: true }) { M.Stage = null; _drop.Add(Back); Back = null; _bA = 0; _bWait = .3; } }
}