using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 每架飞机这一步干什么：编队飞、巡逻、俯冲投弹、贴海投雷、放导弹、空战、返航、着舰；直升机吊声呐、投雷、放小导弹
public sealed partial class SeaSky
{
    void Planes()
    {
        const float dt = SeaC.DT; int n = B.Planes.N; bool rev = new Rand(B.Seed, B.Tick, 0, Use.SeaPlane, 77).P(.5f);        // 每步掷一次，从头排还是从尾排：总按编号来，先编号的那一方老是先开枪，被打掉的没机会还手
        for (int ord = 0; ord < n; ord++)
        {
            int i = rev ? n - 1 - ord : ord;
            ref var c = ref B.Planes.A[i]; if (c.Dead || c.S is PlaneS.Deck or PlaneS.Taxi) continue; ref var g = ref _pf[c.Def]; if (c.S == PlaneS.Fall) { Falling(ref c, g); continue; } var d = B.Db.Planes[c.Def]; c.T += dt; c.Fuel -= dt; c.Wait -= dt; var w = c.Wing >= 0 ? _w[c.Wing] : null; if (w is { Live: false }) w = null;
            if (B.Map.Any && c.P.Y < B.Map.Max && c.P.Y < B.Map.Y(c.P.X, c.P.Z)) { Lose(ref c, -1, EvT.PlaneLost); continue; }                                       // 撞山
            var k = _dk[c.Home]; if (!k.Ok && B.Due(c.Id, 20)) { Rehome(ref c, d); k = _dk[c.Home]; } var h = B.Ships[c.Home]; float home = SeaM.Dist(c.P.X, c.P.Z, h.P.X, h.P.Z); if (c.Fuel <= 0) { Lose(ref c, -1, EvT.Ditch); c.T = 0; continue; } bool back = c.S is PlaneS.Home or PlaneS.Circle or PlaneS.Land; if (!back && c.S != PlaneS.Climb && c.Fuel < home / d.V * 1.3f + (d.Jet ? 480 : d.Heli ? 420 : 900)) { c.S = PlaneS.Home; c.Leg = 0; back = true; }
            if (!back && w == null && c.S == PlaneS.Cruise) { c.S = PlaneS.Home; back = true; } c.Ship = w is { Do: Job.Hit or Job.Hunt } && !back ? w.Tgt : -1; c.Ammo = (int)(c.Gun * 10) + c.A1 + c.A2; if (d.Heli) { Helo(ref c, d, g, w, h, home); continue; }
            switch (c.S)
            {
                case PlaneS.Climb: Steer(ref c, g, Heading(c.Dir) + new Vector3(0, .14f, 0), MathF.Max(d.V, 2 * g.Vs), 1.5f); if (c.T > 6) { c.S = PlaneS.Cruise; c.Leg = 0; } break;
                case PlaneS.Cruise: Cruise(ref c, i, d, g, w, h); break;
                case PlaneS.Attack: if (c.Foe > 0 && c.Role == 0) Dog(ref c, i, d, g, w); else if (c.Load <= 0 || w == null || w.Tgt < 0) { c.S = PlaneS.Away; c.T = 0; } else if (g.Asm >= 0) Asm(ref c, d, g, w); else if (g.Torp >= 0 && c.Role == 2) TorpRun(ref c, d, g, w); else Dive(ref c, d, g, w); break;
                case PlaneS.Away:
                {
                    // 投弹后先沿当前航向拉平，再转向脱离。仍在高速俯冲时不把过载消耗在掉头上。
                    var heading = Heading(c.Dir);
                    if (c.V.Y < -3 && c.Leg == 1 && c.T < 12)
                    {
                        // 拉平需损失约 R·(1−cosθ) 的高度，R 由速度和实际可用过载决定。
                        float speed = c.V.Length();
                        float height = MathF.Max(1, c.P.Y - 55);
                        float load = speed * (speed - Flat(c.V)) / (height * C.Grav);
                        float rudder = Control(g, speed);
                        float cap = Cl(MathF.Sqrt(1 + load * load) / rudder, .75f * g.G, g.G);
                        Steer(ref c, g, heading + Vector3.UnitY * .06f, .95f * g.Vx, cap);
                    }
                    else
                    {
                        c.Leg = 0;
                        var away = c.P - c.Aim; away.Y = 0;
                        var outDir = Norm(Norm(away) * .6f + heading);
                        Steer(ref c, g, outDir + Vector3.UnitY * Slope(d.Jet ? 80 : 45, c.P.Y, 160), g.Vx * .95f, g.G * .75f);
                    }
                    if (c.T > (d.Jet ? 25 : 40)) { c.S = PlaneS.Home; c.Leg = 0; }
                    break;
                }
                case PlaneS.Home: { c.Aim = h.P is var hp ? new Vector3(hp.X, 0, hp.Z) : default; if (c.Role == 0 && c.A1 + c.A2 + c.Gun > 2 && c.Hurt == 0 && B.Due(c.Id, 10) && Pick(c, d, g, null, 4000) is > 0 and var foe) { c.Foe = foe; c.S = PlaneS.Attack; break; } To(ref c, g, c.Aim, d.Jet ? 600 : 420, d.V, 3); if (home < 4200) { c.S = PlaneS.Circle; c.Leg = 0; } break; }
                case PlaneS.Circle: Orbit(ref c, g, h.P.X, h.P.Z, d.Jet ? 3000 : 1900, 260 + c.Id % 6 * 70, d.Jet ? MathF.Max(1.5f * g.Vs, .55f * d.V) : MathF.Max(1.4f * g.Vs, .75f * d.V)); break;
                case PlaneS.Land: Land(ref c, d, g, k); break;
                default: c.S = PlaneS.Cruise; break;
            }
        }
    }
    static float Slope(float want, float y, float soft) => Cl((want - y) / soft, -.34f, .3f);
    void To(ref Craft c, in Pf g, Vector3 p, float alt, float v, float cap) { var e = p - c.P; float l = MathF.Max(1, Flat(e)); Steer(ref c, g, new Vector3(e.X / l, Slope(alt, c.P.Y, alt < 200 ? 180 : 700), e.Z / l), v, cap); }
    // 绕着一点转圈
    void Orbit(ref Craft c, in Pf g, float x, float z, float r, float alt, float v)
    {
        float dx = c.P.X - x, dz = c.P.Z - z, l = MathF.Max(1, MathF.Sqrt(dx * dx + dz * dz)), k = Cl((l - r) / (r * .6f), -.9f, 1); float ux = dx / l, uz = dz / l; Steer(ref c, g, new Vector3(uz * (1 - MathF.Abs(k) * .8f) - ux * k, Slope(alt, c.P.Y, 700), -ux * (1 - MathF.Abs(k) * .8f) - uz * k), v, 3);
    }
    // 目标在哪：离得近、这会儿看得见，飞行员自己盯着；不然照报来的位置推
    bool Where(in Craft c, int ship, out Vector3 p, out Vector3 v)
    {
        p = v = default; if ((uint)ship >= _n) return false; int t = B.Fac[c.Fac].Team; ref var q = ref B.Of(t, ship); if (q.At < 0) return false; var o = B.Ships[ship]; if (B.Fresh(q, 4) && SeaM.Dist(c.P.X, c.P.Z, o.P.X, o.P.Z) < 9000 && !o.Under) { p = new Vector3(o.P.X, 0, o.P.Z); v = o.Vel; return true; } var (sn, cs) = MathF.SinCos(q.Dir); p = new Vector3(q.X, 0, q.Z); v = new Vector3(sn * q.V, 0, cs * q.V); return B.Fresh(q, SurfaceAge);
    }

