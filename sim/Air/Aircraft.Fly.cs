using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 固定翼：叫来、排队形、进场、投弹扫射、空战、巡逻、回家补弹。飞行是能量模型：转弯靠压坡度，爬高减速，俯冲加速，急转掉速度
public sealed partial class Aircraft
{
    // ---------- 命令 ----------
    // 固定翼点地、圈选、指定进场方向和巡逻共用。目标位置只限制到战场边界，飞机仍可从场外进入。
    public static Order FlightOrder(float x, float z, float radius = 9, float dir = 0, bool directed = false, int target = -1, bool patrol = false)
    {
        var o = patrol ? Order.Of(Ord.Cap) : target >= 0 ? Order.Attack(target) : Order.Of(Ord.Bomb);
        o.X = x; o.Z = z; // 进入 Cmd 时按本场实际地图限制坐标
        o.R = patrol ? 200 : radius > 0 ? radius : 9;
        o.Dir = dir; o.HasDir = directed;
        return o;
    }

    public bool Cmd(AirBrain b, in Order o)
    {
        if (b.T.D.Hel) return HelCmd(b, o); var a = b.A; var u = b.U; var T = b.T; float t = B.T; if (o.T is Ord.Home or Ord.Halt) { bool any = false; foreach (var p in a.Planes) if (p.On && p.Ph_ != AirPh.Out) { p.Ph_ = AirPh.Out; any = true; } a.CapOn = false; return any; }
        if (o.T == Ord.Call) return Cmd(b, FlightOrder(o.X, o.Z, o.R, o.Dir, o.HasDir)); // 兼容旧的固定翼点地命令
        if (o.T is not (Ord.Bomb or Ord.Attack or Ord.Move or Ord.Cap) || a.Left == 0) return false; bool up = a.Up > 0; if (a.Phase == 2 || a.Phase == 1 && !(up && a.CapOn)) return false; bool bm = T.D.Bm; if (o.T == Ord.Cap && bm) return false; bool cap = !bm && o.T is Ord.Cap or Ord.Move && !bm; float x = o.X, z = o.Z; int tg = -1;
        if (o.T == Ord.Attack) { if ((uint)o.Target >= (uint)B.Units.Count) return false; var e = B.Units[o.Target]; if (!e.Here || !B.Foe(u, e)) return false; tg = e.Id; if (e.Cls == Cls.Air) { if (bm || e.Air.Up == 0) return false; cap = true; } x = e.X; z = e.Z; }
        float edge = o.T == Ord.Bomb ? B.Half : B.Half - 15;
        a.Assigned.Clear();
        x = Lim(x, -edge, edge); z = Lim(z, -edge, edge); var f = B.Fac[u.Fac]; float hs = MathF.Sin(f.HomeDir), hc = MathF.Cos(f.HomeDir), lat = x * hc - z * hs, dir = o.HasDir ? o.Dir : f.HomeDir - Lim(lat / (B.Half + 300), -.35f, .35f); a.Job = o; a.Job.Target = tg; a.Mx = x; a.Mz = z; a.CapOn = cap; a.CapT = 0;
        if (o.T == Ord.Bomb) { a.Job.X = x; a.Job.Z = z; if (!(o.R > 0)) a.Job.R = 9; }
        u.Order = a.Job;
        if (up) { foreach (var p in a.Planes) if (p.On) { p.Ph_ = cap ? AirPh.Cap : AirPh.App; p.Pass = o.HasDir ? 0 : 1; p.RunDir = dir; p.Gt = -1; if (bm && !T.D.Dive && MathF.Cos(dir - p.H) < -.25f) dir += C.PI; } a.DirIn = dir; return true; }
        a.DirIn = dir; int wv = 0; foreach (var q in f.Units) if (q != u && q.Air is { } qa && !qa.Ty.D.Hel && t - qa.CallT < 9) wv++; a.Phase = 1; a.CallT = t; a.Wave = wv; a.Sorties++; a.Gx = 0; var r = B.Rng(u.Id, Use.Fly, 1); float s3 = r.F() + r.F() + r.F() - 1.5f; a.Err = (r.F() + r.F() + r.F() - 1.5f) * (T.D.Hv ? 62 : 12); a.Erz = s3 * (T.D.Hv ? 34 : 8);
        Entry(T, x, z, dir, f.HomeDir, out float ex, out float ez, out float eh); float sn = MathF.Sin(eh), cs = MathF.Cos(eh), wo = wv == 0 ? 0 : (wv % 2 == 1 ? 1 : -1) * (16 + 8 * wv); int k = 0, n = a.Left; float mid = bm ? n == 2 ? .5f : 0 : 0;
        foreach (var p in a.Planes)
        {
            if (p.Dead) continue; int row = (k + 1) / 2, sd = k == 0 ? 0 : k % 2 == 1 ? 1 : -1; float g = (sd * row - mid) * T.D.Span * 1.9f, rr = -row * T.D.Len * 2.1f; p.Lead = k == 0; p.Ofs = g * (bm ? .8f : .55f); p.La = rr; p.Lift = 14 * wv + (k % 2) * 3; float gx = g + wo, gb = rr - wv * 150; p.X = ex + cs * gx + sn * gb; p.Z = ez - sn * gx + cs * gb; float hh = T.D.Dive ? 330 : bm ? T.Alt + (T.D.Low ? 35 : 25) : 190; p.Y = G(x, z) + hh + 12 * r.F() + p.Lift; p.H = eh; p.P = p.R = p.Yaw = 0; p.V = T.D.V * .96f;
            p.Gone = false; p.Ph_ = cap ? AirPh.Cap : AirPh.App; p.T = 0; p.Pass = 0; p.RunDir = dir; p.Dog = p.Gt = -1; p.DogT = 0; p.Dropped = false; p.Drop = 0; p.GoN = 0; p.Solo = false; p.Slide = 0; p.NoseA = 0; p.AimE = new(r.Tri() * 20, r.Tri() * 20); p.Frame(); p.Vel = p.Az * p.V; p.Px = p.X; p.Py = p.Y; p.Pz = p.Z; p.Ph = p.H; p.Pp = 0; p.Pr = 0; k++;
        }
        Msg(u, $"{u.Name} {(cap ? "起飞去巡逻" : "正在飞来")}", new(x, G(x, z), z)); return true;
    }

