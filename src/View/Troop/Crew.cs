using System;
using Era.Sim;
using Godot;

namespace Era.View;

// 炮、机枪、迫击炮的炮手：谁此刻站在哪里、手上在干什么，跟着这门炮的装填进度走。炮本身由机器部件画
public sealed partial class TroopPart
{
    // 炮组站位：炮的局部坐标 (右 −x, 左 +x, 前 +z) 与朝向
    static readonly (float x, float z, float d)[] PBack = [(1.75f, -2.5f, -.1f), (1.45f, -.75f, -.25f)], PRest = [(-1.2f, 1.3f, 0), (1.2f, 1.3f, 0), (-.72f, -1.35f, 0), (.92f, -1.55f, -.2f), (-1.25f, -3.1f, .1f), (1.9f, -3.5f, -.1f)], PHeave = [(-.92f, -1.2f, 0), (.92f, -1.2f, 0)];
    static readonly (float x, float z, float d) PBrk = (-.44f, -.95f, .75f), PFeed = (.40f, -1.45f, -.12f), PRam = (-.55f, 2.30f, MathF.PI / 2), PStand = (-.95f, 2.15f, MathF.PI / 2.4f), PLoad = (.52f, 1.93f, -MathF.PI / 2), PVent = (-.42f, -.81f, .9f), PTouch = (.74f, -1.25f, -.75f), PAim = (.02f, -3.25f, 0), PDuck = (-1.5f, -3.3f, 0);

    // 装填还剩多久不在快照里：每秒问模拟几次，中间自己往下数。_snap：画面刚打开（还没问到进度的头几帧），炮手直接站到位，不从队列里走过来
    struct GunT { public float Tm, At; public int Burst; } GunT[] _gt = [], _gtB = []; bool _snap, _asked; int _fr0; bool _asking; double _askT; Func<Battle, float> _ask; Action<float> _got;
    void GunInit()
    {
        foreach (var u in _u) if (u.Guns && u.Ww && u.K.Mg && _s.Host.Battle.Ph.GunOf(u.K) is { } f && (f[Era.Sim.Rd.He] ?? f.Main) is { } w) u.Burst = w.Per * 60f / MathF.Max(1, w.Rpm); int n = _B.Guns.Count; _gt = new GunT[n]; _gtB = new GunT[n]; _asking = false; _askT = -9; _asked = n == 0; _fr0 = 0; if (n == 0) return;
        _ask = b => { int k = 0; foreach (var u in b.Units) if (u.Guns != null) foreach (var g in u.Guns) { if (k >= _gtB.Length) break; _gtB[k++] = new GunT { Tm = g.Tm, At = b.T, Burst = g.Burst }; } return b.T; }; _got = _ => { (_gt, _gtB) = (_gtB, _gt); _asking = false; _asked = true; };
    }
    void AskGuns() { if (_gt.Length == 0 || _asking || _s.Real - _askT < .22) return; _askT = _s.Real; _asking = true; _s.Host.Ask(_ask, _got); }

    // 炮此刻的位置和朝向
    bool GunAt(int gi, out float x, out float z, out float d, out float t, out float rem)
    {
        x = z = d = t = rem = 0; if (gi >= _B.Guns.Count) return false; var g = _B.Guns[gi]; x = g.X; z = g.Z; d = g.Dir; t = _now - g.T0; if (gi < _A.Guns.Count) { var a = _A.Guns[gi]; if (MathF.Abs(a.X - x) + MathF.Abs(a.Z - z) < 3) { x = a.X + (x - a.X) * _al; z = a.Z + (z - a.Z) * _al; d = a.Dir + Wrap(d - a.Dir) * _al; } if (g.T0 > _now) t = _now - a.T0; } ref var q = ref _gt[gi]; rem = q.Tm - (_now - q.At); return !g.Dead;
    }
    static float Back(float t) => t < 0 || t > 1.95f ? 0 : t < .49f ? .9f * Sm(t / .49f) : t < .95f ? .9f : .9f * (1 - Sm((t - .95f) / 1.0f)); // 老炮整门往后窜，炮手再推回去

