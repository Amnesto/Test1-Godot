using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 架着的家伙怎么挑目标、瞄哪儿、打什么弹。打中没打中、炸倒几个都是弹丸自己的事。规矩照网页版 w1_sim.js 255-277、w3_msl.js 46-50、w1_vsim.js 的高炮
public sealed partial class SquadBrain
{
    // ---- 挑目标（串行，每半秒）----
    void GunTarget()
    {
        var a = A; var g = a.P; int want = U.Order.T == Ord.Attack ? U.Order.Target : -1; Unit b = null; float bs = -200, bd = 0; bool bl = false; foreach (var q in U.Near) Try(q.E, q.L);
        if (a.Lob) foreach (var e in B.Units) if (e.N > 0 && B.Foe(U, e) && B.Sight.Known(U.Fac, e) < 2.5f && !Sees(e)) Try(e, false); void Try(Unit e, bool l)               // 曲射的听观察员报目标：自己这边随便谁看得见就行
        {
            if (e.N < 1 && e.Cls != Cls.Veh || e.Veh?.Dead == true || e.Cls == Cls.Air || e.RideIn >= 0 || !e.Here || !l && !(a.Lob && B.Sight.Known(U.Fac, e) < 2.5f)) return; float d = Edge(g.X, g.Z, e); if (d > a.Range || d < a.Near) return; bool veh = e.Cls == Cls.Veh, crew = e.Guns != null; if (a.Msl && !veh && !(crew && !e.K.Mo) && e.Big == BigK.No && e.Id != want) return;
            float s = 100 - d * (a.Mg ? .28f : .06f) + (l ? 30 : 0) - (e.State == UState.Rout ? 70 : 0); if (veh) { float v = Worth(Round1(e, d), e, d); if (!a.Lob && !a.Mg && !a.Aag && v < .04f && d > 260 && !U.Danger && e.Id != want) return; s += a.Mg ? v < .003f ? -400 : 90 * MathF.Min(1, v * 12) - 30 : a.Lob && !a.K.At ? -60 + 100 * v : (a.K.At || a.Msl ? 70 : 40) + 240 * v; }            // 打不穿的先别暴露自己
            else
            {
                if (a.K.At) s -= 60; if (!e.K.Modern) s += 90 * MathF.Min(1, B.Phys.ExpectN(a.F.Main, e, d) * (a.Mg ? 1.5f : .25f)) + (e.Big == BigK.Elephant ? 25 : 0); if (a.Mg) s += e.Cn * 70 - (e.Cover > .6f ? 35 : 0); else s += (e.Cover > .6f ? a.Lob ? 45 : 12 : a.F[Rd.Shr] != null ? 45 : 15) + (crew ? 28 : 0); if (e.Charge && d < 170) s += 45;
            }
            if (!a.Mg && Pals(e.X, e.Z, MathF.Max(3, a.K.R) * (a.Lob ? 1.7f : 1.25f))) s -= 500; if (e.Id == want) s += 300; if (a.Tgt == e) s += 20; if (s > bs) { bs = s; b = e; bd = d; bl = l; }
        }
        if (a.Tgt != b) { a.J = -1; a.Has = false; } if (Mine) { if (b == null && a.Mg && U.Tgt != null && B.Sight.Since(U, U.Tgt) is > .4f and < 9 && U.Tgt.Fights && U.Tgt.Cls != Cls.Veh) { _lost = U.Tgt; _lostT = B.T; _lx = U.Tgt.X; _lz = U.Tgt.Z; } if (b != null || _lost != null && B.T - _lostT > 7) _lost = null; U.Tgt = b; U.TgtD = bd; U.CanFire = b != null; } a.Tgt = b; a.TgtD = bd; a.Seen = bl;
    }
    // (x,z) 到一支队伍边上多远
    static float Edge(float x, float z, Unit e) { float dx = x - e.X, dz = z - e.Z, d = MathF.Max(.01f, M0.Hyp(dx, dz)); if (e.K.Modern) return d; float c = MathF.Cos(e.Dir), s = MathF.Sin(e.Dir), a = MathF.Abs(c * dx - s * dz) / d, b = MathF.Abs(s * dx + c * dz) / d; return MathF.Max(0, d - MathF.Min(e.Hw / MathF.Max(.05f, a), e.Hd / MathF.Max(.05f, b))); }
    bool Pals(float x, float z, float r) { foreach (var f in B.Units) if (!B.Foe(U, f) && f.N > 0 && f.RideIn < 0 && f.Cls != Cls.Air && f.State != UState.Gone && M0.Hyp(f.X - x, f.Z - z) < r + f.Hw * .6f) return true; return false; }
    // 一发打它值多少：对战车是打坏的机会；没有载具模块结算装甲时，按穿深和正面、侧面的板厚估
    float Worth(WeaponDef w, Unit e, float d)
    {
        if (w == null) return 0; if (e.Cls != Cls.Veh) return B.Phys.ExpectN(w, e, d); if (B.Hulls.Count > 0) return B.Phys.Expect(w, e, d); if (w.Ammo.Kind is not (Contact2.Rod or Contact2.Jet or Contact2.Shot or Contact2.Point) || e.Veh?.Key == null || !B.Db.Veh.TryGetValue(e.Veh.Key, out var v) || v.Arm is not { Length: > 1 }) return 0; float p = PhysDb.Pierce(w.Ammo, d); return .6f * M0.Clamp01((p / MathF.Max(3, v.Arm[0]) - .7f) * 1.6f) * .6f + .6f * M0.Clamp01((p / MathF.Max(3, v.Arm[1]) - .7f) * 1.6f) * .4f;
    }
    // 打它用哪种弹：战车、大象挑最管用的，破甲弹要明显好些才换
    WeaponDef Round1(Unit e, float d)
    {
        var f = A.F; if (e.Cls != Cls.Veh && e.Big == BigK.No) return f[Rd.He] ?? f.Main; WeaponDef b = f.Main; float bv = Worth(b, e, d); foreach (var r in new ReadOnlySpan<Rd>([Rd.Ap, Rd.Ht, Rd.He])) if (f[r] is { } w && w != b) { float v = Worth(w, e, d); if (v > bv + (r == Rd.Ht ? .04f : .005f)) { bv = v; b = w; } } return b;
    }

