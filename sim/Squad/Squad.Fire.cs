using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 开火、投弹、火箭筒、喷火、白刃（并行）。这里只决定往哪儿打、打几发、抖多厉害；打没打中是弹丸自己的事
public sealed partial class SquadBrain
{
    // 网页版每次扣扳机都给对面固定的压制；这里只有真从身边 2.5 米内飞过的子弹才算，所以单发要除以“飞近的机会”补回来（squadtest fire 量过，各种距离每次扣扳机都在 2.6 上下）
    static float SupK(float pa, WeaponDef w, float d) { float N(float e) { float s = MathF.Max(.05f, e * d); return 1 - MathF.Exp(-4.5f / (s * s)); } return 1 / MathF.Max(.045f, pa * N(MathF.Max(w.Sa, w.Sm)) + (1 - pa) * N(w.Su)); }
    float _qx, _qz, _qt = -9;                                                                  // _nx 那几个的公开副本，Think 里更新，别的班并行时读它

    public override void Act()
    {
        if (U.RideIn >= 0 || U.State is not (UState.Ok or UState.Rout)) return; float t = B.T; bool rout = U.State == UState.Rout; if (Armed && !rout) GunAct(); for (int j = 0; j < N0; j++)
        {
            int i = O + j; var s = S[j]; if (!Up(i)) { s.Bn = 0; s.Th = 0; continue; } if (i == _pilot || M.Stunned(i, t) || _skyBurst?[j] == true) continue; if (s.Th != 0) { if (s.ThW != null && t - s.ThT >= .62f) Toss(i, s); continue; } if (M.In[i] >= 0) Eyes(i, s); else s.Hf = -1; if (s.Th != 0 || rout && s.Hf < 0) continue; if (s.Pass == 0 && Blade(i, s)) continue;
            if (s.Bn > 0) { if (Crossed(i, s)) s.Bn = 0; for (int n = Due(B.Tick, s.G.Rpm); n > 0 && s.Bn > 0; n--) Round(i, s); } if (s.G == null || s.G.Sky) continue;
            if (s.Exp) { if (M.V[i] > .3f) { Striding(i, s); if (s.Gr > 0 && (U.Charge || K.Sto) && U.Will && (B.Tick + i * 7) % 40 == 0) Bombs(i, s); } else Shoot(i, s); }
            else if (M.V[i] < .1f && U.Will && M.Dk[i] < .4f && (M.St[i] is Do.Ready or Do.Aim) && s.Pass == 0 && s.Hf < 0) { if (s.Rg > 0 && s.G.T == Arms.Launcher && M.Dk[i] <= 0 && t > s.RgT && M.Sta[i] == Pose.Crouch && Lob(i, s)) continue; if (s.Gr > 0 && (B.Tick + i * 7) % 50 == 0) Bombs(i, s); }
        }
        if ((B.Tick + U.Id) % 20 == 0 && !rout && U.Will && U.Sup < 70 && (_fst > 0 || _vt > 0)) Tackle();
    }
    bool Settled(int i) => B.T - M.StT[i] > (M.StP[i] == Pose.Prone || M.Sta[i] == Pose.Prone ? .8f : .35f);
    int Any(Unit u, ref Rand r) { for (int q = 0; q < 9; q++) { int i = u.O + r.I(u.N0); if (M.Here(i)) return i; } int o = r.I(u.N0); for (int q = 0; q < u.N0; q++) { int i = u.O + (o + q) % u.N0; if (M.Here(i)) return i; } return -1; }
    bool Looks(int i, int j) { var e = B.Units[M.Un[j]]; if (e.Veh == null) return M.Here(j) && B.Sight.Clear(i, j); return !e.Veh.Dead && Rooms.Looks(L, M, i, e.X, e.Z) && L.LosY(M.X[i], M.Z[i], B.Sight.EyeY(i), e.X, e.Z, e.Veh.Y + MathF.Max(1.2f, e.Veh.Hh * 1.5f)); }
    // 挑一个打得着的人：先在班的目标里挑，挑不着就看近处别的敌人
    int Pick(int i, Unit e, float range, ref Rand r)
    {
        for (int q = 0; q < 7; q++)
        {
            if (q == 4) { int n = 0, k; foreach (var c in U.Near) if (c.L && c.E.Cls != Cls.Veh && c.D < range && n < 3) n++; if (n == 0) return -1; k = r.I(n); foreach (var c in U.Near) if (c.L && c.E.Cls != Cls.Veh && c.D < range && k-- == 0) { e = c.E; break; } }
            int j = e.Cls == Cls.Veh ? e.O : Any(e, ref r); if (j < 0) continue; if (e.N0 > 30) for (int m = 0; m < 3; m++) { int v = Any(e, ref r); if (v >= 0 && Far(i, v) < Far(i, j)) j = v; } if (Looks(i, j)) return j; if (e.Cls == Cls.Veh) return -1;   // 大队伍打靠近自己的那些人
        }
        return -1;
    }
    float Far(int i, int j) => M0.Hyp(M.X[j] - M.X[i], M.Z[j] - M.Z[i]);
    Vector3 Muzzle(int i, float dir, float fwd) => new(M.X[i] + MathF.Sin(dir) * fwd, B.Sight.EyeY(i) - .12f, M.Z[i] + MathF.Cos(dir) * fwd);
    bool Dug(int j) => M.In[j] >= 0 || Cv.Of(j) >= 0 && M.V[j] < .3f || M.Deep[j] > .4f;        // 躲在什么东西后面
    // 瞄哪儿：露在外面那一截的正中
    Vector3 Spot(int j)
    {
        var e = B.Units[M.Un[j]]; if (e.Veh != null) return new(e.Veh.X, e.Veh.Y + MathF.Max(.8f, e.Veh.Hh), e.Veh.Z); if (Dug(j)) return new(M.X[j], B.Sight.EyeY(j) - (M.In[j] >= 0 ? .3f : .08f), M.Z[j]);
        return new(M.X[j], M.Y[j] + (M.Mnt[j] switch { Mount.Horse => 1.5f, Mount.Elephant => 1.9f, Mount.Chariot => 1.2f, _ => M.Sta[j] switch { Pose.Prone => .18f, Pose.Crouch => .55f, _ => 1 } }), M.Z[j]);
    }
    static Vector3 Off(Vector3 v, float a, float b) { float sp = v.Length(), h = M0.Hyp(v.X, v.Z), yaw = MathF.Atan2(v.X, v.Z) + a, el = MathF.Atan2(v.Y, h) + b; return new(MathF.Sin(yaw) * MathF.Cos(el) * sp, MathF.Sin(el) * sp, MathF.Cos(yaw) * MathF.Cos(el) * sp); }

