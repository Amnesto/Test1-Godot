using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 全部导弹：谁打的都归这里管——步兵、炮组、车辆、直升机、飞机、防空车。弹体是 Phys 里一发真的弹丸，照样撞地、撞墙、撞车；这里只管每刻往哪儿拐、飞多快。
// 射手得一直盯着目标：被压得抬不起头、车动了、看不见了，导弹就丢。红外弹追尾喷口，会被热焰弹骗走。
// 反坦克导弹打中打不中看误差、地形和目标的大小；防空导弹能不能咬住，按网页版的条件（机型、方位、距离）抽签，咬住了也只是飞到跟前，炸成什么样看破片
public sealed class Missiles : ISystem
{
    public sealed class Round
    {
        public float Lift;
        public int Id, Un, Man, Focus = -1, Plane = -1, Arm = -1, Tgt = -1, TPl = -1; public MslDef M; public AmmoDef A; public Vector3 O; public float T0, V, H, El, Ex, Ey, D0, Lost, FailT, B, Wa, Wb, Ax, Ay, Az; public bool Wild, Past, Ok, Hit, See = true, Air; public Vector3 Off; public float Wx, Wy, Wz;   // Plane 从哪架飞机上打的；Arm 车上第几件武器；TPl 打哪架；Hit 咬住了；Ok 不是哑弹
    }
    public readonly Battle B; public readonly List<Round> Live = []; readonly Dictionary<int, MslDef> _def = []; readonly List<(int Un, int Ammo, int Plane, int Tgt, int TPl, Vector3 P)> _want = [];
    // 每种导弹打了几发、命中几发：测试和统计用。命中指飞到目标身上炸了
    public readonly Dictionary<string, (int Shot, int Hit, int Wild)> Tally = [];
    public Missiles(Battle b) { B = b; foreach (var m in b.Db.Msl.Values) if (b.Ph.Missile(m.Key) is { } a) _def.TryAdd(a.Id, m); }
    public static Missiles Of(Battle b) { foreach (var s in b.Systems) if (s is Missiles v) return v; return null; }
    public MslDef DefOf(int ammo) => _def.GetValueOrDefault(ammo);

    // 步兵、炮组、车辆打一发导弹。只能在串行阶段调用；并行阶段往 U.Out.Shots 里放一发带制导的弹也一样，这里会认领。
    // targetMan：打飞机时是第几架（−1 自己挑最近的）。够不着、太近、看不见返回 false
    public static bool Launch(Battle b, Unit u, int man, string msl, Vector3 from, int targetUnit, int targetMan)
    {
        var S = Of(b); if (S == null || !b.Db.Msl.TryGetValue(msl, out var m) || b.Ph.Missile(msl) is not { } a || (uint)targetUnit >= (uint)b.Units.Count) return false; var e = b.Units[targetUnit]; if (!e.Here) return false; Vector3 to; int pl = -1; if (e.Air != null) { AirRec.Plane q = null; if (targetMan >= 0 && targetMan < e.Air.Planes.Count && e.Air.Planes[targetMan].On) q = e.Air.Planes[targetMan]; else { float bd = 1e9f; foreach (var p in e.Air.Planes) if (p.On && Vector3.Distance(p.Pos, from) is var dd && dd < bd) { bd = dd; q = p; } } if (q == null) return false; pl = q.I; to = q.Pos + new Vector3(0, 1, 0); } else if (e.Veh is { } v) { if (v.Dead) return false; to = v.Pos + new Vector3(0, v.Hh, 0); } else to = new(e.X, b.L.Y(e.X, e.Z) + 1, e.Z);
        float d = Vector3.Distance(to, from); if (d < m.R0 || d > m.R1 * 1.02f || !b.L.LosY(from.X, from.Z, from.Y, to.X, to.Z, to.Y + .5f)) return false; var n = to - from; float el = MathF.Atan2(n.Y, M0.Hyp(n.X, n.Z)) + (pl >= 0 ? .06f : .05f), h = MathF.Atan2(n.X, n.Z); n = new(MathF.Sin(h) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(h) * MathF.Cos(el)); S.Shoot(u, -1, m, a, from, n, 0, e.Id, pl, man); u.ShotT = b.T; if (man >= 0) { b.M.ShotT[man] = b.T; } return true;
    }
    // 飞机、车辆内部用：vp 是载机自己的速度
    public void Shoot(Unit u, int plane, MslDef m, AmmoDef a, Vector3 from, Vector3 dir, float vp, int tgt, int tpl, int man = -1)
    {
        B.Phys.Fire(new Shot { P = from, V = dir * (a.V0 * .4f + vp), Ammo = (short)a.Id, Man = man, Un = u.Id, Tgt = tgt, Fac = u.Fac, SkipVeh = -1, SkipBox = -1 }); _want.Add((u.Id, a.Id, plane, tgt, tpl, from)); B.Say(new Ev { T = EvT.Launch, P = from, V = dir, A = u.Id, B = man, C = a.Id, F = m.Ca > 0 ? m.Ca : 110, G = tpl >= 0 ? 1 : 0, Fac = u.Fac });
    }
    public bool Flying(int un, int arm) { foreach (var b in Live) if (b.Un == un && b.Arm == arm && !b.Wild) return true; return false; }
    // 这个阵营有几枚正冲着它去
    public int On(byte fac, int un, int plane) { int n = 0; foreach (var b in Live) if (!b.Wild && b.Tgt == un && (plane < 0 || b.TPl == plane) && B.Units[b.Un].Fac == fac) n++; foreach (var w in _want) if (w.Tgt == un && (plane < 0 || w.TPl == plane) && B.Units[w.Un].Fac == fac) n++; return n; }

