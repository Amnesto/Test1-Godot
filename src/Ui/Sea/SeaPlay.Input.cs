using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 海战的鼠标和键盘。规则见 docs/spec/naval/ui.md 第 4 节；和陆战不同的键写在“怎么操作”里
public sealed partial class SeaPlay
{
    public Vector2 Mp; public int Hov = -1, HovW = -1, HovC = -1; public Vector3 Gnd; public bool GndOk, OverGui; // HovW 指着哪一队飞机（Wings 的下标）；HovC 指着哪张卡片上的船
    enum Dg { No, Box, Dir, Orbit } Dg _dg; bool _on, _shift; Vector2 _p0, _p1; Vector3 _g0; bool _g0Ok; double _clickT = -9; int _clickU = -1, _numAt = -1; double _numT = -9; public bool Boxing => _dg == Dg.Box && _on; public Rect2 BoxRect => new Rect2(_p0, _p1 - _p0).Abs(); bool Busy_ => _dg is Dg.Box or Dg.Dir && _on;
    public SeaBtn? Mode;                                                                            // 正在点目标：接舷、撞击、放鱼雷

    public void Input(InputEvent e)
    {
        if (e is InputEventMouseButton b) { Mp = b.Position; if (b.Pressed) Press(b); else { Drag(default); Release(b); } } else if (e is InputEventMouseMotion m) { Mp = m.Position; Drag(m.Relative); }
        else if (e is InputEventMagnifyGesture g) Rig.Wheel(g.Factor > 1 ? -600 * (g.Factor - 1) : 600 * (1 - g.Factor), Mp); else if (e is InputEventKey { Pressed: true } k) KeyDown(k);
    }
    void Drag(Vector2 rel) { if (_dg == Dg.No) return; if (_dg == Dg.Orbit) { Rig.Orbit(rel.X * Prefs.RotSpeed, rel.Y * Prefs.RotSpeed); return; } _p1 = Mp; if (!_on && _p1.DistanceTo(_p0) > (_dg == Dg.Dir ? 12 : 6)) _on = true; if (_dg == Dg.Dir) GndOk = Rig.Pick(Mp, out Gnd); }
    void Press(InputEventMouseButton b)
    {
        float f = MathF.Max(.2f, b.Factor == 0 ? 1 : b.Factor); if (b.ButtonIndex == MouseButton.WheelUp) { Rig.Wheel(-100 * f, Mp); return; } if (b.ButtonIndex == MouseButton.WheelDown) { Rig.Wheel(100 * f, Mp); return; } if (b.ButtonIndex == MouseButton.Middle) { if (_dg == Dg.No) { _dg = Dg.Orbit; _on = true; } return; }
        if (b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return; Find(); if (_dg is Dg.Box or Dg.Dir) { _dg = Dg.No; _on = false; return; } _p0 = _p1 = Mp; _on = false; _g0 = Gnd; _g0Ok = GndOk; _shift = b.ShiftPressed || b.CtrlPressed; _dg = b.ButtonIndex == MouseButton.Left ? Dg.Box : Dg.Dir; if (_dg == Dg.Dir && Mode != null) { Mode = null; _dg = Dg.No; Hud.Dirty(); }
    }
    void Release(InputEventMouseButton b)
    {
        if (b.ButtonIndex == MouseButton.Middle) { if (_dg == Dg.Orbit) _dg = Dg.No; return; } var dg = _dg; bool on = _on; if (dg is Dg.No or Dg.Orbit || b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return; Find(); _dg = Dg.No; _on = false; if (Sh.State != Shell.St.Battle) return;
        if (dg == Dg.Box) { if (on && Mode == null) BoxSel(); else Click(); } else if (!Obs) { if (on && _g0Ok && GndOk && SelW.Count + SelH.Count == 0) { float dx = Gnd.X - _g0.X, dz = Gnd.Z - _g0.Z; Sail(_g0, dx * dx + dz * dz > 1, MathF.Atan2(dx, dz)); } else Right(); } Hud.Dirty();
    }
    void Click()
    {
        if (Mode is { } md) { if (Hov >= 0 && Enemy(Hov)) { Aim(md, Hov); Mode = null; } else if (Hov < 0) Mode = null; return; }
        if (HovW >= 0 && (Wings[HovW].Fac == Me || Obs)) { PickW(Wings[HovW].Id, _shift); if (Now - _clickT < .35 && _clickU == -100 - Wings[HovW].Id) Rig.FollowPlane(Wings[HovW].Lead); _clickU = -100 - Wings[HovW].Id; _clickT = Now; return; }
        int u = Hov; if (u < 0) { if (!_shift && (Sel.Count > 0 || SelW.Count > 0 || SelH.Count > 0)) { Clear(); Hud.Dirty(); } return; } bool twice = Now - _clickT < .35 && _clickU == u; _clickU = u; _clickT = Now; if (!Mine(u) && !Obs) { Hud.Peek(u); if (twice) Focus(u, true); return; }
        if (twice && !_shift) { Focus(u, true); _clickT = -9; if (!Sel.Contains(u)) Pick(u, false); return; } Pick(u, _shift);
    }
    public void Clear() { Sel.Clear(); SelW.Clear(); SelH.Clear(); Mode = null; }
    public void Pick(int u, bool add) { SelW.Clear(); SelH.Clear(); if (!add) Sel.Clear(); if (add && Sel.Contains(u)) Sel.Remove(u); else Sel.Add(u); if (Sel.Count > 0) Did("sel"); _tArc = 0; Hud.Dirty(); }
    public void PickW(int w, bool add) { Sel.Clear(); SelH.Clear(); Mode = null; if (!add) SelW.Clear(); if (add && SelW.Contains(w)) SelW.Remove(w); else SelW.Add(w); Did("sel"); Hud.Dirty(); }
    public void PickH(int ship, byte role, bool add) { Sel.Clear(); SelW.Clear(); Mode = null; if (!add) SelH.Clear(); if (add && SelH.Contains((ship, role))) SelH.Remove((ship, role)); else SelH.Add((ship, role)); Did("sel"); Hud.Dirty(); }
    public void All() { Clear(); foreach (var s in S.Ships) if (Mine(s.Id)) Sel.Add(s.Id); if (Sel.Count > 0) Did("sel"); Hud.Dirty(); }
    void BoxSel()
    {
        var r = BoxRect; var was = _shift ? new List<int>(Sel) : []; Clear(); foreach (int i in was) Sel.Add(i); foreach (var s in S.Ships) { int i = s.Id; if (!Mine(i) && !(Obs && Afloat(i))) continue; var t = S.At[i]; bool hit = false; foreach (float z in new[] { 0, .4f, -.4f }) { var p = t * new Vector3(0, 8, s.H.L * z); if (!Rig.Cam.IsPositionBehind(p) && r.HasPoint(Rig.Cam.UnprojectPosition(p))) { hit = true; break; } } if (hit) Sel.Add(i); }
        if (Sel.Count == 0 && !Obs) for (int k = 0; k < WingN; k++) if (Wings[k].Fac == Me && !Rig.Cam.IsPositionBehind(Wings[k].C) && r.HasPoint(Rig.Cam.UnprojectPosition(Wings[k].C))) SelW.Add(Wings[k].Id); if (Sel.Count + SelW.Count > 0) Did("sel"); _tArc = 0;
    }
    // 右键松开：打敌舰，或者开过去
    void Right() { if (Obs || Ended) return; int u = Hov; if (SelW.Count + SelH.Count > 0) { WingTo(u, HovW, GndOk ? Gnd : null); return; } if (Sel.Count == 0) { if (u >= 0) Hud.Peek(u); return; } if (u >= 0 && Enemy(u)) { Attack(u); return; } if (u >= 0 && !Mine(u)) { Hud.Peek(u); return; } if (GndOk) Sail(Gnd, false, 0); }
    // 小地图上右键：一律是去那里。图小船密，要打谁到海面上点它的牌子
    public void MapOrder(float x, float z) { if (Obs || Ended) return; var p = new Vector3(x, 0, z); if (SelW.Count + SelH.Count > 0) WingTo(-1, -1, p); else if (Sel.Count > 0) Sail(p, false, 0); }

    // ---- 键盘 ----
    void KeyDown(InputEventKey k)
    {
        var c = k.Keycode; if (c == Key.None) c = k.PhysicalKeycode; if (k.Echo && c != Key.Tab || Sh.State != Shell.St.Battle) return; int d = (int)(c is >= Key.Key1 and <= Key.Key9 ? c - Key.Key0 : c is >= Key.Kp1 and <= Key.Kp9 ? c - Key.Kp0 : 0); if (d > 0 && !Obs) { if (k.CtrlPressed) Put(d); else Take(d); return; }
        switch (c) { case Key.Space: Space(); return; case Key.Escape: Back(); return; case Key.Tab: Next(k.ShiftPressed ? -1 : 1); return; case Key.Equal: case Key.Plus: case Key.KpAdd: Gear(1); return; case Key.Minus: case Key.KpSubtract: Gear(-1); return; case Key.A when k.CtrlPressed: All(); return; case Key.F1: Sh.SeaHelp(null); return; case Key.F10: Sh.Settings(); return; }
        if (k.CtrlPressed || k.AltPressed) return; if (Obs) { if (c == Key.U) UnderKey(); return; } string t = OS.GetKeycodeString(c); if (SelW.Count + SelH.Count > 0) { foreach (var b in SeaBtns.Wing) if (b.Hot == t) { Do(b.B); return; } if (c != Key.U) return; }
        if (k.ShiftPressed && c == Key.O) t = "Shift+O"; foreach (var b in SeaBtns.All) if (b.Hot == t && (Sel.Count > 0 && SeaBtns.Shown(b.B, SelShips(), Rig.Under) || b.B == SeaBtn.Under)) { Do(b.B); return; }
    }
    void Back() { if (_dg is Dg.Box or Dg.Dir) { _dg = Dg.No; _on = false; } else if (Mode != null) Mode = null; else if (Rig.Follow >= 0 || Rig.Plane >= 0) Rig.Unfollow(); else if (Sel.Count + SelW.Count + SelH.Count > 0) Clear(); else Sh.Settings(); Hud.Dirty(); }
    public void Put(int d) { var ids = Groups.Sorted(Sel); if (ids.Count == 0) { Msg("先选中要编在一起的船", ' '); return; } var g = Groups.Put(d, ids); if (g != null) Msg($"{ids.Count} 艘编进「{g.Name}」，按 {Math.Min(9, Groups.L.IndexOf(g) + 1)} 选回来", 'g'); }
    public void Create() { var ids = Groups.Sorted(Sel); if (ids.Count == 0) { Msg("先选中要编在一起的船", ' '); return; } int n = ids.Count; var g = Groups.Create(ids); if (g != null) { int i = Groups.L.IndexOf(g); Msg($"{n} 艘编成「{g.Name}」" + (i < 9 ? $"，按 {i + 1} 选回来" : ""), 'g'); } else Msg($"最多编 {SeaC.Groups} 队", 'b'); }
    void Take(int d) { if (d > Groups.L.Count) return; PickG(Groups.L[d - 1]); }
    // 选整队；0.38 秒内连按两下镜头过去
    public void PickG(SeaGroups.G g) { int i = Groups.L.IndexOf(g); Clear(); foreach (int k in g.Ids) if (Mine(k)) Sel.Add(k); if (_numAt == i && Now - _numT < .38) foreach (int k in g.Ids) if (Mine(k)) { Focus(k); break; } _numAt = i; _numT = Now; if (Sel.Count > 0) Did("sel"); _tArc = 0; Hud.Dirty(); }
    public bool Whole(SeaGroups.G g) { if (Sel.Count == 0) return false; int n = 0; foreach (int i in g.Ids) if (Mine(i)) { if (!Sel.Contains(i)) return false; n++; } return n > 0 && n == Sel.Count; }
    void Next(int d) { var L = Obs ? [.. S.Ships.Where(s => Afloat(s.Id)).Select(s => s.Id)] : Groups.Order.ToList(); if (L.Count == 0) return; int c = -1; foreach (int i in Sel) { c = L.IndexOf(i); if (c >= 0) break; } for (int k = 0; k < L.Count; k++) { c = ((c + d) % L.Count + L.Count) % L.Count; if (Mine(L[c]) || Obs) { Clear(); Sel.Add(L[c]); Focus(L[c]); break; } } _tArc = 0; Hud.Dirty(); }
    public void UnderKey() { if (Rig.Under) { Rig.Rise(); return; } int u = Rig.Follow >= 0 ? Rig.Follow : -1; foreach (int i in Sel) if (u < 0 || S.Ships[i].T.Sub && !S.Ships[u].T.Sub) u = i; if (u < 0) { Msg("先选一条船，镜头跟着它下水", ' '); return; } Rig.Dive(u); }
    void Keys(float dt)
    {
        var vp = Sh.GetViewport(); var m = Sh.Mouse; if (m != Mp) { var d = m - Mp; Mp = m; if (_dg != Dg.Orbit) Drag(d); } OverGui = vp.GuiGetHoveredControl() != null; if (_dg == Dg.Orbit && !Godot.Input.IsMouseButtonPressed(MouseButton.Middle)) _dg = Dg.No; if (Sh.HasPop || vp.GuiGetFocusOwner() is LineEdit) return; bool K(Key k) => Godot.Input.IsKeyPressed(k); if (K(Key.Ctrl)) return;
        float r = 0, f = 0; if (K(Key.W) || K(Key.Up)) f++; if (K(Key.S) || K(Key.Down)) f--; if (K(Key.D) || K(Key.Right)) r++; if (K(Key.A) || K(Key.Left)) r--; bool edge = false; if (Prefs.Edge && !Sh.Test && !_on && r == 0 && f == 0 && Sh.GetWindow().HasFocus()) { var z = Rig.Size; const float E = 3; if (m.X >= 0 && m.Y >= 0 && m.X <= z.X && m.Y <= z.Y) { if (m.X < E) r--; else if (m.X > z.X - E) r++; if (m.Y < E) f++; else if (m.Y > z.Y - E) f--; edge = r != 0 || f != 0; } }
        if (r != 0 || f != 0) { float l = MathF.Sqrt(r * r + f * f), v = Rig.PanStep * dt * Prefs.PanSpeed * (K(Key.Shift) ? 2.4f : 1) * (edge ? .85f : 1) / l; Rig.Pan(r * v, f * v); } if (K(Key.Q)) Rig.Turn(1.1f * dt * Prefs.RotSpeed); if (K(Key.E)) Rig.Turn(-1.1f * dt * Prefs.RotSpeed); if (K(Key.Pageup)) Rig.Wheel(-dt * 430, Rig.Size / 2); if (K(Key.Pagedown)) Rig.Wheel(dt * 430, Rig.Size / 2);
    }

    // ---- 鼠标指着什么 ---- 名牌优先，然后是船，最后是机群。没亲眼看见的敌船点得中的是消息那块小牌，不是真船
    double _hovT = -9; Vector2 _hovM; void Hover() { if (OverGui && !_on) { Hov = HovC; HovW = -1; GndOk = false; Cur(); return; } if (Now - _hovT < .08 && Mp == _hovM) return; Find(); Cur(); }
    void Find() { _hovT = Now; _hovM = Mp; GndOk = Rig.Pick(Mp, out Gnd); Hud.Tags.At(Mp, out Hov, out HovW); if (Hov < 0 && HovW < 0) Hov = Rig.Hit(Mp, 10); if (Hov < 0 && HovW < 0) HovW = WingAt(); }
    int WingAt() { int best = -1; float bd = 16; var P = S.B.Planes; for (int i = 0; i < P.N; i++) { ref var c = ref P[i]; if (c.Dead || c.Wing < 0 || c.S is PlaneS.Deck or PlaneS.Taxi or PlaneS.Fall || !PlaneSeen(c)) continue; var p = PlaneAt(i); if (Rig.Cam.IsPositionBehind(p)) continue; float d = Rig.Cam.UnprojectPosition(p).DistanceTo(Mp); if (d < bd) { bd = d; best = FindWing(c.Fac, c.Wing); } } return best; }
    Godot.Input.CursorShape _cur; void Cur() { bool x = !OverGui && !Obs && (Mode != null || Hov >= 0 && Enemy(Hov) && Sel.Count + SelW.Count + SelH.Count > 0); var c = x ? Godot.Input.CursorShape.Cross : Hov >= 0 && !OverGui ? Godot.Input.CursorShape.PointingHand : Godot.Input.CursorShape.Arrow; if (c != _cur) { _cur = c; Godot.Input.SetDefaultCursorShape(c); } }
}
