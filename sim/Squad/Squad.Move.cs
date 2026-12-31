using System;
using System.Numerics;

namespace Era.Sim;

// 走位和姿势（并行）：先沿班的路线，再到自己的位置；到了以后什么时候缩着、什么时候探身
public sealed partial class SquadBrain
{
    public override void Men()
    {
        if (U.RideIn >= 0 || U.State is not (UState.Ok or UState.Rout)) return; if (Armed && U.State == UState.Ok) Haul(); for (int j = 0; j < N0; j++) if (Up(O + j)) Step(O + j, S[j]);
    }
    float Face2(int i, float a, float rate) { M.Dir[i] = M0.Wrap(M0.To(M.Dir[i], a, rate * DT)); return MathF.Abs(M0.Wrap(a - M.Dir[i])); }
    void Pos(int i, Pose p) => M.SetPose(i, p, B.T); void Act(int i, Do d) => M.Set(i, d, B.T);
    // 趴下要 .7 秒，爬起来要 .6 秒，这会儿走不了
    bool Shifting(int i) { float e = B.T - M.StT[i]; return M.Sta[i] == Pose.Prone && M.StP[i] != Pose.Prone && e < .7f || M.StP[i] == Pose.Prone && M.Sta[i] != Pose.Prone && e < .6f; }

    void Step(int i, Sol s)
    {
        float t = B.T; s.Exp = false; bool rout = U.State == UState.Rout; if (M.Stunned(i, t)) { M.V[i] = 0; M.Up[i] = 0; M.WalkT[i] = -1; s.Bn = 0; s.Th = 0; Pos(i, Pose.Prone); Act(i, Do.Ready); return; }
        if (s.Th != 0) { if (t - s.ThT > 1.75f) { s.Th = 0; Act(i, Do.Idle); } else { M.V[i] = 0; Pos(i, Pose.Stand); return; } }
        if (M.Foe[i] >= 0 && !rout) { Grapple(i, s); return; }
        if (M.In[i] >= 0) { s.Trn = false; if (Indoor(i, s)) return; } else if (_as != null && !rout && t >= s.Ab && Stacked(i, s)) return;
        if (s.Job >= 0 && !rout && Armed && (_team != null || Rolling)) { if (_team != null) Walking(i, s); else Shove(i, s); return; } float dp = M.Deep[i]; s.Trn = dp > 1.15f; bool go = !s.On && t >= s.Ab || rout; if (go && !rout)
        {
            float ds = M0.Hyp(s.Gx - M.X[i], s.Gz - M.Z[i]); if (U.Pinned && !s.Trn && !U.Charge && ds > 3) go = Mode == 0 && ds < 9;                                    // 压得抬不起头：只往近处的掩体爬
            else if (U.Low && !U.Run && !_trp && !U.Charge && Mode == 0 && _path != null && !s.Trn && ds > 6 && !Wired(M.X[i], M.Z[i]) && ((i - O) & 1) != _bd) go = false; // 交替跃进：轮到另一半
            if (_rush && !U.Charge && !U.Run && !s.Trn && ds > 12) go = false;                   // 敌人冲到跟前了：站住打
        }
        if (s.Aside && Sidle(i, s, go)) return; if (go && Advance(i, s, rout, dp)) return; M.V[i] = 0; Stay(i, s, dp);
    }
    bool Wired(float x, float z) { var w = L.Wire; if (w == null) return false; int i = (int)MathF.Floor((x + B.Half) / 2), j = (int)MathF.Floor((z + B.Half) / 2); return i >= 0 && j >= 0 && i < B.L.D.Radius && j < B.L.D.Radius && w[j * B.L.D.Radius + i] != 0; }
    // 位子在屋里、人还在外头：先去门口。返回那个口子
    RoomGate Bound(Sol s) => s.Slot >= 0 && _hin >= 0 && _gate != null && _gH == _hin && Cv.From(s.Slot) == Cover.Src.House && Cv.S[s.Slot].Ref == _hin && (Cv.S[s.Slot].K is CovK.Win or CovK.Post) ? _gate : null;