    // 1914 年以前：六个人一门炮。返回假表示这会儿不归炮管（正在挂车、行军）
    bool Gunner(Uv u, int i, ref Mv m, ref Pick p)
    {
        ref var b = ref _B.U[u.I]; int c = (i - u.O) % 6, gi = b.GunO + (i - u.O) / 6; if ((i - u.O) / 6 >= b.GunN) return false; var g = _B.Guns[gi]; if (!g.Set || g.Crew <= 0 || g.Limbered || g.Moving || !GunAt(gi, out float gx, out float gz, out float d, out float t, out float r)) return false; var k = u.K; var C = u.An;
        float RS = MathF.Max(4, k.Reload), q = RS / 17.5f, back = 0; bool tg = b.Tgt >= 0 && _B.U[b.Tgt].N > 0 || b.Ord == Ord.Bomb && b.CanFire, ld = b.CanFire || r > 0; var P = k.Bl && c < 2 ? PBack[c] : PRest[c]; int n = c == 0 ? k.Bl ? Q.gidle : Q.gstaff : c == 3 ? Q.ghold : Q.gidle; p.T = 0; p.F = -1;
        if (k.Mg) { if (c == 2) { P = (-.36f, -.95f, .35f); n = Q.gvent; } else if (c == 1) { P = (.56f, -.35f, -MathF.PI / 2); if (_gt[gi].Burst > 0 || r > RS - .2f || r < RS - 3.1f) n = Q.gidle; else { n = Q.gload; p.T = Cl(RS - .2f - r, 0, 2.8f); } } else if (c == 4) { P = (.04f, -2.5f, 0); n = tg ? Q.gaim : Q.gidle; } else if (c == 3) P = (1.25f, -1.9f, -.25f); else if (c == 0) P = (-1.5f, -.4f, .1f); } // 机枪组：一人摇把，一人换弹，一人瞄准，其余递弹警戒
        else if (t is >= 0 and < .95f) { if (c == 3) { P = PTouch; n = Q.gtouch; p.T = .98f + t; } else { n = Q.gcover; p.T = 1.5f + t; } if (c == 4) P = PDuck; }
        else if (t is >= 0 and < 2.3f && c is 2 or 3) { P = PHeave[c - 2]; n = Q.gheave; p.F = Fr(_now / 1.15f + i * .13f); back = g.Roll > .01f ? g.Roll : Back(t) * (k.Rc > 0 ? k.Rc : 1); }
        else if (ld && k.Bl && r > 5.2f * q) { if (c == 2) { P = PBrk; n = Q.gvent; } else if (c == 1) { P = PFeed; if (r < 11.6f * q && r > 8.8f * q) { n = Q.gload; p.T = Cl((11.6f * q - r) / q, 0, 2.8f); } } else if (c == 4 && tg) { P = PAim; n = Q.gaim; } } // 后装炮：一人开闩，一人从炮尾塞弹，不用炮刷
        else if (ld && r > 11.8f * q) { if (c == 0) { P = PRam; n = Q.gram; p.T = Cl((RS - 2.4f * q - r) * .9f, 0, 3.2f); if (p.T <= 0 || p.T >= 3.2f) p.T = Fr(_now / 3.4f) * 3.2f; } else if (c == 2) { P = PVent; n = Q.gvent; } }
        else if (ld && r > 8.8f * q) { if (c == 1) { P = PLoad; n = Q.gload; p.T = Cl((11.6f * q - r) / q, 0, 2.8f); } else if (c == 0) P = PStand; else if (c == 2) { P = PVent; n = Q.gvent; } }
        else if (ld && r > 5.2f * q) { if (c == 0) { P = PRam; n = Q.gram; p.T = Cl((8.6f * q - r) / q, 0, 3.2f); } else if (c == 2) { P = PVent; n = Q.gvent; } else if (c == 4 && tg) { P = PAim; n = Q.gaim; } }
        else if (tg && b.CanFire && r is < 1.5f and > -1.2f) { if (c == 3) { P = PTouch; n = r < .98f ? Q.gtouch : Q.ghold; p.T = MathF.Min(.86f, .98f - r); } else if (c != 4 || r < 1.1f) { n = Q.gcover; p.T = MathF.Min(1.42f, 1.5f - MathF.Max(0, r)); } if (c == 4) P = PDuck; }
        else if (tg && r is < 4.4f and > 1.5f) { if (c == 4) { P = PAim; n = Q.gaim; } else if (c == 3) P = PTouch; }
        Stand(ref p, gx, gz, d, P.x, P.z - back, P.d); p.N = C.Has(n) ? n : Q.gidle; return true;
    }
    static void Stand(ref Pick p, float gx, float gz, float d, float lx, float lz, float a) { var (s, c) = MathF.SinCos(d); p.Gx = gx + c * lx + s * lz; p.Gz = gz - s * lx + c * lz; p.Gd = d + a; }

