using System;
using System.Collections.Generic;

namespace Era.Sim;

// 守院子、守房子、往院子和房子里冲
public sealed partial class FormBrain
{
    int FortOf(Unit e) => e.Brain is FormBrain b ? b.Fort : Rooms.YardAt(B.L, e.X, e.Z);
    // ---------- 命令：进驻。Fort 是院子号，House 是房屋号，都不写就看 X Z 落在哪儿 ----------
    bool Billet(in Order o)
    {
        if (U.Cls != Cls.Inf || U.State != UState.Ok) return false; int f = o.Fort, h = o.House; var D = B.L.D; if (f < 0 && h < 0) { f = Rooms.YardAt(B.L, o.X, o.Z, 4); if (f < 0) h = Rooms.At(B.L, o.X, o.Z, 2); } if (f >= D.Forts.Length || h >= D.Houses.Length || f < 0 && h < 0) return false; if (Garr && Fort == f && f >= 0 || House >= 0 && House == h) return true;
        var q = Order.Of(Ord.Garrison); if (f >= 0) { var R = D.Forts[f]; float s = MathF.Abs(U.Z - R.Z1) < MathF.Abs(U.Z - R.Z0) ? 1 : -1; q.X = R.X; q.Z = s > 0 ? R.Z1 + 9 : R.Z0 - 9; q.Dir = s > 0 ? C.PI : 0; q.Fort = f; }
        else { var n = B.L.Now(h); if (n == null || Room(n) < U.N) { Msg($"{U.Name} 进不去：屋里站不下这么多人"); return false; } var g = Rooms.Entry(n, U.X, U.Z, 0, 0, false, out _); if (g == null) return false; Rooms.Out(n.H, g, 5, out q.X, out q.Z); q.Dir = MathF.Atan2(n.H.X - q.X, n.H.Z - q.Z); q.House = h; }
        Leave(); q.HasDir = true; q.Run = o.Run; U.Order = q; U.Run = o.Run; U.Charge = false; if (U.Form is Form.Square or Form.Line) Reform(Form.Column); Plan(); return true;
    }
    void Arrive(in Order o)
    {
        if (o.House >= 0) { Lodge(o.House, false); return; } if (o.Fort < 0) return; var w = Q.FortU[o.Fort]; if (w != null && w != U && w.State == UState.Ok && w.N > 0) return; foreach (var e in B.Units) if (e != U && e.State == UState.Ok && e.Here && e.Form == Form.Garrison && FortOf(e) == o.Fort) return;
        var R = B.L.D.Forts[o.Fort]; float s = U.Z > R.Z ? 1 : -1; Mark(R.X, s > 0 ? R.Z1 + 4 : R.Z0 - 4); Mark(R.X, s > 0 ? R.Z1 - 3 : R.Z0 + 3); Fort = o.Fort; U.Form = Form.Garrison; _sqz = null; _thin = false; Layout(); _asg |= 5; _lx = float.NaN; FortIn(); Msg($"{U.Name} 进驻{R.Name}");
    }
    void Mark(float x, float z) { _bx[_bn & 63] = x; _bz[_bn & 63] = z; _bn++; }
    void FortIn() => Q.FortU[Fort] = U;
    // 出来：院子从离得近的门走，房子各找各的门
    void Leave()
    {
        if (House >= 0) { HouseOut(false); return; } if (!Garr) { if (Fort >= 0) Free(); return; } var R = B.L.D.Forts[Fort]; var near = Nearest(); float s = near.E != null ? near.E.Z > R.Z ? -1 : 1 : MathF.Cos(B.Fac[U.Fac].HomeDir) > 0 ? -1 : 1; Free();                                        // 背着敌人的那道门
        U.Form = Form.Column; U.Files = DefFiles(Form.Column); U.X = R.X; U.Z = s > 0 ? R.Z1 + 26 : R.Z0 - 26; U.Dir = s > 0 ? 0 : C.PI; B.Nav.Snap(Cl, ref U.X, ref U.Z); _bn = 0; Mark(R.X, s > 0 ? R.Z1 - 3 : R.Z0 + 3); Mark(R.X, s > 0 ? R.Z1 + 4 : R.Z0 - 4); Mark(U.X, U.Z); _tn = 0; Layout(); _asg |= 5; _lx = float.NaN; _ld = U.Dir; U.Still = 0; U.Dis = _dis = 6;
    }
    // 去打院子里的人：先到墙外够得着他的地方；离门近的从门口冲进去。返回 false：已经贴在墙上，站住
    bool Storm(Unit ef, float x, float z, ref float gx, ref float gz)
    {
        int k = FortOf(ef); if (k < 0) return true; var R = B.L.D.Forts[k]; bool inn = Rooms.InYard(R, x, z), foe = Rooms.InYard(R, gx, gz); if (inn == foe) return true; float s = z > R.Z ? 1 : -1, w = s > 0 ? R.Z1 : R.Z0; if (MathF.Abs(x - R.X) < 12 && MathF.Abs(z - w) < 9) { gx = R.X + Math.Clamp(x - R.X, -1.1f, 1.1f); gz = MathF.Abs(x - R.X) < 1.5f ? w + (inn ? 3 : -3) * s : w + (inn ? -2 : 2) * s; return true; }
        float a = gx - R.X0, b = R.X1 - gx, c = gz - R.Z0, d = R.Z1 - gz, m = MathF.Min(MathF.Min(a, b), MathF.Min(c, d)); if (m == a) gx = R.X0 - .7f; else if (m == b) gx = R.X1 + .7f; else if (m == c) gz = R.Z0 - .7f; else gz = R.Z1 + .7f; return M0.Hyp(gx - x, gz - z) > .5f;
    }