    // 碉堡只有背后一个门（自己坐标里 −z 那面的正中，宽 2.2 米）：在里头的先从门出去，位子在里头的先绕到背后。返回走到第几步：0 不用管，−1 直接去位子上
    int Pillbox(Sol s, float x, float z, ref float X, ref float Z)
    {
        Box q = null; foreach (int b in L.BoxesAt(x, z)) if (L.Boxes[b] is { Pill: >= 0, Gone: false } o && o.Has(x, z)) { q = o; break; }
        bool inn = q != null; if (inn) { s.Pb = q.Id; if (q.Has(s.Gx, s.Gz)) { X = s.Gx; Z = s.Gz; return -1; } if (q.Has(X, Z)) return 0; } else if (s.Pb >= 0 && Skirt(L.Boxes[s.Pb], s, x, z, ref X, ref Z)) return 7; else { if (M0.Hyp(s.Gx - x, s.Gz - z) > 14) return 0; foreach (int b in L.BoxesAt(s.Gx, s.Gz)) if (L.Boxes[b] is { Pill: >= 0, Gone: false } o && o.Has(s.Gx, s.Gz)) { q = o; break; } if (q == null) return 0; }
        float a = x - q.X, c = z - q.Z, u = q.C * a - q.S * c, w = q.S * a + q.C * c, au = MathF.Abs(u), e = u >= 0 ? 1 : -1, tu, tw; int p;
        if (inn) { tu = 0; if (au > .8f) { tw = .6f - q.D; p = 1; } else { tw = -q.D - 1.2f; p = 2; } }
        else if (w < 0 && au < .8f) { tu = 0; tw = .6f - q.D; p = 3; }
        else if (w < -q.D - .5f || w < -q.D && au < q.W + .55f) { tu = 0; tw = -q.D - 1; p = 4; }
        else { tu = e * (q.W + 1); if (au < q.W + .55f) { tw = w; p = 5; } else { tw = -q.D - 1; p = 6; } }
        X = q.X + q.C * tu + q.S * tw; Z = q.Z - q.S * tu + q.C * tw; return p;
    }

    // 刚出碉堡，要去的地方在它另一面：贴着墙角绕过去。走开 8 米就忘了它
    static bool Skirt(Box q, Sol s, float x, float z, ref float X, ref float Z)
    {
        float a = x - q.X, c = z - q.Z; if (q.Gone || a * a + c * c > 64) { s.Pb = -1; return false; } if (q.Has(s.Gx, s.Gz) || !q.Slab(x, z, X, Z, .32f)) return false;
        float u = q.C * a - q.S * c, w = q.S * a + q.C * c, g = q.C * (X - q.X) - q.S * (Z - q.Z), h = q.S * (X - q.X) + q.C * (Z - q.Z); bool side = MathF.Abs(u) > q.W + .55f; float tu = ((side ? u : g) >= 0 ? 1 : -1) * (q.W + 1), tw = ((side ? h : w) >= 0 ? 1 : -1) * (q.D + 1);
        X = q.X + q.C * tu + q.S * tw; Z = q.Z - q.S * tu + q.C * tw; return true;
    }