    // ---- 站住了打 ----
    void Shoot(int i, Sol s)
    {
        float t = B.T; var w = s.G.W; var r = B.Rng(i, Use.Fire); int j = M.Aim[i]; bool indoor = M.In[i] >= 0; if (s.Hf >= 0) { M.Aim[i] = j = s.Hf; if (Face2(i, MathF.Atan2(M.X[j] - M.X[i], M.Z[j] - M.Z[i]), 9) < .25f && M.Tm[i] <= 0) Trigger(i, s, j, 1, ref r); return; }         // 屋里面对面
        var e = Mark(i, s, out float d, out bool area); if (e == null) { if (area) Sweep(i, s, ref r); return; }
        if (j < 0 || !M.Here(j) || (B.Tick + i) % 34 == 0 || s.Veh >= 0 && M.Un[j] != s.Veh) M.Aim[i] = j = Pick(i, e, w.Range, ref r);
        if (j < 0) { Act(i, Do.Ready); Face2(i, MathF.Atan2(e.X - M.X[i], e.Z - M.Z[i]), 4); M.Tm[i] = MathF.Max(M.Tm[i], .5f); if (_area > t) Sweep(i, s, ref r); return; }
        float off = Face2(i, MathF.Atan2(M.X[j] - M.X[i], M.Z[j] - M.Z[i]), 5); if (s.Gr > 0 && (B.Tick + i * 7) % 50 == 0 && Bombs(i, s)) return; if (s.Rg > 0 && t > s.RgT && Lob(i, s)) return; if (M.Tm[i] <= 0 && off < .12f && Settled(i)) Trigger(i, s, j, 0, ref r);
    }
    // 真的瞄准了才扣扳机的机会随距离下降：物理表里的 Pa 是照单个靶子定的，真打起来看不清、估不准，偏了的还会打中旁边的人；躲着的、趴着的更难看清。除数按网页版每次扣扳机的战果量出来（squadtest fire）
    // how：0 站住瞄着打 1 屋里面对面 2 边走边打 3 白刃战里顶着打
    void Trigger(int i, Sol s, int j, int how, ref Rand r)
    {
        var g = s.G; var w = g.W; float t = B.T; var e = B.Units[M.Un[j]]; float d = Far(i, j); if (d > w.Range * 1.1f) { M.Tm[i] = .8f; M.Aim[i] = -1; return; } if (how != 3 && !Looks(i, j)) { M.Aim[i] = -1; M.Tm[i] = .3f; return; }
        if (g.T == Arms.Flame) { Flame(i, s, j, d, ref r); return; } if (g.T == Arms.Tube) { Launch(i, s, j, e, d, ref r); return; } if (e.Veh != null && !g.Heavy && B.Phys.Expect(w, e, d) < .004f) { M.Tm[i] = 1; M.Aim[i] = -1; return; }     // 步枪打不动的铁家伙，不费那个子弹
        var to = Spot(j); float a = MathF.Atan2(to.X - M.X[i], to.Z - M.Z[i]); var p = Muzzle(i, a, how == 3 || d < 2.2f ? .05f : w.MuzzleF); var vt = e.Veh != null ? new Vector3(e.Veh.X - e.Veh.Px, 0, e.Veh.Z - e.Veh.Pz) / DT : new Vector3(M.Vx[j], 0, M.Vz[j]); float vj = vt.Length(); if (vj < .3f) vt = default;
        float pa = w.Pa * Kp.PaK / (1.25f + d / (K.Snp ? 600 : 130)) * (1 - MathF.Min(.75f, U.Sup * .0075f)) * (how == 2 ? w.WalkF * Gait(M.V[i]) : how == 3 ? .7f : how == 1 ? 1.25f : 1) * (M.Sta[i] == Pose.Prone ? 1.08f : 1) * (vj > 2.2f ? .62f : vj > .8f ? .85f : 1) * (e.Veh != null || how is 1 or 3 ? 1 : Dug(j) ? .5f : M.Sta[j] switch { Pose.Prone => .6f, Pose.Crouch => .72f, _ => 1 }) * (M.Wounds[i] > 0 ? .75f : 1); if (g.T == Arms.Lmg && how != 2) pa = MathF.Max(pa, LmgMass * Massed(e) * Kp.PaK * (1 - MathF.Min(.75f, U.Sup * .0075f)));
        var fear = B.Phys.Risk(i, p, to, w, pa, w.Sa * Kp.SaK, Shows(j)); if (fear.Bad) { Held(i, s, j, to, pa, fear, how, ref r); return; } if (!B.Phys.Aim(w.Ammo, p, to, vt * .92f, false, out var v, out _)) { M.Tm[i] = .8f; return; }
        s.Bto = to; Open(i, s, v, pa, g.A.Sp * (how == 2 ? .3f + .4f * Gait(M.V[i]) : 1) * (d < 60 ? 1.25f : 1) * SupK(pa, w, d), p, how, ref r);
    }
    float[] _bp;                                                                          // 这次点射每颗真正瞄着的机会
    // 地面和对空共用弹匣、射击间隔和卡壳。一次点射只扣一次。
    void Cycle(int i, Gear g, ref Rand r)
    {
        M.Tm[i] = g.W.Cycle * (.82f + .36f * r.F()) * (U.Sup > 40 ? 1.3f : 1) * Kp.ReloadK; M.Mag[i]--;
        if (g.A.Jam > 0 && r.P(g.A.Jam * g.W.Slow)) { M.Tm[i] += 5; M.Mag[i] = 0; }
    }
    // 对空点射由 Flak 逐发瞄准。Bn 留给换弹判断，最后一梭打完才装填。
    bool[] _skyBurst;
    internal bool CanShootUp(int i, WeaponDef w, bool started)
    {
        var s = S[i - O];
        if (!U.Fights || !U.Will || U.RideIn >= 0 || !Up(i) || M.Stunned(i, B.T) || M.In[i] >= 0 || M.Foe[i] >= 0 ||
            M.St[i] == Do.Reload || s.Th != 0 || s.Pass != 0 || s.Job >= 0 || s.Ride || s.G?.W != w || M.Arm[i] != w.Id) return false;
        if (started) return _skyBurst?[i - O] == true && s.Bn > 0;
        return s.Bn == 0 && M.Mag[i] > 0 && M.Tm[i] <= 0 && M.ShotT[i] != B.T && M.Dk[i] <= 0;
    }
    internal void ShootUp(int i, bool first, int left)
    {
        if (first) { var r = B.Rng(i, Use.Fire, 79); Cycle(i, S[i - O].G, ref r); M.Set(i, Do.Fire, B.T); }
        S[i - O].Bn = left;
        if (left > 0 || _skyBurst != null) (_skyBurst ??= new bool[N0])[i - O] = left > 0;
    }
    internal void StopSky(int i)
    {
        if (_skyBurst?[i - O] != true) return;
        _skyBurst[i - O] = false; S[i - O].Bn = 0;
    }
    // 扣扳机：第一发现在打，连发的后几发由 Round 接着打
    void Open(int i, Sol s, Vector3 v, float pa, float sup, Vector3 p, int how, ref Rand r)
    {
        var g = s.G; var w = g.W; float t = B.T; _bp ??= new float[N0]; if (how != 2) { M.St[i] = Do.Fire; M.T0[i] = t; } M.ShotT[i] = t; U.ShotT = t; Cycle(i, g, ref r);
        Fired(i, s); s.Bv = v; bool mg = g.T == Arms.Lmg; s.Bs = sup / w.Per * (mg ? -MgPress * w.Slow : 1); _bp[i - O] = pa; s.Bn = w.Per; U.Out.Evs.Add(new Ev { T = EvT.Shot, P = p, V = v, A = U.Id, B = i, C = w.Ammo.Id, F = w.Per, G = 60f / g.Rpm, Fac = U.Fac }); if (g.Gap == 0) while (s.Bn > 0) Round(i, s, p); else Round(i, s, p);
        if (how == 0 && s.Slot >= 0 && r.P(.28f + U.Sup * .006f)) M.Dk[i] = .6f + 1.8f * r.F() + w.Per * 60f / g.Rpm;                                         // 打完缩一下
    }
    // 按真的射速连发：这一刻该出膛几颗
    static int Due(int tick, int rpm) => (int)((long)tick * rpm / 1200 - (long)(tick - 1) * rpm / 1200);
    public const float MgPress = .55f;                                                                // 1914 年以后机枪的压制打的折扣：射速照真枪以后火力靠放倒人，不靠把人钉在地上
    void Round(int i, Sol s) { if (M.V[i] < .1f && M.Up[i] == 0 && M.In[i] < 0) { s.Bn = 0; return; } Round(i, s, Muzzle(i, MathF.Atan2(s.Bv.X, s.Bv.Z), s.G.W.MuzzleF)); }
    void Round(int i, Sol s, Vector3 p)
    {
        var w = s.G.W; var r = B.Rng(i, Use.Aim, 10 + s.Bn); s.Bn--; if (s.G.T == Arms.Lmg) M.ShotT[i] = U.ShotT = B.T; bool aim = r.P(_bp[i - O]); float sa = aim ? w.Sa * Kp.SaK : MathF.Max(w.Su, w.Sa), e = MathF.Sqrt(sa * sa + w.Sm * w.Sm); U.Out.Shots.Add(new Shot { P = p, V = Off(s.Bv, e * r.Gauss(), e * r.Gauss() + (aim ? 0 : .05f)), Ammo = (short)w.Ammo.Id, Man = i, Un = U.Id, Fac = U.Fac, Tgt = U.Tgt?.Id ?? -1, Sup = s.Bs });
    }
    // 没有看得见的人：照着指定的地方、或者刚才还露着头的地方打，让他们抬不起头
    void Sweep(int i, Sol s, ref Rand r)
    {
        var g = s.G; var w = g.W; bool ord = _area > B.T; float x = ord ? _ax : _lx, z = ord ? _az : _lz, y = ord ? _ay : L.Y(x, z) + .5f; float off = Face2(i, MathF.Atan2(x - M.X[i], z - M.Z[i]), 5); if (ord && s.Rg > 0 && B.T > s.RgT) { Grenade(i, s, new Vector3(x + r.Tri() * 5, L.Y(x, z), z + r.Tri() * 5), M0.Hyp(x - M.X[i], z - M.Z[i]), y > L.Y(x, z) + 1, ref r); return; }
        if (M.Tm[i] > 0 || off > .12f || !Settled(i) || g.T is Arms.Pistol or Arms.Launcher or Arms.Flame) return; float d = M0.Hyp(x - M.X[i], z - M.Z[i]); if (d > w.Range || g.T == Arms.Tube && (!ord || U.Order.House < 0)) { M.Tm[i] = 1; return; }
        float side = r.Tri() * 5, a = MathF.Atan2(x - M.X[i], z - M.Z[i]); var to = new Vector3(x + MathF.Cos(a) * side, y + r.Tri() * .5f, z - MathF.Sin(a) * side); if (!L.LosY(M.X[i], M.Z[i], B.Sight.EyeY(i), to.X, to.Z, to.Y + .4f)) { M.Tm[i] = .8f; return; } var p = Muzzle(i, a, w.MuzzleF);
        if (B.Phys.Risk(i, p, to, w, g.T == Arms.Tube ? 1 : .5f, w.Sa * Kp.SaK, 1, 1, g.T != Arms.Tube).Bad || !B.Phys.Aim(w.Ammo, p, to, default, false, out var v, out _)) { Lane.Held++; M.Tm[i] = .5f; return; } s.Bto = to; if (g.T == Arms.Tube) { Rocket(i, s, v, p, w, -1, 1, ref r); return; } Open(i, s, v, .5f, g.A.Sp * SupK(.5f, w, d), p, 0, ref r); M.Tm[i] *= 1.7f;
    }

