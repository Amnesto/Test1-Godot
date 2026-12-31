using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public sealed partial class Aircraft
{
    // 天上有什么可打的：看得见、够得着、不太高。正往回跑的靠后，已经有导弹追着的靠后。只读，可以多线程调用
    public AirRec.Plane SkyTgt(Unit u, Vector3 from, float r0, float r1, float top, AirRec.Plane now, out Unit eu, bool asp = false, float min = -9, bool msl = false)
    {
        AirRec.Plane b = null; eu = null; float bs = 1e9f; foreach (var o in All)
        {
            var e = o.U; if (!B.Foe(e, u) || (e.SeenBy >> u.Fac & 1) == 0) continue; foreach (var q in o.A.Planes)
            {
                if (!q.On || MathF.Abs(q.X) > B.Half + 60 || MathF.Abs(q.Z) > B.Half + 60) continue; float dx = q.X - from.X, dz = q.Z - from.Z, dh = M0.Hyp(dx, dz), d = Vector3.Distance(q.Pos, from); if (d < r0 || d > r1 || q.Agl(B.L) > top || (q.Y - from.Y) / MathF.Max(1, dh) < min) continue; if (asp && MathF.Cos(q.H - MathF.Atan2(dx, dz)) < -.05f) continue;
                float s = d + (q.Ph_ == AirPh.Out || o.A.H == HelSt.Ret ? 90 : 0) - (q == now ? 120 : 0) + (msl ? 320 * Ms.On(u.Fac, e.Id, q.I) : 0); if (s >= bs || !B.L.LosY(from.X, from.Z, from.Y, q.X, q.Z, q.Y + (q.Gear ? 1.6f : 0))) continue; bs = s; b = q; eu = e;
            }
        }
        return b;
    }
}

// 对空射击：牵引的高炮、能打飞机的 88 毫米炮，步兵和机枪组朝低飞的飞机开火；古代的弓箭手、火枪手也会朝悬停的直升机放箭放枪。
// 打不打得中看提前量估得准不准：目标横着跑得越快误差越大。车上的高炮在 VehBrain.Flak.cs
public sealed class Flak : ISystem
{
    // 一门高炮。K 88 毫米这类大炮，用定时引信
    public sealed class Tube { public SquadBrain.Arty Piece; public Unit U; public int I; public WeaponDef W, He; public bool Big; public AirRec.Plane Sky; public Unit SkyU; public float Dir, El, Tm, Rate, Acc, Ea, Eb; public int N, Left; public bool Busy; }
    internal const float GunCal = .030f;                                                           // 弹径用米，30 毫米起按炮号报开火事件
    struct Burst { public Unit U, Tu; public SquadBrain.Arty Piece; public int Man, Left; public bool Started; public WeaponDef W; public AirRec.Plane P; public float Acc, Rate, Ea, Eb, Sig; }
    public readonly Battle B; readonly List<Tube> _g = []; readonly List<Burst> _b = []; float[] _next = []; Aircraft _a; bool _any;
    public Flak(Battle b) { B = b; }
    public static Flak Of(Battle b) { foreach (var s in b.Systems) if (s is Flak v) return v; return null; }
    // 这个炮组正忙着打飞机吗：炮兵的脑子看到 true 就别去转炮、别打地面
    public bool Busy(Unit u, int gun = 0) { foreach (var g in _g) if (g.U == u && (g.I == gun || gun < 0)) return g.Busy; return false; }

    public void Start()
    {
        _a = Aircraft.Of(B); _any = _a.All.Count > 0; if (!_any) return; _next = new float[B.M.N]; foreach (var u in B.Units)
        {
            if (u.Cls != Cls.Art || !u.K.Aag && !u.K.Aa) continue; var f = B.Ph.AaOf(u.K); bool big = false; if (f?.Main == null) { if (!u.K.Aa) continue; f = B.Ph.GunOf(u.K); big = true; } var w = f?[Rd.He] ?? f?.Main; if (w == null) continue; int n = Math.Max(1, u.Guns?.Length ?? 1); for (int i = 0; i < n; i++) _g.Add(new Tube { Piece = (u.Brain as SquadBrain)?.Piece, U = u, I = i, W = big ? w : f.Main, He = f[Rd.He], Big = big, Dir = u.Dir, Tm = i * .4f });
        }
    }
    public void Think() { }
    public void After() { }
    public void Move()
    {
        if (!_any) return; bool fly = false; foreach (var b in _a.All) if (b.A.Up > 0) { fly = true; break; } if (!fly) { foreach (var g in _g) { g.Sky = null; g.Busy = false; g.Left = 0; } foreach (var b in _b) Stop(b); _b.Clear(); return; }
        foreach (var g in _g) Track(g);
    }
    public void Act()
    {
        if (!_any) return;
        foreach (var g in _g) if (g.Busy) Tube_(g);
        foreach (var u in B.Units) if ((u.Id + B.Tick) % 10 == 0) { if (u.K.Aam && u.Brain is SquadBrain s) s.Skyward(_a); Small(u); } Bursts();
    }

