using System;
using System.Numerics;

namespace Era.Sim;

// 放枪、放箭、掷投枪
public sealed partial class FormBrain
{
    float _volT; bool _vol; static readonly (float a, float b)[] FanP = [(-.9f, 0), (.9f, 0), (-.5f, 0), (.5f, 0), (0, .9f), (0, -.9f)];
    // 敌阵有没有一截落在射程扇形里。0 没有 1 只有边上一截 2 中心在里面
    int Fan(Unit e, float d) => FireArc(U, e, d, .75f, K.Range + e.Hd);
    internal static int FireArc(Unit from, Unit e, float d, float half, float range)
    {
        bool In(float x, float z) => MathF.Abs(M0.Wrap(MathF.Atan2(x - from.X, z - from.Z) - from.Dir)) <= half;
        if (d <= range && In(e.X, e.Z)) return 2;
        if (d > range + e.Hw + e.Hd || e.Form is Form.Garrison or Form.Loose) return 0;
        var (s, c) = MathF.SinCos(e.Dir);
        foreach (var (a, b) in FanP)
        {
            float x = e.X + c * e.Hw * a + s * e.Hd * b, z = e.Z - s * e.Hw * a + c * e.Hd * b;
            if (M0.Hyp(x - from.X, z - from.Z) <= from.K.Range && In(x, z)) return 1;
        }
        return 0;
    }
    // 自己人挡在中间。投枪从前排头顶掷过去不算
    bool Masked(Unit e, float d)
    {
        if (d < 1) return false; float dx = (e.X - U.X) / d, dz = (e.Z - U.Z) / d; foreach (var f in B.Units) { if (f == U || !f.Here || f.Form == Form.Garrison || f.Cls == Cls.Air || B.Foe(U, f)) continue; float rx = f.X - U.X, rz = f.Z - U.Z, t = rx * dx + rz * dz; if (t < 6 || t > d - 4) continue; if (MathF.Abs(rx * dz - rz * dx) > (f.Veh != null ? f.Veh.Hl : f.Hw) * .75f) continue; if (Jav && t < U.Hd + f.Hd + 11) continue; return true; } return false;
    }
    // 选目标（串行，每 0.4 秒）
    void Pick()
    {
        var u = U; if (u.Ammo <= 0 && W != null && !u.Spent || Jav && _darts <= 0 && !u.Spent) Dry(); _volT = MathF.Max(0, _volT - C.DT); if (W == null || u.Cls == Cls.Gen) { u.CanFire = _can = false; return; } if (u.Spent) { u.Tgt = null; u.CanFire = _can = false; return; } bool ha = u.HorseArcher && u.Speed > .9f, all = u.Form is Form.Square or Form.Garrison || House >= 0;
        if (B.Tick % 8 == u.Id % 8)
        {
            Unit best = null; float bs = -1e9f, bd = 0; bool eg = false; if (u.Engaged <= 0 && (u.Will || u.Order.T == Ord.Attack)) foreach (var c in u.Near)
                {
                    var e = c.E; if (!c.L || !e.Here || e.Cls == Cls.Air || e.RideIn >= 0) continue; float d = M0.Hyp(e.X - u.X, e.Z - u.Z); bool edge = !all && !u.HorseArcher && Fan(e, d) == 1; if (!edge && d > K.Range + e.Hd + (Garr ? 40 : 0)) continue; float a = MathF.Abs(M0.Wrap(MathF.Atan2(e.X - u.X, e.Z - u.Z) - u.Dir)); if (!edge && !all && a > .75f && !(u.HorseArcher && (u.Still < 1 || a < 1.3f))) continue;
                    float s = 200 - d + (e.Big != BigK.No ? Jav ? 60 : 25 : e.Cls == Cls.Cav ? 25 : 0) - (e.State == UState.Rout ? 70 : 0) - (e.Form == Form.Garrison ? 35 : 0) - (edge ? 30 : 0); if (u.Order.T == Ord.Attack && u.Order.Target == e.Id) s += 90; if (e.Veh != null && Useless(e)) continue; if (s <= bs || Masked(e, d)) continue; bs = s; best = e; eg = edge; bd = d; // 铁皮车打不动，不浪费弹药
                }
            u.Tgt = best; u.TgtD = bd; u.Edge = eg;
        }
        _can = u.Tgt != null && u.Tgt.Here && (u.Still > .9f || ha && !u.Charge || Garr || House >= 0) && u.Dis < (u.HorseArcher ? 9 : 2.2f) && u.Engaged <= 0 && ThT <= 0; u.CanFire = _can; if (!_can) { _vol = false; return; }
        if (u.Volley) { if (!_vol && B.Tick % 10 == u.Id % 10) { int l = 0, k = 0; for (int i = 0; i < u.N0; i++) if (B.M.Alive[u.O + i] == 1 && Turn(i)) { k++; l += B.M.Load[u.O + i]; } if (k > 0 && l > .86f * k && _volT <= 0) { _vol = true; _volT = 2; B.Say(new Ev { T = EvT.Volley, P = new(u.X, B.L.Y(u.X, u.Z), u.Z), A = u.Id, C = W.Ammo.Id, Fac = u.Fac }); } } else if (_vol && _volT <= 0) _vol = false; }
    }
    // 打光了：散兵收拢成队，投枪骑兵拔刀，从此只能近战
    void Dry() { var u = U; u.Spent = true; Kite = 0; u.Tgt = null; u.CanFire = _can = false; if (u.Order.T == Ord.Attack && !u.Charge) Stop(); if (u.Form == Form.Skirm) Reform(Form.Line); Msg($"{u.Name} {J.S(K.Raw, "dryT") ?? (Jav ? "投枪掷光了，改用刀矛" : Bow ? "箭射光了，改用刀矛" : "弹药打光了，只能拼刺刀")}"); }
    // 轮得到这个人放吗：站在前几排
    bool Turn(int i) { if (House >= 0) return B.M.In[U.O + i] >= 0 && (Bow || Jav || Row(i) < 2); int q = F[i].S; return q < SN && (Garr ? B.M.Rnd[U.O + i] < .8f : U.Form == Form.Skirm || S[q].R < (K.Fd > 0 ? K.Fd : U.HorseArcher ? 4 : 2)); }

