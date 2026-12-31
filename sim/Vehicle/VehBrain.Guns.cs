using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 车上的武器：每件有自己的射界、自己挑目标；炮塔转过去、炮口抬到位、装好了、看得见才打。弹丸交给 Phys 飞，打中打不中看实际的弹道。
// 挑目标的打分、散布、装填时间照网页版；穿不穿得透、一发能放倒几个问物理。并行：只写自己这辆车
public sealed partial class VehBrain
{
    float _mslT = -9;                                                                      // 上次炮塔盯着导弹目标的时间：这时候炮不转

    // ---------- 弹种 ----------
    // 这发弹在 d 米外打穿那一面的把握，0..1
    float Prc(AmmoDef a, VehRec e, float d, int face) => a == null ? 0 : Math.Clamp((S.Pen(a, d) / (1.03f * e.Ty.Plate(face, a.Kind == Contact2.Jet)) - .82f) / .42f, 0, 1);
    float Best(int i, Unit e, float d, int face, out WeaponDef w)
    {
        var f = T.Fits[i]; var ap = f[Rd.Ap]; var ht = f[Rd.Ht]; w = ap ?? ht ?? f.Main; if (e.Veh == null) return 0; float a = Prc(ap?.Ammo, e.Veh, d, face), h = Prc(ht?.Ammo, e.Veh, d, face); if (ht != null && (ap == null || h > a + .04f)) { w = ht; a = h; } var he = f[Rd.He] ?? (ap == null && ht == null ? f.Main : null);
        if (he != null && a < .3f) { float q = Prc(he.Ammo, e.Veh, d, face); if (q > a || a <= 0 && he.Ammo.M > 2) { w = he; a = q; } } return a;            // 都打不穿：大口径榴弹还能震、能断履带
    }
    // 打人、打炮、打房子、打大象：霰弹、榴弹、实心弹哪种放倒的多用哪种
    WeaponDef Soft(int i, Unit e, float d, out float x)
    {
        var f = T.Fits[i]; WeaponDef b = null; x = 0; foreach (var r in SoftR) { var w = f[r]; if (w == null || r == Rd.Can && d > f.CanR) continue; float v = B.Phys.ExpectN(w, e, d) * (r is Rd.Ap or Rd.Ht && f[Rd.He] != null ? .6f : 1); if (b == null || v > x) { b = w; x = v; } } if (b == null) { b = f.Main; x = b == null ? 0 : B.Phys.ExpectN(b, e, d); } return b;
    }
    static readonly Rd[] SoftR = [Rd.He, Rd.Shell, Rd.Can, Rd.Shr, Rd.Ball, Rd.Ap, Rd.Ht];

    // ---------- 每刻 ----------
    public override void Act()
    {
        var r = R; if (r.Dead || r.Wp.Length == 0) return; float t = B.T; bool stun = r.Stun > 0, any = false; if (stun) r.Stun -= C.DT; bool cmd = r.Man(T.Cm, t) > 0, sky = Sky(); Unit tg = null; float td = 0;
        for (int i = 0; i < r.Wp.Length; i++)
        {
            var p = r.Wp[i]; p.Tm -= C.DT; float op = p.Ko || r.OutT >= 0 ? 0 : r.Man(T.SeatOf[i], t) * (1 - .45f * MathF.Min(1, U.Sup * .01f)); if (op <= 0) { p.Tgt = -1; p.Left = 0; continue; } if (stun || i >= T.Fits.Length) continue;
            var f = T.Fits[i]; if (f.Msl != null) { if (!T.AaMsl) Missile(i, op); if (p.Tgt >= 0) any = true; continue; } if (f.Main == null) continue; if (p.Left > 0) Salvo(i, p, op); if (sky && (i == AaGun || V.W[i].Tur != 0)) { p.Tgt = -1; continue; } if (p.Tgt < 0) Roof(i, op); if (V.W[i].Tur != 0 && t - _mslT < .25f) continue;
            if (V.W[i].Tie && i > 0) Coax(i, p, f, op); else One(i, p, f, op, cmd); if (p.Tgt >= 0) { any = true; if (tg == null || V.W[i].K == 'g') { tg = B.Units[p.Tgt]; td = M0.Hyp(tg.X - r.X, tg.Z - r.Z); } }
        }
        U.Tgt = tg; U.TgtD = td; U.CanFire = any; if (tg != null) U.Engaged = t;
    }

