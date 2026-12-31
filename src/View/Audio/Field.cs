using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 战场上其他的声音：爆炸、命中、倒塌、白刃，和一直响着的脚步、马蹄、轮子、发动机、旋翼、火
public sealed partial class AudioPart
{
    struct Near(int n) { public readonly int[] Id = new int[n]; public readonly float[] D = new float[n]; public int N; public void Put(int i, float d) { int k = N; if (k == Id.Length) { if (d >= D[k - 1]) return; k--; } else N++; while (k > 0 && D[k - 1] > d) { Id[k] = Id[k - 1]; D[k] = D[k - 1]; k--; } Id[k] = i; D[k] = d; } }   // 最近的几个，从近到远
    Near _foot = new(3), _horse = new(3), _gunW = new(2), _mel = new(3), _idle = new(2), _drA = new(1), _drB = new(1), _veh = new(4), _pln = new(4), _hel = new(4), _load = new(3), _fires = new(4); readonly Vector3[] _mp = new Vector3[3]; readonly int[] _mn = new int[3];
    float[] _vph = [], _callT = [], _drT = [], _hot = [], _hotT = []; int[] _beat = [], _drK = [], _drH = []; Vector3[] _hotP = []; readonly List<int> _hotL = []; readonly List<(Vector3 p, float r, float end)> _flame = []; readonly (Vector3 p, float t)[] _down = new (Vector3, float)[40]; int _nDown;
    float _scan, _nPing, _nDirt, _nStone, _nCry, _nNeigh, _nBara, _nGroan, _nIdle, _nThud, _nFlesh, _mtok = 12, _lt; readonly Dictionary<int, bool> _gone = [];

    void PrepField() { _vph = new float[_n]; _callT = new float[_n]; _drT = new float[_n]; _beat = new int[_n]; _drK = new int[_n]; _drH = new int[_n]; Array.Fill(_callT, -99); Array.Fill(_beat, -1); Array.Fill(_drH, -1); Array.Fill(_drK, -1); var rnd = _s.Host.Battle.M.Rnd; for (int i = 0; i < _n; i++) _vph[i] = _u[i].O < rnd.Length ? rnd[_u[i].O] : 0; int h = _s.Land.Houses.Length; _hot = new float[h]; _hotT = new float[h]; _hotP = new Vector3[h]; _nGroan = 3; _nIdle = 3; }
    bool Wait(ref float t, float sec) { if (_now < t) return true; t = _now + sec; return false; }                                       // 限制频率