    bool Advance(int i, Sol s, bool rout, float dp)
    {
        float t = B.T, x = M.X[i], z = M.Z[i], X = s.Gx, Z = s.Gz; bool last = true; var g = !rout && M.In[i] < 0 ? Bound(s) : null; if (g != null) Rooms.Out(L.D.Houses[_hin], g, 0, out X, out Z); var mp = s.Mp; var P = mp ?? _path; int w = mp != null ? s.Mi : s.Wi; float dg = M0.Hyp(X - x, Z - z);
        if (P != null && w < P.Count - 1 && !(dg < 7 && !_trp && !B.Nav.Wall(x, z, X, Z)))
        {
            var a = P[w]; var b = P[w + 1]; float cx = w > 0 ? P[w - 1].X : U.X, cz = w > 0 ? P[w - 1].Y : U.Z, ex = b.X - cx, ez = b.Y - cz, l = MathF.Max(.01f, M0.Hyp(ex, ez)), lo = mp != null ? 0 : s.Lo; if (_pw != null && mp == null && w < _pw.Count) { float m = MathF.Max(0, _pw[w] * .5f - .6f); lo = Math.Clamp(lo, -m, m); }
            X = a.X + ez / l * lo; Z = a.Y - ex / l * lo; if (lo != 0 && (B.Nav.Cost(NavC.Foot, X, Z) >= 1e8f || !B.Nav.Stand(X, Z))) { X = a.X; Z = a.Y; } last = false; float e = M0.Hyp(X - x, Z - z), f = (x - a.X) * (b.X - a.X) + (z - a.Y) * (b.Y - a.Y); if (e < (_trp || mp != null ? 1 : 2.6f) || f > 0 && e < (_trp ? 2.5f : 9)) { if (mp != null) s.Mi++; else s.Wi++; s.Best = 1e9f; } // 已经越过这个拐点就看下一个
        }
        int ph = L.D.Pills.Length > 0 && M.In[i] < 0 ? Pillbox(s, x, z, ref X, ref Z) : 0; if (ph != s.Ph) { s.Ph = ph; s.Best = 1e9f; } if (ph != 0) last = ph < 0;
        float dx = X - x, dz = Z - z, d = MathF.Max(1e-5f, M0.Hyp(dx, dz)); if (last && g != null && d < 4.5f)                                                            // 到门口了：前头有人就等着，一个一个进
        {
            if (d < .5f) { s.Door = true; M.V[i] = 0; Pos(i, Pose.Stand); Act(i, Do.Ready); return true; } int q = 0; for (int j = O; j < O + N0; j++) if (j != i && Up(j) && M.In[j] < 0 && !S[j - O].On) { float e = M0.Hyp(M.Px[j] - X, M.Pz[j] - Z); if (e < d - .01f || e < d + .01f && j < i) q++; }
            if (q > 0 && d < .9f + q * .75f) { M.V[i] = 0; Pos(i, U.Danger && q > 1 ? Pose.Crouch : Pose.Stand); Act(i, U.Danger ? Do.Ready : Do.Idle); Face2(i, MathF.Atan2(dx, dz), 4); return true; }
        }
        if (last && g == null && d < .28f && !rout) { Arrive(i, s); return false; }
        // 用什么姿势、多快
        bool wired = Wired(x, z), inT = dp > 1.2f; var p = Pose.Stand; float sp; if (rout) sp = Rush * .95f; else if (Mode == 3 && !inT && !_rush) { sp = Crawl; p = Pose.Prone; } else if (Mode == 2 && !inT) { sp = Stoop; p = Pose.Crouch; } else if (U.Pinned && !U.Charge && !inT) { sp = Crawl; p = Pose.Prone; } else if (U.Charge || U.Run) sp = Rush * (U.Charge ? 1.02f : .93f); else if (U.Danger) sp = inT ? Jog * .9f : U.Low ? Rush * .92f : Jog; else sp = Walk;
        sp *= K.RunK * M.Pc[i] * L.At(x, z) switch { 1 => .82f, 2 => .9f, 3 or 5 => .5f, 10 => K.Hill ? .95f : .72f, 13 => .7f, _ => 1 }; if (wired) { sp = MathF.Min(sp, .42f); if (p != Pose.Prone) p = Pose.Stand; } if (M.Wounds[i] > 0) sp *= 1 - .15f * M.Wounds[i]; if (Mine && !rout && !A.P.Set) sp = MathF.Min(sp, U.Run || U.Danger && !A.Heavy ? A.Run : A.Walk);
        float ux = dx / d, uz = dz / d, sl = (L.D.Bare(x + ux * 1.5f, z + uz * 1.5f) - L.D.Bare(x, z)) / 1.5f; if (sl > .08f) sp *= MathF.Max(.45f, 1 - (sl - .08f) * (K.Hill ? .6f : 1.5f)); if (L.Dt(x + ux * .6f, z + uz * .6f) - L.Dt(x, z) > .45f) sp = MathF.Min(sp, Climb);   // 爬出战壕、弹坑
        Pos(i, p); if (Shifting(i) && !rout) { M.V[i] = 0; Act(i, Do.Idle); M.WalkT[i] = -1; return true; }
        // 前头挡着自己人就往旁边让
        float st = MathF.Min(sp * DT, last ? MathF.Max(.02f, d) : sp * DT); if (!_trp) { float push = 0; foreach (int j in B.Grid.Around(x, z, 1.3f)) { if (j == i || M.Alive[j] == 0) continue; float rx = M.Px[j] - x, rz = M.Pz[j] - z, e = M0.Hyp(rx, rz); if (e > 1.25f || e < .01f || rx * ux + rz * uz < .1f) continue; push += (ux * rz - uz * rx > 0 ? -1 : 1) * (1.25f - e) * .9f; } if (push != 0) { push = Math.Clamp(push, -.9f, .9f); float hx = ux - uz * push, hz = uz + ux * push, l = M0.Hyp(hx, hz); ux = hx / l; uz = hz / l; } }
        if (s.DrT > t && !_trp && p == Pose.Stand) Drift(i, s, x, z, ref ux, ref uz); M.X[i] = x + ux * st; M.Z[i] = z + uz * st; M.V[i] = st / DT; float hd = s.Hd = MathF.Atan2(ux, uz); if (M.WalkT[i] >= 0 && p == Pose.Stand) { float q = M0.Wrap(M.WalkA[i] - hd); hd += q > TwL ? MathF.Min(.45f, q - TwL) : q < TwR ? MathF.Max(-.55f, q - TwR) : 0; } Face2(i, hd, p == Pose.Prone ? 2.2f : 7);
        // 五秒没靠近下一个拐点、或者挤着不动，算走不通，自己找路；试过六次就地算到位，别拖着全班干等
        float moved = M0.Hyp(M.Vx[i], M.Vz[i]); if (d < s.Best - .5f) { s.Best = d; s.BestT = t; } bool lost = t - s.BestT > 5 && s.Best < 1e8f && !_trp && !s.Trn; if (s.Best > 1e8f) s.BestT = t; if (moved < sp * .3f && t - s.Ab > .3f || lost) { s.Stk += DT; if (s.Stk > 1.6f || lost) { s.Stk = 0; s.Best = 1e9f; s.BestT = t; if (++s.Try <= 6) s.Ask = true; else if (!rout) { s.Slot = -1; s.Gx = M.X[i]; s.Gz = M.Z[i]; Arrive(i, s); return false; } } } else s.Stk = MathF.Max(0, s.Stk - DT * .5f);
        Act(i, sp > 2.2f && p == Pose.Stand ? Do.Run : Do.March); M.Up[i] = 0; if (!rout) { M.Tm[i] -= DT; s.Exp = p == Pose.Stand && U.Will; } return true;                            // Exp：能边走边打的到 Act 里再看
    }