    // 武器的转轴在世界里的位置（装在炮塔上的跟着炮塔转）
    Vector3 Pivot(int i) => R.World(PivotL(i));
    Vector3 PivotL(int i) { var w = V.W[i]; var p = new Vector3(w.X, w.Y, w.Z); if (w.Tur == 0 || T.U.Length == 0) return p; int k = 0; for (int q = 1; q < T.U.Length; q++) if (T.U[q].W == i) k = q; var u = T.U[k]; if (u.W < 0) return p; float a = R.Tur[u.W] - V.W[u.W].A; return VehRec.Rot(p - new Vector3(u.X, 0, u.Z), -a) + new Vector3(u.X, 0, u.Z); }

    void One(int i, VehArm p, Fit f, float op, bool cmd)
    {
        var w = V.W[i]; bool gun = w.K == 'g', jam = w.Tur == 1 && R.Ring > 1, bomb = gun && U.Order.T == Ord.Bomb; float t = B.T, a = R.Dir; var pv = Pivot(i); int tk = B.Tick + U.Id * 3 + i * 7; if (p.Tgt >= 0 && Gone(B.Units[p.Tgt])) { p.Tgt = -1; p.Man = -1; }
        if (!bomb && (tk % (cmd ? 14 : 38) == 0 || p.Tgt < 0 && tk % (cmd ? 5 : 18) == 0)) Pick(i, p, pv, gun, jam);
        Vector3 to; Unit e = null; if (bomb)
        {
            var o = U.Order; to = new(o.X, B.L.Y(o.X, o.Z) + .3f, o.Z); float h = M0.Wrap(MathF.Atan2(o.X - pv.X, o.Z - pv.Z) - a - w.A); p.Tgt = -1; p.W = f[Rd.He] ?? f[Rd.Shell] ?? f.Main; if (MathF.Abs(h) > w.H || jam && MathF.Abs(M0.Wrap(h + w.A - R.Tur[i])) > .04f) { if (R.Way == null && !R.Immobile && R.StuckT <= 0) R.FDir = MathF.Atan2(o.X - pv.X, o.Z - pv.Z) - (jam ? R.Tur[i] : w.A * .9f); return; }
        }
        else { if (p.Tgt < 0) { p.Up = false; if (!jam) R.Tur[i] += Math.Clamp(M0.Wrap(w.A - R.Tur[i]), -.4f * C.DT, .4f * C.DT); R.El[i] = M0.Mix(R.El[i], 0, .05f); return; } e = B.Units[p.Tgt]; if (!Mark(p, e, gun, out to)) return; }
        float want = M0.Wrap(MathF.Atan2(to.X - pv.X, to.Z - pv.Z) - a), k = (w.Tur != 0 ? .7f : .5f) * (.6f + .4f * op) * C.DT; if (!jam) R.Tur[i] = M0.Wrap(R.Tur[i] + Math.Clamp(M0.Wrap(want - R.Tur[i]), -k, k)); if (w.Tur is 0 or 2 && w.H < 3.1f) R.Tur[i] = M0.Wrap(w.A + Math.Clamp(M0.Wrap(R.Tur[i] - w.A), -w.H, w.H));
        // 装填末段可提前抬炮口。上次被挡住则等足重试间隔，期间炮塔照常跟着目标转。
        if (p.Left > 0 || p.Tm > (p.BlkT > 0 ? 0 : .4f) || MathF.Abs(M0.Wrap(want - R.Tur[i])) > (gun ? .03f : .08f)) return; if (!U.Will && !bomb) return;
        float d = M0.Hyp(to.X - pv.X, to.Z - pv.Z); if (!bomb) p.W = e.Veh != null ? RoundV(i, e, d, pv) : Soft(i, e, d, out _); if (p.W == null || !Lay(i, p, pv, to, e, d)) return; if (p.Tm > 0) return; Shoot(i, p, f, e, to, d, op, bomb);
    }
    WeaponDef RoundV(int i, Unit e, float d, Vector3 pv) { Best(i, e, d, Vehicles.Face(e.Veh, pv.X, pv.Z), out var w); return w; }
    static bool Gone(Unit e) => !e.Here || e.RideIn >= 0 || e.Veh != null && e.Veh.Dead;