    // ---- 事件 ----
    public void On(in Ev e)
    {
        var P = Stage.G(e.P); var V = Stage.G(e.V); bool un = (uint)e.A < (uint)_n; int u = un ? e.A : -1; switch (e.T)
        {
            case EvT.Shot: ShotSnd(e); break;
            case EvT.Arrow: ShotSnd(e); break;
            case EvT.Gun: GunSnd(e); break;
            case EvT.Launch: LaunchSnd(e); break;
            case EvT.Throw: { var a = Ammo(e.C); if (a != null && a.Look is "javelin" or "pilum" or "stone" or "bola") ShotSnd(e); else if (e.S == "flame") { if (!Busy(_busy, e.B, 1.1f)) Play("flam", P, 1, 22, pri: true, un: u); } else if (D(P, u) < 40) Play("grunt", P, .20f, 8, 1, .2f, .1f, bus: Bus.Vox, un: u); break; }
            case EvT.Volley: if (un && D(P, u) < 150) Play("yell", P, .22f, 14, .92f, .1f, bus: Bus.Vox, un: u); break;                  // 军官喊口令
            case EvT.Impact: Impact(e, P, V); break;
            case EvT.Ricochet: { bool big = Mm(Ammo(e.C)) > 40; float d = D(P); if (big) { if (d < 400) Play("dirt", P, .6f, 20, 1.15f); } else if (d < 60 && !Wait(ref _nPing, .06f)) Play(e.A == 2 ? "zip" : "ping", P, .2f, 9, 1.15f, .3f); break; }
            case EvT.Splash: { bool big = Mm(Ammo(e.C)) > 26; if (big) Play("splash", P, .9f, 34, 1, .1f, pri: true); else if (D(P) < 50 && !Wait(ref _nDirt, .07f)) Play("splash", P, .12f, 8, 2.2f, .3f); break; }
            case EvT.HitMan: HitMan(e, P, u); break;
            case EvT.HitShield: if (D(P) < 75) { if (e.C < 0) Clash(P, .8f, false); else if (!Wait(ref _nThud, .03f)) Play(Ammo(e.C) is { Sticks: true } ? R() < .5f ? "thud" : "wood" : "wood", P, .24f, 9, 1.05f, .3f); } break;
            case EvT.Clash: if (un && e.B < 0) { if (!Wait(ref _nPing, .06f)) Play("steel", P, .4f, 12, .7f); } else Clash(P, 1, un && _u[u].Horse); break;
            case EvT.Fall: Die(e, P, u); break;
            case EvT.Boom: Boom(e, P); break;
            case EvT.Airburst: Airburst(P, Ammo(e.C)); break;
            case EvT.Fire: if (V.LengthSquared() > 4) { if (!un || !Busy(_gbusy, u * 8, 1.1f)) Play("flam", P, 1, 22, pri: true, un: u); } else if (_flame.Count < 32) _flame.Add((P, MathF.Max(1, e.F), _now + MathF.Max(2, e.G))); break;
            case EvT.FireOut: if (e.A >= 0 && e.A < _hot.Length) { _hot[e.A] = 0; _hotL.Remove(e.A); } else _flame.RemoveAll(f => f.p.DistanceTo(P) < f.r + 1); break;
            case EvT.Ignite: if (e.A >= 0 && e.A < _hot.Length) { if (_hot[e.A] <= 0) { _hotL.Add(e.A); Play("flam", P, .5f, 24, .6f); } _hot[e.A] = e.F; _hotT[e.A] = _s.T; _hotP[e.A] = P == Vector3.Zero ? House(e.A, 2) : P; } break;
            case EvT.WallHit: if (D(P) < 420 && !Wait(ref _nStone, .05f)) { bool w = Wood(e.A); Play(w ? "smash" : "stone", P, MathF.Min(1, .4f + e.F), 26, w ? 1.1f : 1, pri: true, wet: .45f); } break;
            case EvT.PanelFall: { var p = P == Vector3.Zero ? House(e.A, 2) : P; Play(Wood(e.A) ? "crack" : "stone", p, .7f, 26, Wood(e.A) ? 1.4f : .62f, wet: .5f); break; }
            case EvT.RoofFall: Play("crash", P == Vector3.Zero ? House(e.A, 3) : P, .8f, 34, 1.2f, pri: true, wet: .6f); break;
            case EvT.Raze: { var p = P == Vector3.Zero ? House(e.A, 2) : P; Play("crash", p, 1.5f, 60, .92f, pri: true, wet: .6f); Play("dirt", p, .8f, 34, .5f, t: .5f); if (Wood(e.A)) Play("crack", p, .8f, 34, .9f); break; }
            case EvT.Core: Play("stone", P == Vector3.Zero ? House(e.A, 1) : P, .9f, 34, .5f, pri: true, wet: .6f); break;
            case EvT.FortWall: case EvT.PillHit: if (!Wait(ref _nStone, .05f)) Play("stone", P, .9f, 34, e.T == EvT.PillHit ? .85f : .6f, pri: true, wet: .5f); break;
            case EvT.WallCut: Play("stone", P, .4f, 14, 1.2f); break;
            case EvT.Crater: break;                                              // 爆炸那一声已经响了
            case EvT.WireCut: Play("steel", P, .2f, 9, 1.7f); Play("steel", P, .16f, 9, 2.1f, t: .12f); break;
            case EvT.HullHit: Hull(e, P, false); break;
            case EvT.HullPen: Hull(e, P, true); break;
            case EvT.HullDead when e.G >= 0: Play("heb", P, .8f, 46, 1.1f, pri: true, wet: .55f, loud: 100); Play("clang", P, .8f, 34, .75f, t: .05f); Play("debr", P, .7f, 26, t: .3f); break;
            case EvT.TrackOff: Play("clang", P, .6f, 26, 1.35f); Play("debr", P, .4f, 18, 1.3f, t: .1f); break;
            case EvT.Cookoff: Play("heb", P, 1.4f, 70, .8f, pri: true, wet: .7f, loud: 150); Play("flam", P, 1.3f, 40, .8f, pri: true); Play("clang", P, 1, 36, .55f, t: 1.5f); Play("debr", P, 1, 34, t: 1.6f); break;   // 弹药殉爆：炮塔飞起来，过一秒半砸回地上
            case EvT.Bail: Play("clang", P, .16f, 10, 1.8f, un: u); Play("yell", P, .3f, 12, 1, .2f, .25f, bus: Bus.Vox, un: u); break;
            case EvT.AirHit: if (!Wait(ref _nPing, .06f)) Play(e.F > 19 ? "clang" : "ping", P, .5f, 40, 1.2f); break;
            case EvT.AirDead: Play("flkS", P, .9f, 70, .8f, pri: true, wet: .5f); Play("debr", P, .7f, 44, t: .1f); Play("whis", P, .55f, 60, .55f, t: .4f, pri: true); break;   // 打散架，尖叫着栽下去
            case EvT.Bomb: Play("clang", P, .10f, 30, 1.7f, un: u); break;       // 挂钩松开；落下来的哨音在 Passing 里
            case EvT.Flare: Play("tube", P, .35f, 22, 1.5f, t: 0); break;
            case EvT.Eject: Play("tube", P, .5f, 40, 1.7f); Play("rktS", P, .4f, 30, 1.6f); break;
            case EvT.Break: if (un) for (int i = 0; i < 4; i++) Play(i < 2 ? "cry" : "yell", At(u, 1.5f) + new Vector3(C() * 16, 0, C() * 16), .32f, 18, 1.05f, .25f, R() * 1.4f, bus: Bus.Vox, un: u); break;
            case EvT.Rally: if (un && !_u[u].K.Modern) Play(_u[u].Cls == Cls.Cav ? "trump" : "roll", At(u), .28f, 34, 1, .02f, bus: Bus.Mus, un: u, loud: 30); else if (un) Play("whst", At(u), .3f, 34, .95f, .04f, bus: Bus.Mus, un: u); break;
            case EvT.Charge: if (un) Call(u); break;
            case EvT.General: if (un) { Play("cry", P == Vector3.Zero ? At(u, 1.5f) : P, .4f, 18, .9f, bus: Bus.Vox, un: u); Play("neigh", P == Vector3.Zero ? At(u, 1.5f) : P, _u[u].Horse ? .34f : 0, 16, t: .2f, un: u); } break;
            case EvT.Capture: if (e.Fac < 8) Play(Yell(Nat(e.Fac)), P == Vector3.Zero ? _eye : P, .4f, 30, 1, .06f, .2f, bus: Bus.Vox, pri: true); break;
            case EvT.SideOut: Play("whst", _eye, .23f, 24, .72f, bus: Bus.Mus, pri: true); break;
            case EvT.Over: Victory(); break;
            case EvT.Horn: if (un) Horn(u); break;
            case EvT.Cheer: if (un) foreach (float t in Cheers) Play(Yell(_u[u].K.Nat), At(u, 1.5f), .5f, 28, 1, .06f, t + R() * .35f, bus: Bus.Vox, un: u); break;
            case EvT.Scream: if (!Wait(ref _nCry, .12f)) Play("cry", P, .35f, 12, 1, .16f, bus: Bus.Vox, un: u); break;
            case EvT.Neigh: if (!Wait(ref _nNeigh, .25f)) Play("neigh", P, .34f, 16, un: u); break;
            case EvT.Trumpet: if (!Wait(ref _nBara, .4f)) Play("bara", P == Vector3.Zero && un ? At(u, 3) : P, .62f, 30, pri: true, un: u); break;
            case EvT.Door: Play("wood", P, .8f, 18, .45f); Play("debr", P, .3f, 14, 1.5f, t: .04f); break;
            case EvT.Kick: if (D(P) < 110) { Play("wood", P, .75f, 14, .5f + R() * .1f, nd: true); if (R() < .35f) Play("grunt", P, .22f, 8, 1, .2f, .05f, bus: Bus.Vox, un: u); } break;
            case EvT.TreeFall: Play("crack", P, .9f, 40, 1, .1f); break;
            case EvT.Msg: case EvT.Chip: case EvT.None: break;                   // 只有文字
        }
    }
    static readonly float[] Cheers = [.3f, 2.2f];
    Vector3 House(int i, float h) { if ((uint)i >= (uint)_s.Land.Houses.Length) return _eye; var o = _s.Land.Houses[i]; return new(o.X, o.By + h, o.Z); } bool Wood(int i) => (uint)i < (uint)_s.Land.Houses.Length && _s.Land.Houses[i].Mat is { Wood: true };

