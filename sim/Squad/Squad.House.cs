using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 屋里：进门翻窗、守窗口、面对面、扔进屋的手榴弹、分组逐屋清剿、着火了往外撤。
// 门由谁先过、谁推开是大家共用的，只在 Think 里动（Doors、Assault）；每个人怎么走在 Men 里；看见谁在 Act 里
public sealed partial class SquadBrain
{
    // 一次强攻：几个组，各走各的门。Ph 0 贴墙集合 1 破门、扔手榴弹 2 一个个进 3 在里头清；Go 正在清哪间；St 0 刚到 1 扔了手榴弹等着炸 2 上
    sealed class Party { public RoomGate G; public int Ph, Go = -1, St, N; public float T, F = -1, Gb, Gt, Ct = -1, Sq, Bt; public int Bi = -1, Step; }
    sealed class Raid { public int H, N; public Party[] T; public float T0, Since; public Unit Tg; }
    Raid _as; float _evT, _csT, _tsT, _mtT = -99; bool _fought; int _held = -1;
    static readonly Dictionary<string, string> Names = new() { ["slab"] = "板楼", ["hut6"] = "营房", ["h1"] = "瓦房", ["h2"] = "小洋楼", ["tower8"] = "岗楼", ["tower6"] = "瞭望塔", ["chkp"] = "岗亭", ["flat"] = "公寓楼", ["shell"] = "烧空的公寓", ["plant"] = "厂房", ["frame"] = "厂房废墟", ["depot"] = "仓库大楼", ["reich"] = "国会大厦", ["abbey"] = "修道院", ["silo"] = "谷仓塔", ["church"] = "教堂", ["chapel"] = "小教堂", ["manor"] = "庄园", ["barn"] = "谷仓", ["hall"] = "长屋", ["station"] = "车站", ["castle"] = "城堡", ["windmill"] = "风车", ["granary"] = "粮仓", ["cntemple"] = "庙" };
    string Name(int h) => L.Top(h) ? L.D.Houses[h].K == "gate" ? "城门楼" : "城墙" : Names.TryGetValue(L.D.Houses[h].K ?? "", out var s) ? s : "那栋房子"; void Tell(string s) => B.Say(new Ev { T = EvT.Msg, S = s, A = U.Id, Fac = 255 });
    public string Status => _as == null ? $"{U.Order.T}{(_path != null ? " 走" : "")}" : string.Join(' ', Array.ConvertAll(_as.T, q => $"组{q.N}人段{q.Ph}清{q.Go}/{q.St}"));                // 调试用：强攻进行到哪一步
    public bool Wants(int i) { var s = S[i - O]; return !s.On && _path != null && s.Th == 0 && M.Foe[i] < 0 && !U.Pinned && !U.Low && B.T > s.Ab + 1; }  // 测试用：这个人想去别处、又没有别的事
    public string Man(int i) { var s = S[i - O]; return $"屋{M.In[i]} 间{M.Rm[i]} 高{M.Fl[i]:0.0} 过门{s.Pass} 位{s.Slot} 到{s.On} 路{(s.W == null ? "无" : $"{s.W.I}/{s.W.N}@{s.W.House}")} 盯{s.Hf} 等{s.Wait:0.0} 动身{s.Ab - B.T:0.0} 口{(s.Gate == null ? "无" : s.Gate.K + $"{s.Gate.F}")} 速{M.V[i]:0.0} {M.St[i]}"; }
    bool Burning(int h) => L.Houses[h]?.Fire > .26f;
    int InHouse(int h) { int n = 0; for (int i = O; i < O + N0; i++) if (Up(i) && M.In[i] == h) n++; return n; }
    Vector3 At(House h, RoomGate g) { h.World(g.Mx, g.Mz, out float x, out float z); return new(x, h.By + h.Rooms.Fl[g.F] + 1, z); }

