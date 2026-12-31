using System;
using System.Collections.Generic;
using System.Numerics;
using Team = Era.Sim.SquadBrain.Team;

namespace Era.Sim;

// 旧式炮队。每门炮有自己的炮手、前车和挽马。马对、前车和炮轮跟迹与近现代牵引炮共用。
public sealed partial class BatteryBrain : Brain
{
    enum Leg : byte { Ready, Hook, Wait, Tow, Push, Brake }
    sealed class Cart
    {
        public Team T; public Leg Leg; public Vector2 Goal; public List<Vector2> Way; public int Next; public NavPass Gate;
        public float Since, Heading, Jam, ParkT, Best, Last; public bool Parked;
    }
    Cart[] _carts; bool _march, _stopping, _flee, _seat; float _face, _planT, _pace; Vector2 _dest;
    bool Travelling => _march || _flee;
    static readonly Vector2[] Rest = [new(-1.2f, 1.3f), new(1.2f, 1.3f), new(-.72f, -1.35f), new(.92f, -1.55f), new(-1.25f, -3.1f), new(1.9f, -3.5f)];
    static readonly Vector2[] Side = [new(-1.75f, 1), new(1.75f, .8f), new(-1.8f, -1.2f), new(1.8f, -1.4f), new(-1.75f, -3.3f), new(1.75f, -3.5f)];
    static Vector2 Ahead(float d) => new(MathF.Sin(d), MathF.Cos(d));
    static Vector2 At(float x, float z, float d, Vector2 p) { var (s, c) = MathF.SinCos(d); return new(x + c * p.X + s * p.Y, z - s * p.X + c * p.Y); }
    static float Bearing(Vector2 p) => MathF.Atan2(p.X, p.Y);
    Vector2 Grounded(NavC c, Vector2 p)
    {
        p = Vector2.Clamp(p, new(-B.Edge), new(B.Edge)); B.Nav.Snap(c, ref p.X, ref p.Y); return p;
    }
    // 左右间隔十三米。掉头时按新正面的投影重新编号，免得几门炮迎面相撞。
    Vector2 Station(int j, Vector2 origin, bool init)
    {
        int slot = j; var left = Ahead(_face + C.PI / 2);
        if (!init)
        {
            slot = 0; var a = U.Guns[j]; for (int i = 0; i < U.Guns.Length; i++) { var g = U.Guns[i]; float d = (g.X - a.X) * left.X + (g.Z - a.Z) * left.Y; if (d < 0 || d == 0 && i < j) slot++; }
        }
        var goal = origin + left * ((slot - (U.Guns.Length - 1) * .5f) * 13); var p = Grounded(NavC.Push, goal);
        for (int k = 0; k < 8; k++)
        {
            bool free = true; for (int i = 0; i < j; i++) if (Vector2.DistanceSquared(p, _carts[i].Goal) < 25) { free = false; break; }
            if (free) break; p = Grounded(NavC.Push, goal + Ahead(_face + k % 4 * C.PI / 2) * (6 + 6 * (k / 4)));
        }
        return p;
    }
    public override void Deploy()
    {
        U.Form = Form.Battery; U.Files = U.Guns.Length; U.Ranks = 1; U.Hw = U.Files * 6.5f; U.Hd = 4; U.Want = _face = U.Dir; U.Speed = 0; U.Still = 9;
        _march = _stopping = _flee = false; _planT = -99; _dest = Grounded(NavC.Push, new(U.X, U.Z)); U.Px = U.X = _dest.X; U.Pz = U.Z = _dest.Y;
        var sp = J.E(K.Raw, "tow"); if (sp.ValueKind != System.Text.Json.JsonValueKind.Object) sp = J.E(J.E(J.E(B.Db.Raw, "resolved"), K.Id), "tow");
        _seat = J.B(sp, "seat"); _pace = J.S(sp, "s") == "n" ? 2.6f : 1.7f; _carts = new Cart[U.Guns.Length];
        for (int j = 0; j < U.Guns.Length; j++)
        {
            // resolved.tow 已按兵种、炮型查过 TW。没配马队的炮只许人推，不套用现代汽车。
            var g = U.Guns[j]; var t = Team.Of(K, null); var c = _carts[j] = new Cart { T = t, Goal = Station(j, _dest, true), Parked = true };
            g.Model = K.GunKey ?? K.Model; g.Crew = Math.Min(6, U.N0 - j * 6); g.Team = t; g.X = g.Px = c.Goal.X; g.Z = g.Pz = c.Goal.Y; g.Y = g.Py = B.L.Y(g.X, g.Z); g.Pdir = g.Dir = _face;
            g.Limbered = g.Moving = false; g.Set = !g.Dead; g.HookT = -99; g.TrailV = g.Odo = 0;
            if (t != null) { var p = ParkSpot(g, t); t.Set(p.X, p.Y, _face); ShowTeam(g, t); } Gunners(j, true);
        }
    }
    Vector2 ParkSpot(GunPiece g, Team t)
    {
        var p = new Vector2(g.X, g.Z) - Ahead(_face) * 11;
        for (int k = 0; k < 5; k++) { var q = Grounded(NavC.Gun, p + Ahead(_face + C.PI / 2) * (k % 2 == 0 ? k * 4 : -(k + 1) * 4)); var a = q - Ahead(_face) * t.SL; if (B.Nav.Straight(NavC.Gun, q.X, q.Y, a.X, a.Y)) return q; }
        return Grounded(NavC.Gun, p);
    }
    static void ShowTeam(GunPiece g, Team t) { g.LimX = t.Lx; g.LimZ = t.Lz; g.LimDir = t.Ld; g.Nags = t.Al; g.Limbered = t.On; }
    void TeamLoss(int man)
    {
        int i = man - U.O; if ((uint)i >= (uint)U.N0 || _carts == null || i / 6 >= _carts.Length || _carts[i / 6].T is not { N: > 0 } t) return;
        var g = U.Guns[i / 6]; var r = B.Rng(man, Use.Crew, 42); bool hit = r.P(t.On ? .55f : .07f);
        // OnLoss 先问挽马、再减炮手。最后一人阵亡后整队离场，下一刻可能不再调用 March。
        if (g.Crew == 1) Unhook(g, _carts[i / 6]);
        if (!hit || !t.Lose(-1, ref r, out var p)) return; ShowTeam(g, t); p.Y = B.L.Y(p.X, p.Z) + 1;
        B.Say(new Ev { T = EvT.Neigh, A = U.Id, B = t.N, P = p, F = 1, Fac = U.Fac });
    }