    // ---- 边走边打：不用拉栓、一个人端得动的家伙（WalkF > 0）。准头和快慢跟着脚下走：走着的时候最准，小跑剩八成，快跑剩一半，胡乱打上一两枪就放下枪接着跑；压得狠的时候只顾着跑 ----
    static float Gait(float v) { float q = MathF.Max(0, v - 1.5f) / 2.4f; return 1 / (1 + q * q); }
    // 端着枪跑，上身往左能扭 75 度、往右不到 60 度，再斜过身子还能多一点；再往后就打不着了
    const float TwL = 1.3f, TwR = -1; bool Ahead(int i, Sol s, int k) { float q = M0.Wrap(MathF.Atan2(M.X[k] - M.X[i], M.Z[k] - M.Z[i]) - s.Hd); return q < TwL + .45f && q > TwR - .55f; }
    void Striding(int i, Sol s)
    {
        var e = U.Tgt; var w = s.G.W; float v = M.V[i], t = B.T; bool hold = s.G.T is Arms.Rifle or Arms.Lmg; if (w.WalkF <= 0 || e == null || e.N < 1 || e.Veh != null || !U.Will || t < s.Rest || U.TgtD > MathF.Min(w.Range * .9f, 120 + 130 * Gait(v)) || hold && v > 3 && !U.Charge && U.Sup > 45 + 70 * s.Q) { M.WalkT[i] = -1; return; }
        var r = B.Rng(i, Use.Fire); if (M.Mag[i] <= 0) { M.WalkT[i] = -1; if (M.Mag[i] == 0) { M.Mag[i] = -1; M.Tm[i] = w.Reload * (1.3f + .3f * r.F()); } else if (M.Tm[i] <= 0) M.Mag[i] = (short)w.MagN; return; }
        int j = M.Aim[i]; if (j >= 0 && (!M.Here(j) || !Ahead(i, s, j) || (B.Tick + i) % 38 == 0 && !Looks(i, j))) j = -1;
        if (j < 0) { if (M.Tm[i] > 0 && M.WalkT[i] < 0) return; j = Pick(i, e, w.Range, ref r); if (j < 0 || !Ahead(i, s, j)) { M.Aim[i] = -1; M.Tm[i] = MathF.Max(M.Tm[i], .4f); M.WalkT[i] = -1; return; } M.Aim[i] = j; }
        M.WalkA[i] = MathF.Atan2(M.X[j] - M.X[i], M.Z[j] - M.Z[i]); if (M.WalkT[i] < 0) { M.WalkT[i] = t; M.Tm[i] = MathF.Max(M.Tm[i], .35f + .4f * r.F()); } if (M.Tm[i] > 0 || M0.Wrap(M.WalkA[i] - M.Dir[i]) is > TwL + .12f or < TwR - .12f) return;
        Trigger(i, s, j, 2, ref r); if (M.ShotT[i] != t) return; M.Tm[i] *= 1 + (hold ? .15f : .05f) * MathF.Max(0, v - 1.5f); if (r.P(hold ? .18f + .07f * v : .12f)) s.Rest = t + 1.2f + 2.6f * r.F();                          // 打完这一枪放下来跑几步，各人自己拿主意，免得一齐开火
    }

