using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Era.Ui.Sea;
using Godot;

namespace Era.Ui;

// 海战的“怎么操作”和战报
public partial class Shell
{
    // ---- 怎么操作 ---- o 是配置页上现在的设置：按这一仗会有的船写说明；战斗里直接看场上的船
    public void SeaHelp(SeaSkirmish.Options o)
    {
        var w = Look.Col(8); var h = w.Add(new SeaHelpBody(SeaPlay?.S.Ships, SeaPlay != null ? SeaPlay.S.Host.Battle.Fac.Length > 2 || SeaPlay.S.Host.Battle.Fac.Select(f => f.Era).Distinct().Count() > 1 : false, o)); h.CustomMinimumSize = new Vector2(0, MathF.Min(Rig.Size.Y - 170, 720));
        var b = w.Add(Look.Row(8)); b.AddChild(Look.Push("重看引导", () => { Prefs.CoachS = true; Prefs.Save(); ClosePop(); if (SeaPlay != null) SeaPlay.StartCoach(true); else Say("下一场海战从头讲起"); })); Pop("海战怎么操作", w, 860);
    }

    // ---- 战报 ----
    public void SeaFinish(SeaReport r)
    {
        Dim(0); var s = new ColorRect { Color = new Color(.063f, .059f, .047f, .80f), MouseFilter = Control.MouseFilterEnum.Stop }; s.Add(new SeaReportView(this, r)).Full(); _over?.QueueFree(); _over = s; s.Theme = Look.Theme; State = St.Result; Root.AddChild(s.Full()); Root.MoveChild(s, Screen.GetIndex() + 1); SeaPlay?.Hud?.Rebuild();
    }
    public void SeaGaze() { State = St.Battle; SeaPlay.Gaze(true); _over.Visible = false; }
    // 名仗：换一边再打
    public void SeaFlip() { var c = _sq?.Meet; if (c == null || c.Scene == "") return; c.Me = 1 - c.Me; c.Nat = [c.Nat[1], c.Nat[0]]; Prefs.SaveLast("sea_meet", c); BeginSea(SeaMatch.Of(c, _sq.O.Seed * 7 + 13)); }
}

