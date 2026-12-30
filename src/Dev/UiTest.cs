using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Ui;
using Era.View;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.Dev;

// 界面测试：dev=UiTest scene=menu|setup|brawl|pages|old|ww|cw|brawl8|flow|bench out=目录。假的地面和脑子见 UiDemo.cs
// 鼠标键盘全部用注入的事件，走的是和真人一样的路
public partial class UiTest : Node, IDev
{
    Main M; Shell Sh; IEnumerator<float> _it; float _w; Vector2 _m = new(800, 450); MouseButtonMask _mask; string _out; int _bad; readonly List<string> _log = [];
    public void Start(Main m)
    {
        M = m; _out = m.Arg("out", ProjectSettings.GlobalizePath("res://shots")); if (!m.Args.ContainsKey("real")) { Registry.Init(); Battle.Brains.Insert(0, (b, u) => new DemoBrain(b, u)); Battle.Mods.Add(b => new DemoJudge(b)); if (!m.Args.ContainsKey("land")) Loader.Extra = s => s.Add(new FakeLand()); }
        if (m.Args.ContainsKey("scale")) Prefs.UiScale = (int)m.Num("scale", 0); Sh = new Shell { Only = m.Args.ContainsKey("hand") ? -1 : Dev }; m.AddChild(Sh); Sh.Start(m); _it = Script(m.Arg("scene", "menu"));
    }
    public void Frame(double dt) { if ((_w -= (float)dt) > 0) return; try { if (_it.MoveNext()) { _w = _it.Current; return; } } catch (Exception e) { GD.PushError(e.ToString()); _bad++; } GD.Print(_bad == 0 ? "界面测试通过" : $"界面测试有 {_bad} 处不对"); foreach (var s in _log) GD.Print("  " + s); _w = 1e9f; GetTree().Quit(_bad > 0 ? 1 : 0); }
    void Ok(bool b, string t) { _log.Add((b ? "对  " : "不对  ") + t); if (!b) _bad++; }