    // 朝正在飞的目标打一发。ea eb 这个点射整体偏了多少弧度，sig 每发再散多少
    bool Lead(AmmoDef a, Vector3 from, AirRec.Plane p, float ea, float eb, float sig, ref Rand r, out Vector3 v, out float tof)
    {
        var to = p.Pos + new Vector3(0, p.A.Ty.Mid, 0) + p.Vel * (C.DT * .5f); if (!B.Phys.Aim(a, from, to, p.Vel, false, out v, out tof)) return false; float sp = v.Length(), h = MathF.Atan2(v.X, v.Z) + ea + sig * r.Gauss(), el = MathF.Asin(Math.Clamp(v.Y / sp, -1, 1)) + eb + sig * r.Gauss(), c = MathF.Cos(el); v = new Vector3(MathF.Sin(h) * c, MathF.Sin(el), MathF.Cos(h) * c) * sp; return true;
    }
    // 估提前量的误差：手稳不稳，加上目标横着划过去有多快
    public static float Miss(AirRec.Plane p, Vector3 from, float hand, float rate) { var d = p.Pos - from; float l = MathF.Max(20, d.Length()); d /= l; var w = p.Vel - d * Vector3.Dot(p.Vel, d); return hand + rate * w.Length() / l; }

    // ---------- 高炮 ----------
    // 飞机走完后先分配炮管；随后小队只操作没被占用的炮。换炮手时跟着当前炮组走。
    void Track(Tube g)
    {
        g.Busy = false;
        if (g.Piece is { } a)
        {
            if (a.User == null || a.User.FlakMan < 0 || a.P.Crew <= 0 || a.Bn > 0 || a.Rounds <= 0 && g.Left == 0) { g.Sky = null; g.Left = 0; return; }
            if (g.U != a.User.U) { g.U = a.User.U; g.Sky = null; g.Left = 0; }
        }
        var u = g.U; if (!u.Here || u.State != UState.Ok || u.N < 1 || u.RideIn >= 0) { g.Sky = null; g.Left = 0; return; } var q = u.Guns != null && g.I < u.Guns.Length ? u.Guns[g.I] : null; if (q is { Dead: true } || q != null && (q.Limbered || q.Moving || g.Big && !q.Set)) { g.Sky = null; g.Left = 0; return; }
        const float dt = C.DT; float x = q?.X ?? u.X, z = q?.Z ?? u.Z; var from = new Vector3(x, B.L.Y(x, z) + (g.Big ? 1.8f : 1.4f), z); float R = g.Big ? 1000 : g.W.Range, top = g.Big ? 900 : 420; if ((B.Tick + u.Id * 3 + g.I) % 10 == 0 || g.Sky is { On: false }) { bool gnd = g.Big && u.Tgt?.Veh != null && u.TgtD < 900; g.Sky = gnd ? null : _a.SkyTgt(u, from, g.Big ? 60 : 20, R * (g.Big ? 1 : 1.12f), top, g.Sky, out g.SkyU); if (g.Sky == null) g.Left = 0; }
        if (g.Sky == null) { g.El *= 1 - dt; if (q != null && g.El > .02f) q.Pitch = g.El; return; }
        g.Busy = true;
    }
    void Tube_(Tube g)
    {
        var u = g.U; var p = g.Sky; var q = g.Piece?.P ?? (u.Guns != null && g.I < u.Guns.Length ? u.Guns[g.I] : null);
        const float dt = C.DT; float x = q?.X ?? u.X, z = q?.Z ?? u.Z; var from = new Vector3(x, B.L.Y(x, z) + (g.Big ? 1.8f : 1.4f), z); float R = g.Big ? 1000 : g.W.Range;
        if (q != null) { g.Dir = q.Dir; g.Tm = q.Tm; }
        int crew = q?.Crew > 0 ? q.Crew : u.N; var am = g.W.Ammo; if (!B.Phys.Aim(am, from, p.Pos, p.Vel, false, out var v, out float tof)) return; float h = MathF.Atan2(v.X, v.Z), el = MathF.Atan2(v.Y, M0.Hyp(v.X, v.Z)), k = (g.Big ? .35f : 1.15f) * dt * (.4f + .2f * MathF.Min(3, crew)), e = M0.Wrap(h - g.Dir); g.Dir = M0.Wrap(g.Dir + Math.Clamp(e, -k, k)); g.El += Math.Clamp(el - g.El, -k, k); if (q != null) { q.Dir = g.Dir; q.Pitch = g.El; } u.CanFire = true;
        if (g.Left > 0) { Spit(g, from, p, q); return; } g.Tm -= dt * MathF.Min(1, .3f + .18f * crew); if (q != null) q.Tm = g.Tm; float d = Vector3.Distance(p.Pos, from); if (g.Tm > 0 || MathF.Abs(e) * MathF.Cos(el) > .09f || MathF.Abs(el - g.El) > .10f || u.Sup > 70 || !u.Will || d > R) return;
        var r = B.Rng(u.O + g.I, Use.Fire, 31); g.N++; g.Tm = g.W.Cycle * r.R(.9f, 1.1f) + (!g.Big && g.N % Math.Max(4, g.W.MagN) == 0 ? g.W.Reload : 0); float s = Miss(p, from, g.Big ? .006f : .010f, .035f) * (1 + u.Sup * .008f); g.Ea = s * r.Gauss(); g.Eb = s * r.Gauss();
        if (g.Big) { g.Tm = 3.2f + r.F(); if (!Lead(am, from, p, g.Ea, g.Eb, .003f, ref r, out v, out tof)) return; }
        if (q != null) q.Tm = g.Tm;
        if (g.Piece != null) g.Piece.Spend(g.Big ? 1 : .5f);
        if (g.Big) { Fire(u, g.I, am, from + Vector3.Normalize(v) * 3, v, tof * (1 + .025f * r.Gauss()), -1, g.SkyU, q, true); return; } int per = g.W.Per0 > 0 ? g.W.Per0 : g.W.Per; g.Left = Math.Max(1, per); g.Rate = per / MathF.Max(.1f, .6f * g.W.Cycle); g.Acc = 1; Spit(g, from, p, q);
    }
    void Spit(Tube g, Vector3 from, AirRec.Plane p, GunPiece q) { var r = B.Rng(g.U.O + g.I, Use.Fire, 32); g.Acc += g.Rate * C.DT; for (; g.Acc >= 1 && g.Left > 0; g.Acc--, g.Left--) { var a = g.He != null && g.Left % 3 != 0 ? g.He.Ammo : g.W.Ammo; if (!Lead(a, from, p, g.Ea, g.Eb, MathF.Max(.004f, g.W.Sm), ref r, out var v, out float tof)) { g.Left = 0; return; } Fire(g.U, g.I, a, from + Vector3.Normalize(v) * 1.6f, v, a.Burst >= 0 ? MathF.Max(1.5f, tof * 1.6f) : 0, g.Piece?.User.FlakMan ?? -1, g.SkyU, q, a.Dc >= GunCal); } }
    void Fire(Unit u, int gun, AmmoDef a, Vector3 p, Vector3 v, float fuse, int man, Unit tu, GunPiece q, bool big)
    {
        B.Phys.Fire(new Shot { P = p, V = v, Ammo = (short)a.Id, Man = man, Un = u.Id, Tgt = tu?.Id ?? -1, Fac = u.Fac, Fuse = fuse, SkipVeh = -1, SkipBox = -1 }); B.Say(new Ev { T = big ? EvT.Gun : EvT.Shot, P = p, V = Vector3.Normalize(v), A = u.Id, B = big ? gun : man, C = a.Id, F = a.DRef * 1000, Fac = u.Fac }); u.ShotT = B.T; if (man >= 0) B.M.ShotT[man] = B.T; if (q != null) q.T0 = B.T;
    }

