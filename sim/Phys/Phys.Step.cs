using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Era.Sim;

// 每刻的主流程和飞行。并行阶段每发弹丸只写自己那一格：飞到第一次碰到东西为止；然后按（刻内时间，编号）排队串行结算，
// 没停下的接着飞完这一刻，再碰到东西就重新排队。所以结果和线程数无关
public sealed partial class Phys
{
    const byte WNone = 0, WGround = 1, WWater = 2, WBox = 3, WTrunk = 4, WRock = 5, WObst = 6, WMan = 7, WHull = 8, WFuse = 9, WOut = 10, WGone = 11, WRest = 12; // 前 6 个和 HitWhat 一致；WOut 从屋里撞到外墙；WRest 滚停了
    struct Hit { public byte What, Part; public Zone Z; public bool Shield, Rear; public float S, T, Cos, Cos2, Depth; public int Id; public Vector3 P, N; }
    // 每种弹药预先算好的数。Small：在树林里按每米几率碰树（枪弹、箭），其余撞真树干；Solid：会弹跳滚动的重弹；Can：出膛就散开的霰弹；Boom：会炸
    struct Am { public float Kb, Q, Af, Acc, E0, Cal; public DragShape Sh; public bool Small, Solid, Can, Boom; public Cause Cause; public byte Fuze; public AmmoDef Ammo; }
    // 弹丸的内部状态，和 Live 同序。O 出发点；Fk 翻滚后阻力变大几倍；P0..3 已经压制过的编队，N0..3 这一刻新擦过的；Last 刚穿过的人；In 正在哪个盒子里面
    struct Aux { public Vector3 O; public float Fk; public ulong P0, P1, P2, P3, N0, N1, N2, N3; public int Last, In, Cnt; public byte Hits, Bounce; public bool Steer, Heavy; }
    Am[] _am; Aux[] _ax = new Aux[1024]; Hit[] _hit = new Hit[1024]; HullHit[] _hh = new HullHit[1024]; int _id = 1; readonly PriorityQueue<int, long> _q = new(256); Action<int> _flyJob; const int CH = 48; uint[] _foe = [];
    readonly List<Shot> _late = [], _balls = []; readonly List<Boom> _lateB = []; readonly List<Blow> _lateW = []; readonly List<HeatSrc> _lateH = [];
    Span<Flying> Fl => CollectionsMarshal.AsSpan(Live);

    partial void Init()
    {
        AddBalls(); _am = new Am[Db.Ammo.Length]; for (int i = 0; i < _am.Length; i++) _am[i] = MakeAm(Db.Ammo[i]);
        // 霰弹和榴霰弹的弹子按炮击记伤因，不能只按重量归入枪弹。
        for (int i = 0; i < Db.Bursts.Length; i++)
            if (_ballOf[i] >= 0) _am[_ballOf[i]].Cause = Cause.Ball;
        InitObs(); InitCeil(); InitMelee(); InitBlast();
        _bodJob = BodPart; _flyJob = c => { int e = Math.Min((c + 1) * CH, Live.Count); for (int i = c * CH; i < e; i++) Fly(i, 0); };
    }
    Am MakeAm(AmmoDef a)
    {
        var b = a.Burst >= 0 && a.Burst < Db.Bursts.Length ? Db.Bursts[a.Burst] : null; bool ball = b != null && b.BallN > 0;
        return new Am { Cause = CauseOf(a), Kb = Drag.Kb(a), Sh = a.Shape, Q = Terminal.QOf(a), Af = Terminal.AfOf(a), Acc = a.BurnT > 0 ? a.Thrust / a.M : 0, E0 = .5f * a.M * a.V0 * a.V0, Cal = MathF.Max(a.Dc, a.Kind == Contact2.Rod ? 0 : a.DRef), Small = b == null && a.M < 2.2f && a.DRef < .032f, Solid = a.M >= .25f && !a.Sticks && a.Kind is not (Contact2.Rod or Contact2.Jet), Can = ball && a.Fuze == 0, Boom = b != null && (b.W > 0 || b.NFrag > 0 || ball), Fuze = a.Fuze, Ammo = a };
    }
    // 霰弹和榴霰弹里的子弹也是真弹丸：按重量补一种弹药放在表尾，画面照样能按编号查到。30 克以上算铁的，轻的算铅的
    readonly short[] _ballOf = new short[4096];
    void AddBalls()
    {
        lock (Db)
        {
            for (int i = 0; i < Db.Ammo.Length; i++) Db.Ammo[i].Id = i;
            for (int i = 0; i < Db.Bursts.Length; i++)
            {
                var b = Db.Bursts[i]; _ballOf[i] = -1; if (b.BallN <= 0) continue; string key = PhysDb.BallKey(b); int k = Array.FindIndex(Db.Ammo, a => a.Key == key);
                if (k < 0) { var a = PhysDb.Ball(b); a.Id = k = Db.Ammo.Length; Db.Ammo = [.. Db.Ammo, a]; }   // 只有测试自己拼的表才会缺
                _ballOf[i] = (short)k;
            }
        }
    }

