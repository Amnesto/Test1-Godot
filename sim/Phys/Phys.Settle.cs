using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 串行结算：一发弹丸碰到了东西，怎么办。返回 true 表示还要接着飞。
// 事件的约定：Impact／Ricochet／HitMan／HitShield 的 C=弹种 F=剩余能量焦；Impact A=碰到什么（HitWhat 的号，6 矮墙沙袋） B=弹丸编号 V=来速 G=0 停住 1 穿过去了；
// Ricochet V=跳起来的速度；HitMan、HitShield A=编队 B=人 V=来速 G=部位（HitShield 的 G：1 打穿）；Splash F=能量 G=口径
public sealed partial class Phys
{
    bool Settle(int i)
    {
        ref var f = ref Fl[i]; ref var h = ref _hit[i];
        switch (h.What)
        {
            case WGround: return Ground(i, false);
            case WWater: return Ground(i, true);
            case WBox: case WOut: return Wall(i);
            case WTrunk: case WRock: case WObst: return Thing(i);
            case WMan: return Person(i);
            case WHull: return Hull(i);
            case WFuse: Fused(i); return false;
            case WRest: Say(EvT.Impact, i, h.P, default, 1, 0); Stop(i); return false;
            default: f.State = 0; return false;
        }
    }
    void Say(EvT t, int i, Vector3 p, Vector3 v, int a, float g) { ref var f = ref Fl[i]; B.Say(new Ev { T = t, P = p, V = v, A = a, B = f.Id, C = f.Ammo, F = .5f * Db.Ammo[f.Ammo].M * v.LengthSquared(), G = g, Fac = f.Fac }); }
    void Stop(int i) { ref var f = ref Fl[i]; f.State = 4; if (_am[f.Ammo].Fuze == 1) f.Fuse = 0; }              // 停住的下一刻清掉；引信还没响的留着
    Threat Make(short ammo, float v) { ref readonly var m = ref _am[ammo]; var a = Db.Ammo[ammo]; return new Threat { Kind = a.Kind, V = v, M = a.M, E = .5f * a.M * v * v, Dc = a.Dc, Q = m.Q, P = a.Kind switch { Contact2.Rod => Terminal.RodP(a, v), Contact2.Jet => a.P0, _ => 0 }, CosT = 1, TBreak = a.TBreak, AFlesh = m.Af, Cut = a.Cut, Ammo = a }; }
    // 翻滚、偏转：穿过身体或板子以后方向乱一点，阻力大三倍
    void Tumble(int i, float sig, float k, ref Rand r) { ref var f = ref Fl[i]; float s = f.V.Length(); if (s < .1f) return; f.V = Turn(f.V / s, sig * r.Gauss(), sig * r.Gauss()) * s; ref var x = ref _ax[i]; x.Fk = MathF.Min(9, x.Fk * k); }
    static Vector3 Turn(Vector3 d, float a, float b) { var s = MathF.Abs(d.Y) > .9f ? Vector3.UnitX : Vector3.UnitY; var e = Vector3.Normalize(Vector3.Cross(s, d)); var g = Vector3.Cross(d, e); return Vector3.Normalize(d + e * MathF.Tan(Math.Clamp(a, -1.2f, 1.2f)) + g * MathF.Tan(Math.Clamp(b, -1.2f, 1.2f))); }