    // ---------- 房子 ----------
    // 每个人：_hs 0 在外头 1 往里走 2 站在自己的位置上 3 往外走；_rw 屋里的路；_be 站几号位
    byte[] _hs; RoomWalk[] _rw; short[] _be; readonly List<Berth> _bl = []; bool _doors;
    static int Room(HouseNow n) { float a = 0; foreach (var r in n.P.Rm) a += (r.X1 - r.X0) * (r.Z1 - r.Z0); return (int)(a / .65f); }
    bool Lodge(int h, bool now)
    {
        var n = B.L.Now(h); if (n == null || Room(n) < U.N) return false; foreach (var e in B.Units) if (B.Foe(U, e) && e.Here && e.State == UState.Ok && B.M.In[e.O] == h) return false; var near = Nearest(); float a = near.E != null ? MathF.Atan2(near.E.X - n.H.X, near.E.Z - n.H.Z) : U.Dir; _hs ??= new byte[U.N0]; _be ??= new short[U.N0]; _rw ??= new RoomWalk[U.N0];
        Rooms.Garrison(B.L, h, MathF.Sin(a), MathF.Cos(a), U.N, i => B.Cover.S[i].Owner < 0, _bl); for (int k = 0, r = 0; _bl.Count < U.N; k++, r = (r + 1) % n.Nr) { Rooms.Spot(n, r, k / n.Nr, out float x, out float z); var q = B.Rng(U.Id, Use.House, k); x += (q.F() - .5f) * 1.2f; z += (q.F() - .5f) * 1.2f; _bl.Add(new Berth(x, z, n.P.Fl[n.P.Rm[r].F], a, r, -1)); } // 窗口不够的在屋当中等着补
        House = h; int c = 0; var M = B.M; for (int i = 0; i < U.N0; i++) { int m = U.O + i; if (M.Alive[m] != 1) continue; _be[i] = (short)c++; _hs[i] = 0; if (now) { var b = _bl[_be[i]]; M.X[m] = b.X; M.Z[m] = b.Z; M.Fl[m] = b.Fl; M.Y[m] = n.H.By + b.Fl; M.In[m] = (short)h; M.Rm[m] = (short)b.Room; M.Dir[m] = b.Dir; _hs[i] = 2; } }
        U.Form = Form.Garrison; _sqz = null; _thin = false; U.X = n.H.X; U.Z = n.H.Z; U.Hw = n.H.W / 2; U.Hd = n.H.D / 2; _lx = float.NaN; _doors = true; if (!now) Msg($"{U.Name} 进了屋"); return true;
    }
    void HouseOut(bool rout)
    {
        int h = House; House = -1; var H = B.L.D.Houses[h]; var n = B.L.Now(h); float tx = U.Order.T == Ord.Move ? U.Order.X : B.Fac[U.Fac].HomeX, tz = U.Order.T == Ord.Move ? U.Order.Z : B.Fac[U.Fac].HomeZ; var g = n == null ? null : Rooms.Entry(n, tx, tz, 0, 0, false, out _); if (g != null) Rooms.Out(H, g, 6, out U.X, out U.Z); B.Nav.Snap(NavC.Foot, ref U.X, ref U.Z); if (!rout) { U.Form = Form.Column; U.Files = DefFiles(Form.Column); U.Dir = MathF.Atan2(U.X - H.X, U.Z - H.Z); Layout(); _asg |= 5; }
        _bn = 0; Mark(U.X, U.Z); _tn = 0; _lx = float.NaN; _ld = U.Dir; U.Still = 0; U.Dis = _dis = 6; for (int i = 0; i < U.N0; i++) if (B.M.Alive[U.O + i] == 1 && B.M.In[U.O + i] >= 0) Exit(i, rout);
    }
    void Exit(int i, bool rout)
    {
        var M = B.M; int m = U.O + i, h = M.In[m]; var n = B.L.Now(h); _hs[i] = 3; var w = _rw[i] ??= new RoomWalk(); if (n == null || Rooms.Leave(B.L, n, M.Rm[m], M.X[m], M.Z[m], M.Fl[m], U.X, U.Z, null, rout, w, out _) == null) Drop(i, m);
    }
    void Drop(int i, int m) { var M = B.M; M.In[m] = M.Rm[m] = -1; M.Fl[m] = 0; if (_hs != null) _hs[i] = 0; }                                                 // 房子没了，或者走出来了
    // 串行：放人过门，指给冲进去的人下一间
    bool HouseThink(ref float gx, ref float gz, ref float gd)
    {
        if (_doors || House >= 0) Doors(); if (House < 0) return false; U.Speed = 0; U.Still += C.DT; if (!Rooms.Livable(B.L, House)) { HouseOut(true); Stop(); return false; } return true;
    }
    void Doors()
    {
        var M = B.M; int left = 0; for (int i = 0; i < U.N0; i++)
        {
            int m = U.O + i; if (M.Alive[m] != 1) continue; int h = M.In[m]; ref var f = ref F[i];
            if (h < 0)
            {
                if (f.Hit != 3) { if (House >= 0) left++; continue; } left++; int j = M.Foe[m]; int to = House >= 0 ? House : j >= 0 ? M.In[j] : -1; var n = B.L.Now(to); if (n == null) continue; var g = Rooms.Entry(n, M.X[m], M.Z[m], 0, 0, House < 0, out _); if (g == null || !Rooms.Admit(g, B.T, House < 0)) continue; _hs ??= new byte[U.N0]; _be ??= new short[U.N0]; _rw ??= new RoomWalk[U.N0]; var w = _rw[i] ??= new RoomWalk(); bool ok;
                if (House >= 0) { var b = _bl[Math.Min(_be[i], _bl.Count - 1)]; ok = Rooms.In(B.L, n, g, b.Room, b.X, b.Z, b.Fl, w); } else { Rooms.Spot(n, g.R, i, out float x, out float z); ok = Rooms.In(B.L, n, g, g.R, x, z, n.P.Fl[g.F], w); } if (!ok) continue; M.In[m] = (short)to; M.Rm[m] = -1; _hs[i] = 1;
            }
            else
            {
                left++; if (!Rooms.Livable(B.L, h)) { Drop(i, m); continue; } if (House >= 0 || U.State != UState.Ok || _hs[i] != 2 || (B.Tick + m) % 10 != 0) continue; var n = B.L.Now(h); int j = M.Foe[m]; if (j >= 0 && M.In[j] == h && M.Rm[j] == M.Rm[m]) continue; // 冲进来的人：这间没人了就去下一间，整座都清了就出去
                if (n.Foes(B, U.Fac) == 0) { Exit(i, false); continue; } int at = M.Rm[m] >= 0 ? M.Rm[m] : Rooms.RoomOf(n, M.X[m], M.Z[m], M.Fl[m]); if (n.Foes(B, U.Fac, at) == 0) Rooms.Cleared(n, U.Fac, at, B.T); int r = Rooms.Next(B, n, U.Fac, at, B.T - 20); if (r < 0) { Exit(i, false); continue; } Rooms.Spot(n, r, i, out float x, out float z); if (Rooms.Inside(n, at, M.X[m], M.Z[m], M.Fl[m], r, x, z, n.P.Fl[n.P.Rm[r].F], _rw[i])) _hs[i] = 1;
            }
        }
        _doors = left > 0;
    }
    // 在屋里的人走一步（并行）
    void Indoors(int i, int m, ref Fm f, bool rout, ref int eng)
    {
        var M = B.M; float t = B.T, x = M.X[m], z = M.Z[m], dir = M.Dir[m]; int h = M.In[m]; var H = B.L.D.Houses[h]; int foe = M.Foe[m]; f.Mo = 0; if ((B.Tick + m) % 4 == 0) { foe = -1; float bd = 16; foreach (int j in B.Grid.Around(x, z, 4)) { if (Q.In[j] != h || MathF.Abs(M.Py[j] - M.Py[m]) > 1.2f || !B.Foe(U.Fac, B.Units[M.Un[j]].Fac)) continue; float dx = M.Px[j] - x, dz = M.Pz[j] - z, d = dx * dx + dz * dz; if (d < bd) { bd = d; foe = j; } } }
        if (foe >= 0 && (M.Alive[foe] == 0 || Q.In[foe] != h)) foe = -1; M.Foe[m] = foe; if (foe >= 0 && !rout) { float dx = M.Px[foe] - x, dz = M.Pz[foe] - z, d = M0.Hyp(dx, dz); dir = M0.To(dir, MathF.Atan2(dx, dz), .2f); if (d < 2.1f) { f.Hit = 1; eng++; M.V[m] *= .7f; M.Dir[m] = dir; if (t - M.HitT[m] > 1.2f) M.Set(m, Do.Guard, t); M.Y[m] = H.By + M.Fl[m]; return; } }
        var w = _rw?[i]; int hs = _hs?[i] ?? 0; if (w != null && !w.Done && hs is 1 or 3) { float fl = M.Fl[m], v = MathF.Min(w.Limit(fl), rout || U.Charge ? 2.6f : 1.6f) * M.Pc[m]; short rm = M.Rm[m]; float ox = x, oz = z; w.Go(ref x, ref z, ref fl, ref rm, v * C.DT); if (M0.Hyp(x - ox, z - oz) > .003f) dir = M0.To(dir, MathF.Atan2(x - ox, z - oz), .25f); M.X[m] = x; M.Z[m] = z; M.Fl[m] = fl; M.Rm[m] = rm; M.V[m] = v; M.Set(m, v > 2 ? Do.Run : Do.March, t); if (w.Done) { if (hs == 3) { M.Dir[m] = dir; Drop(i, m); return; } _hs[i] = 2; } }
        else { M.V[m] = 0; float td = House >= 0 && _be != null && _be[i] < _bl.Count ? _bl[_be[i]].Dir : dir; if (U.Tgt != null && _can) { float a = MathF.Atan2(U.Tgt.X - x, U.Tgt.Z - z); if (MathF.Abs(M0.Wrap(a - td)) < 1.4f) td = a; } dir = M0.To(dir, td, .13f); if (M.St[m] is not (Do.Aim or Do.Fire)) M.Set(m, W != null && M.Load[m] == 0 ? Do.Reload : U.Near.Count > 0 ? Do.Ready : Do.Idle, t); if (hs == 0 && _hs != null) _hs[i] = 2; }
        M.SetPose(m, Pose.Stand, t); M.Dir[m] = dir; M.Y[m] = H.By + M.Fl[m];
    }
    // 整队进屋：门外的人排队等着过门
    void MenHouse(ref int eng, ref float dis, ref int cnt)
    {
        var M = B.M; float t = B.T; var n = B.L.Now(House); int k = 0; for (int i = 0; i < U.N0; i++)
        {
            int m = U.O + i; if (M.Alive[m] != 1) continue; cnt++; ref var f = ref F[i]; f.Hit = 0; if (M.Stun[m] > t) { M.V[m] = 0; continue; } if (M.In[m] >= 0) { Indoors(i, m, ref f, false, ref eng); continue; } float x = M.X[m], z = M.Z[m]; dis += 1; int foe = M.Foe[m]; if ((B.Tick + m) % 6 == 0) foe = FoeNear(m, x, z, 3); if (foe >= 0 && M.Alive[foe] == 0) foe = -1; M.Foe[m] = foe;
            if (foe >= 0 && M0.Hyp(M.Px[foe] - x, M.Pz[foe] - z) is var e && e < 2.2f) { f.Hit = 1; eng++; M.V[m] *= .7f; M.Dir[m] = M0.To(M.Dir[m], MathF.Atan2(M.Px[foe] - x, M.Pz[foe] - z), .135f); continue; } if (n == null) continue; var g = Rooms.Entry(n, x, z, 0, 0, false, out _); if (g == null) continue; Rooms.Out(n.H, g, 0, out float gx, out float gz); float d = M0.Hyp(gx - x, gz - z); if (d < 1.5f) f.Hit = 3; if (k++ > 0 && d < 1.5f + k * .12f && d > 1) { M.V[m] *= .7f; M.Set(m, Do.Idle, t); continue; } // 门口别挤成一团
            if (Via(ref f, M.Rnd[m], x, z, gx, gz, out float wx, out float wz)) { gx = wx; gz = wz; } Walk(m, MathF.Atan2(gx - x, gz - z), d < .3f ? 0 : MathF.Min(2.6f, d * 1.2f + .5f));
        }
    }
    void Walk(int m, float hd, float q) { var M = B.M; float dir = M.Dir[m], da = M0.Wrap(hd - dir), V = M.V[m]; dir = M0.Wrap(dir + Math.Clamp(da * .40839f, -.18f, .18f)); float k = Math.Clamp((1.25f - MathF.Abs(M0.Wrap(hd - dir))) / .85f, 0, 1); V += (q * k - V) * .2f; M.X[m] += MathF.Sin(dir) * V * C.DT; M.Z[m] += MathF.Cos(dir) * V * C.DT; M.V[m] = V; M.Dir[m] = dir; M.Set(m, V > 2.9f ? Do.Run : V > .3f ? Do.March : Do.Idle, B.T); }
}