    partial void StepX()
    {
        // 1 清掉上一刻停住的，记下上一刻的位置
        var s = Fl; int k = 0; for (int i = 0; i < s.Length; i++) { if (s[i].State == 0 || s[i].State == 4 && s[i].Fuse <= 0) continue; if (k != i) { s[k] = s[i]; _ax[k] = _ax[i]; } s[k].Pp = s[k].P; _ax[k].Hits = 0; k++; } CollectionsMarshal.SetCount(Live, k); Born.Clear();
        if (_foe.Length != B.Fac.Count) _foe = new uint[B.Fac.Count]; for (int a = 0; a < _foe.Length; a++) { uint m = 0; for (int b = 0; b < _foe.Length; b++) if (B.Foe((byte)a, (byte)b)) m |= 1u << b; _foe[a] = m; }
        // 2 新弹丸出膛：按编队号，再按各系统登记的先后
        foreach (var u in B.Units) foreach (var o in u.Out.Shots) Spawn(o); foreach (var o in _late) Spawn(o); _late.Clear(); int ns = _shots.Count; for (int i = 0; i < ns; i++) Spawn(_shots[i]); foreach (var o in _balls) Spawn(o); _balls.Clear();
        // 3 飞
        SyncGaps(); BuildBod(); int n = Live.Count; if (n > 0)
        {
            if (_hit.Length < n) { _hit = new Hit[_ax.Length]; _hh = new HullHit[_ax.Length]; }
            int nc = (n + CH - 1) / CH; if (B.Serial || nc < 2) for (int c = 0; c < nc; c++) _flyJob(c); else Parallel.For(0, nc, _flyJob);
            for (int i = 0; i < n; i++) if (_hit[i].What != 0) _q.Enqueue(i, Key(i));
            while (_q.TryDequeue(out int i, out _)) if (Settle(i) && ++_ax[i].Hits < 60) { Fly(i, _hit[i].T); if (_hit[i].What != 0) _q.Enqueue(i, Key(i)); }
            Press();
        }
        // 4 近战 → 爆炸 → 火。结算中途新登记的也在同一阶段里做完。同一刻出手的算同时：先看清谁还站着，再挨个结算，不然编队号小的总占便宜
        foreach (var u in B.Units) foreach (var o in u.Out.Blows) Ready(o); foreach (var o in _lateW) Ready(o); foreach (var o in _blows) Ready(o); int na = _blows.Count;
        foreach (var u in B.Units) foreach (var o in u.Out.Blows) Melee(o); foreach (var o in _lateW) Melee(o); _lateW.Clear(); for (int i = 0; i < _blows.Count; i++) { if (i >= na) Ready(_blows[i]); Melee(_blows[i]); } int nb = _blows.Count;
        foreach (var u in B.Units) foreach (var o in u.Out.Booms) Queue(o); foreach (var o in _lateB) Queue(o); _lateB.Clear(); int no = 0; Timed(); for (int i = 0; i < _bx.Count || no < _booms.Count; i++) { while (no < _booms.Count) Queue(_booms[no++]); if (i < _bx.Count) Burst(_bx[i]); }
        _bx.Clear(); foreach (var u in B.Units) foreach (var o in u.Out.Heats) AddHeat(o); foreach (var o in _lateH) AddHeat(o); _lateH.Clear(); int nh = _heats.Count; for (int i = 0; i < nh; i++) AddHeat(_heats[i]); Flames();
        By(-1, -1, 255);                                                                                 // 以后自己烧塌的房子不算在最后开炮的人头上
        // Step() 接着会清空登记表，来不及做的留到下一刻
        for (int i = ns; i < _shots.Count; i++) _late.Add(_shots[i]); for (int i = no; i < _booms.Count; i++) _lateB.Add(_booms[i]); for (int i = nb; i < _blows.Count; i++) _lateW.Add(_blows[i]); for (int i = nh; i < _heats.Count; i++) _lateH.Add(_heats[i]);
    }
    long Key(int i) => (long)(MathF.Max(0, _hit[i].T) * 1e7f) << 32 | (uint)Live[i].Id;