    bool Ground(int i, bool water)
    {
        ref var f = ref Fl[i]; ref var x = ref _ax[i]; ref var h = ref _hit[i]; ref readonly var m = ref _am[f.Ammo]; var a = Db.Ammo[f.Ammo]; var v = f.V; float sp = MathF.Max(.01f, v.Length()), sn = Math.Clamp(-Vector3.Dot(v, h.N) / sp, 0, 1), b = MathF.Asin(sn); var r = B.Rng(f.Id, Use.Hit, 1000 + x.Cnt++); if (water) Say(EvT.Splash, i, h.P, v, 2, m.Cal);
        if (m.Boom && m.Fuze is 1 or 4 && sp > 5) { Detonate(i, h.P + h.N * .05f, water ? (byte)3 : (byte)0, 0); return false; }
        if (m.Boom && m.Fuze == 2 && sp > 60 && b > .3f) { float dep = water ? 1 : MathF.Min(3, Terminal.Depth(a.M, a.Dc, sp, Terminal.Earth.a, Terminal.Earth.b) * sn); Say(EvT.Impact, i, h.P, v, 1, 0); Queue(new Bx { P = h.P, V = v, Burst = a.Burst, Ammo = f.Ammo, Man = f.Man, Un = f.Un, Fac = f.Fac, In = -1, Mode = water ? (byte)3 : (byte)4, Depth = dep, Due = B.T + .1f }); f.Fuse = 0; Stop(i); return false; } // 延期引信：钻进土里才炸
        if (a.Sticks) { if (water) { Stop(i); return false; } if (b < .21f && r.P(.7f)) { float n = M0.Hyp(v.X, v.Z), q = r.R(1, 3); f.P = h.P + new Vector3(v.X / n * q, 0, v.Z / n * q); f.P.Y = B.L.Y(f.P.X, f.P.Z); } Say(EvT.Impact, i, f.P, v, 1, 0); f.State = 4; return false; }
        bool slow = sp < 35 && a.M > .15f, hot = f.Fuse > 0; float crit = RicAngle(h.P.X, h.P.Z, water), p = MathF.Min(1, 1.4f * (1 - b / crit)); var vn = h.N * -Vector3.Dot(v, h.N); var vt = v + vn;                              // vn 指向地面以上，大小是撞进去的速度
        if (water && (slow || !r.P(p))) { if (hot) { f.V = default; f.State = 4; } else f.State = 0; return false; }
        if (slow || m.Solid && (r.P(p) || hot && sp < 80))                                                               // 实心弹弹跳、手榴弹蹦两下滚开
        {
            float cl = vt.Length(); var o = slow ? vt * .5f + vn * .28f : vt * .62f + vn * .32f + h.N * (.022f * cl); Say(EvT.Ricochet, i, h.P, o, 1, 0); f.V = o; f.P = h.P + h.N * .03f; x.Bounce++; float up = Vector3.Dot(o, h.N);
            if (m.Boom && m.Fuze == 2 && !hot) { f.Fuse = B.T - C.DT + h.T + .1f - f.T0; hot = true; } if (up < .9f || x.Bounce > 6) { if (o.Length() < 6 || slow && x.Bounce > 2) { f.V = default; f.State = 4; if (!hot) f.Fuse = 0; return false; } f.State = 3; f.P = new Vector3(h.P.X, B.L.Y(h.P.X, h.P.Z) + m.Cal * .5f, h.P.Z); } else f.State = 2; return true;
        }
        if (!m.Solid && a.M < .25f && r.P(p) && sp > 60) { f.V = vt * .5f + vn * .5f; f.P = h.P + h.N * .03f; f.State = 2; Tumble(i, .06f, 3, ref r); if (Vector3.Dot(f.V, h.N) < .5f) f.V += h.N * (.5f - Vector3.Dot(f.V, h.N)); Say(EvT.Ricochet, i, h.P, f.V, water ? 2 : 1, 0); return true; }
        Say(EvT.Impact, i, h.P, v, water ? 2 : 1, 0); if (hot) { f.V = default; f.State = 4; } else if (m.Boom && m.Fuze == 2) Detonate(i, h.P + h.N * .05f, water ? (byte)3 : (byte)0, .1f); else Stop(i); return false; // 延期引信的弹停在地面上也要炸
    }