    // 瞄着哪一点：车瞄车身当中，看不见车身就瞄炮塔；人随便挑一个还站着的，榴弹打他脚下
    bool Mark(VehArm p, Unit e, bool gun, out Vector3 to)
    {
        if (e.Veh is { } v) { to = v.Pos + new Vector3(0, v.Hh, 0); return true; }
        var M = B.M; int j = p.Man; if (j < e.O || j >= e.O + e.N0 || !M.Here(j)) { p.Man = j = Any(e, p); if (j < 0) { to = default; p.Tgt = -1; return false; } } float h = M.Sta[j] == Pose.Prone ? .3f : M.Sta[j] == Pose.Crouch ? .7f : M.Mnt[j] == Mount.Foot ? 1.1f : 1.5f; to = new(M.Px[j], M.Py[j] + (gun && M.In[j] < 0 && (p.W?.Ammo.Burst ?? -1) >= 0 ? .15f : h), M.Pz[j]); return true;
    }
    int Any(Unit e, VehArm p) { var r = B.Rng(U.Id, Use.Aim, 40 + p.N % 32); var M = B.M; int s = r.I(e.N0); for (int k = 0; k < e.N0; k++) { int i = e.O + (s + k) % e.N0; if (M.Here(i)) return i; } return -1; }

    // ---------- 挑目标 ----------
    void Pick(int i, VehArm p, Vector3 pv, bool gun, bool jam)
    {
        var w = V.W[i]; float a = R.Dir, bs = -150, fs = 10, fd = 0; int b = -1; bool far = false; for (int c = 0; c < U.Near.Count; c++)
        {
            var (e, d, l) = U.Near[c]; if (d > w.R + 8) break; if (!l || d > w.R || Gone(e) || e.Cls == Cls.Air) continue; float h = M0.Wrap(MathF.Atan2(e.X - pv.X, e.Z - pv.Z) - a - w.A), wide = e.Hw / MathF.Max(8, d) * .5f; bool oa = jam ? MathF.Abs(M0.Wrap(h + w.A - R.Tur[i])) > .05f + wide : MathF.Abs(h) > w.H + wide; if (oa && !(gun && (jam || w.Tur == 0) && R.Way == null && !V.Whl)) continue;
            float g = 100 - d * .22f - (e.State == UState.Rout ? 60 : 0); if (e.Veh is { } v)
            {
                float q = Best(i, e, d, Vehicles.Face(v, pv.X, pv.Z), out _); if (gun) g += 40 + 150 * q; else if (q > .02f) g += 120 * q - 10; else if (v.Exposed > .1f || v.Ty.Arm[1] <= 9) g += 20 * v.Exposed; else continue;
            }
            else
            {
                Soft(i, e, d, out float x); if (gun) g += (e.Guns != null ? 70 : e.Cover > .6f ? 20 : 0) + MathF.Min(45, 14 * x); else g += (e.K.Cn > 0 ? e.K.Cn : 1) * 50 * MathF.Min(1, .3f + x * 6) - (e.Cover > .6f ? 25 : 0);
                if (d < 40) g += 40 - d; if ((e.K.FoeV || e.K.At) && d < 300) g += 25; if (gun && (e.K.At || e.Guns != null && !e.K.Mg && !e.K.Mo) && d < 600) g += 15;                    // 贴到跟前的、打得穿我们的先打
            }
            if (gun && Pals(e.X, e.Z, 7)) g -= 500; if (e.Id == p.Tgt) g += 25; if (U.Order.Target == e.Id && U.Order.T == Ord.Attack) g += 80; if (p.Up && e.Id == p.Tgt) g -= 60;
            if (oa) { if (g > fs) { fs = g; fd = h + (jam ? w.A : 0); far = true; } continue; } if (g > bs) { bs = g; b = e.Id; }
        }
        // 炮塔卡死、炮装在车身上：原地转车身去对
        if (far && bs <= -20 && i == T.Gun && !R.Immobile && R.StuckT <= 0 && U.Still > 1.5f) R.FDir = M0.Wrap(a + fd + (jam ? -R.Tur[i] : 0)); if (b != p.Tgt) { p.Tgt = b; p.Man = -1; p.Up = false; p.BlkT = 0; }
    }
    bool Pals(float x, float z, float r) { foreach (int i in B.Grid.Around(x, z, r)) { var u = B.Units[B.M.Un[i]]; if (!B.Foe(U, u) && (B.M.Px[i] - x) * (B.M.Px[i] - x) + (B.M.Pz[i] - z) * (B.M.Pz[i] - z) < r * r) return true; } return false; }