    // 编号仍用原弹种。副本只在串行出膛时按弹种做一次，飞行、碰撞结算共用，不修改弹药库。
    Am[] _duds;
    ref readonly Am Round(in Flying f) => ref (f.Dud ? _duds : _am)[f.Ammo];

    void Spawn(in Shot s, byte state = 1)
    {
        if (s.Ammo < 0 || s.Ammo >= _am.Length) throw new ArgumentException($"没有这种弹药：{s.Ammo}"); if (!float.IsFinite(s.V.LengthSquared() + s.P.LengthSquared())) throw new ArgumentException($"弹丸的位置或速度不是数：{Db.Ammo[s.Ammo].Key} {s.P} {s.V}");
        if (s.Dud)
        {
            _duds ??= new Am[_am.Length];
            if (_duds[s.Ammo].Ammo == null) _duds[s.Ammo] = MakeAm(Db.Ammo[s.Ammo].Inert());
        }
        ref readonly var m = ref (s.Dud ? _duds : _am)[s.Ammo]; var own = s.Un >= 0 && s.Un < B.Units.Count ? B.Units[s.Un] : null; if (m.Can) { Spray(s, Db.Ammo[s.Ammo].Burst, true); return; }
        int n = Live.Count; if (_ax.Length <= n) Array.Resize(ref _ax, n * 2); float sp = s.V.Length();
        // 0 是结构的默认值，分不清是“0 号”还是没填，所以自己的车、自己站的房子在这里查
        int sv = own != null && (own.Veh != null || own.Air != null) ? own.Id : own != null && own.RideIn >= 0 ? own.RideIn : s.SkipVeh > 0 ? s.SkipVeh : -1, sb = B.L.InBox(s.P.X, s.P.Z, .05f); if (sb >= 0 && s.P.Y > B.L.Boxes[sb].Y + B.L.Boxes[sb].H) sb = -1; if (sb < 0 && s.SkipBox > 0) sb = s.SkipBox; if (sb < 0 && s.Man >= 0 && B.L.Top(B.M.In[s.Man]) && B.L.Ray(s.P, s.P + Vector3.Normalize(s.V) * 1.8f, out var rail, -1, false) && rail.What == HitWhat.Box && rail.Id >= 0 && B.L.Boxes[rail.Id].Lo > 0) sb = rail.Id; // 从自己跟前的垛口射出去
        var f = new Flying { P = s.P, Pp = s.P, V = s.V, Ammo = s.Ammo, Id = _id++, Man = s.Man, Un = s.Un, Fac = s.Fac, State = state, T0 = B.T - C.DT, Dud = s.Dud, Fuse = s.Dud ? 0 : s.Fuse, Sup = MathF.Abs(s.Sup) > 0 ? MathF.Abs(s.Sup) : Db.Ammo[s.Ammo].Sup, SkipVeh = sv, SkipBox = sb, Tgt = s.Tgt };
        if (own != null && s.Man >= 0 && MathF.Abs(s.V.Y) < .3f * sp && sb < 0) { float up = 0, h = MathF.Max(1, M0.Hyp(s.V.X, s.V.Z)); for (int i = 1; i <= 8; i++) { float q = i * .5f, x = s.P.X + s.V.X / h * q, z = s.P.Z + s.V.Z / h * q; up = MathF.Max(up, B.L.Y(x, z) + .08f - s.P.Y - s.V.Y / h * q); } if (up < .8f) f.P.Y += up; } // 枪架在胸墙上，不会打进自己面前的土里
        Live.Add(f); _ax[n] = new Aux { O = f.P, Fk = 1, Last = -1, In = -1, Heavy = s.Sup < 0 || m.E0 > 1e4f }; if (s.Track != 0 || Db.Ammo[s.Ammo].Guide != Guide.None) Born.Add((f.Id, s));
    }