    bool MoveOrder(in Order o)
    {
        if (o.T == Ord.Form && o.Form != Form.Battery || o.T is not (Ord.Move or Ord.Hold or Ord.Halt or Ord.Form)) return false;
        if (o.T == Ord.Move && (!float.IsFinite(o.X + o.Z) || o.HasDir && !float.IsFinite(o.Dir))) return false;
        if (o.T == Ord.Move && U.Order.T == Ord.Move && _march && !_stopping && U.Run == o.Run && M0.Hyp(o.X - _dest.X, o.Z - _dest.Y) < 1 && (!o.HasDir || MathF.Abs(M0.Wrap(o.Dir - _face)) < .02f)) return true;
        U.Charge = false; U.Run = o.Run; U.Tgt = null; U.CanFire = false;
        if (o.T != Ord.Move) { U.Order = Order.Of(Ord.Hold); Halt(); return true; }
        U.Order = o; PlanMarch(o.X, o.Z, o.HasDir ? o.Dir : float.NaN); return true;
    }
    void Travel(float x, float z)
    {
        bool flee = U.State == UState.Rout;
        if (flee == _flee && (B.T < _planT || Travelling && M0.Hyp(x - _dest.X, z - _dest.Y) < 7)) return;
        if (!flee) { PlanMarch(x, z, float.NaN); return; }
        Halt(); _flee = true; _planT = B.T + 4; _dest = new(x, z);
    }
    void Halt()
    {
        _flee = false; if (!_march || _stopping) return; _stopping = true; _face = U.Dir; _dest = new(U.X, U.Z);
        for (int j = 0; j < _carts.Length; j++)
        {
            var c = _carts[j]; var g = U.Guns[j]; if (c.Leg is Leg.Brake or Leg.Ready) continue;
            c.Goal = new(g.X, g.Z); c.Leg = Leg.Brake; c.Way = null; c.T?.Path(null);
        }
    }
    void PlanMarch(float x, float z, float dir)
    {
        var goal = Grounded(NavC.Push, new(x, z)); float dx = goal.X - U.X, dz = goal.Y - U.Z;
        _face = U.Want = float.IsFinite(dir) ? dir : M0.Hyp(dx, dz) > 1 ? MathF.Atan2(dx, dz) : U.Dir;
        _dest = goal; _planT = B.T + 3; _march = true; _stopping = _flee = false; U.Still = 0;
        bool safe = U.Engaged <= 0; foreach (var q in U.Near) if (q.D < 70 && q.E.Cls is not (Cls.Gen or Cls.Air) && q.E.Fights) safe = false;
        for (int j = 0; j < _carts.Length; j++)
        {
            var c = _carts[j]; var g = U.Guns[j]; var t = c.T; c.Goal = Station(j, goal, false); c.Parked = false; c.Jam = 0; g.Set = false;
            if (g.Dead || g.Crew < 1) { Unhook(g, c); c.Leg = Leg.Ready; continue; }
            if (t is { Ok: true } && safe)
            {
                var w = B.Nav.Route(NavC.Gun, g.X, g.Z, c.Goal.X, c.Goal.Y, 0, null, false);
                float a = 1.25f * K.Spd, b = U.Run ? t.Vr : t.Vw, far = b > a * 1.05f ? Math.Clamp(30 / (1 / a - 1 / b), 50, 170) : 1e9f;
                if (w.Count > 0 && M0.Hyp(w[^1].X - c.Goal.X, w[^1].Z - c.Goal.Y) < 6 && (t.On || Nav.Length(w, g.X, g.Z) > far))
                {
                    c.Gate = null; foreach (var p in w) if (p.G != null && p.End == 1 && p.G.Gap < 24) { c.Gate = p.G; break; }
                    if (t.On) { c.Leg = Leg.Wait; t.Path(null); continue; }
                    if (c.Leg == Leg.Hook) continue;
                    var h = w[0]; foreach (var p in w) if (M0.Hyp(p.X - g.X, p.Z - g.Z) > 12) { h = p; break; }
                    c.Heading = MathF.Atan2(h.X - g.X, h.Z - g.Z);
                    if (Approach(g, c)) { c.Leg = Leg.Hook; c.Since = B.T; continue; }
                }
            }
            Hand(g, c);
        }
    }

