using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 战报要的数字
public sealed class Report
{
    public sealed class Row { public int I, Rank, Team, Men0, Lost, Kills, Units, Routed, Veh, Air, Value; public string Name, Nation, Era; public Color C; public float Str, OutT = -1; public bool Me, Ally; public readonly List<float> Hist = []; }
    public string Head, Why, Map; public int State; public float T; public readonly List<Row> Rows = []; public readonly List<(string name, string kind, int kills, int lost)> Top = []; public float Step = 5; public bool Watch;   // State 1 胜 0 平 −1 败
}

public partial class Shell
{
    // ---- 设置 ----
    static readonly (int v, string t)[] Qs = [(0, "流畅"), (1, "均衡"), (2, "精细"), (3, "极致")], Win = [(0, "窗口"), (1, "无边框全屏"), (2, "独占全屏")], UiS = [(0, "自动"), (80, "80%"), (90, "90%"), (100, "100%"), (110, "110%"), (125, "125%"), (150, "150%"), (175, "175%"), (200, "200%")], Caps = [(0, "不限"), (60, "60"), (90, "90"), (120, "120"), (144, "144"), (165, "165"), (240, "240")];
    static readonly (float v, string t)[] Fars = [(0, "自动"), (.6f, "近"), (1, "标准"), (1.6f, "远"), (2.6f, "很远"), (4, "最远")], Rss = [(0, "自动"), (.5f, "50%"), (.67f, "67%"), (.77f, "77%"), (.88f, "88%"), (1, "100%")];
    public void Settings()
    {
        int lvl = Prefs.Quality; var body = Look.Col(14); var sc = body.Add(Look.Scroll()); sc.CustomMinimumSize = new Vector2(0, MathF.Min(Rig.Size.Y - 230, 620)); var v = sc.Add(Look.Col(7).Fill());
        void H(string t) { v.AddChild(Look.Gap(0, 4)); v.AddChild(Look.Text(t, 15, Look.Note, Look.Serif)); } void R(string n, Control c, string tip = null) { var r = v.Add(Look.Row(12)); var l = r.Add(Look.Text(n, 14)); l.CustomMinimumSize = new Vector2(130, 34); l.VerticalAlignment = VerticalAlignment.Center; c.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; r.AddChild(c); if (tip != null) { var t = r.Add(Look.Text(tip, 12, Look.Dim, null, true)); t.VerticalAlignment = VerticalAlignment.Center; t.SizeFlagsVertical = Control.SizeFlags.Fill; } }
        void Go(bool win) { Prefs.Save(); if (win) Prefs.ApplyWindow(GetWindow(), false); else if (Play != null) { Prefs.ApplyView(GetViewport(), Play.S.Q); Play.PaceReset(); } } Control Sw(bool on, Action<bool> set) { var b = new CheckButton { ButtonPressed = on, FocusMode = Control.FocusModeEnum.None }; b.Toggled += q => set(q); return b; }
        Control Sl(float x, float a, float b, Func<float, string> f, Action<float> set) { var r = Look.Row(12); var s = r.Add(new HSlider { MinValue = a, MaxValue = b, Step = .01, Value = x, CustomMinimumSize = new Vector2(230, 24), FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }); var l = r.Add(Look.Text(f(x), 13, Look.Dim)); l.CustomMinimumSize = new Vector2(52, 0); s.ValueChanged += q => { l.Text = f((float)q); set((float)q); }; s.DragEnded += _ => Prefs.Save(); return r; } string Pc(float x) => $"{x * 100:0}%";
        H("画面"); R("画质", Look.Seg<int>(Qs, Prefs.Quality, q => { Prefs.Quality = q; Prefs.Save(); }), "关掉这个窗口后生效；战斗里会停几秒重新布置"); R("细节距离", Look.Seg<float>(Fars, Prefs.Far, q => { Prefs.Far = q; Go(false); }), "自动：帧数不够就缩短，宽裕就放远"); R("分辨率比例", Look.Seg<float>(Rss, Prefs.Res, q => { Prefs.Res = q; Go(false); }), "只管战场画面，文字始终清楚"); R("显示方式", Look.Seg<int>(Win, Prefs.Window, q => { Prefs.Window = q; Go(true); }), "F11 也能切换"); R("垂直同步", Sw(Prefs.Vsync, q => { Prefs.Vsync = q; Go(true); }), "画面不撕裂；关掉能看到真正的最高帧数"); R("帧数上限", Look.Pick(Caps, Prefs.FpsCap, q => { Prefs.FpsCap = q; Go(true); }));
        H("界面"); R("界面大小", Look.Pick(UiS, Prefs.UiScale, q => { Prefs.UiScale = q; Prefs.Save(); ClosePop(); if (Prefs.ApplyScale(GetWindow())) Rebuild(); CallDeferred(nameof(Settings)); }), $"自动按屏幕挑，现在是 {Look.Scale * 100:0}%"); R("显示帧数", Sw(Prefs.Fps, q => { Prefs.Fps = q; Prefs.Save(); }), "左上角"); R("部队旗标", Sw(Prefs.Banners, q => { Prefs.Banners = q; Prefs.Save(); }), "部队头顶的人数和士气"); R("主菜单背景", Sw(Prefs.Backdrop, q => { Prefs.Backdrop = q; Prefs.Save(); }), "菜单后面放一场电脑自己打的仗");
        H("镜头"); R("鼠标推边移动", Sw(Prefs.Edge, q => { Prefs.Edge = q; Prefs.Save(); }), "鼠标顶到屏幕边上，镜头往那边走"); R("移动快慢", Sl(Prefs.PanSpeed, .4f, 2.5f, Pc, q => Prefs.PanSpeed = q)); R("转动快慢", Sl(Prefs.RotSpeed, .4f, 2.5f, Pc, q => Prefs.RotSpeed = q));
        H("声音"); R("总音量", Sl(Prefs.Vol, 0, 1, Pc, q => { Prefs.Vol = q; Prefs.ApplyVolume(); })); R("战场声", Sl(Prefs.VolSfx, 0, 1, Pc, q => { Prefs.VolSfx = q; Prefs.ApplyVolume(); })); R("音乐", Sl(Prefs.VolMus, 0, 1, Pc, q => { Prefs.VolMus = q; Prefs.ApplyVolume(); }));
        var f = body.Add(Look.Row(10)); if (Play != null) { f.AddChild(Look.Push("退出这场战斗", () => { while (HasPop) ClosePop(); Leave(); })); f.AddChild(Look.Push("回主菜单", () => { while (HasPop) ClosePop(); Leave(true); })); } f.AddChild(Look.Push()); f.AddChild(Look.Push("怎么操作", () => { ClosePop(); Help(); })); f.AddChild(Look.Push("好了", ClosePop));
        bool run = Play is { Paused: false }; if (run) Play.Pause(true); Pop("设置", body, 760, 0, () => { Prefs.Save(); if (lvl != Prefs.Quality) QualityChanged(); if (run) Play?.Pause(false); });
    }