    void Cruise(ref Craft c, int i, PlaneDef d, in Pf g, SkyWing w, SeaShip h)
    {
        if (w == null || w.Do == Job.Home) { c.S = PlaneS.Home; c.Leg = 0; Orbit(ref c, g, h.P.X, h.P.Z, 2500, 500, d.V); return; }
        bool joining = !w.Go || w.Regroup;
        // 集合时不追远处的敌机，也不单独进入投弹航线。
        if (!joining && c.Role == 0 && Turn(c.Id, 10) && c.A1 + c.A2 + c.Gun > 1) { int foe = w.Do == Job.Air && w.Foe > 0 ? w.Foe : Pick(c, d, g, w, w.Do == Job.Guard && w.Mate >= 0 ? d.Jet ? 20000 : 5500 : d.Jet ? 45000 : 12000); if (foe > 0) { c.Foe = foe; c.S = PlaneS.Attack; c.Leg = 0; Dog(ref c, i, d, g, w); return; } } if (c.Role == 0 && (c.A1 + c.A2 == 0 && c.Gun < 1 || c.Hurt > 0)) { c.S = PlaneS.Home; }
        // 以同一步的领机位置进入攻击段，避免首机刚转入攻击、后机重选领机又转头找队形。
        if (!joining && w.Strike && c.Load > 0)
        {
            c.S = PlaneS.Attack; c.Leg = 0; c.T = c.Look = 0;
            c.Side = (sbyte)((c.Slot & 1) == 0 ? 1 : -1);
            c.Aim = new Vector3(MathF.Atan2(c.P.X - w.Target.X, c.P.Z - w.Target.Z), 0, 0);
        }
        if (!c.Lead && w.Lead >= 0) { Follow(ref c, d, g, w); return; }
        float pace = MathF.Max(1.36f * g.Vs, d.V * (1 - .23f * w.Slow));
        if (joining)
        {
            float radius = Radius(d);
            float y = w.Regroup ? w.Rally.Y : MathF.Min(d.Jet ? 450 : 520, w.Alt);
            Orbit(ref c, g, w.Regroup ? w.Rally.X : h.P.X, w.Regroup ? w.Rally.Z : h.P.Z,
                radius, y, MathF.Max(1.36f * g.Vs, .78f * d.V));
            return;
        }
        switch (w.Do)
        {
            case Job.Hit:
                if (!Where(c, w.Tgt, out var p, out var v))
                {
                    // 以母舰为中心待命。若每步把中心放在飞机旁边，飞机实际会朝固定方向一直飞远。
                    Orbit(ref c, g, h.P.X, h.P.Z, w.R, w.Alt, pace);
                    break;
                }
                if (c.Role == 0) { Orbit(ref c, g, p.X, p.Z, 3500, w.Alt, pace); break; }
                if (g.Asm >= 0 && w.Opening)
                {
                    var away = new Vector3(c.P.X - p.X, 0, c.P.Z - p.Z);
                    if (away.LengthSquared() < 1) away = Heading(c.Dir);
                    To(ref c, g, c.P + away, w.Alt, pace, 2.5f);
                }
                else To(ref c, g, p + v * MathF.Min(Flat(p - c.P) / d.V, 900), w.Alt, pace, 2.5f);
                break;
            case Job.Guard: if (w.Mate >= 0 && _w[w.Mate] is { Live: true } m && (m.Lead >= 0 || m.Attacking)) { var q = m.P + m.V * 6 + new Vector3(0, d.Jet ? 600 : 450, 0); if (!m.Go) { Orbit(ref c, g, h.P.X, h.P.Z, 2600, w.Alt, MathF.Min(pace, d.V * .9f)); break; } float off = Vector3.Distance(q, c.P), mv = m.V.Length(); if (off < 900) Orbit(ref c, g, q.X, q.Z, 700, q.Y, MathF.Min(pace, MathF.Max(d.V * .85f, mv))); else To(ref c, g, q, q.Y, MathF.Min(g.Vx * .8f, MathF.Max(mv * 1.25f, d.V)) * (1 - .23f * w.Slow), 3); } else if (w.Tgt >= 0 && w.Mate < 0) { var s = B.Ships[w.Tgt].P; Orbit(ref c, g, s.X, s.Z, w.R, w.Alt, MathF.Min(pace, d.V * .9f)); } else Orbit(ref c, g, h.P.X, h.P.Z, w.R, w.Alt, MathF.Min(pace, d.V * .9f)); break;
            case Job.Scout: To(ref c, g, new Vector3(w.X, 0, w.Z), w.Alt, pace, 2.5f); break;
            default: Orbit(ref c, g, w.X, w.Z, w.R, w.Alt, MathF.Min(pace, d.V * .85f)); break;
        }
    }