    // ---- 手榴弹 ----
    bool Bombs(int i, Sol s)
    {
        if (B.T < _hgT || _hg == null || s.Th != 0) return false; float R = _hg.Range; bool bold = K.Sto || U.Charge, inside = L.Roofed(M.In[i]); int best = -1; float bd = R; Unit be = null; var r = B.Rng(i, Use.Fire, 7); foreach (var c in U.Near)
        {
            if (c.D > R + 14 + (c.E.K.Modern ? 0 : 30)) continue; var e = c.E; if (e.Cls == Cls.Air || e.Cls == Cls.Veh) continue; int j = Any(e, ref r); if (j < 0) continue; if (e.N0 > 30) for (int m = 0; m < 3; m++) { int v = Any(e, ref r); if (v >= 0 && Far(i, v) < Far(i, j)) j = v; } if (inside && (M.In[j] == M.In[i] || !Rooms.Looks(L, M, i, M.X[j], M.Z[j]))) continue;
            float d = Far(i, j); if (d < bd && d > (inside ? 1.2f : L.Roofed(M.In[j]) ? 4 : 7.5f)) { bd = d; best = j; be = e; }
        }
        if (best < 0 || !r.P(bold ? .8f : .42f)) return false; bool worth = be.Cover >= .3f || be.Guns != null || !be.K.Modern && be.N > 15; if (bd > 15 && (s.Gr < 2 || !worth && !r.P(bold ? .4f : .15f))) return false;    // 空地上的散兵交给枪，最后一颗留着防身
        float X = M.X[best], Z = M.Z[best]; foreach (var f in B.Units) if (f.Brain is SquadBrain q && !B.Foe(U, f) && B.T - q._qt < 2.6f && M0.Hyp(q._qx - X, q._qz - Z) < _hgR) return false; int h = M.In[best]; s.ThH = -1; if (L.Roofed(h))
        {
            var n = L.Now(h); if (n == null || !Rooms.Lob(n, Math.Max(0, (int)M.Rm[best]), M.X[i], M.Z[i], out float wx, out float wz, out float wy, out float p) || M0.Hyp(wx - M.X[i], wz - M.Z[i]) > R * .8f) return false; for (int f = 0; f < B.Fac.Count; f++) if (!B.Foe(U.Fac, (byte)f) && n.In(f, Math.Max(0, (int)M.Rm[best])) > 0) return false; // 屋里有自己人就不往里扔
            if (r.P(p)) { s.ThH = h; s.ThV = new(X, L.D.Houses[h].By + M.Fl[best] + .1f, Z); } s.ThP = new(wx, wy, wz);
        }
        else { foreach (int k in B.Grid.Around(X, Z, _hgR * .72f)) if (M.Alive[k] == 1 && !B.Foe(U, B.Units[M.Un[k]]) && M0.Hyp(M.X[k] - X, M.Z[k] - Z) < _hgR * .72f) return false; float sd = .8f + bd * .05f; X += r.Tri() * sd + M.Vx[best] * .6f; Z += r.Tri() * sd + M.Vz[best] * .6f; s.ThP = new(X, L.Top(h) ? M.Y[best] + .06f : L.Y(X, Z) + .06f, Z); }
        s.Gr--; Wind(i, s, 1, _hg); _hgT = B.T + (bold ? .7f + .7f * r.F() : 2.2f + 2.2f * r.F()); return true;
    }
    void Wind(int i, Sol s, byte th, WeaponDef w) { s.Th = th; s.ThT = B.T; s.ThW = w; s.Bn = 0; M.St[i] = Do.Throw; M.T0[i] = B.T; M.WalkT[i] = -1; _nx = s.ThP.X; _nz = s.ThP.Z; _nt = B.T; Face2(i, MathF.Atan2(s.ThP.X - M.X[i], s.ThP.Z - M.Z[i]), 60); }
    // 胳膊抡圆了，出手
    void Toss(int i, Sol s)
    {
        var w = s.ThW; s.ThW = null; var r = B.Rng(i, Use.Fire, 8); float a = MathF.Atan2(s.ThP.X - M.X[i], s.ThP.Z - M.Z[i]); var p = new Vector3(M.X[i] + MathF.Sin(a) * .3f, (M.In[i] >= 0 ? M.Y[i] : MathF.Max(M.Y[i], L.D.Bare(M.X[i], M.Z[i]) - .4f)) + 1.75f, M.Z[i] + MathF.Cos(a) * .3f); var g = s.ThP - p; float d = M0.Hyp(g.X, g.Z), T = s.Th == 2 ? Math.Clamp(d / 12.5f, .4f, 2) : s.ThD > 0 ? Math.Clamp(d / 10, .45f, 1.3f) : Math.Clamp(d / 14.5f, .7f, 2.4f); s.ThD = 0;
        var v = new Vector3(g.X / T, (g.Y + .5f * C.Grav * T * T) / T, g.Z / T) * (1 + .012f * T); U.ShotT = B.T; U.Out.Evs.Add(new Ev { T = EvT.Throw, P = p, V = v, A = U.Id, B = i, C = w.Ammo.Id, F = T, G = s.ThH >= 0 ? T + .6f : 0, Fac = U.Fac }); // G>0：扔进屋里的，画面自己画这颗，到时候在屋里炸
        if (s.ThH >= 0) { U.Out.Booms.Add(new Boom { P = s.ThV, Burst = w.Ammo.Burst, Man = i, Un = U.Id, In = s.ThH, Fac = U.Fac, Delay = T + .6f + .8f * r.F() }); s.ThH = -1; return; }
        U.Out.Shots.Add(new Shot { P = p, V = v, Ammo = (short)w.Ammo.Id, Man = i, Un = U.Id, Fac = U.Fac, Tgt = -1, Fuse = w.Ammo.Fuze == 3 ? T + .5f + .9f * r.F() : 0 });
    }

