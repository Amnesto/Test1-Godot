using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Era.View;
using Godot;
using Sky = Era.Sim.Sky;

using Report = Era.Ui.Report;
using SeaPane = Era.Ui.Sea.SeaPane;
using SeaMeet = Era.Sim.Sea.SeaMeet;

namespace Era.Dev;

// 界面测试：dev=UiTest scene=menu|setup [era=]|gp|waterloo|clear|brawl|pages|input|follow|stance|fpv|old|ww|cw|brawl8|flow|words|bench out=目录。假的地面和脑子见 UiDemo.cs
// 鼠标键盘全部用注入的事件，走的是和真人一样的路
public partial class UiTest : Node, IDev
{
    Main M; Shell Sh; IEnumerator<float> _it; float _w; Vector2 _m = new(800, 450); MouseButtonMask _mask; string _out; int _bad; readonly List<string> _log = [];
    public void Start(Main m)
    {
        M = m; _out = m.Arg("out", ProjectSettings.GlobalizePath("res://shots")); if (!m.Args.ContainsKey("real")) { Registry.Init(); Battle.Brains.Insert(0, (b, u) => new DemoBrain(b, u)); Battle.Mods.Add(b => new DemoJudge(b)); if (!m.Args.ContainsKey("land")) Loader.Extra = s => s.Add(new FakeLand()); }
        if (m.Args.ContainsKey("scale")) Prefs.UiScale = (int)m.Num("scale", 0); Sh = new Shell { Only = m.Args.ContainsKey("hand") ? -1 : Dev }; m.AddChild(Sh); Sh.Start(m); _it = Script(m.Arg("scene", "menu"));
    }
    public void Frame(double dt) { if ((_w -= (float)dt) > 0) return; try { if (_it.MoveNext()) { _w = _it.Current; return; } } catch (Exception e) { GD.PushError(e.ToString()); _bad++; }
        // 没挂在树上又没释放的节点就是漏了；列出来好找
        int orp = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount); Ok(orp == 0, $"没有漏掉的节点（{orp} 个）"); if (orp > 0) PrintOrphanNodes(); GD.Print(_bad == 0 ? "界面测试通过" : $"界面测试有 {_bad} 处不对"); foreach (var s in _log) GD.Print("  " + s); _w = 1e9f; GetTree().Quit(_bad > 0 ? 1 : 0); }
    void Ok(bool b, string t) { _log.Add((b ? "对  " : "不对  ") + t); if (!b) _bad++; }

    // 真鼠标要是停在窗口上会来捣乱：不是自己发的就吞掉，再把假鼠标放回原处
    const int Dev = 77; public override void _Input(InputEvent e) { if (e.Device != Dev && !M.Args.ContainsKey("hand")) { GetViewport().SetInputAsHandled(); if (e is InputEventMouseMotion) Ev(new InputEventMouseMotion { Position = _m * Look.Scale, GlobalPosition = _m * Look.Scale, ButtonMask = _mask }); return; } if (M.Args.ContainsKey("ev")) GD.Print($"{Time.GetTicksMsec()} {e.AsText()} {(e as InputEventMouse)?.Position} 指着 {GetViewport().GuiGetHoveredControl()?.GetPath()}"); }
    // ---- 假手 ----
    void Ev(InputEvent e) { e.Device = Dev; Input.ParseInputEvent(e); }
    void To(Vector2 p) { var q = p * Look.Scale; Ev(new InputEventMouseMotion { Position = q, GlobalPosition = q, Relative = q - _m * Look.Scale, ButtonMask = _mask }); _m = p; }
    void Bt(MouseButton b, bool down, bool shift = false, bool ctrl = false, bool alt = false) { var bit = b switch { MouseButton.Left => MouseButtonMask.Left, MouseButton.Right => MouseButtonMask.Right, _ => MouseButtonMask.Middle }; _mask = down ? _mask | bit : _mask & ~bit; var q = _m * Look.Scale; Ev(new InputEventMouseButton { Position = q, GlobalPosition = q, ButtonIndex = b, Pressed = down, ButtonMask = _mask, ShiftPressed = shift, CtrlPressed = ctrl, AltPressed = alt, Factor = 1 }); }
    void Ky(Key k, bool ctrl = false, bool shift = false) { foreach (var d in new[] { true, false }) Ev(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d, CtrlPressed = ctrl, ShiftPressed = shift }); }
    void Wheel(int n) { for (int i = 0; i < Math.Abs(n); i++) Ev(new InputEventMouseButton { Position = _m * Look.Scale, GlobalPosition = _m * Look.Scale, ButtonIndex = n < 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Factor = 1 }); }
    IEnumerable<float> Tap(Vector2 p, MouseButton b = MouseButton.Left, bool shift = false) { To(p); yield return .04f; Bt(b, true, shift); yield return .03f; Bt(b, false, shift); yield return .06f; }
    IEnumerable<float> Drag(Vector2 a, Vector2 b, MouseButton k, bool drop = true) { To(a); yield return .04f; Bt(k, true); yield return .03f; for (int i = 1; i <= 8; i++) { To(a.Lerp(b, i / 8f)); yield return .02f; } yield return .15f; if (drop) { Bt(k, false); yield return .06f; } }
    // 找一个写着这几个字的按钮
    IEnumerable<Control> Walk(Node n) { foreach (var c in n.GetChildren()) { if (c is Control { Visible: false }) continue; if (c is Control k) yield return k; foreach (var q in Walk(c)) yield return q; } }
    Control Find(string t) { var L = Walk(Sh.Root).ToList(); return L.LastOrDefault(c => c is Button b && b.Text == t) ?? L.LastOrDefault(c => c is Button b && b.Text.Contains(t)) ?? L.Where(c => c is Label l && l.Text == t).Select(c => { Node p = c; while (p != null && p is not Button) p = p.GetParent(); return p as Control; }).LastOrDefault(c => c != null); }
    IEnumerable<float> Push(string t) { var c = Find(t); Ok(c != null, "找到按钮 " + t); if (c == null) yield break; for (Node p = c.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(c); yield return .08f; foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; }
    int Rows() => Walk(Sh.Root).OfType<Button>().Count(b => b.TooltipText == "去掉这一方"); void Shot(string n) { GetViewport().GetTexture().GetImage().SavePng($"{_out}/{n}.png"); }
    Vector2 At(float x, float z, float up = 1) { var p = Sh.Rig.Proj(new Vector3(x, Sh.Rig.H(x, z) + up, z)); return new Vector2(p.X, p.Y); }
    Vector2 UnitAt(int i) { ref var q = ref Sh.Play.S.B.U[i]; return At(q.X, q.Z, .8f); }
    int First(Func<Kind, bool> f, bool mine = true) { var P = Sh.Play; for (int i = 0; i < P.U.Length; i++) if (P.Mine(i) == mine && P.Live(i) && f(P.U[i].K)) return i; return -1; }
    IEnumerable<float> Loaded() { for (int i = 0; i < 900 && Sh.State != Shell.St.Battle; i++) yield return .05f; Ok(Sh.State == Shell.St.Battle, "进了战场"); yield return 1.2f; }
    Match Mk(string map, Rule rule, int me, params (string n, string e, int team)[] s) { var o = new Skirmish.Options { Map = Skirmish.Map(map), Seed = 5, Rule = rule, Minutes = 20, Hour = M.Num("hour", 12), Sky = Enum.TryParse<Era.Sim.Sky>(M.Arg("sky", ""), true, out var sk) ? sk : Era.Sim.Sky.Clear }; for (int i = 0; i < s.Length; i++) o.Sides.Add(new Skirmish.Side { Nation = s[i].n, Era = s[i].e, Team = s[i].team, Human = i == me, Funds = (int)M.Num("funds", Skirmish.DefaultFunds(s.Length)), Attacker = i == 0 }); bool br = s.Length > 2; return new Match { O = o, Me = me, Brawl = br, Title = br ? $"{s.Length} 方大乱斗" : "测试", Goal = Txt.Goal(o, me, null), Cols = br ? s.Select((_, i) => BrawlPage.Pal[i]).ToArray() : Match.Pair(ArmyPane.CssCol(GameDb.Get.Nat[s[0].n]), ArmyPane.CssCol(GameDb.Get.Nat[s[1].n])) }; }

    // 换语言：主菜单的按钮、设置里的按钮、仗打到一半，三处都来回换一遍
    IEnumerable<float> Speak()
    {
        bool En() => Lang.Now == "en" && TranslationServer.Translate("大乱斗") == "Free-for-all"; bool Zh() => Lang.Now == Lang.Zh && TranslationServer.Translate("大乱斗") == "大乱斗";
        Ok(Zh(), "开头是中文"); foreach (var x in Push("English")) yield return x; yield return .5f; Ok(En(), "主菜单点 English 变成英文"); Shot("u_speak_en");
        foreach (var x in Push("设置")) yield return x; yield return .4f; foreach (var x in Push("中文")) yield return x; yield return .5f; Ok(Zh(), "设置里点中文换回来"); Shot("u_speak_zh"); Sh.ClosePop(); yield return .2f;
        Sh.Begin(Mk("m095", Rule.Meet, 0, ("xb", "w2", -1), ("xd", "w2", -1))); foreach (var x in Loaded()) yield return x; yield return 1; Ky(Key.Space); for (int i = 0; i < 100 && Sh.Play.Deploy; i++) yield return .05f; var play = Sh.Play; float t = play.S.B.T; P_(play); yield return .3f;
        Ky(Key.Escape); yield return .1f; Ky(Key.Escape); yield return .3f; Ok(Sh.HasPop, "打仗时打开设置"); foreach (var x in Push("English")) yield return x; yield return .6f; Ok(En() && Sh.Play == play && play.S.B.T >= t, "打到一半换成英文，还是那一仗"); Sh.ClosePop(); yield return .4f; Shot("u_speak_war_en");
        Ky(Key.Escape); yield return .1f; if (!Sh.HasPop) Ky(Key.Escape); yield return .3f; foreach (var x in Push("中文")) yield return x; yield return .6f; Ok(Zh() && Sh.Play == play, "再换回中文"); Sh.ClosePop(); yield return .4f; Shot("u_speak_war_zh");
        void P_(Play p) { int a = First(k => k.Cls == Cls.Inf); p.Pick(a, false); p.Focus(a); }
    }
    IEnumerator<float> Script(string scene) { foreach (var x in Run(scene)) yield return x; }
    IEnumerable<float> Run(string scene)
    {
        yield return .5f; switch (scene)
        {
            case "menu": yield return 1; Shot("u_menu0"); yield return M.Num("sec", 9); Shot("u_menu"); break;
            case "kitc6" or "kitc8" or "kitm0": foreach (var x in CityArmies(scene[3..])) yield return x; break;
            case "gp" or "rr" or "re" or "em" or "hm" or "lm" or "tyw" or "syw" or "nap": foreach (var x in CityArmies(scene)) yield return x; break;
            case "hist": foreach (var x in HistLand()) yield return x; break;
            case "waterloo": foreach (var x in Waterloo()) yield return x; break;
            case "cover": foreach (var x in HoverCover()) yield return x; break;
            case "fpv": foreach (var x in FpvDrill()) yield return x; break;
            case "follow": foreach (var x in FollowDrill()) yield return x; break;
            case "stance": foreach (var x in StanceDrill()) yield return x; break;
            case "clear":
                if (!Prefs.Frozen) { Ok(false, "清空测试只能使用内存存档"); yield break; }
                foreach (var x in ClearSides(false)) yield return x;
                foreach (var x in ClearSides(true)) yield return x;
                break;
            case "setup": foreach (var x in Push("遭遇战")) yield return x; yield return 1.5f; Ok(Sh.State == Shell.St.Skirmish, "进了配兵页"); Shot("u_setup"); { var c = Walk(Sh.Root).OfType<Button>().FirstOrDefault(b => b.ThemeTypeVariation == "Bare" && b.Size.X > 90 && b.GlobalPosition.Y > 200); if (c != null) foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .3f; Shot("u_setup_detail"); foreach (var x in Push("我攻敌守")) yield return x; yield return .4f; Shot("u_setup_hold"); foreach (var x in Push("全部\n地图")) yield return x; yield return 1.6f; Shot("u_maps"); Ky(Key.Escape); yield return .2f; foreach (var x in Push(GameDb.Get.Era[M.Arg("era", "w2")].Name)) yield return x; yield return 1.2f; Shot("u_setup_" + M.Arg("era", "w2")); foreach (var x in Push("进入部署")) yield return x; yield return .6f; Shot("u_load"); foreach (var x in Loaded()) yield return x; Shot("u_setup_deploy"); break;
            case "brawl": foreach (var x in Push("大乱斗")) yield return x; yield return 1.6f; Ok(Sh.State == Shell.St.Brawl, "进了乱斗页"); Ok(Walk(Sh.Root).OfType<ArmyPane>().Count() == 2, "头一回是一对一，两边都能配兵"); Shot("u_brawl"); foreach (var x in Push("我攻敌守")) yield return x; yield return .8f; Shot("u_brawl_hold"); foreach (var x in Push("2v2")) yield return x; yield return 1.2f; Ok(Rows() == 4 && Find("我攻敌守") != null, $"2v2 有四方，能选攻守（{Rows()}）"); Shot("u_brawl22"); foreach (var x in Push("4v4")) yield return x; yield return 1.2f; Ok(Rows() == 8, $"4v4 有八方（{Rows()}）"); Shot("u_brawl44"); foreach (var x in Push("5 方")) yield return x; yield return 1; Ok(Rows() == 5 && Find("我攻敌守") == null, $"各打各的五方，没有攻守（{Rows()}）"); foreach (var x in Push("8 方")) yield return x; yield return 1.2f; Ok(Rows() == 8, $"八方（{Rows()}）"); Shot("u_brawl8"); { var c = Walk(Sh.Root).OfType<Button>().FirstOrDefault(b => b.TooltipText == "换国家或年代"); foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .4f; Shot("u_nation"); Ky(Key.Escape); yield return .2f; { var c = Walk(Sh.Root).OfType<Button>().FirstOrDefault(b => b.TooltipText.StartsWith("看这一方")); foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .4f; Shot("u_army"); Ky(Key.Escape); yield return .2f; if (M.Args.ContainsKey("go")) { foreach (var x in Push(M.Arg("go", "1v1"))) yield return x; yield return 1; foreach (var x in Push("进入部署")) yield return x; foreach (var x in Loaded()) yield return x; Shot("u_brawl_deploy"); } break;
            case "speak": foreach (var x in Speak()) yield return x; break;
            case "pages": foreach (var x in Push("设置")) yield return x; yield return .4f; Shot("u_settings"); Ky(Key.Escape); yield return .2f; foreach (var x in Push("怎么操作")) yield return x; yield return .4f; Shot("u_help"); Sh.ClosePop(); foreach (var (n, k, s) in new[] { (2, 1, "u_result2"), (4, 2, "u_result22"), (8, 1, "u_result8"), (8, 2, "u_result2222") }) { Sh.DropReport(); Sh.Finish(Fake(n, k)); yield return .4f; Shot(s); } break;
            case "old": Sh.Begin(Mk(M.Arg("map2", "奥斯特里茨"), Rule.Meet, 0, (M.Arg("a", "fr"), M.Arg("ea", "nap"), -1), (M.Arg("b", "gb"), M.Arg("ea", "nap"), -1))); foreach (var x in Loaded()) yield return x; foreach (var x in Old()) yield return x; break;
            case "input": Sh.Begin(Mk(M.Arg("map2", "奥斯特里茨"), Rule.Meet, 0, ("fr", "nap", -1), ("gb", "nap", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in Hands()) yield return x; break;
            case "ww": case "cw": Sh.Begin(Mk(M.Arg("map2", "m095"), Rule.Meet, 0, scene == "ww" ? ("xb", "w2", -1) : ("zr", "c8", -1), scene == "ww" ? ("xd", "w2", -1) : ("za", "c8", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in New(scene)) yield return x; break;
            case "brawl8": case "bench": { int me = scene == "bench" && M.Num("obs", 0) > 0 ? -1 : 0; Sh.Begin(Mk(M.Arg("map2", "奥斯特里茨"), Rule.Brawl, me, ("fr", "nap", 0), ("ro", "rr", -1), ("xd", "w2", -1), ("jp", "dis", -1), ("us", "in", 0), ("za", "c8", -1), ("eg", "bz", -1), ("hr", "tyw", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in scene == "bench" ? Bench() : Eight()) yield return x; break; }
            case "words": { int bad = 0, none = 0; foreach (var k in GameDb.Get.Kinds) { var L = Txt.Real(k); if (L.Length == 0) { none++; GD.Print("缺少说明 " + k.Id + " " + k.Label); } if (k.Cls == Cls.Air && Txt.Desc(k).Contains("。。")) { bad++; GD.Print("重复句号 " + k.Id); } foreach (var s in L) if (s.Contains("NaN") || s.Contains("∞") || s.EndsWith("：")) { bad++; GD.Print("坏句子 " + k.Id + " " + s); } if (M.Args.ContainsKey("all") || k.I % 23 == 0) GD.Print($"{k.Label}  " + string.Join("  ", L)); } Ok(bad == 0 && none == 0, $"{GameDb.Get.Kinds.Length} 个兵种的装备说明，{none} 个还没有数据"); break; }
            case "peel": Sh.Begin(Mk(M.Arg("map2", "m095"), Rule.Meet, 0, ("xb", "w2", -1), ("xd", "w2", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in Peel()) yield return x; break;
            case "marks": Sh.Begin(Mk(M.Arg("map2", "埃劳"), M.Args.ContainsKey("hold") ? Rule.Hold : Rule.Meet, 0, (M.Arg("a", "fr"), M.Arg("ea", "nap"), -1), (M.Arg("b", "ru"), M.Arg("eb", M.Arg("ea", "nap")), -1))); foreach (var x in Loaded()) yield return x; foreach (var x in Marks(M.Arg("tag", "m"))) yield return x; break;
            case "cam": Sh.Begin(Mk(M.Arg("map2", "斯大林格勒"), Rule.Meet, 0, ("xr", "w2", -1), ("xd", "w2", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in Fly()) yield return x; break;
            case "recent": case "modern": foreach (var x in ModernDrill(scene == "recent")) yield return x; break;
            case "missiles": foreach (var x in Missiles()) yield return x; break;
            case "session": foreach (var x in Session()) yield return x; break;
            case "flow": foreach (var x in Flow()) yield return x; break; default: Ok(false, "没有这个场景 " + scene); break;
        }
    }
    // 遭遇战左右各有一套同名按钮，按所在栏找到实际按钮，点击后对照屏幕、配置和内存存档。
    IEnumerable<float> ClearSides(bool sea)
    {
        string mode = sea ? "海战" : "陆战", prefix = sea ? "sea_" : "";
        if (sea) Sh.SeaSetup(false); else Sh.Skirm();
        yield return .6f;
        Control[] Columns() => Walk(Sh.Root).Where(c => sea ? c is SeaPane : c is ArmyPane).OrderBy(c => c.GlobalPosition.X).ToArray();
        Dictionary<string, int> Army(int side) => Columns()[side] is SeaPane p ? p.S.Army : ((ArmyPane)Columns()[side]).S.Army;
        Dictionary<string, int>[] Saved() => sea ? Prefs.LoadLast<SeaMeet>("sea_meet").Army : Prefs.LoadLast<SkirmishCfg>("skirmish").Army;
        string Key(Dictionary<string, int> a) => string.Join(",", a.OrderBy(q => q.Key).Select(q => $"{q.Key}={q.Value}"));
        bool Synced() { var saved = Saved(); return saved.Length == 2 && saved[0] != null && saved[1] != null && Key(Army(0)) == Key(saved[0]) && Key(Army(1)) == Key(saved[1]); }
        IEnumerable<float> Click(int side, string label)
        {
            var button = Walk(Columns()[side]).OfType<Button>().First(b => b.Text == label && !b.Disabled);
            for (Node p = button.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(button);
            yield return .08f;
            foreach (var t in Tap(button.GetGlobalRect().GetCenter())) yield return t;
        }
        if (Columns().Length != 2) { Ok(false, mode + "没有两栏选兵"); yield break; }
        string right = Key(Army(1));
        Ok(Army(0).Count > 0 && right != "" && Synced(), mode + "首次打开双方有默认部队");
        foreach (var t in Click(0, "清空")) yield return t;
        Ok(Army(0).Count == 0 && Key(Army(1)) == right && Synced(), mode + "清空我军不动敌军");
        var move = Walk(Sh.Root).OfType<Button>().First(b => b.Text.StartsWith("我在") && !b.ButtonPressed);
        foreach (var t in Tap(move.GetGlobalRect().GetCenter())) yield return t;
        Ok(move.ButtonPressed && Army(0).Count == 0 && Key(Army(1)) == right && Synced(), mode + "换边仍为空");
        foreach (var t in Push(sea ? "开战" : "进入部署")) yield return t;
        if (Sh.State != Shell.St.Skirmish || Sh.OnSea != sea) { Ok(false, mode + "空名单不应开战"); yield break; }
        Ok(Army(0).Count == 0 && Synced(), mode + "空名单拦截开局");
        Sh.Rebuild(); yield return .6f;
        Ok(Army(0).Count == 0 && Key(Army(1)) == right && Synced(), mode + "重新打开仍为空");
        Shot(prefix + "clear");
        foreach (var t in Click(0, "＋")) yield return t;
        string left = Key(Army(0));
        Ok(Army(0).Values.Sum() == 1 && Key(Army(1)) == right && Synced(), mode + "清空后能重新加一支");
        foreach (var t in Click(1, "清空")) yield return t;
        Ok(Army(1).Count == 0 && Key(Army(0)) == left && Synced(), mode + "清空敌军不动我军");
        foreach (var t in Click(1, sea ? "轻舰" : "随机")) yield return t;
        Ok(Army(1).Count > 0 && Key(Army(0)) == left && Synced(), mode + "重新选择敌军预设");
        foreach (var t in Click(0, "均衡")) yield return t;
        Ok(Army(0).Values.Sum() > 1 && Army(1).Count > 0 && Synced(), mode + "两栏预设同步");
        yield return .5f;
        Shot(prefix + "refill");
    }
    // 假战报：n 方，每队 k 家
    static Report Fake(int n, int k)
    {
        var r = new Report { Many = n / k > 2, Head = n / k > 2 ? "第 3 名" : "胜利", Why = "英军打垮了对手", Map = "滑铁卢", State = n / k > 2 ? -1 : 1, T = 812 }; var rnd = new Random(3); string[] N = ["法兰西帝国", "英国", "罗马共和国", "日本", "德意志", "埃及", "苏联", "阿兹特克"], Q = ["法", "英", "罗马", "日", "德", "埃及", "苏", "阿兹特克"]; int me = n / k > 2 ? 2 : 0; for (int t = 0; t < n / k; t++) { var g = new Report.Group { Place = t + 1, Me = t == me / k }; r.Teams.Add(g); for (int i = t * k; i < t * k + k; i++) { var L = new List<float>(); float v = 1, end = MathF.Max(.2f, .8f - i * .11f); for (int j = 0; j < 160; j++) { L.Add(v); v = MathF.Max(end, v - (float)rnd.NextDouble() * .012f * (1 + i * .3f)); } g.Rows.Add(new Report.Row { I = i, Men0 = 4000 + i * 211, Lost = 900 + i * 430, Kills = 3000 - i * 310, Units = 14, Routed = i * 2 % 14, Value = 2600 + i * 700, Name = N[i], Nation = Q[i], Era = GameDb.Get.Eras[i * 2].Name, C = BrawlPage.Pal[i], Str = end, OutT = i > 2 && n > 2 ? 760 - i * 60 : -1, Me = i == me, Ally = i != me && i / k == me / k, Veh = i == 4 ? 3 : 0, Own = 21, Hist = L.ToArray(), Causes = [410 + i * 90, 220 + i * 70, 180, 40, 7] }); } g.Men0 = g.Rows.Sum(q => q.Men0); g.Lost = g.Rows.Sum(q => q.Lost); g.Kills = g.Rows.Sum(q => q.Kills); g.Str = g.Rows.Average(q => q.Str); g.Name = string.Join("、", g.Rows.Select(q => q.Nation)); }
        r.Top.Add(("第45团 1营", 412, 0, 88, false)); r.Top.Add(("第7胸甲骑兵团", 260, 0, 120, false)); r.Top.Add(("帝国近卫炮兵", 233, 2, 9, false)); return r;
    }

    // 队列年代：部署、画线、开战、点敌人、冲锋、炮击、提示
    IEnumerable<float> Old()
    {
        var P = Sh.Play; var R = Sh.Rig; yield return 1.5f; Shot("u_old_deploy"); int a = First(k => k.Cls == Cls.Inf); P.Focus(a); yield return 1.2f; float ox = P.S.B.U[a].X, oz = P.S.B.U[a].Z; foreach (var x in Drag(UnitAt(a), UnitAt(a) + new Vector2(150, 30), MouseButton.Left)) yield return x; Ok(M0.Hyp(P.S.B.U[a].X - ox, P.S.B.U[a].Z - oz) > 5, "部署时拖得动部队"); yield return .2f; Shot("u_old_drag"); To(new Vector2(R.Size.X / 2, R.Size.Y * .52f)); P.Restore(); yield return .1f; Ok(M0.Hyp(P.S.B.U[a].X - ox, P.S.B.U[a].Z - oz) < 2, "恢复布阵"); R.Go(R.X, R.Z, 330, R.Yaw, .62f); yield return 1.2f; Ky(Key.A, true); yield return .3f; Ok(P.Sel.Count > 3, "Ctrl+A 全选了 " + P.Sel.Count); Shot("u_old_all");
        P.Sel.Clear(); int got = 0; foreach (var i in P.Hud.Order()) if (P.U[i].Cls == Cls.Inf && got++ < 4) P.Sel.Add(i); P.Hud.Dirty(); var c = new Vector2(R.Size.X / 2, R.Size.Y * .47f); foreach (var x in Drag(c + new Vector2(-260, 10), c + new Vector2(260, -10), MouseButton.Right, false)) yield return x; Ok(P.Lining, "右键拖出一条线"); Shot("u_old_line"); Bt(MouseButton.Right, false); yield return .3f; Shot("u_old_line2");
        Ky(Key.Space); for (int i = 0; i < 200 && P.Deploy; i++) yield return .05f; Ok(!P.Deploy, "空格开战"); yield return .5f; P.SetSpeed(4); yield return 14; P.SetSpeed(1); int e = -1; float bd = 1e9f; for (int i = 0; i < P.U.Length; i++) if (!P.Friend(i) && P.Live(i) && P.S.Shown(i) && P.U[i].Cls == Cls.Inf) { float d = M0.Hyp(P.S.B.U[i].X - P.S.B.U[a].X, P.S.B.U[i].Z - P.S.B.U[a].Z); if (d < bd) { bd = d; e = i; } } Ok(e >= 0, "看见了敌人"); Shot("u_old_fight_wide"); if (e < 0) yield break;
        P.Sel.Clear(); P.Pick(a, false); P.Focus(e); yield return 1.4f; To(UnitAt(e)); yield return .5f; Ok(P.Hov == e, "鼠标指着敌人 " + P.Hov); Shot("u_old_judge"); foreach (var x in Tap(UnitAt(e), MouseButton.Right)) yield return x; yield return .4f; Ok(P.OrderOf(a).T == Ord.Attack && P.OrderOf(a).Target == e, "右键点敌人是进攻"); R.Go(P.S.B.U[a].X, P.S.B.U[a].Z, 150, R.Yaw, .42f); yield return 1.4f; Shot("u_old_attack");
        int g = First(k => k.Cls == Cls.Art); if (g >= 0) { P.Pick(g, false); R.Go(P.S.B.U[g].X, P.S.B.U[g].Z - 60, 260, R.Yaw, .6f); yield return 1.2f; Ky(Key.B); yield return .2f; Ok(P.Mode == Play.Md.Bomb, "B 进入炮击"); foreach (var x in Drag(c, c + new Vector2(70, 0), MouseButton.Left, false)) yield return x; Shot("u_old_bomb"); Bt(MouseButton.Left, false); yield return .5f; Ok(P.OrderOf(g).T == Ord.Bomb, "炮击命令下去了"); Shot("u_old_bomb2"); }
        Ky(Key.Space); yield return .3f; Ok(P.Paused, "空格暂停"); P.All(); yield return .4f; Shot("u_old_pause"); foreach (var x in Drag(new Vector2(200, 200), new Vector2(1100, 560), MouseButton.Left, false)) yield return x; Shot("u_old_box"); Bt(MouseButton.Left, false); yield return .2f; Ky(Key.Key1, true); yield return .3f; Shot("u_old_group"); Ky(Key.Space); To(new Vector2(900, 330)); R.Go(P.S.B.U[a].X, P.S.B.U[a].Z, 34, R.Yaw + .5f, .2f); yield return 1.6f; Shot("u_old_near"); P.Focus(a, true); Ky(Key.C); yield return 2; Shot("u_old_follow");
    }
    IEnumerable<float> Twice(Vector2 p)
    {
        To(p); yield return .05f;
        Bt(MouseButton.Left, true); Bt(MouseButton.Left, false); yield return .06f;
        Bt(MouseButton.Left, true); Bt(MouseButton.Left, false); yield return .12f;
    }
    // 镜头、框选、编队、卡片、小地图、快捷键：一样一样试，看状态对不对
    IEnumerable<float> Hands()
    {
        var P = Sh.Play; var R = Sh.Rig; var c = R.Size / 2; yield return 1; To(c); yield return .1f; Wheel(-40); yield return 1.8f; Ok(R.D < 5.3f, $"滚轮拉近到 {R.D:F1} 米"); Ok(R.Pos.Y > R.H(R.Pos.X, R.Pos.Z) + .8f, "贴地时镜头没有钻到地下"); Shot("u_in_5m"); Wheel(60); yield return 1.6f; Ok(R.D > 600, $"滚轮拉远到 {R.D:F0} 米"); float y0 = R.Tyaw, p0 = R.Tpitch; foreach (var x in Drag(c, c + new Vector2(180, -60), MouseButton.Middle)) yield return x; Ok(MathF.Abs(R.Tyaw - y0) > .5f && MathF.Abs(R.Tpitch - p0) > .05f, "中键拖动转镜头"); int a = First(k => k.Cls == Cls.Inf); ref var qa = ref P.S.B.U[a]; R.Jump(qa.X, qa.Z, 260, P.S.Setup.Factions[P.Me].HomeDir, .7f); yield return .3f;
        foreach (var x in Drag(new Vector2(20, 240), new Vector2(R.Size.X - 20, 660), MouseButton.Left)) yield return x; int box = P.Sel.Count; Ok(box >= 4 && P.Sel.All(P.Mine), "框选选中 " + box); foreach (var x in Tap(new Vector2(R.Size.X * .5f, 250))) yield return x; Ok(P.Sel.Count == 0, "点空地取消选中"); foreach (var x in Tap(UnitAt(a))) yield return x; Ok(P.Sel.Count == 1 && P.Sel.Contains(a), "点部队选中它"); yield return .5f;
        foreach (var x in Twice(UnitAt(a))) yield return x;
        Ok(R.Follow == a && P.Sel.SetEquals([a]), "部署时双击只跟随这支部队");
        Wheel(-1); yield return .55f; Ok(R.Follow == a && R.D < 100, "滚轮拉近仍保持跟随");
        Ky(Key.Escape); yield return .1f; Ok(R.Follow < 0 && P.Sel.SetEquals([a]), "Esc 先松开跟随，保留选中");
        To(UnitAt(a)); yield return .05f; Bt(MouseButton.Left, true, alt: true); Bt(MouseButton.Left, false, alt: true); yield return .1f;
        Ok(R.Follow < 0 && P.Sel.Count > 1 && P.Sel.All(i => Txt.ClassName(P.U[i].K) == Txt.ClassName(P.U[a].K)), "Alt 单击选同类 " + P.Sel.Count);
        // 部署暂停时只改画面快照，模拟看见敌人后又失去视野。
        int foe = First(k => k.Cls == Cls.Inf, false); var fe = P.S.B.U[foe]; bool see = P.S.SeeAll;
        P.Pick(a, false); P.S.SeeAll = true; R.Jump(fe.X, fe.Z, 140, R.Yaw, .65f); yield return .35f;
        foreach (var x in Twice(UnitAt(foe))) yield return x;
        Ok(R.Follow == foe && P.Sel.SetEquals([a]), "双击可见敌军只观察，保留我方选中");
        P.S.SeeAll = false; P.S.B.U[foe].SeenBy = 0; yield return .12f; Ok(R.Follow < 0, "敌军脱离视野自动松开");
        P.S.B.U[foe].SeenBy = fe.SeenBy; P.S.SeeAll = see; R.Jump(P.S.B.U[a].X, P.S.B.U[a].Z, 260, R.Yaw, .7f); yield return .35f;
        var cards = Walk(Sh.Root).Where(k => k.GetParent() is CardBar && k is not HBoxContainer).OrderBy(k => k.GlobalPosition.X).ToList(); foreach (var x in Tap(cards[0].GetGlobalRect().GetCenter())) yield return x; Ok(P.Sel.Count == 1 && R.Follow < 0, "点卡片选中一支"); int card = P.Sel.First();
        Bt(MouseButton.Left, true, ctrl: true); Bt(MouseButton.Left, false, ctrl: true); yield return .1f; Ok(P.Sel.Count == 0 && R.Follow < 0, "紧接着 Ctrl 单击兵卡只减选");
        foreach (var x in Twice(cards[0].GetGlobalRect().GetCenter())) yield return x;
        Ok(P.Sel.SetEquals([card]) && R.Follow == card, "双击兵卡持续跟随"); Ky(Key.Y); yield return .1f; Ok(R.Follow < 0, "Y 松开兵卡跟随");
        R.Jump(P.S.B.U[a].X, P.S.B.U[a].Z, 260, R.Yaw, .7f); yield return .3f;
        foreach (var x in Tap(cards[2].GetGlobalRect().GetCenter(), MouseButton.Left, true)) yield return x; Ok(P.Sel.Count == 2, "按住 Shift 点卡片加选"); Ky(Key.Key4, true); yield return .2f; foreach (var x in Tap(new Vector2(R.Size.X * .5f, 250))) yield return x; Ky(Key.Key1, false, true); yield return .1f; Ok(P.Sel.Count > 0, "Shift+1 选回第一队 " + P.Sel.Count); foreach (var x in Push("骑兵")) yield return x; Ok(P.Sel.Count > 0 && P.Sel.All(i => P.U[i].Cls == Cls.Cav), "点队名选骑兵 " + P.Sel.Count); { int[] Z() => P.Groups.L.Select(g => g.Ids.Count).ToArray(); string J(int[] z) => string.Join(",", z); var k = Z(); foreach (var x in Drag(cards[^2].GetGlobalRect().GetCenter(), cards[0].GetGlobalRect().GetCenter(), MouseButton.Left)) yield return x; yield return .2f; Shot("u_in_group"); var z = Z(); Ok(z.Length == k.Length && z.Zip(k, (p, q) => Math.Abs(p - q)).Sum() == 2, $"拖卡片换队 {J(k)} → {J(z)}"); var up = new Vector2(R.Size.X * .5f, 420); foreach (var x in Drag(cards[4].GetGlobalRect().GetCenter(), up, MouseButton.Left)) yield return x; yield return .2f; Ok(P.Groups.L.Count == k.Length + 1, $"拖到空处单独成队 {J(Z())}"); }
        Ky(Key.Tab); yield return .1f; Ok(P.Sel.Count == 1, "Tab 选下一支"); P.Pick(a, false); Ky(Key.Key2); yield return .2f; Ok(P.S.B.U[a].Form == Form.Column, "部署时 2 变纵队"); Ky(Key.Space); for (int i = 0; i < 200 && P.Deploy; i++) yield return .05f; yield return .4f; Ok(!P.Deploy && P.S.B.U[a].Form == Form.Column, "开战后还是纵队"); Ky(Key.Key1); yield return .4f; Ok(P.S.B.U[a].Form is Form.Line or Form.Skirm, "1 变横队"); bool run = P.RunPref[a]; Ky(Key.R); yield return .1f; Ok(P.RunPref[a] != run, "R 换跑步"); Ky(Key.F); yield return .3f; Ok(!P.S.B.U[a].Will, "F 停止射击"); Ky(Key.F); yield return .3f; Ok(P.S.B.U[a].Will, "F 恢复射击"); Ky(Key.V); yield return .3f; Ok(P.S.B.U[a].Volley, "V 齐射"); Ky(Key.C); yield return .1f; Ok(P.Mode == Play.Md.Charge, "C 等着点目标"); Ky(Key.Escape); yield return .1f; Ok(P.Mode == Play.Md.No && P.Sel.Contains(a), "Esc 先取消瞄准"); Ky(Key.Y); yield return .2f; Ok(R.Follow == a, "Y 跟随"); Ky(Key.Y); yield return .1f; Ok(R.Follow < 0, "Y 松开"); Ky(Key.Equal); yield return .1f; Ok(P.Speed == 2, "＋ 两倍快"); Ky(Key.Minus); yield return .1f; Ok(P.Speed == 1, "－ 回到平常");
        R.Jump(P.S.B.U[a].X, P.S.B.U[a].Z, 145, R.Yaw, .65f); yield return .45f;
        var pos = UnitAt(a); var flag = Enumerable.Range(1, 200).Select(y => pos - new Vector2(0, y)).Where(pt => P.Hud.Flags.At(pt) == a).ToArray();
        Ok(flag.Length > 0, "找到战场上的旗标");
        foreach (var x in Twice(flag.Length > 0 ? flag[flag.Length / 2] : pos)) yield return x;
        Ok(R.Follow == a && P.Sel.SetEquals([a]), "开战后双击旗标跟随");
        float fx = R.Tx, fz = R.Tz;
        var mm = Walk(Sh.Root).OfType<MiniMap>().First().GetGlobalRect(); foreach (var x in Tap(mm.Position + mm.Size * new Vector2(.5f, .5f), MouseButton.Right)) yield return x; yield return .3f; var o = P.OrderOf(a); Ok(o.T == Ord.Move && M0.Hyp(o.X, o.Z) < 25, $"小地图右键下令 {o.T} {o.X:F0},{o.Z:F0}");
        for (int j = 0; j < 50 && M0.Hyp(R.X - fx, R.Z - fz) < 2; j++) yield return .1f;
        float moved = M0.Hyp(R.X - fx, R.Z - fz);
        Ok(R.Follow == a && moved > .5f && M0.Hyp(R.X - P.S.B.U[a].X, R.Z - P.S.B.U[a].Z) < 3, $"行军中镜头跟着走了 {moved:F1} 米");
        Shot("u_follow");
        foreach (var x in Tap(mm.Position + mm.Size * new Vector2(.25f, .25f))) yield return x; Ok(R.Follow < 0 && M0.Hyp(R.Tx + 310, R.Tz + 310) < 25, $"小地图左键松开跟随并移镜头 {R.Tx:F0},{R.Tz:F0}"); Ky(Key.X); yield return .4f; Ok(P.S.B.U[a].Ord is Ord.Halt or Ord.Hold, "X 停下"); Ky(Key.Escape); yield return .1f; Ok(P.Sel.Count == 0, "Esc 取消选中"); Ky(Key.Escape); yield return .3f; Ok(Sh.HasPop && P.Paused, "再按 Esc 打开设置，仗停住"); Ky(Key.Escape); yield return .2f; Ok(!Sh.HasPop && !P.Paused, "关掉设置接着打");
    }
    // 近现代：掩体预告、房子、压制、飞机、车
    IEnumerable<float> New(string tag)
    {
        var P = Sh.Play; var R = Sh.Rig; yield return 1; Shot($"u_{tag}_deploy"); int a = First(k => k.Cls == Cls.Inf); P.Pick(a, false); P.Focus(a); yield return 1.2f; To(new Vector2(R.Size.X * .56f, R.Size.Y * .42f)); yield return .7f; Shot($"u_{tag}_cover"); Ky(Key.Space); for (int i = 0; i < 100 && P.Deploy; i++) yield return .05f; yield return .4f;
        // 离得最近、有房间的房子
        int h = -1; float bd = 1e9f; foreach (var H in P.S.Land.Houses) if (H.Rooms != null) { float d = M0.Hyp(H.X - P.S.B.U[a].X, H.Z - P.S.B.U[a].Z); if (d < bd) { bd = d; h = H.I; } } if (h >= 0) { var H = P.S.Land.Houses[h]; R.Jump(H.X, H.Z, 80, R.Yaw, .5f); yield return .4f; To(At(H.X, H.Z, H.H * .5f)); yield return .5f; Ok(P.HovHouse == h || P.HovHouse >= 0, "指着房子 " + P.HovHouse); Shot($"u_{tag}_house"); foreach (var x in Tap(_m, MouseButton.Right)) yield return x; yield return .3f; Ok(P.OrderOf(a).T == Ord.Garrison, "右键进驻房子"); }
        Ky(Key.T); yield return .3f; if (P.Mode == Play.Md.Air) { R.Jump(0, 0, 420, R.Yaw, .8f); yield return .3f; foreach (var x in Drag(new Vector2(700, 470), new Vector2(860, 380), MouseButton.Left, false)) yield return x; Shot($"u_{tag}_air"); Bt(MouseButton.Left, false); yield return 2.5f; Shot($"u_{tag}_air2"); } P.SetSpeed(4); yield return 3; P.SetSpeed(1); P.All(); yield return .3f; R.Go(P.S.B.U[a].X, P.S.B.U[a].Z - 60, 300, R.Yaw, .6f); yield return 1.4f; Shot($"u_{tag}_fight"); int v = First(k => k.Cls == Cls.Veh); if (v >= 0) { P.Pick(v, false); P.Focus(v); yield return 1.3f; foreach (var x in Push("兵种")) yield return x; yield return .3f; Shot($"u_{tag}_veh"); foreach (var x in Push("兵种")) yield return x; } P.Pick(a, false); P.Focus(a); R.Td = 40; yield return 1.5f; Shot($"u_{tag}_near"); int q = First(k => k.Hel); if (q >= 0) { P.Pick(q, false); P.Focus(q); yield return 1.5f; Shot($"u_{tag}_hel"); }
    }
    IEnumerable<float> Eight()
    {
        var P = Sh.Play; var R = Sh.Rig; yield return 1; R.Go(0, 60, 620, R.Yaw, .95f); yield return 1.3f; Shot("u_8_deploy"); Ky(Key.Space); yield return .5f; P.SetSpeed(4); yield return 12; Shot("u_8_mid"); P.S.SeeAll = true; yield return .5f; Shot("u_8_all"); P.S.SeeAll = false; for (int i = 0; i < 700 && Sh.State != Shell.St.Result; i++) { P.SetSpeed(4); yield return .3f; } Ok(Sh.State == Shell.St.Result, "打完出战报"); yield return .5f; Shot("u_8_result"); foreach (var x in Push("看看战场")) yield return x; yield return .5f; Shot("u_8_look"); foreach (var x in Push("回到战报")) yield return x; yield return .3f; Ok(Sh.State == Shell.St.Result, "回到战报");
    }
    // 照着玩家的样子从主菜单玩四场：遭遇战、一对一、二对二、八方。真鼠标真按钮；每次回主菜单都数一遍节点和显存
    IEnumerable<float> Session()
    {
        var N0 = new List<(int n, double mb)>(); bool two = M.Args.ContainsKey("two");
        IEnumerable<float> Home(string how) { if (how != null) foreach (var x in Push(how)) yield return x; for (int i = 0; i < 200 && Sh.State != Shell.St.Menu; i++) yield return .05f; Ok(Sh.State == Shell.St.Menu && Sh.Play == null, "回到主菜单"); yield return 1.2f; GC.Collect(); GC.WaitForPendingFinalizers(); yield return .5f; N0.Add(((int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), (RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed)) / 1e6)); // 总显存里还有驱动成块预留的，会上下跳，不算数
            GD.Print($"菜单 {N0.Count}：贴图 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) / 1e6:0.0} 缓冲 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) / 1e6:0.0} 显存 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:0.0} MB，资源 {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)} 对象 {Performance.GetMonitor(Performance.Monitor.ObjectCount)}，托管 {GC.GetTotalMemory(true) / 1e6:0} MB"); }
        IEnumerable<float> Fight() { Ky(Key.Space); for (int i = 0; i < 300 && Sh.Play.Deploy; i++) yield return .05f; Ok(!Sh.Play.Deploy, "开战"); yield return 1; }
        // 把 keep 以外的队都打垮，让真的裁判来判
        IEnumerable<float> End(int keep, string shot) { var P = Sh.Play; P.S.Host.Post(b => { foreach (var u in b.Units) if (b.Fac[u.Fac].Team != keep) { u.State = UState.Rout; u.Morale = 0; } }); P.SetSpeed(4); for (int i = 0; i < 400 && Sh.State != Shell.St.Result; i++) yield return .1f; Ok(Sh.State == Shell.St.Result, "分出胜负，出战报"); yield return .6f; Shot(shot); }
        foreach (var x in Push("遭遇战")) yield return x; yield return 1; foreach (var x in Push(M.Arg("era", "拿破仑战争"))) yield return x; yield return .5f; foreach (var x in Push("进入部署")) yield return x; foreach (var x in Loaded()) yield return x; { var P = Sh.Play; var R = Sh.Rig; var c = R.Size / 2; yield return 1.5f; int a = First(k => k.Cls == Cls.Inf); var h0 = P.S.B.U[a]; R.Jump(h0.X, h0.Z, 260, P.S.Setup.Factions[P.Me].HomeDir, .7f); yield return .4f;
            foreach (var x in Tap(UnitAt(a))) yield return x; Ok(P.Sel.Count == 1 && P.Sel.Contains(a), "点选一支"); foreach (var x in Drag(UnitAt(a), UnitAt(a) + new Vector2(60, 50), MouseButton.Left)) yield return x; Ok(M0.Hyp(P.S.B.U[a].X - h0.X, P.S.B.U[a].Z - h0.Z) > 3, "左键拖着挪地方"); foreach (var x in Push("恢复布阵")) yield return x; yield return .2f; Ok(M0.Hyp(P.S.B.U[a].X - h0.X, P.S.B.U[a].Z - h0.Z) < 2, "恢复布阵"); foreach (var x in Fight()) yield return x; P.S.SeeAll = true;
            q0(P, a, out float ax, out float az); R.Jump(ax, az, 260, R.Yaw, .7f); yield return .4f; P.Sel.Clear(); foreach (var x in Drag(new Vector2(20, 250), new Vector2(R.Size.X - 20, 640), MouseButton.Left)) yield return x; Ok(P.Sel.Count > 1, "框选 " + P.Sel.Count); foreach (var x in Tap(UnitAt(a))) yield return x; foreach (var x in Tap(UnitAt(a) + new Vector2(10, -170), MouseButton.Right)) yield return x; yield return .3f; Ok(P.OrderOf(a).T == Ord.Move, "右键走过去 " + P.OrderOf(a).T); yield return 4; q0(P, a, out float bx, out float bz); Ok(M0.Hyp(bx - ax, bz - az) > 1.5f || M.Args.ContainsKey("real"), $"真的走了 {M0.Hyp(bx - ax, bz - az):F1} 米"); Shot("u_s_move");
            foreach (var x in Drag(c + new Vector2(-160, -60), c + new Vector2(160, -110), MouseButton.Right)) yield return x; yield return .3f; { var o = P.OrderOf(a); Ok(o.T == Ord.Move && o.HasDir && o.Face, $"右键拖一条线：朝向 {o.Dir:F2}，正面 {o.Files} 人"); } Ky(Key.Key2); yield return .4f; Ok(P.S.B.U[a].Form == Form.Column, "2 纵队"); Ky(Key.Key1); yield return .4f; Ok(P.S.B.U[a].Form is Form.Line or Form.Skirm, "1 横队"); Ky(Key.F); yield return .3f; Ok(!P.S.B.U[a].Will, "F 停火"); Ky(Key.F); yield return .3f; Ok(P.S.B.U[a].Will, "F 自由射击"); Ky(Key.X); yield return .3f; Ok(P.S.B.U[a].Ord is Ord.Halt or Ord.Hold, "X 停下");
            int e = First(k => k.Cls == Cls.Inf, false); q0(P, e, out float ex, out float ez); R.Jump(ex, ez, 200, R.Yaw, .7f); yield return .5f; foreach (var x in Tap(UnitAt(e), MouseButton.Right)) yield return x; yield return .3f; Ok(P.OrderOf(a).T == Ord.Attack && P.OrderOf(a).Target == e, "右键点敌人是进攻"); Shot("u_s_attack");
            Ky(Key.Space); yield return .2f; float t0 = P.S.B.T; yield return .6f; Ok(P.Paused && P.S.B.T - t0 < .11f, "空格暂停，时间不走"); foreach (var x in Tap(R.Size / 2 + new Vector2(200, 60), MouseButton.Right)) yield return x; yield return .3f; Ok(P.OrderOf(a).T is Ord.Move or Ord.Garrison, "暂停时照样下令"); Ky(Key.Space); foreach (int v in new[] { 1, 2, 4 }) { foreach (var x in Push(v + "×")) yield return x; yield return .3f; float s0 = P.S.B.T; ulong w0 = Time.GetTicksMsec(); yield return 1.5f; float r = (P.S.B.T - s0) / ((Time.GetTicksMsec() - w0) * .001f); Ok(MathF.Abs(r - v) < .25f * v, $"{v} 倍速，实际 {r:F2} 倍"); } P.S.SeeAll = false; foreach (var x in End(P.S.Setup.Factions[P.Me].Team, "u_s_result")) yield return x; } foreach (var x in Push("看看战场")) yield return x; yield return .5f; foreach (var x in Push("回到战报")) yield return x; yield return .3f; foreach (var x in Home("主菜单")) yield return x;
        if (two) for (int i = 0; i < 4; i++) { foreach (var x in Push("大乱斗")) yield return x; yield return .6f; foreach (var x in Push("2v2")) yield return x; yield return .4f; foreach (var x in Push("进入部署")) yield return x; foreach (var x in Loaded()) yield return x; foreach (var x in Fight()) yield return x; Sh.Play.SetSpeed(4); yield return 4; Ky(Key.Escape); yield return .5f; foreach (var x in Home("回主菜单")) yield return x; } // two：同一仗连打四回，看显存是不是一直涨
        else foreach (var (b, n, tm, shot) in new[] { ("1v1", 2, 2, "11"), ("2v2", 4, 2, "22"), ("8 方", 8, 8, "8") })
        {
            foreach (var x in Push("大乱斗")) yield return x; yield return 1; foreach (var x in Push(b)) yield return x; yield return .8f; if (n == 2) { foreach (var x in Push("我攻敌守")) yield return x; yield return .3f; } foreach (var x in Push("进入部署")) yield return x; foreach (var x in Loaded()) yield return x; var P = Sh.Play; Ok(P.S.Setup.Factions.Count == n && P.S.Setup.Factions.Select(f => f.Team).Distinct().Count() == tm, $"{b}：{P.S.Setup.Factions.Count} 方 {tm} 队，规则 {P.S.Setup.Rule}，{string.Join("、", P.S.Setup.Factions.Select(f => f.Nation + "/" + f.Era))}"); yield return 1.5f; Shot("u_s_" + shot); foreach (var x in Fight()) yield return x; P.SetSpeed(2); P.All(); yield return 5; Shot("u_s_" + shot + "f"); if (n == 2) { Ky(Key.Escape); yield return .1f; Ky(Key.Escape); yield return .4f; Ok(Sh.HasPop, "Esc 打开设置"); foreach (var x in Home("回主菜单")) yield return x; } else { foreach (var x in End(P.S.Setup.Factions[P.Me].Team, "u_s_" + shot + "r")) yield return x; foreach (var x in Home("主菜单")) yield return x; }
        }
        Ok(N0.All(q => q.n == N0[0].n), "每次回主菜单的节点数 " + string.Join("、", N0.Select(q => q.n))); Ok(N0[^1].mb < N0[0].mb + 12, "贴图加缓冲 " + string.Join("、", N0.Select(q => $"{q.mb:0}")) + " MB");
        void q0(Play P, int i, out float x, out float z) { x = P.S.B.U[i].X; z = P.S.B.U[i].Z; }
    }
    // 镜头贴着街面满城跑：不许钻地、不许进屋、不许一帧跳一截；滚轮朝着鼠标指的地方缩放
    IEnumerable<float> Fly()
    {
        var P = Sh.Play; var R = Sh.Rig; var G = P.S.Ground; foreach (float d in new float[] { 5, 9, 16, 40, 120 })
        {
            int n = 0, inside = 0; float low = 1e9f, jump = 0, worst = 0; R.Jump(-260, 60, d, .5f, d < 20 ? .12f : .3f); yield return .3f; var last = R.Pos; ulong t0 = Time.GetTicksMsec(), tl = t0; while (Time.GetTicksMsec() - t0 < 7000)
            {
                ulong t = Time.GetTicksMsec(); float dt = Math.Clamp((t - tl) * .001f, .001f, .05f); tl = t; R.Pan(MathF.Sin((t - t0) * .0011f) * 30 * dt, 34 * dt); R.Turn(MathF.Sin((t - t0) * .0007f) * 1.2f * dt); yield return 0; n++; var p = R.Pos; low = MathF.Min(low, p.Y - R.H(p.X, p.Z)); int b = G.InBox(p.X, p.Z); if (b >= 0 && p.Y < G.Boxes[b].Y + G.Boxes[b].H) { inside++; worst = MathF.Max(worst, G.Boxes[b].Y + G.Boxes[b].H - p.Y); } jump = MathF.Max(jump, MathF.Abs(p.Y - last.Y) / MathF.Max(dt, 1 / 144f)); last = p;
            }
            Ok(inside == 0 && low > .85f, $"相距 {d} 米飞过全城 {n} 帧：进屋 {inside} 帧（最深 {worst:F1} 米），离地最低 {low:F2} 米，升降最快 {jump:F0} 米/秒"); if (d < 20) Shot("u_cam" + (int)d);
        }
        R.Jump(0, 0, 500, 2.2f, .8f); yield return .4f; var m = new Vector2(R.Size.X * .7f, R.Size.Y * .35f); To(m); yield return .1f; R.Pick(m, out var w); float d0 = R.D, back = 0; for (int i = 0; i < 26; i++) { Wheel(-1); for (int k = 0; k < 4; k++) { yield return 0; back = MathF.Max(back, R.D - d0); d0 = R.D; } } yield return 1; var q = R.Proj(w); Ok(back < .01f && q.Z > 0 && new Vector2(q.X, q.Y).DistanceTo(R.Size / 2) < R.Size.Y * .5f, $"朝鼠标缩放到 {R.D:F1} 米，原来指着的地方离鼠标 {new Vector2(q.X, q.Y).DistanceTo(m):F0} 像素，一路没有往回跳"); Shot("u_cam_zoom");
    }
    // 同一套标记在各种地面、天气、时辰下看得清不清：布阵、全选、敌人、炮击圈，近中远
    IEnumerable<float> Marks(string g)
    {
        var P = Sh.Play; var R = Sh.Rig; int a = First(k => k.Cls == Cls.Inf); var q = P.S.B.U[a]; float yaw = P.S.Setup.Factions[P.Me].HomeDir; yield return .5f; R.Jump(q.X, q.Z, 330, yaw, .62f); P.Sel.Clear(); int n = 0; foreach (var i in P.Hud.Order()) if (P.U[i].Cls == Cls.Inf && n++ < 3) P.Sel.Add(i); P.Hud.Dirty(); var c = R.Size / 2; yield return .6f; foreach (var x in Drag(c + new Vector2(-240, 20), c + new Vector2(240, -20), MouseButton.Right, false)) yield return x; Shot($"u_{g}_line"); Bt(MouseButton.Right, false); yield return .2f; Ky(Key.Space); for (int i = 0; i < 200 && P.Deploy; i++) yield return .05f; P.SetSpeed(4); yield return M.Num("run", 9); P.SetSpeed(1); P.S.SeeAll = true; Ok(Sh.State == Shell.St.Battle, "仗还在打"); q = P.S.B.U[a]; P.All(); To(new Vector2(c.X, 200)); R.Jump(q.X, q.Z, 60, yaw + .3f, .3f); yield return 1; Shot($"u_{g}_60"); R.Jump(q.X, q.Z, 170, yaw, .5f); yield return .8f; Shot($"u_{g}_170"); int gun = First(k => k.Cls == Cls.Art && !k.Mg); if (gun >= 0) { P.Pick(gun, false); Ky(Key.B); yield return .1f; } R.Jump(q.X, q.Z, 520, yaw, .85f); To(c + new Vector2(60, -60)); yield return .8f; Shot($"u_{g}_520"); Ky(Key.Escape); int e = -1; float bd = 1e9f; for (int i = 0; i < P.U.Length; i++) if (!P.Friend(i) && P.Live(i)) { float d = M0.Hyp(P.S.B.U[i].X - q.X, P.S.B.U[i].Z - q.Z); if (d < bd) { bd = d; e = i; } } if (e >= 0) { P.Pick(a, false); R.Jump(P.S.B.U[e].X, P.S.B.U[e].Z, 90, yaw, .4f); yield return .8f; To(UnitAt(e)); yield return .7f; Shot($"u_{g}_foe"); }
    }
    // H 键：派一个班进最近的多层房子，等人站好，逐层看
    IEnumerable<float> Peel()
    {
        var P = Sh.Play; var R = Sh.Rig; yield return .5f; int a = First(k => k.Cls == Cls.Inf); ref var q = ref P.S.B.U[a]; int h = -1; float bd = 1e9f; foreach (var H in P.S.Land.Houses) if (H.Rooms is { Hull: false } && !H.Ruined && H.Rooms.Fl.Length >= (int)M.Num("nf", 2)) { float d = M0.Hyp(H.X - q.X, H.Z - q.Z); if (d < bd) { bd = d; h = H.I; } } Ok(h >= 0, $"找到一座 {(h >= 0 ? P.S.Land.Houses[h].Rooms.Fl.Length : 0)} 层的房子，{bd:F0} 米"); if (h < 0) yield break; var G = P.S.Land.Houses[h]; Ky(Key.Space); for (int i = 0; i < 100 && P.Deploy; i++) yield return .05f;
        R.Jump(G.X, G.Z, M.Num("d", 34), R.Yaw + .5f, .75f); To(new Vector2(60, 300)); yield return 1.2f; Shot("u_peel0"); To(At(G.X, G.Z, 2)); yield return .3f; P.Pick(a, false); yield return 1.6f; Ok(P.Peeling, "鼠标停在房子上自动剖开"); Shot("u_peel1"); P.S.Host.Post(b => { var u = b.Units[a]; for (int i = u.O; i < u.O + u.N0; i++) { b.M.X[i] += G.X - u.X; b.M.Z[i] += G.Z - u.Z; } u.X = G.X; u.Z = G.Z; var o = Order.Of(Ord.Garrison); o.House = h; o.X = G.X; o.Z = G.Z; b.Cmd(u, o); }); yield return 14; To(new Vector2(60, 300)); yield return .4f; Ok(P.InfoOf(a).InH == h, "班进了房子 " + P.InfoOf(a).InH); yield return 1; Shot("u_peel2"); for (int k = 0; k < G.Rooms.Fl.Length; k++) { Ky(Key.H); yield return 1.3f; Shot("u_peel_h" + k); } Ky(Key.H); yield return 1; Ok(!P.Peeling, "看完合上"); Shot("u_peel3"); Ky(Key.H); yield return 1.2f; Ok(P.Peeling == (P.InfoOf(a).InH == h), "再按恢复自动"); R.Go(G.X, G.Z, 90, R.Yaw, .8f); yield return 1.5f; Shot("u_peel4");
    }
    // 从主菜单走一整圈，中间换画质、换界面大小，最后回主菜单
    IEnumerable<float> Flow()
    {
        foreach (var x in Push("遭遇战")) yield return x; yield return 1; foreach (var x in Push("进入部署")) yield return x; foreach (var x in Loaded()) yield return x; Ky(Key.Escape); yield return .4f; Ok(Sh.HasPop, "Esc 打开设置"); Shot("u_flow_set"); foreach (var x in Push("流畅")) yield return x; foreach (var x in Push("好了")) yield return x; yield return .5f; Shot("u_flow_busy"); for (int i = 0; i < 400 && Sh.Play.S.Q.Level != 0; i++) yield return .05f; yield return .6f; Ok(Sh.Play.S.Q.Level == 0, "换了画质，仗还在"); Shot("u_flow_low"); Prefs.UiScale = 150; Prefs.ApplyScale(GetWindow()); Sh.Rebuild(); yield return .6f; Shot("u_flow_150"); Ok(MathF.Abs(Look.Scale - 1.5f) < .01f, "界面放大到 150%"); Prefs.UiScale = 0; Prefs.ApplyScale(GetWindow()); Sh.Rebuild(); yield return .4f; Ky(Key.Space); yield return 1.5f; Ok(!Sh.Play.Deploy, "开战"); Sh.Leave(true); yield return .5f; Ok(Sh.State == Shell.St.Menu, "回到主菜单"); yield return 3; Shot("u_flow_menu"); foreach (var x in Push("大乱斗")) yield return x; yield return .8f; Ky(Key.Escape); yield return .3f; Ok(Sh.State == Shell.St.Menu, "Esc 回主菜单");
    }
    // 量界面每帧花多久、分配多少
    IEnumerable<float> Bench()
    {
        var P = Sh.Play; var R = Sh.Rig; Ky(Key.Space); yield return 1; P.SetSpeed(1); if (!P.Obs) P.All(); R.Go(0, 60, M.Num("d", 520), R.Yaw, .8f); yield return 4; long g0 = GC.GetTotalAllocatedBytes(); int c0 = GC.CollectionCount(0), c2 = GC.CollectionCount(2); int n = 0; double sum = 0, sum2 = 0, worst = 0; ulong t = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t < M.Num("sec", 6) * 1000) { n++; sum += P.LastMs; sum2 += P.InMs; worst = Math.Max(worst, P.LastMs + P.InMs); if (n % 40 == 0) To(new Vector2(500 + n % 400, 300 + n % 200)); yield return 0; } var vp = GetViewport().GetViewportRid(); double el = Time.GetTicksMsec() - t; GD.Print($"旗标 {P.Hud.Flags.Shown} 面，选中 {P.Sel.Count}；每帧 {el / n:F2} ms；界面 {sum / n:F3} ms，输入和镜头 {sum2 / n:F3} ms，最慢一帧 {worst:F2} ms；分配 {(GC.GetTotalAllocatedBytes() - g0) / 1024.0 / n:F1} KB/帧（含模拟），回收 {GC.CollectionCount(0) - c0} 次、大的 {GC.CollectionCount(2) - c2} 次；显卡 {RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp):F2} ms，显存 {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:F0} MB"); Shot("u_bench");
    }
}