    // ---- 1914 年以后的机枪、迫击炮、野炮 ----
    RigPart _rig;
    // 机器部件要知道：抬枪的人走到枪边了没有，脚踩在多高的地方
    public bool Held(int i) => i >= 0 && i < _m.Length && _m[i].At == 1; public float Foot(int i) => i >= 0 && i < _m.Length && _m[i].On ? _m[i].Yv : float.NaN;

    // 抬枪、扛枪的人（只有真抬着的那一两个）：先走到枪边，蹲下抓住，站起来，跟着枪一起走。枪和人的位置都由机器部件算（Rig/Haul.cs）
    bool Porter(Uv u, int i, ref Mv m, ref Pick p, float x, float z)
    {
        if (_rig?.Porter(_B.U[u.I].GunO) is not { Act: true } c || _B.Sta[i] == Pose.Prone || !c.Place(i, out p.Gx, out p.Gz) || !u.An.Has(Q.cyRu)) return false; p.Gd = c.D; bool l = i == c.L; float px = m.On ? m.X : x, pz = m.On ? m.Z : z, ex = p.Gx - px, ez = p.Gz - pz, q = Hyp(ex, ez); if (_snap || !m.On || q > 7) m.At = 1;
        if (m.At != 1)
        {
            float go = MathF.Min(q, _g * 2.5f); if (q > 1e-4f) { px += ex / q * go; pz += ez / q * go; } m.Ox = px - x; m.Oz = pz - z; if (q - go < .03f) m.At = 1; if (q > .22f) { Scoot(u, ref m, ref p, go); p.Gd = MathF.Atan2(ex, ez); return true; }
        }
        else { m.Ox = p.Gx - x; m.Oz = p.Gz - z; }
        float v = c.V; int cur = m.Clip; if (c.Lift < 1 && v < .45f || v < .25f) { p.N = c.Solo ? Q.shU : l ? Q.cyRu : Q.cyLu; p.F = c.Lift; return true; }
        bool slow = v < 1.75f + (cur == Q.shw || cur == Q.cyRw || cur == Q.cyLw ? .15f : -.15f), low = _B.Sta[i] == Pose.Crouch; p.N = c.Solo ? slow && !low ? Q.shw : Q.shj : low ? l ? Q.cyRc : Q.cyLc : slow ? l ? Q.cyRw : Q.cyLw : l ? Q.cyRj : Q.cyLj;
        ref readonly var K = ref u.An.By[p.N]; m.Ph = Fr(m.Ph + _g * v / MathF.Max(.1f, K.V * K.T)); p.F = m.Ph; return true;
    }
    // 空着手挪几步；go 这一帧走了多远
    void Scoot(Uv u, ref Mv m, ref Pick p, float go) { p.N = u.An.Has(Q.cwN) ? Q.cwN : Q.gwalk; ref readonly var K = ref u.An.By[p.N]; m.Ph = Fr(m.Ph + go / MathF.Max(.1f, K.V * K.T)); p.F = m.Ph; }