    // 从哪儿进来：最好从目标后头的场外直接对上攻击航线；不行就在自家边上和两侧挑一个转弯最少、最顺的入口
    void Entry(AirType T, float x, float z, float dir, float home, out float ox, out float oz, out float oh)
    {
        // 换到自家坐标：f 从自家边缘往前，l 往左；按本场边长向外留出进场距离
        float edge = B.Half, gate = edge + 350;
        float hs = MathF.Sin(home), hc = MathF.Cos(home), tl = x * hc - z * hs, tf = x * hs + z * hc, d = M0.Wrap(dir - home), sd = MathF.Sin(d), cd = MathF.Cos(d), R = T.Rad; float A = T.Fall(T.D.V * .96f, T.Alt) + T.Stk / 2 + 90 + .9f * T.D.V, back = MathF.Max(T.D.Hv ? 1250 : 1000, A + 140), bl, bf, bh;
        void Out(out float ox, out float oz, out float oh) { ox = bl * hc + bf * hs; oz = -bl * hs + bf * hc; oh = M0.Wrap(bh + home); }
        if (!T.D.Bm && T.BombCep <= 0) { back = 900; bl = tl - sd * back; bf = tf - cd * back; if (bf > -edge - 20) { bl = Lim(tl + (bl - tl) * .5f, -edge - 100, edge + 100); bf = -gate; } bh = MathF.Atan2(tl - bl, tf - bf); Out(out ox, out oz, out oh); return; }
        bl = tl - sd * back; bf = tf - cd * back; bh = d; if (bf < -edge - 20 && MathF.Abs(bl) < edge + 900) { Out(out ox, out oz, out oh); return; } float best = 1e9f, al = tl - sd * A, af = tf - cd * A, cl = 0, cf = -gate, ch = 0; void Try(float l, float f, float h) { var q = Dubins.Of(l, f, h, al, af, d, R); if (!q.Ok) return; var w = Dubins.Of(l, f, h, al, af, d, R * 1.13f); float s = q.L + MathF.Max(0, w.L - q.L - 200) + (q.L < .6f * R ? 400 : 0) + (q.P < 150 && q.T + q.Q > .1f ? 500 : 0) + (q.T > 3.6f || q.Q > 3.6f ? 900 : 0); if (s < best) { best = s; cl = l; cf = f; ch = h; } }
        for (int i = -4; i <= 4; i++) for (int k = -2; k <= 2; k++) Try(i * (.25f * (edge + 600)), -gate, k * .35f); for (int s = -1; s <= 1; s += 2) for (int w = 0; w < 2; w++) for (int i = 0; i <= 6; i++) for (int k = -2; k <= 2; k++) Try(s * (edge + (w == 0 ? 650 : 1000)), -(60 + i * (edge + 120) / 6), -s * C.PI / 2 + k * .25f); bl = cl; bf = cf; bh = ch; Out(out ox, out oz, out oh);
    }