    // 算好射角，炮口慢慢抬过去；看不看得见、中间有没有自己人
    bool Lay(int i, VehArm p, Vector3 pv, Vector3 to, Unit e, float d)
    {
        var L = B.L; bool see = L.LosY(pv.X, pv.Z, pv.Y, to.X, to.Z, to.Y + (e == null ? .9f : .2f)); if (!see && e?.Veh is { } v) { to.Y = v.Y + v.Ty.Top - .35f; see = L.LosY(pv.X, pv.Z, pv.Y, to.X, to.Z, to.Y); } if (!see && e != null && e.Veh == null) see = L.LosY(pv.X, pv.Z, pv.Y, to.X, to.Z, to.Y + 1.1f);
        if (!see || e != null && Mates(pv, to, d)) { p.Tm = MathF.Max(p.Tm, .4f); p.Man = -1; p.Up = (p.BlkT += .4f) > 2; return false; }
        var vt = e == null ? default : e.Veh is { } q ? new Vector3((q.X - q.Px) / C.DT, 0, (q.Z - q.Pz) / C.DT) : p.Man >= 0 ? new Vector3(B.M.Vx[p.Man], 0, B.M.Vz[p.Man]) : default; if (!B.Phys.Aim(p.W.Ammo, pv, to, vt, false, out var o, out float tof)) { p.Tm = MathF.Max(p.Tm, 1); p.Up = true; return false; }
        float sp = o.Length(), el = MathF.Asin(Math.Clamp(o.Y / sp, -1, 1)) - (R.Pitch * MathF.Cos(R.Tur[i]) + R.Roll * MathF.Sin(R.Tur[i])), lo = -.2f, hi = V.W[i].K == 'g' ? .5f : .9f, go = Math.Clamp(el, lo, hi); R.El[i] += Math.Clamp(go - R.El[i], -.6f * C.DT, .6f * C.DT); p.V = o; p.Gap = C.Grav * tof / sp; p.Up = false; p.BlkT = 0;
        if (MathF.Abs(el - go) > .05f) { p.Up = true; p.Tm = MathF.Max(p.Tm, .5f); return false; } return MathF.Abs(R.El[i] - go) < .025f;                                                                 // 俯角不够：趴在反斜面上打不着下头
    }
    // 枪口前面有没有自己的车、挤成一片的自己人
    bool Mates(Vector3 a, Vector3 b, float d)
    {
        if (S.Ray(a, Vector3.Lerp(a, b, .97f), U.Id, out var h) && !B.Foe(U, B.Units[h.Un])) return true; float dx = (b.X - a.X) / d, dz = (b.Z - a.Z) / d; foreach (var u in B.Units)
        {
            if (u == U || !u.Here || u.RideIn >= 0 || u.Cls is Cls.Veh or Cls.Air || B.Foe(U, u)) continue; float x = u.X - a.X, z = u.Z - a.Z, w = x * dx + z * dz; if (w < 4 || w > d - 4) continue; float s = MathF.Abs(x * dz - z * dx), r = 2.5f; if (u.N > 30) { var (us, uc) = MathF.SinCos(u.Dir); r = u.Hw * MathF.Abs(uc * dz + us * dx) + u.Hd * MathF.Abs(us * dz - uc * dx); } if (s > r + .6f) continue; float y = a.Y + (b.Y - a.Y) * w / d; if (y < B.L.Y(u.X, u.Z) + (u.Horse || u.Big != BigK.No ? 2.8f : 1.9f)) return true;
        }
        return false;
    }