    // ---- 俯冲投弹：螺旋桨的六十五度扎下去，喷气的低空拉起来再浅俯冲 ----
    // 松手以后炸弹往前飘多远、几秒落地（空气阻力很小，按真空算差两三米）
    static float BombT(float h, float down) => (-down + MathF.Sqrt(down * down + 2 * C.Grav * MathF.Max(0, h))) / C.Grav;
    void Dive(ref Craft c, PlaneDef d, in Pf g, SkyWing w)
    {
        if (!Where(c, w.Tgt, out var tp, out var tv)) { c.S = PlaneS.Cruise; return; } float y = c.P.Y, x = SeaM.Dist(c.P.X, c.P.Z, tp.X, tp.Z), steep = d.Jet ? .36f : y < 1500 ? .7f : 1.13f, tan = MathF.Tan(steep), rel = d.Jet ? 560 + c.Id % 4 * 40 : 450 + c.Id % 5 * 35, v = MathF.Max(40, c.V.Length()), vd = MathF.Min(g.Dive, d.Jet ? 240 : 126);
        if (c.Leg == 0)
        {
            var a = tp + tv * MathF.Min(x / v, 60);
            float alt = d.Jet ? x > 9800 ? 80 : 1350 : MathF.Max(1100, w.Alt);
            if (d.Jet && x < 9800) c.Leg = 2;
            To(ref c, g, a, alt, d.Jet ? d.V * 1.05f : d.V, 3);
            if (!d.Jet && x < (y - rel * .5f) / tan + v * 1.2f) { c.Leg = 1; c.T = 0; }
            return;
        }
        if (c.Leg == 2) { var a = tp + tv * (x / v); To(ref c, g, a, 1400, d.V, 4); if (x < (y - rel * .35f) / tan + v || x < 2500) { c.Leg = 1; c.T = 0; } return; }
        // 往下冲：对准“弹落地时它在的地方”，再把炸弹比直线多掉的那一截补上
        float down = MathF.Max(8, -c.V.Y), left = MathF.Max(0, y - rel) / MathF.Max(20, vd * MathF.Sin(steep)), hf = MathF.Min(y, rel), ts = hf / MathF.Max(20, vd * MathF.Sin(steep)), tb = BombT(MathF.Max(5, y <= rel * 1.02f ? y - 6 : rel - 6), y <= rel * 1.1f ? down : vd * MathF.Sin(steep)); var at = tp + tv * (left + tb); var hd = Norm(new Vector3(at.X - c.P.X, 0, at.Z - c.P.Z)); float vh = y <= rel * 1.1f ? Flat(c.V) : vd * MathF.Cos(steep); if (y <= rel * 1.1f) ts = y / down;
        var p = at + hd * (vh * MathF.Max(0, ts - tb)); p.Y = 6; c.Aim = tp; var go = p - c.P; if (-c.V.Y > 30 && c.T > 1.5f) { float th = MathF.Max(0, y - rel) / -c.V.Y; var at2 = c.P + new Vector3(c.V.X, 0, c.V.Z) * (th + BombT(MathF.Min(y, rel) - 6, -c.V.Y)); var tb2 = tp + tv * (th + BombT(MathF.Min(y, rel) - 6, -c.V.Y)); var er = new Vector3(at2.X - tb2.X, 0, at2.Z - tb2.Z); go = Norm(c.V) * go.Length() - er * 2.4f; }                   // 已经扎下去了：照现在这样松手会落在哪，差多少就往回带多少
        Steer(ref c, g, go, vd, d.Jet ? 4.5f : 4); if (y > rel) { if (c.T > 60) { c.S = PlaneS.Away; c.T = 0; } return; }
        // 松手。准头在人：俯角、风、目标怎么躲，合成一个角误差
        float t2 = BombT(c.P.Y - 6, -c.V.Y); var fall = c.P + new Vector3(c.V.X, 0, c.V.Z) * t2; var goal = tp + tv * t2; if (SeaM.Dist(fall.X, fall.Z, goal.X, goal.Z) > (d.Jet ? 260 : 170)) { c.Load = 0; Drop(ref c, d, w, .1f); }
        else { var o = B.Ships[w.Tgt]; float wag = MathF.Abs(M0.Wrap(o.P.Dir - o.Q.Dir)) / SeaC.DT; Drop(ref c, d, w, (d.Jet ? .02f : .09f) * (1 + 14 * MathF.Min(.05f, wag)) * Shake(c, w.Home)); }     // 船打着满舵（每秒一两度），飞行员得一边俯冲一边跟着转，瞄得就差；直着走的熟手两三成中
        c.S = PlaneS.Away; c.T = 0; c.Aim = tp;
    }
    // 投弹、投雷的手抖成几倍：人的本事，挨了炮火、受了伤更抖
    float Shake(in Craft c, int home) { var N = B.Fac[c.Fac].Navy; return (N?.BombErr ?? 1) / MathF.Max(.4f, (N?.Pilot ?? 1) * (.6f + .4f * B.Ships[home].K.Skill)) * (1 + .5f * c.Hurt) * (1 + 1.2f * B.Env.Night); }
    void Drop(ref Craft c, PlaneDef d, SkyWing w, float err)
    {
        int n = Math.Max(1, Math.Max(d.Bombs, c.Load)); c.Load = 0; if (d.BombAmmo < 0) return; var r = B.Rng(c.Id, Use.SeaPlane, 5); var u = Norm(c.V); var sx = Norm(new Vector3(u.Z, 0, -u.X)); var sy = Vector3.Cross(u, sx); float v = c.V.Length(); var V = c.V + (sx * r.Gauss() + sy * r.Gauss()) * (err * v); var a = B.Db.AmmoOf(d.BombAmmo); for (int i = 0; i < n; i++)
        {
            var q = V + (sx * r.Gauss() + sy * r.Gauss()) * (.004f * v); B.Shots.Add(new SeaShot { P = c.P + u * (-i * v * .09f), P0 = c.P, V = q, Ammo = d.BombAmmo, Mount = -1, Fac = c.Fac, Arm = Weap.Bomb, Ship = -1, Tgt = w.Tgt, Plane = c.Id, N = 1, Dud = r.P(.06f) }); B.Say(EvT.Bomb, c.P, w.Tgt, c.Id, d.BombAmmo, a.M, fac: c.Fac);
        }
    }

    // ---- 鱼雷：分两路从两舷夹过来，贴着海面进到一公里 ----
    void TorpRun(ref Craft c, PlaneDef d, in Pf g, SkyWing w)
    {
        if (!Where(c, w.Tgt, out var tp, out var tv)) { c.S = PlaneS.Cruise; return; } var q = B.Db.Torps[g.Torp]; float x = SeaM.Dist(c.P.X, c.P.Z, tp.X, tp.Z), v = c.V.Length(), drop = 780 + c.Id % 6 * 60; if (c.Leg == 0)
        {
            float a = c.Aim.X + c.Side * 1.05f; var p = tp + tv * (x / v) + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 2700; float e = SeaM.Dist(c.P.X, c.P.Z, p.X, p.Z); To(ref c, g, p, MathF.Max(35, MathF.Min(w.Alt, (x - 4200) * .16f)), MathF.Min(d.V * 1.1f, g.Vx * .8f), 3); if (e < 450 || x < 2300) { c.Leg = 1; c.T = 0; } return;
        }
        float run = MathF.Max(8, q.V > 0 ? q.V : 17), ti = 0; for (int k = 0; k < 3; k++) { var m = tp + tv * (ti + 1.2f); ti = SeaM.Dist(c.P.X, c.P.Z, m.X, m.Z) / run; } var at = tp + tv * (ti + 1.2f); var u = Norm(new Vector3(at.X - c.P.X, 0, at.Z - c.P.Z)); To(ref c, g, at, 26, MathF.Min(d.V, 82), 3); c.Look = c.T;
        float off = MathF.Abs(M0.Wrap(MathF.Atan2(u.X, u.Z) - MathF.Atan2(c.V.X, c.V.Z))); if (x < 420 || c.T > 90) { c.Aim = tp; if (c.Slot == 255) c.Load = 0; c.Leg = 0; c.Slot = 255; c.S = c.T > 90 || c.Drops > 0 ? PlaneS.Away : PlaneS.Attack; c.Drops++; c.T = 0; c.Aim = new Vector3(MathF.Atan2(c.P.X - tp.X, c.P.Z - tp.Z), 0, 0); return; } if (x > drop || off > .06f || c.P.Y > 75) return;
        var r = B.Rng(c.Id, Use.SeaPlane, 6); float er = .024f * Shake(c, w.Home) * (B.Fac[c.Fac].Navy?.TorpErr ?? 1) * r.Gauss(); var (sn, cs) = MathF.SinCos(MathF.Atan2(u.X, u.Z) + er); float fv = Flat(c.V); ref var o = ref B.Torps.Add(new Torp { P = c.P + new Vector3(0, -2, 0), V = new Vector3(sn * fv, MathF.Min(0, c.V.Y), cs * fv), Def = g.Torp, Fac = c.Fac, Ship = -1, Tgt = w.Tgt }); B.Say(EvT.TorpGo, c.P, -1, o.Id, g.Torp, fac: c.Fac); c.Load--; if (c.Load <= 0) { c.S = PlaneS.Away; c.T = 0; c.Aim = tp; }
    }