    float Fill(AmmoDef a) => a.Burst >= 0 && a.Burst < Db.Bursts.Length ? Db.Bursts[a.Burst].W : 0;
    // 房屋、城墙、碉堡、木栅的盒子；Id 是负数的是院子的围墙（−1−院子号）。
    // h.N 朝着弹丸来的那一边；Smack 要的 N 一律朝外，所以从屋里往外撞时反过来
    bool Wall(int i)
    {
        ref var f = ref Fl[i]; ref var x = ref _ax[i]; ref var h = ref _hit[i]; ref readonly var m = ref _am[f.Ammo]; var a = Db.Ammo[f.Ammo]; float sp = f.V.Length(); var v0 = f.V; var p = h.P; var v = f.V; var r = B.Rng(f.Id, Use.House, x.Cnt++); bool exit = h.What == WOut; int box = h.Id;
        if (sp < 12 && a.M > .15f) { f.V = v - 1.3f * Vector3.Dot(v, h.N) * h.N; f.V *= .4f; f.P = h.P + h.N * .05f; return true; }                       // 手榴弹碰墙弹回来
        var lh = new LandHit { What = HitWhat.Box, T = h.S, P = h.P, N = exit ? -h.N : h.N, Id = box, Depth = h.Depth }; By(f.Man, f.Un, f.Fac); bool stop = Smack(lh, ref p, ref v, a.M, a.Kind == Contact2.Rod ? a.Dc : m.Cal, Fill(a), a.Shape != DragShape.Sphere, out bool inside);
        if (box < 0 && stop && !m.Boom) { var w = _yard[-1 - box]; float th = h.Depth / MathF.Max(.35f, MathF.Abs(Vector3.Dot(v0, h.N)) / sp), k = Terminal.Pass(a.M, a.Kind == Contact2.Rod ? a.Dc : m.Cal, sp, w.A, w.B, th); if (k * sp > 25) { stop = inside = false; v = v0 * k; p = h.P + v0 / sp * (th + .02f); } }   // 房屋模块只管围墙坏多少；穿不穿得过去在这里算
        if (a.Kind == Contact2.Jet) { stop = true; }
        Say(EvT.Impact, i, h.P, v0, 3, stop ? 0 : 1); if (m.Boom == false && a.Burst >= 0 && Db.Bursts[a.Burst].Fire > 0) Ignite(h.P, Db.Bursts[a.Burst].Fire);
        if (stop) { if ((p - h.P).LengthSquared() < .01f) p = h.P + h.N * .15f; if (m.Boom && m.Fuze is 1 or 2 or 4) Detonate(i, p, inside ? (byte)2 : (byte)0, m.Fuze == 2 ? .1f : 0); else if (f.Fuse > 0) { f.V = default; f.P = p; f.State = 4; x.In = inside ? box : -1; } else Stop(i); return false; } // 炮弹钻进屋里才炸的，p 已经在屋里了
        float vv = MathF.Max(.1f, v.Length()); f.P = p; f.V = v; x.In = inside ? box : -1; f.SkipBox = box; if (vv < 25 && a.M < 1) { if (m.Boom && m.Fuze is 1 or 2 or 4) Detonate(i, p, inside ? (byte)2 : (byte)0, 0); else Stop(i); return false; }
        if (vv < sp * .98f) { if (m.Small) Tumble(i, .09f, 3, ref r); if (m.Boom && m.Fuze is 1 or 2) { float go = r.R(1.2f, 2.8f) / vv, now = B.T - C.DT + h.T; f.Fuse = now + go - f.T0; } }                      // 引信在墙上碰响，钻进去一两米才炸
        return true;
    }

    // 树干、石头、矮墙、沙袋、栅栏
    bool Thing(int i)
    {
        ref var f = ref Fl[i]; ref var x = ref _ax[i]; ref var h = ref _hit[i]; ref readonly var m = ref _am[f.Ammo]; var a = Db.Ammo[f.Ammo]; var v = f.V; float sp = v.Length(); var r = B.Rng(f.Id, Use.Cover, 500 + x.Cnt++); int kind = h.What; (float a, float b, float t) mt = kind == WTrunk ? (Terminal.Wood.a, Terminal.Wood.b, h.Depth) : kind == WObst ? ObMat[_obs[h.Id].Id] : (Terminal.Stone.a, Terminal.Stone.b, 1.5f);
        if (sp < 12 && a.M > .15f && !a.Sticks) { f.V = (v - 1.3f * Vector3.Dot(v, h.N) * h.N) * .4f; f.P = h.P + h.N * .05f; return true; }
        bool stop, fence = kind == WObst && _obs[h.Id].Id == FenceK; var q = h.P; var u = v; float cal = a.Kind == Contact2.Rod ? a.Dc : m.Cal;
        if (kind == WTrunk && h.Id >= 0) { By(f.Man, f.Un, f.Fac); stop = Smack(new LandHit { What = HitWhat.Trunk, T = h.S, P = h.P, N = h.N, Id = h.Id, Depth = h.Depth }, ref q, ref u, a.M, cal, Fill(a), a.Shape != DragShape.Sphere, out _); }   // 真树干：打断一多半就倒，归房屋模块
        else { float k = Terminal.Pass(a.M, cal, sp, mt.a, mt.b, mt.t); if (a.Sticks && k < .8f) k = 0; stop = k * sp < 25; u = v * k; q = h.P + v / sp * (mt.t + .02f); }
        bool boom = m.Boom && (m.Fuze is 1 or 4 && (stop || !fence) || m.Fuze == 2 && stop); Say(EvT.Impact, i, h.P, v, kind, stop || boom ? 0 : 1);                             // 栅栏的薄板碰不响引信
        if (boom) { Detonate(i, h.P + h.N * .1f, kind == WTrunk ? (byte)1 : (byte)0, m.Fuze == 2 ? .1f : 0); return false; }
        if (stop) { if (f.Fuse > 0) { f.V = default; f.State = 4; f.P = h.P + h.N * .1f; f.P.Y = B.L.Y(f.P.X, f.P.Z); } else Stop(i); return false; }
        f.V = u; f.P = q; if (m.Small) Tumble(i, .09f, 3, ref r); if (m.Boom && m.Fuze == 2 && !fence && f.Fuse <= 0) f.Fuse = B.T - C.DT + h.T + r.R(1.2f, 2.8f) / MathF.Max(25, u.Length()) - f.T0; return true;
    }