    // ---- 每刻（并行）----
    void GunAct()
    {
        var a = A; var g = a.P; float t = B.T; var r = B.Rng(U.Id, Use.Crew, 2); if (!g.Set || !There(_g0)) { a.Bn = 0; a.Sv = 0; return; } if (a.Bn > 0) { if (M.Up[_g0] == 0) a.Bn = 0; else if (B.Tick % (a.Ags ? 3 : a.Bw.Per >= 7 ? 1 : 2) == 0) Rattle(); } if (a.Sv > 0) { Salvo(ref r); return; } if (a.Aag && Flak(ref r)) return;
        var e = a.Tgt; if (e != null && (e.N < 1 && e.Cls != Cls.Veh || e.Veh?.Dead == true || !e.Here)) e = null; bool bomb = Mine && _area > t && !(e != null && a.TgtD < 70 && a.Seen), lost = !bomb && e == null && a.Mg && Mine && _lost != null; if (!bomb && e == null && !lost) { g.Tm = MathF.Max(g.Tm - DT, .2f); g.Dir = M0.Wrap(M0.To(g.Dir, MathF.Atan2(a.Nx, a.Nz), .3f * DT)); a.Has = false; return; }
        // 这一发瞄谁、瞄哪儿：选定了就一直瞄到打出去
        int j = a.J; if (bomb || lost) { a.J = j = -1; if (!a.Has) { float x = bomb ? _ax : _lx, z = bomb ? _az : _lz, y = bomb ? _ay : L.Y(x, z) + .5f, q = r.F() * C.TAU, l = MathF.Sqrt(r.F()) * (bomb && U.Order.House < 0 ? Math.Clamp(U.Order.R, 2, 40) : 4); a.Aim = U.Order.House >= 0 && bomb ? new(x + r.Tri() * 3, L.D.Houses[U.Order.House].By + .6f + r.F() * L.D.Houses[U.Order.House].H * .8f, z + r.Tri() * 3) : new(x + MathF.Sin(q) * l, y, z + MathF.Cos(q) * l); if (U.Order.House < 0 || !bomb) a.Aim.Y = L.Y(a.Aim.X, a.Aim.Z) + .3f; a.Has = true; } }
        else { if (j < 0 || M.Un[j] != e.Id || e.Cls != Cls.Veh && !M.Here(j) || (B.Tick + U.Id) % 30 == 0 && !a.Lob && !Looks(_g0, j)) { if ((B.Tick + U.Id) % 4 != 0) { Bear(MathF.Atan2(e.X - g.X, e.Z - g.Z)); g.Tm -= DT; return; } a.J = j = Choose(e, ref r); if (j < 0) { Bear(MathF.Atan2(e.X - g.X, e.Z - g.Z)); g.Tm = MathF.Max(g.Tm - DT, .4f); return; } } a.Aim = Spot(j); a.Has = true; }
        float ang = MathF.Atan2(a.Aim.X - g.X, a.Aim.Z - g.Z), da = MathF.Abs(M0.Wrap(ang - g.Dir)), d = M0.Hyp(a.Aim.X - g.X, a.Aim.Z - g.Z); if (a.Slot >= 0 && !Cv.Bears(a.Slot, MathF.Sin(ang), MathF.Cos(ang)) || a.Slot >= 0 && da > .9f && MathF.Abs(M0.Wrap(ang - MathF.Atan2(a.Nx, a.Nz))) > 1.25f) { if (!bomb && a.Mg) { a.Swing = true; a.SwingA = ang; } a.J = -1; a.Has = false; g.Tm = MathF.Max(g.Tm - DT, .3f); return; }                                                   // 射界外：重新架
        da = Bear(ang); int hands = 0; for (int k = 0; k < N0; k++) if (S[k].Job >= 0 && Up(O + k) && !M.Stunned(O + k, t) && (S[k].On || S[k].Job > 1)) hands++; float eff = MathF.Min(1, .3f + .18f * hands) * (1 - MathF.Min(.8f, MathF.Max(0, U.Sup - 35) / 70)) * (a.Own == this ? 1 : .75f); g.Tm -= DT * eff; if (g.Tm > 0 || da > (a.Mg || a.Aag ? .12f : .04f) || a.Rounds <= 0 || !U.Will && !bomb || M.Up[_g0] == 0) return; if (U.Sup > 80 && r.P(.85f)) { g.Tm = .6f; return; }
        if (d > a.Range * 1.02f || d < a.Near * .9f) { a.Has = false; a.J = -1; g.Tm = .5f; return; } if (a.Mg || a.Aag) Rake(bomb || lost ? null : e, d, ref r); else if (a.Msl) Guided(e, j, ref r); else if (a.K.Rk > 0) { if (e != null && Pals(a.Aim.X, a.Aim.Z, a.K.R * 2.4f)) { g.Tm = 1; a.J = -1; return; } a.Sv = a.K.Rk; a.SvT = 0; a.Rounds--; } else Shell(bomb || lost ? null : e, j, ref r);
    }
    float Bear(float ang) { var g = A.P; g.Dir = M0.Wrap(M0.To(g.Dir, ang, A.Turn * DT)); return MathF.Abs(M0.Wrap(ang - g.Dir)); }
    // 目标里挑一个：直射的要看得见，大队伍挑靠前的
    int Choose(Unit e, ref Rand r)
    {
        if (e.Cls == Cls.Veh) return A.Lob || Looks(_g0, e.O) ? e.O : -1; for (int q = 0; q < 6; q++) { int j = Any(e, ref r); if (j < 0) return -1; if (e.N0 > 30) for (int m = 0; m < 2; m++) { int v = Any(e, ref r); if (v >= 0 && Far(_g0, v) < Far(_g0, j)) j = v; } if (A.Lob || Looks(_g0, j)) return j; } return -1;
    }
    float Skill => (A.Own == this ? 1 : 1.35f) * (1 + U.Sup * .008f);                             // 压得越狠抖得越厉害；用别人的炮手生