    // ---- 机载反舰导弹：低空摸到射程里，一枚接一枚放出去就回头；要人盯着的跟着飞一会儿 ----
    static float AsmInterval(SeaMsl m) => m.Seek <= 0 ? 4 : 1.1f;
    void Asm(ref Craft c, PlaneDef d, in Pf g, SkyWing w)
    {
        if (w.Do != Job.Hit || !Where(c, w.Tgt, out var tp, out var tv)) { c.S = PlaneS.Cruise; return; }
        var m = B.Db.Msls[g.Asm];
        To(ref c, g, tp, m.Seek <= 0 ? 600 : 120, d.V, 3);
        c.Aim = tp;
        float x = SeaM.Dist(c.P.X, c.P.Z, tp.X, tp.Z);
        if (x < m.Min)
        {
            // 僚机切弯、射线被岛遮住或跟踪中断，错过了发射窗口。仍带弹的飞机重组再进一次。
            c.S = c.Drops++ == 0 ? PlaneS.Cruise : PlaneS.Away;
            c.T = 0;
            return;
        }
        if (c.Wait > 0 || x > MathF.Min(.88f * m.Range, 27000)) return;
        if (!SurfaceTarget(c.Fac, w.Tgt, 60)) return;
        float off = MathF.Abs(M0.Wrap(MathF.Atan2(tp.X - c.P.X, tp.Z - c.P.Z) - c.Dir));
        if (off > .35f || Behind(c.P, tp, m)) return;
        Fire(ref c, m, g.Asm, w.Tgt, tp + tv * (x / m.V), x);
        c.Load--; c.Wait = AsmInterval(m);
        if (c.Load <= 0 && m.Seek > 0) { c.S = PlaneS.Away; c.T = 0; }
    }
    // 照海图看，从这儿贴着水面打过去中间有没有岛挡着。飞得高的从上头过
    bool Behind(Vector3 p, Vector3 to, SeaMsl m) => B.Map.Any && B.Map.Hit(new Vector3(p.X, MathF.Max(m.Cruise, 6), p.Z), new Vector3(to.X, MathF.Max(m.Cruise, 6), to.Z), out _);
    void Fire(ref Craft c, SeaMsl m, short def, int tgt, Vector3 aim, float x)
    {
        var u = Norm(c.V.LengthSquared() > 100 ? c.V : aim - c.P); var sx = Norm(new Vector3(u.Z, 0, -u.X)); var N = B.Fac[c.Fac].Navy; ref var q = ref B.Msls.Add(Make(m, def, c.P + sx * ((c.Load & 1) == 0 ? 2.4f : -2.4f) + new Vector3(0, -1.5f, 0), c.V + u * 15, MathF.Atan2(aim.X - c.P.X, aim.Z - c.P.Z), new Vector3(aim.X, 0, aim.Z), c.Fac, -1, c.Id, -1, tgt, B.Rng(c.Id, Use.SeaMsl, 8), x, N?.MslOk ?? 1)); q.T = 2;
        // 飞机发射时事件没有舰号。感知系统下一步才更新，首帧也要让己方看到发射。
        q.Seen = (byte)(1 << B.Fac[c.Fac].Team);
        ref var e = ref Told(EvT.MslGo, c.P, -1, q.Id, def, c.Fac); e.V = u * m.V;
    }
    ref Ev Told(EvT t, Vector3 p, int a, int b, int c, byte fac, float f = 0, float g = 0) { B.Say(t, p, a, b, c, f, g, fac: fac); return ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(B.Events)[^1]; }