    // ---------- 开火 ----------
    void Shoot(int i, VehArm p, Fit f, Unit e, Vector3 to, float d, float op, bool bomb)
    {
        var w = V.W[i]; float t = B.T; bool mv = U.Speed > .3f, night = B.Setup.Night && V.Nv < 2, cmd = R.Man(T.Cm, t) > 0; var r = B.Rng(U.Id * 8 + i, Use.Fire); p.N++;
        if (w.K == 'g')
        {
            // 散布：表里的是老练炮手停着打的；手生、镜子碎了、没有车长、走着打、夜里没有夜视仪都放大；停着连打同一个目标越打越准
            int id = e?.Id ?? -2; p.Zn = p.Ze == id && !mv ? p.Zn + 1 : 0; p.Ze = id; float k = (1.5f - .5f * op) * (R.Opt > 0 ? 1.45f : 1) * (cmd ? 1 : 1.12f) * (V.Cw ? (mv ? Move[Math.Clamp(V.Stab, 0, 3)] : 1) * V.Fc * (night ? 1.3f : 1) : mv ? 2.58f : 1) * MathF.Max(.45f, 1 - .2f * p.Zn);
            int ld = T.Loader[i]; float lq = ld < 0 ? -1 : R.Man(ld, t); p.Tm = w.C * (.9f + .3f * r.F()) * (mv ? V.Stab > 1 ? 1.1f : 1.35f : 1) * (lq < 0 ? 1 : lq > 0 ? 1.35f - .35f * lq : 1.85f);
            p.Kp = 1; p.Ks = k; Bullet(i, p, e, ref r, true); R.ShotT[i] = U.ShotT = t; return;
        }
        // 机枪、机关炮：一个点射分几刻打完；打十四个点射换一次弹箱
        bool ac = V.Cw && w.Cn >= 20; float fq = ac ? Math.Clamp(.8f / V.Fc, .6f, 1.35f) * (night ? .75f : 1) : 1; p.Tm = w.C * (.85f + .4f * r.F()) / (.55f + .45f * op) + (p.N % 14 == 0 ? V.W2 || V.Cw ? 3.6f : 5 : 0); p.Kp = (mv ? ac ? V.Stab > 1 ? .8f : .4f : .6f : 1) * fq * (.5f + .5f * op); p.Ks = 1 / MathF.Sqrt(MathF.Max(.3f, fq)); p.Left = Math.Max(1, p.W.Per); Salvo(i, p, op);
    }
    static readonly float[] Move = [2.58f, 1.94f, 1.37f, 1.1f];                           // 走着打比停着散多少，按稳定器：没有、垂直、双向、双向加火控（.016 .012 .0085 .0068 ÷ .0062）
    // 点射剩下的几发：每秒十来发（口径大的慢），但总要在下一个点射之前打完
    void Salvo(int i, VehArm p, float op)
    {
        float rate = (p.W.Rpm > 0 ? p.W.Rpm / 60 : MathF.Max(V.W[i].Cn >= 20 ? 7 : 11, p.W.Per / (.6f * V.W[i].C))) * C.DT; var r = B.Rng(U.Id * 8 + i, Use.Fire, 9); int n = (int)rate + (r.P(rate - (int)rate) ? 1 : 0); if (n == 0) return; var e = p.Tgt >= 0 ? B.Units[p.Tgt] : null; for (; n > 0 && p.Left > 0; n--, p.Left--) Bullet(i, p, e, ref r, false); R.ShotT[i] = U.ShotT = B.T;
        if (p.Left == 0) p.Man = -1; // 一梭打完，下一梭在同一队里重新挑人。主炮有自己的瞄准点。
    }
    // 打出去一发：瞄准误差、枪炮本身的散布都是正态；没认真瞄的只是把枪口朝那边放平
    void Bullet(int i, VehArm p, Unit e, ref Rand r, bool gun)
    {
        var w = p.W; var v = p.V; float sp = v.Length(), h = M0.Hyp(v.X, v.Z), az, el; float pa = w.Pa * p.Kp; if (!gun && w.Rpm > 0 && e != null) pa = MathF.Max(pa, SquadBrain.MgMass * SquadBrain.Massed(e) * p.Kp); if (r.P(Math.Clamp(pa, .02f, 1))) { float s = MathF.Sqrt(w.Sa * w.Sa * p.Ks * p.Ks + w.Sm * w.Sm); az = s * r.Gauss(); el = s * r.Gauss() + w.Er * p.Ks * p.Gap * r.Gauss(); } else { float s = MathF.Max(w.Su, w.Sa); az = s * r.Gauss(); el = s * r.Gauss() + .05f; }   // 估距错了，差的是高低：误差 × 弹道下坠的角度
        float a = MathF.Atan2(v.X, v.Z) + az, b = MathF.Atan2(v.Y, h) + el, cb = MathF.Cos(b); var u = new Vector3(MathF.Sin(a) * cb, MathF.Sin(b), MathF.Cos(a) * cb); var q = Pivot(i) + u * (gun ? 1.7f : .9f); if (q.Y < B.L.Y(q.X, q.Z) + .1f) q.Y = B.L.Y(q.X, q.Z) + .1f;
        // 机枪连射也算重火力，负号只标类别，力度沿用弹药表。机关炮的穿甲弹和榴弹由物理判定。
        float sup = !gun && V.W[i].Cn < 20 && w.Ammo.Burst < 0 ? -w.Ammo.Sup * (w.Rpm > 0 ? SquadBrain.MgPress * w.Per0 / w.Per : 1) : 0;
        U.Out.Shots.Add(new Shot { P = q, V = u * sp, Ammo = (short)w.Ammo.Id, Man = -1, Un = U.Id, Tgt = e?.Id ?? -1, Fac = U.Fac, Sup = sup, SkipVeh = -1, SkipBox = -1 }); U.Out.Evs.Add(new Ev { T = gun ? EvT.Gun : EvT.Shot, P = q, V = u, A = U.Id, B = gun ? i : -1 - i, C = w.Ammo.Id, F = V.W[i].Cal, Fac = U.Fac });
    }

