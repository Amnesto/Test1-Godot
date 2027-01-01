using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.Ui;
using Era.Ui.Sea;
using Era.View;
using Era.View.Sea;
using Godot;

namespace Era.Dev;

// 海战界面自检：dev=SeaUiTest scene=life|meet|brawl|m0|pages|hud|input|air|missiles|flow out=目录 [tag=图名后缀] [side=…]
//   life 配置页 → 载入 → 停着下令 → 开打 → 换画质 → 退出，来回三趟，看有没有漏掉的节点；meet brawl pages 各页一张张拍；
//   hud 照 side= 开一场，拍各种选中时的界面，查面板有没有叠在一起、出了屏；input 鼠标键盘一样一样试；air 机库、起飞、巡逻、返航；flow 从主菜单走完一整圈；
//   ghost 只有消息的敌船：点那块牌子能追、能点名打导弹，真位置不漏，挤在一起时牌子不叠；cost 界面每帧花多少毫秒、提示和射界在模拟的间隙里花多少
// 鼠标键盘全是注入的事件，走的是和真人一样的路
public partial class SeaUiTest : Node, IDev
{
    Main M; Shell Sh; IEnumerator<float> _it; float _w; int _bad; string _out, _tag; Vector2 _m = new(800, 450); MouseButtonMask _mask; const int Dev = 77;
    // 要指挥那一组照着办的命令：替身不会，就只说一声
    void Mind(bool b, string t) { if (!b && P.S.Host.Battle.Sys.Mind.GetType() == typeof(StubMind)) GD.Print("    指挥那一组还没接上，没试：" + t); else Ok(b, t); }
    void Ok(bool b, string t) { GD.Print((b ? "对  " : "不对  ") + t); if (!b) _bad++; }
    void Pic(string n) => GetViewport().GetTexture().GetImage().SavePng($"{_out}/{n}{_tag}.png");
    public void Start(Main m)
    {
        M = m; _out = m.Arg("out", ProjectSettings.GlobalizePath("res://shots")); _tag = m.Arg("tag", ""); DirAccess.MakeDirRecursiveAbsolute(_out); if (m.Args.ContainsKey("scale")) Prefs.UiScale = (int)m.Num("scale", 0); Sh = new Shell { Only = Dev }; m.AddChild(Sh); Sh.Start(m); _it = Run(m.Arg("scene", "life")).GetEnumerator();
    }
    public void Frame(double dt) { if ((_w -= (float)dt) > 0) return; try { if (_it.MoveNext()) { _w = _it.Current; return; } } catch (Exception e) { GD.PushError(e.ToString()); _bad++; } GD.Print(_bad == 0 ? "海战界面自检通过" : $"海战界面自检有 {_bad} 处不对"); _w = 1e9f; GetTree().Quit(_bad > 0 ? 1 : 0); }