    bool WCrew(Uv u, int i, ref Mv m, ref Pick p)
    {
        ref var b = ref _B.U[u.I]; int gi = b.GunO, r = Array.IndexOf(u.Crew, i); if (r < 0 || gi >= _B.Guns.Count) return false; var g = _B.Guns[gi]; if (!g.Set || g.Limbered || g.Moving) return false; var k = u.K; int max = k.Mg || k.Mo ? 1 : 3; if (r > max || b.Sup > 66 && _B.Up[i] == 0 || !GunAt(gi, out float gx, out float gz, out float d, out float t, out float rem)) return false;
        p.T = 0; p.F = -1; p.W = 0; (float x, float z, float a) P; int n; float all = t + rem, dir = d; var c = _rig?.Porter(gi); if (c != null && !float.IsNaN(c.Base)) dir = c.Base; // dir 架子的朝向：副射手、迫击炮手跟着架子，不跟着枪管来回转
        if (k.Mg)
        {
            // on 这一梭子还在打；q 换弹带、架好以后头一次装弹做到哪儿了；up 枪架得高（胸墙、窗台上），站着打，由机器部件定
            bool on = t >= 0 && t < u.Burst + .1f, up = c != null && !float.IsNaN(c.Foot) ? c.Tall : g.Y - (float.IsNaN(m.Yv) ? _s.Ground.Y(_B.X[i], _B.Z[i]) : m.Yv) > .38f; float q = -1; if (!on && rem > .1f && all - u.Burst > 2.3f) q = 1 - (rem - .1f) / MathF.Min(all - u.Burst - .3f, 2.8f); if (q >= 0) p.F = MathF.Min(q, 1);
            if (up) { P = r == 1 ? (-.78f, -.42f, .72f) : (0, -.62f, 0); n = r == 1 ? on ? Q.mgTF : q >= 0 ? Q.mgTR : Q.mgT : on ? Q.mgSF : q >= 0 ? Q.mgSR : Q.mgS; if (r == 0) dir = d; }                              // 架在胸墙、窗台上，人站着打
            else { P = r == 1 ? (-.64f, -.30f, .95f) : (0, 0, 0); n = r == 1 ? on ? Q.mgLF : q >= 0 ? Q.mgLR : Q.mgL : on ? Q.mgF : q >= 0 ? Q.mgR : Q.mgG; if (r == 0) { if (c != null && !float.IsNaN(c.Body)) dir = c.Body; p.W = Wrap(d - dir); } }     // 坐着的射手：上身跟着枪转，屁股和脚慢慢挪
        }
        else if (k.Mo) { if (r == 0) { P = (-.50f, .47f, MathF.PI / 2); if (t is >= 0 and < 1.5f) { n = Q.moL; p.T = .80f + t; } else if (rem is > 0 and < .8f && b.CanFire) { n = Q.moL; p.T = .8f - rem; } else n = Q.moW; } else { P = (.72f, -.18f, -1); n = Q.moI; if (t is >= 0 and < 2.6f) { n = Q.moG; p.T = t; } } }
        else { if (r == 0) { P = (.45f, -.78f, 0); n = Q.gsit; } else if (r == 1) { P = (-.52f, -.98f, MathF.PI / 2); if (t is >= .55f and < 2.75f) { n = Q.gbr; p.T = t - .55f; } else n = Q.gbrW; } else if (r == 2) { P = (.10f, -1.72f, 0); if (t is >= 1.5f and < 3.5f) { n = Q.gsh; p.T = t - 1.5f; } else n = Q.gshW; } else { P = (.95f, -2.5f, -.6f); n = Q.moI; } dir = d; }
        if (!u.An.Has(n)) { p.F = -1; n = n == Q.mgLF || n == Q.mgLR ? Q.mgL : n == Q.mgTF || n == Q.mgTR ? Q.mgT : n == Q.mgR ? Q.mgG : n == Q.mgSR ? Q.mgS : n == Q.moW ? Q.moL : n == Q.moG ? Q.moI : n == Q.gbrW ? Q.gbr : Q.gsh; }
        Stand(ref p, gx, gz, dir, P.x, P.z, P.a); p.N = n; float far = Hyp(p.Gx - _B.X[i], p.Gz - _B.Z[i]); return far < 4 && !(m.Sp > .5f && far > 1.3f); // 刚顶上来的还在往这儿跑：先照平常的样子跑。离得老远的不硬拽过来
    }