    bool Hull(int i)
    {
        ref var f = ref Fl[i]; ref var x = ref _ax[i]; ref var h = ref _hit[i]; ref readonly var m = ref _am[f.Ammo]; var a = Db.Ammo[f.Ammo]; var v = f.V; float sp = v.Length(), e0; var t = Make(f.Ammo, sp); t.CosT = h.Cos; e0 = t.E; var r = B.Rng(f.Id, Use.Wound, 200 + x.Cnt++);
        var s = new Shot { P = h.P, V = v, Ammo = f.Ammo, Man = f.Man, Un = f.Un, Tgt = f.Tgt, Fac = f.Fac, SkipVeh = f.SkipVeh, SkipBox = f.SkipBox, Sup = f.Sup }; B.Hulls[h.Id].Hit(_hh[i], ref t, s, ref r); Say(EvT.Impact, i, h.P, v, 8, t.E > 0 ? 1 : 0);
        if (m.Boom && (m.Fuze is 1 or 4 || m.Fuze == 2 && a.P0 <= 0)) { Detonate(i, h.P + h.N * .1f, 0, 0); return false; }                    // 带装药的穿甲弹（延期引信、有穿深）在车里炸，归载具模块算
        if (t.E < 8 || t.E > e0 * 1.01f || t.V < 25) { if (f.Fuse > 0) { f.State = 4; f.V = default; } else Stop(i); return false; }
        f.V = v * (MathF.Min(t.V, sp) / sp); f.P = h.P; f.SkipVeh = _hh[i].Un; Tumble(i, .09f, 3, ref r); return true;
    }

    // 时间引信到点。屋里、地上、空中都可能
    void Fused(int i) { ref var f = ref Fl[i]; ref var x = ref _ax[i]; float g = f.P.Y - B.L.Y(f.P.X, f.P.Z); Detonate(i, f.P, x.In >= 0 || g < 6 && HouseAt(f.P, 0) >= 0 ? (byte)2 : g > 1 ? (byte)1 : (byte)0, 0); }
    void Detonate(int i, Vector3 p, byte mode, float delay)
    {
        ref var f = ref Fl[i]; var a = Db.Ammo[f.Ammo]; f.State = 4; f.Fuse = 0; f.P = p; if (a.Burst < 0 || a.Burst >= Db.Bursts.Length) return; var b = Db.Bursts[a.Burst]; int room = mode == 2 ? HouseAt(p) : -1; if (mode == 2 && room < 0) mode = p.Y - B.L.Y(p.X, p.Z) > 1.5f ? (byte)1 : (byte)0;   // 连排房屋的盒子比房子大，盒子里不一定是屋里
        if (b.BallN > 0) Spray(new Shot { P = p, V = f.V, Ammo = f.Ammo, Man = f.Man, Un = f.Un, Tgt = f.Tgt, Fac = f.Fac, SkipVeh = -1, SkipBox = -1 }, a.Burst, false);
        if (b.W > 0 || b.NFrag > 0) Queue(new Bx { P = p, V = f.V, Burst = a.Burst, Ammo = f.Ammo, Man = f.Man, Un = f.Un, Fac = f.Fac, In = room, Mode = mode, Due = delay > 0 ? B.T + delay : 0 });
    }
    // 霰弹出膛散开（正态，Cone 是每个方向的标准差）；榴霰弹在空中把子弹往前推出去（锥内均匀，Cone 是半角），比弹体再快 60 米每秒
    void Spray(in Shot s, short burst, bool muzzle)
    {
        var b = Db.Bursts[burst]; int k = _ballOf[burst], n = (int)(b.BallN + .5f); float sp = s.V.Length(); var d = sp > 1 ? s.V / sp : Vector3.UnitY; if (!muzzle) { sp += 60; B.Say(new Ev { T = EvT.Airburst, P = s.P, V = s.V, A = s.Un, C = s.Ammo, F = b.W, G = n, Fac = s.Fac }); }
        for (int q = 0; q < n; q++) { var r = new Rand(B.Seed, B.Tick, _id + _balls.Count - q, Use.Frag, q); float x, y; if (muzzle) { x = b.Cone * r.Gauss(); y = b.Cone * r.Gauss(); } else { float u = b.Cone * MathF.Sqrt(r.F()), g = r.F() * C.TAU; x = u * MathF.Cos(g); y = u * MathF.Sin(g); } var o = s; o.V = Turn(d, x, y) * (sp * r.R(.97f, 1.03f)); o.Ammo = (short)k; o.Fuse = 0; if (muzzle) Spawn(o); else _balls.Add(o); }
    }