    // 从这一刻的 t0 秒飞到刻末，碰到东西就停在那儿，把结果记进 _hit[i]
    void Fly(int i, float t0)
    {
        ref var f = ref Fl[i]; ref var x = ref _ax[i]; ref var h = ref _hit[i]; h.What = 0; ref readonly var m = ref Round(f); float start = B.T - C.DT, fuse = f.Fuse > 0 ? f.T0 + f.Fuse - start : 9;
        if (f.State == 4) { if (fuse <= C.DT) { h.What = WFuse; h.T = MathF.Max(t0, fuse); } return; }
        var p = f.P; var v = f.V; float hs = C.DT / Drag.Sub(v.Length()), t = t0; var w = B.Wind; if (w != default) w *= Drag.Wind(p.Y - B.L.Bare(p.X, p.Z));
        for (int g = 0; t < C.DT - 1e-6f && g < 12; g++)
        {
            float te = MathF.Min((MathF.Floor(t / hs + 1e-3f) + 1) * hs, C.DT); bool fz = fuse <= te; if (fz) te = MathF.Max(t, fuse); float dt = te - t; var q = p; var u = v;
            if (dt > 0)
            {
                if (x.Steer) q += v * dt; else if (f.State == 3) { if (!Roll(ref q, ref u, dt, m.Cal)) { h.What = WRest; h.T = t; h.P = q; f.P = q; return; } } else Drag.Step(ref q, ref u, m.Sh, m.Kb * x.Fk, w, m.Acc != 0 && start + t - f.T0 < Db.Ammo[f.Ammo].BurnT ? m.Acc : 0, dt);
                if (Sweep(i, ref f, ref x, m, p, q, t / C.DT, ref h)) { h.T = t + dt * h.S; f.P = h.P; f.V = v + (u - v) * h.S; return; }
            }
            p = q; v = u; t = te; if (fz) { h.What = WFuse; h.T = t; h.P = p; f.P = p; f.V = v; return; }
        }
        f.P = p; f.V = v;
        if (p.Y < -80 || start - f.T0 > 90 || (MathF.Abs(p.X) > B.Half + 120 || MathF.Abs(p.Z) > B.Half + 120) && !InboundBomb(f)) { h.What = WGone; h.T = C.DT; }
    }
    // 重轰炸机在场外就得松弹。只保留正飞回战场的航弹；两轴都越界时，要看较晚越过边线那一刻还能不能进来。
    bool InboundBomb(in Flying f)
    {
        var p = f.P; var v = f.V;
        if (f.State != 1 || MathF.Abs(p.X) > B.Half + 1800 || MathF.Abs(p.Z) > B.Half + 1800 || (uint)f.Un >= (uint)B.Units.Count || B.Units[f.Un].Air is not { } a) return false;
        var fit = a.Ty.Fit; var m = Db.Ammo[f.Ammo];
        if (m != fit.Bomb && m != fit.Bomb2 && m != fit.Napalm) return false;
        float edge = B.Half + 120;
        static float Enter(float x, float v, float edge) => MathF.Abs(x) <= edge ? 0 : x * v >= 0 ? float.PositiveInfinity : (MathF.Abs(x) - edge) / MathF.Abs(v);
        float t = MathF.Max(Enter(p.X, v.X, edge), Enter(p.Z, v.Z, edge));
        return t <= 90 && MathF.Abs(p.X + v.X * t) <= edge + .001f && MathF.Abs(p.Z + v.Z * t) <= edge + .001f;
    }
    // 实心弹在地上滚：每秒慢 4 米，烂泥里慢 14 米；慢过每秒 6 米就停
    bool Roll(ref Vector3 p, ref Vector3 v, float dt, float cal)
    {
        float sp = M0.Hyp(v.X, v.Z); int c = B.L.At(p.X, p.Z); if (sp < 6 || c is 3 or 4 or 5) return false; float y0 = B.L.Y(p.X, p.Z); var q = p + new Vector3(v.X, 0, v.Z) * dt; float y1 = B.L.Y(q.X, q.Z), up = (y1 - y0) / MathF.Max(.01f, sp * dt); if (up > .7f) return false;
        float n = sp - (c == 13 ? 14 : 4) * dt - C.Grav * up * dt; if (n < 6) return false; v = new Vector3(v.X, 0, v.Z) * (n / sp); q.Y = y1 + cal * .5f; p = q; return true;
    }