    // ---- 枪榴弹、掷弹筒、榴弹发射器：打躲着的、架着枪的、扎堆的 ----
    bool Lob(int i, Sol s)
    {
        var e = U.Tgt; if (e == null || e.Cls == Cls.Veh || _rgW == null) return false; float d0 = U.TgtD; if (d0 < MathF.Max(28, Db.MinRange(_rgW)) || d0 > _rgW.Range) return false; var r = B.Rng(i, Use.Fire, 3); int j = Any(e, ref r); if (j < 0 || M.Un[j] == U.Id) return false; if (e.Cover < .35f && e.Guns == null && e.N < 5 && r.P(.8f)) { s.RgT = B.T + 3; return false; }
        float d = Far(i, j), sd = 2.2f + d * .028f; bool flat = M.In[j] >= 0; var to = flat ? Spot(j) : new Vector3(M.X[j] + r.Tri() * sd, 0, M.Z[j] + r.Tri() * sd); if (!flat) to.Y = L.Y(to.X, to.Z) + .1f; if (flat && !Looks(i, j)) { s.RgT = B.T + 1; return false; } return Grenade(i, s, to, d, flat, ref r);
    }
    bool Grenade(int i, Sol s, Vector3 to, float d, bool flat, ref Rand r)
    {
        var w = _rgW; var p = Muzzle(i, MathF.Atan2(to.X - M.X[i], to.Z - M.Z[i]), .7f); if (!B.Phys.Aim(w.Ammo, p, to, default, !flat, out var v, out _)) { s.RgT = B.T + 3; return false; } foreach (int k in B.Grid.Around(to.X, to.Z, 7)) if (M.Alive[k] == 1 && !B.Foe(U, B.Units[M.Un[k]]) && M0.Hyp(M.X[k] - to.X, M.Z[k] - to.Z) < 7) { s.RgT = B.T + 2; return false; }
        s.Rg--; s.RgT = B.T + w.Reload * (.85f + .4f * r.F()); M.St[i] = Do.Fire; M.T0[i] = B.T; M.Tm[i] = 1.5f; M.ShotT[i] = U.ShotT = B.T; v = Off(v, r.Gauss() * w.Sa, r.Gauss() * w.Sa * (flat ? 1 : .6f)); U.Out.Evs.Add(new Ev { T = EvT.Launch, P = p, V = v, A = U.Id, B = i, C = w.Ammo.Id, Fac = U.Fac }); U.Out.Shots.Add(new Shot { P = p, V = v, Ammo = (short)w.Ammo.Id, Man = i, Un = U.Id, Fac = U.Fac, Tgt = U.Tgt?.Id ?? -1 }); return true;
    }

