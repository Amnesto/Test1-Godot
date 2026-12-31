using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Ui;

// 地面上画什么：选中圈、命令、射程、落点、掩体、要点、敌人最后的位置。每帧重画，全是一批实例
public sealed partial class Play
{
    static readonly Color[] CovC = [MarkPart.CovA, MarkPart.CovB, MarkPart.CovC]; static readonly Color Gold = new(1, .80f, .36f), Ghost = new(.85f, .25f, .18f);
    void Paint(MarkPart m)
    {
        if (Look_ || Sh.State == Shell.St.Result && !Look_) return; float D = Rig.D, t = Math.Clamp(.0035f * D, .13f, 1.2f); if (Deploy) for (int i = 0; i < Zones.Length; i++) { var z = Zones[i]; if (z == null) continue; bool own = !Obs && i == Me; var c = own ? new Color(1, .97f, .86f) : Col(i).SrgbToLinear(); m.Zone(z.P, z.C.X, z.C.Y, c, own ? .85f : .5f, t * (own ? 1.4f : 1), own ? 26 : 14); }
        Point(m, t);
        // 桥、渡口、村子、院子：淡淡一圈，颜色是谁占着；正在占的，里面一圈占到几成就多大
        if (!Deploy) foreach (var g in S.B.Goals) { if (g.K == GoalK.Point) continue; var c = g.Owner >= 0 ? Col(g.Owner).SrgbToLinear().Lerp(Colors.White, .15f) : MarkPart.Cream; m.Ring(g.X, g.Z, g.R, c, g.Contested ? .4f + .25f * MathF.Sin((float)Now * 5) : g.Owner >= 0 ? .42f : .22f, t, .35f); if (g.Taker >= 0 && g.Cap > .02f) m.Ring(g.X, g.Z, g.R * g.Cap, Col(g.Taker).SrgbToLinear(), .55f, t, .35f); }
        foreach (var i in Sel) if (Live(i)) Selected(m, i, D, t); if (Hov >= 0 && !Sel.Contains(Hov) && Live(Hov) && S.Shown(Hov) && !Obs || Obs && Hov >= 0 && Live(Hov)) Body(m, Hov, Enemy(Hov) ? MarkPart.Red : MarkPart.Cream, .55f, t * .8f, D);
        if (Sel.Count > 0 && Sel.Count <= 3) foreach (var f in FanL) if (f.U >= 0) DrawFan(m, f, t); if (Sel.Count > 0) { int n = 0; foreach (var i in Sel) { if (!Mine(i) || !Live(i) || ++n > 6) continue; int g = S.B.U[i].Tgt; if (g >= 0 && g < U.Length && Enemy(g)) Body(m, g, MarkPart.Aim, .7f, t, D); } }
        for (int i = 0; i < U.Length && !Obs; i++) { ref var l = ref _lost[i]; if (!l.On) continue; float a = .55f * (1 - (S.T - l.T) / 60); float hw = MathF.Max(3, l.Hw), hd = MathF.Max(2.5f, l.Hd); m.Box(l.X, l.Z, l.Dir, hw, hd, Ghost, a, t, false); }
        foreach (var s in CovL) m.Disc(s.X, s.Z, Math.Clamp(.0042f * D, .42f, 1.6f), CovC[s.Q], .85f, s.Lift(m)); if (Carrying && GndOk) Plan(m, Fitted(Carry()), t); else if (Lining) Plan(m, Fitted(Line(_g0, Gnd, Ground_())), t); else _fitT = -9; HoverSpot(m, D, t);
        if (Mode == Md.Bomb && !OverGui && GndOk) { bool drag = _dg == Dg.Bomb && _on; float r = BombR, x = drag ? _g0.X : Gnd.X, z = drag ? _g0.Z : Gnd.Z; if (Sel.Any(SelectedPlane)) { x = Math.Clamp(x, -S.Land.Radius, S.Land.Radius); z = Math.Clamp(z, -S.Land.Radius, S.Land.Radius); } if (!drag && HovHouse >= 0) { var H = S.Land.Houses[HovHouse]; m.Box(H.X, H.Z, H.A, H.W / 2 + .6f, H.D / 2 + .6f, MarkPart.Fire, .95f, t * 1.3f, false); } else { m.Ring(x, z, r, MarkPart.Fire, .95f, t * 1.3f); m.Disc(x, z, MathF.Max(.8f, r * .1f), MarkPart.Fire, .8f); } }
        bool plane = Mode == Md.Air || _dg == Dg.Air; if (plane && !OverGui && GndOk) Strip(m, t); double k = (Now - Mark_.t) / .6; if (k < 1) { float r = (3 + .03f * D) * (1 + (float)k); m.Ring(Mark_.x, Mark_.z, r, Mark_.foe ? MarkPart.Red : MarkPart.Cream, .9f * (1 - (float)k), t * 1.4f); }
    }
    // 要点：圈是占着它的那家的颜色；外圈那一截是占到几成，占住以后换成守了多久
    void Point(MarkPart m, float t)
    {
        if (Main is not { } g) return; Color C_(int f) => Col(f).SrgbToLinear().Lerp(Colors.White, .15f); var c = g.Owner >= 0 ? C_(g.Owner) : Gold; m.Ring(g.X, g.Z, g.R, c, g.Contested ? .55f + .35f * MathF.Sin((float)Now * 5) : .6f, t * 1.5f, .35f);
        float k = g.Taker >= 0 ? g.Cap : Counts(g) ? g.Hold / HoldNeed : 0; if (k <= .01f) return; if (g.Taker >= 0) c = C_(g.Taker); int n = 64, e = (int)MathF.Ceiling(k * n); float r = g.R + t * 3.2f; for (int i = 0; i < e; i++) { float a = MathF.PI + MathF.Tau * i / n, b = MathF.PI + MathF.Tau * MathF.Min(i + 1, k * n) / n; m.Seg(g.X + MathF.Sin(a) * r, g.Z + MathF.Cos(a) * r, g.X + MathF.Sin(b) * r, g.Z + MathF.Cos(b) * r, c, .95f, t * 2.6f); }
    }
    // 编队脚下：队列画框，小队每人一个圈，车画框
    void Body(MarkPart m, int i, Color c, float a, float t, float D)
    {
        ref var q = ref S.B.U[i]; ref var o = ref S.A.U[i]; var K = U[i].K; if (q.RideIn >= 0) return; float x = Mathf.Lerp(o.X, q.X, S.Al), z = Mathf.Lerp(o.Z, q.Z, S.Al), dir = o.Dir + M0.Wrap(q.Dir - o.Dir) * S.Al;
        if (K.Cls == Cls.Air) { if (Anchor(i, out var p)) m.Ring(p.X, p.Z, MathF.Max(4, S.Db.Air[K.Ac].Span * .55f), c, a, t); return; } if (q.Veh >= 0 && o.Veh >= 0) { var v = S.B.Vehs[q.Veh]; var w = S.A.Vehs[o.Veh]; var V = S.Db.Veh[v.Key]; m.Box(Mathf.Lerp(w.X, v.X, S.Al), Mathf.Lerp(w.Z, v.Z, S.Al), w.Dir + M0.Wrap(v.Dir - w.Dir) * S.Al, V.Wid / 2 + .7f, V.Len / 2 + .8f, c, a, t); return; }
        if (!K.Modern) { m.Box(x, z, dir, q.Hw + .7f, q.Hd + .8f, c, a, t); if (D < 500) { var (s, k) = MathF.SinCos(dir); float f = q.Hd + 2.2f + t * 2; m.Arrow(x + s * f, z + k * f, dir, 2.4f + t * 3, 1.8f + t * 2.4f, c, a); } return; }
        float r = Math.Clamp(.0095f * D, .62f, 3.2f), th = MathF.Min(t, r * .22f); if (D > 330) { m.Ring(x, z, MathF.Max(q.Hw, q.Hd) + 4, c, a, t); return; } for (int k = q.O; k < q.O + q.N0; k++) if (S.B.Alive[k] != 0 && !Cut(k)) { var p = S.Man(k); float up = S.B.In[k] >= 0 || p.Y - m.Hgt(p.X, p.Z) > .4f ? p.Y - m.Hgt(p.X, p.Z) : 0; m.Dec(p.X, p.Z, 0, 2 * r, 2 * r, 5, c, a, up, 0, 0, true); }
    }
    void Selected(MarkPart m, int i, float D, float t)
    {
        bool mine = Mine(i) || Obs; Body(m, i, MarkPart.Cream, .92f, t, D); if (!mine || Deploy && !Gave[i].Any) return; ref var q = ref S.B.U[i]; if (q.RideIn >= 0 && Sel.Contains(q.RideIn)) return; var o = OrderOf(i); if (o.T is Ord.Hold or Ord.Halt or Ord.Stance or Ord.Form or Ord.Floor) return; float x = q.X, z = q.Z, gx = o.X, gz = o.Z; Color c = MarkPart.Cream; if (U[i].Cls == Cls.Air) { if (!Anchor(i, out var pp)) return; x = pp.X; z = pp.Z; }
        switch (o.T) { case Ord.Attack: c = MarkPart.Red; if (o.Target < 0 || o.Target >= U.Length) return; if (Friend(o.Target) || S.Shown(o.Target)) { gx = S.B.U[o.Target].X; gz = S.B.U[o.Target].Z; } else if (_lost[o.Target].Was) { gx = _lost[o.Target].X; gz = _lost[o.Target].Z; } break; case Ord.Bomb: c = MarkPart.Fire; break; case Ord.Call: c = MarkPart.Strip; break; case Ord.Cap: c = MarkPart.Sky; break; case Ord.Load: { int v = o.V; if (v < 0 || v >= U.Length) return; gx = S.B.U[v].X; gz = S.B.U[v].Z; c = MarkPart.Ride; break; } case Ord.Pick: if (o.Target < 0 || o.Target >= U.Length) return; gx = S.B.U[o.Target].X; gz = S.B.U[o.Target].Z; c = MarkPart.Ride; break; case Ord.Unload: case Ord.Land: c = MarkPart.Ride; break; case Ord.Home: return; }
        float d = M0.Hyp(gx - x, gz - z); if (gx == 0 && gz == 0 && o.T is Ord.Unload or Ord.Land) return; float al = Sel.Count > 8 ? .55f : .9f, th = t * 1.25f; if (d > 4) { float ax = x, az = z; var P = _p[i].Path; if (P is { Count: > 0 } && o.T != Ord.Bomb && M0.Hyp(P[^1].X - gx, P[^1].Y - gz) < 12) { int s = 0; float bd = 1e9f; for (int k = 0; k < P.Count; k++) { float e = M0.Hyp(P[k].X - x, P[k].Y - z); if (e < bd) { bd = e; s = k; } } if (s + 1 < P.Count && (P[s].X - x) * (P[s + 1].X - P[s].X) + (P[s].Y - z) * (P[s + 1].Y - P[s].Y) < 0) s++; for (int k = s; k < P.Count; k++) { m.Dash(ax, az, P[k].X, P[k].Y, c, al, th, 1); ax = P[k].X; az = P[k].Y; } } else m.Dash(ax, az, gx, gz, c, al, th, 1); }
        if (o.T == Ord.Bomb) { if (o.House >= 0 && o.House < S.Land.Houses.Length) { var H = S.Land.Houses[o.House]; m.Box(H.X, H.Z, H.A, H.W / 2 + .5f, H.D / 2 + .5f, c, .9f, t, false); } else m.Ring(gx, gz, MathF.Max(2, o.R), c, .9f, t); return; } if (o.T == Ord.Cap) { m.Ring(gx, gz, MathF.Max(60, o.R), c, .6f, t * 1.2f, .3f); return; } if (o.T == Ord.Land || o.T == Ord.Unload && U[i].K.Hel) { m.Pad(gx, gz, 9, c, .9f, t); return; } if (o.T == Ord.Attack || o.T is Ord.Load or Ord.Pick) { if (o.T == Ord.Attack && S.Shown(o.Target)) Body(m, o.Target, c, .85f, t, D); return; }
        if (o.House >= 0 && o.House < S.Land.Houses.Length) { var H = S.Land.Houses[o.House]; m.Box(H.X, H.Z, H.A, H.W / 2 + .5f, H.D / 2 + .5f, MarkPart.Ride, .85f, t, false); return; } if (d <= 4) return; if (U[i].K.Modern || U[i].Cls == Cls.Air) { m.Ring(gx, gz, Math.Clamp(.011f * D, 1.6f, 5), c, .85f, t); return; }
        var g = new Goal { U = i, X = gx, Z = gz, Files = o.Files }; Shape(g, out float hw, out float hd); float dir = o.HasDir ? o.Dir : q.Dir; m.Box(gx, gz, dir, hw + .5f, hd + .5f, c, .7f, t * .9f); var (sn, cs) = MathF.SinCos(dir); float f = hd + 2 + t * 2; m.Arrow(gx + sn * f, gz + cs * f, dir, 2.4f + t * 3, 1.8f + t * 2.4f, c, .8f);
    }
    // 能打到哪儿：亮的打得着，红的被自己人挡着，暗的被地形挡着；两边远近差得多的地方只连一条细线
    void DrawFan(MarkPart m, Fan f, float t)
    {
        var K = U[f.U].K; bool full = f.Arc > 3.1f, fade = Sel.Count > 1; float al = fade ? .5f : .72f; var c = MarkPart.Cream; int n = f.N; float da = full ? MathF.Tau / n : 2 * f.Arc / n, a0 = full ? f.Dir : f.Dir - f.Arc; if (f.Near > 1) m.Ring(f.X, f.Z, f.Near, MarkPart.Red, .4f, t * .8f, .4f); if (!f.Done && f.Len[0] == 0) return; int top = f.Done ? n : Math.Min(n, f.K);
        for (int k = 0; k < n; k++) { int a = k, b = full ? (k + 1) % n : k + 1; if (f.Len[a] == 0 || f.Len[b] == 0) continue; float ra = f.R * f.Len[a], rb = f.R * f.Len[b]; var (sa, ca) = MathF.SinCos(a0 + da * k); var (sb, cb) = MathF.SinCos(a0 + da * (k + 1)); bool mate = f.St[a] == 1 && f.St[b] == 1, land = f.St[a] == 2 || f.St[b] == 2; bool jump = K.Modern && MathF.Abs(ra - rb) > f.R * .2f; m.Seg(f.X + sa * ra, f.Z + ca * ra, f.X + sb * rb, f.Z + cb * rb, mate ? MarkPart.Red : c, mate ? .7f : jump ? al * .22f : land ? al * .5f : al, mate ? t * 2.2f : jump ? t * .6f : t); }
        if (!full) foreach (var a in new ReadOnlySpan<float>([a0, a0 + da * n])) { var (s, k) = MathF.SinCos(a); float h = S.B.U[f.U].Hd + 3; m.Seg(f.X + s * h, f.Z + k * h, f.X + s * f.R, f.Z + k * f.R, c, al * .55f, t * .8f); } if (!full && f.R > 90 && K.Cls != Cls.Art) { int j = 14; for (int k = 0; k < j; k++) { float a = a0 + 2 * f.Arc * (k + .25f) / j, b = a0 + 2 * f.Arc * (k + .75f) / j; var (sa, ca) = MathF.SinCos(a); var (sb, cb) = MathF.SinCos(b); m.Seg(f.X + sa * 60, f.Z + ca * 60, f.X + sb * 60, f.Z + cb * 60, c, al * .6f, t * .8f); } }
    }
    // 部署时预告的是真能放下的位置。找空地要算一会儿，所以隔几帧算一次：花了多久就歇十倍那么久
    double _fitT = -9, _fitW; List<Goal> _fit; List<Goal> Fitted(List<Goal> L) { if (!Deploy) return L; if (Now - _fitT < _fitW && _fit != null) return _fit; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); _fit = Fit(L, out _); _fitT = Now; _fitW = Math.Min(.25, System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalSeconds * 10); return _fit; }
    // 松手以后每队站哪儿：队列按真实的排数画每个人，其余画框
    void Plan(MarkPart m, List<Goal> L, float t)
    {
        int men = 0; foreach (var g in L) if (!U[g.U].K.Modern) men += S.B.U[g.U].N; int st = men > 2600 ? 1 + men / 2600 : 1; foreach (var g in L)
        {
            var K = U[g.U].K; ref var q = ref S.B.U[g.U]; Shape(g, out float hw, out float hd); var c = Col(U[g.U].Fac).SrgbToLinear().Lerp(Colors.White, .12f); float dir = g.HasDir ? g.Dir : q.Dir; var (s, k) = MathF.SinCos(dir); if (g.Bad) c = MarkPart.Red; m.Box(g.X, g.Z, dir, hw + .6f, hd + .6f, c, .9f, t); float f = hd + 2 + t * 2; m.Arrow(g.X + s * f, g.Z + k * f, dir, 3 + t * 3, 2.4f + t * 2.4f, c, .95f); if (K.Modern || K.Cls is Cls.Art or Cls.Gen || K.Big != BigK.No || (g.Form ?? q.Form) == Form.Square) continue;
            var fm = g.Form ?? q.Form; int files = g.Files > 0 ? g.Files : q.Files > 0 ? q.Files : Math.Max(1, (int)(hw * 2 / Gap(K, fm))); float dx = Gap(K, fm), dz = K.Cls == Cls.Cav || fm == Form.Skirm ? 3.1f : 1.05f; int rows = (q.N + files - 1) / files; for (int i = 0; i < q.N; i += st) { int row = i / files, inRow = Math.Min(files, q.N - row * files); float a = (i % files - (inRow - 1) / 2f) * dx, b = ((rows - 1) / 2f - row) * dz; m.Disc(g.X + k * a + s * b, g.Z - s * a + k * b, K.Cls == Cls.Cav ? .8f : .34f, c, .8f); }
        }
    }
    // 右键会让它去哪：房子描绿边（空着能进）或红边（里头有敌人）
    void HoverSpot(MarkPart m, float D, float t)
    {
        if (OverGui || Obs || Mode != Md.No || Busy_ || Sel.Count == 0) return; if (HovHouse >= 0 && Now - _hovT > .12 && Hov < 0) { bool foot = false; foreach (var i in Sel) if (Mine(i) && OnFoot(U[i].K) && U[i].K.Modern) foot = true; var H = S.Land.Houses[HovHouse]; if (foot && H.Rooms != null) { bool foe = FoeIn(HovHouse) >= 0; m.Box(H.X, H.Z, H.A, H.W / 2 + .5f, H.D / 2 + .5f, foe ? MarkPart.Red : MarkPart.Ride, .9f, t * 1.1f, false); } } else if (HovFort >= 0 && Hov < 0) { bool cl = false; foreach (var i in Sel) if (Mine(i) && U[i].Cls == Cls.Inf && !U[i].K.Modern) cl = true; if (cl) { var F = S.Land.Forts[HovFort]; m.Box(F.X, F.Z, 0, (F.X1 - F.X0) / 2, (F.Z1 - F.Z0) / 2, MarkPart.Ride, .8f, t * 1.2f, false); } }
    }
    // 弹带：飞机从哪边来、炸弹落多长一条
    void Strip(MarkPart m, float t)
    {
        int f = -1; foreach (var i in Sel) if (Plane(U[i].K)) { f = i; break; } if (f < 0) return; var A = S.Db.Air[U[f].K.Ac]; bool drag = Airing; float x = drag ? (_g0.X + Gnd.X) / 2 : Gnd.X, z = drag ? (_g0.Z + Gnd.Z) / 2 : Gnd.Z, d = drag ? MathF.Atan2(Gnd.X - _g0.X, Gnd.Z - _g0.Z) : S.Setup.Factions[Math.Max(0, Me)].HomeDir; x = Math.Clamp(x, -S.Land.Radius, S.Land.Radius); z = Math.Clamp(z, -S.Land.Radius, S.Land.Radius); if (CapMode && !A.Bm) { m.Ring(x, z, 200, MarkPart.Sky, .8f, t * 1.3f, .3f); m.Disc(x, z, 3 + t * 2, MarkPart.Sky, .7f); return; } if (Hov >= 0 && !drag && Enemy(Hov)) { Body(m, Hov, MarkPart.Strip, .95f, t * 1.2f, Rig.D); x = S.B.U[Hov].X; z = S.B.U[Hov].Z; }
        int nb = J.Fs(A.Raw, "bomb") is { Length: > 1 } b ? (int)b[1] : 0; float len = A.Hv ? 320 : A.Bm && A.Big ? 120 : A.Low ? 80 : A.Bm ? MathF.Min(120, 34 + 5 * nb) : 70, hw = A.Hv ? 62 : A.Bm ? .45f * A.Span + 4 : 9; m.Box(x, z, d, hw, len / 2, MarkPart.Strip, .9f, t * 1.2f, false); var (s, c) = MathF.SinCos(d); for (int k = 0; k < 3; k++) { float e = -len / 2 - 12 - k * 14 + (float)(Now * 20 % 14); m.Arrow(x + s * e, z + c * e, d, 7, 6, MarkPart.Strip, .85f - k * .2f); }
    }
}