    public void Start() { }
    public void Think() { }
    public void Move() { }
    public void Act() { }
    public void After()
    {
        foreach (var (id, s) in B.Phys.Born) Adopt(id, s); _want.Clear(); for (int k = Live.Count - 1; k >= 0; k--) { var m = Live[k]; int i = B.Phys.Find(m.Id); if (i < 0) { End(m); Live.RemoveAt(k); continue; } if (!Guide_(m, B.Phys.Live[i])) { B.Phys.Drop(m.Id); Count(m, false); Live.RemoveAt(k); } }
    }
    void Count(Round m, bool hit) { if (m.M.G == "fpv" && B.Units[m.Un].Brain is SquadBrain sq) sq.FpvDone(); var q = Tally.GetValueOrDefault(m.M.Key); Tally[m.M.Key] = (q.Shot + 1, q.Hit + (hit ? 1 : 0), q.Wild + (m.Wild ? 1 : 0)); if (m.Arm >= 0 && B.Units[m.Un].Veh is { } v) v.Wp[m.Arm].Left = 0; }
    // 弹没了：离目标够近就算命中
    void End(Round m)
    {
        bool hit = false; if (m.Tgt >= 0) { var e = B.Units[m.Tgt]; float c = MathF.Cos(m.El); var st = new Vector3(MathF.Sin(m.H) * c, MathF.Sin(m.El), MathF.Cos(m.H) * c) * (m.V * C.DT / 8); for (int k = 0; k <= 9 && !hit; k++) { var p = new Vector3(m.Wx, m.Wy, m.Wz) + st * k; if (e.Air != null) { if (m.TPl >= 0) { var q = e.Air.Planes[m.TPl]; hit = !m.Wild && Vector3.Distance(q.Pos, p) < 9; } } else if (e.Veh is { } v) { var w = v.Local(p); hit = MathF.Abs(w.X) < v.Hw + .5f && MathF.Abs(w.Z) < v.Hl + .5f && w.Y < v.Ty.Top + .5f && w.Y > -.5f; } else hit = M0.Hyp(m.Ax - p.X, m.Az - p.Z) < 5; } } Count(m, hit);
    }