    // ---------- 步兵、机枪组 ----------
    // 半秒一次：天上有低飞的、眼前又没有要紧的地面目标，就朝它开火。机枪打五百来米，步枪两百米
    void Small(Unit u)
    {
        if (!u.Here || u.State != UState.Ok || u.N < 1 || u.RideIn >= 0 || u.Cls is Cls.Veh or Cls.Air || u.Sup > 62 || !u.Will || u.K.Aag) return; bool mod = u.K.Modern; if (u.Tgt != null && u.TgtD < (u.K.Mg ? 250 : 170) && u.TgtD > 0 || u.Engaged > B.T - .3f && u.Speed > 1) return; var M = B.M; if (!mod && u.K.Range <= 0) return;
        var from = new Vector3(u.X, B.L.Y(u.X, u.Z) + 1.5f, u.Z); float reach = mod ? 520 : MathF.Min(130, u.K.Range * .6f); var p = _a.SkyTgt(u, from, 5, reach, mod ? 345 : 70, null, out var tu); if (p == null) return; float d = Vector3.Distance(p.Pos, from); if (!mod && p.Vel.Length() > 32) return; var r = B.Rng(u.Id, Use.Fire, 77);
        if (u.Brain is SquadBrain { Piece: { Mg: true } a } team)
        {
            // 同一挺机枪共用一条弹带和一次点射的间隔。正在打地面、收架、装填或换射手时不能另开一梭。
            int i = team.FlakMan; if (a.Ags || i < 0 || a.Rounds <= 0 || a.Bn > 0 || a.P.Tm > .2f || u.Speed > .5f || B.T < _next[i] || !r.P(.6f)) return;
            _next[i] = B.T + 1.3f; float s = Miss(p, from, .014f, .05f);
            _b.Add(new Burst { U = u, Tu = tu, Man = i, Piece = a, W = a.F.Main, P = p, Left = 9, Rate = 10, Acc = 1, Sig = .005f, Ea = s * r.Gauss(), Eb = s * r.Gauss() }); return;
        }
        int n = 0; for (int i = u.O; i < u.O + u.N0 && n < 14; i++)
        {
            if (!M.Here(i) || M.Stun[i] > B.T || B.T < _next[i] || M.In[i] >= 0 || M.Arm[i] < 0 || M.Foe[i] >= 0 || M.Alive[i] != 1) continue; var w = B.Ph.Weapons[M.Arm[i]]; if (w.Ammo == null || w.Ammo.V0 < 35 || w.Ammo.Guide != Guide.None || w.Ammo.Kind == Contact2.Jet) continue; bool lmg = w.Auto && w.Range >= 350; if (mod) { if (w.Range < 150 || B.T - M.ShotT[i] < w.Cycle || d > (lmg ? 520 : 230) || !r.P(lmg ? .5f : .3f)) continue; } else if (!r.P(.10f)) continue;
            if (u.Brain is SquadBrain sq && !sq.CanShootUp(i, w, false)) continue;
            _next[i] = B.T + (mod ? lmg ? 1.6f : MathF.Max(1.6f, w.Cycle) : MathF.Max(5, w.Reload + w.Cycle)); float s = Miss(p, from, mod ? lmg ? .02f : .025f : .045f, mod ? .06f : .1f); _b.Add(new Burst { U = u, Tu = tu, Man = i, W = w, P = p, Left = lmg ? 6 : 1, Rate = 10, Acc = r.F(), Sig = lmg ? .007f : .003f, Ea = s * r.Gauss(), Eb = s * r.Gauss() }); n++;
        }
    }
    static void Stop(in Burst b)
    {
        if (b.Started && b.Piece == null && b.U.Brain is SquadBrain sq) sq.StopSky(b.Man);
    }
    void Bursts()
    {
        var M = B.M; for (int k = _b.Count - 1; k >= 0; k--)
        {
            var b = _b[k];
            var sq = b.Piece == null ? b.U.Brain as SquadBrain : null;
            if (!b.P.On || b.Piece != null && (b.Piece.User?.FlakMan != b.Man || b.Piece.Bn > 0) || !M.Here(b.Man) || M.Stun[b.Man] > B.T ||
                sq != null && !sq.CanShootUp(b.Man, b.W, b.Started)) { Stop(b); _b.RemoveAt(k); continue; }
            b.Acc += b.Rate * C.DT; var r = B.Rng(b.Man, Use.Fire, 78); float y = M.Y[b.Man] + (M.Sta[b.Man] == Pose.Stand ? 1.5f : M.Sta[b.Man] == Pose.Crouch ? 1.1f : .6f); var from = new Vector3(M.X[b.Man], y, M.Z[b.Man]);
            while (b.Acc >= 1 && b.Left > 0)
            {
                b.Acc--; b.Left--; if (!Lead(b.W.Ammo, from, b.P, b.Ea, b.Eb, b.Sig, ref r, out var v, out _)) { b.Left = 0; break; }
                if (b.Piece != null && !b.Started)
                {
                    // 朝天和朝地面扫射共用一条弹带。
                    b.Piece.Spend(.5f); b.Piece.P.Tm = 1.3f;
                    if (++b.Piece.Hot % b.W.MagN == 0) b.Piece.P.Tm += b.W.Reload;
                }
                sq?.ShootUp(b.Man, !b.Started, b.Left); b.Started = true;
                var n = Vector3.Normalize(v); if (b.U.Still > .4f) M.Dir[b.Man] = MathF.Atan2(n.X, n.Z); if (b.Piece?.P is { } gp) { gp.Dir = M0.Wrap(M0.To(gp.Dir, MathF.Atan2(n.X, n.Z), .35f)); gp.Pitch = MathF.Atan2(n.Y, M0.Hyp(n.X, n.Z)); }
                Fire(b.U, 0, b.W.Ammo, from + n * .7f, v, 0, b.Man, b.Tu, b.Piece?.P, false);
            }
            if (b.Left == 0) { Stop(b); _b.RemoveAt(k); } else _b[k] = b;
        }
    }
}