    void Impact(in Ev e, Vector3 P, Vector3 V)
    {
        var a = Ammo(e.C); float mm = Mm(a), d = D(P); if (V.LengthSquared() < 1 || a == null) return;                                    // 滚停了
        if (a.Sticks) { if (d < 60 && !Wait(ref _nThud, .035f)) Play(e.A is 3 or 4 ? "wood" : "thud", P, .22f, 9, 1.1f, .3f); return; }
        if (mm > 40 && a.Burst < 0) { bool wall = e.A is 3 or 6, w = e.A == 4; if (wall) { if (d < 420 && !Wait(ref _nStone, .05f)) Play("stone", P, MathF.Min(1, .45f + .1f * MathF.Sqrt(MathF.Max(0, e.F) / 500)), 26, pri: true, wet: .45f); } else { Play("dirt", P, .75f, 20, w ? 1.3f : 1); if (w) Play("wood", P, .5f, 20, .55f); } return; }
        if (e.A == 8 || d > 90 || Wait(ref _nDirt, .07f)) return; if (mm >= 12) { Play("dirt", P, .26f, 14, 1.9f, nd: true); Play("zip", P, .2f, 12, nd: true); return; }
        if (e.A == 3) Play("stone", P, .10f, 9, 1.9f, .3f); else if (e.A == 4) Play("wood", P, .14f, 9, 1.3f, .3f); else if (e.A == 5) Play("ping", P, .2f, 9, 1, .3f); if (d < 42) { Play("zip", P, .24f, 9, nd: true); if (R() < .35f) Play("dirt", P, .10f, 8, 2.1f, nd: true); }
    }
    void HitMan(in Ev e, Vector3 P, int u)
    {
        float d = D(P); if (d > 75) return; if (e.C >= 0) { if (!Wait(ref _nFlesh, .03f)) Play(Ammo(e.C) is { Sticks: true } ? "thud" : "flesh", P, .26f, 9); if (e.B >= 0 && u >= 0 && R() < .3f && _u[u].Horse && !Wait(ref _nNeigh, .25f)) Play("neigh", P, .34f, 16); return; }
        bool cav = u >= 0 && _u[u].Horse; if (_mtok < 1) return; _mtok--; Play(cav ? "sabre" : R() < .6f ? "wood" : "steel", P, .26f, 9, nd: true); if (R() < .5f) Play("flesh", P, .24f, 8, t: .02f, nd: true); if (R() < .4f) Play(R() < .8f ? "grunt" : "yell", P, .24f, 9, 1, .2f, nd: true, bus: Bus.Vox);
    }
    void Clash(Vector3 P, float g, bool cav) { if (D(P) > 75 || _mtok < 1) return; _mtok--; Play(cav ? "sabre" : "steel", P, .30f * g, 10, nd: true); Play("wood", P, .24f * g, 9, nd: true); }
    void Die(in Ev e, Vector3 P, int u)
    {
        float d = D(P); if (d > 130) return; var U = u >= 0 ? _u[u] : null; bool pri = d < 25; if (U != null && U.Big == BigK.Elephant) { Play("bara", P, .62f, 30, t: .1f, pri: true); Play("bigfall", P, 1, 22, t: 1.7f, pri: true); return; }
        if (d > 75) return; if (U is { Horse: true }) { if (!Wait(ref _nNeigh, .25f)) Play("neigh", P, .34f, 16, t: .12f); Play("horseF", P, .6f, 12, t: .95f); } else if (d < 40) Play("body", P, .42f, 9, t: .9f, pri: pri);
        if (R() < (d < 30 ? .55f : .3f) && !Wait(ref _nCry, .12f)) Play("cry", P, .30f, 11, 1, .16f, .05f + R() * .12f, bus: Bus.Vox); _down[_nDown++ % 40] = (P, _s.T);
    }