    // ---- 空战 ----
    // 挑一架敌机：近的、带着弹来打我们船的先打，已经有两架追着的不凑热闹
    int Pick(in Craft c, PlaneDef d, in Pf g, SkyWing w, float far)
    {
        int t = B.Fac[c.Fac].Team, best = 0; float bs = far; var h = B.Ships[c.Home].P; if (w is { Fixed: true }) { h.X = w.X; h.Z = w.Z; } for (int i = 0; i < _planeN; i++) { ref var f = ref _f[i]; if (f.Team == t || ((f.Seen | f.Eyed) >> t & 1) == 0) continue; ref var q = ref B.Planes.A[f.Idx]; if (q.Dead || q.S == PlaneS.Fall) continue; float x = Vector3.Distance(f.P, c.P); if (x > far) continue; bool armed = q.Load > 0 && q.Role != 0; if (w != null && w.Do == Job.Patrol && SeaM.Dist(f.P.X, f.P.Z, h.X, h.Z) > (d.Jet ? 70000 : 24000)) continue; float k = x * (armed ? .6f : 1) * (1 + .7f * _onP[f.Idx]); if (_onP[f.Idx] >= 2 && x > 1500) continue; if (q.Foe > 0 && x < 3500 && B.Planes.Find(q.Foe) is >= 0 and var mate && B.Fac[B.Planes.A[mate].Fac].Team == t && B.Planes.A[mate].Id != c.Id) k *= .4f; if (k < bs) { bs = k; best = f.Id; } } return best;
    }
    void Dog(ref Craft c, int i, PlaneDef d, in Pf g, SkyWing w)
    {
        const float dt = SeaC.DT; int j = FindF(c.Foe, false); int t = B.Fac[c.Fac].Team; if (j < 0) { c.Foe = -1; c.S = w == null ? PlaneS.Home : PlaneS.Cruise; Steer(ref c, g, Heading(c.Dir), d.V, 2); return; } ref var f = ref _f[j]; ref var q = ref B.Planes.A[f.Idx]; var e = f.P - c.P; float x = e.Length(); if (q.Dead || q.S == PlaneS.Fall || ((f.Seen | f.Eyed) >> t & 1) == 0 && x > 2500 || x > (d.Jet ? 60000 : 16000) || c.A1 + c.A2 == 0 && c.Gun <= 0 || c.Hurt > 0 && B.Tick - c.TailAt > 40) { c.Foe = -1; c.S = w == null || c.A1 + c.A2 == 0 && c.Gun <= 0 || c.Hurt > 0 ? PlaneS.Home : PlaneS.Cruise; Steer(ref c, g, Heading(c.Dir), d.V, 2); return; }
        if (Turn(c.Id, 20) && x > 500 && Pick(c, d, g, w, 3500) is > 0 and var other && other != c.Foe && B.Rng(c.Id, Use.SeaPlane, 32).P(.5f)) c.Foe = other;                  // 有伙伴被咬住了就去解围
        var fw = Norm(c.V); var u = e / MathF.Max(1, x); float v = c.V.Length(), cosOff = Vector3.Dot(fw, u); if (x < 700 && cosOff > .85f && Vector3.Dot(Norm(f.V), u) > .35f) { q.Tail = c.Id; q.TailAt = B.Tick; } if (c.Wait <= 0 && x > 520 && cosOff > .913f) { if (c.A1 > 0 && Aam(ref c, g.M1, ref f, j, x, u)) c.A1--; else if (c.A2 > 0 && Aam(ref c, g.M2, ref f, j, x, u)) c.A2--; }
        float shot = MathF.Max(g.Sec, g.Sec2) - c.Gun; bool g1 = shot < g.Sec, g2 = g.Gun2 != null && shot < g.Sec2, gun = g.Gun != null && c.Gun > 0; float shell = gun ? (g1 || !g2 ? g.Gun : g.Gun2).Tof(x) : 1; Vector3 want; if (x < 900 && gun) want = e + (f.V - c.V * 0) * shell; else want = e + f.V * MathF.Min(12, x / MathF.Max(60, v) * .6f); if (x < 70 && cosOff > .7f) want = fw + new Vector3(0, .5f, 0); if (!gun && x < 1200) want = fw * 100 - u * 60 + new Vector3(0, 20, 0); float my = d.Turn, his = B.Db.Planes[f.Def].Turn;                  // 转不过人家的不跟他死绕：速度掉到最快的六成就少拉一点杆，把速度留着
        if (Break(ref c, fw, out var br) && !(x < 250 && cosOff > .985f)) want = br; if (c.P.Y < 120 && want.Y < 0) want.Y = MathF.Max(want.Y, -c.P.Y * .2f); Steer(ref c, g, want, g.Vx, !d.Jet && my < his * .93f && v < .62f * d.VMax && cosOff < .8f ? 2.3f : g.G * .85f);
        // 开炮：机头对着提前点才打。打中几发看露出多大、手稳不稳、差多少
        if (gun && x < (d.Jet ? 550 : 380)) { var a = Norm(e + (f.V - c.V) * shell * .0f + f.V * shell); fw = Norm(c.V); float off = MathF.Acos(Cl(Vector3.Dot(fw, a), -1, 1)); if (off < .11f) { c.Gun -= dt; var N = B.Fac[c.Fac].Navy; float sg = (d.Jet ? .008f : .011f) / MathF.Max(.4f, (N?.Pilot ?? 1) * (N?.Dog ?? 1)); if (g1) Shoot1(ref q, f, a, g.Gun, g.Rate * dt, x, sg, off * .55f, c.Id, c.Id, 9); if (g2) Shoot1(ref q, f, a, g.Gun2, g.Rate2 * dt, x, sg, off * .55f, c.Id, c.Id, 10); } }
        // 后座机枪手还手
        var qd = B.Db.Planes[f.Def]; if (x < 420 && qd.Crew > 1 && !qd.Jet && !qd.Heli && q.Role != 0) { ref var qg = ref _pf[f.Def]; if (qg.Tail != null && Vector3.Dot(Norm(f.V), u) > .3f) { Fl me = default; me.V = c.V; me.Front = g.Area * .16f; me.Side = g.Area * .35f; me.Top = g.Area; Shoot1(ref c, me, -u, qg.Tail, qg.TailRate * dt * .5f, x, .034f, 0, q.Id, q.Id, 11); } }     // 手把的机枪，一半时间在打
    }
    // 尾巴被咬住了：往他那边急转，够高就往下扎，让他对不准；看不看得见后面有人，看老练不老练
    bool Break(ref Craft c, Vector3 fw, out Vector3 want)
    {
        want = default; if (B.Tick - c.TailAt > 25 || c.Tail <= 0 || c.TailAt == 0) return false; int j = B.Planes.Find(c.Tail); if (j < 0) return false; ref var o = ref B.Planes.A[j]; var e = o.P - c.P; float x = e.Length(); if (x > 900 || Vector3.Dot(e, fw) > 0) return false; float skill = B.Fac[c.Fac].Navy?.Pilot ?? 1; if (!new Rand(B.Seed, B.Tick / 30, c.Id, Use.SeaPlane, 31).P(MathF.Min(.95f, .72f * skill))) return false;

        var side = new Vector3(fw.Z, 0, -fw.X); float s = Vector3.Dot(e, side) >= 0 ? 1 : -1; want = fw * .35f + side * s + new Vector3(0, c.P.Y > 900 ? -.32f : .05f, 0); return true;
    }
    void Shoot1(ref Craft q, in Fl f, Vector3 u, GunP p, float n, float x, float sig, float off, int by, int key, int use)
    {
        float a = Area(f, u), s2 = (sig * sig + p.Disp * p.Disp) * x * x + a * .16f, m = off * x, l = n * MathF.Min(1, a / (C.TAU * s2)) * MathF.Exp(-m * m / (2 * s2)); if (l < 1e-5f) return; var r = B.Rng(key, Use.SeaFuse, use); int h = Poisson(l, ref r); if (h == 0) return; float v = p.Vel(x), one = (p.He + .5f * p.A.M * v * v) / E0, e = 0; for (int k = 0; k < h; k++) e += one * -MathF.Log(1 - r.F()); q.Take += e; q.By = by;
    }
    // 机枪打中的先记着，这一步大家都开完枪再一起算：同时开火的两架可以同归于尽
    void Struck() { int n = B.Planes.N; for (int i = 0; i < n; i++) { ref var c = ref B.Planes.A[i]; if (c.Take <= 0) continue; float e = c.Take; c.Take = 0; Harmed(ref c, e, -1, c.By); } }
    bool Aam(ref Craft c, short def, ref Fl f, int fi, float x, Vector3 u)
    {
        if (def < 0 || _on[fi] >= 2) return false; var m = B.Db.Msls[def]; float tail = Vector3.Dot(Norm(f.V), u), reach = m.Range * (tail > 0 ? .75f - .4f * tail : .75f - .1f * tail); if (x > reach || x < MathF.Max(520, m.Min * .6f) || m.Tail && tail < .5f || tail < .1f && NeedsHot(m) && f.V.LengthSquared() < 330 * 330) return false; var r = B.Rng(c.Id, Use.SeaMsl, 9 + def); c.Wait = 3 + 2 * r.F(); _on[fi]++; var fw = Norm(c.V);
        ref var q = ref B.Msls.Add(new Msl { Sam = true, Seen = (byte)(1 << B.Fac[c.Fac].Team), P = c.P + new Vector3(0, -1.5f, 0), V = c.V + fw * 20, Def = def, Fac = c.Fac, Ship = -1, Plane = c.Id, Mount = -1, Tgt = -1, TgtMsl = -1, TgtPlane = f.Id, Aim = f.P, Fuel = m.Burn, Far = 1.3f * m.Range, Dir = c.Dir, Hp = 1, Dud = !r.P(m.Reli) }); ref var e = ref Told(EvT.MslGo, c.P, -1, q.Id, def, c.Fac, 1); e.V = fw * m.V; return true;
    }