    // ---- 门口（串行）----
    void Doors()
    {
        float t = B.T; if (_hin >= 0 && _as == null && U.State == UState.Ok && t - _gT > (_gate == null || _gate.Blocked ? 1 : 25)) Gate(_hin); for (int j = 0; j < N0; j++)
        {
            int i = O + j; var s = S[j]; if (!Up(i)) continue; int h = M.In[i]; if (h >= 0 && !Rooms.Livable(L, h)) { M.In[i] = -1; M.Rm[i] = -1; M.Fl[i] = 0; s.Pass = 0; s.W?.Clear(-1); s.Hf = -1; s.Drop = true; }     // 房子没了
            if (s.Jump == 9) { s.Jump = 0; if (B.Rng(i, Use.Fall).P(.13f)) { B.Hurt(i, Outcome.Disabled, Cause.Fall, -1, -1, 255, U.X, U.Z); if (U.N < 1) return; continue; } M.Stun[i] = MathF.Max(M.Stun[i], t + .8f); }                      // 从二楼跳下来
            if (s.Drop) { s.Drop = false; Cv.Release(i); s.Slot = -1; s.Gx = M.X[i]; s.Gz = M.Z[i]; s.On = true; M.Up[i] = 0; } if (s.Pass == 2 && s.Gate is { Open: false } o) { o.Open = true; o.Bar = false; B.Say(new Ev { T = EvT.Door, P = new(M.X[i], M.Y[i] + 1, M.Z[i]), A = h, Fac = 255 }); }
            if (!s.Door) continue; s.Door = false; if (M.In[i] >= 0) continue; if (_as != null) { var T = _as.T[s.Team]; var n = L.Now(_as.H); if (n != null && T.G != null && T.Ph >= 2 && Rooms.Admit(T.G, t, false, T.G.W > 1.8f ? .26f : .46f)) { n.H.World(T.G.Ix, T.G.Iz, out float x, out float z); Enter(i, s, n, T.G, T.G.R, x, z, n.P.Fl[T.G.F]); } continue; }
            if (Bound(s) is not { } g || L.Now(_hin) is not { } q) continue; if (q.Foes(B, U.Fac) > 0) { if (!_hq && Storm(_hin, null)) return; U.Order = Order.Of(Ord.Hold); _path = null; Post(U.X, U.Z, Face, false, -1, false); Start(.4f); return; }                 // 屋里有敌人：不能再当没事往里走
            bool was = g.Open; if (Rooms.Admit(g, t, q.Side >= 0 && B.Foe(U.Fac, (byte)q.Side))) Enter(i, s, q, g, Cv.S[s.Slot].Room, s.Gx, s.Gz, Cv.Floor(s.Slot)); if (!was && g.Open) B.Say(new Ev { T = EvT.Door, P = At(q.H, g), A = _hin, Fac = 255 });
        }
    }
    void Enter(int i, Sol s, HouseNow n, RoomGate g, int to, float x, float z, float fl) { s.W ??= new RoomWalk(); if (!Rooms.In(L, n, g, to, x, z, fl, s.W)) { s.Drop = true; return; } M.In[i] = (short)n.H.I; M.Rm[i] = -1; M.Fl[i] = L.Y(M.X[i], M.Z[i]) - n.H.By; s.Pass = 1; s.On = false; s.Mp = null; s.Wait = 0; s.Hf = -1; s.Spot = -1; M.Up[i] = 0; }

    // 每秒一次：着火了走人；敌人进了屋、自己人手够就反过来清；占下、守住了说一声
    void Lodging(int h)
    {
        var n = L.Now(h); if (n == null) return; float t = B.T; if (n.Both) { _hot = t; if (!_fought) { _fought = true; _held = n.Side; if (n.Side != U.Fac && t - _mtT > 12 && Speaker(h)) { _mtT = t; Tell(L.Top(h) ? $"{U.Name} 登上了{Name(h)}，正在争夺" : $"{U.Name} 打进了{Name(h)}，正在逐屋争夺"); } } } else if (_fought && t - n.Hot > 1.5f) { _fought = false; if (n.Foes(B, U.Fac) == 0 && Speaker(h)) Tell($"{U.Name} {(_held == U.Fac ? "守住" : "夺下")}了{Name(h)}"); }
        if (Burning(h) && t > _evT) { _evT = t + 14; Quit(); Tell($"{Name(h)}烧起来了，{U.Name} 往外撤"); Flee(h); return; }
        if (!n.Both || _as != null || U.Cls != Cls.Inf || Mode != 0 || U.Order.T == Ord.Move || U.Morale <= 38 || t < _csT) return; _csT = t + 3; int me = 0; for (int f = 0; f < n.Tot.Length; f++) if (!B.Foe(U.Fac, (byte)f)) me += n.Tot[f]; if (InHouse(h) >= 2 && me >= n.Foes(B, U.Fac) * 1.25f) Storm(h, null, true);
    }
    bool Speaker(int h) { foreach (var u in B.Fac[U.Fac].Units) if (u != U && u.Id < U.Id && u.Fights && u.Brain is SquadBrain q && q.HomeOf(u) == h) return false; return true; }
    void Flee(int h)
    {
        var o = L.D.Houses[h]; Threat(U.X, U.Z, float.NaN, out float tx, out float tz); float bs = -1e9f, X = U.X, Z = U.Z; for (int q = 0; q < 16; q++) { float a = q / 16f * C.TAU, r = o.R + 9, x = o.X + MathF.Sin(a) * r, z = o.Z + MathF.Cos(a) * r; if (B.Nav.Cost(NavC.Foot, x, z) > 9 || !B.Nav.Stand(x, z)) continue; float s = -(MathF.Sin(a) * tx + MathF.Cos(a) * tz) * 6 - M0.Hyp(x - U.X, z - U.Z) * .15f - (Rooms.At(L, x, z, 2) >= 0 ? 9 : 0); if (s > bs) { bs = s; X = x; Z = z; } }
        if (bs > -1e8f) { U.Order = Order.Move(X, Z, true); Go(X, Z, float.NaN, true, false, false, -1, false); }
    }