    // 爆炸。w 是 TNT 公斤数：大的低沉、传得远，后面跟着碎土落地
    void Boom(in Ev e, Vector3 P)
    {
        var a = Ammo(e.A); int bi = a is { Burst: >= 0 } ? a.Burst : e.B; var b = (uint)bi < (uint)_db.Bursts.Length ? _db.Bursts[bi] : null; float w = e.F > 0 ? e.F : b?.W ?? 1, d = D(P); _last = _now;
        if (b is { Fire: > 1 }) { Play("heb", P, .8f, 50, .7f, pri: true, loud: 150); Play("flam", P, 1.5f, 44, .55f, pri: true); Play("flam", P, 1.1f, 40, .7f, t: .4f); return; }                                                          // 凝固汽油：轰的一片火
        if (e.C == 3) { Play("splash", P, MathF.Min(1.6f, .6f + .4f * MathF.Cbrt(w)), 40, Cl(1.1f - .1f * MathF.Cbrt(w), .6f, 1), pri: true); Play("heb", P, MathF.Min(1.2f, .35f + .3f * MathF.Cbrt(w)), 44, .7f, f: 2500, pri: true, loud: 150); return; }
        if (e.C == 1 && P.Y - _s.Ground.Y(P.X, P.Z) > 20) { Play("flkS", P, MathF.Min(1.3f, .7f + .15f * w), 70, .9f + R() * .2f, wet: .5f, pri: true, loud: 100); return; }                                                                                  // 高炮弹在天上炸
        float L = MathF.Cbrt(w), r = Cl(1.32f - .115f * MathF.Log2(MathF.Max(.05f, w)), .58f, 1.5f);
        if (b is { Set: 1 } && w > .045f && a is not { Look: "grenade" or "stick" }) { Play("shell", P, MathF.Min(1.5f, .9f + .6f * w), 34 + 14 * w, Cl(1.05f - .2f * w, .7f, 1.1f), pri: true, wet: .5f, loud: 120); if (d < 60) Play("dirt", P, .6f, 18, t: .1f); }                             // 黑火药的开花弹：闷炸，碎片四溅
        else if (w < 1.2f) { Play("gren", P, Cl(.75f + .25f * w, .5f, 1), 26 + 14 * w, w < .3f ? 1 : .86f, pri: true, wet: .55f, loud: 120); if (d > 140) Play("shell", P, .5f + .4f * w, 34, .9f, wet: .5f, loud: 120); if (d < 45) Play("dirt", P, .4f, 14, t: .12f); }
        else { Play("heb", P, MathF.Min(2.1f, .62f + .42f * L), 44 + 9 * L, Cl(r, .58f, 1.35f), pri: true, wet: .55f, loud: 150); if (d > 150) Play("canF", P, MathF.Min(1.4f, .4f + .28f * L), 60, r * 1.1f, pri: true, wet: .5f, loud: 150); if (d < 120) Play("dirt", P, MathF.Min(1, .35f + .2f * L), 26, .75f, t: .25f); }
        if (e.C == 2 && d < 200) { Play("smash", P, .7f, 24, .8f, t: .03f); Play("debr", P, .5f, 22, 1.1f, t: .15f); }                                                                                                                      // 屋里炸：玻璃、木器一起飞
    }
    void Airburst(Vector3 P, AmmoDef a) { _last = _now; bool black = a is { Smoke: true }; Play("shell", P, .9f, 36, black ? 1.3f : 1.48f, pri: true, wet: .5f, loud: 120); if (D(P) < 80) for (int i = 0; i < 3; i++) Play("zip", P + new Vector3(C() * 10, -P.Y + _s.Ground.Y(P.X, P.Z) + 1, C() * 10), .2f, 9, t: .05f + i * .06f, nd: true); }
    void Hull(in Ev e, Vector3 P, bool pen)
    {
        float mm = e.F > 0 ? e.F : 8; if (mm < 19) { if (D(P) < 180 && !Wait(ref _nPing, .06f)) { Play("ping", P, mm > 11 ? .5f : .34f, 12, mm > 11 ? .85f : 1, .3f); if (pen) Play("clang", P, .25f, 14, 1.8f); } return; }
        float g = Cl(mm / 60, .45f, 1); Play("clang", P, (pen ? 1.05f : .75f) * g, 30, (pen ? .82f : 1.15f) * Cl(1.35f - mm * .004f, .8f, 1.3f), pri: true, loud: 80); if (pen) Play("shell", P, .7f * g, 26, 1.2f);
    }