    void Adopt(int id, in Shot s)
    {
        if (!_def.TryGetValue(s.Ammo, out var d) || s.Un < 0) return; var u = B.Units[s.Un]; var r = B.Rng(id, Use.Missile); var m = new Round { Id = id, Un = s.Un, Man = s.Man, Tgt = s.Tgt, M = d, A = B.Ph.Ammo[s.Ammo], O = s.P, T0 = B.T, B = r.F() * 9 }; for (int k = 0; k < _want.Count; k++) { var w = _want[k]; if (w.Un == s.Un && w.Ammo == s.Ammo && w.P == s.P) { m.Plane = w.Plane; m.TPl = w.TPl; _want.RemoveAt(k); break; } }
        float sp = MathF.Max(1, s.V.Length()); m.H = MathF.Atan2(s.V.X, s.V.Z); m.El = MathF.Asin(Math.Clamp(s.V.Y / sp, -1, 1)); var e = s.Tgt >= 0 && s.Tgt < B.Units.Count ? B.Units[s.Tgt] : null; m.Air = e?.Air != null; m.V = d.V * (d.G is "ir" or "cmd" ? .35f : .45f); if (m.Plane >= 0 && u.Air != null) m.V = MathF.Max(m.V, u.Air.Planes[m.Plane].V + 20); m.Ok = !r.P(d.F); m.FailT = .4f + 2.2f * r.F(); m.Wx = s.P.X; m.Wy = s.P.Y; m.Wz = s.P.Z;
        if (u.Brain is VehBrain v && s.Man < 0) for (int i = 0; i < v.V.W.Length; i++) if (v.V.W[i].K == 'r' && v.R.Wp[i].Left > 0 && !Flying(s.Un, i)) { m.Arm = i; break; }
        float G3(ref Rand q) => (q.F() + q.F() + q.F() - 1.5f) * 2; if (m.Air)
        {
            // 打飞机：出膛那一刻看条件定能不能咬住；热焰弹再抢掉一多半
            var A = e.Air; if (m.TPl < 0) { float bd = 1e9f; for (int k = 0; k < A.Planes.Count; k++) { var q0 = A.Planes[k]; if (!q0.On) continue; var w = q0.Pos - s.P; float l = w.Length(), sc = l * (2 - Vector3.Dot(w / MathF.Max(1, l), s.V / sp)); if (sc < bd) { bd = sc; m.TPl = k; } } } if (m.TPl < 0) { m.Wild = true; Live.Add(m); return; }
            var q = A.Planes[m.TPl]; var T = A.Ty; m.Hit = r.P(Chance(d, T, q, s.P, u.Sup)); if (d.G == "ir" && q.Flr > 0) { q.Flr--; B.Say(new Ev { T = EvT.Flare, P = q.Pos, V = q.Vel, A = e.Id, B = q.I, F = 6, Fac = e.Fac }); if (m.Hit && !r.P(d.Asp ? .25f : .48f)) m.Hit = false; } m.Off = new(G3(ref r) * 24, -14 - r.F() * 16, G3(ref r) * 24); q.FkT = B.T;
        }
        else { float mv = MathF.Min(1, (e?.Speed ?? 0) / 4), ac = (1 + u.Sup * .012f) * (s.Man < 0 && u.Veh != null && u.Brain is VehBrain vb && m.Arm >= 0 ? 1.25f - .25f * vb.R.Man(vb.T.SeatOf[m.Arm], B.T) : 1); m.Ex = G3(ref r) * d.Sg * ac * (d.G == "mclos" ? 1 + .6f * mv : 1); m.Ey = G3(ref r) * d.Sg * .72f * ac; if (e != null) Aim(m, e); else { m.Ax = s.P.X + s.V.X / sp * 600; m.Az = s.P.Z + s.V.Z / sp * 600; m.Ay = B.L.Y(m.Ax, m.Az) + .8f; } }
        Live.Add(m); if (m.Tgt >= 0) B.Phys.Aimed(id, m.Tgt);
    }
    // 咬住的机会：导弹表里的命中率，按距离、方位、射手受的压制打折
    public static float Chance(MslDef d, AirType T, AirRec.Plane q, Vector3 from, float sup) { float l = Vector3.Distance(q.Pos, from), a = MathF.Cos(q.H - MathF.Atan2(q.X - from.X, q.Z - from.Z)), k = d.Pk == null ? .5f : d.Pk[T.D.Jet && d.Pk.Length > 1 ? 1 : 0]; k *= 1 - .35f * (l / d.R1) * (l / d.R1); if (d.G == "ir") k *= d.Asp ? .55f + .55f * MathF.Max(0, a) : .80f + .25f * a; if (q.Gear) k *= d.G == "ir" ? .45f : .8f; if (T.D.Hel && T.Flares && d.G == "ir") k *= .8f; return k / (1 + sup * .01f); }
    // FPV 跟随实际在场的一名士兵。只在目标失效且该队仍在视野中时重选。
    void FocusMan(Round m, Unit e)
    {
        var men = B.M;
        if (m.Focus < 0 || !men.Here(m.Focus))
        {
            m.Focus = -1;
            float best = float.PositiveInfinity;
            for (int j = e.O; j < e.O + e.N0; j++)
            {
                if (!men.Here(j)) continue;
                float dist = M0.Hyp(men.X[j] - m.Wx, men.Z[j] - m.Wz);
                if (dist < best) { m.Focus = j; best = dist; }
            }
        }
        if (m.Focus < 0) return;
        m.Ax = men.X[m.Focus]; m.Az = men.Z[m.Focus]; m.Ay = men.Y[m.Focus];
    }
    void Aim(Round m, Unit e) { if (m.M.G == "fpv" && e.Veh == null) { FocusMan(m, e); return; } if (e.Veh is { } v) { m.Ax = v.X; m.Az = v.Z; m.Ay = v.Y + v.Hh * 1.04f; } else { m.Ax = e.X; m.Az = e.Z; m.Ay = B.L.Y(e.X, e.Z) + 1; } }