    // ---- 火箭筒、导弹：打人只在他躲在屋里、壕里或者挤成一团的时候 ----
    void Launch(int i, Sol s, int j, Unit e, float d, ref Rand r)
    {
        var w = s.G.W; if (e.Veh == null && !(M.In[j] >= 0 || e.Cover > .5f && r.P(.4f) || !e.K.Modern && e.N > 25 || e.Big != BigK.No) || d < MathF.Max(12, Db.MinRange(w))) { M.Tm[i] = 1.2f; return; } var to = Spot(j); if (e.Veh == null && M.In[j] < 0 && !e.K.Modern) to.Y = M.Y[j] + .5f; if (w.Ammo.Burst >= 0 && Beside(to.X, to.Z, (e.Veh == null ? 7 : 3.5f) * MathF.Cbrt(B.Ph.Bursts[w.Ammo.Burst].W))) { Lane.Held++; M.Tm[i] = .5f; M.Aim[i] = -1; return; } var p = Muzzle(i, MathF.Atan2(to.X - M.X[i], to.Z - M.Z[i]), .9f);
        var vt = e.Veh != null ? new Vector3(e.Veh.X - e.Veh.Px, 0, e.Veh.Z - e.Veh.Pz) / DT : default; Vector3 v; if (s.G.Guided) v = Vector3.Normalize(to - p) * w.Ammo.V0; else if (!B.Phys.Aim(w.Ammo, p, to, vt * (.8f + .4f * r.F()), false, out v, out _)) { M.Tm[i] = 1; return; } var fear = B.Phys.Risk(i, p, to, w, 1, MathF.Max(.02f, w.Sa), Shows(j), 1, false); if (fear.Bad) { Held(i, s, j, to, 1, fear, 0, ref r); return; } s.Bto = to; // 尾焰、弹体粗，离得再近也不能从自己人身边过
        Rocket(i, s, v, p, w, e.Id, vt.Length() > 1 ? 1.5f : 1, ref r);
    }
    bool Beside(float x, float z, float r) { foreach (int k in B.Grid.Around(x, z, r)) { if (M.Alive[k] != 1 || B.Foe(U, B.Units[M.Un[k]])) continue; float dx = M.Px[k] - x, dz = M.Pz[k] - z; if (dx * dx + dz * dz < r * r) return true; } return false; }      // 弹头炸开够得着的地方有没有自己人
    void Rocket(int i, Sol s, Vector3 v, Vector3 p, WeaponDef w, int tgt, float k, ref Rand r) { Away(i, v, p, w, tgt, k, ref r); M.Mag[i]--; M.Tm[i] = w.Cycle * (.85f + .3f * r.F()) * Kp.ReloadK; if (s.Slot >= 0) M.Dk[i] = 1.2f + 2 * r.F(); }
    void Away(int i, Vector3 v, Vector3 p, WeaponDef w, int tgt, float k, ref Rand r)
    {
        float e = MathF.Sqrt(w.Sa * w.Sa + w.Sm * w.Sm) * k * (1 + U.Sup * .01f) / MathF.Max(.3f, Kp.PaK), h = M0.Hyp(v.X, v.Z), er = w.Er * .35f * k; if (w.Ammo.Guide == Guide.None) v = Off(v, e * r.Gauss(), e * r.Gauss() + er * r.Gauss() * MathF.Abs(v.Y) / MathF.Max(1, h)); M.St[i] = Do.Fire; M.T0[i] = B.T; M.ShotT[i] = U.ShotT = B.T;
        U.Out.Evs.Add(new Ev { T = EvT.Launch, P = p, V = v, A = U.Id, B = i, C = w.Ammo.Id, F = 1, Fac = U.Fac }); U.Out.Shots.Add(new Shot { P = p, V = v, Ammo = (short)w.Ammo.Id, Man = i, Un = U.Id, Fac = U.Fac, Tgt = tgt });
    }
    // 肩扛防空导弹：全组共用备弹，射手各自装填。由 Flak 在串行阶段每半秒问一次，锁住同一架才能发射。
    AirRec.Plane _lock; float _lockT, _aaT; int _aaI = -1, _aaN = -1;
    internal void Skyward(Aircraft air)
    {
        float t = B.T;
        if (_aaN < 0) _aaN = J.I(K.Raw, "aan", 5);
        if (_aaN == 0 || t < _aaT || !U.Here || U.State != UState.Ok || U.RideIn >= 0 || U.Sup > 58 || !U.Will) { _lock = null; return; }
        bool Ready(int j) => j >= O && M.Here(j) && Up(j) && !M.Stunned(j, t) && M.Foe[j] < 0 && M.In[j] < 0 && M.V[j] < .6f && S[j - O].G?.Sky == true && M.Mag[j] > 0 && M.Tm[j] <= 0;
        int i = _aaI;
        if (!Ready(i)) { _lock = null; for (i = O; i < O + N0 && !Ready(i); i++) { } if (i == O + N0) return; }
        var w = S[i - O].G.W; var m = Missiles.Of(B).DefOf(w.Ammo.Id); if (m == null) return;
        var from = new Vector3(M.X[i], B.Sight.EyeY(i), M.Z[i]);
        var q = air.SkyTgt(U, from, m.R0, m.R1, 420, _lock, out var e, m.Asp, m.G == "ir" ? .05f : .01f, true);
        if (q == null) { _lock = null; return; }
        var r = B.Rng(i, Use.Fire, 4); float a = MathF.Atan2(q.X - from.X, q.Z - from.Z); Face2(i, a, 60);
        if (q != _lock) { _lock = q; _aaI = i; _lockT = t + 1.4f + 1.8f * r.F(); return; }
        if (t < _lockT || !Missiles.Launch(B, U, i, m.Key, Muzzle(i, a, .9f), e.Id, q.I)) return;
        _lock = null; _aaN--; _aaT = t + .35f * w.Cycle; M.SetPose(i, Pose.Stand, t); M.Set(i, Do.Fire, t); M.Mag[i]--; M.Tm[i] = w.Reload * r.R(.9f, 1.2f);
    }
    // 步兵贴身打战车：一次性火箭筒、“铁拳”、反坦克手雷、集束手榴弹
    void Tackle()
    {
        Unit v = null; float vd = _fst > 0 ? _tube.Range + 12 : 80; foreach (var q in U.Near) if (q.L && q.E.Cls == Cls.Veh && q.E.Veh?.Dead != true && q.E.N > 0 && q.D < vd) { v = q.E; vd = q.D; } if (v == null) return; int b = -1; float bd = 1e9f; for (int j = 0; j < N0; j++) { int i = O + j; if (i == _pilot || !Up(i) || M.Foe[i] >= 0 || S[j].Th != 0 || S[j].G?.T is Arms.Tube or Arms.Lmg || B.T - S[j].ThT < 2.5f && S[j].ThT > 0 || M.Stunned(i, B.T) || S[j].Pass != 0) continue; float d = M0.Hyp(M.X[i] - v.X, M.Z[i] - v.Z) - (v.Veh?.Hw ?? 1.5f) * .8f; if (d < bd) { bd = d; b = i; } }
        if (b < 0) return; var s = S[b - O]; var r = B.Rng(b, Use.Fire, 5); if (!Looks(b, v.O)) return; var to = Spot(v.O); float k = 1 - U.Sup * .008f; if (_fst > 0 && _tube != null) { float R = _tube.Range; if (bd < R && B.Phys.Expect(_tube, v, bd) > .02f && r.P((R <= 65 ? .34f : bd < R * .6f ? .30f : .14f) * k) && Straight(b, _tube, to, v, ref r)) { _fst--; return; } if (R > 80) return; }
        if (_vtW == null || _vt <= 0 || bd > _vtW.Range || !r.P(.4f * k) || bd > 7 && B.Phys.Expect(_vtW, v, bd) <= .005f) return; if (_vtW.Range > 40) { if (Straight(b, _vtW, to, v, ref r)) _vt--; return; } float sd = .35f + bd * .055f; _vt--; s.ThP = to + new Vector3(r.Tri() * sd * 1.6f, .2f, r.Tri() * sd * 1.6f) + new Vector3(v.Veh.X - v.Veh.Px, 0, v.Veh.Z - v.Veh.Pz) / DT * .9f; Wind(b, s, 2, _vtW);
    }
    bool Straight(int i, WeaponDef w, Vector3 to, Unit v, ref Rand r) { float a = MathF.Atan2(to.X - M.X[i], to.Z - M.Z[i]); var p = Muzzle(i, a, .9f); var vt = new Vector3(v.Veh.X - v.Veh.Px, 0, v.Veh.Z - v.Veh.Pz) / DT; if (!B.Phys.Aim(w.Ammo, p, to, vt * (.8f + .4f * r.F()), false, out var q, out _) || B.Phys.Risk(i, p, to, w, 1, MathF.Max(.02f, w.Sa), 2, 1, false).Bad) return false; Face2(i, a, 60); Away(i, q, p, w, v.Id, vt.Length() > 1 ? 1.5f : 1, ref r); M.Tm[i] = 2.5f; S[i - O].ThT = B.T; return true; }