    // ---- 每 0.4 秒挑一次最近的 ----
    void Scan()
    {
        _foot.N = _horse.N = _gunW.N = _mel.N = _idle.N = _drA.N = _drB.N = _load.N = _veh.N = _pln.N = _hel.N = 0; var U = _s.B.U; for (int i = 0; i < _n; i++)
        {
            ref var b = ref U[i]; if (b.State is UState.Gone or UState.Wait || b.N <= 0) continue; var k = _u[i]; float d = D(At(i), i); if (_ear[i] > 0 && _ear[i] > 400) continue; bool ok = b.N > 2;
            if (k.Cls == Cls.Inf && ok) { if (b.Speed > .4f && d < 150) _foot.Put(i, d); if (d < 420 && b.Speed > .5f && b.State == UState.Ok && !k.K.Modern && !k.K.NoFlag && b.Form is Form.Line or Form.Column) { if (Mine(i)) _drA.Put(i, d); else _drB.Put(i, d); } if (d < 60) _load.Put(i, d); }
            else if (k.Cls is Cls.Cav or Cls.Gen && (k.Horse || k.Big != BigK.No)) { if (b.Speed > .6f && d < 330) _horse.Put(i, d); else if (b.Speed < 1 && d < 60 && ok) _idle.Put(i, d); }
            else if (k.Cls == Cls.Art) { if (b.GunN > 0 && b.Speed > .3f && d < 140 && !k.K.Mg && !k.K.Mo) _gunW.Put(i, d); if (d < 60) _load.Put(i, d); }
            if (b.Engaged && d < 240 && ok) _mel.Put(i, d);
        }
        for (int m = 0; m < _mel.N; m++) { int u = _mel.Id[m], n = 0; float x = 0, z = 0; for (int i = _u[u].O; i < _u[u].O + _u[u].N0; i++) if (_s.B.Alive[i] != 0 && _s.B.St[i] == Do.Melee) { n++; x += _s.B.X[i]; z += _s.B.Z[i]; } _mn[m] = n; if (n > 0) _mp[m] = Ground(x / n, z / n, 1.4f); }
        for (int i = 0; i < _s.B.Vehs.Count; i++) { var v = _s.B.Vehs[i]; if (v.Dead) continue; var p = new Vector3(v.X, v.Y + 1, v.Z); float d = D(p, v.Un); if (d < 520) _veh.Put(i, d); }
        for (int i = 0; i < _s.B.Planes.Count; i++) { var p = _s.B.Planes[i]; if (p.Gone || !_s.Db.Air.TryGetValue(p.Key, out var a)) continue; float d = D(new Vector3(p.X, p.Y, p.Z)); if (a.Hel) { if (p.Rotor > .2f) _hel.Put(i, d); } else if (p.V > 2) _pln.Put(i, d); }
    }
    // 队列踩点、装填时的零碎声响：对准动作发生的时刻
    void Marks()
    {
        if (_now >= _scan) { _scan = _now + .4f; Scan(); } _mtok = MathF.Min(12, _mtok + _dt * 40); float g = Cl(_s.T - _lt, 0, .2f); _lt = _s.T; for (int j = 0; j < 2; j++) { ref var r = ref j == 0 ? ref _drA : ref _drB; for (int q = 0; q < r.N; q++) if (!Has(_foot, r.Id[q])) Step(r.Id[q], g); } for (int j = 0; j < _foot.N; j++) Step(_foot.Id[j], g);
        for (int j = 0; j < _foot.N; j++)
        {
            int u = _foot.Id[j]; ref var b = ref _s.B.U[u]; if (b.N <= 0) continue; float n = MathF.Sqrt(MathF.Min(b.N, 120) / 60f); bool loose = _u[u].K.Modern || b.Form == Form.Skirm; if (b.Speed > 2.35f || loose || b.State == UState.Rout) { if (b.Speed > .4f) Loop(Key('r', u), "runL", At(u, .2f), (loose ? .45f : .95f) * n, Cl(b.Speed / 3.45f, .62f, 1.2f), 9, un: u); }
            else { int k = (int)(_vph[u] * 2); if (_beat[u] != k) { if (_beat[u] >= 0) Play("tramp", At(u, .2f), .62f * n, 9, k > 0 ? 1 : .93f, .06f, nd: true, un: u); _beat[u] = k; } }
        }
        if (g > 0) for (int j = 0; j < _load.N; j++) Cues(_load.Id[j], g);
    }
    static bool Has(in Near n, int id) { for (int i = 0; i < n.N; i++) if (n.Id[i] == id) return true; return false; }
    // 和画面同一条公式推算这一队的步点
    void Step(int u, float g) { float v = _s.B.U[u].Speed; if (v <= .1f) return; float V = 1.4f, T = 1.05f; if (Assets.Anims.TryGetValue(_u[u].K.Set ?? "inf", out var A) && A.Clips.TryGetValue(v > 1.25f ? "march" : "step", out var c) && c.T > 0 && c.V > 0) { V = c.V; T = c.T; } float p = _vph[u] + g * Cl(v / V, .5f, 1.5f) / T; _vph[u] = p - MathF.Floor(p); }