    // ---- 屋里的一个人（并行）。返回 false：他已经在外头了 ----
    bool Indoor(int i, Sol s)
    {
        float t = B.T; int h = M.In[i]; var n = L.Now(h); M.WalkT[i] = -1; M.Tm[i] -= DT; if (n == null) { M.V[i] = 0; return true; } bool rout = U.State == UState.Rout, foes = n.Foes(B, U.Fac) > 0; var a = _as != null && _as.H == h ? _as : null; bool quick = a != null || U.Run || U.Danger || rout; s.Eye = -1;
        if (s.Pass != 0) { if (s.W == null || s.W.Done) s.Pass = s.Pass == 2 ? (byte)2 : (byte)0; else Along(i, s, quick ? InGo : InWalk); if (s.Pass == 2) { if (s.W == null || s.W.Done) { Leave(i, s); return false; } } else if (M.Rm[i] >= 0) s.Pass = 0; return true; }     // 正在过门、翻窗
        int j = s.Hf; if (j >= 0 && M.Here(j) && (!rout || t < s.Ab) && Meet(i, s, n, j, a)) return true; if (a != null) return Clear(i, s, n, a); int c = s.Slot; bool mine = c >= 0 && !rout && Cv.From(c) == Cover.Src.House && Cv.S[c].Ref == h && Cv.S[c].Room >= 0, walking = s.W != null && !s.W.Done && s.W.House == h;
        if (mine)
        {
            if (s.On) { if (foes && Watch(i, s, n)) return true; M.V[i] = 0; M.Tm[i] += DT; Stay(i, s, 0); return true; } if (t < s.Ab) { Idle(i); return true; } if (!walking) { s.W ??= new RoomWalk(); if (!Rooms.Inside(n, M.Rm[i], M.X[i], M.Z[i], M.Fl[i], Cv.S[c].Room, s.Gx, s.Gz, Cv.Floor(c), s.W)) { s.Drop = true; Idle(i); return true; } }
            Along(i, s, quick ? InGo : InWalk); if (s.W.Done) Arrive(i, s); return true;
        }
        if (!rout && _path == null && U.Order.T == Ord.Hold && (c < 0 && (_hin == h || foes))) { s.On = true; if (foes && Watch(i, s, n)) return true; Idle(i); return true; }          // 没分到位子：在屋里待着
        if (!walking)
        {
            if (t < s.Ab) { Idle(i); return true; } float X = s.Gx, Z = s.Gz; if (_path is { Count: > 0 } p) { var q = p[Math.Min(p.Count - 1, 1)]; X = q.X; Z = q.Y; } s.W ??= new RoomWalk(); byte fac = U.Fac; Func<int, bool> hot = foes ? r => n.Foes(B, fac, r) > 0 : null; s.Gate = Rooms.Leave(L, n, M.Rm[i], M.X[i], M.Z[i], M.Fl[i], X, Z, hot, rout, s.W, out int jump);
            if (s.Gate == null) { s.W.Clear(-1); s.Ab = t + 1.2f; Idle(i); Pos(i, Pose.Crouch); return true; } s.Jump = (byte)jump;                                                            // 困住了：就地死拼
        }
        if (s.W.Next.Kind is 1 or 2 or 4) { s.Pass = 2; M.Rm[i] = -1; } Along(i, s, quick ? InGo * 1.15f : InWalk); if (!s.W.Done && (s.W.Next.Kind is 1 or 2 or 4)) { s.Pass = 2; M.Rm[i] = -1; } if (s.W.Done) { Leave(i, s); return false; } return true;
    }
    void Idle(int i) { M.V[i] = 0; M.Up[i] = 0; Pos(i, U.Danger ? Pose.Crouch : Pose.Stand); Act(i, U.Danger ? Do.Ready : Do.Idle); }
    // 出来了：从最近的拐点接着走
    void Leave(int i, Sol s)
    {
        M.In[i] = -1; M.Rm[i] = -1; M.Fl[i] = 0; s.Pass = 0; s.Hf = -1; s.Eye = -1; s.Mp = null; s.Gate = null; s.W?.Clear(-1); s.Jump = s.Jump > 0 ? (byte)9 : (byte)0; s.Lo *= .5f; s.Best = 1e9f; s.Stk = 0; if (_path != null) { float bd = 1e9f; for (int k = 0; k < _path.Count; k++) { float d = M0.Hyp(_path[k].X - M.X[i], _path[k].Y - M.Z[i]); if (d < bd) { bd = d; s.Wi = k; } } }
    }
    // 沿着屋里的路走一步。前头有人堵着就等一下，最多等 1.1 秒
    void Along(int i, Sol s, float sp)
    {
        var w = s.W; if (w.Done) return; ref var hop = ref w.Next; float x = M.X[i], z = M.Z[i], dx = hop.X - x, dz = hop.Z - z, d = M0.Hyp(dx, dz); sp = MathF.Min(sp, w.Limit(M.Fl[i])) * M.Pc[i]; if (d > .1f)
        {
            float ax = x + dx / d * .7f, az = z + dz / d * .7f; bool wait = false; foreach (int j in B.Grid.Around(ax, az, .42f)) if (j != i && M.Alive[j] == 1 && MathF.Abs(M.Py[j] - M.Y[i]) < 1.2f && M0.Hyp(M.Px[j] - ax, M.Pz[j] - az) < .42f && (M0.Hyp(M.Vx[j], M.Vz[j]) > .1f ? j < i : s.Wait < .8f)) { wait = true; break; }
            if (wait) { s.Wait += DT; if (s.Wait < 1.1f) { M.V[i] = 0; Pos(i, Pose.Stand); Act(i, Do.Ready); return; } } else s.Wait = 0; Face2(i, MathF.Atan2(dx, dz), 9);
        }
        w.Go(ref M.X[i], ref M.Z[i], ref M.Fl[i], ref M.Rm[i], sp * DT); M.V[i] = sp; M.Up[i] = 0; Pos(i, Pose.Stand); Act(i, sp > 2.05f ? Do.Run : Do.March);
    }
    // 眼前有敌人：能打就打；步枪打一枪就挺着刺刀扑上去
    bool Meet(int i, Sol s, HouseNow n, int j, Raid a)
    {
        float t = B.T, dx = M.Px[j] - M.X[i], dz = M.Pz[j] - M.Z[i], d = MathF.Max(.01f, M0.Hyp(dx, dz)), off = Face2(i, MathF.Atan2(dx, dz), 9); var w = s.G?.W; bool gun = w != null && s.G.T != Arms.Tube; M.Up[i] = 1; if (s.Same && d > 1.5f && (a != null || !gun || M.Mag[i] <= 0 && d < 4) && (!gun || w.Cycle > 1.1f && M.Tm[i] > .35f || M.Mag[i] <= 0) && off < 1)
        {
            float k = MathF.Min(d - 1.1f, InGo * 1.1f * DT); M.X[i] += dx / d * k; M.Z[i] += dz / d * k; if (M.Rm[i] >= 0 && n.H.Top == null) { var r = n.P.Rm[M.Rm[i]]; n.H.Local(M.X[i], M.Z[i], out float u, out float v); n.H.World(Math.Clamp(u, r.X0 + .3f, r.X1 - .3f), Math.Clamp(v, r.Z0 + .3f, r.Z1 - .3f), out M.X[i], out M.Z[i]); } M.V[i] = InGo; Pos(i, Pose.Stand); Act(i, Do.Run); s.W?.Clear(-1); s.Spot = -1; return true;
        }
        M.V[i] = 0; if (gun && M.Mag[i] <= 0) { Pos(i, Pose.Crouch); if (M.St[i] != Do.Reload) { Act(i, Do.Reload); M.Tm[i] = w.Reload * (.9f + .25f * B.Rng(i, Use.Reload).F()); } else if (M.Tm[i] <= 0) { M.Mag[i] = (short)w.MagN; Act(i, Do.Ready); M.Tm[i] = .2f; } return true; } if (!gun && !s.Same) return false;
        bool win = s.On && s.Slot >= 0 && Cv.S[s.Slot].K == CovK.Win; Pos(i, a == null && (i - O) % 3 != 0 && !win ? Pose.Crouch : Pose.Stand); if (M.St[i] != Do.Fire || t - M.T0[i] > .4f) Act(i, Do.Aim); if (a == null && s.W != null && !s.On) s.W.Clear(-1); s.Exp = true; return true;
    }
    // 敌人在隔壁还没照面：盯着门，扔颗手榴弹过去。守门口的隔两间也转过去听着，窗口的照样朝外打
    bool Watch(int i, Sol s, HouseNow n)
    {
        int r = M.Rm[i]; if (r < 0) return false; RoomPlan.Link e = null; foreach (var q in n.P.Rm[r].Nb) if (n.Foes(B, U.Fac, q.R) > 0) { e = q; break; } if (e != null) s.Eye = e.R; else { if (s.Slot < 0 || Cv.S[s.Slot].K != CovK.Post) return false; foreach (var q in n.P.Rm[r].Nb) { foreach (var m in n.P.Rm[q.R].Nb) if (m.R != r && n.Foes(B, U.Fac, m.R) > 0) { e = q; break; } if (e != null) break; } if (e == null) return false; }
        n.H.World(e.P[0], e.P[1], out float x, out float z); M.V[i] = 0; M.Up[i] = 1; Pos(i, Pose.Crouch); Act(i, Do.Aim); Face2(i, MathF.Atan2(x - M.X[i], z - M.Z[i]), 7); return true;
    }
    // Act：看看屋里谁在眼前。猛一照面要愣一下，守着门口的反应快
    void Eyes(int i, Sol s)
    {
        int h = M.In[i]; var n = L.Now(h); if (n == null || n.Foes(B, U.Fac) == 0) { s.Hf = -1; return; } int j = s.Hf; if (j < 0 || !M.Here(j) || !L.Same(M.In[j], h) || (B.Tick + i) % 8 == 0)
        {
            int b = -1; float bd = 1e9f; foreach (int k in B.Grid.Around(M.X[i], M.Z[i], n.H.Top != null ? 30 : MathF.Min(30, n.H.R * 2))) { if (M.Alive[k] != 1 || !L.Same(M.In[k], h)) continue; var e = B.Units[M.Un[k]]; if (!B.Foe(U, e)) continue; float d = Far(i, k) + (M.Rm[k] == M.Rm[i] ? 0 : 3) + (e.State == UState.Rout ? 4 : 0); if (d < bd && Rooms.SeeIn(L, M, i, k)) { bd = d; b = k; } }
            if (j < 0 && b >= 0) M.Tm[i] = MathF.Max(M.Tm[i], .22f + .35f * B.Rng(i, Use.House).F() + (s.On ? 0 : .2f) + U.Sup * .004f); j = b;
        }
        s.Hf = j; s.Same = j >= 0 && M.Rm[j] == M.Rm[i]; if (s.Eye >= 0 && j < 0 && s.Gr > 0 && s.Th == 0 && (B.Tick + i) % 20 == 0 && B.Rng(i, Use.House, 1).P(.05f)) Into(i, s, n, s.Eye);
    }
    // 往一间屋里扔手榴弹：只炸这一间。屋里有自己人不扔
    bool Into(int i, Sol s, HouseNow n, int room)
    {
        if (B.T < _tsT || _hg == null || s.Th != 0 || n.H.Top != null) return false; for (int f = 0; f < B.Fac.Count; f++) if (!B.Foe(U.Fac, (byte)f) && n.In(f, room) > 0) return false; var R = n.P.Rm[room]; var r = B.Rng(i, Use.House, 2); float X = (R.X0 + R.X1) / 2, Z = (R.Z0 + R.Z1) / 2; n.H.World(X, Z, out float x, out float z); foreach (int k in B.Grid.Around(x, z, M0.Hyp(R.X1 - R.X0, R.Z1 - R.Z0) / 2 + .5f)) if (M.Alive[k] == 1 && M.In[k] == n.H.I && M.Rm[k] == room && B.Foe(U, B.Units[M.Un[k]]) && r.P(.5f)) n.H.Local(M.X[k], M.Z[k], out X, out Z);
        X = Math.Clamp(X + r.R(-1.1f, 1.1f), R.X0 + .4f, R.X1 - .4f); Z = Math.Clamp(Z + r.R(-1.1f, 1.1f), R.Z0 + .4f, R.Z1 - .4f); n.H.World(X, Z, out x, out z); s.Gr--; _tsT = B.T + 1.6f + r.F(); s.ThP = s.ThV = new(x, n.H.By + R.Y + .1f, z); s.ThH = n.H.I; s.ThD = 1; Wind(i, s, 1, _hg); return true;
    }