    // 牵引车绕过炮身，最后一段拉直，让前车轴正好抵达钩眼前面。
    bool ClearRoad(List<Vector2> q)
    {
        foreach (var p in q) if (!(B.Nav.Cost(NavC.Gun, p.X, p.Y) < 1e8f) || B.L.Wet(p.X, p.Y)) return false; return true;
    }
    static void LineTo(List<Vector2> q, Vector2 a, Vector2 b)
    {
        int n = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, b) * 2)); for (int k = 1; k <= n; k++) q.Add(Vector2.Lerp(a, b, (float)k / n));
    }
    bool Approach(GunPiece g, Cart c)
    {
        var t = c.T; Vector2 pos = new(g.X, g.Z); List<Vector2> best = null; float score = float.MaxValue;
        foreach (float turn in new ReadOnlySpan<float>([0, .7f, -.7f, 1.6f, -1.6f, C.PI]))
        {
            float d = M0.Wrap(c.Heading + turn); var f = Ahead(d);
            foreach (float gap in new ReadOnlySpan<float>([3.2f, 6, 9, 3.7f, -3.7f]))
            {
                bool side = MathF.Abs(gap) == 3.7f; var a = pos + (side ? Ahead(d + C.PI / 2) : f) * gap; var q = new List<Vector2>(90);
                SquadBrain.Curve(q, t.X, t.Z, t.D, a.X, a.Y, d, t.R0);
                bool near = false; for (int i = 0; i < q.Count - (side ? 0 : 4); i++) if (Vector2.DistanceSquared(q[i], pos) < 6) { near = true; break; } if (near) continue;
                if (side) { var b = pos + f * 8.2f; SquadBrain.Curve(q, a.X, a.Y, d, b.X, b.Y, d, t.R0); a = b; }
                float extra = side ? 6.5f : gap - 3; LineTo(q, a, pos + f * (t.Len + extra)); float cost = .5f * q.Count + 2 * extra;
                if (cost < score && ClearRoad(q) && B.Nav.Straight(NavC.Push, g.X, g.Z, g.X + f.X * extra, g.Z + f.Y * extra)) { score = cost; best = q; }
            }
            if (best != null) { c.Heading = d; t.Path(best); return true; }
        }
        return false;
    }
    // 路网在桥、门处给出中线。到阵地前再掉头，炮口朝敌、挽马朝后。
    List<Vector2> DriveTo(Team t, Vector2 dest, float dir, float tail)
    {
        var w = B.Nav.Route(NavC.Gun, t.X, t.Z, dest.X, dest.Y, 0, null, false); if (w.Count == 0) return null;
        var path = new List<Vector2>(w.Count + 96); Vector2 pos = new(t.X, t.Z); float d = t.D;
        for (int i = 0; i < w.Count; i++)
        {
            var a = new Vector2(w[i].X, w[i].Z); bool last = i == w.Count - 1;
            float h = last ? dir : Bearing(new(w[i + 1].X - a.X, w[i + 1].Z - a.Y));
            if (last || i == 0 || w[i].G == null)
            {
                var curve = new List<Vector2>(); SquadBrain.Curve(curve, pos.X, pos.Y, d, a.X, a.Y, h, t.R0);
                if (last && tail > 0) LineTo(curve, a, a + Ahead(h) * tail);
                if (curve.Count < 2 * Vector2.Distance(pos, a) + (last ? 110 : 24) && ClearRoad(curve)) { path.AddRange(curve); pos = a; d = h; continue; }
            }
            d = Bearing(a - pos); path.Add(a); pos = a;
        }
        return path.Count > 0 ? path : null;
    }
    bool Jammed(int j, Team t)
    {
        var f = Ahead(t.D); bool By(float x, float z) { float a = x - t.X, b = z - t.Z; return a * f.X + b * f.Y is > .5f and < 5.5f && MathF.Abs(a * f.Y - b * f.X) < 2; }
        for (int i = 0; i < j; i++) if (_carts[i].T is { On: true } q) { foreach (var r in q.R) if (By(r.X, r.Y)) return true; if (By(q.Lx, q.Lz) || By(U.Guns[i].X, U.Guns[i].Z)) return true; }
        return false;
    }
    // 共用窄桥、城门的前车错开发车，留一整队挽马、前车和炮的长度。
    bool Queued(int j, Cart c)
    {
        if (c.Gate == null) return false;
        for (int i = 0; i < j; i++)
        {
            var a = _carts[i]; if (a.Gate != c.Gate) continue;
            if (a.Leg == Leg.Wait || a.Leg == Leg.Tow && B.T - a.Since < 1 + (a.T.Len + 3.5f) / (U.Run ? a.T.Vr : a.T.Vw)) return true;
        }
        return false;
    }
    void Unhook(GunPiece g, Cart c)
    {
        if (c.T is not { } t) return; if (t.On) g.HookT = B.T; t.On = g.Limbered = false; t.Path(null); c.Parked = false;
    }
    void Hand(GunPiece g, Cart c)
    {
        Unhook(g, c); c.Leg = Leg.Push; c.Way = B.Nav.Path(NavC.Push, g.X, g.Z, c.Goal.X, c.Goal.Y); c.Next = 0; c.Best = float.MaxValue; c.Last = B.T;
    }
    // 靠人推：短距离可以倒退，推到位再转向。轮子滚过的距离带正负。
    bool PushTo(GunPiece g, Vector2 goal, float face, bool hook)
    {
        var v = goal - new Vector2(g.X, g.Z); float l = v.Length(), d = l > .9f && !hook ? Bearing(v) : face;
        if (!hook && l is > .9f and < 17 && MathF.Cos(d - g.Dir) < 0) d += C.PI;
        g.Dir = M0.Wrap(M0.To(g.Dir, d, (hook ? .75f : .45f) * C.DT));
        if (l < .055f) return MathF.Abs(M0.Wrap(face - g.Dir)) < .06f;
        float k = MathF.Cos(Bearing(v) - g.Dir); if (!hook && l > .9f && MathF.Abs(k) < .8f) return false;
        float step = MathF.Min(l, (hook ? .9f : 1.75f * MathF.Max(1, K.Spd)) * MathF.Min(1, .4f + .15f * g.Crew) * C.DT);
        var p = new Vector2(g.X, g.Z) + v * (step / l); if (B.Nav.Wall(g.X, g.Z, p.X, p.Y) || B.L.Wet(p.X, p.Y)) return false;
        g.X = p.X; g.Z = p.Y; g.Odo += k * step; return false;
    }

    void RollCart(int j, bool wait)
    {
        var c = _carts[j]; var g = U.Guns[j]; var t = c.T;
        if (g.Dead || g.Crew <= 0 || _flee)
        {
            if (c.Leg != Leg.Ready || t is { On: true }) Unhook(g, c);
            c.Leg = Leg.Ready; g.Moving = g.Set = false; g.TrailV = 0;
            if (t != null && t.N > 0)
            {
                if (t.Md != 4) { t.Md = 4; var f = B.Fac[U.Fac]; t.Path(B.Nav.Path(NavC.Gun, t.X, t.Z, f.HomeX, f.HomeZ)); }
                if (t.Q != null || t.V > 0) { t.Follow(t.Vr); t.Rows(); ShowTeam(g, t); }
            }
            return;
        }
        if (t != null && t.Md == 4) { t.Md = 0; c.Parked = false; t.Path(null); }
        float mud = B.L.At(g.X, g.Z) switch { 3 or 5 => .62f, 1 => .7f, 13 => .8f, _ => 1 };
        if (c.Leg is Leg.Hook or Leg.Wait or Leg.Tow && (!t.Ok || U.Engaged > 0)) Hand(g, c);
        switch (c.Leg)
        {
            case Leg.Hook:
            {
                if (B.T - c.Since > 40) { Hand(g, c); break; }
                bool here = t.Follow(_pace * 1.15f * mud); t.Rows(); var eye = t.Hook;
                var to = here ? eye - Ahead(t.Ld) * t.Lg : new Vector2(g.X, g.Z);
                if (_crew[j].Hands > 0 && PushTo(g, to, (here ? t.Ld : c.Heading) + C.PI, true) && here && t.V < .1f && M0.Hyp(eye.X - g.X, eye.Y - g.Z) < t.Lg + .09f)
                {
                    t.On = true; t.HookT = g.HookT = B.T; c.Leg = Leg.Wait; t.Sit = 0;
                }
                break;
            }
            case Leg.Wait:
                if (wait || Queued(j, c) || _seat && U.Run && t.Sit < .99f && B.T - g.HookT < 8) break;
                t.Path(DriveTo(t, c.Goal, _face + C.PI, t.Len)); if (t.Q == null) { Hand(g, c); break; }
                c.Leg = Leg.Tow; c.Since = B.T; goto case Leg.Tow;
            case Leg.Tow:
            {
                bool blocked = Jammed(j, t); c.Jam = blocked ? c.Jam + C.DT : 0;
                float v = (U.Run ? t.Vr : t.Vw) * mud; if (blocked && c.Jam < 6) v = 0;
                bool done = t.Follow(v); t.Rows(); t.Drag(g);
                if (done && t.V < .1f) Hand(g, c);
                break;
            }
            case Leg.Brake:
                if (t is { On: true }) { t.Coast(); t.Rows(); t.Drag(g); if (t.V > .05f) break; }
                c.Goal = new(g.X, g.Z); Hand(g, c); break;
            case Leg.Push:
            {
                if (_crew[j].Hands == 0) { c.Last = B.T; break; }
                var p = new Vector2(g.X, g.Z); var w = c.Way;
                while (c.Next < w.Count - 1 && Vector2.DistanceSquared(w[c.Next], p) < .16f) { c.Next++; c.Best = float.MaxValue; }
                var dest = c.Next < w.Count ? w[c.Next] : c.Goal; float d = Vector2.Distance(p, dest);
                if (d < c.Best - .1f) { c.Best = d; c.Last = B.T; }
                if (PushTo(g, dest, _face, false) || B.T - c.Last > 12)
                {
                    // 路被新倒的墙堵住，就在最近可用的地方放列。
                    if (c.Next + 1 < w.Count && d < .4f) { c.Next++; c.Best = float.MaxValue; }
                    else { c.Way = null; c.Leg = Leg.Ready; c.Parked = false; }
                }
                break;
            }
            case Leg.Ready:
                if (t == null || t.N == 0) break;
                if (!c.Parked && B.T >= c.ParkT)
                {
                    var p = ParkSpot(g, t); t.Path(DriveTo(t, p, _face, 0)); c.Parked = true; c.ParkT = B.T + 4;
                }
                if (t.Q != null || t.V > 0) { t.Follow(_pace * mud); t.Rows(); }
                break;
        }
        if (t != null) ShowTeam(g, t); g.Y = B.L.Y(g.X, g.Z); g.TrailV = M0.Hyp(g.X - g.Px, g.Z - g.Pz) / C.DT;
        g.Moving = g.TrailV > .05f || c.Leg != Leg.Ready && MathF.Abs(M0.Wrap(g.Dir - g.Pdir)) > .001f; g.Set = c.Leg == Leg.Ready && !g.Moving;
    }

    void March()
    {
        if (U.State == UState.Rout && !_flee) { var f = B.Fac[U.Fac]; Travel(f.HomeX, f.HomeZ); }
        if (U.State != UState.Rout && _flee) _flee = _march = false;
        bool wait = false, moving = false; foreach (var c in _carts) if (c.Leg == Leg.Hook) { wait = true; break; }
        float x = 0, z = 0; int n = 0;
        for (int j = 0; j < _carts.Length; j++)
        {
            RollCart(j, wait); var g = U.Guns[j]; if (_carts[j].Leg != Leg.Ready) moving = true;
            if (g.Dead || g.Crew <= 0) continue; x += g.X; z += g.Z; n++;
        }
        if (_flee)
        {
            // 靠角落布阵时本方大营仍在方形地图内。炮手跟着步兵的退路出界。
            B.FormF.Step(); var flow = B.FormF.Flee(U); float ax = U.X, az = U.Z;
            if (flow != null && flow.Ahead(ax, az, out float tx, out float tz)) U.Dir = MathF.Atan2(tx - ax, tz - az);
            else if (MathF.Max(MathF.Abs(ax), MathF.Abs(az)) > B.Half + 32) U.Dir = MathF.Atan2(ax, az);
            else U.Dir = MathF.Atan2(_dest.X - ax, _dest.Y - az);
            U.X += MathF.Sin(U.Dir) * 3.5f * C.DT; U.Z += MathF.Cos(U.Dir) * 3.5f * C.DT;
        }
        else if (_march)
        {
            if (n > 0) { U.X = x / n; U.Z = z / n; } U.Dir = M0.Wrap(M0.To(U.Dir, _face, .75f * C.DT));
            if (!moving) { _march = false; U.Dir = _face; if (U.Order.T == Ord.Move) U.Order = Order.Of(Ord.Hold); U.Run = false; }
        }
        U.Speed = M0.Hyp(U.X - U.Px, U.Z - U.Pz) / C.DT; U.Still = U.Speed > .15f || moving ? 0 : U.Still + C.DT;
        for (int j = 0; j < _carts.Length; j++) Gunners(j, false);
    }

    // 快步时三人坐弹箱，其余骑右马。缺马就坐炮尾。炮手仍然可以被击中。
    static Vector2 Seat(Team t, GunPiece g, int k, out float d, out float h)
    {
        d = t.Ld; h = .95f; if (k < 3) return At(t.Lx, t.Lz, d, new((k - 1) * .40f, -.02f));
        int r = t.Rn - 1 - (k - 3); if (t.F == 2 && r >= 0 && (t.Al & (1u << (r * 2 + 1))) != 0)
        {
            var p = t.R[r]; d = p.Z; h = 1.2f; return At(p.X, p.Y, d, new(-.56f, 0));
        }
        d = M0.Wrap(g.Dir + C.PI); h = .75f; return At(g.X, g.Z, g.Dir, new(0, -.55f - .45f * (k - 3)));
    }
    void Gunners(int j, bool init)
    {
        var g = U.Guns[j]; var c = _carts[j]; var t = c.T; int aboard = 0, live = 0;
        for (int k = 0; k < 6 && j * 6 + k < U.N0; k++)
        {
            int i = U.O + j * 6 + k; if (M.Alive[i] != 1) continue; live++; float d = g.Dir, h = 0; Vector2 p;
            if (M.Stunned(i, B.T)) { M.Fl[i] = M.V[i] = 0; continue; }
            if (_flee) { d = U.Dir; p = At(U.X, U.Z, d, new((k - 2.5f) * .85f, -j * 1.3f)); }
            else if (g.Limbered)
            {
                d = t.Ld; if (_seat && U.Run) p = Seat(t, g, k, out d, out h); else p = At(t.Lx, t.Lz, d, Side[k]);
            }
            else
            {
                var a = Rest[k]; if (K.Bl && k < 2) a = k == 0 ? new(1.75f, -2.5f) : new(1.45f, -.75f);
                a.Y -= g.Roll; p = At(g.X, g.Z, d, a);
            }
            if (init)
            {
                if (!B.Nav.Stand(p.X, p.Y)) p = Grounded(NavC.Foot, p);
                M.X[i] = M.Px[i] = p.X; M.Z[i] = M.Pz[i] = p.Y; M.Dir[i] = M.Pdir[i] = d; M.Y[i] = M.Py[i] = B.L.Y(p.X, p.Y); M.Fl[i] = M.V[i] = 0; M.Set(i, Do.Ready, B.T); continue;
            }
            var v = p - new Vector2(M.X[i], M.Z[i]); float l = v.Length();
            if (h > 0 && (M.Fl[i] > 0 || l < 2.3f))
            {
                aboard++; M.X[i] = p.X; M.Z[i] = p.Y; M.Dir[i] = d; M.V[i] = t.V; M.Fl[i] = h; M.SetPose(i, Pose.Crouch, B.T); M.Set(i, Do.Ready, B.T); continue;
            }
            M.Fl[i] = 0; M.SetPose(i, Pose.Stand, B.T); bool push = !g.Limbered && !g.Set && !_flee; float speed = _flee ? 3.8f : U.Run || l > 3 ? 4.5f : 2.7f;
            float step = l > .07f ? MathF.Min(l, speed * C.DT) : 0; M.V[i] = step / C.DT;
            if (step > 0)
            {
                var q = v * (step / l); M.X[i] += q.X; M.Z[i] += q.Y;
                if (l > .6f) d = Bearing(v);
            }
            M.Dir[i] = M0.Wrap(M0.To(M.Dir[i], d, 6 * C.DT));
            M.Set(i, push ? Do.Push : M.V[i] > 2.9f ? Do.Run : step > 0 ? Do.March : g.Tm > 0 && k < 2 ? Do.Ram : Do.Ready, B.T);
        }
        if (t != null) t.Sit = live > 0 ? (float)aboard / live : 1;
    }
}