    // 装填：[动作里的秒数, 哪种声响]，按这个兵装了几成推算到了哪一步
    static readonly (float t, byte c)[] CMus = [(3.6f, 0), (4.4f, 1), (5.5f, 2), (6.8f, 3), (8.4f, 4), (8.82f, 4), (9.24f, 4), (9.5f, 2), (10.9f, 3), (12.1f, 5)], CRif = [(.7f, 6), (3.5f, 6)], CBow = [(1.75f, 7), (3.65f, 8)], CGun = [(3, 9), (4.2f, 9), (6.5f, 10), (8, 11), (8.5f, 11), (9.4f, 9)], CBl = [(4, 6), (6.5f, 10), (9.5f, 6)];
    void Cues(int u, float g)
    {
        var U = _u[u]; var K = U.K; if (_ear[u] > 0) return; var B = _s.B; float T = _s.T; if (U.Cls == Cls.Art) { if (K.Modern || K.Mg) return; ref var b = ref B.U[u]; var L = K.Bl ? CBl : CGun; float q = 12 / MathF.Max(6, K.Reload); for (int i = b.GunO; i < b.GunO + b.GunN && i < B.Guns.Count; i++) { var G = B.Guns[i]; if (G.Dead || G.Moving || G.T0 < 0) continue; float a = (T - G.T0) * q, a0 = a - g * q; foreach (var (t, c) in L) if (a0 < t && a >= t) Say(c, new Vector3(G.X, G.Y + 1, G.Z)); } return; }
        for (int i = U.O; i < U.O + U.N0; i++)
        {
            if (B.Alive[i] != 1) continue; var st = B.St[i]; if (st is not (Do.Reload or Do.Aim)) continue; float x = B.X[i] - _eye.X, z = B.Z[i] - _eye.Z; if (x * x + z * z > 900) continue; int w = B.Arm[i]; if ((uint)w >= (uint)_wg.Length || _wg[w] == null) continue; var gs = _wg[w]; var P = new Vector3(B.X[i], B.Y[i] + 1.2f, B.Z[i]); float a = T - B.T0[i], a0 = a - g;
            if (st == Do.Aim) { if (gs.T is Gt.Bow ? a0 < .3f && a >= .3f : a0 < .24f && a >= .24f) Say(gs.T is Gt.Bow ? (byte)12 : (byte)8, P); continue; }
            if (K.Modern) continue; float need = MathF.Max(2, _db.Weapons[w].Reload); var L = gs.T == Gt.Bow ? K.Bolt ? CBow : null : gs.T == Gt.Mus ? gs.N == "mus" ? CMus : CRif : gs.T == Gt.Rif ? CRif : null; if (L == null) continue; float k = (L == CMus ? 13 : 4.2f) / need; foreach (var (t, c) in L) if (a0 * k < t && a * k >= t) Say(c, P);
        }
    }
    float _nCue;
    void Say(byte c, Vector3 p)
    {
        if (Wait(ref _nCue, .012f)) return; float t = R() * .03f; void S(string k, float g, float r, float f) => Play(k, p, g, f, r, .14f, t, .6f, nd: true); switch (c)
        {
            case 0: S("steel", .05f, 2.1f, 6); break; case 1: S("wood", .12f, .7f, 6); break; case 2: S("rodU", .10f, 1, 6); break; case 3: S("rodD", .09f, 1, 6); break; case 4: S("rodD", .07f, 1.5f, 6); S("wood", .10f, 1.5f, 6); break; case 5: S("wood", .13f, .9f, 6); break; case 6: S("steel", .11f, 1.25f, 7); S("wood", .05f, 1.6f, 6); break;
            case 7: S("wood", .07f, 1.9f, 6); S("steel", .03f, .8f, 6); break; case 8: S("steel", .10f, 1.7f, 6); break; case 9: S("rodD", .08f, .5f, 8); break; case 10: S("wood", .16f, .8f, 8); break; case 11: S("wood", .30f, .5f, 9); break; case 12: S("wood", .05f, .45f, 6); break;
        }
    }