    // 射手还在不在、顾不顾得上
    bool Eyes(Round m)
    {
        var u = B.Units[m.Un]; if (m.Plane >= 0) return u.Air.Planes[m.Plane].On; if (u.N < 1 || u.State != UState.Ok) return false; if (u.Veh is { } v) { if (v.Dead || v.OutT >= 0) return false; if (m.Arm >= 0) { var b = (VehBrain)u.Brain; return !v.Wp[m.Arm].Ko && v.Man(b.T.SeatOf[m.Arm], B.T) > 0; } return true; } if (m.Man >= 0 && B.M.Alive[m.Man] == 0) return false; return u.Sup < (m.M.G == "mclos" ? 46 : 72);
    }
    // 返回 false：飞完了，收掉
    bool Guide_(Round m, in Flying f)
    {
        const float dt = C.DT; var M = m.M; float t = B.T - m.T0, run = M.R1 / M.V; m.Wx = f.P.X; m.Wy = f.P.Y; m.Wz = f.P.Z; if (t > run * 1.7f + 2.5f || MathF.Max(MathF.Abs(f.P.X), MathF.Abs(f.P.Z)) > B.Half + 100) return false; m.V += t < run * 1.05f ? (M.V - m.V) * MathF.Min(1, dt * (m.Air ? 2.6f : 1.9f)) : -m.V * .22f * dt; if (!m.Ok && t > m.FailT) m.Wild = true;
        if (M.G == "fpv") return FlyFpv(m, f);
        if (m.Air ? !Sky(m, f, t) : !Ground(m, f, t)) return false; float c = MathF.Cos(m.El); B.Phys.Steer(m.Id, new Vector3(MathF.Sin(m.H) * c, MathF.Sin(m.El), MathF.Cos(m.H) * c) * m.V); return true;
    }
    // 转弯时还会经过身旁的树、檐口和坡地。用起飞后第一步的位置检查前方一小段。
    float LiftHeight(Round m, Vector3 p)
    {
        var forward = new Vector3(m.Ax - p.X, 0, m.Az - p.Z);
        float len = forward.Length();
        if (len < .01f) return 6;
        forward /= len;
        var side = new Vector3(forward.Z, 0, -forward.X) * .24f;
        var travel = forward * MathF.Min(16, len * .6f);
        for (float rise = 6; rise < 24; rise += 1)
        {
            bool clear = true;
            for (int j = -1; j <= 1; j++)
            {
                var a = new Vector3(p.X, m.O.Y + rise - .55f, p.Z) + side * j;
                if (!B.L.Ray(a, a + travel, out _)) continue;
                clear = false; break;
            }
            if (clear) return rise;
        }
        return 24;
    }