    // 同轴机枪、装在炮塔上的机枪：炮塔对着谁就扫谁
    void Coax(int i, VehArm p, Fit f, float op)
    {
        R.Tur[i] = R.Tur[0]; R.El[i] = R.El[0]; int id = R.Wp[0].Tgt; if (id != p.Tgt) { p.Tgt = id; p.Man = -1; } if (id < 0 || p.Left > 0 || p.Tm > 0 || !U.Will || U.Order.T == Ord.Bomb) return; var e = B.Units[id]; if (Gone(e)) { p.Tgt = -1; return; } var pv = Pivot(i); float d = M0.Hyp(e.X - pv.X, e.Z - pv.Z); if (d > V.W[i].R) return;
        if (MathF.Abs(M0.Wrap(MathF.Atan2(e.X - pv.X, e.Z - pv.Z) - R.Dir - R.Tur[0])) > .12f + e.Hw / MathF.Max(8, d) * .5f) return;
        // 同轴机关炮可选穿甲弹，不能只用默认的榴弹判断是否值得开火。
        p.W = e.Veh != null ? RoundV(i, e, d, pv) : Soft(i, e, d, out _);
        if (e.Veh is { } v && Prc(p.W.Ammo, v, d, Vehicles.Face(v, pv.X, pv.Z)) < .05f && v.Exposed < .2f) return;
        if (!Mark(p, e, false, out var to)) return; float dd = M0.Hyp(to.X - pv.X, to.Z - pv.Z), el = R.El[i]; bool ok = Lay(i, p, pv, to, e, dd); R.El[i] = el; if (!ok && p.Up) return; if (p.Tm > 0) return; Shoot(i, p, f, e, to, dd, op, false);
    }