    // ---- 重机枪、高射机枪、榴弹发射器：一梭子扫一片 ----
    void Rake(Unit e, float d, ref Rand r)
    {
        var a = A; var g = a.P; var w = e != null && (e.Cls == Cls.Veh || e.Big != BigK.No) ? Round1(e, d) : a.F[Rd.He] ?? a.F.Main; if (!a.Ags && !Clear1(w, a.Aim, 60)) { g.Tm = .3f; a.J = -1; a.Has = false; return; } a.Bw = w; a.Bn = w.Per; a.Bj = a.J; a.Bp = a.Aim; a.Rounds -= a.Ags ? .6f : .5f; g.T0 = B.T; g.Tm = w.Cycle * (.85f + .3f * r.F()) * a.Kp.ReloadK * (e == null ? 1.5f : 1); if (++a.Hot % (a.Ags ? 9 : w.MagN) == 0) g.Tm += w.Reload;          // 换弹带、加水
        if (M0.Hyp(a.Lx - a.Aim.X, a.Lz - a.Aim.Z) < 16) a.Adj = Math.Min(4, a.Adj + 1); else a.Adj = 0; a.Lx = a.Aim.X; a.Lz = a.Aim.Z; a.J = -1; a.Has = false; g.Burst++; U.ShotT = B.T; M.ShotT[_g0] = B.T; Out1(w, a.Aim, out var p, out _); var v = a.Aim - p; U.Out.Evs.Add(new Ev { T = a.Aag && w.Ammo.Burst >= 0 ? EvT.Gun : EvT.Shot, P = p, V = Vector3.Normalize(v) * w.Ammo.V0, A = U.Id, B = a.Aag ? 0 : _g0, C = w.Ammo.Id, F = w.Per, G = a.Ags ? .15f : w.Per >= 7 ? DT : 2 * DT, Fac = U.Fac }); g.Pitch = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z));
    }
    // 枪口在哪儿：机枪组的炮手趴在胸墙、窗台后面，枪口跟着他的眼睛走；架在平地上的按武器表的高度
    void Out1(WeaponDef w, Vector3 to, out Vector3 p, out float yaw)
    {
        var g = A.P; if (A.Slot >= 0) { yaw = MathF.Atan2(to.X - M.X[_g0], to.Z - M.Z[_g0]); p = new(M.X[_g0] + MathF.Sin(yaw) * w.MuzzleF, B.Sight.EyeY(_g0) - .12f, M.Z[_g0] + MathF.Cos(yaw) * w.MuzzleF); return; }
        yaw = MathF.Atan2(to.X - g.X, to.Z - g.Z); p = new(g.X + MathF.Sin(yaw) * w.MuzzleF, g.Y + w.MuzzleY, g.Z + MathF.Cos(yaw) * w.MuzzleF); if (!w.High) { float up = 0, d = MathF.Max(1, M0.Hyp(to.X - p.X, to.Z - p.Z)), sl = (to.Y - p.Y) / d; for (int i = 1; i <= 8 && i * .5f < d; i++) up = MathF.Max(up, L.Y(p.X + MathF.Sin(yaw) * i * .5f, p.Z + MathF.Cos(yaw) * i * .5f) + .1f - p.Y - sl * i * .5f); if (up < .9f) p.Y += up; }                    // 炮位前的土堆
    }
    bool Clear1(WeaponDef w, Vector3 to, float reach) { Out1(w, to, out var p, out _); return B.Phys.Clear(_g0, p, to, .035f, MathF.Min(reach, M0.Hyp(to.X - p.X, to.Z - p.Z))); }
    // 这一梭子的一颗：在目标队伍里来回扫，每颗挑一个枪口跟得上的人
    void Rattle()
    {
        var a = A; var g = a.P; var w = a.Bw; var r = B.Rng(U.Id, Use.Aim, 20 + a.Bn); a.Bn--; int j = a.Bj; float t = B.T, d; var to = a.Bp; if (j >= 0 && M.Un[j] < B.Units.Count) { var e = B.Units[M.Un[j]]; if (e.Cls != Cls.Veh && !a.Ags) for (int q = 0; q < 3; q++) { int k = Any(e, ref r); if (k >= 0 && MathF.Abs(M0.Wrap(MathF.Atan2(M.X[k] - g.X, M.Z[k] - g.Z) - g.Dir)) < .11f && Looks(_g0, k)) { j = k; break; } } if (e.Cls == Cls.Veh || M.Here(j)) to = Spot(j); else j = -1; } d = M0.Hyp(to.X - g.X, to.Z - g.Z);
        if (a.Ags)                                                                              // 榴弹一颗一颗往里撒，散布随距离长，越校越准
        {
            float sd = .41f * (2 + .02f * d) * (1.5f - .2f * a.Adj) * Skill * a.Kp.SaK, q = r.Gauss() * sd * 1.3f, l = r.Gauss() * sd, ex = (to.X - g.X) / d, ez = (to.Z - g.Z) / d; to = new(to.X + ex * q + ez * l, 0, to.Z + ez * q - ex * l); to.Y = L.Y(to.X, to.Z) + .1f; Out1(w, to, out var m, out _); if (B.Phys.Aim(w.Ammo, m, to, default, false, out var u, out _)) U.Out.Shots.Add(new Shot { P = m, V = u, Ammo = (short)w.Ammo.Id, Man = _g0, Un = U.Id, Fac = U.Fac, Tgt = a.Tgt?.Id ?? -1 }); return;
        }
        Out1(w, to, out var p, out _); var vt = j < 0 ? default : M.Mnt[j] == Mount.Riding || B.Units[M.Un[j]].Veh is { } h && (h.X != h.Px || h.Z != h.Pz) ? VelOf(B.Units[M.Un[j]]) : new Vector3(M.Vx[j], 0, M.Vz[j]); if (vt.LengthSquared() < .1f) vt = default; if (!B.Phys.Aim(w.Ammo, p, to, vt * .92f, false, out var v, out _) || !B.Phys.Clear(_g0, p, to, .02f, MathF.Min(d, 40))) return; bool hull = j >= 0 && B.Units[M.Un[j]].Veh != null;
        float pa = MathF.Min(1, w.Pa * a.Kp.PaK * (Mg0 + d * Mg1)) * (1 - MathF.Min(.6f, U.Sup * .006f)) * (hull ? 3 : j < 0 ? .5f : (Dug(j) ? .55f : M.Sta[j] switch { Pose.Prone => .6f, Pose.Crouch => .75f, _ => 1 }) * (vt == default ? 1 : .8f)) * (a.Own == this ? 1 : .7f); bool aim = r.P(pa); float sa = aim ? w.Sa * a.Kp.SaK : MathF.Max(w.Su, w.Sa), s = MathF.Sqrt(sa * sa + w.Sm * w.Sm); U.Out.Shots.Add(new Shot { P = p, V = Off(v, s * r.Gauss(), s * r.Gauss() * (aim ? 1 : .5f) + (aim ? 0 : .05f)), Ammo = (short)w.Ammo.Id, Man = _g0, Un = U.Id, Fac = U.Fac, Tgt = a.Tgt?.Id ?? -1, Sup = w.Ammo.Burst >= 0 ? 0 : -2.9f * MgS * a.K.Su / w.Per * SupK(pa, w, d) });
    }
    const float Mg0 = .4f, Mg1 = .003f, MgS = .6f;                                            // 网页版机枪的战果随距离掉得比弹道慢：近处横着扫，远处照着人点着打，所以真瞄着的那一份随距离涨；MgS 一梭子散给一片人，擦过的机会比单打一个人多。都照每梭子的战果量出来（crewtest mg）
    static Vector3 VelOf(Unit e) => e.Veh is { } v ? new Vector3(v.X - v.Px, 0, v.Z - v.Pz) / DT : new Vector3(e.X - e.Px, 0, e.Z - e.Pz) / DT;

    // ---- 迫击炮、步兵炮、野炮、榴弹炮、反坦克炮、无后坐力炮 ----
    // 误差分两块：这门炮这会儿偏在哪儿（远近、左右），打一发看一发、每发改掉一半；每一发自己又散开一些。没人看着弹着就改不了
    void Shell(Unit e, int j, ref Rand r)
    {
        var a = A; var g = a.P; var to = a.Aim; float d = M0.Hyp(to.X - g.X, to.Z - g.Z), t = B.T; bool veh = e?.Cls == Cls.Veh, house = e == null ? U.Order.House >= 0 && _area > t : j >= 0 && !veh && M.In[j] >= 0; var f = a.F; var w = e != null ? Round1(e, d) : f[Rd.He] ?? f.Main; if (e != null && !veh && f[Rd.Shr] is { } sh && !house && e.Cover < .5f && d > 90 && r.P(a.K.Mix.shr * 1.5f)) w = sh; if (w == null) return; bool shr = w == f[Rd.Shr] && w.Ammo.Burst >= 0 && Db.Bursts[w.Ammo.Burst].BallN > 0, high = w.High;
        if (!high && !(house && e == null) && (j >= 0 ? !Looks(_g0, j) : !L.LosY(g.X, g.Z, g.Y + 1.3f, to.X, to.Z, to.Y + .8f))) { g.Tm = 1; a.J = -1; a.Has = false; return; } var vt = veh ? VelOf(e) : j >= 0 && M.V[j] > 1 ? new Vector3(M.Vx[j], 0, M.Vz[j]) : default; bool moves = vt.LengthSquared() > .3f;
        float k = Skill * a.Kp.SaK * (moves ? 1.45f : 1), er = w.Er * d * k, sa = (veh ? w.Sa : MathF.Max(w.Sa, w.Er * .33f)) * d * k; bool same = M0.Hyp(a.Lx - to.X, a.Lz - to.Z) < 16, obs = a.Seen || e == null || B.Sight.Known(U.Fac, e) < 1.2f; if (!same) { a.Adj = 0; a.Er = er * r.Gauss(); a.El = sa * r.Gauss(); } else if (obs) { a.Adj = Math.Min(4, a.Adj + 1); a.Er *= .5f; a.El *= .5f; } a.Lx = to.X; a.Lz = to.Z;
        float ex = (to.X - g.X) / d, ez = (to.Z - g.Z) / d, q = a.Er + .4f * er * r.Gauss(), l = a.El + .5f * sa * r.Gauss(), fuse = 0; var at = new Vector3(to.X + ex * q + ez * l, to.Y, to.Z + ez * q - ex * l); if (!veh && !house) at.Y = L.Y(at.X, at.Z) + .1f; else at.Y += .5f * sa * r.Gauss(); if (shr) { B.Phys.At(w.Ammo, d, out _, out float sl, out _); float go = Math.Clamp(d * .1f, 10, 34); at.X -= ex * go; at.Z -= ez * go; at.Y = L.Y(at.X, at.Z) + 1 + go * MathF.Max(.05f, sl); }          // 榴霰弹在前头炸开，钢珠往前泼
        Out1(w, at, out var p, out _); if (!B.Phys.Aim(w.Ammo, p, at, vt * (.85f + .3f * r.F()), high, out var v, out float tof) || !high && !B.Phys.Clear(_g0, p, to, .04f, MathF.Min(d, 90))) { g.Tm = 1; a.J = -1; a.Has = false; return; } if (shr) fuse = tof * (1 + .012f * r.Gauss());
        v = Off(v, w.Sm * r.Gauss(), w.Sm * r.Gauss()); a.Rounds--; g.T0 = t; g.Roll = a.Mo ? 0 : .5f; g.Tm = w.Reload * (.88f + .24f * r.F()) * (a.Mo ? 1 : 1.35f) * a.Kp.ReloadK; U.ShotT = M.ShotT[_g0] = t; g.Pitch = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)); a.J = -1; a.Has = false; U.Out.Evs.Add(new Ev { T = EvT.Gun, P = p, V = v, A = U.Id, B = 0, C = w.Ammo.Id, F = w.Ammo.DRef, G = high ? tof : 0, Fac = U.Fac }); U.Out.Shots.Add(new Shot { P = p, V = v, Ammo = (short)w.Ammo.Id, Man = -1, Un = U.Id, Fac = U.Fac, Tgt = e?.Id ?? -1, Fuse = fuse });
    }

    // ---- 火箭炮：半秒一管，十二管一口气打完 ----
    void Salvo(ref Rand r)
    {
        var a = A; var g = a.P; a.SvT -= DT; if (a.SvT > 0) return; var w = a.F.Main; float d = MathF.Max(1, M0.Hyp(a.Aim.X - g.X, a.Aim.Z - g.Z)), s = .05f * d * .41f * (1 + .006f * U.Sup) * a.Kp.SaK, q = r.Gauss() * s * 1.35f, l = r.Gauss() * s * .8f, ex = (a.Aim.X - g.X) / d, ez = (a.Aim.Z - g.Z) / d; var to = new Vector3(a.Aim.X + ex * q + ez * l, 0, a.Aim.Z + ez * q - ex * l); to.Y = L.Y(to.X, to.Z) + .1f; a.Sv--; a.SvT = w.Cycle * (.9f + .25f * r.F()); Out1(w, to, out var p, out _);
        if (B.Phys.Aim(w.Ammo, p, to, default, w.High, out var v, out _)) { g.T0 = U.ShotT = M.ShotT[_g0] = B.T; g.Pitch = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)); U.Out.Evs.Add(new Ev { T = EvT.Launch, P = p, V = v, A = U.Id, B = _g0, C = w.Ammo.Id, F = 1, Fac = U.Fac }); U.Out.Shots.Add(new Shot { P = p, V = v, Ammo = (short)w.Ammo.Id, Man = -1, Un = U.Id, Fac = U.Fac, Tgt = a.Tgt?.Id ?? -1 }); } if (a.Sv == 0) { g.Tm = w.Reload * (.9f + .2f * r.F()) * a.Kp.ReloadK; a.J = -1; a.Has = false; }
    }

    // ---- 导弹：上一枚还在飞就等着（激光照射的不用等）。真正发射在串行阶段由 GunSys 交给导弹模块 ----
    public readonly List<(int Man, string Key, Vector3 From, int Unit, int Foe)> Asks = [];
    void Guided(Unit e, int j, ref Rand r)
    {
        var a = A; var g = a.P; var w = a.F.Main; if (e == null || j < 0) { g.Tm = 1; return; } if (w.Ammo.Guide is Guide.Mclos or Guide.Saclos) for (int i = 0; i < B.Phys.Live.Count; i++) if (B.Phys.Live[i].Un == U.Id && Db.Ammo[B.Phys.Live[i].Ammo].Guide != Guide.None) { g.Tm = .4f; return; } if (!Looks(_g0, j)) { g.Tm = .5f; a.J = -1; return; }
        Out1(w, a.Aim, out var p, out _); if (!B.Phys.Clear(_g0, p, a.Aim, .05f, 60)) { g.Tm = .5f; a.J = -1; return; } Asks.Add((_g0, a.K.Msl, p, e.Id, j)); g.T0 = U.ShotT = M.ShotT[_g0] = B.T; g.Tm = w.Reload * (.9f + .25f * r.F()) * a.Kp.ReloadK; a.Rounds--; a.J = -1; a.Has = false; g.Pitch = MathF.Atan2(a.Aim.Y - p.Y, a.TgtD);
    }

    // ---- 高射炮：先顾天上。摇方向、摇高低都要工夫，瞄到提前量上才打。返回 true：这一刻在对空 ----
    Unit _sky; int _skyP; float _skyT, _skyV;
    bool Flak(ref Rand r)
    {
        var a = A; var g = a.P; var w = a.F.Main; float t = B.T, R = Ceiling(a.K); if (t > _skyT) { _skyT = t + .5f; _sky = null; float bd = R * 1.12f; foreach (var u in B.Units) { if (u.Air == null || !B.Foe(U, u) || !u.Here || (u.SeenBy >> U.Fac & 1) == 0) continue; for (int k = 0; k < u.Air.Planes.Count; k++) { var q = u.Air.Planes[k]; if (q.Dead || q.Gone || q.V < 1 && q.Y - L.Y(q.X, q.Z) < 2) continue; float d = MathF.Sqrt((q.X - g.X) * (q.X - g.X) + (q.Z - g.Z) * (q.Z - g.Z) + (q.Y - g.Y) * (q.Y - g.Y)); if (d < bd && L.LosY(g.X, g.Z, g.Y + 1.6f, q.X, q.Z, q.Y)) { bd = d; _sky = u; _skyP = k; } } } }
        if (_sky?.Air == null || _skyP >= _sky.Air.Planes.Count) return false; var P = _sky.Air.Planes[_skyP]; if (P.Dead || P.Gone) { _sky = null; return false; } var at = new Vector3(P.X, P.Y, P.Z); var vt = (at - new Vector3(P.Px, P.Py, P.Pz)) / DT; var from = new Vector3(g.X, g.Y + w.MuzzleY, g.Z); float dist = (at - from).Length(); if (!B.Phys.Aim(w.Ammo, from, at, vt, false, out var v, out _)) return true;
        float yaw = MathF.Atan2(v.X, v.Z), el = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)), k1 = 1.15f * (.4f + .2f * Math.Min(3, g.Crew)) * DT, ea = MathF.Abs(M0.Wrap(yaw - g.Dir)); g.Dir = M0.Wrap(M0.To(g.Dir, yaw, k1)); g.Pitch += Math.Clamp(el - g.Pitch, -k1, k1); g.Tm -= DT; if (g.Tm > 0 || ea * MathF.Cos(el) > .09f || MathF.Abs(el - g.Pitch) > .1f || U.Sup > 70 || dist > R || a.Rounds <= 0 || !U.Will || M.Up[_g0] == 0) return true;
        a.Rounds -= .5f; g.T0 = U.ShotT = M.ShotT[_g0] = t; g.Tm = w.Cycle * .42f * (.9f + .2f * r.F()); if (++a.Hot % 12 == 0) g.Tm += 3.2f; var p = from + Vector3.Normalize(v) * w.MuzzleF; U.Out.Evs.Add(new Ev { T = EvT.Gun, P = p, V = v, A = U.Id, B = 0, C = w.Ammo.Id, F = w.Per, G = DT, Fac = U.Fac }); float s = MathF.Sqrt(w.Sm * w.Sm + 9e-6f * Skill * Skill + 1e-6f * vt.LengthSquared() * .01f), e1 = r.Gauss() * .004f * Skill, e2 = r.Gauss() * .004f * Skill; for (int k = 0; k < w.Per; k++) U.Out.Shots.Add(new Shot { P = p, V = Off(v, e1 + s * r.Gauss(), e2 + s * r.Gauss()), Ammo = (short)w.Ammo.Id, Man = _g0, Un = U.Id, Fac = U.Fac, Tgt = _sky.Id }); return true;
    }
    static float Ceiling(Kind k) => J.F(J.E(k.Raw, "fa"), "r", k.Range);
}