    // ---- 怎么操作 ----
    static readonly (string, string)[] Keys = [("左键", "选部队；按住拖动框选；Shift 或 Ctrl 点是加选、减选；双击选同类"), ("右键", "点地面行军，点敌人交战，点农庄、房子进驻；近现代的步兵点有敌人的房子就冲进去夺"), ("右键拖动", "画出战线的宽度和朝向，松手就照着排开；拖的时候能看到每队落在哪"), ("鼠标停住", "停在敌人身上看打不打得着、是正面还是侧翼；停在地上看好不好走、有没有掩体"), ("滚轮、中键", "远近；按住中键拖动是转动，一直往上推能抬头看天"), ("W A S D 或方向键", "移动镜头，按住 Shift 更快；鼠标顶到屏幕边上也行"), ("Q E", "转镜头"), ("Y", "镜头跟着选中的部队走，再按一次松开"), ("空格", "暂停，暂停中照样下令；部署时是开战"), ("＋ －", "快慢：1 倍、2 倍、4 倍"), ("Tab", "下一支部队；Shift 加 Tab 上一支"), ("Ctrl A", "全选"), ("Ctrl 加数字", "把选中的编成一队；Shift 加数字选回来，连按两下镜头过去"), ("Esc", "一层一层退：先取消正在瞄准的命令，再松开跟随，再取消选中"), ("F11", "全屏")];
    static readonly (string, string)[] KeysA = [("1 2 3", "横队、纵队、方阵"), ("R", "跑步，再按一次换回走"), ("X", "停止"), ("F", "自由射击，关掉就不开火"), ("V", "齐射"), ("C", "冲锋：附近有敌人就冲过去，没有就点一个目标"), ("G", "进驻最近的农庄"), ("B", "炮击地面：点一片地方，按住拖动改大小；点房子就专打它")];
    static readonly (string, string)[] KeysB = [("1 2 3 4", "自行掩护、蹲下、趴下、站立"), ("R", "突进，再按一次换成端枪行进、边走边打"), ("X", "停下"), ("F", "自由开火"), ("C", "冲锋"), ("G", "守哪一层：整栋、只守楼上、只守底层"), ("B", "轰击一片地方或一座房子"), ("T", "叫飞机：选中待命的一架，再点目标；按住拖动定进场方向"), ("V", "战斗机在对地攻击和空优巡逻之间切换"), ("Z U", "上车登机、下车；右键点自己的运兵车也能上"), ("L J", "直升机起飞降落、返航补弹")];
    public void Help()
    {
        var sc = Look.Scroll(); sc.CustomMinimumSize = new Vector2(0, MathF.Min(Rig.Size.Y - 170, 700)); var v = sc.Add(Look.Margin(0, 0, 12, 0).Fill()).Add(Look.Col(6)); void T(string h, (string, string)[] L) { v.AddChild(Look.Text(h, 16, Look.Note, Look.Serif)); var g = v.Add(new GridContainer { Columns = 2 }); g.AddThemeConstantOverride("h_separation", 14); g.AddThemeConstantOverride("v_separation", 5); foreach (var (a, b) in L) { var k = g.Add(Look.Text(a, 13, Look.Ink, Look.Bold)); k.CustomMinimumSize = new Vector2(150, 0); k.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; g.AddChild(Look.Text(b, 13, Look.Body, null, true)); } v.AddChild(Look.Gap(0, 6)); } void P(string h, string t) { v.AddChild(Look.Text(h, 16, Look.Note, Look.Serif)); v.AddChild(Look.Text(t, 13, Look.Body, null, true)); v.AddChild(Look.Gap(0, 6)); }
        T("通用", Keys); T("排队列打仗的年代（青铜时代到帝国黄昏）", KeysA); T("一个班一个班打的年代（两次世界大战和冷战）", KeysB); v.AddChild(Look.Text("两种部队混着选的时候，数字键给每支部队下它自己那一套里对应的命令。", 13, Look.Dim, null, true)); v.AddChild(Look.Gap(0, 6));
        P("部署", "进场先部署。在自己那块白框里：右键点哪放哪，右键拖动画战线，按住左键拖一支部队的旗标或脚下的圈也能直接挪；队形按钮立刻生效。摆乱了点“恢复布阵”。摆好按空格开战。"); P("怎么打", "横队火力最大，纵队走得快、冲得狠但怕炮，方阵骑兵冲不动却是火炮的活靶子。步兵站稳才能开火，停下来等队形整好。士气比人数先垮：侧翼、背后挨打掉得最快，将军在旁边会稳住。骑兵冲完一次就累了，拉回来歇一歇再用。"); P("大乱斗", "二到八方，每方自己挑国家和年代，可以重复，也能结盟。不同年代的部队按真实的兵器和护甲对打，不分高低。只剩一家（一队）就赢；中间的要点被一家占住一分半钟也算赢；时间到了比谁剩得多。"); P("地面上的标记", "奶白色的圈和框是选中的部队；白色弧线是射程，红的那段被自己人挡着，暗的那段看不见；橙框是正在打的敌人；虚线是走的路；灰框是敌人最后被看见的地方。小圆点是每个人会躲的位子，绿的最牢靠。");
        var w = Look.Col(8); w.AddChild(sc); var b2 = w.Add(Look.Row(8)); b2.AddChild(Look.Push("重看新手引导", () => { Prefs.Coach = Prefs.CoachW = true; Prefs.Save(); Play?.StartCoach(); ClosePop(); Say("下一场从头讲起"); })); Pop("怎么操作", w, 820);
    }