// 说明的正文：按键表总在；按船说的那几节折起来，点标题打开。配置页上要先把船建出来，在后台做
public partial class SeaHelpBody : ScrollContainer
{
    readonly VBoxContainer _v; Task<List<(string sec, List<(string t, string s)> p)>> _t; Label _wait;
    public SeaHelpBody(SeaShip[] ships, bool many, SeaSkirmish.Options o)
    {
        HorizontalScrollMode = ScrollMode.Disabled; SizeFlagsVertical = SizeFlags.ExpandFill; _v = this.Add(Look.Margin(0, 0, 12, 0).Fill()).Add(Look.Col(6)); if (ships != null) Secs(SeaHow.Help(ships, many)); else if (o != null) { _wait = _v.Add(Look.Text("正在看这一仗有哪些船", 13, Look.Dim)); _t = Task.Run(() => { var b = new SeaBattle(SeaSkirmish.Build(o)); return SeaHow.Help(b.Ships, b.Fac.Length > 2 || b.Fac.Select(f => f.Era).Distinct().Count() > 1); }); } else Secs(SeaHow.Help([], false));
        Table("鼠标和键盘", SeaHow.Keys, true); Table("命令", SeaHow.Orders, true); Table("选中机群时", SeaHow.Wings, true); _v.AddChild(Look.Text(SeaHow.Differ, 13, Look.Dim, null, true)); _v.AddChild(Look.Gap(0, 4));
        Text("海上的标记", "白色椭圆是选中的船；白线是要去的地方，红线是要打的船；船边的扇面是炮打得到的地方，里面那圈是打得准的距离，炮装得越满越亮；虚线圈是导弹的射程。脚下有橙圈的敌舰，选中的船现在就打得着。小三角标着水里的鱼雷和天上的导弹，颜色是谁放的。灰色小牌和虚线圈是没亲眼看见、只有消息的敌舰，圈有多大误差就有多大；牌子前头的记号是消息从哪来的，小地图上也一样：方块是刚才看见过，三角是飞机报的，菱形是雷达，圆圈是听音，叉是截到的电波，十字是友舰报的。");
        Text("怎么算赢", "一边没有能打的船就输。时间到了比剩下的战力，剩得多的赢；三家以上按剩下的排名次。逃出战场的船不算沉，但也算折了一部分家底。");
    }
    int _at; void Put(Control c) { _v.AddChild(c); if (_at >= 0 && _wait != null) { _v.MoveChild(c, _at++); } }
    void Secs(List<(string sec, List<(string t, string s)> p)> L) { bool first = true; foreach (var (sec, p) in L) { var box = Look.Col(5); foreach (var (t, s) in p) { var r = box.Add(Look.Rich(0, 13)); r.SizeFlagsHorizontal = SizeFlags.ExpandFill; r.Text = $"[b][color={Look.Hex(Look.Ink)}]{t}[/color][/b]　[color={Look.Hex(Look.Body)}]{s}[/color]"; } Put(Fold(sec, box, first)); first = false; } }
    void Table(string h, (string k, string v)[] L, bool open) { var g = new GridContainer { Columns = 2 }; g.AddThemeConstantOverride("h_separation", 14); g.AddThemeConstantOverride("v_separation", 5); foreach (var (a, b) in L) { var k = g.Add(Look.Text(a, 13, Look.Ink, Look.Bold, true)); k.CustomMinimumSize = new Vector2(170, 0); k.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; k.SizeFlagsVertical = SizeFlags.ShrinkBegin; g.AddChild(Look.Text(b, 13, Look.Body, null, true).Fill()); } _v.AddChild(Fold(h, g, open)); }
    void Text(string h, string t) => _v.AddChild(Fold(h, Look.Text(t, 13, Look.Body, null, true), true));
    static Control Fold(string h, Control body, bool open) { var v = Look.Col(5); var b = v.Add(new Button { ThemeTypeVariation = "Bare", FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, Text = (open ? "▾ " : "▸ ") + h }); b.AddThemeFontOverride("font", Look.Serif); b.AddThemeFontSizeOverride("font_size", 16); b.AddThemeColorOverride("font_color", Look.Note); body.Visible = open; b.Pressed += () => { body.Visible = !body.Visible; b.Text = (body.Visible ? "▾ " : "▸ ") + h; }; var m = v.Add(Look.Margin(12, 0, 0, 6)); m.AddChild(body.Fill()); body.VisibilityChanged += () => m.Visible = body.Visible; m.Visible = open; return v; }
    public override void _Process(double dt) { if (_t is not { IsCompleted: true } t) return; _t = null; if (t.IsFaulted) { GD.PushWarning("说明里按船说的那几节没写出来：" + t.Exception!.GetBaseException()); _wait.Text = "这一仗现在的配置打不起来，只列按键"; return; } Secs(t.Result); _wait.QueueFree(); _wait = null; }
}