    // ---- 一直响着的 ----
    void Loops()
    {
        var B = _s.B; for (int j = 0; j < _horse.N; j++)
        {
            int u = _horse.Id[j]; ref var b = ref B.U[u]; float v = b.Speed; if (b.N <= 0 || v < .4f) continue; var U = _u[u]; var P = At(u, .4f); if (U.Big == BigK.Elephant) { Loop(Key('h', u), "elwalk", P, 1.25f * MathF.Sqrt(b.N / 8f), Cl(.7f + v * .2f, .8f, 1.6f), 24, un: u); continue; } if (U.Big != BigK.No) Loop(Key('w', u), "wheels", P, .85f * MathF.Sqrt(b.N / 10f), Cl(v / 4, .6f, 1.7f), 20, un: u);
            bool ga = v > 4.7f, tr = v > 2.2f; Loop(Key('h', u), ga ? "gallop" : tr ? "trot" : "walk", P, (ga ? 1.7f : tr ? 1.05f : .5f) * MathF.Sqrt(MathF.Min(U.Big != BigK.No ? b.N * 3 : b.N, 110) / 50f), ga ? Cl(.72f + v * .03f, .84f, 1.1f) : tr ? Cl(v / 3.6f, .8f, 1.2f) : Cl(v / 1.5f, .7f, 1.25f), 20, un: u);
        }
        for (int j = 0; j < _gunW.N; j++)
        {
            int u = _gunW.Id[j]; ref var b = ref B.U[u]; float v = b.Speed; if (b.N <= 0 || v < .25f) continue; var P = At(u, .6f); bool tow = b.GunO < B.Guns.Count && B.Guns[b.GunO].Limbered; if (_u[u].K.Gen >= Gen.Ww2 && tow) { Loop(Key('g', u), "car", P, .6f, .8f + .35f * MathF.Min(1, v / 6), 22, un: u); continue; }   // 卡车牵引
            Loop(Key('g', u), "wheels", P, tow ? .75f : .5f, Cl(v / (tow ? 2.6f : 1.25f), .6f, 1.7f), tow ? 16 : 10, un: u); if (tow) { bool ga = v > 4.7f, tr = v > 2.3f; Loop(Key('n', u), ga ? "gallop" : tr ? "trot" : "walk", P, (ga ? 1 : tr ? .7f : .42f) * MathF.Sqrt(MathF.Min(b.GunN * 6, 40) / 30f), ga ? .84f : tr ? Cl(v / 3.6f, .75f, 1.15f) : Cl(v / 1.5f, .7f, 1.2f), 18, un: u); }
        }
        for (int j = 0; j < _mel.N; j++) if (_mn[j] > 1) Loop(Key('m', _mel.Id[j]), "brawl", _mp[j], .95f * MathF.Sqrt(MathF.Min(_mn[j], 60) / 22f), 1, 13, Bus.Vox, _mel.Id[j]);
        // 战车：发动机一直响着，走起来履带哗啦
        for (int j = 0; j < _veh.N; j++) { int i = _veh.Id[j]; if (i >= B.Vehs.Count) continue; var v = B.Vehs[i]; if (v.Dead || !_s.Db.Veh.TryGetValue(v.Key ?? "", out var D0)) continue; var P = new Vector3(v.X, v.Y + 1, v.Z); float sp = MathF.Abs(v.Sp), m = MathF.Min(1, sp / 1.2f); bool w = D0.Whl || D0.Ht; Loop(Key('e', v.Un), w ? "car" : D0.W2 || D0.Cw ? "tank2" : "tank", P, (w ? .55f : .75f) * (.5f + .5f * m), (w ? .62f : .72f) + .42f * m, w ? 20 : 32, un: v.Un, loud: 25); if (m > .1f && !D0.Whl) Loop(Key('t', v.Un), "trk", P, (D0.Ht ? .4f : .8f) * m, Cl(.55f + .5f * sp / 2, .6f, 1.5f), 24, un: v.Un, loud: 20); }
        // 飞机擦头顶过去，调门往下掉
        for (int j = 0; j < _pln.N + _hel.N; j++)
        {
            bool hel = j >= _pln.N; int i = hel ? _hel.Id[j - _pln.N] : _pln.Id[j]; if (i >= B.Planes.Count) continue; var p = B.Planes[i]; if (p.Gone || !_s.Db.Air.TryGetValue(p.Key, out var A)) continue; var q = i < _s.A.Planes.Count ? _s.A.Planes[i] : p; var P = new Vector3(q.X + (p.X - q.X) * _s.Al, q.Y + (p.Y - q.Y) * _s.Al, q.Z + (p.Z - q.Z) * _s.Al); float cp = MathF.Cos(p.P); var V = new Vector3(MathF.Sin(p.H) * cp, MathF.Sin(p.P), MathF.Cos(p.H) * cp) * p.V; float vr = (P - _eye).Dot(V) / (D(P) + 1); bool hit = p.Dead || p.Burning;
            if (hel) { float r = p.Rotor, dp = Cl(1 / (1 + vr / 330), .88f, 1.14f); Loop(Key('p', i), Rot(p.Key), P, (p.Y - _s.Ground.Y(p.X, p.Z) < 2 ? .75f : 1.05f) * (.35f + .65f * r) * (A.Big ? 1.25f : 1), (.55f + .45f * r) * dp * (hit ? .85f : 1), 54, loud: 60); }
            else { float dp = Cl(1 / (1 + vr / 320), .8f, 1.25f); Loop(Key('p', i), A.Jet ? "jet" : "aero", P, (A.Hv ? 1.5f : A.Big ? 1.15f : .9f) * (hit ? .7f : 1), (A.Hv ? .52f : A.Big ? .62f : A.Bm ? .8f : 1) * dp * (hit ? 1.2f : 1 - p.P * .25f), 52, loud: 60); if (p.Key == "stu" && p.P < -.6f && !hit && !Busy(_gbusy, p.Un * 8 + 7 - (p.I & 3), 4.4f)) Play("siren", P, .95f, 85, 1, .04f, pri: true, wet: .4f); }
            if (p.Dead) { int key = p.Un * 64 + p.I; bool dn = p.Y - _s.Ground.Y(p.X, p.Z) < 2.5f; if (dn && !_gone.GetValueOrDefault(key)) { Play("debr", P, 1.2f, 44, pri: true); Play("crash", P, .5f, 34, 1.4f); Play("heb", P, 1, 50, .9f, pri: true); } _gone[key] = dn; }   // 摔在地上
        }
        // 大火
        _fires.N = 0; for (int k = _hotL.Count - 1; k >= 0; k--) { int h = _hotL[k]; if (_s.T - _hotT[h] > 2.5f || _hot[h] >= 1.9f || _s.T < _hotT[h] - 1) { _hot[h] = 0; _hotL.RemoveAt(k); } else _fires.Put(h, D(_hotP[h])); } for (int k = _flame.Count - 1; k >= 0; k--) if (_now > _flame[k].end) _flame.RemoveAt(k); for (int k = 0; k < _flame.Count; k++) _fires.Put(100000 + k, D(_flame[k].p) + 6);
        for (int k = 0; k < B.Vehs.Count; k++) if (B.Vehs[k].Burning) _fires.Put(200000 + k, D(new Vector3(B.Vehs[k].X, B.Vehs[k].Y + 1, B.Vehs[k].Z)) + 4);
        for (int j = 0; j < _fires.N; j++) { int h = _fires.Id[j]; if (h < 100000) Loop(Key('f', h), "fire", _hotP[h], 1.1f * MathF.Min(1, .3f + _hot[h]), .95f, 22); else if (h < 200000) { var f = _flame[h - 100000]; Loop(Key('f', 100000 + (int)(f.p.X * 7) * 4096 + (int)(f.p.Z * 7)), "fire", f.p, MathF.Min(1, .35f + .12f * f.r), 1.05f, 18); } else { var v = B.Vehs[h - 200000]; Loop(Key('f', h), "fire", new Vector3(v.X, v.Y + 1, v.Z), .8f, 1, 20); } }
        // 闲着的马打响鼻；躺在地上的人呻吟
        if (_idle.N > 0 && _now >= _nIdle) { _nIdle = _now + 2.5f + R() * 6; int u = _idle.Id[(int)(R() * _idle.N)]; var P = At(u, 1.6f) + new Vector3(C() * 20, 0, C() * 8); if (_u[u].Big == BigK.Elephant) Play(R() < .7f ? "gruff" : "bara", P, .2f, 12, un: u); else Play(R() < .8f ? "snort" : "neigh", P, .16f, 9, un: u); }
        if (_now >= _nGroan) { _nGroan = _now + 2 + R() * 4.5f; int s = (int)(R() * 40), n = Math.Min(40, _nDown); for (int i = 0; i < n; i++) { var (p, t) = _down[(s + i) % n]; float a = _s.T - t; if (a > 2 && a < 45 && D(p) < 32) { Play("groan", p, .13f, 8, 1, .2f, bus: Bus.Vox); break; } } }
    }
    static string Rot(string k) => k switch { "uh1" or "uh1c" or "ah1" => "rot2", "ch47" or "ch47b" or "ch47d" or "mi8m" or "mi4" or "mi4v" or "z5" or "mi8" or "mi24" => "rotB", _ => "rot4" };
}