    // 车载导弹：停稳了，炮塔转过去，炮够得着、打得穿就用炮。飞行由 Vehicles.Fly 管
    void Missile(int i, float op)
    {
        var w = V.W[i]; var p = R.Wp[i]; var m = T.Fits[i].Msl; var a = T.Fits[i].Main.Ammo; float t = B.T; if (p.Ammo <= 0 || !U.Will) return; if (p.Left > 0) { _mslT = t; if (t - p.BlkT > 25 || !S.Flying(U.Id, i)) p.Left = 0; else return; }
        if (U.Speed > (w.Still ? .25f : .6f)) return; var pv = Pivot(i); if ((B.Tick + U.Id) % 12 == 0)
        {
            int b = -1, g = T.Gun; float bs = 0; foreach (var (e, d, l) in U.Near) { if (!l || e.Veh == null || Gone(e) || d < m.R0 || d > MathF.Min(w.R, m.R1)) continue; int face = Vehicles.Face(e.Veh, R.X, R.Z); float q = Prc(a, e.Veh, d, face); if (q < .2f) continue; if (g >= 0 && !R.Wp[g].Ko && d < V.W[g].R * .8f && Best(g, e, d, face, out _) > .6f) continue; float s = 60 + q * 60 - d * .03f + (U.Order.Target == e.Id ? 90 : 0) + (e.Id == p.Tgt ? 20 : 0); if (s > bs) { bs = s; b = e.Id; } } p.Tgt = b;
        }
        if (p.Tgt < 0) return; var o = B.Units[p.Tgt]; if (Gone(o)) { p.Tgt = -1; return; } int lead = w.Tur != 0 && T.U.Length > 0 && T.U[0].W >= 0 ? T.U[0].W : i; float want = M0.Wrap(MathF.Atan2(o.X - pv.X, o.Z - pv.Z) - R.Dir); if (lead != i) _mslT = t; R.Tur[lead] = M0.Wrap(R.Tur[lead] + Math.Clamp(M0.Wrap(want - R.Tur[lead]), -.8f * C.DT, .8f * C.DT)); R.Tur[i] = R.Tur[lead];
        if (p.Tm > 0 || MathF.Abs(M0.Wrap(want - R.Tur[lead])) > .06f) return; var to = o.Veh.Pos + new Vector3(0, o.Veh.Hh, 0); float dd = M0.Hyp(to.X - pv.X, to.Z - pv.Z); if (!B.L.LosY(pv.X, pv.Z, pv.Y, to.X, to.Z, to.Y) || Mates(pv, to, dd)) { p.Tm = .5f; return; }
        var r = B.Rng(U.Id * 8 + i, Use.Fire); p.Tm = w.C * (.9f + .25f * r.F()); p.Ammo--; p.Left = 1; p.BlkT = t; float h = R.Dir + R.Tur[lead], el = .05f; var u = new Vector3(MathF.Sin(h) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(h) * MathF.Cos(el)); var q2 = pv + u * 1.2f; R.ShotT[i] = U.ShotT = t;
        U.Out.Shots.Add(new Shot { P = q2, V = u * a.V0, Ammo = (short)a.Id, Man = -1, Un = U.Id, Tgt = o.Id, Fac = U.Fac, SkipVeh = -1, SkipBox = -1 }); U.Out.Evs.Add(new Ev { T = EvT.Launch, P = q2, V = u, A = U.Id, B = -1, C = a.Id, F = m.Ca, Fac = U.Fac }); if (p.Ammo == 0) U.Out.Evs.Add(new Ev { T = EvT.Msg, S = U.Name + " 导弹打光了", A = U.Id, Fac = U.Fac, P = q2 });
    }
}