    // 这块甲板收不收得下这种飞机：直升机、垂直起降的要有落点；滑着落的要有拦阻索（直升机母舰、垂直起降母舰没有）；喷气机要本来就收喷气机的甲板
    static bool Takes(SkyDeck k, PlaneDef d) => k.Pad ? d.Heli : d.Heli || d.Vtol ? k.Spots.Length > 0 : !k.Vert && (k.Jets || !d.Jet);
    // ---- 回家 ----
    // 母舰没了、甲板炸坏了：找一条收得了的友舰
    void Rehome(ref Craft c, PlaneDef d)
    {
        int best = -1; float bs = 1e9f; int t = B.Fac[c.Fac].Team; foreach (int i in _decks) { var k = _dk[i]; if (!k.Ok || i == c.Home || B.TeamOf(k.S) != t || !Takes(k, d)) continue; float x = SeaM.Dist(c.P.X, c.P.Z, k.S.P.X, k.S.P.Z) + (k.Pad ? 20000 : 0); if (x < bs) { bs = x; best = i; } } if (best < 0) return; int g = -1; var a = _dk[c.Home]; var b = _dk[best]; for (int i = 0; i < b.G.Length; i++) if (b.G[i].Def == c.Def) g = i; if (c.S is PlaneS.Land or PlaneS.Circle) Off(ref c); if (c.Grp < a.G.Length) a.G[c.Grp].Moved++; if (g < 0) { int m = b.G.Length; Array.Resize(ref b.G, m + 1); b.G[m] = new Kind { Def = c.Def, Role = c.Role, Rest = new float[64] }; g = m; } b.G[g].All++; c.Home = best; c.Grp = (byte)g; if (c.S is PlaneS.Land or PlaneS.Circle) { c.S = PlaneS.Home; c.Leg = 0; }
    }
    void CallIn(SkyDeck k)
    {
        // 快没油的、受了伤的先下，别的谁离进场口近谁先
        var gate = k.S.A.O - Heading(k.S.P.Dir + k.LandDir) * 3000; int at = -1; float bs = 1e9f; for (int i = 0; i < B.Planes.N; i++) { ref var c = ref B.Planes.A[i]; if (c.Dead || c.Home != k.S.Id) continue; if (c.S != PlaneS.Circle) continue; float q = (c.Fuel < 400 ? -20000 : 0) - c.Hurt * 9000 + SeaM.Dist(c.P.X, c.P.Z, gate.X, gate.Z); if (q < bs) { bs = q; at = i; } } if (at < 0) return; { ref var c = ref B.Planes.A[at]; var d = B.Db.Planes[c.Def]; bool up = d.Heli || d.Vtol; if (k.Pad) { int cell = -1; for (int i = 0; i < k.C.Length; i++) if (k.C[i].Who == 0) { cell = i; break; } if (cell < 0) return; k.C[cell].Who = c.Id; c.Cell = cell; c.Aim = new Vector3(k.C[cell].X, k.Y, k.C[cell].Z); }
            else if (up) { int spot = -1; for (int i = 0; i < k.Spots.Length; i++) { var p = k.Spots[(i + c.Id) % k.Spots.Length]; bool used = false; for (int j = 0; j < B.Planes.N; j++) { ref var o = ref B.Planes.A[j]; if (!o.Dead && o.Home == c.Home && o.S == PlaneS.Land && o.Id != c.Id && SeaM.Dist(o.Aim.X, o.Aim.Z, p.X, p.Z) < d.Span) used = true; } if (!used && FreeAt(k, c.Id, p.X, p.Z, 0, MathF.Max(d.Span, _pf[c.Def].Len) * .5f, d.Span * .5f)) { c.Aim = p; spot = i; break; } } if (spot < 0) return; c.Cell = -1; }
            if (!up && !Slot(k, ref c, d)) return; c.S = PlaneS.Land; c.Leg = 0; c.T = 0; k.LandNext = B.T + (up ? 22 : 8) / Pace(k); }
    }
    // 排落地的钟点：一架隔一架至少二十几秒；来得太早的，把进场的直线拉长一截
    bool Slot(SkyDeck k, ref Craft c, PlaneDef d)
    {
        ref var g = ref _pf[c.Def]; float dir = k.S.P.Dir + k.LandDir, va = 1.22f * g.Vs + 1, v1 = MathF.Max(va * 1.25f, .7f * d.V), v2 = MathF.Max(12, va - Vector3.Dot(k.S.Vel, Heading(dir))), gate = d.Jet ? 3500 : 1700; var p = k.S.A.World(k.Touch) - Heading(dir) * gate; float eta = SeaM.Dist(p.X, p.Z, c.P.X, c.P.Z) / v1 + 8 + gate / v2, at = MathF.Max(k.SlotAt + (d.Jet ? 38 : 27) / Pace(k), B.T + eta), ext = (at - B.T - eta) / (1 / v1 + 1 / v2); if (ext > 5000) return false; k.SlotAt = at; c.Look = at; c.Run = gate + ext; return true;
    }
    void Land(ref Craft c, PlaneDef d, in Pf g, SkyDeck k)
    {
        if (!k.Ok) { Off(ref c); c.S = PlaneS.Circle; Orbit(ref c, g, k.S.P.X, k.S.P.Z, 2500, 300, d.V * .8f); return; } if (d.Vtol) { LandUp(ref c, d, k); return; } var s = k.S; float dir = s.P.Dir + k.LandDir, v = c.V.Length(), va = 1.22f * g.Vs + 1; var o = s.A.World(k.Touch); var h = Heading(dir); var lf = new Vector3(h.Z, 0, -h.X); var e = c.P - o; float a = -(e.X * h.X + e.Z * h.Z), lat = e.X * lf.X + e.Z * lf.Z, gate = d.Jet ? 4200 : 2300; 
        if (c.Leg <= 1) { gate = c.Run; var p = o - h * gate; float l = SeaM.Dist(p.X, p.Z, c.P.X, c.P.Z); p += s.Vel * MathF.Min(60, l / v); To(ref c, g, p, d.Jet ? 60 + gate * .055f : 30 + gate * .06f, MathF.Max(va * 1.25f, l > 900 ? d.V * .7f : 0), 2.5f); if (l < 260 + v * 2 || c.Leg == 1 && MathF.Abs(lat) < 60 && a > gate * .5f) c.Leg = 2; if (c.T > 300) { c.S = PlaneS.Circle; c.Leg = 0; } return; }
        if (c.Leg == 2)
        {
            float look = MathF.Min(MathF.Max(110, v * (a > 1200 ? 6 : 3.5f)), a * .7f + 12), slope = d.Jet ? .061f : .072f, m = MathF.Max(0, a - look); var p = o - h * m; float tl = (a - m) / MathF.Max(15, v - Vector3.Dot(s.Vel, h)); p += s.Vel * tl; p.Y = o.Y + 1.4f + m * slope; var want = p - c.P; float left = c.Look - B.T, vw = a > 600 ? Cl(a / MathF.Max(4, left) + Vector3.Dot(s.Vel, h), va, va * 1.35f) : va; Steer(ref c, g, want, vw, a > 700 ? 3 : 2); if (a > c.Run * 1.6f + 900 || c.T > 420) { Off5(ref c, 1); return; }
            if (a < 220 && a > 25 && !RunwayClear(k, c.Id) || a < 260 && MathF.Abs(lat) > 9 + a * .08f || k.S.Air.Busy > 20 && a < 300) { Off5(ref c, !RunwayClear(k, c.Id) ? 2 : k.S.Air.Busy > 20 ? 3 : 4); return; } e = c.P - o; a = -(e.X * h.X + e.Z * h.Z); if (a > 2) return;
            lat = e.X * lf.X + e.Z * lf.Z; if (B.T - k.TrapAt < 3 || !RunwayClear(k, c.Id) || MathF.Abs(lat) > 5.5f || c.P.Y - o.Y > 7 || c.P.Y - o.Y < -4 && !B.Rng(c.Id, Use.SeaDeck, 5).P(.5f)) { Off5(ref c, B.T - k.TrapAt < 3 ? 5 : !RunwayClear(k, c.Id) ? 6 : MathF.Abs(lat) > 5.5f ? 7 : c.P.Y - o.Y > 7 ? 8 : 9); return; }
            var r = B.Rng(c.Id, Use.SeaDeck, 6); float bad = (.008f + .07f * c.Hurt + .025f * B.Env.Night + .01f * MathF.Max(0, B.Env.Waves.Hs - 2)) / MathF.Max(.5f, B.Fac[c.Fac].Navy?.Pilot ?? 1); if (r.P(bad)) { B.Say(EvT.Trap, c.P, s.Id, c.Id, c.Def, 1, fac: c.Fac); s.Air.Busy = 100; Lose(ref c, -1, EvT.PlaneLost); c.Dead = true; ref var b = ref B.Main.Hurt(s.Id, HarmK.Heat, Weap.Self, -1, 255, 1.5e4f); b.P = k.Touch; return; } if (r.P(.05f)) { Off5(ref c, 10); return; }                          // 没挂上索，拉起来再来
            float rs = MathF.Max(8, v - Vector3.Dot(s.Vel, h)); k.TrapAt = B.T; c.S = PlaneS.Taxi; c.Leg = 9; c.Cell = -1; c.DeckP = new Vector3(k.Touch.X + lat * MathF.Cos(k.LandDir), k.Y, k.Touch.Z - lat * MathF.Sin(k.LandDir)); c.DeckDir = k.LandDir; c.Look = rs; c.Aim = new Vector3(rs * rs / (2 * k.Stop), 0, 0); c.Wing = -1; s.Air.Land++; s.Air.Busy = 5; B.Say(EvT.Trap, c.P, s.Id, c.Id, c.Def, 0, fac: c.Fac); return;
        }
        // 复飞：往上往前，绕回去重新排
        Steer(ref c, g, Heading(dir + .25f) + new Vector3(0, .12f, 0), va * 1.3f, 2); if (c.T > 14) { c.S = PlaneS.Circle; c.Leg = 0; }
    }
    // 复飞；为什么：1 飞过头了 2 跑道没清 3 甲板出了事 4 没对正 5 前一架刚落 6 临落跑道又占了 7 偏了 8 高了 9 低了 10 没挂上
    public readonly int[] Waves = new int[11];
    void Off5(ref Craft c, int why) { c.Leg = 5; c.T = 0; Waves[why]++; }
    // 正在挪的那架剩下的路还压着跑道吗
    bool StillHot(SkyDeck k) { int j = B.Planes.Find(k.Mov); if (j < 0) return false; float hw = HalfOf(B.Planes.A[j]), hl = _pf[B.Planes.A[j].Def].Len * .5f; for (int i = Math.Max(0, (int)k.MovS); i < k.MovN; i += 3) if (OnStrip(k, k.Px[i], k.Pz[i], Across(k, k.Pd[i], hl, hw))) return true; return OnStrip(k, k.Px[k.MovN - 1], k.Pz[k.MovN - 1], hw); }
    bool RunwayClear(SkyDeck k, int me) { if (k.Mov != 0 && k.Hot && StillHot(k)) return false; for (int i = 0; i < k.OnN; i++) { ref var o = ref B.Planes.A[k.On[i]]; if (o.Dead || o.Id == me) continue; if (OnStrip(k, o.DeckP.X, o.DeckP.Z, HalfOf(o))) return false; if (o.S == PlaneS.Taxi && o.Leg == 2 && k.Angled) { var h = Heading(o.DeckDir) * MathF.Max(0, o.Gun); if (StripBox(k, o.DeckP.X + h.X * .5f, o.DeckP.Z + h.Z * .5f, o.DeckDir, h.Length() * .5f, HalfOf(o))) return false; } } foreach (ref var l in k.L.AsSpan()) if (!k.Angled && l.St != 0 && l.Y > .3f) { int i = (int)System.Runtime.CompilerServices.Unsafe.ByteOffset(ref k.L[0], ref l) / System.Runtime.CompilerServices.Unsafe.SizeOf<Lift>(); if (OnStrip(k, k.D.Lifts[i].X, k.D.Lifts[i].Z, 0)) return false; } return true; }
    // 垂直降落：从船尾方向慢慢追上来，悬在那一点上面，再落下去
    void LandUp(ref Craft c, PlaneDef d, SkyDeck k)
    {
        if (!k.Ok) { Off(ref c); c.S = PlaneS.Circle; c.Leg = 0; c.T = 0; return; }
        var s = k.S; var spot = c.Aim; var over = s.A.World(spot); float far = SeaM.Dist(c.P.X, c.P.Z, over.X, over.Z), hi = k.Pad ? 14 : 18; if (c.Leg == 0) { var back = Heading(s.P.Dir); var p = over - back * (k.Pad ? 70 : 60) + new Vector3(back.Z, 0, -back.X) * (k.Pad ? 0 : k.HalfW + 18); p.Y = over.Y + hi + (far > 600 ? 40 : 0); float x = SeaM.Dist(c.P.X, c.P.Z, p.X, p.Z); Hover(ref c, d, p, s.Vel, d.Heli ? d.V : MathF.Min(d.V, 120)); if (x < 14 && c.P.Y - over.Y < hi + 12) c.Leg = 1; if (c.T > 500) { Off(ref c); c.S = PlaneS.Circle; c.Leg = 0; } return; }
        bool ok = k.Pad ? k.S.Air.Busy < 20 : B.T - k.TrapAt > 1 && FreeAt(k, c.Id, spot.X, spot.Z, 0, MathF.Max(d.Span, _pf[c.Def].Len) * .5f, d.Span * .5f, .1f) && !OnWay(k, spot.X, spot.Z, MathF.Max(d.Span, _pf[c.Def].Len) * .5f, d.Span * .5f); var q = over + new Vector3(0, far < 1.8f && ok ? 0 : 7, 0); Hover(ref c, d, q, s.Vel, 9, s.P.Dir); if (!ok && c.T > 200) { Off(ref c); c.S = PlaneS.Circle; c.Leg = 0; return; } if (far > 2.2f || c.P.Y - over.Y > .6f || !ok) return;
        k.TrapAt = B.T; c.S = PlaneS.Deck; c.Leg = 7; c.Wait = 0; c.DeckP = spot; c.DeckDir = 0; c.Wing = -1; if (!k.Pad) c.Cell = -1; c.Pitch = c.Bank = 0; s.Air.Land++; B.Say(EvT.Trap, c.P, s.Id, c.Id, c.Def, 0, fac: c.Fac);
    }