    // ---- 战报 ----
    void Result(Report r)
    {
        Dim(0); var s = new ColorRect { Color = new Color(.063f, .059f, .047f, .74f), MouseFilter = Control.MouseFilterEnum.Stop }; var c = s.Add(new CenterContainer()).Full(); var v = c.Add(Look.Col(10)); float H = Rig.Size.Y; v.AddChild(Mid(Look.Text(r.Head, H < 760 ? 64 : 92, r.State > 0 ? new Color("f7f2e4") : r.State < 0 ? new Color("e3a596") : Look.Ink, Look.Black))); v.AddChild(Mid(Look.Text(r.Why, 18, Look.Ink))); v.AddChild(Mid(Look.Text($"{r.Map}　用时 {Txt.Sec(r.T)}", 14, Look.Dim))); v.AddChild(Look.Gap(0, 6));
        bool many = r.Rows.Count > 2; var tb = v.Add(Look.Panel(Look.Deep, 18, 12, 18, 14)).Add(new GridContainer()); var cols = new List<(string h, Func<Report.Row, string> f)> { ("名次", q => q.Rank.ToString()), ("", q => q.Name), ("投入", q => Look.Num(q.Men0) + " 人"), ("死伤", q => Look.Num(q.Lost)), ("打倒敌人", q => Look.Num(q.Kills)), ("溃散", q => $"{q.Routed} / {q.Units} 支"), ("损失价值", q => Look.Num(q.Value)) }; if (!many) cols.RemoveAt(0); if (r.Rows.Any(q => q.Veh > 0)) cols.Add(("战车", q => q.Veh.ToString())); if (r.Rows.Any(q => q.Air > 0)) cols.Add(("飞机", q => q.Air.ToString())); cols.Add(("剩下", q => $"{MathF.Max(0, q.Str) * 100:0}%")); if (many) cols.Add(("", q => q.OutT >= 0 ? Txt.Sec(q.OutT) + " 出局" : "撑到最后"));
        tb.Columns = cols.Count; tb.AddThemeConstantOverride("h_separation", 24); tb.AddThemeConstantOverride("v_separation", many ? 6 : 10); foreach (var (h, _) in cols) { var l = tb.Add(Look.Text(h, 12, Look.Dim)); l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; } foreach (var q in r.Rows) foreach (var (h, f) in cols) { if (h == "" && f(q) == q.Name) { var n = tb.Add(Look.Row(8)); n.AddChild(new ColorRect { Color = q.C, CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }); var l = n.Add(Look.Text(q.Name + (q.Me ? "（你）" : q.Ally ? "（盟军）" : ""), 16, q.C.Lerp(Colors.White, .5f), Look.Serif)); l.TooltipText = q.Era; n.AddChild(Look.Text(q.Era, 12, Look.Dim)); } else { var l = tb.Add(Look.Text(f(q), h == "名次" ? 18 : 15, q.OutT >= 0 && many ? Look.Dim : Look.Ink, h == "名次" ? Look.Serif : null)); l.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; } }
        var row = v.Add(Look.Row(12)); var ch = row.Add(Look.Panel(Look.Deep, 14, 10, 14, 10).Fill()).Add(Look.Col(4)); ch.AddChild(Look.Text("兵力变化", 13, Look.Dim)); ch.Add(new Chart { R = r }).Min(420, H < 760 ? 110 : 160); if (r.Top.Count > 0) { var t = row.Add(Look.Panel(Look.Deep, 14, 10, 18, 10)).Add(Look.Col(5)); t.AddChild(Look.Text("战果最多", 13, Look.Dim)); foreach (var q in r.Top) { var l = t.Add(Look.Row(10)); var n = l.Add(Look.Text(q.name, 15)); n.CustomMinimumSize = new Vector2(170, 0); l.AddChild(Look.Text($"打倒 {q.kills}，自己倒下 {q.lost}", 13, Look.Body)); } }
        v.AddChild(Look.Gap(0, 6)); var bs = v.Add(Look.Row(10)); bs.Alignment = BoxContainer.AlignmentMode.Center; bs.AddChild(Look.Push("再战一次", Again, "Go")); foreach (var b in new[] { Look.Push("调整两军", () => Leave()), Look.Push("看看战场", () => { State = St.Battle; Play.Gaze(true); s.Visible = false; }), Look.Push("主菜单", () => Leave(true)) }) { b.CustomMinimumSize = new Vector2(116, 0); bs.AddChild(b); } if (many) ((Button)bs.GetChild(1)).Text = "调整各方";
        _over?.QueueFree(); _over = s; s.Theme = Look.Theme; State = St.Result; Root.AddChild(s.Full()); Root.MoveChild(s, Screen.GetIndex() + 1); Play?.Hud?.Rebuild();
    }
    ColorRect _over; public void BackToReport() { if (_over != null) { _over.Visible = true; State = St.Result; Play?.Hud?.Rebuild(); } } public void DropReport() { _over?.QueueFree(); _over = null; }