    // ---- 待在位置上 ----
    void Stay(int i, Sol s, float dp)
    {
        if (s.Job >= 0 && s.On && Armed && Serve(i, s)) return; M.WalkT[i] = -1; float t = B.T; M.Tm[i] -= DT; M.Dk[i] -= DT; int c = s.On ? s.Slot : -1; bool kv = c >= 0; var k = kv ? Cover.Kinds[(int)Cv.S[c].K] : default; bool inT = dp > 1.15f; var e = Mark(i, s, out float eD, out bool area); var w = Wp(i); if (w == null) { Pos(i, U.Low ? Pose.Prone : Pose.Crouch); Act(i, Do.Ready); return; }
        bool can = U.Will && (e != null && e.N > 0 && eD < w.Range || area) && (!kv || k.Fire) && !(inT && !kv), calm = !U.Danger && e == null && !area && !_rush; float q = s.Q;
        Pose low = kv ? Mode == 3 && k.Hide < Pose.Prone && !inT ? Pose.Prone : k.Hide : Mode == 3 ? Pose.Prone : Mode == 2 ? Pose.Crouch : Mode == 1 ? U.Pinned ? Pose.Prone : Pose.Stand : U.Low ? Pose.Prone : U.Sup > 5 || q > .6f ? Pose.Crouch : Pose.Stand;
        Pose high = kv ? k.Shoot : Mode == 3 ? Pose.Prone : Mode == 2 ? Pose.Crouch : Mode == 1 ? U.Pinned ? Pose.Prone : Pose.Stand : U.Low ? Pose.Prone : U.TgtD > 70 || q < .4f ? Pose.Crouch : Pose.Stand; if (_rush && !kv) low = high = q < .5f ? Pose.Crouch : Pose.Stand;
        if (i == _pilot)
        {
            M.Up[i] = 0; Pos(i, Mode == 0 && low == Pose.Stand ? Pose.Crouch : low);
            Act(i, Do.Idle); return;
        }
        if (s.G.Sky)
        {
            // 防空弹不占反坦克弹的库存；装填计时由发射时启动，平静时也照常完成。
            if (_aaN == 0) { Swap(i, s); return; }
            if (M.Mag[i] == 0) { if (M.Tm[i] > 0) { Act(i, Do.Reload); return; } M.Mag[i] = 1; Act(i, Do.Ready); }
        }
        if (calm)                                                                                // 没有敌情：站着，弹坑土坎后面的蹲几个；悄悄把弹匣换满
        {
            M.Up[i] = 0; Pos(i, Mode == 3 ? Pose.Prone : Mode == 2 ? Pose.Crouch : Mode == 1 || U.Still < 2 ? Pose.Stand : kv && q < (k.Hide == Pose.Prone ? .6f : .3f) ? Pose.Crouch : Pose.Stand); Act(i, Do.Idle); Face2(i, MathF.Atan2(s.Fx, s.Fz) + (q - .5f) * .5f, 2.5f); if (M.Mag[i] < w.MagN && M.Tm[i] < -2 && !Spent(s)) { M.Mag[i] = (short)w.MagN; M.Tm[i] = 0; } return;
        }
        if (M.Mag[i] <= 0 && s.Bn <= 0 || M.St[i] == Do.Reload)
        {
            M.Up[i] = 0; Pos(i, low); if (M.St[i] != Do.Reload) { Act(i, Do.Reload); M.Tm[i] = w.Reload * (.9f + .25f * B.Rng(i, Use.Reload).F()) * (U.Sup > 50 ? 1.25f : 1); } else if (M.Tm[i] <= 0) { Act(i, Do.Ready); if (Spent(s)) { Swap(i, s); return; } if (s.G.T == Arms.Tube && _at < 99) _at--; M.Mag[i] = (short)w.MagN; M.Tm[i] = .3f + .5f * B.Rng(i, Use.Reload, 1).F(); } return;
        }
        // 挨压制：缩着
        if (U.Sup > 30 && M.Dk[i] <= 0 && M.Up[i] == 0 && !_rush && B.Rng(i, Use.Morale).P(M0.P20(Math.Clamp((U.Sup - 30) / 70 * (kv ? 1 : .8f), 0, .93f)))) M.Dk[i] = .7f + 1.5f * B.Rng(i, Use.Morale, 1).F();
        if (!can || M.Dk[i] > 0) { M.Up[i] = 0; bool wait = s.G.T == Arms.Launcher && s.Rg > 0 && e != null && M.Dk[i] <= 0; Pos(i, wait ? Pose.Crouch : low); Act(i, wait ? Do.Aim : Do.Ready); Face2(i, e != null && eD < MathF.Max(w.Range, wait ? 600 : 0) ? MathF.Atan2(e.X - M.X[i], e.Z - M.Z[i]) : MathF.Atan2(s.Fx, s.Fz), 4); return; }
        if (M.Up[i] == 0) { M.Up[i] = 1; M.Tm[i] = MathF.Max(M.Tm[i], .55f + .7f * B.Rng(i, Use.Aim).F()); M.Aim[i] = -1; } Pos(i, high); if (M.St[i] != Do.Fire || t - M.T0[i] > .45f) Act(i, Do.Aim); s.Exp = true;
    }
    // 他现在该打谁。area：没有看得见的，照着那块地方打
    Unit Mark(int i, Sol s, out float d, out bool area)
    {
        area = _area > B.T; var e = U.Tgt; d = U.TgtD; if (s.G is { T: Arms.Tube, Sky: false } || s.G is { Heavy: true } && s.Veh >= 0) { if (s.Veh >= 0) { e = B.Units[s.Veh]; d = M0.Hyp(e.X - U.X, e.Z - U.Z); area = false; return e; } if (e?.Cls == Cls.Veh) e = null; } else if (s.G is { Sky: true }) { e = null; area = false; }
        if (e != null || area) return e; if (_lost != null && s.G is { T: Arms.Lmg } && M.Mag[i] > 0) area = true; return null;
    }
    bool Spent(Sol s) => s.G != null && s.G.T == Arms.Tube && _at <= 0;
    // 火箭弹打光了，换手枪
    void Swap(int i, Sol s) { var p = Db.ArmWeapon("pst", K.Nat ?? PhysDb.NatOf(K)); if (p == null) return; s.G = Gears(Db)[p.Id]; M.Arm[i] = (short)p.Id; M.Mag[i] = (short)p.MagN; }
}