    // 四旋翼也逐刻扫过场景。观察中断后只去最后已知位置，失控后由重力接管。
    bool FlyFpv(Round m, in Flying f)
    {
        var u = B.Units[m.Un];
        if (m.Wild || u.Brain is not SquadBrain { Operating: true })
        {
            if (m.See) { m.See = false; B.Phys.Aimed(m.Id, -1); }
            m.Wild = true; return true;
        }
        var e = B.Units[m.Tgt];
        if (e.Here && e.RideIn < 0 && e.Veh?.Dead != true && B.Sight.Known(u.Fac, e) <= 1) Aim(m, e);
        // 出窗或离手后先升到掩体上方，再转向。初始升空不沿用导弹的前冲轨迹。
        if (m.Lift == 0) m.Lift = LiftHeight(m, f.P);
        if (f.P.Y < m.O.Y + m.Lift && M0.Hyp(f.P.X - m.O.X, f.P.Z - m.O.Z) < 1)
        {
            m.H = MathF.Atan2(m.Ax - f.P.X, m.Az - f.P.Z); m.El = C.PI / 2;
            B.Phys.Steer(m.Id, Vector3.UnitY * 10);
            return true;
        }
        float x = m.Ax + m.Ex, z = m.Az + m.Ey;
        float dx = x - f.P.X, dz = z - f.P.Z, d = M0.Hyp(dx, dz);
        float floor = (m.Focus >= 0 ? m.Ay : B.L.Y(x, z)) - .25f;
        float y = d > 24 ? MathF.Max(B.L.Y(f.P.X, f.P.Z), floor) + 12 : floor;
        Turn(m, MathF.Atan2(dx, dz), MathF.Atan2(y - f.P.Y, d > 24 ? 12 : d), 2.6f);
        float v = m.V * MathF.Cos(m.El);
        B.Phys.Steer(m.Id, new Vector3(v * MathF.Sin(m.H), m.V * MathF.Sin(m.El), v * MathF.Cos(m.H)));
        return true;
    }
    void Stray(Round m, float t, float k) { if (m.Wa == 0) { var r = B.Rng(m.Id, Use.Missile, 1); m.Wa = (r.F() - .5f) * 1.6f; m.Wb = -.25f - r.F() * .5f; } m.H = M0.Wrap(m.H + m.Wa * C.DT * k); m.El = MathF.Max(-1.1f, m.El + m.Wb * C.DT * k * (.6f + .6f * MathF.Sin(t * 5 + m.B))); }
    void Turn(Round m, float h, float el, float k) { k *= C.DT; m.H = M0.Wrap(m.H + Math.Clamp(M0.Wrap(h - m.H), -k, k)); m.El = Math.Clamp(m.El + Math.Clamp(el - m.El, -k, k), -1.4f, 1.4f); }