    // 各方兵力随时间的折线。线画在自己的颜色里，末端写名字；出局的画到出局为止，点个圆点
    sealed partial class Chart : Control
    {
        public Report R; public Chart() { MouseFilter = MouseFilterEnum.Ignore; } public override void _Draw()
        {
            const float L = 42; float w = Size.X - 74 - L, h = Size.Y - 18; for (int i = 0; i <= 2; i++) { float y = 4 + h * i / 2; DrawLine(new Vector2(L, y), new Vector2(L + w, y), new Color(1, 1, 1, .10f)); DrawString(Look.Sans, new Vector2(0, y + 4), $"{100 - i * 50}%", HorizontalAlignment.Right, L - 6, 11, Look.Dim); } float end = MathF.Max(1, R.T); var ys = new List<float>();
            foreach (var q in R.Rows.OrderByDescending(q => q.Str)) { int n = q.Hist.Count; bool gone = R.Rows.Count > 2 && q.OutT >= 0; if (gone) n = Math.Min(n, (int)(q.OutT / R.Step) + 2); if (n < 2) continue; var p = new Vector2[n]; for (int i = 0; i < n; i++) p[i] = new Vector2(L + MathF.Min(1, i * R.Step / end) * w, 4 + h * (1 - Math.Clamp(q.Hist[i], 0, 1))); var c = q.C.Lerp(Colors.White, .25f); DrawPolyline(p, c, q.Me ? 3 : 2, true); if (gone) { DrawCircle(p[^1], 3, c); continue; } float y = p[^1].Y; while (ys.Any(o => MathF.Abs(o - y) < 13) && y < h + 10) y += 4; ys.Add(y); DrawString(Look.Sans, new Vector2(p[^1].X + 6, y + 4), Txt.Short(q.Nation), HorizontalAlignment.Left, 68, 12, c); }
            DrawString(Look.Sans, new Vector2(L, Size.Y), "0:00", HorizontalAlignment.Left, -1, 11, Look.Dim); DrawString(Look.Sans, new Vector2(L + w - 30, Size.Y), Txt.Sec(R.T), HorizontalAlignment.Left, -1, 11, Look.Dim);
        }
    }
}