    // ---- 火焰喷射器：近，钻进壕里、窗里 ----
    void Flame(int i, Sol s, int j, float d, ref Rand r)
    {
        var to = Spot(j); var e = B.Units[M.Un[j]]; if (d > s.G.W.Range) { M.Tm[i] = .4f; return; } float a = MathF.Atan2(to.X - M.X[i], to.Z - M.Z[i]); var p = Muzzle(i, a, .8f); if (!B.Phys.Clear(i, p, to, .09f, d + 2, false)) { M.Tm[i] = .4f; M.Aim[i] = -1; return; } M.St[i] = Do.Fire; M.T0[i] = B.T; M.Tm[i] = s.G.W.Cycle; M.Mag[i]--; M.ShotT[i] = U.ShotT = B.T;
        var dir = Vector3.Normalize(to - p); U.Out.Heats.Add(new HeatSrc { P = p, Dir = dir, Len = (to - p).Length() + .8f, R = 2.1f, Kw = 150, Dur = .8f, Un = U.Id, Fac = U.Fac }); if (r.P(.5f)) U.Out.Heats.Add(new HeatSrc { P = new(to.X, M.In[j] >= 0 ? M.Y[j] : L.Y(to.X, to.Z), to.Z), R = 2.2f, Kw = 45, Dur = 5, Un = U.Id, Fac = U.Fac });
    }