    // 一小步的直线段 a→b 最先碰到什么
    bool Sweep(int i, ref Flying f, ref Aux x, in Am m, Vector3 a, Vector3 b, float tau, ref Hit h)
    {
        var d = b - a; float best = 1, lo = MathF.Min(a.Y, b.Y); bool any = false; var L = B.L;
        if (lo < Ceil(a.X, a.Z) || lo < Ceil(b.X, b.Z))
        {
            int skip = x.In >= 0 ? x.In : f.SkipBox; var up = f.State == 3 ? new Vector3(0, .5f, 0) : default;
            if (L.Ray(a + up, b + up, out var lh, skip, !m.Small)) { any = true; best = lh.T; h.What = (byte)lh.What; h.S = lh.T; h.P = lh.P - up; h.N = lh.N; h.Id = lh.Id; h.Depth = lh.Depth; if (f.State == 3 && lh.What == HitWhat.Ground) h.What = WRest; }
            if (x.In >= 0 && L.Boxes[x.In].R < 0) x.In = -1;                                                          // 房子已经塌了
            if (L.D.Forts.Length > 0 && L.RayFort(a, b, out var fh) && fh.T < best && !Loop(fh, x.O, (uint)f.Id, m.Cal)) { any = true; best = fh.T; h.What = WBox; h.S = best; h.P = fh.P; h.N = Vector3.Dot(d, fh.N) > 0 ? -fh.N : fh.N; h.Id = fh.Id; h.Depth = fh.Depth; }
            if (x.In >= 0 && Leave(L.Boxes[x.In], a, d, out float te, out var nn) && te < best) { any = true; best = te; h.What = WOut; h.S = te; h.P = a + d * te; h.N = nn; h.Id = x.In; h.Depth = 0; }
            int ob = ObRay(a, d, x.O, (uint)f.Id, ref best, out var on); if (ob >= 0) { any = true; h.What = WObst; h.S = best; h.P = a + d * best; h.N = on; h.Id = ob; }
            if (m.Small && f.State != 3) { float mx = a.X + d.X * .5f, mz = a.Z + d.Z * .5f; int c = L.At(mx, mz); if (c is 1 or 14 && lo < L.Bare(mx, mz) + 10) { float s = -MathF.Log(1 - B.Rng(f.Id, Use.Cover, x.Cnt++).F()) / ((c == 1 ? .013f : .004f) * MathF.Max(.01f, d.Length())); if (s < best) { any = true; best = s; h.What = WTrunk; h.S = s; h.P = a + d * s; h.N = -Vector3.Normalize(d); h.Id = -1; h.Depth = .15f + .35f * Dice(f.Id, 0, B.Tick); } } }
            any |= Men(ref f, ref x, a, d, tau, ref best, ref h);
            if (m.Fuze == 4 && (f.Tgt < 0 || f.Tgt >= B.Units.Count || B.Units[f.Tgt].Air == null)) { float h0 = a.Y - L.Y(a.X, a.Z), h1 = b.Y - L.Y(b.X, b.Z); if (h1 < 5 && h0 >= 5) { float s = (h0 - 5) / (h0 - h1); if (s < best) { any = true; best = s; h.What = WFuse; h.S = s; h.P = a + d * s; } } } // 近炸：离地 5 米
        }
        for (int k = 0; k < B.Hulls.Count; k++) if (B.Hulls[k].Ray(a, a + d * best, f.SkipVeh, out var hh)) { any = true; best *= hh.T; h.What = WHull; h.S = best; h.P = hh.P; h.N = hh.N; h.Id = k; h.Cos = hh.Cos; _hh[i] = hh; }
        if (m.Fuze == 4 && f.Tgt >= 0 && f.Tgt < B.Units.Count && B.Units[f.Tgt].Air is { } air) foreach (var pl in air.Planes) { if (pl.Dead || pl.Gone) continue; var r = new Vector3(pl.X, pl.Y, pl.Z) - a; float dd = d.LengthSquared(), s = dd > 0 ? Math.Clamp(Vector3.Dot(r, d) / dd, 0, 1) : 0; if (s < best && (r - d * s).LengthSquared() < 49) { any = true; best = s; h.What = WFuse; h.S = s; h.P = a + d * s; } }
        return any;
    }
    // 从盒子里面往外：什么时候碰到外墙的内侧。n 朝里
    static bool Leave(Box q, Vector3 a, Vector3 v, out float t, out Vector3 n)
    {
        float ax = a.X - q.X, az = a.Z - q.Z, ux = q.C * ax - q.S * az, uz = q.S * ax + q.C * az, vx = q.C * v.X - q.S * v.Z, vz = q.S * v.X + q.C * v.Z; t = 9; int f = -1; void E(float o, float s, float lim, int k, ref float t) { if (MathF.Abs(s) < 1e-9f) return; float e = ((s > 0 ? lim : -lim) - o) / s; if (e < t) { t = MathF.Max(0, e); f = k; } }
        E(ux, vx, q.W, 0, ref t); E(uz, vz, q.D, 1, ref t); if (v.Y > 0) { float e = (q.Y + q.H - a.Y) / v.Y; if (e < t) { t = MathF.Max(0, e); f = 2; } } float lx = f == 0 ? -MathF.Sign(vx) : 0, lz = f == 1 ? -MathF.Sign(vz) : 0; n = f == 2 ? -Vector3.UnitY : new Vector3(q.C * lx + q.S * lz, 0, -q.S * lx + q.C * lz); return t <= 1;
    }