    static Cause CauseOf(AmmoDef a) => a.Sticks || a.Kind == Contact2.Blunt && a.M < .3f ? Cause.Arrow : a.Kind == Contact2.Fragment ? Cause.Frag : a.M >= .2f || a.Kind is Contact2.Rod or Contact2.Jet ? Cause.Ball : Cause.Bullet;

    // 打中人或牲口：盾 → 护甲 → 身体。死透了的直接飞过去
    bool Person(int i)
    {
        ref var f = ref Fl[i]; ref var x = ref _ax[i]; ref var h = ref _hit[i]; ref readonly var m = ref _am[f.Ammo]; var a = Db.Ammo[f.Ammo]; var M = B.M; int j = h.Id; f.P = h.P; x.Last = j; if (!M.Here(j)) return true;
        var v = f.V; float sp = MathF.Max(.01f, v.Length()), v0 = sp; var body = Db.Bodies[M.Body[j]]; var t = Make(f.Ammo, sp); var r = B.Rng(f.Id, Use.Wound, x.Cnt++); byte part = h.Part; bool big = M.Mnt[j] is Mount.Elephant or Mount.Chariot;
        if (sp < 12 && a.M > .15f && !a.Sticks) { f.V = v * .2f; return true; }                                                                         // 滚着的手榴弹撞到腿
        if (h.Shield && body.Shield is { } sd)
        {
            bool through = t.Kind is Contact2.Rod or Contact2.Jet; float mm = t.Kind switch { Contact2.Edge => sd.E, Contact2.Ball or Contact2.Blunt or Contact2.Fragment => sd.B, _ => sd.P }, need = through ? 0 : Terminal.EReq(t.Q, t.Dc, mm, Terminal.Mild, h.Cos2, Terminal.Nx(t.Kind)) * (1 + .08f * r.Gauss()); bool pass = t.E > need && !(mm * .001f > t.TBreak * t.Dc); B.Say(new Ev { T = EvT.HitShield, P = h.P, V = v, A = M.Un[j], B = j, C = f.Ammo, F = t.E, G = pass ? 1 : 0, Fac = f.Fac });
            if (a.Sticks) { if (a.M > .3f) { M.Shield[j] *= a.M > .5f ? .9f : .9655f; if (M.Shield[j] < .735f) M.Shield[j] = 0; } else if (M.Shield[j] > .8f) M.Shield[j] = MathF.Max(.8f, M.Shield[j] * .9655f); } else if (a.M > .3f) M.Shield[j] = 0; // 扎了三根重标枪或者九根轻标枪只好扔掉；箭轻，只是碍手，最多打八折；实心弹直接打碎
            if (!pass) { if (m.Boom && m.Fuze == 1) { Detonate(i, h.P, 1, 0); return false; } if (t.E * .05f > 15 && r.P(.25f * MathF.Min(1, t.E / 2000))) B.Hurt(j, Outcome.Stunned, CauseOf(a), f.Man, f.Un, f.Fac, x.O.X, x.O.Z, Zone.Arms); Stop(i); return false; }
            float e = t.E - need; t.V *= MathF.Sqrt(e / t.E); t.E = e; if (part == 255) { f.V = v * (t.V / sp); if (a.Sticks) { Stop(i); return false; } if (m.Small) Tumble(i, .03f, 1.5f, ref r); return t.V > 25; }
        }
        if (part == PCar) { float k = Terminal.Pass(a.M, m.Cal, t.V, Terminal.Wood.a, Terminal.Wood.b, .03f); if (k <= 0) { Stop(i); return false; } t.V *= k; t.E *= k * k; if (a.M > .3f) { M.Hp[j] -= MathF.Min(1, t.E / 80000); if (M.Hp[j] <= .001f) B.Hurt(j, Outcome.Disabled, Cause.Ball, f.Man, f.Un, f.Fac, x.O.X, x.O.Z); } f.V = v * (t.V / sp); return true; }
        bool beast = part is PBeast or PNeck or PLeg; float kg = M.Mnt[j] == Mount.Elephant ? 4000 : 500, scale = beast ? Terminal.Scale(kg, M.Mnt[j] == Mount.Elephant) : M.Wounds[j] > 0 && !big ? .6f : 1, path = beast && M.Mnt[j] != Mount.Elephant ? 1.8f : 1; if (beast && M.Mnt[j] == Mount.Elephant) scale *= Muscle(part, ref r);
        var w = Terminal.Body(ref t, beast ? body.Beast : body.Man, h.Z, h.Rear, h.Cos, scale, path, ref r); if (a.Kind == Contact2.Jet && beast) w.P = MathF.Max(w.P, .92f);        // 射流在牲口身上开一条贯穿的洞
        B.Say(new Ev { T = EvT.HitMan, P = h.P, V = v, A = M.Un[j], B = j, C = f.Ammo, F = w.Dep, G = (int)h.Z, Fac = f.Fac }); Harm(j, part, w, CauseOf(a), f.Man, f.Un, f.Fac, x.O.X, x.O.Z, h.Z, Math.Clamp(a.M * (v0 - t.V) / 80, 0, 7), ref r);
        if (m.Boom && m.Fuze == 1 && r.P(big || Db.Bursts[a.Burst].Fire > 1 ? 1 : beast ? .3f : a.Kind == Contact2.Jet ? .5f : .05f)) { Detonate(i, h.P, 1, 0); return false; }                                    // 碰炸引信打在一个人身上多半不响；喷火器的油沾上就烧
        if (t.E < (a.Sticks ? 120 : 8) || t.V < (a.Sticks ? 15 : 25)) { if (m.Boom && m.Fuze == 1) Detonate(i, h.P, 1, 0); else if (f.Fuse > 0) { f.V = default; f.State = 4; f.P.Y = B.L.Y(f.P.X, f.P.Z); } else { f.V = v; Stop(i); } return false; }   // 枪榴弹这类慢的，停在人身上就响
        f.V = v * (t.V / sp); if (m.Small) Tumble(i, .05f, 3, ref r); return true;
    }