    // ---- 直升机 ----
    void Helo(ref Craft c, PlaneDef d, in Pf g, SkyWing w, SeaShip h, float home)
    {
        const float low = 45; switch (c.S)
        {
            case PlaneS.Climb: { var f = Heading(M0.Wrap(h.P.Dir + 1.2f)); Hover(ref c, d, c.P + f * 60 + new Vector3(0, 25, 0), h.Vel, 12); if (c.T > 8) { c.S = PlaneS.Cruise; c.Leg = 0; c.Look = 0; } return; }
            case PlaneS.Home: { var p = new Vector3(h.P.X, 0, h.P.Z) - Heading(h.P.Dir) * 350; p.Y = 60; Hover(ref c, d, p, h.Vel, d.V * 1.1f); if (home < 700) { c.S = PlaneS.Circle; c.Leg = 0; } return; }
            case PlaneS.Circle: { float a = B.T * .02f + c.Id; Hover(ref c, d, new Vector3(h.P.X, 0, h.P.Z) - Heading(h.P.Dir) * 420 + new Vector3(MathF.Sin(a) * 120, 55 + c.Id % 4 * 15, MathF.Cos(a) * 120), h.Vel, 25); return; }
            case PlaneS.Land: LandUp(ref c, d, _dk[c.Home]); return;
        }
        if (w == null || w.Do == Job.Home || c.Fuel < 500) { c.S = PlaneS.Home; c.Leg = 0; Hover(ref c, d, c.P + new Vector3(0, 20, 0), default, 10); return; }
        int t = B.Fac[c.Fac].Team; if (w.Do == Job.Hit && c.A1 > 0 && g.Asm >= 0) { if (Where(c, w.Tgt, out var tp, out var tv)) { var m = B.Db.Msls[g.Asm]; float x = SeaM.Dist(c.P.X, c.P.Z, tp.X, tp.Z); var u = Norm(new Vector3(tp.X - c.P.X, 0, tp.Z - c.P.Z)); Hover(ref c, d, tp - u * (.75f * m.Range) + new Vector3(0, 70, 0), default, d.V, MathF.Atan2(u.X, u.Z)); if (c.Wait <= 0 && x < .85f * m.Range && x > m.Min && SurfaceTarget(c.Fac, w.Tgt, 20) && MathF.Abs(M0.Wrap(MathF.Atan2(u.X, u.Z) - c.Dir)) < .4f) { Fire(ref c, m, g.Asm, w.Tgt, tp + tv * (x / m.V), x); c.A1--; c.Wait = 6; } return; } w.Do = Job.Hunt; w.Tgt = -1; }
        if (w.Do == Job.Hit && (c.A1 == 0 || g.Asm < 0)) { bool busy = false; for (int i = 0; i < B.Msls.N; i++) if (B.Msls.A[i].Plane == c.Id && !B.Msls.A[i].Dead) busy = true; if (busy) { Hover(ref c, d, c.P, default, 5); return; } c.S = PlaneS.Home; Hover(ref c, d, c.P, default, 5); return; }
        if (w.Do is Job.Guard or Job.Patrol) { float a = B.T * .012f + c.Slot * 2, r = 1200; var o = w.Do == Job.Guard && w.Tgt >= 0 ? new Vector3(B.Ships[w.Tgt].P.X, 0, B.Ships[w.Tgt].P.Z) : new Vector3(w.X, 0, w.Z); Hover(ref c, d, o + new Vector3(MathF.Sin(a) * r, 110, MathF.Cos(a) * r), default, d.V); return; }
        if (w.Do == Job.Hunt && !w.Own && w.Tgt < 0 && c.A1 > 0 && g.Asm >= 0 && (B.Tick + c.Id * 3) % 30 == 0 && c.S != PlaneS.Dip && Mark(c.Fac, c.P, 3, d, c.Home, true) is >= 0 and var boat) { w.Do = Job.Hit; w.Tgt = boat; Hover(ref c, d, c.P, default, d.V); return; }                         // 没有潜艇、看见了小艇：带着小导弹就去打
        // 搜潜：有接触就过去，没有就在母舰前面走几个点，吊下声呐听一分钟
        int sub = -1; if (w.Tgt >= 0 && B.Of(t, w.Tgt) is var q0 && q0.Sub && B.Fresh(q0, 260) && B.Ships[w.Tgt].Fights) sub = w.Tgt; else if ((B.Tick + c.Id) % 20 == 0 || w.Tgt >= 0) { sub = SubNear(t, c.P, d.V > 58 ? 16000 : 9000); w.Tgt = sub; }
        if (sub >= 0)
        {
            ref var q = ref B.Of(t, sub); var p = new Vector3(q.X, low, q.Z); float x = SeaM.Dist(c.P.X, c.P.Z, q.X, q.Z); bool hot = B.Fresh(q, 12); if (c.Load > 0 && hot && x < 900 + (d.DipSonar > 0 ? 400 : 0) && c.Wait <= 0)
            {
                var u = Norm(new Vector3(q.X - c.P.X, 0, q.Z - c.P.Z)); ref var o = ref B.Torps.Add(new Torp { P = c.P + new Vector3(0, -2, 0), V = u * MathF.Max(10, Flat(c.V)), Def = g.Torp, Fac = c.Fac, Ship = -1, Tgt = sub }); B.Say(EvT.TorpGo, c.P, -1, o.Id, g.Torp, fac: c.Fac); c.Load--; c.Wait = 45; if (c.S == PlaneS.Dip) c.S = PlaneS.Cruise; return;
            }
            if (c.Load <= 0 && c.Wait < 20 && !hot) { c.S = PlaneS.Home; return; } if (d.DipSonar > 0 && (!hot || c.Wait > 0) && x < 1500) { Dip(ref c, d, 25); return; } if (c.S == PlaneS.Dip && hot && c.Load > 0) c.S = PlaneS.Cruise; Hover(ref c, d, p, default, d.V); return;
        }
        if (c.Load <= 0) { c.S = PlaneS.Home; return; } if (c.S == PlaneS.Dip) { Dip(ref c, d, 60); return; } var hp = w.Fixed ? new Vector3(w.X, 0, w.Z) : new Vector3(h.P.X, 0, h.P.Z); if (c.Leg == 0 || SeaM.Dist(c.P.X, c.P.Z, c.Aim.X, c.Aim.Z) < 80) { if (c.Leg == 1 && d.DipSonar > 0) { c.S = PlaneS.Dip; c.Look = 0; Dip(ref c, d, 60); return; } var r = B.Rng(c.Id, Use.SeaPlane, 11); c.Leg = 0; for (int q = 0; q < 6 && c.Leg == 0; q++) { float a = h.P.Dir + (r.F() - .5f) * (2.4f + q * .7f), far = w.Fixed ? 1500 * r.F() : 2600 + 2800 * r.F(); c.Aim = hp + Heading(a) * far; if (!B.Map.Any || B.Map.Depth(c.Aim.X, c.Aim.Z) > 12) c.Leg = 1; } if (c.Leg == 0) c.Aim = hp; } Hover(ref c, d, new Vector3(c.Aim.X, d.DipSonar > 0 ? 60 : 120, c.Aim.Z), default, d.V);
    }
    // 悬在十五米高，声呐吊进水里。真听的是探测那一组
    void Dip(ref Craft c, PlaneDef d, float sec) { if (c.S != PlaneS.Dip) { c.S = PlaneS.Dip; c.Look = 0; } Hover(ref c, d, new Vector3(c.P.X, 15, c.P.Z), default, 3); if (c.P.Y < 22) c.Look += SeaC.DT; if (c.Look > sec) { c.S = PlaneS.Cruise; c.Leg = 0; c.Look = 0; } }
}