    // 扫过沿途格子里的人：打中谁，擦过哪些敌队（2.5 米以内）
    bool Men(ref Flying f, ref Aux x, Vector3 a, Vector3 d, float tau, ref float best, ref Hit h)
    {
        float hd = M0.Hyp(d.X, d.Z), ex = hd > 1e-5f ? d.X / hd : 1, ez = hd > 1e-5f ? d.Z / hd : 0; bool any = false, sup = f.Sup > 0 && f.State != 3; float mg = MathF.Max(_radMax, sup ? 2.5f : 0) + .8f, len = hd * best, bx = a.X + ex * len, bz = a.Z + ez * len; var g = B.Grid; uint foe = f.Fac < _foe.Length ? _foe[f.Fac] : ~0u; bool steep = hd < MathF.Abs(d.Y) * .5f; float ylo = MathF.Min(a.Y, a.Y + d.Y), yhi = MathF.Max(a.Y, a.Y + d.Y), sl = hd > 1e-5f ? d.Y / hd : 0;
        int i0 = Gc(MathF.Min(a.X, bx) - mg), i1 = Gc(MathF.Max(a.X, bx) + mg), j0 = Gc(MathF.Min(a.Z, bz) - mg), j1 = Gc(MathF.Max(a.Z, bz) + mg); Span<int> pu = stackalloc int[12]; Span<float> pa = stackalloc float[12]; int np = 0; bool rule = f.Man >= 0;
        for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
        {
            int c = j * B.Grid.W + i, e = g.Start[c + 1], k = g.Start[c]; if (k == e) continue; float qx = B.Grid.O + i * 4 + 2 - a.X, qz = B.Grid.O + j * 4 + 2 - a.Z; if (MathF.Abs(qx * ez - qz * ex) > mg + 2.9f) continue;
            for (; k < e; k++)
            {
                ref var b = ref _bod[k]; if (b.Rad < 0) continue; float rx = b.X + b.Dx * tau - a.X, rz = b.Z + b.Dz * tau - a.Z, pe = MathF.Abs(rx * ez - rz * ex); if (pe > mg) continue; float al = rx * ex + rz * ez; if (al < -b.Rad || al > hd * best + b.Rad || b.I == f.Man || b.I == x.Last) continue;
                float y = a.Y + sl * Math.Clamp(al, 0, hd);
                if (pe < b.Rad && (steep ? ylo < b.Y + b.Top + .15f && yhi > b.Y - .1f : y - MathF.Abs(sl) * b.Rad < b.Y + b.Top + .15f && y + MathF.Abs(sl) * b.Rad > b.Y - .1f))
                {
                    float ox = b.X - x.O.X, oz = b.Z - x.O.Z, oy = MathF.Max(0, MathF.Max(x.O.Y - b.Y - b.Top, b.Y - x.O.Y)), o2 = ox * ox + oz * oz + oy * oy; if (o2 < 1 || rule && b.Un == f.Un && o2 < 16) continue;            // 枪口 1 米以内不算；同队 4 米以内的会让开
                    if (Test(b, f.Id, a, d, tau, best, ref h)) { best = h.S; any = true; }
                }
                if (sup && pe < 2.5f && y < b.Y + b.Top + 2.5f && y > b.Y - 2 && (foe >> b.Fac & 1) != 0 && np < 12 && b.Un < 256) { int un = b.Un; bool dup = false; for (int q = 0; q < np; q++) if (pu[q] == un) { if (al < pa[q]) pa[q] = al; dup = true; break; } if (!dup) { pu[np] = un; pa[np++] = al; } }
            }
        }
        for (int q = 0; q < np; q++) if (pa[q] <= hd * best + .5f) { ulong bit = 1ul << (pu[q] & 63); switch (pu[q] >> 6 & 3) { case 0: x.N0 |= bit; break; case 1: x.N1 |= bit; break; case 2: x.N2 |= bit; break; default: x.N3 |= bit; break; } }
        return any;
    }
    int Gc(float v) => Math.Clamp((int)((v - B.Grid.O) * .25f), 0, B.Grid.W - 1);