    // 大象身子大，要害只占一小块：三成打中内脏，头上一成半打中脑子，其余是皮肉伤（按四肢算）
    static float Muscle(byte part, ref Rand r) => part == PLeg || r.P(part == PNeck ? .15f : .3f) ? 1 : part == PNeck ? 12 : 3.3f;
    // 伤落到谁头上：马和骑手算一体（一方不行了有 .85 的机会整个退出）；象和战车是一条慢慢扣的血，扣完才倒
    void Harm(int j, byte part, in Wound w, Cause by, int byMan, int byUn, byte byFac, float fx, float fz, Zone z, float push, ref Rand r)
    {
        var M = B.M; if (M.Mnt[j] is Mount.Elephant or Mount.Chariot)
        {
            float k = w.P * (part == PCrew ? M.Mnt[j] == Mount.Elephant ? .12f : .4f : M.Mnt[j] == Mount.Elephant ? part == PLeg ? .6f : 1 : .5f); if (k < .002f) return; M.Hp[j] -= k;
            if (M.Hp[j] <= .001f) B.Hurt(j, w.O == Outcome.Dead ? Outcome.Dead : Outcome.Disabled, by, byMan, byUn, byFac, fx, fz, z, push); else B.Units[M.Un[j]].Brain.OnHurt(j, Outcome.Wounded, by); return;
        }
        if (w.O == Outcome.None) return; var o = w.O; if (M.Mnt[j] == Mount.Horse && o >= Outcome.Disabled && !r.P(.85f)) o = Outcome.Wounded; B.Hurt(j, o, by, byMan, byUn, byFac, fx, fz, z, push);
    }
}
