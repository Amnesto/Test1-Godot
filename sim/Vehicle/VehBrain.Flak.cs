using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 车上的对空火力：防空车的炮和导弹，还有别的车顶上那挺高射机枪。并行阶段调用，只写自己这辆车
public sealed partial class VehBrain
{
    Fit _aa; int _aaQ; AirRec.Plane _sky; Unit _skyU; float _skTm = 1, _skRate, _skAcc, _skA, _skB; int _skN, _skLeft; public int Sams = -1; float _samT = -1; Aircraft _air;
    AirRec.Plane[] _roof; float[] _roofT;
    // 防空武器装在哪件武器上：跟着第一座炮塔转
    int AaGun => T.U.Length > 0 && T.U[0].W >= 0 ? T.U[0].W : 0;
    bool AaReady(int g) => !R.Wp[g].Ko && R.Stun <= 0 && R.Ring <= 1 && R.OutT < 0;
    // 车载防空弹不占对地武器槽。发射后仍由同一座炮塔、同一席位跟踪。
    internal bool CanGuideSam()
    {
        int g = AaGun;
        return !R.Dead && g < R.Wp.Length && AaReady(g) && R.Man(T.SeatOf[g], B.T) > 0;
    }

    // 天上有目标就转过去打。返回 true：主炮塔正忙着对空，先不管地面
    bool Sky()
    {
        if (_aaQ == 0) { _aa = B.Ph.VehAa(T.Key); _aaQ = _aa?.Main == null ? -1 : 1; _air = Aircraft.Of(B); } if (_aaQ < 0 || _air.All.Count == 0 || R.Wp.Length == 0) return false; int g = AaGun; float t = B.T; if (!AaReady(g)) return false; float op = R.Man(T.SeatOf[g], t) * (1 - .45f * MathF.Min(1, U.Sup * .01f)); if (op <= 0) return false;
        bool sam = _aa.Msl != null; var pv = sam ? R.World(new(0, T.Top + .4f, 0)) : Pivot(g); float r0 = sam ? _aa.Msl.R0 : 15, r1 = sam ? _aa.Msl.R1 : _aa.Main.Range * 1.15f; if (sam) { if (Sams < 0) Sams = _aa.Main.MagN; if (Sams == 0) { if (U.Speed > .4f) _samT = t + _aa.Main.Reload; else if (_samT < 0) _samT = t + _aa.Main.Reload; else if (t > _samT) { Sams = _aa.Main.MagN; _samT = -1; } if (Sams == 0) return false; } }
        if ((B.Tick + U.Id) % 12 == 0 || _sky is { On: false }) { _sky = _air.SkyTgt(U, pv, r0, r1, sam ? 420 : 345, _sky, out _skyU, false, -9, sam); if (_sky == null) _skLeft = 0; } var q = _sky; if (q == null) return false;
        Vector3 v; float tof; if (sam) { v = q.Pos - pv; tof = 0; } else if (!B.Phys.Aim(_aa.Main.Ammo, pv, q.Pos, q.Vel, false, out v, out tof)) return true; float want = M0.Wrap(MathF.Atan2(v.X, v.Z) - R.Dir), el = Math.Clamp(MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)), -.05f, sam ? 1.2f : 1.45f), k = (sam ? .9f : .75f + .75f * op) * C.DT, e = M0.Wrap(want - R.Tur[g]); R.Tur[g] = M0.Wrap(R.Tur[g] + Math.Clamp(e, -k, k)); R.El[g] += Math.Clamp(el - R.El[g], -k * .8f, k * .8f); for (int i = 0; i < V.W.Length; i++) if (i != g && V.W[i].Tie) { R.Tur[i] = R.Tur[g]; R.El[i] = R.El[g]; } U.Engaged = t;
        if (_skLeft > 0) { Spit(pv, q, g); return true; } _skTm -= C.DT; float d = Vector3.Distance(q.Pos, pv); if (_skTm > 0 || !U.Will || MathF.Abs(e) * MathF.Cos(el) > (sam ? .12f : .10f) || MathF.Abs(el - R.El[g]) > .10f || d > (sam ? r1 : _aa.Main.Range)) return true; var r = B.Rng(U.Id * 8 + g, Use.Fire, 41);
        if (sam)
        {
            if (U.Speed > .5f) return true; _skTm = _aa.Main.Cycle * r.R(.9f, 1.2f); Sams--; float h = R.Dir + R.Tur[g], ce = MathF.Cos(R.El[g] + .06f); var n = new Vector3(MathF.Sin(h) * ce, MathF.Sin(R.El[g] + .06f), MathF.Cos(h) * ce); var a = _aa.Main.Ammo; U.Out.Shots.Add(new Shot { P = pv + n * 1.4f, V = n * a.V0 * .4f, Ammo = (short)a.Id, Man = -1, Un = U.Id, Tgt = _skyU.Id, Fac = U.Fac, SkipVeh = -1, SkipBox = -1 }); U.Out.Evs.Add(new Ev { T = EvT.Launch, P = pv + n * 1.4f, V = n, A = U.Id, B = -1, C = a.Id, F = _aa.Msl.Ca > 0 ? _aa.Msl.Ca : 130, G = 1, Fac = U.Fac }); R.ShotT[g] = U.ShotT = t; return true;
        }
        _skN++; _skTm = _aa.Main.Cycle * r.R(.9f, 1.1f) / (.5f + .5f * op) + (_skN % Math.Max(4, _aa.Main.MagN) == 0 ? T.Loader[g] >= 0 && R.Man(T.Loader[g], t) > 0 ? 1.7f : 3.6f : 0); float s = Flak.Miss(q, pv, .010f, V.Cw ? .022f : .035f) * (U.Speed > .3f ? 1.7f : 1) * (1.4f - .4f * op); _skA = s * r.Gauss(); _skB = s * r.Gauss(); _skLeft = Math.Max(1, _aa.Main.Per); _skRate = _aa.Main.Per / MathF.Max(.1f, .6f * _aa.Main.Cycle); _skAcc = 1; Spit(pv, q, g); return true;
    }
    void Spit(Vector3 pv, AirRec.Plane q, int g)
    {
        var r = B.Rng(U.Id * 8 + g, Use.Fire, 42); _skAcc += _skRate * C.DT; for (; _skAcc >= 1 && _skLeft > 0; _skAcc--, _skLeft--) { var a = _aa[Rd.He] != null && _skLeft % 3 != 0 ? _aa[Rd.He].Ammo : _aa.Main.Ammo; if (!Up(a, pv, q, _skA, _skB, MathF.Max(.004f, _aa.Main.Sm), ref r, _skyU, g, a.Dc >= Flak.GunCal)) { _skLeft = 0; return; } } R.ShotT[g] = U.ShotT = B.T;
    }
    bool Up(AmmoDef a, Vector3 pv, AirRec.Plane q, float ea, float eb, float sig, ref Rand r, Unit e, int g, bool big)
    {
        if (!B.Phys.Aim(a, pv, q.Pos + new Vector3(0, q.A.Ty.Mid, 0) + q.Vel * (C.DT * .5f), q.Vel, false, out var v, out float tof)) return false; float sp = v.Length(), h = MathF.Atan2(v.X, v.Z) + ea + sig * r.Gauss(), el = MathF.Asin(Math.Clamp(v.Y / sp, -1, 1)) + eb + sig * r.Gauss(), c = MathF.Cos(el); var n = new Vector3(MathF.Sin(h) * c, MathF.Sin(el), MathF.Cos(h) * c); var p = pv + n * 1.5f;
        U.Out.Shots.Add(new Shot { P = p, V = n * sp, Ammo = (short)a.Id, Man = -1, Un = U.Id, Tgt = e.Id, Fac = U.Fac, Fuse = a.Burst >= 0 ? MathF.Max(1.5f, tof * 1.6f) : 0, SkipVeh = -1, SkipBox = -1 }); U.Out.Evs.Add(new Ev { T = big ? EvT.Gun : EvT.Shot, P = p, V = n, A = U.Id, B = big ? g : -1 - g, C = a.Id, F = a.DRef * 1000, Fac = U.Fac }); return true;
    }

    // 车顶机枪没有地面目标时朝低飞的飞机打一个点射
    void Roof(int i, float op)
    {
        if (_aaQ > 0 || _air == null || _air.All.Count == 0 || (B.Tick + U.Id * 3 + i * 5) % 10 != 0) return; var w = V.W[i]; if (w.K != 'm' || w.Y < 1 || w.Y < .8f * V.Hgt && w.Cn < 12) return; _roof ??= new AirRec.Plane[V.W.Length]; _roofT ??= new float[V.W.Length]; if (B.T < _roofT[i]) return; var r = B.Rng(U.Id * 8 + i, Use.Fire, 43); if (!r.P(.55f)) return; var pv = Pivot(i); var q = _air.SkyTgt(U, pv, 10, 560, 250, _roof[i], out var e); _roof[i] = q; if (q == null) return; float h = M0.Wrap(MathF.Atan2(q.X - pv.X, q.Z - pv.Z) - R.Dir); if (MathF.Abs(M0.Wrap(h - w.A)) > MathF.Max(w.H, w.Tur != 0 ? 0 : w.H)) return;
        var f = T.Fits[i]; if (f?.Main == null) return; _roofT[i] = B.T + 1.4f / (.5f + .5f * op); if (w.Tur != 1) R.Tur[i] = h; float s = Flak.Miss(q, pv, .015f, .05f) * (U.Speed > .3f ? 1.8f : 1), a = s * r.Gauss(), b = s * r.Gauss(); for (int k = 0; k < 6; k++) if (!Up(f.Main.Ammo, pv, q, a, b, .007f, ref r, e, i, false)) return; R.ShotT[i] = U.ShotT = B.T;
    }
}