    // ---- 强攻（串行）----
    bool Storm(int h, Unit tg, bool inside = false)
    {
        if (U.Cls != Cls.Inf || L.Now(h) is not { } n || U.N < 1 || Burning(h)) return false; float t = B.T; var H = n.H; Threat(H.X, H.Z, float.NaN, out float tx, out float tz); var g1 = Rooms.Entry(n, U.X, U.Z, tx, tz, true, out float c1); if (H.Top != null && !inside && (g1 == null || c1 > 60)) { bool up = false; for (int k = 0; k < 1 + U.N / 8; k++) up |= Walls.Raise(B, h, U.X, U.Z); if (up) { Rooms.Refresh(L, n); g1 = Rooms.Entry(n, U.X, U.Z, tx, tz, true, out c1); } } if (g1 == null && !inside) return false; int nt = U.N >= 8 ? 3 : U.N >= 4 ? 2 : 1; float c2 = 1e9f; var g2 = nt > 1 && g1 != null ? Rooms.Entry(n, U.X, U.Z, tx, tz, true, out c2, g1) : null; bool two = g2 != null && c2 < c1 + 26; _gate = null; _hin = -1; _trp = false; _path = null; _pw = null;
        var T = new Party[nt]; for (int k = 0; k < nt; k++) T[k] = new Party { G = two && k == nt - 1 ? g2 : g1, T = t }; Span<int> inn = stackalloc int[3]; inn.Clear(); int q = 0; for (int i = O; i < O + N0; i++) { if (!Up(i)) continue; var s = S[i - O]; var r = B.Rng(i, Use.House, 3); Cv.Release(i); s.Slot = -1; s.On = false; s.Door = false; s.Spot = -1; s.Mp = null; s.Wi = 0; s.Stk = 0; s.Best = 1e9f; s.Try = 0; s.Ab = t + r.F() * .4f; if (s.Pass == 0) s.W?.Clear(-1); M.Foe[i] = -1; s.Team = Math.Min(nt - 1, q * nt / U.N); s.Seat = T[s.Team].N++; if (M.In[i] == h) inn[s.Team]++; q++; }
        bool all = true; for (int k = 0; k < nt; k++) if (inn[k] * 2 >= T[k].N) T[k].Ph = 3; else all = false; _as = new Raid { H = h, T = T, T0 = t, Since = t, Tg = tg, N = U.N }; U.Order = tg != null ? Order.Attack(tg.Id, true, true) : new Order { T = Ord.Garrison, X = H.X, Z = H.Z, Target = -1, Run = true, Charge = true }; U.Order.House = h; U.Charge = true; U.Run = true; if (tg != null) U.Tgt = tg;
        if (!all && g1 != null)
        {
            Rooms.Out(H, g1, 2.6f, out float x, out float z); _path = B.Nav.Path(NavC.Foot, U.X, U.Z, x, z); if (_path.Count == 0) _path.Add(new(x, z)); Lanes(9, 1.2f, true); if (two) { Rooms.Out(H, g2, 2.6f, out x, out z); var p = B.Nav.Path(NavC.Foot, U.X, U.Z, x, z); foreach (var s in S) if (s.Team == nt - 1) { s.Mp = p; s.Mi = 0; } }
            for (int i = O; i < O + N0; i++) if (Up(i)) { var s = S[i - O]; if (T[s.Team].G is { } g) Rooms.Stack(n, g, s.Seat, out s.Gx, out s.Gz); } B.Say(new Ev { T = EvT.Msg, S = $"{U.Name} 冲过去夺{Name(h)}", A = U.Id, Fac = U.Fac });
        }
        return true;
    }
    void Quit() { if (_as == null) return; _as = null; U.Charge = false; for (int i = O; i < O + N0; i++) { var s = S[i - O]; s.Door = false; s.Spot = -1; if (s.Pass == 0) s.W?.Clear(-1); } }
    void Off(bool houses) { Quit(); U.Order = Order.Of(Ord.Hold); U.Run = false; _path = null; Post(U.X, U.Z, Face, false, -1, houses); Start(.4f); }
    void Assault()
    {
        var a = _as; var n = L.Now(a.H); float t = B.T; if (n == null) { Off(true); return; } if ((B.Tick + U.Id) % 10 != 0) return; int inn = InHouse(a.H), foes = n.Foes(B, U.Fac); if (inn == 0 && (U.Pinned && U.Morale < 40 || U.Morale < 28)) { Off(false); return; }             // 外头顶不住：退回去找掩体
        if (inn > 0 && foes == 0 && t - n.Hot > 1.1f && (inn >= U.N * .5f || t - a.T0 > 25)) { Quit(); U.Order = Order.Of(Ord.Hold); U.Run = false; _path = null; Threat(n.H.X, n.H.Z, float.NaN, out float tx, out float tz); Post(n.H.X, n.H.Z, MathF.Atan2(tx, tz)); Gate(a.H); for (int j = 0; j < N0; j++) S[j].Ab = t + .6f + 1.6f * B.Rng(O + j, Use.House, 4).F(); return; } // 拿下了：上窗口
        if (inn == 0 && foes == 0 && t - a.T0 > 1) { Quit(); U.Order = Order.Move(n.H.X, n.H.Z, true); Go(n.H.X, n.H.Z, float.NaN, true); return; } for (int k = 0; k < a.T.Length; k++)                                                                                                  // 敌人自己跑了：照常进驻
        {
            var T = a.T[k]; int m = 0, on = 0, ins = 0, clear = 0; for (int i = O; i < O + N0; i++) if (Up(i) && S[i - O].Team == k) { var s = S[i - O]; s.Seat = m++; if (M.In[i] == a.H) { ins++; if (s.Pass == 0) clear++; } else if (s.On) on++; } T.N = m; if (m == 0) continue; var g = T.G;
            if (T.Ph == 0) { if (g == null) { T.Ph = 3; continue; } if (on > 0 && T.F < 0) T.F = t; if (on + ins >= MathF.Max(1, m * .6f) || T.F >= 0 && t - T.F > 4.5f) { T.Ph = 1; T.Step = 0; } else if (t - a.T0 > 70) { Off(true); return; } }
            else if (T.Ph == 1)
            {
                if (ins == m) { T.Ph = 3; continue; } int f = -1, b = -1; for (int i = O; i < O + N0; i++) if (Up(i) && S[i - O].Team == k && S[i - O].On && M.In[i] < 0 && S[i - O].Th == 0 && !M.Stunned(i, t)) { if (f < 0) f = i; if (b < 0 && S[i - O].Gr > 0) b = i; } if (f < 0) { if (T.Step == 2 && t >= T.T) T.Ph = 2; continue; }
                switch (T.Step)
                {
                    case 0: if (g.Open) { T.Step = 2; goto case 2; } T.Bi = f; T.Bt = t + (g.Bar ? 2.3f : .8f) * (1 + .4f * B.Rng(U.Id, Use.House, k).F()); T.Step = 1; B.Say(new Ev { T = EvT.Kick, P = At(n.H, g), A = a.H, Fac = 255 }); break;
                    case 1: if (t < T.Bt) { if (B.Rng(U.Id, Use.House, k).P(.35f)) B.Say(new Ev { T = EvT.Kick, P = At(n.H, g), A = a.H, Fac = 255 }); break; } g.Open = true; g.Bar = false; T.Bi = -1; T.Step = 2; T.T = -1; B.Say(new Ev { T = EvT.Door, P = At(n.H, g), A = a.H, B = 1, Fac = 255 }); goto case 2;
                    case 2: if (T.T >= 0 && T.Gt > 0) { if (t >= T.T) { T.Ph = 2; T.T = t; } break; } T.Gt = t; T.T = t; if (b >= 0 && foes > 0 && Into(b, S[b - O], n, g.R)) T.T = t + 2.2f; break;         // 门开了先扔一颗，炸了再进
                }
            }
            else if (T.Ph == 2 && (ins == m || ins > 0 && t - T.T > 4)) T.Ph = 3; if (clear > 0 && T.Ph >= 2) Sweep(a, T, k, n);
        }
    }
    // 一组人清哪一间：先近后远，先把这一层清完再上楼
    void Sweep(Raid a, Party T, int k, HouseNow n)
    {
        float t = B.T; int F = U.Fac; bool In(int i) => Up(i) && S[i - O].Team == k && M.In[i] == a.H && S[i - O].Pass == 0 && M.Rm[i] >= 0; if (T.Go >= 0)
        {
            int g = T.Go, foe = n.Foes(B, F, g); bool here = false; int near = -1; for (int i = O; i < O + N0; i++) if (In(i)) { if (M.Rm[i] == g) here = true; else if (near < 0 && S[i - O].Gr > 0 && S[i - O].Th == 0) foreach (var e in n.P.Rm[M.Rm[i]].Nb) if (e.R == g) { near = i; break; } }
            if (here && foe == 0) { if (T.Ct < 0) T.Ct = t; if (t - T.Ct > .7f) { Rooms.Cleared(n, F, g, t); T.Go = -1; } }
            else { T.Ct = -1; if (T.St == 0 && foe > 0) { bool door = false; for (int i = O; i < O + N0 && !door; i++) if (In(i)) foreach (var e in n.P.Rm[M.Rm[i]].Nb) if (e.R == g) door = true; if (door && !here) { if (near >= 0 && Into(near, S[near - O], n, g)) { T.St = 1; T.T = t + 2.1f; } else T.St = 2; } else if (here) T.St = 2; } else if (T.St == 1 && t >= T.T) T.St = 2; else if (T.St == 0 && foe == 0 && t - T.Gb > .3f) T.St = 2; if (T.St == 2 && t - T.Gb > 14 || t - T.Gb > 25) T.Go = -1; } // 隔着门先扔一颗
            if (T.Go >= 0) return;
        }
        int from = -1, most = 0; for (int i = O; i < O + N0; i++) if (In(i)) { int c = 0; for (int j = O; j < O + N0; j++) if (In(j) && M.Rm[j] == M.Rm[i]) c++; if (c > most) { most = c; from = M.Rm[i]; } } if (from < 0) return; int to = Rooms.Next(B, n, F, from, a.Since, r => { int c = 0; foreach (var q in a.T) if (q != T && q.Go == r) c++; return c; });
        if (to < 0) { foreach (var q in a.T) if (q != T && q.Go >= 0) { to = q.Go; break; } if (to < 0) { if (n.Foes(B, F) > 0) a.Since = t; return; } T.St = 2; } else T.St = n.Foes(B, F, to) > 0 ? 0 : 2;                          // 自己这份清完了去帮别的组；还有漏网的就整栋重新过一遍
        T.Go = to; T.Gb = t; T.Ct = -1; for (int i = O; i < O + N0; i++) if (In(i)) { S[i - O].Spot = -1; S[i - O].W?.Clear(-1); }
    }
    // 还在外头的人（并行）：跑到门边贴墙蹲下，轮到了再进
    bool Stacked(int i, Sol s)
    {
        var T = _as.T[s.Team]; var g = T.G; if (g == null || L.Now(_as.H) is not { } n) return false; if (T.Ph >= 2) { Rooms.Out(n.H, g, 0, out s.Gx, out s.Gz); if (M0.Hyp(s.Gx - M.X[i], s.Gz - M.Z[i]) < .6f) { M.V[i] = 0; Pos(i, Pose.Stand); Act(i, Do.Ready); s.Door = true; return true; } if (B.T < g.Q - .2f && s.On) { M.V[i] = 0; return true; } s.On = false; return false; }
        Rooms.Stack(n, g, s.Seat, out s.Gx, out s.Gz); if (!s.On) return false; M.V[i] = 0; M.Tm[i] -= DT; bool kick = T.Bi == i && B.T < T.Bt; Pos(i, kick ? Pose.Stand : Pose.Crouch); Act(i, kick ? Do.Melee : Do.Ready); Rooms.Out(n.H, g, 0, out float x0, out float z0); Rooms.Out(n.H, g, 1, out float x1, out float z1); Face2(i, MathF.Atan2(x0 - x1, z0 - z1), 5); return true;
    }
    // 清屋的一个人（并行）
    bool Clear(int i, Sol s, HouseNow n, Raid a)
    {
        var T = a.T[s.Team]; int go = T.Go, me = M.Rm[i]; float t = B.T; if (go < 0) { Idle(i); Pos(i, Pose.Stand); Act(i, Do.Ready); return true; } bool walking = s.W != null && !s.W.Done && s.W.House == n.H.I; if (me == go && !walking && s.Spot == go) { M.V[i] = 0; Pos(i, (i - O) % 3 != 0 ? Pose.Stand : Pose.Crouch); Act(i, Do.Aim); Face2(i, M.Rnd[i] * C.TAU, 3); return true; } // 各盯一个方向
        if (!walking)
        {
            s.W ??= new RoomWalk(); if (me < 0) me = Rooms.RoomOf(n, M.X[i], M.Z[i], M.Fl[i]); bool ok; if (T.St < 2) { int w = Rooms.Wait(n, me, go, s.Seat, out float x, out float z, out float dir); if (me == go) { Idle(i); return true; } if (me == w && M0.Hyp(x - M.X[i], z - M.Z[i]) < .7f) { M.V[i] = 0; Pos(i, Pose.Crouch); Act(i, Do.Ready); Face2(i, dir, 6); return true; } ok = Rooms.Inside(n, me, M.X[i], M.Z[i], M.Fl[i], w, x, z, n.P.Rm[w].Y, s.W); }    // 门边等着
            else { if (me != go && t < T.Sq) { Idle(i); return true; } T.Sq = t + .3f; Rooms.Spot(n, go, s.Seat, out float x, out float z); ok = Rooms.Inside(n, me, M.X[i], M.Z[i], M.Fl[i], go, x, z, n.P.Rm[go].Y, s.W); s.Spot = go; } if (!ok) { s.W.Clear(-1); Idle(i); return true; }
        }
        Along(i, s, InGo); return true;
    }
}