    // ---------- 装填、瞄准、放（并行）----------
    public override void Act()
    {
        var u = U; if (u.N < 1 || u.State != UState.Ok) return; bool th = ThT > 0; if (!_close && !_can && !_busy && !th) return; var M = B.M; float t = B.T, dt = C.DT; bool busy = false, sh = W != null && !u.Spent && u.Cls != Cls.Gen, ha = u.HorseArcher; float rl = W != null ? (W.Reload > 0 ? W.Reload : K.Reload) * P.ReloadK * (1 + .35f * u.Fat) : 0, pace = u.Speed > .3f ? ha ? .75f : .25f : 1; if (_gc is 3 or 5 && !ha) pace *= .65f; if (u.Low) pace *= .6f;
        for (int i = 0; i < u.N0; i++)
        {
            int m = u.O + i; if (M.Alive[m] != 1) continue; if (M.Stun[m] > t) { busy = true; continue; } ref var f = ref F[i]; if (f.Hit != 0) Strike(i, m, ref f); var cs = M.St[m]; if (cs == Do.Throw && Th != null) { float a = M.Tm[m]; M.Tm[m] -= dt; if (a > 0 && M.Tm[m] <= 0 && ThE != null && ThE.Here) { if (Aimed(m, ThE, 5, .3f, false) is var j && j >= 0) { Loose(m, Th, j, ThE, false, 1, ThE.K.Sar && ThE.Pike && ThE.State == UState.Ok); M.Mag[m] = (short)Math.Max(0, M.Mag[m] - 1); } } else if (M.Tm[m] <= -.7f) M.Set(m, Do.Ready, t); continue; }
            if (!sh) continue;
            if (cs == Do.Aim) { busy = true; M.Tm[m] -= dt; if (M.Tm[m] <= 0) { if (_can && u.Tgt.Here) Shoot(i, m); else M.Set(m, Do.Ready, t); } continue; }
            if (cs == Do.Fire) { busy = true; M.Tm[m] -= dt; if (M.Tm[m] <= 0) { M.Set(m, Do.Reload, t); M.Tm[m] = 0; } continue; }
            if (M.Load[m] == 0) { busy = true; if (u.Engaged <= 0) { M.Tm[m] += dt * pace; if (M.Tm[m] >= rl * (.86f + .28f * M.Rnd[m])) { M.Load[m] = 1; if (cs == Do.Reload) M.Set(m, Do.Ready, t); } } continue; }
            if (!_can || !(ha ? cs != Do.Melee : (cs is Do.Ready or Do.Idle or Do.Kneel or Do.Guard) && M.V[m] < .3f && f.Mo == 0) || !Turn(i) || u.Volley && !_vol) continue; var r = B.Rng(m, Use.Fire, 1); if (!r.P(u.Volley ? .36754f : .02789f)) continue; bool all = u.Form is Form.Square or Form.Garrison;
            if (all || House >= 0) { float a = MathF.Atan2(u.Tgt.X - M.X[m], u.Tgt.Z - M.Z[m]); if (House >= 0 ? !Rooms.Looks(B.L, M, m, u.Tgt.X, u.Tgt.Z) : MathF.Abs(M0.Wrap(a - u.Dir - S[f.S].Ang)) > (Garr ? 1.2f : .85f)) continue; } M.Set(m, Do.Aim, t); M.Tm[m] = (u.Volley ? 1.0f : .75f) + r.F() * .45f; busy = true;
        }
        _busy = busy;
    }
    // 在敌队里随便看几个人，挑近的
    int Aimed(int m, Unit e, int tries, float jit, bool edge)
    {
        var M = B.M; var r = B.Rng(m, Use.Aim, 1); int b = -1; float bd = 1e9f; for (int q = 0; q < tries; q++) { int j = -1; for (int k = 0; k < 14 && j < 0; k++) { int c = e.O + r.I(e.N0); if (M.Alive[c] == 1 && M.Here(c)) j = c; } if (j < 0) for (int c = e.O; c < e.O + e.N0 && j < 0; c++) if (M.Alive[c] == 1 && M.Here(c)) j = c; if (j < 0) return -1; if (edge && (M0.Hyp(M.X[j] - U.X, M.Z[j] - U.Z) > K.Range + 6 || MathF.Abs(M0.Wrap(MathF.Atan2(M.X[j] - U.X, M.Z[j] - U.Z) - U.Dir)) > .85f)) continue; float d = M0.Hyp(M.X[j] - M.X[m], M.Z[j] - M.Z[m]) * (1 + jit * r.F()); if (d < bd) { bd = d; b = j; } } return b; // 只有一截在扇形里：只打那一截
    }
    void Shoot(int i, int m)
    {
        var M = B.M; var u = U; var e = u.Tgt; int j = e.Veh != null && e.N < 1 ? -1 : Aimed(m, e, u.Edge ? 14 : 4, .4f, u.Edge); if (j < 0) { M.Set(m, Do.Ready, B.T); return; } float da = M0.Wrap(MathF.Atan2(M.X[j] - M.X[m], M.Z[j] - M.Z[m]) - M.Dir[m]); if (!u.HorseArcher) M.Dir[m] = M0.Wrap(M.Dir[m] + Math.Clamp(da, -.09f, .09f));
        // 后几排的弓弩从前排头顶吊射；枪和前两排平着打，前头有自己人就等一等
        int rank = F[i].S < SN ? S[F[i].S].R : 0; bool form = u.Form is Form.Line or Form.Column, high = Bow && (form && rank >= 2 || Row(i) >= 1); float d = M0.Hyp(M.X[j] - M.X[m], M.Z[j] - M.Z[m]);
        if (!high && !Jav && u.Form != Form.Garrison && M.In[m] < 0)
        {
            var a = new Vector3(M.X[m], M.Y[m] + W.MuzzleY, M.Z[m]);
            var b = new Vector3(M.X[j], M.Y[j] + 1.1f, M.Z[j]);
            // 弓弩只看跟前有没有人，有就改成吊射。火枪按误伤的机会算（Phys.Risk）：前头隔着一队、贴着友军边上、和敌人搅在一起都不放，本队前两排不算
            if (!Gun ? !B.Phys.Clear(m, a, b) : B.Phys.Risk(m, Muzzle(m, W), new(M.X[j], M.Y[j] + AimHeight(j), M.Z[j]), W, W.Pa * P.PaK * (1 - .75f * M0.Clamp01(u.Sup / 100)), W.Sa * P.SaK, M.Mnt[j] == Mount.Foot ? 1.7f : 2.2f, mates: 0, back: 20).Bad)
            {
                if (Bow) high = true;
                else { M.Tm[m] = .4f; return; }
            }
        }
        float k = u.HorseArcher && u.Speed > 1 ? MathF.Max(.5f, W.WalkF > 0 ? W.WalkF : .72f) : 1; if (u.Volley) k *= 1.06f; if (_gc is 3 or 5 or 13) k *= .82f; if (!Loose(m, W, j, e, high, k)) { M.Set(m, Do.Ready, B.T); return; } if (W.Key == "bola" && e.Horse && e.Big == BigK.No && B.Rng(m, Use.Fire, 7).P(.6f * MathF.Exp(-d / 52) * (e.Form == Form.Skirm ? .42f : 1))) { if (_bolaE != e) { _bolaE = e; _bola = 0; } _bola++; } // 石球缠马腿，物理里没有
        M.Set(m, Do.Fire, B.T); M.Tm[m] = .6f; M.Load[m] = 0; M.ShotT[m] = u.ShotT = B.T; if (Jav) { _darts--; M.Mag[m] = (short)Math.Max(0, M.Mag[m] - 1); } else u.Ammo -= 1f / u.N0;
    }
    Vector3 Muzzle(int m, WeaponDef w)
    {
        var M = B.M; var (s, c) = MathF.SinCos(M.Dir[m]);
        float y = M.Sta[m] switch { Pose.Crouch => w.MuzzleY * .7f, Pose.Prone => .35f, _ => w.MuzzleY };
        return new(M.X[m] + s * w.MuzzleF, M.Y[m] + y, M.Z[m] + c * w.MuzzleF);
    }
    float AimHeight(int j) => B.M.Mnt[j] switch
    {
        Mount.Foot or Mount.Riding => B.M.Sta[j] switch { Pose.Prone => .2f, Pose.Crouch => .7f, _ => 1.1f },
        Mount.Elephant => 2f, _ => 1.5f
    };
    // 一发出手：按瞄准误差散开。k 是真正瞄准的机会要乘的数；wood 对面后排竖着长枪，三成标枪被枪杆拨落（物理里没有枪林）
    bool Loose(int m, WeaponDef w, int j, Unit e, bool high, float k, bool wood = false)
    {
        var M = B.M; var u = U; var r = B.Rng(m, Use.Fire, 2); var a = w.Ammo; var p = Muzzle(m, w); float up = AimHeight(j), dx = M.X[j] - p.X, dz = M.Z[j] - p.Z, er = 1 + w.Er * r.Gauss();
        if (dx * dx + dz * dz < .5f) return false; var q = new Vector3(p.X + dx * er, M.Y[j] + up, p.Z + dz * er); if (!B.Phys.Aim(a, p, q, new Vector3(M.Vx[j], 0, M.Vz[j]), high, out var v, out _)) { if (!high && Bow && B.Phys.Aim(a, p, q, default, true, out v, out _)) { } else return false; }
        float sup = M0.Clamp01(u.Sup / 100), pa = Math.Clamp(w.Pa * P.PaK * k * (Gun ? 1.1f : 1) * (1 - .75f * sup) * (1 - .35f * u.Fat) * (u.Morale < 40 ? .72f : 1), .02f, .97f), sa = w.Sa * P.SaK * (1 + .8f * sup) * (1 + .5f * u.Fat); bool ok = r.P(pa); float sg = ok ? sa : w.Su > 0 ? w.Su : .13f; sg = MathF.Sqrt(sg * sg + w.Sm * w.Sm); float L = v.Length(), h = MathF.Atan2(v.X, v.Z) + sg * r.Gauss(), el = MathF.Asin(Math.Clamp(v.Y / L, -1, 1)) + sg * r.Gauss() + (ok ? 0 : .05f); if (wood && r.P(.3f)) el -= .22f; el = Math.Clamp(el, -1.4f, 1.5f); var (se, ce) = MathF.SinCos(el); var (sh, ch) = MathF.SinCos(h); v = new Vector3(sh * ce, se, ch * ce) * L;
        u.Out.Shots.Add(new Shot { P = p, V = v, Ammo = (short)a.Id, Man = m, Un = u.Id, Tgt = e.Id, Fac = u.Fac, SkipVeh = -1, SkipBox = -1 }); u.Out.Evs.Add(new Ev { T = Gun && w == W ? EvT.Shot : w == Th || Jav ? EvT.Throw : EvT.Arrow, P = p, V = v, A = u.Id, B = m, C = a.Id, Fac = u.Fac }); return true;
    }
}