    // ---- 假手 ---- 真鼠标停在窗口上会捣乱：不是自己发的就吞掉
    public override void _Input(InputEvent e) { if (e.Device == Dev) return; GetViewport().SetInputAsHandled(); if (e is InputEventMouseMotion) Ev(new InputEventMouseMotion { Position = _m * Look.Scale, GlobalPosition = _m * Look.Scale, ButtonMask = _mask }); }
    static void Ev(InputEvent e) { e.Device = Dev; Input.ParseInputEvent(e); }
    void To(Vector2 p) { var q = p * Look.Scale; Ev(new InputEventMouseMotion { Position = q, GlobalPosition = q, Relative = q - _m * Look.Scale, ButtonMask = _mask }); _m = p; }
    void Bt(MouseButton b, bool down, bool shift = false) { var bit = b switch { MouseButton.Left => MouseButtonMask.Left, MouseButton.Right => MouseButtonMask.Right, _ => MouseButtonMask.Middle }; _mask = down ? _mask | bit : _mask & ~bit; var q = _m * Look.Scale; Ev(new InputEventMouseButton { Position = q, GlobalPosition = q, ButtonIndex = b, Pressed = down, ButtonMask = _mask, ShiftPressed = shift, Factor = 1 }); }
    static void Ky(Key k, bool ctrl = false, bool shift = false) { foreach (var d in new[] { true, false }) Ev(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d, CtrlPressed = ctrl, ShiftPressed = shift }); }
    void Wheel(int n) { for (int i = 0; i < Math.Abs(n); i++) Ev(new InputEventMouseButton { Position = _m * Look.Scale, GlobalPosition = _m * Look.Scale, ButtonIndex = n < 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Factor = 1 }); }
    IEnumerable<float> Tap(Vector2 p, MouseButton b = MouseButton.Left, bool shift = false) { To(p); yield return .05f; Bt(b, true, shift); yield return .03f; Bt(b, false, shift); yield return .08f; }
    IEnumerable<float> Twice(Vector2 p) { To(p); yield return .05f; for (int i = 0; i < 2; i++) { Bt(MouseButton.Left, true); yield return .02f; Bt(MouseButton.Left, false); yield return .04f; } yield return .1f; }
    IEnumerable<float> Drag(Vector2 a, Vector2 b, MouseButton k, bool drop = true) { To(a); yield return .05f; Bt(k, true); yield return .03f; for (int i = 1; i <= 8; i++) { To(a.Lerp(b, i / 8f)); yield return .02f; } yield return .12f; if (drop) { Bt(k, false); yield return .08f; } }
    static IEnumerable<Control> Walk(Node n) { foreach (var c in n.GetChildren()) { if (c is Control { Visible: false } || c.IsQueuedForDeletion()) continue; if (c is Control k) yield return k; foreach (var q in Walk(c)) yield return q; } }
    IEnumerable<T> All<T>() where T : Control => Walk(Sh.Root).OfType<T>();
    Control Find(string t) { var L = Walk(Sh.Root).ToList(); static Control Up(Control c) { Node p = c; while (p != null && p is not Button) p = p.GetParent(); return p as Control; } return L.LastOrDefault(c => c is Button b && b.Text == t) ?? L.LastOrDefault(c => c is SeaHud.OrdBtn o && o.Word == t) ?? L.LastOrDefault(c => c is Button b && b.Text.Contains(t)) ?? L.Where(c => c is Label l && l.Text == t).Select(Up).LastOrDefault(c => c != null) ?? L.LastOrDefault(c => c is Button b && b.TooltipText.StartsWith(t)); }
    static void Bring(Control c) { for (Node p = c.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(c); }
    IEnumerable<float> Push(string t) { var c = Find(t); Ok(c != null, "找到按钮 " + t); if (c == null) yield break; Bring(c); yield return .1f; foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; }

    // ---- 看版面 ---- 面板互相叠着、出了屏、字被截断都记下来
    void Neat(string at)
    {
        var z = new Rect2(Vector2.Zero, Sh.Rig.Size); if (Sh.SeaPlay is { Hud: { } h } && Sh.State == Shell.St.Battle) { var L = h.Panels().ToList(); for (int i = 0; i < L.Count; i++) { if (!z.Grow(.6f).Encloses(L[i].r)) Ok(false, $"{at}：{L[i].n} 出了屏 {L[i].r}"); for (int j = i + 1; j < L.Count; j++) if (L[i].r.Grow(-.6f).Intersects(L[j].r.Grow(-.6f))) Ok(false, $"{at}：{L[i].n} 和 {L[j].n} 叠着 {L[i].r} {L[j].r}"); } int c0 = h.Tags.Clash(); if (c0 > 0) Ok(false, $"{at}：{c0} 对牌子叠着"); }
        var cut = new List<string>(); foreach (var c in Walk(Sh.Root)) { if (!c.IsVisibleInTree()) continue; var r = c.GetGlobalRect(); bool sc = false; for (Node p = c.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer) sc = true; if (!sc && r.HasArea() && c is Button or Label && !z.Grow(1).Encloses(r)) Ok(false, $"{at}：“{(c is Button b0 ? b0.Text : ((Label)c).Text)}”出了屏 {r}"); if (c is Label { AutowrapMode: TextServer.AutowrapMode.Off } l && l.Text != "") { float w = l.GetThemeFont("font").GetMultilineStringSize(l.Text, HorizontalAlignment.Left, -1, l.GetThemeFontSize("font_size")).X; if (w > l.Size.X + 1.5f) cut.Add(l.Text); } else if (c is SeaBox.Line { Cut: true } sl) cut.Add(sl.S); else if (c is Button { ClipText: true } b && b.Text != "") { var sb = b.GetThemeStylebox("normal"); float w = b.GetThemeFont("font").GetStringSize(b.Text, HorizontalAlignment.Left, -1, b.GetThemeFontSize("font_size")).X; if (w + sb.GetMinimumSize().X > b.Size.X + 1.5f) cut.Add("[" + b.Text + "]"); } }
        if (cut.Count > 0) GD.Print($"    {at} 截短的字 {cut.Count}：{string.Join(" / ", cut.Distinct().Take(14))}");
    }
    void Look1(string n) { Neat(n); Pic(n); }

    // ---- 开一场 ----
    SeaMatch Mk(string side, int me = 0)
    {
        var o = new SeaSkirmish.Options { Map = M.Args.ContainsKey("map2") ? SeaDb.Get.Maps.First(m => m.Key == M.Arg("map2", "") || m.Name == M.Arg("map2", "")) : SeaOpt.Home(side.Split(',')[0].Split(':')[1].Split('=')[0]), Seed = (uint)M.Num("seed", 5), Minutes = 120, Hour = M.Num("hour", -1), Sep = M.Num("sep", 0), Sky = Enum.TryParse<Era.Sim.Sky>(M.Arg("sky", ""), true, out var k) ? k : null }; o.Sides.AddRange(SeaSkirmish.Parse(side)); for (int i = 0; i < o.Sides.Count; i++) o.Sides[i].Human = i == me; bool many = o.Sides.Count > 2; var N = SeaShop.Names([.. o.Sides.Select(s => (s.Nation, s.Era))]); for (int i = 0; i < o.Sides.Count; i++) o.Sides[i].Name = many ? N[i] : null;
        return new SeaMatch { O = o, Me = me, Title = many ? $"{o.Sides.Count} 方海上大乱斗" : $"{N[0]}对{N[1]}", When = o.Map.Name, Goal = "把对面的船打沉、俘获或者赶走", Brawl = many, Cols = many ? [.. o.Sides.Select((_, i) => BrawlPage.Pal[i])] : Match.Pair(SeaPane.Col(o.Sides[0].Nation), SeaPane.Col(o.Sides[1].Nation)) };
    }
    IEnumerable<float> Loaded() { for (int i = 0; i < 3000 && Sh.State == Shell.St.Loading; i++) yield return .02f; Ok(Sh.State == Shell.St.Battle && Sh.SeaPlay != null && Sh.Now == Sh.SeaPlay, "进了战场"); yield return .5f; }
    SeaPlay P => Sh.SeaPlay; Vector2 On(int i) { var t = P.S.At[i]; return P.Rig.Cam.UnprojectPosition(t * new Vector3(0, 6, 0)); }
    Vector2 Sea(float x, float z) => P.Rig.Cam.UnprojectPosition(new Vector3(x, 0, z));
    // 屏幕中部一块没有船、没有面板的海面
    Vector2 Bare() { var z = P.Rig.Size; for (int i = 0; i < 400; i++) { var p = new Vector2(z.X * (.32f + i % 20 * .02f), z.Y * (.40f + i / 20 * .015f)); if (P.Hud.Under(new Rect2(p - Vector2.One * 30, Vector2.One * 60))) continue; P.Hud.Tags.At(p, out int u, out int w); if (u >= 0 || w >= 0 || P.Rig.Hit(p, 26) >= 0 || !P.Rig.Pick(p, out _)) continue; return p; } return z * .5f; }
    int First(Func<ShipType, bool> f, bool mine = true) { foreach (var s in P.S.Ships) if (P.Mine(s.Id) == mine && P.Afloat(s.Id) && f(s.T)) return s.Id; return -1; }
    ref ShipSnap Of(int i) => ref P.S.B.S[i];

    IEnumerable<float> Run(string scene)
    {
        yield return .5f; var it = scene switch { "allies" => Allies(), "traf" => EditableTrafalgar(), "kitc6" or "kitc8" or "kitm0" => CityFleets(scene[3..]), "gp" or "rr" or "re" or "em" or "hm" or "lm" or "tyw" or "syw" or "nap" => CityFleets(scene), "m0" or "m2" => ModernSea(scene), "life" => Life(), "meet" => Meet(), "brawl" => Brawl(), "pages" => Pages(), "hud" => Hud(), "input" => Hands(), "air" => Fly(), "missiles" => Missiles(), "flow" => Flow(), "ghost" => Rumor(), "cost" => Cost(), _ => null }; if (it == null) { Ok(false, "没有这个场景 " + scene); yield break; } foreach (var x in it) yield return x;
    }

    // ---- 配置页 ----
    IEnumerable<float> EditableTrafalgar()
    {
        Prefs.SaveLast("sea_meet", new SeaMeet { Era = "nap", Scene = SeaOpt.Trafalgar, Nat = ["gb", "fr"] });
        Prefs.SaveLast("meet_at", new Shell.MeetAt { Sea = true });
        foreach (var x in Push("遭遇战")) yield return x;
        yield return 1.4f;
        SeaMeet Last() => Prefs.LoadLast<SeaMeet>("sea_meet");
        var c = Last();
        Ok(c.Scene == "" && SeaOpt.IsTrafalgar(c.MapDef) && c.Members(0).SequenceEqual(["gb", "gb"])
            && c.Members(1).SequenceEqual(["fr", "ep"]), "旧存档还原为两支英国舰队对法国、西班牙");
        Ok(Find("特拉法加海战") == null && Find("指挥法西舰队") == null && Find("换成当年的双方") != null, "没有固定舰队入口");
        var pane = All<SeaPane>().OrderBy(p => p.GlobalPosition.X).Last();
        IEnumerable<float> Click(Button b)
        {
            Bring(b);
            yield return .14f;
            foreach (var t in Tap(b.GetGlobalRect().GetCenter())) yield return t;
            yield return .25f;
        }
        var brit = All<SeaPane>().OrderBy(p => p.GlobalPosition.X).First();
        Button Tab(string label) => Walk(brit.Tools).OfType<Button>().Single(b => b.Text == label);
        var first = c.Army[0];
        foreach (var t in Click(Tab("英国 2"))) yield return t;
        foreach (var t in Click(Walk(brit).OfType<Button>().First(b => b.Text == "清空"))) yield return t;
        Ok(Last().At(0, 1).Army.Count == 0 && Last().Army[0].SequenceEqual(first)
            && Find("开战") is Button { Disabled: true }, "英国第二队清空后第一队不变");
        foreach (var t in Click(Walk(brit).OfType<Button>().First(b => b.Text == "＋" && !b.Disabled))) yield return t;
        var second = Last().At(0, 1).Army;
        foreach (var t in Click(Tab("英国 1 · 你"))) yield return t;
        Ok(second.Values.SequenceEqual([1]) && brit.S.Army.SequenceEqual(first), "两支英国舰队独立选船");
        foreach (var t in Click(Walk(pane.Tools).OfType<Button>().Single(b => b.Text == SeaShop.Short("ep", "nap")))) yield return t;
        Ok(pane.S.Nat == "ep" && pane.S.Army.Count > 0, "可以单独编辑西班牙舰队");
        Look1("s_traf");
        foreach (var t in Click(Walk(pane).OfType<Button>().First(b => b.Text == "清空"))) yield return t;
        Ok(Last().At(1, 1).Army.Count == 0 && Find("开战") is Button { Disabled: true }, "西班牙可以独立清空");
        foreach (var t in Click(Walk(pane).OfType<Button>().First(b => b.Text == "＋" && !b.Disabled))) yield return t;
        var chosen = Last().At(1, 1).Army;
        Ok(chosen.Count == 1 && chosen.Values.Single() == 1, "手选一支西班牙船队");
        foreach (var t in Push("换成当年的双方")) yield return t;
        yield return .3f;
        var v = All<SeaView>().Single();
        for (int i = 0; i < 200 && v.Busy; i++) yield return .05f;
        c = Last();
        Ok(c.At(1, 1).Army.SequenceEqual(chosen) && c.Army[0].SequenceEqual(first)
            && c.At(0, 1).Army.SequenceEqual(second) && Find("开战") is Button { Disabled: false },
            "重选国家按顺序保留两支英军及西班牙手选舰队");
        Ok(v.Now?.Set?.Fleets.Select(f => f.Name).Distinct().Count() == 4, "四支舰队预览标签各不相同");
        Look1("s_traf_ready");
        foreach (var t in Push("开战")) yield return t;
        foreach (var t in Loaded()) yield return t;
        if (P == null) yield break;
        var b = P.S.Host.Battle;
        Ok(!P.M.Scene && P.Me == 0 && b.Fac.Select(x => x.Nation).SequenceEqual(["gb", "gb", "fr", "ep"])
            && b.Fac.Select(x => x.Name).Distinct().Count() == 4 && !b.Foe(0, 1) && b.Foe(0, 2) && !b.Foe(2, 3)
            && P.S.Setup.Fleets[0].Ships.Count == SeaShop.Ships(first)
            && P.S.Setup.Fleets[1].Ships.Count == SeaShop.Ships(second)
            && P.S.Setup.Fleets[3].Ships.Count == SeaShop.Ships(chosen),
            "特拉法加按两队四方开战，编队和国别符合选购");
        if (P.Paused) Ky(Key.Space);
        yield return 1.5f;
        Ok(P.S.B.T > 0, "普通海战推进");
        Pic("s_traf_battle");
    }
    IEnumerable<float> Meet()
    {
        Pic("s_menu"); Ok(Find("海战") == null, "主菜单没有单独的海战按钮"); foreach (var x in Push("遭遇战")) yield return x; yield return 1; Ok(!Sh.OnSea && Sh.State == Shell.St.Skirmish, "头一回进遭遇战是陆战那一格"); Look1("s_meet_land"); string era0 = Prefs.LoadLast<SkirmishCfg>("skirmish").Era; foreach (var x in Push("海战")) yield return x; for (int i = 0; i < 100 && !Sh.OnSea; i++) yield return .1f; yield return 2.2f; Ok(Sh.OnSea && Sh.State == Shell.St.Skirmish, "换到海战那一格"); Ok(Prefs.LoadLast<SeaMeet>("sea_meet").Era == era0, "年代跟着过去"); Look1("s_meet"); { var b = All<Button>().FirstOrDefault(c => c.ThemeTypeVariation == "Bare" && c.TooltipText.Contains("点一下看介绍")); Ok(b != null, "有船型可以展开"); if (b != null) foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x; } yield return .3f; Look1("s_meet_open");
        foreach (var x in Push("特拉法加角")) yield return x;
        foreach (var x in Push("换成当年的双方")) yield return x;
        yield return 1.4f;
        Ok(Prefs.LoadLast<SeaMeet>("sea_meet").Total == 4, "特拉法加按两队各两支舰队配舰");
        Look1("s_meet_traf");
        foreach (var e in M.Arg("eras", "bz,dis,ww,w2,c8,m0").Split(',')) { foreach (var x in Push(GameDb.Get.Era[e].Name)) yield return x; yield return 1.8f; Look1("s_meet_" + e); }
        { var o = All<OptionButton>().FirstOrDefault(); if (o != null) { foreach (var x in Tap(o.GetGlobalRect().GetCenter())) yield return x; yield return .3f; Pic("s_meet_drop"); Ky(Key.Escape); yield return .2f; } }
    }
    int Rows() => All<Button>().Count(b => b.TooltipText == "去掉这一方");
    IEnumerable<float> Brawl()
    {
        foreach (var x in Push("大乱斗")) yield return x; yield return .8f; Ok(!Sh.OnSea && Sh.State == Shell.St.Brawl, "头一回进大乱斗是陆战那一格"); Pic("s_brawl_land"); foreach (var x in Push("海战")) yield return x; yield return 2; Ok(Sh.OnSea && Sh.State == Shell.St.Brawl, "换到海战那一格"); Ok(All<SeaPane>().Count() == 2, "默认一对一，两边都能配兵"); Look1("s_brawl2");
        foreach (var x in Push("2v2")) yield return x; yield return 1.6f; Ok(Rows() == 4, $"2v2 有四方（{Rows()}）"); Look1("s_brawl22"); foreach (var x in Push("8 方")) yield return x; yield return 2; Ok(Rows() == 8, $"八方（{Rows()}）"); Look1("s_brawl8"); foreach (var x in Push("4v4")) yield return x; yield return 1.8f; Ok(Rows() == 8, $"4v4 有八方（{Rows()}）"); Look1("s_brawl44");
        { var c = All<Button>().First(b => b.TooltipText.EndsWith("点一下换国家或年代")); foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .5f; Look1("s_nat"); foreach (var x in Push("全部年代")) yield return x; yield return .4f; Look1("s_nat_all"); Ky(Key.Escape); yield return .3f; { var c = All<Button>().First(b => b.TooltipText.StartsWith("看这一方")); foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .5f; Look1("s_army"); Ky(Key.Escape); yield return .3f;
        foreach (var x in Push("换海图")) yield return x; yield return 3; Look1("s_maps"); Ky(Key.Escape); yield return .3f; Ok(!Sh.HasPop, "Esc 关掉弹窗"); foreach (var x in Push("陆战")) yield return x; yield return 1; Ok(!Sh.OnSea && Sh.State == Shell.St.Brawl && Rows() == 8, $"换回陆战，还是八方（{Rows()}）"); foreach (var x in Push("海战")) yield return x; yield return 1; Ok(Sh.OnSea && Rows() == 8, "再换回来还是八方"); foreach (var x in Push("1v1")) yield return x; yield return .8f; Ok(All<SeaPane>().Count() == 2, "1v1 变回两栏"); foreach (var x in Push("返回")) yield return x; yield return .4f; Ok(Sh.State == Shell.St.Menu && !Sh.OnSea, "回到主菜单"); foreach (var x in Push("大乱斗")) yield return x; yield return .6f; Ok(Sh.OnSea, "记得上次在海战那一格");
    }
    // 设置、怎么操作、假战报
    IEnumerable<float> Pages()
    {
        Sh.SeaSetup(false); yield return 1; foreach (var x in Push("？")) yield return x; yield return 1.6f; Look1("s_help"); { var sc = All<SeaHelpBody>().First(); sc.ScrollVertical = 760; yield return .2f; Look1("s_help2"); sc.ScrollVertical = 1520; yield return .2f; Pic("s_help3"); } Ky(Key.Escape); yield return .3f; foreach (var (side, me, name) in new[] { ("fr:nap,gb:nap", 0, "s_rep2"), ("za:c8,zr:c8", 0, "s_rep_c8"), ("gb:nap,xb:w2,ro:rr,jn:dis,za:c8,eg:bz,fr:nap,xd:w2", 0, "s_rep8"), ("gb:nap/1,xb:w2/1,ro:rr/1,jn:dis/1,za:c8/2,eg:bz/2,fr:nap/2,xd:w2/2", 5, "s_rep44"), ("eg:bz,ht:bz", -1, "s_rep_watch") })
        {
            var q = Mk(side, me); SeaReport r = null; System.Threading.Tasks.Task.Run(() => { var b = q.Make(); while (b.T < 1500 && !b.Over) { b.Step(); if (b.Events.Count > 20000) b.Events.Clear(); } r = SeaReport.Of(b, me); }); for (int i = 0; i < 1500 && r == null; i++) yield return .02f; Ok(r != null, "算出战报"); if (r == null) yield break; Sh.DropReport(); Sh.SeaFinish(r); yield return .5f; Look1(name); if (name == "s_rep8") { var b = All<Button>().LastOrDefault(c => c.ToggleMode && !c.ButtonPressed && c.ThemeTypeVariation == "Pane"); if (b != null) { foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x; yield return .3f; Pic("s_rep8b"); } }
        }
        Sh.DropReport(); Sh.SeaSetup(false); yield return .5f; Sh.Settings(); yield return .4f; Look1("s_settings");
    }

    // ---- 战斗界面 ----
    IEnumerable<float> Hud()
    {
        string side = M.Arg("side", "fr:nap,gb:nap"); string t = M.Arg("name", "h"); int me = (int)M.Num("me", 0); Sh.BeginSea(Mk(side, me)); yield return .7f; Pic($"s_{t}_load"); foreach (var x in Loaded()) yield return x; yield return 2.2f; if (P.Obs) { Look1($"s_{t}_open"); P.Hud.Dirty(); foreach (var x in Tap(P.Rig.Size / 2)) yield return x; P.SetSpeed(20); yield return 4; Look1($"s_{t}_obs"); yield break; }
        int f = P.S.Host.Battle.Fac[me].Flag; Look1($"s_{t}_open"); P.Pick(f, false); P.Focus(f); yield return 1.4f; Look1($"s_{t}_one"); P.All(); { var o = P.S.At[f].Origin; P.Rig.Go(o.X, o.Z, MathF.Min(P.Rig.Max, 1500), P.S.Host.Battle.Fac[me].HomeDir, .5f); } yield return 1.8f; Look1($"s_{t}_all"); P.StartCoach(true); yield return .3f; Look1($"s_{t}_coach"); foreach (var x in Push("跳过引导")) yield return x;
        // 每种船型各选一条
        if (M.Num("types", 0) > 0) { int n = 0; foreach (var g in P.S.Ships.Where(s => s.Fac == me).GroupBy(s => s.T).Take((int)M.Num("types", 0))) { P.Pick(g.First().Id, false); P.Focus(g.First().Id); yield return 1.3f; Look1($"s_{t}_t{n++}"); } }
        if (P.Decks.Count > 0) { P.Clear(); int d = P.Decks[0]; foreach (var a in P.S.Ships[d].T.Air) { P.PickH(d, a.Role, false); break; } yield return 1.4f; Look1($"s_{t}_deck"); }
        P.All(); P.SetSpeed(M.Num("fast", 20)); yield return M.Num("run", 6); int foe = -1; float bd = 1e18f; foreach (var s in P.S.Ships) if (P.Enemy(s.Id) && P.S.Seen[s.Id] && P.Afloat(s.Id)) { float d = (P.S.At[s.Id].Origin - P.S.At[f].Origin).LengthSquared(); if (d < bd) { bd = d; foe = s.Id; } } Look1($"s_{t}_run"); P.Pause(true); yield return .4f;
        if (foe >= 0) { P.Pick(P.Mine(f) ? f : First(_ => true), false); P.Focus(foe); yield return 1.4f; To(On(foe)); yield return .8f; Look1($"s_{t}_foe"); Ok(P.Hov == foe || P.Hov >= 0, "指着敌舰出提示"); Ok(P.Info != null && P.Info.L.Count > 0, "提示有字"); foreach (var x in Tap(On(foe), MouseButton.Right)) yield return x; yield return .4f; Pic($"s_{t}_attack"); } else GD.Print("    这一场还没看见敌舰");
        { var o = P.S.At[f].Origin; P.All(); P.Rig.Go(o.X, o.Z, P.Rig.Max, P.S.Host.Battle.Fac[me].HomeDir, 1.1f); } yield return 2; Look1($"s_{t}_far"); P.Clear(); P.Hud.Dirty(); yield return .3f; Look1($"s_{t}_none");
    }

    // ---- 鼠标键盘一样一样试 ----
    IEnumerable<float> Hands()
    {
        Sh.BeginSea(Mk(M.Arg("side", "gb:nap=b74*6+bf*3,fr:nap"))); foreach (var x in Loaded()) yield return x; var R = P.Rig; var c = R.Size / 2; int n = P.S.Ships.Count(s => P.Mine(s.Id)), a = P.S.Host.Battle.Fac[0].Flag; yield return 1.5f; Ok(P.Paused && P.S.B.T == 0, "开场停着"); Ok(P.Groups.L.Count > 0 && P.Groups.L.Sum(g => g.Ids.Count) == n, $"开局编好 {P.Groups.L.Count} 队 {n} 条"); { var o = P.S.At[a].Origin; R.Jump(o.X, o.Z, 420, R.Yaw, .5f); } yield return .5f;
        foreach (var x in Tap(On(a))) yield return x; Ok(P.Sel.Count == 1 && P.Sel.Contains(a), $"点船选中它（{string.Join(",", P.Sel)}）"); foreach (var x in Tap(Bare())) yield return x; Ok(P.Sel.Count == 0, "点空海面取消"); foreach (var x in Twice(On(a))) yield return x; Ok(R.Follow == a, "双击跟着它走"); Ky(Key.Escape); yield return .1f; Ok(R.Follow < 0, "Esc 先松开镜头"); Ky(Key.Escape); yield return .1f; Ok(P.Sel.Count == 0, "再按 Esc 取消选中");
        Ky(Key.A, true); yield return .15f; Ok(P.Sel.Count == n, $"Ctrl+A 全选 {P.Sel.Count}"); R.Go(P.S.At[a].Origin.X, P.S.At[a].Origin.Z, 1400, R.Yaw, .9f); yield return 1.6f; foreach (var x in Tap(Bare())) yield return x; foreach (var x in Drag(new Vector2(20, 130), new Vector2(R.Size.X - 280, R.Size.Y * .62f), MouseButton.Left, false)) yield return x; Pic("s_in_box"); Bt(MouseButton.Left, false); yield return .1f; Ok(P.Sel.Count > 1 && P.Sel.All(P.Mine), $"框选 {P.Sel.Count} 条");
        // 右键开过去、拖着定船头
        P.Pick(a, false); R.Jump(P.S.At[a].Origin.X, P.S.At[a].Origin.Z, 600, R.Yaw, .6f); yield return .4f; var to = Bare(); R.Pick(to, out var g0); foreach (var x in Tap(to, MouseButton.Right)) yield return x; yield return .35f; Ok(Of(a).Plan.HasGo && Of(a).ByPlayer && M0.Hyp(Of(a).Plan.X - g0.X, Of(a).Plan.Z - g0.Z) < 60 && !Of(a).Plan.HasFinal, $"右键开过去 {Of(a).Plan.Act}"); foreach (var x in Drag(to, to + new Vector2(130, 0), MouseButton.Right, false)) yield return x; Pic("s_in_dir"); Bt(MouseButton.Right, false); yield return .35f; Mind(Of(a).Plan.HasFinal, "拖一下定好到了以后的船头"); Pic("s_in_go");
        // 按键：每个露出来的命令都按一遍，档位要变
        foreach (var b in SeaBtns.All) { if (b.B is SeaBtn.Under or SeaBtn.Flee or SeaBtn.Board or SeaBtn.Ram or SeaBtn.TorpGo or SeaBtn.Free or SeaBtn.Line || !SeaBtns.Shown(b.B, P.SelShips(), false) || !b.Cycle) continue; string was = SeaBtns.Now(b.B, P.SelShips(), P.S.B); Ky(Enum.Parse<Key>(b.Hot.Replace("Shift+", "")), false, b.Hot.StartsWith("Shift")); yield return .3f; string now = SeaBtns.Now(b.B, P.SelShips(), P.S.B); Ok(now != was, $"{b.Hot} {b.Name}：{was} → {now}"); }
        if (SeaBtns.Shown(SeaBtn.Board, P.SelShips(), false)) { Ky(Key.B); yield return .15f; Ok(P.Mode == SeaBtn.Board, "B 等着点目标"); Pic("s_in_board"); foreach (var x in Tap(Bare(), MouseButton.Right)) yield return x; Ok(P.Mode == null, "右键取消"); } Ky(Key.X); yield return .3f; Ok(Of(a).Act == Act.Hold, $"X 停船 {Of(a).Act}"); Ky(Key.F); yield return .3f; Ok(!Of(a).ByPlayer, "F 交还舰长"); P.All(); Ky(Key.L); yield return .35f; Mind(P.S.Ships.Count(s => P.Mine(s.Id) && Of(s.Id).Act == Act.Follow) == n - 1, "L 排成纵队");
        // 编队：键盘、卡片、拖
        P.Clear(); foreach (int i in P.Groups.Order.Take(3)) P.Sel.Add(i); int g1 = P.Groups.L.Count; Ky(Key.Key2, true); yield return .2f; Ok(P.Groups.L[1].Ids.Count >= 3 || P.Groups.L.Count != g1, $"Ctrl+2 编队（{string.Join(",", P.Groups.L.Select(q => q.Ids.Count))}）"); P.Clear(); Ky(Key.Key1); yield return .2f; Ok(P.Sel.Count > 0 && P.Whole(P.Groups.L[0]), $"按 1 选回第一队 {P.Sel.Count} 条"); var cards = Walk(Sh.Root).OfType<Control>().Where(k => k.GetParent() is SeaCards && k is not HBoxContainer).OrderBy(k => k.GlobalPosition.X).ThenBy(k => k.GlobalPosition.Y).ToList(); Ok(cards.Count == n, $"{cards.Count} 张船卡"); foreach (var x in Tap(cards[0].GetGlobalRect().GetCenter())) yield return x; Ok(P.Sel.Count == 1, "点卡片选一条"); foreach (var x in Tap(cards[1].GetGlobalRect().GetCenter(), MouseButton.Left, true)) yield return x; Ok(P.Sel.Count == 2, "按住 Shift 加选"); string Z() => string.Join(",", P.Groups.L.Select(q => q.Ids.Count)); string z0 = Z(); foreach (var x in Drag(cards[^1].GetGlobalRect().GetCenter(), cards[0].GetGlobalRect().GetCenter(), MouseButton.Left, false)) yield return x; Pic("s_in_drag"); Bt(MouseButton.Left, false); yield return .3f; Ok(P.Groups.L.Sum(q => q.Ids.Count) == n, $"拖卡片换队 {z0} → {Z()}，船不多不少"); Neat("s_in_drag");
        Ky(Key.Tab); yield return .2f; Ok(P.Sel.Count == 1, "Tab 选下一条");
        // 快慢、暂停、改设置
        Ky(Key.Space); yield return .5f; Ok(!P.Paused && P.S.B.T > 0, "空格开打"); Ky(Key.Equal); yield return .1f; Ok(P.Speed == 20, $"＋ 换到 {P.Speed} 倍"); Ky(Key.Minus); Ky(Key.Minus); yield return .1f; Ok(P.Speed == 5, $"－ 换到 {P.Speed} 倍"); foreach (var x in Push("30")) yield return x; Ok(P.Speed == 30, "点 30 倍"); float t0 = P.S.B.T; yield return 1; Ok(P.S.B.T - t0 > 12, $"30 倍一秒走了 {P.S.B.T - t0:0} 秒，写着实际 {P.S.Host.Actual:0.0} 倍"); Ky(Key.Space); yield return .3f; Ok(P.Paused, "空格停住");
        // 小地图
        var mm = All<SeaMiniMap>().First().GetGlobalRect(); foreach (var x in Tap(mm.Position + mm.Size * new Vector2(.3f, .3f))) yield return x; Ok(MathF.Abs(R.Tx) > 100 || MathF.Abs(R.Tz) > 100, "点小地图移镜头"); P.Pick(First(_ => true), false); int s1 = P.Sel.First(); foreach (var x in Tap(mm.Position + mm.Size * new Vector2(.5f, .52f), MouseButton.Right)) yield return x; yield return .3f; Ok(Of(s1).Plan.HasGo && M0.Hyp(Of(s1).Plan.X, Of(s1).Plan.Z) < P.S.Host.Battle.R * .2f, "小地图右键下令"); Ky(Key.U); yield return 1.2f; Ok(R.Under, "U 到水下看"); Neat("水下"); Pic("s_in_under"); Ky(Key.U); yield return .8f; Ok(!R.Under, "U 回到水面");
        To(c); yield return .1f; Wheel(-40); yield return 1.5f; Ok(R.D < 40, $"滚轮拉近到 {R.D:0} 米"); Pic("s_in_near"); Wheel(80); yield return 1.8f; Ok(R.D > 1500, $"滚轮拉远到 {R.D:0} 米"); float y0 = R.Tyaw; foreach (var x in Drag(c, c + new Vector2(160, -40), MouseButton.Middle)) yield return x; Ok(MathF.Abs(R.Tyaw - y0) > .4f, "中键拖着转镜头"); Ky(Key.F1); yield return .6f; Ok(Sh.HasPop, "F1 打开说明"); Look1("s_in_help"); Ky(Key.Escape); yield return .2f; Ok(!Sh.HasPop, "Esc 关说明"); P.Clear(); R.Unfollow(); Ky(Key.Escape); yield return .3f; Ok(Sh.HasPop, "没选东西时 Esc 开设置"); Look1("s_in_set"); Ky(Key.Escape); yield return .2f;
        foreach (var x in Push("副官代管")) yield return x; yield return .3f; Mind(P.Auto, "交给副官"); if (P.Auto) { foreach (var x in Push("收回指挥")) yield return x; yield return .3f; Ok(!P.Auto, "收回来"); } yield return .3f; Sh.Leave(true); yield return .5f; Ok(Sh.State == Shell.St.Menu, "回到主菜单");
    }

    // ---- 舰载机 ---- 机库卡 → 右键敌舰起飞；右键海面巡逻；J 返航
    IEnumerable<float> Fly()
    {
        Sh.BeginSea(Mk(M.Arg("side", "xj:w2,xu:w2"))); foreach (var x in Loaded()) yield return x; yield return 2; Ok(P.Decks.Count > 0, $"{P.Decks.Count} 艘有飞机"); if (P.Decks.Count == 0) yield break; var bar = All<SeaWingBar>().FirstOrDefault(); Ok(bar is { Any: true }, "有机库卡"); if (bar == null) yield break; var r = bar.Used(); foreach (var x in Tap(r.Position + new Vector2(30, 20))) yield return x; Ok(P.SelH.Count > 0 && P.Sel.Count == 0, $"点机库卡选中 {P.SelH.Count} 份"); yield return .4f; Look1("s_air_deck"); P.SetSpeed(1); yield return .4f; if (P.S.Host.Battle.Sys.Air.GetType() == typeof(StubAir)) { GD.Print("    航空那一组还没接上，飞机起不来，起飞、巡逻、返航没试"); yield break; }
        var h = P.SelH.First(); foreach (var x in Tap(Bare(), MouseButton.Right)) yield return x; P.SetSpeed(20); for (int i = 0; i < 150 && P.WingN == 0; i++) yield return .1f; Ok(P.WingN > 0, $"右键海面起飞了 {P.WingN} 队"); yield return 1; Look1("s_air_up"); if (P.WingN == 0) yield break; int w = -1; for (int k = 0; k < P.WingN; k++) if (P.Wings[k].Fac == P.Me) w = P.Wings[k].Id; Ok(w >= 0, "是我的飞机"); if (w < 0) yield break; P.PickW(w, false); yield return .4f; Look1("s_air_wing"); P.Rig.FollowPlane(P.Wings[P.FindWing(P.Me, w)].Lead); yield return 1.5f; Look1("s_air_follow"); Ky(Key.J); yield return 1; int q = P.FindWing(P.Me, w); Ok(q < 0 || P.Wings[q].S is PlaneS.Home or PlaneS.Circle or PlaneS.Land or PlaneS.Taxi or PlaneS.Deck, $"J 返航 {(q < 0 ? "已经收了" : P.Wings[q].S)}");
        int foe = First(t => !t.Sub, false), hit = P.S.Ships.Where(s => P.Mine(s.Id)).SelectMany(s => s.T.Air.Select(a => (s.Id, a.Role))).Where(a => a.Role is 1 or 2).Select(a => a.Id).DefaultIfEmpty(-1).First(); if (hit < 0 || foe < 0) yield break; P.PickH(hit, P.S.Ships[hit].T.Air.First(a => a.Role is 1 or 2).Role, false); yield return 1.2f; int n0 = P.WingN; P.S.SeeAll = true; P.SetSpeed(1); P.Focus(foe); yield return 1.5f; To(On(foe)); yield return .3f; Bt(MouseButton.Right, true); yield return .05f; Bt(MouseButton.Right, false); yield return .2f; P.S.SeeAll = false; P.SetSpeed(20); for (int i = 0; i < 200; i++) { yield return .1f; bool any = false; for (int k = 0; k < P.WingN; k++) any |= P.Wings[k].Fac == P.Me && P.Wings[k].Role is 1 or 2 && P.Wings[k].Ship >= 0; if (any) break; } bool up = false; for (int k = 0; k < P.WingN; k++) up |= P.Wings[k].Fac == P.Me && P.Wings[k].Role is 1 or 2 && P.Wings[k].Ship >= 0; Ok(up, "右键敌舰，攻击机起飞去打它"); Look1("s_air_strike");
    }

    // 暂停后只布置画面快照。同一视野下对比空射、舰射和未被发现的敌弹。
    IEnumerable<float> Missiles()
    {
        Sh.BeginSea(Mk("za:c8=za_nim*1,zr:c8=zr_kie*1"));
        foreach (var x in Loaded()) yield return x;
        P.Pause(true);
        var s = P.S;
        s.SeeAll = false;
        P.Rig.Jump(0, 0, 380, 0, .65f);
        yield return 1;
        var cam = P.Rig.Cam;
        var center = cam.GlobalPosition - cam.GlobalBasis.Z * 180;
        byte foe = s.Ships.First(q => !s.Mate(q.Fac)).Fac, seen = (byte)(1 << s.TeamOf(s.Me));
        var list = s.B.Msls;
        list.N = 0;
        void Add(string key, bool air, byte fac, byte reveal = 0)
        {
            int i = list.N++;
            var d = s.Db.Msl[key];
            list[i] = new Msl { Id = i + 1, Def = (short)d.Id, Sam = d.Sam, Fac = fac, Seen = reveal,
                Ship = air ? -1 : 0, Plane = air ? 1 : -1, Mount = (short)(air ? -1 : 0), Stage = 1, T = 4,
                P = SeaStage.N(center + cam.GlobalBasis.X * ((i - 2.5f) * 28)), V = new(250, 0, 0) };
        }
        Add("aim9l", true, s.Me);
        Add("ahpn", true, s.Me);
        Add("hpn", false, s.Me);
        Add("sm2", false, s.Me);
        Add("aim7f", true, foe, seen);
        Add("aim9l", true, foe);
        yield return .6f;
        Ok(P.Hud.Tags.TriangleCount == 4, "两枚己方空射弹、舰射反舰弹、已发现的敌方空射弹各有一个三角");
        Ok(!P.MarkMissile(list[3]) && !P.MarkMissile(list[5]), "舰射防空弹和未发现的敌弹不标记");
        Pic("s_missiles");
        list[4].Seen = 0;
        list[0].Dead = true;
        yield return .4f;
        Ok(P.Hud.Tags.TriangleCount == 2, "失去接触和已销毁的导弹立即取消标记");
    }

    // ---- 只有消息的敌船 ----
    IEnumerable<float> Rumor()
    {
        Sh.BeginSea(Mk(M.Arg("side", "za:c8,zr:c8"))); foreach (var x in Loaded()) yield return x; yield return 1; P.SetSpeed(5); yield return 1; P.Pause(true); yield return .4f; var S = P.S; int me = P.S.Ships.Where(s => P.Mine(s.Id) && s.T.Ssm.Length > 0).Select(s => s.Id).DefaultIfEmpty(First(_ => true)).First(); int t = P.S.TeamOf(P.Me), n = 0; var o = S.At[me].Origin; Vector2 dir = new Vector2(-o.X, -o.Z).Normalized();
        // 停着的时候把头几条敌船改成只听到一声：消息里的地方离真船 3 公里，一条挨一条
        var L = S.Ships.Where(s => P.Enemy(s.Id)).Select(s => s.Id).Take(9).ToArray(); foreach (int i in L) { S.B.S[i].SeenBy = 0; S.B.Know[t * S.Ships.Length + i] = new Era.Sim.Sea.Contact { X = o.X + dir.X * 6000 + n * 90, Z = o.Z + dir.Y * 6000 + n * 40, Err = 500, EyeAt = -99999, At = S.B.Tick, First = S.B.Tick, By = (By)(1 << n % 6), Known = (byte)(n % 4) }; n++; } bool set = false; { var copy = L.Select(i => S.B.Know[t * S.Ships.Length + i]).ToArray(); S.Host.Ask(b => { for (int j = 0; j < L.Length; j++) b.Know[t * b.Ships.Length + L[j]] = copy[j]; return true; }, _ => set = true); } for (int i = 0; i < 40 && !set; i++) yield return .05f; int k = L[2]; ref var c = ref P.Know(k); var w = new Vector3(c.X, 3, c.Z);
        P.Pick(me, false); P.Rig.Jump(w.X, w.Z, 5200, P.Rig.Yaw, .6f); yield return 1.2f; Look1("s_ghost"); Ok(L.Count(P.Ghost) == n - (L.Length + 3) / 4, $"{L.Count(P.Ghost)} 条只有消息的画了标记"); var p = P.Rig.Cam.UnprojectPosition(w); To(p); yield return .7f; Ok(P.Hov >= 0 && L.Contains(P.Hov), $"指着圈心认得出是哪条消息（{P.Hov}）"); int h = P.Hov; if (h < 0) yield break; Ok(P.Info != null && P.Info.Ship == h && P.Info.L.Any(q => q.s.Contains("消息")), "提示说的是消息"); Look1("s_ghost_tip");
        foreach (var x in Tap(p, MouseButton.Right)) yield return x; yield return .35f; Ok(Of(me).ByPlayer && Of(me).Plan.Tgt == h, $"右键照消息去打（{Of(me).Plan.Act} {Of(me).Plan.Tgt}）"); Pic("s_ghost_go"); P.Rig.Jump(S.At[h].Origin.X, S.At[h].Origin.Z, 2500, P.Rig.Yaw, .8f); yield return .8f; To(P.Rig.Cam.UnprojectPosition(S.At[h].Origin)); yield return .4f; Ok(P.Hov != h, "真船在的地方点不中它");
    }

    // ---- 花多少 ---- 56 对 56、八方，全选、指着船、开着小地图，倍速 10
    IEnumerable<float> Cost()
    {
        foreach (string side in M.Arg("side", "gb:nap=b74*40+bf*16,fr:nap=f74*40+ff*16;gb:nap,xb:w2,ro:rr,jn:dis,za:c8,eg:bz,fr:nap,xd:w2").Split(';'))
        {
            Sh.BeginSea(Mk(side)); foreach (var x in Loaded()) yield return x; yield return 1; int f = P.S.Host.Battle.Fac[0].Flag; P.All(); P.Focus(f); P.SetSpeed(10); yield return 2.5f; P.Rig.Go(P.S.At[f].Origin.X, P.S.At[f].Origin.Z, 1600, P.Rig.Yaw, .6f); yield return 1.5f;
            foreach (var what in new[] { "全选", "选一条指着它", "什么都不选" }) { if (what[0] == '选') { P.Pick(f, false); To(On(f)); } else if (what[0] == '什') P.Clear(); yield return .8f; var a = new List<double>(); var b = new List<double>(); long g0 = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 240; i++) { yield return 0; a.Add(P.LastMs); b.Add(P.InMs); } long g = (GC.GetAllocatedBytesForCurrentThread() - g0) / 240; a.Sort(); b.Sort(); GD.Print($"    {P.S.Ships.Length} 条船 {what}：面板名牌平均 {a.Average():0.00} 毫秒，九成五 {a[228]:0.00}，最坏 {a[^1]:0.00}；输入 {b.Average():0.00}，最坏 {b[^1]:0.00}；主线程每帧新占 {g / 1024f:0.0} KB（含画面）"); Ok(a.Average() + b.Average() < 2, "界面一帧平均不到 2 毫秒"); }
            var sel = P.S.Ships.Where(s => P.Mine(s.Id)).Select(s => s.Id).ToArray(); var twelve = sel.Take(12).ToArray(); int me = P.Me, foe = First(_ => true, false); string r = null; P.S.Host.Ask(q => { double T(Action z) { double m = 1e9; for (int i = 0; i < 6; i++) { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); z(); m = Math.Min(m, System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds); } return m; } return $"射界（{twelve.Length} 条）{T(() => SeaFan.Of(q, me, twelve)):0.00} 毫秒，提示（选着 {sel.Length} 条）{T(() => SeaTip.Of(q, me, foe, sel, true)):0.00} 毫秒，每 .25 秒各问一次"; }, z => r = z); for (int i = 0; i < 100 && r == null; i++) yield return .05f; GD.Print("    模拟的间隙里：" + r); Sh.Leave(true); yield return .6f;
        }
    }

    // ---- 从主菜单走完一整圈 ----
    IEnumerable<float> Flow()
    {
        foreach (var x in Push("遭遇战")) yield return x; yield return .8f; if (!Sh.OnSea) foreach (var x in Push("海战")) yield return x; for (int i = 0; i < 100 && !Sh.OnSea; i++) yield return .1f; yield return .8f; foreach (var x in Push(GameDb.Get.Era[M.Arg("era", "hm")].Name)) yield return x; yield return 1; var pane = All<SeaPane>().First(); int n0 = SeaShop.Ships(pane.S.Army); { var b = Walk(pane).OfType<Button>().First(c => c.Text == "−" && !c.Disabled); Bring(b); yield return .1f; foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x; } yield return .2f; int n1 = SeaShop.Ships(pane.S.Army); Ok(n1 < n0, $"减船 {n0} → {n1}"); { var b = Walk(pane).OfType<Button>().First(c => c.Text == "＋" && c.Modulate.A > .9f); Bring(b); yield return .1f; foreach (var x in Tap(b.GetGlobalRect().GetCenter())) yield return x; } yield return .2f; Ok(SeaShop.Ships(pane.S.Army) > n1, $"加船 {n1} → {SeaShop.Ships(pane.S.Army)}"); { var o = All<OptionButton>().First(b => b.GetParent().GetChild(0) is Label { Text: "资金" }); var L = SeaOpt.Funds; o.Selected = 0; o.EmitSignal(OptionButton.SignalName.ItemSelected, 0); } yield return 1.2f; Ok(SeaShop.Cost(pane.S.Army) <= SeaOpt.Funds[0].v + .1f, "资金改小，船跟着减到买得起"); int ships = SeaShop.Ships(pane.S.Army);
        foreach (var x in Push("开战")) yield return x; Ok(Sh.State is Shell.St.Loading or Shell.St.Battle, "开始载入"); Pic("s_flow_load"); foreach (var x in Loaded()) yield return x; Ok(P.S.Ships.Count(s => P.Mine(s.Id)) == ships, $"配的 {ships} 条都到了"); yield return 1.5f; P.All(); var p = Bare(); foreach (var x in Tap(p, MouseButton.Right)) yield return x; yield return .3f; Ok(P.S.Ships.Any(s => P.Mine(s.Id) && Of(s.Id).ByPlayer), "右键开过去"); Pic("s_flow_order"); P.S.Setup.Limit = M.Num("limit", 900); Ky(Key.Space); yield return .2f; P.SetSpeed(20); P.SetAuto(true); yield return 4; Look1("s_flow_mid"); for (int i = 0; i < 1500 && Sh.State != Shell.St.Result; i++) { if (P.Speed < 30) P.SetSpeed(30); yield return .1f; } Ok(Sh.State == Shell.St.Result, $"打完出战报（{P.S.B.T:0} 秒）"); yield return .5f; Look1("s_flow_rep");
        foreach (var x in Push("看看战场")) yield return x; yield return .5f; Ok(Sh.State == Shell.St.Battle, "看战场"); Look1("s_flow_gaze"); foreach (var x in Push("回到战报")) yield return x; yield return .3f; Ok(Sh.State == Shell.St.Result, "回到战报"); foreach (var x in Push("再战一次")) yield return x; foreach (var x in Loaded()) yield return x; Ok(P.S.B.T == 0 && P.Paused, "再战一次从头来"); Ky(Key.Escape); yield return .3f; Ok(Sh.HasPop, "Esc 打开设置"); foreach (var x in Push("回主菜单")) yield return x; for (int i = 0; i < 60 && Sh.State != Shell.St.Menu; i++) { var y = Find("确定") ?? Find("离开"); if (y != null) foreach (var x in Tap(y.GetGlobalRect().GetCenter())) yield return x; yield return .1f; } Ok(Sh.State == Shell.St.Menu && M.Sea == null, "回到主菜单"); yield return .5f; int orp = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount); Ok(orp == 0, $"没有漏掉的节点（{orp}）"); if (orp > 0) PrintOrphanNodes(); foreach (var x in Push("遭遇战")) yield return x; yield return .8f; Ok(Sh.OnSea, "再进遭遇战还是海战那一格"); Ok(Prefs.LoadLast<SeaMeet>("sea_meet").Era == M.Arg("era", "hm"), "年代记得住");
    }

    // ---- 来回三趟 ----
    IEnumerable<float> Life()
    {
        int orphan = -1; for (int r = 0; r < 3; r++)
        {
            bool brawl = r % 2 == 1; Sh.SeaSetup(brawl); yield return .4f; Ok(Sh.OnSea && Sh.State == (brawl ? Shell.St.Brawl : Shell.St.Skirmish), "进了海战配置页"); Sh.BeginSea(SeaMatch.Demo(brawl)); for (int i = 0; i < 900 && Sh.State != Shell.St.Battle; i++) yield return .02f; var P = Sh.SeaPlay; Ok(P != null && Sh.Now == P, "进了战场"); if (P == null) yield break;
            yield return .6f; Ok(P.S.Host.Battle.Tick == 0 && P.Paused, "开场停着"); int me = P.S.Host.Battle.Fac[Math.Max(0, P.Me)].Ships[0]; P.S.Sel.Add(me); P.Give(new SeaOrder { C = SeaCmd.Go, Tgt = -1, X = 500, Z = 100 }); yield return .3f; Ok(P.S.Host.Battle.Log.Count == 1, "停着也能下令"); Ok(P.S.B.S[me].ByPlayer && P.S.B.S[me].Act == Act.Go && P.S.T == 0, "停着下的令画面当场知道，时间没走"); if (r == 0) { Pic("sea_ui_start"); foreach (float w in Views(P, me)) yield return w; }
            P.SetSpeed(20); yield return 2.5f; Ok(P.S.T > 25, $"20 倍速走了 {P.S.T:0.0} 秒"); var old = P.S; Prefs.Quality = 1 + r % 2; P.Requality(); for (int i = 0; i < 600 && P.Rebuilding; i++) yield return .02f; Ok(P.S != old && P.S.Q.Level == Prefs.Quality && P.S.Sel.Contains(me) == (P.S.B.S[me].S == SState.Ok), $"换了画质，选中的还在（{(P.S != old ? "新画面" : "还是旧画面")}，{P.S.Q.Level} 档该 {Prefs.Quality}，选中 {string.Join(",", P.S.Sel)} 该有 {me}，它 {P.S.B.S[me].S} {(P.Rebuilding ? "还没换完" : "")}）"); float t = P.S.T; yield return .6f; Ok(P.S.T > t, "换完接着打"); if (r == 1) Pic("sea_ui_run");
            Sh.Leave(); yield return .6f; Ok(Sh.OnSea && Sh.Now == null && M.Sea == null && M.Cam.Far == 14000, "退回配置页，镜头还给陆战"); int o = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount); if (orphan < 0) orphan = o; Ok(o <= orphan, $"没有越积越多的游离节点（{o}）");
        }
        Sh.Skirm(); yield return .5f; Ok(!Sh.OnSea && Sh.State == Shell.St.Skirmish, "回得到陆战配置页");
    }
    // 停着的时候查：事件谁看得见、弹孔记太多怎么丢、下水和跟飞机的镜头
    IEnumerable<float> Views(SeaPlay P, int me)
    {
        var S = P.S; var o = S.At[me].Origin; int foe = 0; while (S.Mate(S.Ships[foe].Fac)) foe++; bool seen = S.Seen[foe]; S.Seen[foe] = false; bool V(EvT t, int a, Vector3 p, int c = 0) => S.Show(new Ev { T = t, A = a, B = -1, C = c, P = SeaStage.N(p), Fac = 255 }); var far = o + new Vector3(300000, 0, 0);
        Ok(V(EvT.Splash, foe, o + Vector3.Right * 80) && !V(EvT.Splash, foe, far) && V(EvT.Boom, SeaC.AmmoBase + 3, o) && !V(EvT.Airburst, SeaC.AmmoBase + 3, far) && !V(EvT.Gun, -1, far), "水柱、爆炸看地点，编号超出也不出错"); Ok(!V(EvT.Gun, foe, o) && V(EvT.Gun, me, far) && !V(EvT.TorpGo, foe, o) && V(EvT.TorpGo, me, o), "看不见的船开炮、放雷不许漏"); S.Seen[foe] = seen;
        var e = new Ev { T = EvT.ShipHole, A = me, P = new(1, 2, 3) }; Ok(S.Where(e).DistanceTo(S.At[me] * new Vector3(1, 2, 3)) < .01f, "破洞跟着船走"); int n0 = S.Past.Count; for (int i = 0; i < 40100; i++) S.Past.Add(new Ev { T = i % 100 == 0 ? EvT.MastFall : EvT.ShipHole, F = i % 50 }); typeof(SeaStage).GetMethod("Thin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(S, null); Ok(S.Past.Count < 35000 && S.Past.FindAll(q => q.T == EvT.MastFall).Count == 401 && S.Past.FindAll(q => q.T == EvT.ShipHole && q.F == 49).Count == 802, $"记太多时只丢小弹孔（剩 {S.Past.Count}）"); S.Past.RemoveRange(n0, S.Past.Count - n0);
        var R = P.Rig; Vector3 C() => M.Cam.GlobalPosition; R.Dive(me); yield return 1; Ok(R.Under && C().Y < S.WaterY(C().X, C().Z), "潜到水下看"); R.Rise(); yield return 1; Ok(!R.Under && C().Y > S.WaterY(C().X, C().Z), "回到水面上");
        S.B.Planes.A[0] = new Craft { Id = 7, S = PlaneS.Cruise, P = SeaStage.N(o + new Vector3(500, 800, 0)) }; S.B.Planes.N = 1; R.FollowPlane(7); yield return 1; Ok(R.Plane == 7 && C().DistanceTo(o + new Vector3(500, 800, 0)) < 400, "镜头跟上飞机"); S.B.Planes.N = 0; yield return .2f; Ok(R.Plane == -1, "飞机没了就停下"); P.Open(); yield return .3f;
    }
}