    // 真鼠标要是停在窗口上会来捣乱：不是自己发的就吞掉，再把假鼠标放回原处
    const int Dev = 77; public override void _Input(InputEvent e) { if (e.Device != Dev && !M.Args.ContainsKey("hand")) { GetViewport().SetInputAsHandled(); if (e is InputEventMouseMotion) Ev(new InputEventMouseMotion { Position = _m * Look.Scale, GlobalPosition = _m * Look.Scale, ButtonMask = _mask }); return; } if (M.Args.ContainsKey("ev")) GD.Print($"{Time.GetTicksMsec()} {e.AsText()} {(e as InputEventMouse)?.Position} 指着 {GetViewport().GuiGetHoveredControl()?.GetPath()}"); }
    // ---- 假手 ----
    void Ev(InputEvent e) { e.Device = Dev; Input.ParseInputEvent(e); }
    void To(Vector2 p) { var q = p * Look.Scale; Ev(new InputEventMouseMotion { Position = q, GlobalPosition = q, Relative = q - _m * Look.Scale, ButtonMask = _mask }); _m = p; }
    void Bt(MouseButton b, bool down, bool shift = false, bool ctrl = false) { var bit = b switch { MouseButton.Left => MouseButtonMask.Left, MouseButton.Right => MouseButtonMask.Right, _ => MouseButtonMask.Middle }; _mask = down ? _mask | bit : _mask & ~bit; var q = _m * Look.Scale; Ev(new InputEventMouseButton { Position = q, GlobalPosition = q, ButtonIndex = b, Pressed = down, ButtonMask = _mask, ShiftPressed = shift, CtrlPressed = ctrl, Factor = 1 }); }
    void Ky(Key k, bool ctrl = false, bool shift = false) { foreach (var d in new[] { true, false }) Ev(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d, CtrlPressed = ctrl, ShiftPressed = shift }); }
    void Wheel(int n) { for (int i = 0; i < Math.Abs(n); i++) Ev(new InputEventMouseButton { Position = _m * Look.Scale, GlobalPosition = _m * Look.Scale, ButtonIndex = n < 0 ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Factor = 1 }); }
    IEnumerable<float> Tap(Vector2 p, MouseButton b = MouseButton.Left, bool shift = false) { To(p); yield return .04f; Bt(b, true, shift); yield return .03f; Bt(b, false, shift); yield return .06f; }
    IEnumerable<float> Drag(Vector2 a, Vector2 b, MouseButton k, bool drop = true) { To(a); yield return .04f; Bt(k, true); yield return .03f; for (int i = 1; i <= 8; i++) { To(a.Lerp(b, i / 8f)); yield return .02f; } yield return .15f; if (drop) { Bt(k, false); yield return .06f; } }
    // 找一个写着这几个字的按钮
    IEnumerable<Control> Walk(Node n) { foreach (var c in n.GetChildren()) { if (c is Control { Visible: false }) continue; if (c is Control k) yield return k; foreach (var q in Walk(c)) yield return q; } }
    Control Find(string t) { var L = Walk(Sh.Root).ToList(); return L.LastOrDefault(c => c is Button b && b.Text == t) ?? L.LastOrDefault(c => c is Button b && b.Text.Contains(t)) ?? L.Where(c => c is Label l && l.Text == t).Select(c => { Node p = c; while (p != null && p is not Button) p = p.GetParent(); return p as Control; }).LastOrDefault(c => c != null); }
    IEnumerable<float> Push(string t) { var c = Find(t); Ok(c != null, "找到按钮 " + t); if (c == null) yield break; for (Node p = c.GetParent(); p != null; p = p.GetParent()) if (p is ScrollContainer sc) sc.EnsureControlVisible(c); yield return .08f; foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; }
    void Shot(string n) { GetViewport().GetTexture().GetImage().SavePng($"{_out}/{n}.png"); }
    Vector2 At(float x, float z, float up = 1) { var p = Sh.Rig.Proj(new Vector3(x, Sh.Rig.H(x, z) + up, z)); return new Vector2(p.X, p.Y); }
    Vector2 UnitAt(int i) { ref var q = ref Sh.Play.S.B.U[i]; return At(q.X, q.Z, .8f); }
    int First(Func<Kind, bool> f, bool mine = true) { var P = Sh.Play; for (int i = 0; i < P.U.Length; i++) if (P.Mine(i) == mine && P.Live(i) && f(P.U[i].K)) return i; return -1; }
    IEnumerable<float> Loaded() { for (int i = 0; i < 900 && Sh.State != Shell.St.Battle; i++) yield return .05f; Ok(Sh.State == Shell.St.Battle, "进了战场"); yield return 1.2f; }
    static Match Mk(string map, Rule rule, int me, params (string n, string e, int team)[] s) { var o = new Skirmish.Options { Map = Skirmish.Map(map), Seed = 5, Rule = rule, Minutes = 20 }; for (int i = 0; i < s.Length; i++) o.Sides.Add(new Skirmish.Side { Nation = s[i].n, Era = s[i].e, Team = s[i].team, Human = i == me, Funds = Match.Def(s.Length), Attacker = i == 0 }); bool br = s.Length > 2; return new Match { O = o, Me = me, Brawl = br, Title = br ? $"{s.Length} 方大乱斗" : "测试", Goal = Txt.Goal(br ? Rule.Brawl : rule, "据点", me == 0, 20), Names = s.Select(q => GameDb.Get.Nat[q.n].Name).ToArray(), Cols = br ? s.Select((_, i) => BrawlPage.Pal[i]).ToArray() : s.Select(q => ArmyPane.CssCol(GameDb.Get.Nat[q.n])).ToArray() }; }

    IEnumerator<float> Script(string scene) { foreach (var x in Run(scene)) yield return x; }
    IEnumerable<float> Run(string scene)
    {
        yield return .5f; switch (scene)
        {
            case "menu": yield return 1; Shot("u_menu0"); yield return M.Num("sec", 9); Shot("u_menu"); break;
            case "setup": foreach (var x in Push("遭遇战")) yield return x; yield return 1.5f; Ok(Sh.State == Shell.St.Skirmish, "进了配兵页"); Shot("u_setup"); { var c = Walk(Sh.Root).OfType<Button>().FirstOrDefault(b => b.ThemeTypeVariation == "Bare" && b.Size.X > 90 && b.GlobalPosition.Y > 200); if (c != null) foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .3f; Shot("u_setup_detail"); foreach (var x in Push("我攻敌守")) yield return x; yield return .4f; Shot("u_setup_hold"); foreach (var x in Push("全部\n地图")) yield return x; yield return 1.6f; Shot("u_maps"); Ky(Key.Escape); yield return .2f; foreach (var x in Push("第二次世界大战")) yield return x; yield return 1.2f; Shot("u_setup_w2"); foreach (var x in Push("进入部署")) yield return x; yield return .6f; Shot("u_load"); foreach (var x in Loaded()) yield return x; Shot("u_setup_deploy"); break;
            case "brawl": foreach (var x in Push("大乱斗")) yield return x; yield return 1.2f; Ok(Sh.State == Shell.St.Brawl, "进了乱斗页"); Shot("u_brawl"); foreach (var x in Push("随机填满")) yield return x; yield return .6f; Shot("u_brawl8"); { var c = Walk(Sh.Root).OfType<Button>().FirstOrDefault(b => b.ThemeTypeVariation == "Bare" && b.Size.X > 100); foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .4f; Shot("u_nation"); Ky(Key.Escape); yield return .2f; { var c = Walk(Sh.Root).OfType<Button>().FirstOrDefault(b => b.TooltipText.StartsWith("看这一方")); foreach (var x in Tap(c.GetGlobalRect().GetCenter())) yield return x; } yield return .4f; Shot("u_army"); Ky(Key.Escape); yield return .2f; foreach (var x in Push("进入部署")) yield return x; foreach (var x in Loaded()) yield return x; Shot("u_brawl_deploy"); break;
            case "pages": foreach (var x in Push("设置")) yield return x; yield return .4f; Shot("u_settings"); Ky(Key.Escape); yield return .2f; foreach (var x in Push("怎么操作")) yield return x; yield return .4f; Shot("u_help"); Sh.ClosePop(); { var r = Fake(2); Sh.Finish(r); yield return .4f; Shot("u_result2"); Sh.DropReport(); Sh.Finish(Fake(8)); yield return .4f; Shot("u_result8"); } break;
            case "old": Sh.Begin(Mk(M.Arg("map2", "奥斯特里茨"), Rule.Meet, 0, (M.Arg("a", "fr"), M.Arg("ea", "nap"), -1), (M.Arg("b", "gb"), M.Arg("ea", "nap"), -1))); foreach (var x in Loaded()) yield return x; foreach (var x in Old()) yield return x; break;
            case "ww": case "cw": Sh.Begin(Mk(M.Arg("map2", "m095"), Rule.Meet, 0, scene == "ww" ? ("xb", "w2", -1) : ("zr", "c8", -1), scene == "ww" ? ("xd", "w2", -1) : ("za", "c8", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in New(scene)) yield return x; break;
            case "brawl8": case "bench": { int me = scene == "bench" && M.Num("obs", 0) > 0 ? -1 : 0; Sh.Begin(Mk(M.Arg("map2", "奥斯特里茨"), Rule.Brawl, me, ("fr", "nap", 0), ("ro", "rr", -1), ("xd", "w2", -1), ("jp", "dis", -1), ("us", "in", 0), ("za", "c8", -1), ("eg", "bz", -1), ("hr", "tyw", -1))); foreach (var x in Loaded()) yield return x; foreach (var x in scene == "bench" ? Bench() : Eight()) yield return x; break; }
            case "flow": foreach (var x in Flow()) yield return x; break; default: Ok(false, "没有这个场景 " + scene); break;
        }
    }
    static Report Fake(int n) { var r = new Report { Head = n > 2 ? "第 3 名" : "胜利", Why = "英军打垮了对手", Map = "滑铁卢", State = n > 2 ? -1 : 1, T = 812 }; var rnd = new Random(3); string[] N = ["法兰西帝国", "英国", "罗马共和国", "日本", "德意志", "埃及", "苏联", "阿兹特克"]; for (int i = 0; i < n; i++) { var q = new Report.Row { I = i, Rank = i + 1, Team = i, Men0 = 4000 + i * 211, Lost = 900 + i * 430, Kills = 3000 - i * 310, Units = 14, Routed = i * 2 % 14, Value = 2600 + i * 700, Name = N[i], Nation = N[i], Era = GameDb.Get.Eras[i * 2].Name, C = BrawlPage.Pal[i], Str = MathF.Max(.2f, .8f - i * .11f), OutT = i > 2 ? 760 - i * 60 : -1, Me = i == (n > 2 ? 2 : 0), Ally = i == 5, Veh = i == 4 ? 3 : 0 }; float v = 1; for (int k = 0; k < 160; k++) { q.Hist.Add(v); v = MathF.Max(q.Str, v - (float)rnd.NextDouble() * .012f * (1 + i * .3f)); } r.Rows.Add(q); } r.Top.Add(("第45团 1营", "战列步兵", 412, 88)); r.Top.Add(("第7胸甲骑兵团", "胸甲骑兵", 260, 120)); r.Top.Add(("帝国近卫炮兵", "12 磅炮", 233, 9)); return r; }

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
    // 近现代：掩体预告、房子、压制、飞机、车
    IEnumerable<float> New(string tag)
    {
        var P = Sh.Play; var R = Sh.Rig; yield return 1; Shot($"u_{tag}_deploy"); int a = First(k => k.Cls == Cls.Inf); P.Pick(a, false); P.Focus(a); yield return 1.2f; To(new Vector2(R.Size.X * .56f, R.Size.Y * .42f)); yield return .7f; Shot($"u_{tag}_cover"); Ky(Key.Space); for (int i = 0; i < 100 && P.Deploy; i++) yield return .05f; yield return .4f;
        // 离得最近、有房间的房子
        int h = -1; float bd = 1e9f; foreach (var H in P.S.Land.Houses) if (H.Rooms != null) { float d = M0.Hyp(H.X - P.S.B.U[a].X, H.Z - P.S.B.U[a].Z); if (d < bd) { bd = d; h = H.I; } } if (h >= 0) { var H = P.S.Land.Houses[h]; R.Jump(H.X, H.Z, 80, R.Yaw, .5f); yield return .4f; To(At(H.X, H.Z, H.H * .5f)); yield return .5f; Ok(P.HovHouse == h || P.HovHouse >= 0, "指着房子 " + P.HovHouse); Shot($"u_{tag}_house"); foreach (var x in Tap(_m, MouseButton.Right)) yield return x; yield return .3f; Ok(P.OrderOf(a).T == Ord.Garrison, "右键进驻房子"); }
        Ky(Key.T); yield return .3f; if (P.Mode == Play.Md.Air) { R.Jump(0, 0, 420, R.Yaw, .8f); yield return .3f; foreach (var x in Drag(new Vector2(700, 470), new Vector2(860, 380), MouseButton.Left, false)) yield return x; Shot($"u_{tag}_air"); Bt(MouseButton.Left, false); yield return 2.5f; Shot($"u_{tag}_air2"); } P.SetSpeed(4); yield return 13; P.SetSpeed(1); P.All(); yield return .3f; R.Go(P.S.B.U[a].X, P.S.B.U[a].Z - 60, 300, R.Yaw, .6f); yield return 1.4f; Shot($"u_{tag}_fight"); int v = First(k => k.Cls == Cls.Veh); if (v >= 0) { P.Pick(v, false); P.Focus(v); yield return 1.3f; foreach (var x in Push("兵种")) yield return x; yield return .3f; Shot($"u_{tag}_veh"); foreach (var x in Push("兵种")) yield return x; } P.Pick(a, false); P.Focus(a); R.Td = 40; yield return 1.5f; Shot($"u_{tag}_near"); int q = First(k => k.Hel); if (q >= 0) { P.Pick(q, false); P.Focus(q); yield return 1.5f; Shot($"u_{tag}_hel"); }
    }
    IEnumerable<float> Eight()
    {
        var P = Sh.Play; var R = Sh.Rig; yield return 1; R.Go(0, 60, 620, R.Yaw, .95f); yield return 1.3f; Shot("u_8_deploy"); Ky(Key.Space); yield return .5f; P.SetSpeed(4); yield return 12; Shot("u_8_mid"); P.S.SeeAll = true; yield return .5f; Shot("u_8_all"); P.S.SeeAll = false; for (int i = 0; i < 700 && Sh.State != Shell.St.Result; i++) { P.SetSpeed(4); yield return .3f; } Ok(Sh.State == Shell.St.Result, "打完出战报"); yield return .5f; Shot("u_8_result"); foreach (var x in Push("看看战场")) yield return x; yield return .5f; Shot("u_8_look"); foreach (var x in Push("回到战报")) yield return x; yield return .3f; Ok(Sh.State == Shell.St.Result, "回到战报");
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