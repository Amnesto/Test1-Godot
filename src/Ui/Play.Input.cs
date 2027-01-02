using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Ui;

// 鼠标和键盘。规则见 docs/spec/ai_ui.md 第 10 节
public sealed partial class Play
{
    public Vector2 Mp; public int Hov = -1, HovHouse = -1, HovFort = -1; public Vector3 Gnd; public bool GndOk, OverGui; double _hovT; Vector2 _hovM; float _hovD;
    enum Dg { No, Box, Line, Bomb, Air, Move, Orbit } Dg _dg; bool _on; Vector2 _p0, _p1; Vector3 _g0; bool _g0Ok; int _down = -1; bool _shift, _alt, _clickCard; double _clickT = -9; int _clickU = -1; readonly List<int> _carry = [];
    public bool Boxing => _dg == Dg.Box && _on; public Rect2 BoxRect => new Rect2(_p0, _p1 - _p0).Abs(); public bool Lining => _dg == Dg.Line && _on && _g0Ok && GndOk && M0.Hyp(Gnd.X - _g0.X, Gnd.Z - _g0.Z) > 4; public bool Airing => _dg == Dg.Air && _on && _g0Ok && GndOk && M0.Hyp(Gnd.X - _g0.X, Gnd.Z - _g0.Z) > 12; public float BombR => _dg == Dg.Bomb && _on && GndOk ? Math.Clamp(M0.Hyp(Gnd.X - _g0.X, Gnd.Z - _g0.Z), Sel.Any(SelectedPlane) ? 10 : 6, S.Land.Radius > C.Half && Sel.Any(SelectedPlane) ? 180 : 60) : 9; public bool Carrying => _dg == Dg.Move && _on; public bool Busy_ => _dg is not (Dg.No or Dg.Orbit) && _on;