    bool Ground(Round m, in Flying f, float t)
    {
        const float dt = C.DT; var M = m.M; var L = B.L; var u = B.Units[m.Un]; bool mc = M.G == "mclos"; if (m.Tgt >= 0) { var e = B.Units[m.Tgt]; if (e.Here || e.Veh != null) Aim(m, e); } if (m.Wild) { Stray(m, t, 1); return true; } var P = f.P;
        if (M.G != "fnf")
        {
            // 每三分之一秒看一眼：人在不在、看不看得见
            if ((B.Tick + m.Id) % 6 == 0) { var o = m.O; if (m.Plane >= 0) o = u.Air.Planes[m.Plane].Pos + new Vector3(0, 1.5f, 0); m.See = Eyes(m) && (u.Veh == null || u.Speed < .6f) && L.LosY(o.X, o.Z, o.Y, m.Ax, m.Az, m.Ay + .8f); } if (!m.See) { m.Lost += dt; if (m.Lost > (mc ? .7f : M.G == "las" ? 2.4f : 1.1f)) m.Wild = true; if (m.Lost > .25f) { m.El -= .05f * dt; return true; } } else m.Lost = MathF.Max(0, m.Lost - dt);
        }
        if (mc) { var r = B.Rng(m.Id, Use.Missile, 2); float th = .55f * dt, q = MathF.Sqrt(2 * th) * M.Sg * (1 + u.Sup * .014f); m.Ex += -m.Ex * th + q * (r.F() + r.F() + r.F() - 1.5f) * 1.6f; m.Ey += -m.Ey * th + q * (r.F() + r.F() + r.F() - 1.5f) * 1.1f; }      // 拿操纵杆推：左一下右一下
        float dx = m.Ax - P.X, dz = m.Az - P.Z, d = M0.Hyp(dx, dz); if (m.D0 == 0) m.D0 = d + m.V * t; if (m.Past || d < MathF.Min(14, m.D0 * .05f) || dx * MathF.Sin(m.H) + dz * MathF.Cos(m.H) < 0) { m.Past = true; m.El -= .12f * dt; return true; }
        float a = MathF.Atan2(dx, dz), ez = t < 1.5f && m.Plane < 0 ? (1.5f - t) * 1.6f * MathF.Min(1, m.D0 / 420) : 0, fx = MathF.Cos(a) * m.Ex, fz = -MathF.Sin(a) * m.Ex, lift = M.Top ? Math.Clamp((d - 70) * .16f, 0, 85) : MathF.Max(0, MathF.Min(2.2f, (d - 60) * .012f)), ty = m.Ay + m.Ey + lift + ez, cl = -9; if (m.Plane >= 0 && P.Y > ty + 6 && !M.Top) ty += (P.Y - ty) * MathF.Min(.5f, d / 1600);
        if (d > 40) for (int k = 16; k <= 34; k += 18) { float g = L.Y(P.X + MathF.Sin(m.H) * k, P.Z + MathF.Cos(m.H) * k) + 1.1f; cl = MathF.Max(cl, (g - P.Y) / k); }                    // 地面在前头鼓起来就抬一点
        Turn(m, MathF.Atan2(dx + fx, dz + fz), MathF.Max(MathF.Atan2(ty - P.Y, d), MathF.Min(.5f, cl)), mc ? .8f : 1.25f); return true;
    }
    bool Sky(Round m, in Flying f, float t)
    {
        if (m.Wild) { Stray(m, t, 1.4f); return t < 5; } var q = B.Units[m.Tgt].Air.Planes[m.TPl]; if (!q.On) { m.Wild = true; return true; }
        if (m.M.G == "cmd")
        {
            // 对空指令弹依赖发射车。短航程也逐刻检查，脱锁后近炸引信不再跟随原目标。
            if (B.Units[m.Un].Brain is VehBrain v && v.T.AaMsl && !v.CanGuideSam())
            {
                m.Wild = true; B.Phys.Aimed(m.Id, -1); return true;
            }
            if ((B.Tick + m.Id) % 6 == 0 && !Eyes(m)) { m.Wild = true; return true; }
        }
        var P = f.P; var w = q.Pos - P; float d = w.Length(), T = d / MathF.Max(80, m.V); var to = q.Pos + new Vector3(0, q.A.Ty.Mid, 0) + q.Vel * (T + C.DT); if (!m.Hit) { if (d < 240) to += m.Off; if (d < m.V * C.DT * 1.2f + 14) { m.Wild = true; B.Phys.Aimed(m.Id, -1); return true; } }
        Turn(m, MathF.Atan2(to.X - P.X, to.Z - P.Z), MathF.Atan2(to.Y - P.Y, M0.Hyp(to.X - P.X, to.Z - P.Z)), m.Hit ? 3.4f : 2.6f); return true;
    }
}