    // ---- 白刃 ----
    static float Fat(Mount m) => m switch { Mount.Horse => .45f, Mount.Elephant => 1.7f, Mount.Chariot => 1.6f, _ => 0 };
    bool Near(int i, int j, float r) { if (!M.Here(j) || !L.Same(M.In[i], M.In[j]) || M.In[i] >= 0 && (M.Rm[i] != M.Rm[j] || MathF.Abs(M.Fl[i] - M.Fl[j]) > 1 && !L.Top(M.In[i]))) return false; return Far(i, j) - Fat(M.Mnt[j]) < r; }
    bool Blade(int i, Sol s)
    {
        int j = M.Foe[i]; float R = U.Charge || K.Sto ? 2.6f : 1.9f; if (j >= 0 && !Near(i, j, R + .5f)) j = -1; if (j < 0 && (M.Foe[i] >= 0 || (B.Tick + i) % 6 == 0))
        {
            float bd = R; foreach (int k in B.Grid.Around(M.X[i], M.Z[i], R + 2.4f)) { if (M.Alive[k] == 0 || M.Un[k] == U.Id) continue; var q = B.Units[M.Un[k]]; if (!B.Foe(U, q) || q.Cls is Cls.Veh or Cls.Air || !Near(i, k, bd)) continue; bd = Far(i, k) - Fat(M.Mnt[k]); j = k; }
        }
        var r = B.Rng(i, Use.Melee, 1); if (j < 0) { if (M.Foe[i] >= 0) { M.Foe[i] = -1; _meT = 2.2f; Act(i, Do.Ready); } return false; } if (M.Foe[i] < 0) { M.Sw[i] = .45f + .6f * r.F(); s.W?.Clear(-1); s.Mp = null; s.Bn = 0; } M.Foe[i] = j; U.Engaged = 3; var e = B.Units[M.Un[j]]; float t = B.T; M.Sw[i] -= DT;
        if (s.G != null && M.Mag[i] > 0 && (s.G.T is Arms.Smg or Arms.Pistol || s.G.T is Arms.Rifle or Arms.Lmg && s.G.W.Cycle < 2.3f)) { if (s.Bn > 0) { if (Crossed(i, s)) s.Bn = 0; for (int n = Due(B.Tick, s.G.Rpm); n > 0 && s.Bn > 0; n--) Round(i, s, Muzzle(i, MathF.Atan2(s.Bv.X, s.Bv.Z), .05f)); } if (M.Tm[i] <= 0) { Trigger(i, s, j, 3, ref r); if (M.ShotT[i] == t) return true; } }                   // 手里是冲锋枪、手枪、半自动：顶着肚子打
        if (M.Sw[i] > 0 || M.Mel[i] < 0) return true; var m = Db.Melees[M.Mel[i]]; M.Sw[i] = m.Cycle * (.72f + .37f * r.F()); M.HitT[i] = t; Act(i, Do.Melee); M.T0[i] = t; U.Out.Blows.Add(new Blow { Man = i, Foe = j, Mel = M.Mel[i], VClose = M.V[i], FoeUnit = e.Id, Skill = Kp.SkA / MathF.Max(.3f, Db.Of(e.K).SkD) * (U.Charge ? 1.3f : 1) * (e.Guns != null ? 1.4f : 1) * (e.State == UState.Rout ? 1.8f : 1) }); return true;
    }
    // Men 里：转过去、逼近。别人这一刻的位置正在改，只看上一刻的
    void Grapple(int i, Sol s)
    {
        int j = M.Foe[i]; float dx = M.Px[j] - M.X[i], dz = M.Pz[j] - M.Z[i], d = MathF.Max(.01f, M0.Hyp(dx, dz)), e = d - Fat(M.Mnt[j]); M.V[i] = 0; M.Up[i] = 1; M.Tm[i] -= DT; M.WalkT[i] = -1; Pos(i, Pose.Stand); Face2(i, MathF.Atan2(dx, dz), 9); if (B.T - M.T0[i] > .7f || M.St[i] is not (Do.Melee or Do.Fire)) Act(i, Do.Guard); if (e > 1.25f && !Shifting(i)) { M.X[i] += dx / d * DT * 1.6f; M.Z[i] += dz / d * DT * 1.6f; M.V[i] = 1.2f; }
    }
}