    // 擦过的子弹把人压得抬不起头：一发对一支敌队只算一次，速度掉了就轻一些
    void Press()
    {
        var s = Fl; for (int i = 0; i < s.Length; i++)
        {
            ref var x = ref _ax[i]; x.Steer = false; if ((x.N0 | x.N1 | x.N2 | x.N3) == 0) continue; ref var f = ref s[i]; ref readonly var m = ref _am[f.Ammo]; float e = .5f * Db.Ammo[f.Ammo].M * f.V.LengthSquared(), v = f.Sup * (f.State == 4 ? 1 : MathF.Min(1, MathF.Pow(MathF.Max(1, e) / MathF.Max(1, m.E0), .25f)));
            int un = f.Un; bool hv = x.Heavy; var o = x.O; ulong a = x.N0 & ~x.P0, b1 = x.N1 & ~x.P1, c = x.N2 & ~x.P2, d = x.N3 & ~x.P3; x.P0 |= a; x.P1 |= b1; x.P2 |= c; x.P3 |= d; x.N0 = x.N1 = x.N2 = x.N3 = 0; f.Pressed = x.P0; Go(a, 0); Go(b1, 64); Go(c, 128); Go(d, 192);
            void Go(ulong b, int o0) { while (b != 0) { int k = BitOperations.TrailingZeroCount(b); b &= b - 1; int id = o0 + k; if (id < B.Units.Count) B.Units[id].Brain.OnPress(v, hv, o.X, o.Z, un); } }
        }
    }
}