// 炮的公共事务（串行）：发射导弹；炮弹直接砸在炮上把炮打坏
public sealed class GunSys(Battle b) : ISystem
{
    readonly Battle B = b; public void Start() { } public void Think() { } public void Move() { foreach (var u in B.Units) if (u.State != UState.Wait && u.Brain is SquadBrain { Piece: { T: not null } a } q && a.Own == q) q.Teams(); }
    public void Act() { foreach (var u in B.Units) if (u.Brain is SquadBrain { Asks.Count: > 0 } q) { foreach (var (man, key, from, tu, tm) in q.Asks) if (u.Here && B.M.Alive[man] == 1) Missiles.Launch(B, u, man, key, from, tu, tm); q.Asks.Clear(); } }
    public void After()
    {
        for (int k = 0; k < B.Events.Count; k++)
        {
            var e = B.Events[k]; if (e.T != EvT.Boom || e.F < .04f) continue; if (e.F > .2f) foreach (var u in B.Units) if (u.Brain is SquadBrain q0) q0.Struck(e.P, e.F, k); foreach (var u in B.Units) if (u.Guns != null && u.Brain is SquadBrain { Piece: { Broken: false } a } q)
                {
                    var g = a.P; if (g.Dead) continue; float d = Vector3.Distance(e.P, new Vector3(g.X, g.Y + .6f, g.Z)), R = (a.Mg || a.Mo || a.K.Hand ? .75f : .45f) * MathF.Pow(e.F / .5f, .4f) + (a.Heavy ? .7f : .2f); if (d < R && B.Rng(u.Id, Use.Blast, 900 + k).P(.75f * (1 - d / R) + .1f)) q.Wrecked(e.F);           // 半千克的炸在一米以内：架子、瞄具、复进机总有一样坏了
                }
        }
    }
}