// 战报：标题、评语、每方一行的总表、战力折线、每条船的下场
public partial class SeaReportView : MarginContainer
{
    readonly Shell _sh; readonly SeaReport R; readonly bool _low; VBoxContainer _det; readonly List<(Button b, int i)> _tabs = []; Color Col(SeaReport.Side q) => new(q.R, q.G, q.B);
    public SeaReportView(Shell sh, SeaReport r)
    {
        _sh = sh; R = r; float W = sh.Rig.Size.X, H = sh.Rig.Size.Y; _low = H < 860; MouseFilter = MouseFilterEnum.Ignore; float side = MathF.Max(24, (W - 1560) / 2); foreach (var (k, v0) in new[] { ("margin_left", side), ("margin_right", side), ("margin_top", _low ? 8f : 22), ("margin_bottom", 14f) }) AddThemeConstantOverride(k, (int)v0); var v = this.Add(Look.Col(_low ? 5 : 9)); int state = State();
        v.AddChild(Mid(Look.Text(r.Head, _low ? 40 : 64, state > 0 ? new Color("f7f2e4") : state < 0 ? new Color("e3a596") : Look.Ink, Look.Black))); var sub = Mid(Look.Text(r.Sub, 17, Look.Ink, null, true)); v.AddChild(sub); v.AddChild(Mid(Look.Text(SeaTxt.List([r.Map, SeaTxt.Clock(r.Hour, r.T) + " 收兵", "打了 " + SeaTxt.Mins(r.T), r.Sub.Contains(r.Why) ? "" : r.Why], "　"), 13, Look.Dim)));
        var top = v.Add(Look.Row(12)); var tb = top.Add(Look.Panel(Look.Deep, 16, 8, 16, 10)); tb.SizeFlagsVertical = SizeFlags.ShrinkBegin; tb.Fill(); tb.SizeFlagsStretchRatio = 1.7f; tb.AddChild(Total()); var ch = top.Add(Look.Panel(Look.Deep, 14, 8, 16, 8)); ch.Fill(); var cv = ch.Add(Look.Col(4)); cv.AddChild(Look.Text("战力变化　受伤也算", 13, Look.Dim)); cv.Add(new Curve { R = r, C = Col }).Min(300, _low ? 96 : 132).Fill(true, true);
        _det = v.Add(Look.Col(6)); _det.Fill(true, true); Detail();
        var bs = v.Add(Look.Row(10)); bs.Alignment = BoxContainer.AlignmentMode.Center; bs.AddChild(Look.Push("再战一次", sh.Again, "Go")); if (r.Scene != "") bs.AddChild(Look.Push("换一方指挥", sh.SeaFlip)); bs.AddChild(Look.Push(r.Sides.Length > 2 ? "调整各方" : "调整两军", () => sh.Leave())); bs.AddChild(Look.Push("看看战场", sh.SeaGaze)); bs.AddChild(Look.Push("主菜单", () => sh.Leave(true))); foreach (Button b in bs.GetChildren()) b.CustomMinimumSize = new Vector2(116, 0);
    }
    int State() { if (R.Watch) return 0; if (R.Head is "你赢了" or "大获全胜" or "胜利" or "小胜" or "虽败犹荣") return 1; return R.Head is "未分胜负" ? 0 : -1; }
    static Label Mid(Label l) { l.HorizontalAlignment = HorizontalAlignment.Center; return l; }
    static string Hit(int shot, int hit) => shot == 0 ? "—" : $"{SeaTxt.Num(shot)} 中 {SeaTxt.Num(hit)}";
    string Era(string k) => GameDb.Get.Era.TryGetValue(k, out var e) ? e.Name : k;
    // 每方一行；几方结成一队的，队名单独一行写合计的名次
    Control Total()
    {
        bool many = R.Teams > 2, ally = R.Sides.GroupBy(q => q.Team).Any(g => g.Count() > 1), small = R.Sides.Length > 4; var cols = new List<(string h, string tip, Func<SeaReport.Side, string> f)>(); void C(string h, Func<SeaReport.Side, string> f, string tip = "") => cols.Add((h, tip, f)); if (many || ally) C("名次", q => $"{q.Place}"); C("", null); C("出战", q => $"{q.Ships} 艘"); C("沉", q => $"{q.Sunk}"); C("被夺、降", q => $"{q.Taken}"); C("走脱", q => $"{q.Fled}"); C("还能打", q => $"{q.Fit}"); C("死伤被俘", q => $"{SeaTxt.Num(q.Dead)} / {SeaTxt.Num(q.Hurt)} / {SeaTxt.Num(q.Caught)}", "死亡和失踪 / 受伤 / 被俘");
        if (R.Sides.Any(q => q.Shots > 0)) C(R.Sides.All(q => q.Old) ? "箭和石弹" : "炮弹", q => Hit(q.Shots, q.Hits), "打出去多少，打中多少"); if (R.Sides.Any(q => q.Torps > 0)) C("鱼雷", q => Hit(q.Torps, q.TorpHits)); if (R.Sides.Any(q => q.Msls > 0)) C("导弹", q => Hit(q.Msls, q.MslHits)); C("折损", q => SeaTxt.Pct(q.Loss), "沉、降、被夺的造价占全队几成；走脱的算三成半"); if (many) C("撑了多久", q => q.OutT >= 0 ? SeaTxt.Mins(q.OutT) : "到最后");
        var g = new GridContainer { Columns = cols.Count }; g.AddThemeConstantOverride("h_separation", _low || cols.Count > 11 ? 12 : 18); g.AddThemeConstantOverride("v_separation", small ? 2 : 6); foreach (var (h, tip, _) in cols) { var l = g.Add(Look.Text(h, 12, Look.Dim)); l.SizeFlagsHorizontal = SizeFlags.ExpandFill; if (tip != "") { l.TooltipText = tip; l.MouseFilter = MouseFilterEnum.Pass; } }
        foreach (var q in R.Sides.OrderBy(q => q.Place).ThenBy(q => q.Team).ThenByDescending(q => q.Me)) foreach (var (h, _, f) in cols)
            {
                if (f == null) { var n = g.Add(Look.Row(7)); n.TooltipText = $"{q.Name}　{Era(q.Era)}" + (q.By != "" ? $"\n折在：{q.By}" : ""); n.MouseFilter = MouseFilterEnum.Pass; n.AddChild(new ColorRect { Color = Col(q), CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore }); var a = n.Add(Look.Text(q.Name + (q.Me ? "（你）" : q.Ally ? "（盟军）" : ""), small ? 14 : 16, Col(q).Lerp(Colors.White, .5f), Look.Serif)); a.ClipText = true; a.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; a.CustomMinimumSize = new Vector2(MathF.Min(190, Look.Serif.GetStringSize(a.Text, HorizontalAlignment.Left, -1, small ? 14 : 16).X + 2), 0); continue; }
                var l = g.Add(Look.Text(f(q), h == "名次" ? 17 : small ? 13 : 15, q.OutT >= 0 && many ? Look.Dim : Look.Ink, h == "名次" ? Look.Serif : null)); l.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            }
        return g;
    }
    // 两方左右各一栏；三方以上一次看一方，点名字换
    void Detail()
    {
        if (R.Sides.Length == 2) { var r = _det.Add(Look.Row(12)); r.Fill(true, true); foreach (var q in R.Sides.OrderByDescending(q => q.Me)) r.AddChild(Ships(q)); return; }
        var f = _det.Add(Look.Flow(4, 4)); var g = new ButtonGroup(); var box = _det.Add(Look.Col(0)); box.Fill(true, true); void Show_(SeaReport.Side q) { foreach (var c in box.GetChildren()) c.QueueFree(); box.AddChild(Ships(q)); } foreach (var q in R.Sides.OrderByDescending(q => q.Me).ThenBy(q => q.Place)) { var b = Look.Push(q.Name, () => Show_(q), "Pane", Era(q.Era)); b.ToggleMode = true; b.ButtonGroup = g; b.ButtonPressed = f.GetChildCount() == 0; f.AddChild(b); _tabs.Add((b, q.Fac)); }
        Show_(R.Sides.OrderByDescending(q => q.Me).ThenBy(q => q.Place).First());
    }
    Control Ships(SeaReport.Side q)
    {
        var p = Look.Panel(Look.Deep, 0, 0, 0, 0, Col(q), 5); p.Fill(true, true); var v = p.Add(Look.Col(0)); var h = v.Add(Look.Margin(12, 6, 14, 4)).Add(Look.Row(10)); var t = h.Add(Look.Text(q.Name, 16, Col(q).Lerp(Colors.White, .5f), Look.Serif)); t.ClipText = true; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; t.Fill(); h.AddChild(Look.Text($"失去 {q.Lost} 艘（沉 {q.Sunk}，被夺和降 {q.Taken}），走脱 {q.Fled} 艘", 13, Look.Body)); bool was = q.Rows.Any(r => r.Was != "");
        var sc = v.Add(Look.Scroll()); sc.Fill(true, true); var g = sc.Add(Look.Margin(12, 0, 12, 8).Fill()).Add(Look.Col(1).Fill());
        foreach (var r in q.Rows)
        {
            var row = g.Add(Look.Row(8)); row.MouseFilter = MouseFilterEnum.Pass; row.TooltipText = SeaTxt.List([r.Name + (r.N > 1 ? $" {r.N} 艘" : ""), r.Full, $"花 {SeaTxt.Num(r.Cost)}，{SeaTxt.Num(r.All)} 人", r.Note, r.Was != "" ? "史实：" + r.Was : ""], "\n"); row.AddChild(new TextureRect { Texture = Ico.Get(r.Icon, 18), CustomMinimumSize = new Vector2(18, 18), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SelfModulate = r.T == Tone.Good ? Look.Ink : Look.Dim, MouseFilter = MouseFilterEnum.Ignore });
            void L(string s, float w, int z, Color c, float grow = 0) { var l = row.Add(new SeaBox.Line(s, w, z, c)); l.SizeFlagsVertical = SizeFlags.ShrinkCenter; if (grow > 0) { l.SizeFlagsHorizontal = SizeFlags.ExpandFill; l.SizeFlagsStretchRatio = grow; } }
            L((r.Flag ? "★" : "") + r.Name + (r.N > 1 ? $" ×{r.N}" : ""), 96, 14, r.T == Tone.Good ? Look.Ink : Look.Body, 1f); L(r.Type, 60, 12, Look.Dim, 1.25f); L(r.Fate, 104, 13, r.T switch { Tone.Bad => Look.BadT, Tone.Warn => Look.Warn, Tone.Good => Look.Good, _ => Look.Note }); L(r.Lost > 0 ? $"折 {SeaTxt.Num(r.Lost)} 人" : "没有伤亡", 78, 12, Look.Dim); if (was) L(r.Was == "" ? "" : "史实 " + r.Was, 110, 12, Look.Note, .9f); L(r.Note, 60, 12, Look.Dim, 1.6f);
        }
        return p;
    }
    // 各方战力随时间的折线，画法同陆战战报
    sealed partial class Curve : Control
    {
        public SeaReport R; public Func<SeaReport.Side, Color> C; public Curve() { MouseFilter = MouseFilterEnum.Ignore; } public override void _Draw()
        {
            const float L = 40; float w = Size.X - 78 - L, h = Size.Y - 18; for (int i = 0; i <= 2; i++) { float y = 4 + (h - 4) * i / 2; DrawLine(new Vector2(L, y), new Vector2(L + w, y), new Color(1, 1, 1, .10f)); DrawString(Look.Sans, new Vector2(0, y + 4), $"{100 - i * 50}%", HorizontalAlignment.Right, L - 6, 11, Look.Dim); } float end = MathF.Max(1, R.T); var ys = new List<float>();
            foreach (var q in R.Sides.OrderByDescending(q => q.Str)) { int n = q.Curve.Length; bool gone = q.OutT >= 0 && R.Teams > 2; if (gone) n = Math.Min(n, (int)(q.OutT / SeaReport.Step) + 2); if (n < 2) continue; int st = Math.Max(1, n / 400); var p = new List<Vector2>(); for (int i = 0; i < n; i += st) p.Add(new Vector2(L + MathF.Min(1, i * SeaReport.Step / end) * w, 4 + (h - 4) * (1 - Math.Clamp(q.Curve[i], 0, 1)))); if (p.Count < 2) p.Add(p[0] + new Vector2(1, 0)); var c = C(q).Lerp(Colors.White, .25f); DrawPolyline(p.ToArray(), c, q.Me ? 3 : 2, true); if (gone) { DrawCircle(p[^1], 3, c); continue; } float y = p[^1].Y, dy = y < h * .6f ? 3 : -3; for (int k = 0; k < 60 && ys.Any(o => MathF.Abs(o - y) < 13); k++) y += dy; ys.Add(y); DrawString(Look.Sans, new Vector2(MathF.Min(p[^1].X + 6, L + w + 6), y + 4), SeaShop.Short(q.Nation, q.Era), HorizontalAlignment.Left, 70, 12, c); }
            DrawString(Look.Sans, new Vector2(L, Size.Y), "0:00", HorizontalAlignment.Left, -1, 11, Look.Dim); DrawString(Look.Sans, new Vector2(L + w - 34, Size.Y), Txt.Sec(R.T), HorizontalAlignment.Left, -1, 11, Look.Dim);
        }
    }
}