    public void Input(InputEvent e)
    {
        if (e is InputEventMouseButton b) { Mp = b.Position; if (b.Pressed) Press(b); else { Drag(default); Release(b); } }
        else if (e is InputEventMouseMotion m) { Mp = m.Position; Drag(m.Relative); }
        else if (e is InputEventMagnifyGesture g) Rig.Wheel(g.Factor > 1 ? -60 * (g.Factor - 1) * 10 : 60 * (1 - g.Factor) * 10, Mp);
        else if (e is InputEventKey { Pressed: true } k) KeyDown(k);
    }
    void Drag(Vector2 rel) { if (_dg == Dg.No) return; if (_dg == Dg.Orbit) { Rig.Orbit(rel.X * Prefs.RotSpeed, rel.Y * Prefs.RotSpeed); return; } _p1 = Mp; if (!_on && _p1.DistanceTo(_p0) > (_dg == Dg.Line || _dg == Dg.Air ? 10 : 6)) _on = true; _hovT = -9; }
    void Press(InputEventMouseButton b)
    {
        if (b.ButtonIndex != MouseButton.Left || Mode != Md.No || _dg != Dg.No) BreakClick();
        if (b.ButtonIndex == MouseButton.WheelUp) { Rig.Wheel(-100 * MathF.Max(.2f, b.Factor == 0 ? 1 : b.Factor), Mp); return; } if (b.ButtonIndex == MouseButton.WheelDown) { Rig.Wheel(100 * MathF.Max(.2f, b.Factor == 0 ? 1 : b.Factor), Mp); return; } if (b.ButtonIndex == MouseButton.Middle) { if (_dg == Dg.No) { _dg = Dg.Orbit; _on = true; } return; }
        if (b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return; Find(); if (_dg is not (Dg.No or Dg.Orbit)) { _dg = Dg.No; _on = false; return; } _p0 = _p1 = Mp; _on = false; _g0 = Gnd; _g0Ok = GndOk; _shift = b.ShiftPressed || b.CtrlPressed; _alt = b.AltPressed; _down = Hov;
        if (b.ButtonIndex == MouseButton.Left) { if (Mode == Md.Bomb) _dg = Dg.Bomb; else if (Mode == Md.Air) _dg = Dg.Air; else if (Deploy && Hov >= 0 && Mine(Hov) && !Plane(U[Hov].K) && !_shift) { _dg = Dg.Move; _carry.Clear(); if (Sel.Contains(Hov)) _carry.AddRange(Ground_()); else _carry.Add(Hov); } else _dg = Dg.Box; }
        else { if (Mode is Md.Bomb or Md.Charge) { Mode = Md.No; Hud.Dirty(); return; } _dg = Sel.Count > 0 && Sel.All(i => Plane(U[i].K)) ? Dg.Air : Dg.Line; }
    }
    void Release(InputEventMouseButton b)
    {
        if (b.ButtonIndex == MouseButton.Middle) { if (_dg == Dg.Orbit) _dg = Dg.No; return; } var dg = _dg; bool on = _on; if (dg is Dg.No or Dg.Orbit || b.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return; Find(); bool line = Lining, air = Airing; float br = BombR; _dg = Dg.No; _on = false; if (Ended && Sh.State == Shell.St.Result) return;
        if (on) BreakClick();
        switch (dg)
        {
            case Dg.Box: if (on) BoxSel(); else Click(); break;
            case Dg.Bomb: if (!_g0Ok) break; { int h = !on ? HovHouse : -1, f = !on && h < 0 ? HovFort : -1; if (h >= 0) { var H = S.Land.Houses[h]; Bomb(H.X, H.Z, MathF.Max(3, MathF.Max(H.W, H.D) / 2), h, -1); } else if (f >= 0) { var F = S.Land.Forts[f]; Bomb(F.X, F.Z, MathF.Max(6, MathF.Min(F.W, F.D) / 2), -1, f); } else Bomb(_g0.X, _g0.Z, br, -1, -1); if (!_shift) Mode = Md.No; } break;
            case Dg.Air: if (_g0Ok) Fly(_g0, Gnd, air, !air && Hov >= 0 && Enemy(Hov) ? Hov : -1); break;
            case Dg.Move: if (!on) Click(); else if (_g0Ok && GndOk) Go(Carry()); break;
            case Dg.Line: Right(line); break;
        }
        Hud.Dirty();
    }
    // 部署时拖着走：保持相对位置
    public List<Goal> Carry() { var L = new List<Goal>(); float dx = Gnd.X - _g0.X, dz = Gnd.Z - _g0.Z; foreach (var i in _carry) { ref var q = ref S.B.U[i]; L.Add(new Goal { U = i, X = Cl(q.X + dx), Z = Cl(q.Z + dz), Dir = q.Dir, HasDir = true }); } return L; }
    void Click()
    {
        if (Mode == Md.Charge) { if (Hov >= 0 && Enemy(Hov)) Attack(Hov, true); Mode = Md.No; return; }
        // 松手时部队可能已经走开，认按下时的目标。拖动和瞄准不走这里。
        int u = _down >= 0 ? _down : Hov;
        if (u < 0) { BreakClick(); if (!_shift) Sel.Clear(); return; }
        if (!S.Shown(u)) { BreakClick(); return; }
        UnitClick(u, false, _shift, _alt);
    }
    internal void BreakClick() => _clickU = -1;
    internal void UnitClick(int u, bool card, bool add, bool same)
    {
        bool twice = !add && !same && _clickU == u && _clickCard == card && Now - _clickT < .35;
        BreakClick();
        if (!Live(u)) return;
        if (!twice && !add && !same) { _clickT = Now; _clickU = u; _clickCard = card; }
        // 只观察友军和视野内的敌军，保留自己原来的选择。
        if (!Mine(u) && !Obs) { if (Friend(u)) Hud.Peek(u); if (twice) Focus(u, true); return; }
        if (same && !add) { Same(u); return; }
        if (!twice || Sel.Count != 1 || !Sel.Contains(u)) Pick(u, add);
        if (twice) Focus(u, true);
    }
    public void Pick(int u, bool add) { if (!add) Sel.Clear(); if (add && Sel.Contains(u)) Sel.Remove(u); else Sel.Add(u); if (Sel.Count > 0) Did("sel"); AirMode(); Hud.Dirty(); }
    // Alt 点选同阵营的同类部队
    void Same(int u) { string c = Txt.ClassName(U[u].K); Sel.Clear(); for (int i = 0; i < U.Length; i++) if (U[i].Fac == U[u].Fac && (Mine(i) || Obs) && Live(i) && Txt.ClassName(U[i].K) == c) Sel.Add(i); AirMode(); Hud.Dirty(); }
    public void All() { Sel.Clear(); for (int i = 0; i < U.Length; i++) if (Mine(i) && Live(i) && S.B.U[i].State == UState.Ok && U[i].Cls != Cls.Gen && !Plane(U[i].K) && S.B.U[i].RideIn < 0) Sel.Add(i); Did("sel"); AirMode(); Hud.Dirty(); }
    // 选的全是待命的飞机：直接进入点目标
    void AirMode() { bool a = !Deploy && !Obs && Sel.Count > 0 && Sel.All(i => Plane(U[i].K)) && Sel.Any(i => S.B.U[i].AirReady); if (a) Mode = Md.Air; else if (Mode == Md.Air) Mode = Md.No; }
    void BoxSel()
    {
        var r = BoxRect; if (!_shift) Sel.Clear(); int c = 0; for (int i = 0; i < U.Length; i++)
        {
            if (!Mine(i) || !Live(i) || Plane(U[i].K) || S.B.U[i].RideIn >= 0) continue; ref var q = ref S.B.U[i]; bool hit = false; if (U[i].Cls is Cls.Veh or Cls.Air) { if (Anchor(i, out var a)) { var p = Rig.Proj(a); hit = p.Z > 0 && r.HasPoint(new Vector2(p.X, p.Y)); } }
            else { int st = Math.Max(1, q.N0 / 20); for (int k = q.O; k < q.O + q.N0 && !hit; k += st) { if (S.B.Alive[k] == 0) continue; var p = Rig.Proj(S.Man(k) + new Vector3(0, .9f, 0)); hit = p.Z > 0 && r.HasPoint(new Vector2(p.X, p.Y)); } }
            if (hit && Sel.Add(i)) c++;
        }
        if (Sel.Count > 0) Did("sel"); AirMode();
    }
    // 右键松开。顺序：上车 → 飞机 → 画线 → 夺房子 → 打敌人 → 走过去
    void Right(bool line)
    {
        if (Obs || Ended) return; var G = new List<int>(Ground_()); int u = line ? -1 : Hov; if (u >= 0 && Friend(u)) { if (Mine(u) && Ride(new List<int>(Ground_(true)), u)) return; if (!Sel.Contains(u) || !GndOk) u = -1; } if (G.Count == 0) { if (Sel.Any(i => Plane(U[i].K))) Fly(_g0, Gnd, false, u); return; } if (line) { Go(Line(_g0, Gnd, G)); return; } int foe = u >= 0 && Enemy(u) ? u : -1;
        if (HovHouse >= 0 && !Deploy) { int e = FoeIn(HovHouse); if (e >= 0) { var H = S.Land.Houses[HovHouse]; bool storm = false; foreach (var i in G) { var K = U[i].K; if (K.Modern && K.Cls == Cls.Inf && !K.Snp && !K.FoeV && !UsesFpv(i)) { var o = Order.Of(Ord.Garrison); o.House = HovHouse; o.X = H.X; o.Z = H.Z; o.Run = true; Send(i, o); storm = true; } else if (H.Top != null && K.Cls == Cls.Inf && (K.Range <= 0 || S.B.U[i].Spent)) { Send(i, Order.Attack(e, true, true)); storm = true; } else if (K.Cls == Cls.Art && !K.Mg) { var o = Order.Of(Ord.Bomb); o.X = H.X; o.Z = H.Z; o.R = MathF.Max(3, MathF.Max(H.W, H.D) / 2); o.House = HovHouse; Send(i, o); } else Send(i, Order.Attack(e, false, RunPref[i])); } if (storm) Did("storm"); Did("move"); Ping(H.X, H.Z, true); Flush(); return; } }
        if (foe >= 0) { Attack(foe, false); return; } if (HovFort >= 0 && G.Any(i => U[i].Cls == Cls.Inf && !U[i].K.Modern)) { var F = S.Land.Forts[HovFort]; if (Deploy && _zone.In(F.X, F.Z) < 0) { Once("zone", 6, "只能放在布阵区里", ' '); return; } Go(Move(GndOk ? Gnd.X : F.X, GndOk ? Gnd.Z : F.Z, G, -1, HovFort)); return; } if (HovHouse >= 0 && G.Any(i => CanIn(i, HovHouse)) && S.Land.Houses[HovHouse].Rooms != null && !(S.Ground.Houses[HovHouse]?.Razed ?? false)) { var H = S.Land.Houses[HovHouse]; if (Deploy && _zone.In(H.X, H.Z) < 0) { Once("zone", 6, "只能放在布阵区里", ' '); return; } Go(Move(H.X, H.Z, G, HovHouse)); return; } if (GndOk) Go(Move(Gnd.X, Gnd.Z, G));
    }
    // 屋里看得见的敌人，−1 没有
    public int FoeIn(int h) { if (OnTop(h)) { for (int k = 0; k < S.B.In.Length; k++) if (S.B.Alive[k] != 0 && Upon(k, h) && OwnerOf(k) is var u && Enemy(u) && S.Shown(u)) return u; return -1; } for (int i = 0; i < U.Length; i++) if (Enemy(i) && U[i].Cls is not (Cls.Veh or Cls.Air) && Txt.InHouse(S, i) == h) return i; return -1; }

    // 小地图上右键
    public void MapOrder(float x, float z) { if (Obs || Ended || Sel.Count == 0) return; Gnd = new Vector3(x, Rig.H(x, z), z); if (Mode == Md.Bomb && Sel.Any(SelectedPlane)) { Bomb(x, z, 9, -1, -1); Mode = Md.No; Hud.Dirty(); return; } if (Sel.All(i => Plane(U[i].K))) { Fly(Gnd, Gnd, false, -1); return; } var G = new List<int>(Ground_()); if (G.Count > 0) Go(Move(x, z, G)); }

    // ---- 键盘 ----
    void KeyDown(InputEventKey k)
    {
        var c = k.Keycode; if (c == Key.None) c = k.PhysicalKeycode; if (k.Echo && c is not (Key.Tab)) return; if (Sh.State == Shell.St.Result) return; int d = c is >= Key.Key1 and <= Key.Key9 ? (int)(c - Key.Key0) : 0; if (d > 0 && k.CtrlPressed) { Groups.Put(d); return; } if (d > 0 && k.ShiftPressed) { Groups.Take(d); return; }
        switch (c) { case Key.Space: Space(); return; case Key.Escape: Back(); return; case Key.Tab: Next(k.ShiftPressed ? -1 : 1); return; case Key.Equal: case Key.Plus: case Key.KpAdd: SetSpeed(Speed < 2 ? 2 : 4); return; case Key.Minus: case Key.KpSubtract: SetSpeed(Speed > 2 ? 2 : 1); return; case Key.Y: if (Rig.Follow >= 0) Rig.Unfollow(); else { foreach (var i in Sel) { Focus(i, true); break; } } return; case Key.A when k.CtrlPressed: All(); return; case Key.H when !k.CtrlPressed: PeelKey(); Hud.Dirty(); return; case Key.F1: Sh.Help(); return; case Key.F10: Sh.Settings(); return; }
        if (k.CtrlPressed || k.AltPressed || Obs) return; bool cl = false, mo = false, air = false; foreach (var i in Sel) if (Mine(i)) { if (U[i].K.Modern) mo = true; else cl = true; if (Plane(U[i].K)) air = true; } foreach (var b in Btns) { if (b.Key != c) continue; if (b.Id is "call" or "cap") { if (b.Id == "cap" && cl && !air) continue; State(b.Id, out bool sh, out _, out bool off2, out _); if (sh && !off2) Do(b.Id); continue; } if (b.Fam == 1 && !cl || b.Fam == 2 && !mo) continue; State(b.Id, out bool show, out _, out bool off, out _); if (show && !off) Do(b.Id); }
    }
    void Back() { BreakClick(); if (_dg != Dg.No) { _dg = Dg.No; _on = false; } else if (Mode is Md.Bomb or Md.Charge) Mode = Md.No; else if (Rig.Follow >= 0) Rig.Unfollow(); else if (Sel.Count > 0) { Sel.Clear(); Mode = Md.No; } else Sh.Settings(); Hud.Dirty(); }
    void Next(int d) { var L = Hud.Order(); if (L.Count == 0) return; int c = -1; foreach (var i in Sel) { c = L.IndexOf(i); if (c >= 0) break; } int n = L.Count; for (int k = 0; k < n; k++) { c = ((c + d) % n + n) % n; if (Live(L[c])) { Sel.Clear(); Sel.Add(L[c]); AirMode(); Focus(L[c]); break; } } Hud.Dirty(); }
    void Keys(float dt)
    {
        var vp = Sh.GetViewport(); var m = Sh.Mouse; if (m != Mp) { var d = m - Mp; Mp = m; if (_dg != Dg.Orbit) Drag(d); } OverGui = vp.GuiGetHoveredControl() != null; if (_dg == Dg.Orbit && !Godot.Input.IsMouseButtonPressed(MouseButton.Middle)) _dg = Dg.No; if (Sh.HasPop || vp.GuiGetFocusOwner() is LineEdit) return; bool K(Key k) => Godot.Input.IsKeyPressed(k); if (K(Key.Ctrl)) return;
        float r = 0, f = 0; if (K(Key.W) || K(Key.Up)) f++; if (K(Key.S) || K(Key.Down)) f--; if (K(Key.D) || K(Key.Right)) r++; if (K(Key.A) || K(Key.Left)) r--; bool edge = false; if (Prefs.Edge && !Sh.Test && !_on && r == 0 && f == 0 && Sh.GetWindow().HasFocus()) { var z = Rig.Size; const float E = 3; if (m.X >= 0 && m.Y >= 0 && m.X <= z.X && m.Y <= z.Y) { if (m.X < E) r--; else if (m.X > z.X - E) r++; if (m.Y < E) f++; else if (m.Y > z.Y - E) f--; edge = r != 0 || f != 0; } }
        if (r != 0 || f != 0) { float l = MathF.Sqrt(r * r + f * f), v = Rig.PanStep * dt * Prefs.PanSpeed * (K(Key.Shift) ? 2.4f : 1) * (edge ? .85f : 1) / l; Rig.Pan(r * v, f * v); } if (K(Key.Q)) Rig.Turn(1.3f * dt * Prefs.RotSpeed); if (K(Key.E)) Rig.Turn(-1.3f * dt * Prefs.RotSpeed); if (K(Key.Pageup)) Rig.Wheel(-dt * 620, Rig.Size / 2); if (K(Key.Pagedown)) Rig.Wheel(dt * 620, Rig.Size / 2);
    }

    // ---- 鼠标指着什么 ----
    void Hover() { bool over = OverGui && !_on; if (over) { Hov = Hud.HovBanner; HovHouse = HovFort = -1; GndOk = false; Cur(); return; } if (Now - _hovT < .1 && Mp == _hovM && MathF.Abs(Rig.D - _hovD) < .01f) return; Find(); Cur(); }
    void Find()
    {
        _hovT = Now; _hovM = Mp; _hovD = Rig.D; GndOk = Rig.Pick(Mp, out Gnd); Hov = Hud.Flags.At(Mp); HovHouse = HovFort = -1; float t = GndOk ? Rig.Pos.DistanceTo(Gnd) : 3000; int box = BoxAt(t); if (box >= 0 && S.Ground.Boxes[box].Hs is { Length: > 0 } hs) { HovHouse = hs[0]; if (hs.Length > 1) { float bd = 1e9f; var d = Rig.Ray(Mp); foreach (var h in hs) { var H = S.Land.Houses[h]; var v = new Vector3(H.X, H.By + H.H / 2, H.Z) - Rig.Pos; float e = (v - d * v.Dot(d)).LengthSquared(); if (e < bd) { bd = e; HovHouse = h; } } } if (S.Ground.Houses[HovHouse] is { Razed: true }) HovHouse = -1; }
        if (GndOk) foreach (var f in S.Land.Forts) if (Gnd.X > f.X0 && Gnd.X < f.X1 && Gnd.Z > f.Z0 && Gnd.Z < f.Z1) { HovFort = f.I; break; } if (HovHouse >= 0 && HovFort < 0) { var H = S.Land.Houses[HovHouse]; foreach (var f in S.Land.Forts) if (H.X > f.X0 && H.X < f.X1 && H.Z > f.Z0 && H.Z < f.Z1) { HovFort = f.I; break; } } if (Hov < 0) Hov = UnitAt(box >= 0);
    }
    // 射线先碰到的房屋盒子，t 是地面的距离
    int BoxAt(float t) { var o = Rig.Pos; var d = Rig.Ray(Mp); var v = new System.Numerics.Vector3(d.X, d.Y, d.Z) * t; var a = new System.Numerics.Vector3(o.X, o.Y, o.Z); int best = -1; float bt = 1; var L = S.Ground.Boxes; float l2 = v.X * v.X + v.Z * v.Z; for (int i = 0; i < L.Count; i++) { var b = L[i]; if (b.Hs == null) continue; float k = Math.Clamp(((b.X - a.X) * v.X + (b.Z - a.Z) * v.Z) / MathF.Max(l2, 1e-3f), 0, 1), dx = a.X + v.X * k - b.X, dz = a.Z + v.Z * k - b.Z, r = b.R + 1; if (dx * dx + dz * dz > r * r) continue; if (LandState.RayBox(b, a, v, out float t0, out _, out _) && t0 < bt) { bt = t0; best = i; } } return best; }
    int UnitAt(bool wall)
    {
        int best = -1; float bd = 1e9f; for (int i = 0; i < U.Length; i++) { if (U[i].Cls != Cls.Air || !Live(i) || !S.Shown(i) && !Friend(i)) continue; ref var q = ref S.B.U[i]; for (int k = q.AirO; k < q.AirO + q.AirN; k++) { var w = S.B.Planes[k]; if (w.Gone || w.Dead) continue; var p = Rig.Proj(new Vector3(w.X, w.Y, w.Z)); if (p.Z <= 0) continue; float r = MathF.Max(13, S.Db.Air[U[i].K.Ac].Span * .4f * Rig.PxPerM(p.Z)), d = Mp.DistanceTo(new Vector2(p.X, p.Y)); if (d < r && d < bd) { bd = d; best = i; } } } if (best >= 0) return best;
        if (GndOk) { float m = MathF.Max(1.5f, .012f * Rig.Pos.DistanceTo(Gnd)); for (int i = 0; i < U.Length; i++) { if (U[i].Cls == Cls.Air || !Live(i) || !S.Shown(i) || S.B.U[i].RideIn >= 0) continue; ref var q = ref S.B.U[i]; if (U[i].K.Modern && U[i].Cls != Cls.Veh) continue; float x = q.X, z = q.Z, dir = q.Dir, hw = q.Hw, hd = q.Hd; if (q.Veh >= 0) { var v = S.B.Vehs[q.Veh]; x = v.X; z = v.Z; dir = v.Dir; } var (s, c) = MathF.SinCos(dir); float dx = Gnd.X - x, dz = Gnd.Z - z, a = MathF.Abs(c * dx - s * dz) - hw, b = MathF.Abs(s * dx + c * dz) - hd; if (a < m && b < m) { float d = MathF.Max(0, a) + MathF.Max(0, b) + M0.Hyp(dx, dz) * .02f; if (d < bd) { bd = d; best = i; } } } if (best >= 0) return best; }
        // 小队：离鼠标最近的兵，15 像素以内
        bd = 15; for (int i = 0; i < U.Length; i++) { if (U[i].Cls is Cls.Air or Cls.Veh || !Live(i) || !S.Shown(i)) continue; ref var q = ref S.B.U[i]; var c = Rig.Proj(new Vector3(q.X, Rig.H(q.X, q.Z) + 1, q.Z)); if (c.Z <= 0) continue; float rr = (MathF.Max(q.Hw, q.Hd) * 2 + 25) * Rig.PxPerM(c.Z) + 30; if (Mp.DistanceTo(new Vector2(c.X, c.Y)) > rr) continue; int st = Math.Max(1, q.N0 / 40); for (int k = q.O; k < q.O + q.N0; k += st) { if (S.B.Alive[k] == 0) continue; var p = Rig.Proj(new Vector3(S.B.X[k], S.B.Y[k] + .9f, S.B.Z[k])); if (p.Z <= 0) continue; float d = Mp.DistanceTo(new Vector2(p.X, p.Y)); if (d < bd) { bd = d; best = i; } } } return best;
    }
    // 旗标挂在哪儿
    public bool Anchor(int i, out Vector3 p)
    {
        ref var q = ref S.B.U[i]; p = default; var K = U[i].K; if (q.RideIn >= 0) return false; if (U[i].Cls == Cls.Air) { for (int k = q.AirO; k < q.AirO + q.AirN && k < S.A.Planes.Count; k++) { var b = S.B.Planes[k]; if (b.Gone || b.Dead) continue; var a = S.A.Planes[k]; p = new Vector3(Mathf.Lerp(a.X, b.X, S.Al), Mathf.Lerp(a.Y, b.Y, S.Al) + 4, Mathf.Lerp(a.Z, b.Z, S.Al)); return true; } return false; }
        ref var o = ref S.A.U[i]; float x = Mathf.Lerp(o.X, q.X, S.Al), z = Mathf.Lerp(o.Z, q.Z, S.Al); if (q.Veh >= 0 && o.Veh >= 0) { var v = S.B.Vehs[q.Veh]; var w = S.A.Vehs[o.Veh]; x = Mathf.Lerp(w.X, v.X, S.Al); z = Mathf.Lerp(w.Z, v.Z, S.Al); p = new Vector3(x, Mathf.Lerp(w.Y, v.Y, S.Al) + 4.2f, z); return true; }
        int h = _probe[i].InH; if (!K.Modern && !OnTop(h)) h = -1; if (h >= 0) { var H = S.Land.Houses[h]; p = new Vector3(x, H.By + H.H + .8f, z); return true; } p = new Vector3(x, S.Ground.Y(x, z) + (q.Form == Form.Garrison ? 13 : K.Modern ? 3 : K.Cls == Cls.Inf ? 3.6f : 4.2f), z); return true;
    }
    Godot.Input.CursorShape _cur; void Cur() { bool x = Mode != Md.No || Sel.Count > 0 && !Obs && Hov >= 0 && !OverGui && Enemy(Hov); var c = x ? Godot.Input.CursorShape.Cross : _dg == Dg.Move || Deploy && Hov >= 0 && Mine(Hov) && !OverGui ? Godot.Input.CursorShape.Move : Godot.Input.CursorShape.Arrow; if (c != _cur) { _cur = c; Godot.Input.SetDefaultCursorShape(c); } }

    // ---- 敌人最后被看见的地方 ----
    public struct Last { public float X, Z, Dir, Hw, Hd, T; public bool Was, On; } readonly Last[] _lost; public ref Last LastOf(int i) => ref _lost[i];
    void Remember() { if (S.SeeAll || Deploy) return; for (int i = 0; i < U.Length; i++) { if (Friend(i) || U[i].Cls == Cls.Air) continue; ref var l = ref _lost[i]; bool see = Live(i) && S.Shown(i); if (see) { ref var q = ref S.B.U[i]; l.X = q.X; l.Z = q.Z; l.Dir = q.Dir; l.Hw = q.Hw; l.Hd = q.Hd; l.T = S.T; l.Was = true; l.On = false; } else l.On = l.Was && Live(i) && S.T - l.T < 60; } }
}