    // ---------- 一架飞机往一点飞 ----------
    // k 舵用多狠；dive 允许俯冲；vm 油门；low 允许把机头指到地面（扫射）
    void Steer(AirRec.Plane p, AirType T, float tx, float ty, float tz, float k, bool dive = false, float vm = 1, bool low = false)
    {
        const float dt = C.DT; k *= p.Kt; if (p.PilT > B.T) k *= .25f; bool w2 = T.D.W2 || T.D.Cw; float dx = tx - p.X, dz = tz - p.Z, dist = MathF.Max(30, M0.Hyp(dx, dz)), e = M0.Wrap(MathF.Atan2(dx, dz) - p.H), turn = T.D.Turn * k, want = Lim(T.Kh * e, -turn, turn);
        float bt = Lim(MathF.Atan(want * p.V / C.Grav), -1.42f, 1.42f); p.R += Lim((bt - p.R) * 4, -T.Roll, T.Roll) * dt; p.Yaw = C.Grav * MathF.Tan(p.R) / MathF.Max(30, p.V); p.H = M0.Wrap(p.H + p.Yaw * dt); var (sn, cs) = MathF.SinCos(p.H);
        float g = MathF.Max(G(p.X, p.Z), MathF.Max(G(p.X + sn * 60, p.Z + cs * 60), G(p.X + sn * p.V * 1.3f, p.Z + cs * p.V * 1.3f))), pt = Lim(MathF.Atan2((low || dive ? ty : MathF.Max(ty, g + 24)) - p.Y, dist), dive ? -1.32f : -.62f, w2 ? .42f : .30f), pr = dive ? 1.5f : w2 ? .75f : .55f; if (p.Y < g + (w2 ? 34 : 22) - MathF.Min(0, p.P) * p.V * .45f && p.P < .12f) p.P += (w2 ? 1.7f : .9f) * p.Kt * dt; else p.P += Lim(pt - p.P, -pr * dt, pr * dt);
        float V = T.D.V * p.Kv * vm, n = 1 / MathF.Max(.15f, MathF.Cos(p.R)), q = p.V / V; p.V += (T.Thr * (1 - q * q) - 5.4f * MathF.Sin(p.P) - .35f * (n - 1)) * dt; p.V = Lim(p.V, T.D.V * .55f, T.D.V * 1.36f); Go(p, sn, cs);
    }
    void Go(AirRec.Plane p, float sn, float cs) { float cp = MathF.Cos(p.P), dt = C.DT; p.Vel = new(sn * cp * p.V, MathF.Sin(p.P) * p.V, cs * cp * p.V); p.X += p.Vel.X * dt; p.Y += p.Vel.Y * dt; p.Z += p.Vel.Z * dt; }
    void Head(AirRec.Plane p, AirType T, float h, float y, float k, float vm = 1) => Steer(p, T, p.X + MathF.Sin(h) * 200, y, p.Z + MathF.Cos(h) * 200, k, false, vm);

    // 自己人别撞上：横着推开，再错开高度
    void Apart(AirBrain b, AirRec.Plane p)
    {
        foreach (var o in All) { if (o.U.Fac != b.U.Fac || o.T.D.Hel) continue; float r = (b.T.D.Span + o.T.D.Span) * .62f; foreach (var q in o.A.Planes) { if (q == p || !q.On) continue; float dx = p.X - q.X, dz = p.Z - q.Z, dy = (p.Y - q.Y) * 1.6f, d2 = dx * dx + dz * dz + dy * dy; if (d2 >= r * r) continue; float d = MathF.Sqrt(d2), f = (1 - d / r) * 13 * C.DT, h = M0.Hyp(dx, dz); bool lo = o.U.Id < b.U.Id || o == b && q.I < p.I; float s = lo ? 1 : -1; if (h > .1f) { p.X += dx / h * f; p.Z += dz / h * f; } else p.X += s * f; p.Y += s * .7f * f; } }
    }