    // 机器部件算好的座位：乘员、驾驶员、赶车的、挽马，和 Extras 走同一条路。动作组和那个兵种包自己的不同时，用“名字@动作组”那一份
    void Riders()
    {
        if (_s.Part<RigPart>() is not { } r) return; foreach (ref readonly var q in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(r.Seats))
        {
            if (q.Kind == null) continue; ref readonly var m = ref q.M; Extras.Add(new Extra(new Transform3D(new Basis(new Vector3(m.Xx, m.Xy, m.Xz), new Vector3(m.Yx, m.Yy, m.Yz), new Vector3(m.Zx, m.Zy, m.Zz)), m.O), KindIn(q.Kind, q.Set), q.Clip, q.T) { Look = q.Look, Scale = q.Scale, Secs = true, Cut = q.Cut, Dead = q.Dead, Un = q.Un });
        }
    }
    readonly System.Collections.Generic.Dictionary<(string, string), string> _in = [];
    string KindIn(string kind, string set)
    {
        if (set == null || kind.Contains('@')) return kind; if (_in.TryGetValue((kind, set), out var o)) return o; if (!_t.K.TryGetValue(kind, out var v)) return kind; return _in[(kind, set)] = v.A.Anim.Name == set || !Assets.Anims.ContainsKey(set) ? kind : kind + "@" + set; // 包还没读进来就先按原名要，读好了再看
    }

    // ---- 别的部件交来的人和牲口：车长、飞行员、挽马 ----
    void DrawExtras()
    {
        for (int j = 0; j < Extras.Count; j++)
        {
            var e = Extras[j]; if (e.Kind == null || e.Un >= 0 && !e.Dead && !_s.Shown(e.Un)) continue; if (!_t.K.TryGetValue(e.Kind, out var v)) { if (!_wait.TryGetValue(e.Kind, out var w)) { if (!Assets.Has(e.Kind)) { if (_missing.Add(e.Kind)) GD.PrintErr("没有这种兵的模型：" + e.Kind); continue; } _wait[e.Kind] = w = Assets.Kind(e.Kind); } if (!w.IsCompletedSuccessfully) continue; v = _t.Add(w.Result); Params(true); }
            var o = e.M.Origin; var d = (o + Vector3.Up - _eye).Length(); float bl = v.A.Cav ? 1.55f : 1, rad = v.A.R; bool see = _s.Sees(o + Vector3.Up * .9f, rad); float dep = (o - _eye).Dot(_fwd); if (!see && d > 40 || dep > _rf && !see) continue; int c = An.Id(e.Clip); ref readonly var K = ref v.A.Anim.By[c]; if (K.N == 0) { if (_missing.Add(e.Kind + "/" + e.Clip)) GD.PrintErr($"{e.Kind} 没有动作 {e.Clip}"); continue; }
            float f = e.Secs ? K.Loop ? Fr(e.Phase / K.T) * K.N : Cl(e.Phase / K.T, 0, 1) * (K.N - 1) : K.Loop ? Fr(e.Phase) * K.N : Cl(e.Phase, 0, 1) * (K.N - 1); int a = Math.Min((int)f, K.N - 1); Inst q = default; q.Place(e.M, e.Scale); q.Prev = q.F0 = K.S + a; q.F1 = K.S + (K.Loop ? (a + 1) % K.N : Math.Min(a + 1, K.N - 1)); q.Mix = f - a; q.Cut = e.Cut; q.Tag = e.Look < 1 ? (e.Un >= 0 ? _u[e.Un].Look : 0) + Fr(e.Look) * .98f : e.Look; q.Spare = Inst.Mark(e.Dead ? 4 : 0, 0, e.Dead, 0);
            float n = d / bl; if (see) { if (n < _h1 * 2.2f) Assets.WantFine(v.A); if (n >= _h0 || !(n < _h1 && v.View[0] is { } h && Cap(h, 160, in q) || v.View[1] is { } g && Cap(g, 420, in q))) v.At(n < _l0 ? 2 : n < _l1 ? 3 : n < _l2 ? 4 : 5).Grow() = q; } if (dep < _rf) v.Shade[dep < _r0 ? 0 : dep < _r1 ? 1 : dep < _r2 ? 2 : 3].Grow() = q;
        }
        Extras.Clear();
    }
    readonly System.Collections.Generic.HashSet<string> _missing = [];
}