    // ---------- 一趟 ----------
    void Sortie(AirBrain b)
    {
        var a = b.A; var T = b.T; var u = b.U; float t = B.T; if (a.Up == 0)
        {
            if (a.Phase == 1 && a.Left > 0) { bool hurt = false; foreach (var p in a.Planes) if (!p.Dead && p.Hp < .5f) hurt = true; a.Phase = 2; a.Rt = t + T.Rear * (hurt ? 1.35f : 1) * B.Rng(u.Id, Use.Fly, 2).R(.92f, 1.08f); a.CapOn = false; u.Order = Order.Of(Ord.Hold); u.Tgt = null; }
            else if (a.Phase == 2 && t >= a.Rt) { a.Phase = 0; foreach (var p in a.Planes) if (!p.Dead) { p.Arm(); p.Fix(); } Msg(u, u.Name + " 补好弹药，随时可以再叫", new(u.X, 0, u.Z)); }
            return;
        }
        // 跟着命令里的目标走：人家挪了，瞄准点也跟着挪
        if (a.Job.Target >= 0) { var e = B.Units[a.Job.Target]; if (e.Here && (e.SeenBy >> u.Fac & 1) != 0) { if (e.Cls != Cls.Air || e.Air.Up > 0) { a.Mx = Lim(e.X, 10 - B.Half, B.Half - 10); a.Mz = Lim(e.Z, 10 - B.Half, B.Half - 10); } } }
        AirRec.Plane F = null; foreach (var p in a.Planes) if (p.On && p.Ph_ != AirPh.Out) { F = p; break; } if (a.CapOn) a.CapT += C.DT; foreach (var p in a.Planes)
        {
            if (!p.On) continue; p.T += C.DT; if (p.Bad && p.Ph_ != AirPh.Out) p.Ph_ = AirPh.Out; if (p.Ph_ == AirPh.Out) Leave(b, p); else if (!T.D.Bm) Fighter(b, p, F ?? p); else if (T.D.Dive) Diver(b, p); else Level(b, p, F ?? p); if (p.Gone) continue; Apart(b, p); p.Frame(); if (T.D.Bm && (B.Tick + p.I * 3) % 10 == 0) Rear(b, p); if (p.Dead) continue; Shoots(b, p);
        }
    }
    void Leave(AirBrain b, AirRec.Plane p)
    {
        var T = b.T; var f = B.Fac[b.U.Fac]; float hs = MathF.Sin(f.HomeDir), hc = MathF.Cos(f.HomeDir), fw = p.X * hs + p.Z * hc, l = Lim(p.X * hc - p.Z * hs, -B.Half - 300, B.Half + 300) * .8f; Steer(p, T, l * hc - (B.Half + 450) * hs, G(p.X, p.Z) + (T.D.Hv ? T.Alt : T.D.Bm ? 200 : 150) + p.Lift, -l * hs - (B.Half + 450) * hc, 1); if (fw < -B.Half - 300 || p.T > 150 && MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) > B.Half + 100) { p.Gone = true; p.V = 0; }
    }

    // ---------- 水平投弹 ----------
    AmmoDef Load(AirType T, AirRec.Plane p) { var f = T.Fit; return p.Bm > 0 ? f.Napalm ?? f.Bomb : p.Bm2 > 0 ? f.Bomb2 : null; }
    // 现在丢下去会落在哪：和弹道用同一个积分器
    Vector3 Falls(AmmoDef a, Vector3 p, Vector3 v, float gy)
    {
        float kb = Drag.Kb(a); const float h = .1f; for (int i = 0; i < 400 && p.Y > gy; i++) { var q = p; Drag.Step(ref p, ref v, a.Shape, kb, B.Wind * Drag.Wind(p.Y - gy), 0, h); if (p.Y <= gy) { float s = (q.Y - gy) / MathF.Max(.01f, q.Y - p.Y); return Vector3.Lerp(q, p, s); } } return p;
    }
    void Level(AirBrain b, AirRec.Plane p, AirRec.Plane F)
    {
        var a = b.A; var T = b.T; var (sn, cs) = MathF.SinCos(a.DirIn); float gy = G(a.Mx, a.Mz), tx = a.Mx + sn * a.Err + cs * a.Erz, tz = a.Mz + cs * a.Err - sn * a.Erz, dx = tx - p.X, dz = tz - p.Z, al = dx * sn + dz * cs, la = -(dx * cs - dz * sn) - (p == F || p.Solo ? F.Ofs : p.Ofs), he = M0.Wrap(p.H - a.DirIn), L = T.Stk, v = p.V; var am = Load(T, p); float rel = 0;
        if (am != null) { var hit = Falls(am, p.Pos - p.Ay * 1.2f, p.Vel, gy); rel = (hit.X - p.X) * sn + (hit.Z - p.Z) * cs; } float A = MathF.Max(rel, T.Fall(v, T.Alt) * .9f) + L / 2; if (p.Rk > 0) A = MathF.Max(A, 330); bool low = T.D.Low && p.Ph_ == AirPh.Run && !p.Dropped && p.Am > 0; float Y = gy + p.Lift + (low ? Lim(.22f * al + 6, 30, T.Alt) : T.Alt); bool lead = p == F || p.Solo; float tl = T.Roll < .6f ? 3.5f : 1.9f;
        if (p.Ph_ == AirPh.App && (lead ? al > MathF.Max(rel + L / 2, p.Rk > 0 ? 280 : 0) && MathF.Abs(la) < 16 && MathF.Abs(he) < .09f && al < A + 700 : F.Ph_ == AirPh.Run)) p.Ph_ = AirPh.Run;
        if (!lead) Tail(b, p, F, Y);
        else if (p.Ph_ == AirPh.Run || MathF.Abs(la) < 1.1f * v && MathF.Abs(he) < .5f && al > rel + L / 2 + .4f * v) Head(p, T, a.DirIn - Lim(la / (tl * v), -.5f, .5f), Y, 1);
        else
        {
            // 绕到攻击航线后头去：几种航线里挑最短的，先转第一个弯。航线尽头离目标远近、转弯松紧都试几档
            var best = new Dubins(); float bs = 1e9f, lead0 = 90 + .9f * v; float ax = tx + cs * F.Ofs, az = tz - sn * F.Ofs; for (int i = 0; i < 5; i++) { float f = i == 0 ? .8f : i == 1 ? .9f : 1, l = i < 3 ? 1 : i == 3 ? .6f : .3f, g = A + lead0 * l; var q = Dubins.Of(p.X, p.Z, p.H, ax - sn * g, az - cs * g, a.DirIn, v / (T.D.Turn * f)); if (q.Ok && (bs > 1e8f || q.L < bs - 300)) { best = q; bs = q.L; } if (bs < p.Rem + 30) break; } p.Rem = bs; float w = !best.Ok ? 0 : best.T > .02f ? best.S * MathF.Min(best.T, .9f) : best.P > 6 ? 0 : best.E * MathF.Min(best.Q, .9f); Head(p, T, p.H + w, Y, 1);
        }
        if (p.Ph_ != AirPh.Run) return; if (lead && !p.Dropped && p.GoN < 2 && al < rel + L / 2 + .4f * v && (MathF.Abs(la) > 26 || MathF.Abs(he) > .13f)) { p.Ph_ = AirPh.App; p.GoN++; p.Rem = 0; if (p != F) p.Solo = true; return; }   // 没对准：转一圈再来
        if (p.Am > 0 && al < A + 420 && al > 60 && (low || T.D.Low)) { p.Fired = true; Strafe(b, p, T, 1); } if (p.Rk > 0 && al > 70 && al < 420) Rocket(b, p, T, new(tx, gy + .4f, tz));
        int n = T.Fit.NBomb + T.Fit.NBomb2; if (am != null && (p.Dropped || al < rel + L / 2)) { p.Drop -= v * C.DT; while (p.Drop <= 0 && p.Bm + p.Bm2 > 0) { p.Drop += L / Math.Max(1, n - 1); Release(b, p, T); } }
        if (p.Bm + p.Bm2 == 0 && (p.Dropped || al < 0) || al < -L) p.Ph_ = AirPh.Out;
    }
    // 僚机跟着长机：横着差多少就往那边偏一点，前后差多少就快一点慢一点
    void Tail(AirBrain b, AirRec.Plane p, AirRec.Plane F, float y)
    {
        var (sn, cs) = MathF.SinCos(F.H); float g = p.Ofs - F.Ofs, r = p.La - F.La, dx = F.X + cs * g + sn * r - p.X, dz = F.Z - sn * g + cs * r - p.Z, o = dx * cs - dz * sn, al = dx * sn + dz * cs, w = Lim(.2f * al, -.12f * p.V, .15f * p.V); Head(p, b.T, F.H + Lim(o / 90, -.45f, .45f) + F.Yaw * .62f, y + p.Lift - F.Lift, 1.25f); p.X += sn * w * C.DT; p.Z += cs * w * C.DT;
    }
    void Release(AirBrain b, AirRec.Plane p, AirType T)
    {
        var f = T.Fit; bool two = p.Bm2 > 0 && (p.Bm == 0 || p.Bm2 * f.NBomb > p.Bm * f.NBomb2); var am = two ? f.Bomb2 : f.Napalm ?? f.Bomb; int left = p.Bm + p.Bm2; if (two) p.Bm2--; else p.Bm--; p.Dropped = true; p.Show(); var r = B.Rng(b.U.O + p.I, Use.Fire, 64 + left); float k = B.T - p.FkT < 1.6f ? 3 : 1, sd = left % 2 == 0 ? .5f : -.5f; bool bay = T.D.Big || T.D.Hv;
        var v = p.Vel + p.Ax * (r.Tri() * 2.4f * k) + p.Az * (r.Tri() * 2.4f * k) - p.Ay * .6f; var q = p.World(left <= T.External ? AirType.Store(left - 1) : new Vector3(bay ? 0 : sd * (T.D.Dive ? .1f : MathF.Min(3, T.Half * .5f)), -1.2f, 0));
        ushort track = T.BombCep > 0 ? MarkBomb(b, p, left) : (ushort)0;
        B.Phys.Fire(new Shot { P = q, V = v, Ammo = (short)am.Id, Man = -1, Un = b.U.Id, Track = track,
            Tgt = track == 0 ? b.A.Job.Target : -1, Fac = b.U.Fac, SkipVeh = -1, SkipBox = -1 });
        B.Say(new Ev { T = EvT.Bomb, P = q, V = v, A = b.U.Id, B = p.I, C = am.Id, F = am.M, Fac = b.U.Fac }); p.BmT = B.T; b.U.ShotT = B.T;
    }

    // ---------- 俯冲轰炸 ----------
    void Diver(AirBrain b, AirRec.Plane p)
    {
        var a = b.A; var T = b.T; float gy = G(a.Mx, a.Mz), tx = a.Mx + p.AimE.X, tz = a.Mz + p.AimE.Y, dx = tx - p.X, dz = tz - p.Z, d = M0.Hyp(dx, dz), h = p.Y - gy, e = M0.Wrap(MathF.Atan2(dx, dz) - p.H); if (p.Ph_ == AirPh.App)
        {
            float w = p.I * 1.1f; Steer(p, T, tx, gy + 330 + p.Lift, tz, 1); if (d < MathF.Max(60, .42f * h + .9f * p.V) && MathF.Abs(e) < .9f && p.T > w) p.Ph_ = AirPh.Run; else if (d < 70 && MathF.Abs(e) > 1.2f) p.Ph_ = AirPh.Ext; return;
        }
        if (p.Ph_ == AirPh.Ext) { Head(p, T, p.H, gy + 330 + p.Lift, .6f); if (d > 520) p.Ph_ = AirPh.App; return; }
        var am = Load(T, p); float kx = h < 260 ? .7f : .25f, ax = tx, az = tz; if (am != null) { var q = Falls(am, p.Pos - p.Ay * 1.2f, p.Vel, gy); ax -= Lim((q.X - tx) * kx, -60, 60); az -= Lim((q.Z - tz) * kx, -60, 60); } Steer(p, T, ax, gy, az, 1.4f, true, .75f);
        if (h < 118 + MathF.Max(0, -p.P - .9f) * 40) { while (p.Bm + p.Bm2 > 0) Release(b, p, T); p.Ph_ = AirPh.Out; } else if (d > 400 || MathF.Abs(e) > 1.4f && d > 40) p.Ph_ = AirPh.Ext;
    }

    // ---------- 战斗机、攻击机 ----------
    void Fighter(AirBrain b, AirRec.Plane p, AirRec.Plane F)
    {
        var a = b.A; var T = b.T; var u = b.U; float t = B.T; if (p.BrkT > t) { Head(p, T, p.H + p.BrkS * 1.3f, p.Y - 25, 1.2f); return; }
        // 空中有敌机：先打飞机。只会对付地面的攻击机不去追
        bool cap = a.CapOn;
        if (a.Job.T == Ord.Bomb) p.Dog = -1; // 指定了对地区域时保持攻击航线，巡逻和点名攻击另算
        else if ((B.Tick + u.Id + p.I * 2) % 5 == 0) Hunt(b, p, cap);
        if (p.Dog >= 0 && (cap || p.DogT < 45)) { if (Chase(b, p)) return; } else if (p.Dog >= 0) p.Dog = -1; if (cap) { Patrol(b, p, F); return; }
        // 制导挂载先平飞完成投放，再按余弹进行后续扫射。低空直扑会让末枚来不及横移到另一个目标。
        if (T.BombCep > 0 && p.Bm > 0)
        {
            Level(b, p, F);
            if (p.Ph_ == AirPh.Out && (p.Am > .05f || Agm(p, T)))
            { p.Ph_ = AirPh.Ext; p.Pass++; p.Gt = p.GtMan = -1; }
            return;
        }
        float f = T.D.W2 || T.D.Cw ? 1.55f : 1, rg = T.D.W2 || T.D.Cw ? 1.4f : 1; bool w2 = f > 1; if (p.Ph_ is AirPh.App or AirPh.Cap)
        {
            p.Ph_ = AirPh.App; if (p.Gt == -1) { Aimed(b, p); if (p.Gt < 0 && a.Job.T != Ord.Bomb && p.Pass > 0) { p.Ph_ = AirPh.Out; return; } } Spot(b, p, out float gx, out float gy, out float gz); float dx = gx - p.X, dz = gz - p.Z, D = M0.Hyp(dx, dz), ip = p.Pass == 0 ? Lim(D - 330 * f, 0, 260) : 0; var (sd, cd) = MathF.SinCos(p.RunDir); float ox = gx - sd * ip + cd * p.Ofs * .5f, oz = gz - cd * ip - sd * p.Ofs * .5f; Steer(p, T, ox, gy + (D > 420 * f ? 125 : 95) * rg + p.Lift, oz, 1); float e = M0.Wrap(MathF.Atan2(dx, dz) - p.H);
            if (D < 330 * f && MathF.Abs(e) < .22f) { p.Ph_ = AirPh.Run; p.Slide = 0; p.Fired = false; } else if (D < 120 * f) p.Ph_ = AirPh.Ext; if (p.Am <= .05f && p.Bm + p.Bm2 + p.Rk == 0 && !Agm(p, T)) p.Ph_ = AirPh.Out; return;
        }
        if (p.Ph_ == AirPh.Run)
        {
            Spot(b, p, out float gx, out float gy, out float gz); var (sn, cs) = MathF.SinCos(p.H); float D = M0.Hyp(gx - p.X, gz - p.Z), k = Lim((290 * f - D) / (220 * f), 0, 1), sl = p.Bm + p.Bm2 > 0 || p.Rk > 0 ? 0 : -34 + 68 * k; var to = new Vector3(gx + sn * sl, gy + .6f, gz + cs * sl);
            if (a.Job.T == Ord.Bomb && sl != 0)
            {
                // 扫射沿航向展开。把瞄准点收在圈内，弹道和散布仍按武器本身计算。
                float dx = to.X - a.Mx, dz = to.Z - a.Mz, d = M0.Hyp(dx, dz);
                if (d > a.Job.R) { to.X = a.Mx + dx * (a.Job.R / d); to.Z = a.Mz + dz * (a.Job.R / d); }
                to.X = Lim(to.X, -B.Half, B.Half); to.Z = Lim(to.Z, -B.Half, B.Half);
                to.Y = G(to.X, to.Z) + .6f;
            }
            float e = M0.Wrap(MathF.Atan2(gx - p.X, gz - p.Z) - p.H);
            Steer(p, T, to.X, to.Y, to.Z, 1, false, 1, true); p.Aim = to; if (p.Rk > 0 && D > 90 && D < 300 * rg && MathF.Abs(e) < .2f) Rocket(b, p, T, new(gx, gy + .5f, gz)); if (p.Am > 0 && D < 285 * f && D > 45 * f && MathF.Abs(e) < .35f) Strafe(b, p, T, 0);
            var am = Load(T, p);
            if (am != null && B.T > p.BmT + .16f)
            {
                // 航弹按挂架顺序间隔投放。把投弹带的中点放到瞄准点，首枚提前半段，末枚自然落在远侧。
                // 高速机载弹多时缩短这次投放的瞄准提前量，保持进场时有余地修正航向。
                var q = Falls(am, p.Pos - p.Ay * 1.2f, p.Vel, gy);
                float spacing = p.V * MathF.Ceiling(.16f / C.DT) * C.DT;
                float lead = MathF.Min(95, .5f * spacing * (p.Bm + p.Bm2 - 1));
                float along = (gx - p.X) * sn + (gz - p.Z) * cs;
                if ((q.X - p.X) * sn + (q.Z - p.Z) * cs > along - lead - 4 && along > 8) Release(b, p, T);
            }
            if (D < (w2 ? 95 : 38) && !(am != null && p.Bm + p.Bm2 > 0 && D > 30) || MathF.Abs(e) > 1.1f) { p.Ph_ = AirPh.Ext; p.Pass++; p.Gt = -1; }
            return;
        }
        // 拉起来往前飞一段再转回来
        float ed = M0.Hyp(a.Mx - p.X, a.Mz - p.Z); Head(p, T, p.H, G(p.X, p.Z) + 120 * rg + p.Lift, .6f); if (p.Pass >= (w2 ? 4 : 5) || p.Am <= .05f && p.Bm + p.Bm2 + p.Rk == 0 && !Agm(p, T)) p.Ph_ = AirPh.Out; else if (ed > (w2 ? 620 : 390) || MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) > B.Half + 160) p.Ph_ = AirPh.App;
    }
    bool Agm(AirRec.Plane p, AirType T) { var m = T.Fit.Miss; for (int i = 0; i < m.Length && i < 3; i++) if (m[i].M.Pk == null && p.Ms[i] > 0) return true; return false; }
    // 圈选时只在圈内搜寻。点名攻击沿用追踪目标的范围。
    void Aimed(AirBrain b, AirRec.Plane p)
    {
        var a = b.A; float bs = 1e9f; p.Gt = -2; foreach (var e in B.Units) { if (!e.Here || e.RideIn >= 0 || e.Cls == Cls.Air || !B.Foe(e, b.U) || (e.SeenBy >> b.U.Fac & 1) == 0 || e.Veh is { Dead: true }) continue; float d = M0.Hyp(e.X - a.Mx, e.Z - a.Mz); if (d > (a.Job.T == Ord.Bomb ? a.Job.R : e.Id == a.Job.Target ? 275 : 75)) continue; d += (e.Id == a.Job.Target ? -80 : 0) + (e.Veh != null && b.T.Fit.Bomb == null && b.T.Fit.Rocket == null && b.T.Gun * (J.F(b.T.D.Raw, "ca", 8)) < 90 ? 40 : 0); if (d < bs) { bs = d; p.Gt = e.Id; } }
        p.GtMan = -1; if (p.Gt >= 0 && B.Units[p.Gt] is { Veh: null } q) { var r = B.Rng(b.U.O + p.I, Use.Aim, 5); for (int k = 0; k < 6; k++) { int i = q.O + r.I(q.N0); if (B.M.Here(i)) { p.GtMan = i; break; } } }
    }
    void Spot(AirBrain b, AirRec.Plane p, out float x, out float y, out float z)
    {
        var a = b.A; x = a.Mx; z = a.Mz;
        if (p.Gt >= 0 && B.Units[p.Gt] is { Here: true } e)
        {
            if (e.Veh is { } v) { x = v.X; z = v.Z; }
            else if (p.GtMan >= 0 && B.M.Here(p.GtMan)) { x = B.M.X[p.GtMan]; z = B.M.Z[p.GtMan]; }
            else { x = e.X; z = e.Z; }
            // 进场期间人、车都可能出圈，不能把一次区域攻击变成沿途追击。
            if (a.Job.T == Ord.Bomb && M0.Hyp(x - a.Mx, z - a.Mz) > a.Job.R)
            { x = a.Mx; z = a.Mz; p.Gt = -2; p.GtMan = -1; }
        }
        y = G(x, z);
    }

    // ---------- 巡逻 ----------
    void Patrol(AirBrain b, AirRec.Plane p, AirRec.Plane F)
    {
        var a = b.A; var T = b.T; float d = M0.Hyp(p.X - a.Mx, p.Z - a.Mz); if (p == F)
        {
            float cx = Lim(a.Mx, 240 - B.Half, B.Half - 240), cz = Lim(a.Mz, 210 - B.Half, B.Half - 210); if (a.CapT > 0 && d < 300 && a.Gx == 0) { a.Gx = 1; Msg(b.U, b.U.Name + " 到达巡逻区", p.Pos); } float g = MathF.Atan2((p.Z - cz) / 180, (p.X - cx) / 235) + .6f; Steer(p, T, cx + 235 * MathF.Cos(g), G(p.X, p.Z) + 235 + p.Lift, cz + 180 * MathF.Sin(g), .85f); if (p.Am <= .05f && NoAam(p, T) || a.CapT > 200) { a.CapOn = false; foreach (var q in a.Planes) if (q.On) q.Ph_ = AirPh.Out; } return;
        }
        var (sn, cs) = MathF.SinCos(F.H); int q2 = (p.I + 1) / 2; float sd = p.I % 2 == 1 ? 1 : -1, gx = sd * 1.9f * T.D.Span * q2, gb = -2.2f * T.D.Len * q2, dx = F.X + cs * gx + sn * gb - p.X, dz = F.Z - sn * gx + cs * gb - p.Z, o = dx * cs - dz * sn, al = dx * sn + dz * cs; if (M0.Hyp(dx, dz) > 260) { Steer(p, T, F.X + F.Vel.X, F.Y, F.Z + F.Vel.Z, 1.1f); return; } Head(p, T, F.H + Lim(o / 40, -.7f, .7f) + F.Yaw * .62f, F.Y + 2, 1.25f); float w = Lim(.2f * al, -7, 9); p.X += sn * w * C.DT; p.Z += cs * w * C.DT;
    }
    bool NoAam(AirRec.Plane p, AirType T) { var m = T.Fit.Miss; for (int i = 0; i < m.Length && i < 3; i++) if (m[i].M.Pk != null && p.Ms[i] > 0) return false; return true; }

    // ---------- 空战 ----------
    void Hunt(AirBrain b, AirRec.Plane p, bool cap)
    {
        var a = b.A; bool aam = !NoAam(p, b.T); int cur = p.Dog, cp = p.DogP; p.Dog = -1; if (p.Am <= 0 && !aam) return; if (cap && M0.Hyp(p.X - a.Mx, p.Z - a.Mz) > 560 + 340) return; float bs = 1e9f; foreach (var o in All)
        {
            if (!B.Foe(o.U, b.U)) continue; foreach (var q in o.A.Planes)
            {
                if (!q.On || q.Gear) continue; float d = Vector3.Distance(q.Pos, p.Pos); if (d > 460 && !(cap && M0.Hyp(q.X - a.Mx, q.Z - a.Mz) < 560)) continue; if (MathF.Abs(q.X) > B.Half + 300 || MathF.Abs(q.Z) > B.Half + 300) continue; float s = d + (q.Ph_ == AirPh.Out ? 260 : 0) + (o.U.Id == a.Job.Target ? -120 : 0) - (o.U.Id == cur && q.I == cp ? 60 : 0); foreach (var m in a.Planes) if (m != p && m.On && m.Dog == o.U.Id && m.DogP == q.I) s += 170; if (s < bs) { bs = s; p.Dog = o.U.Id; p.DogP = q.I; }
            }
        }
        if (p.Dog < 0) p.DogT = 0;
    }
    bool Chase(AirBrain b, AirRec.Plane p)
    {
        var o = B.Units[p.Dog]; var q = o.Air.Planes[p.DogP]; if (!q.On) { p.Dog = -1; return false; } var T = b.T; p.DogT += C.DT; float d = Vector3.Distance(q.Pos, p.Pos), tm = d / 420 * .8f; var to = q.Pos + q.Vel * tm; float g = G(p.X, p.Z), vm = d < 60 && Vector3.Dot(q.Vel, p.Az) > 0 ? .8f : 1.05f; Steer(p, T, to.X, MathF.Max(to.Y, g + 40), to.Z, 1.15f, false, vm); p.Frame();
        if (p.Am > 0 && d < 240) { var n = Vector3.Normalize(to - p.Pos); if (Vector3.Dot(n, p.Az) > .987f) { bool hit = Guns(b, p, T, q.Pos, q.Vel, .07f); if (hit && !q.A.Ty.D.Bm && !q.A.Ty.D.Hel && B.T > q.BrkN) { var r = B.Rng(o.O + q.I, Use.Fly, 7); q.BrkN = B.T + 3; if (r.P(.6f)) { q.BrkT = B.T + r.R(1.6f, 3.2f); q.BrkS = r.P(.5f) ? 1 : -1; } } } } return true;
    }
    // 轰炸机的尾枪：半秒一个短点射
    void Rear(AirBrain b, AirRec.Plane p)
    {
        float gs = p.Gunners; if (gs <= 0 || b.T.Fit.Guns.Length == 0) return; AirRec.Plane e = null; float bd = 260; foreach (var o in All) if (B.Foe(o.U, b.U)) foreach (var q in o.A.Planes) { if (!q.On) continue; var w = q.Pos - p.Pos; float d = w.Length(); if (d < bd && Vector3.Dot(w / MathF.Max(1, d), p.Az) < .25f) { bd = d; e = q; } } if (e == null) return;
        var g = b.T.Fit.Guns[^1]; var r = B.Rng(b.U.O + p.I, Use.Fire, 3); int n = (int)MathF.Round(Math.Min(4, b.T.Gun) * gs * .5f / MathF.Max(.05f, g.Ap.Cycle) * .35f); for (int i = 0; i < n; i++) Bullet(b, p, g.Ap.Ammo, p.World(new(0, b.T.Body.Y1 + .4f, -.5f)), e.Pos, e.Vel, .016f, ref r); if (n > 0) { p.ShotT = b.U.ShotT = B.T; B.Say(new Ev { T = EvT.Shot, P = p.Pos, V = Vector3.Normalize(e.Pos - p.Pos), A = b.U.Id, B = b.U.O + p.I, C = g.Ap.Ammo.Id, F = g.Ap.Ammo.DRef * 1000, Fac = b.U.Fac }); }
    }
}
