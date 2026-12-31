using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

// 飞机挨打。外形是几个盒子加上真实翼面、真实桨叶；子弹打进机身以后顺着它自己的路线往里走，碰到人、发动机、油箱才算打中。
// 一发子弹的伤害只看打中时剩下的动能和装药：步枪弹约 1.5，12.7 毫米约 3.5，20 毫米榴弹约 10，30 毫米约 27
public sealed partial class Aircraft
{
    struct Ent { public AirBrain B; public AirRec.Plane P; public Vector3 C; public float R2; public int Un; }
    Ent[] _e = new Ent[16]; int _n; Vector3 _lo, _hi;
    // 部位号：0 机身 1 尾梁 2 尾翼 3 左翼 4 右翼 5 旋翼 6 后旋翼
    const int PBody = 0, PBoom = 1, PTail = 2, PLw = 3, PRw = 4, PRot = 5;

    void Boxes()
    {
        _n = 0; _lo = new(1e9f); _hi = new(-1e9f); foreach (var b in All) { if (b.U.State == UState.Wait) continue; foreach (var p in b.A.Planes) { if (p.Gone) continue; if (_n == _e.Length) Array.Resize(ref _e, _n * 2); p.Frame(); float r = p.Down ? MathF.Min(b.T.R, b.T.D.Len * .6f) : b.T.R; var c = p.Pos + p.Ay * b.T.Mid; _e[_n++] = new Ent { B = b, P = p, C = c, R2 = r * r, Un = b.U.Id }; _lo = Vector3.Min(_lo, c - new Vector3(r)); _hi = Vector3.Max(_hi, c + new Vector3(r)); } }
    }

    public bool Ray(Vector3 a, Vector3 b, int skip, out HullHit h)
    {
        h = default; if (_n == 0) return false; if (a.Y > _hi.Y && b.Y > _hi.Y || a.Y < _lo.Y && b.Y < _lo.Y || a.X > _hi.X && b.X > _hi.X || a.X < _lo.X && b.X < _lo.X || a.Z > _hi.Z && b.Z > _hi.Z || a.Z < _lo.Z && b.Z < _lo.Z) return false; var d = b - a; float dd = d.LengthSquared(), best = 1; bool any = false; if (dd < 1e-8f) return false;
        for (int i = 0; i < _n; i++)
        {
            ref var e = ref _e[i]; if (e.Un == skip) continue; var m = e.C - a; float t = Math.Clamp(Vector3.Dot(m, d) / dd, 0, 1); if ((m - d * t).LengthSquared() > e.R2) continue; var o = e.P.Local(a); var v = e.P.Localv(d); if (!Trace(e.B.T, e.P, o, v, ref best, out int part, out var n)) continue; any = true; var w = e.P.Dirw(n); h = new HullHit { Un = e.Un, Plane = e.P.I, Part = part, T = best, P = a + d * best, N = w, Cos = MathF.Abs(Vector3.Dot(w, d)) / MathF.Sqrt(dd) };
        }
        return any;
    }
    static bool Box(in Bx6 x, in Vector3 o, in Vector3 v, ref float best, out Vector3 n) { n = default; if (!x.On || !x.Slab(o, v, out float t0, out _, out int ax, out int sg)) return false; t0 = MathF.Max(0, t0); if (t0 >= best) return false; best = t0; n = ax == 0 ? new(sg, 0, 0) : ax == 1 ? new(0, sg, 0) : new(0, 0, sg); return true; }
    static bool Clip(float start, float delta, ref float lo, ref float hi)
    {
        if (MathF.Abs(delta) < 1e-7f) return start >= 0;
        if (delta > 0) lo = MathF.Max(lo, -start / delta);
        else hi = MathF.Min(hi, -start / delta);
        return lo <= hi;
    }
    static bool Trace(AirType T, AirRec.Plane p, in Vector3 o, in Vector3 v, ref float best, out int part, out Vector3 n)
    {
        part = -1; n = default; if (Box(T.Body, o, v, ref best, out var q)) { part = PBody; n = q; } if (Box(T.Boom, o, v, ref best, out q)) { part = PBoom; n = q; } if (p.Down) return part >= 0; if ((p.Cut & 4) == 0) { if (Box(T.Fin, o, v, ref best, out q)) { part = PTail; n = q; } if (Box(T.Tail, o, v, ref best, out q)) { part = PTail; n = q; } }
        if (T.Half > 0)
        {
            if (T.Wing != null)
            {
                // 飞翼按多段前后缘裁剪。远离机身的空隙和后缘锯齿不应挡弹。
                for (int s = -1; s <= 1; s += 2)
                for (int i = 1; i < T.Wing.Length; i++)
                {
                    if (i > 2 && (p.Cut & (s > 0 ? 1 : 2)) != 0) continue;
                    var l = T.Wing[i - 1]; var r = T.Wing[i];
                    float x = s * o.X, dx = s * v.X;
                    float u = (x - l.x) / (r.x - l.x), du = dx / (r.x - l.x);
                    float lo = 0, hi = best;
                    if (!Clip(x - l.x, dx, ref lo, ref hi) || !Clip(r.x - x, -dx, ref lo, ref hi) ||
                        !Clip(o.Z - l.rear - u * (r.rear - l.rear), v.Z - du * (r.rear - l.rear), ref lo, ref hi) ||
                        !Clip(l.front + u * (r.front - l.front) - o.Z, du * (r.front - l.front) - v.Z, ref lo, ref hi) ||
                        !Clip(l.h + u * (r.h - l.h) - o.Y, du * (r.h - l.h) - v.Y, ref lo, ref hi) ||
                        !Clip(l.h + u * (r.h - l.h) + o.Y, du * (r.h - l.h) + v.Y, ref lo, ref hi) || lo >= best) continue;
                    best = lo;
                    part = x + dx * lo < T.Body.X1 ? PBody : s > 0 ? PLw : PRw;
                    n = v.Y > 0 ? -Vector3.UnitY : Vector3.UnitY;
                }
            }
            else if (T.Bi)
            {
                // 双翼机断掉一侧时，上下两片翼面都不再挡弹。机体坐标的正 X 是左侧。
                float x0 = (p.Cut & 2) == 0 ? -T.Half : 0, x1 = (p.Cut & 1) == 0 ? T.Half : 0;
                for (int s = 0; s < 2 && x0 < x1; s++)
                {
                    float y = s == 0 ? T.Y0 : T.Y1;
                    if (Box(new Bx6(x0, x1, y - .06f, y + .06f, T.Zr, T.Zf), o, v, ref best, out q)) { part = x0 == 0 || o.X + v.X * best > 0 ? PLw : PRw; n = q; }
                }
            }
            else for (int s = 1; s >= -1; s -= 2)
                {
                    // 上反角：把翼面剪切成水平的板子再求交
                    if ((p.Cut & (s > 0 ? 1u : 2u)) != 0) continue; float k = (T.Y1 - T.Y0) / T.Half, rg = T.Zf - T.Zr; var o2 = new Vector3(o.X * s, o.Y - T.Y0 - k * o.X * s, o.Z); var v2 = new Vector3(v.X * s, v.Y - k * v.X * s, v.Z); var bx = new Bx6(T.Body.X1 * .8f, T.Half, -.055f * rg * (T.Swept ? .5f : 1), .055f * rg * (T.Swept ? .5f : 1), T.Zr, T.Zf); float t = best; if (!Box(bx, o2, v2, ref t, out q)) continue; float x = o2.X + v2.X * t, z = o2.Z + v2.Z * t, f = x / T.Half, z1 = T.Swept ? T.Zf - .7f * f * rg : T.Zf - .3f * f * rg, z0 = T.Swept ? z1 - (.62f - .32f * f) * rg : T.Zr + .15f * f * rg; if (z > z1 || z < z0) continue; best = t; part = s > 0 ? PLw : PRw; n = new Vector3(q.X * s, q.Y, q.Z);
                }
        }
        if (T.Hub.Length > 0 && (p.Cut & 8) == 0) for (int i = 0; i < T.Hub.Length; i++)
            {
                // 真桨叶：四片，每片约半米宽，转到哪算哪
                var c = T.Hub[i]; if (MathF.Abs(v.Y) < 1e-5f) continue; float t = (c.Y - o.Y) / v.Y; if (t < 0 || t >= best) continue; float x = o.X + v.X * t - c.X, z = o.Z + v.Z * t - c.Z, r2 = x * x + z * z; if (r2 > T.Rr * T.Rr || r2 < .3f) continue; float r = MathF.Sqrt(r2), a = MathF.Atan2(x, z) - p.RotA * (i == 0 ? 1 : -1); a -= MathF.Floor(a / (C.PI / 2)) * (C.PI / 2); a = MathF.Min(a, C.PI / 2 - a); if (r * MathF.Sin(a) > .025f * T.Rr + .05f) continue; best = t; part = PRot + i; n = new(0, -MathF.Sign(v.Y), 0);
            }
        return part >= 0;
    }

    // ---------- 打中 ----------
    static float Kick(AmmoDef a, float e, float w) => 1.7f * MathF.Sqrt(MathF.Max(0, e) / 3000) + (w > 0 ? 1.7f * MathF.Pow(w * 1000, .55f) : 0);
    public void Hit(in HullHit h, ref Threat t, in Shot s, ref Rand r)
    {
        var u = B.Units[h.Un]; var b = (AirBrain)u.Brain; var p = b.A.Planes[h.Plane]; var a = t.Ammo; float cal = MathF.Max(a?.Dc ?? t.Dc, a != null && a.Kind != Contact2.Rod ? a.DRef * 1000 : 0), w = a != null && a.Burst >= 0 && a.Fuze != 0 ? B.Ph.Bursts[a.Burst].W : 0; var dir = s.V.LengthSquared() > 1 ? Vector3.Normalize(s.V) : -h.N;
        if (p.Down) { t.E = t.E > 40000 ? t.E * .5f : 0; return; } bool big = cal >= 18 || w > 0; float d = Kick(a, t.E, w); By(s.Man, s.Un, s.Fac, h.P - dir * 50, cal >= 40 ? Cause.Ball : t.Kind == Contact2.Point && t.V < 120 ? Cause.Arrow : Cause.Bullet);
        B.Say(new Ev { T = EvT.AirHit, P = h.P, V = h.N, A = u.Id, B = h.Plane, C = h.Part, F = cal, Fac = u.Fac }); p.ByMan = s.Man; p.ByUnit = s.Un; p.ByFac = s.Fac; u.LastHit = p.HitT = B.T; b.A.HitT = B.T; b.A.HitX = s.P.X; b.A.HitZ = s.P.Z; if (w > 0) p.DirTick = B.Tick; float left = t.E; t.E = w > 0 ? 0 : t.E * (cal > 60 ? .85f : .55f);
        if (p.Dead) return; Tear(b, p, h.Part, p.Local(h.P), p.Localv(dir), d, big, left, ref r); Judge(b, p, Reason(p, h.Part));
    }

    // 子弹进来：先撕结构，再顺着弹道往里找人、发动机、油箱。l 是命中点，v 是方向（机体坐标）；d 伤害量；e 剩余动能，太小的（箭、石子）伤不到里头
    void Tear(AirBrain b, AirRec.Plane p, int part, Vector3 l, Vector3 v, float d, bool big, float e, ref Rand r)
    {
        var T = b.T; float hp = T.Hp, st = big ? 1 : .62f, arm = big ? 1 : 1 - T.Plt; if (part is PLw or PRw) { float q = d / (hp * 1.45f) * (1.25f - .6f * MathF.Min(1, MathF.Abs(l.X) / T.Half)) * st * T.Wk; if (part == PLw) p.Wl += q; else p.Wr += q; }
        else if (part >= PRot) p.Rot += d / (.42f * hp) * st * (big ? 1 : .35f); else if (part is PTail or PBoom) { if (T.D.Hel) p.TRot += d / (.26f * hp) * (l.Z < T.Boom.Z0 + 1.6f || part == PTail ? 1 : .35f) * st * (big ? 1 : .6f); else p.Tail += d / (1.45f * hp) * st * T.Wk; } else p.Fuse += d / (2.4f * hp) * st;
        if (part is PTail or PBoom or >= PRot || e < 250 && !big) return; float bud = 1, deep = big ? 5 : 3.5f; Span<int> done = stackalloc int[8]; int nd = 0;
        // 由近到远：每次挑弹道上最近的一样东西
        for (int step = 0; step < 6 && bud > 0; step++)
        {
            float bt = deep; int bi = -1; for (int i = 0; i < p.Cr.Length + p.En.Length + p.Tk.Length && i < 30; i++)
            {
                bool old = false; for (int k = 0; k < nd; k++) if (done[k] == i) old = true; if (old) continue; Vector3 c; float rr, sy = 1; if (i < p.Cr.Length) { var q = T.S[i]; c = new(q.X, q.Y, q.Z); rr = .27f; sy = .62f; } else if (i < p.Cr.Length + p.En.Length) { c = T.Eng[i - p.Cr.Length]; rr = T.Er * .85f; } else { var q = T.Tank[i - p.Cr.Length - p.En.Length]; c = q.P; rr = q.R; }
                var m = c - l; float t = Vector3.Dot(m, v); if (t < -rr || t >= bt) continue; var off = m - v * t; off.Y *= sy; if (off.LengthSquared() > rr * rr) continue; bt = MathF.Max(0, t); bi = i;
            }
            if (bi < 0 || nd >= done.Length) break; done[nd++] = bi; int ne = p.En.Length; if (bi < p.Cr.Length)
            {
                if (p.Cr[bi] > 0 && r.P((big ? .88f : .66f) * arm * bud)) { if (r.P((big ? .72f : .42f) + (p.Cr[bi] == 1 ? .6f : 0))) { p.Cr[bi] = 0; if (bi == p.Pilot) NoPilot(b, p, ref r); } else p.Cr[bi] = 1; bud -= big ? .35f : .8f; }
            }
            else if (bi < p.Cr.Length + ne) { if (r.P(.85f)) { p.En[bi - p.Cr.Length] += d / (hp * .17f * 2 / (1 + ne)) * arm * (T.D.Jet ? 1.1f : 1); bud -= .7f; if (p.FireT < 0 && r.P((big ? .17f : .10f) * (T.D.Jet ? 1.2f : 1) * Sz(T, d) * arm)) Ignite(p, 1, ref r); } }
            else { int k = bi - p.Cr.Length - ne; p.Tk[k] = MathF.Min(1.3f, p.Tk[k] + d / (.24f * hp) * (T.OldFuel ? .7f : 1) * arm * .5f); bud -= .3f; if (p.FireT < 0 && r.P((big ? .36f : .17f) * (T.D.Hel ? .6f : T.OldFuel ? .85f : 1.15f) * arm * Sz(T, d))) Ignite(p, 0, ref r); }
        }
        // 机舱里的步兵也挨着
        if (part == PBody && b.U.Riders is { Count: > 0 } && r.P(MathF.Min(.9f, .28f * bud + (big ? .3f : 0)))) Vs.Rider(b.U, big ? .8f : .5f, _bc, _bm, _bu, _bf, _bx, _bz, ref r);
    }
    static float Sz(AirType T, float d) => MathF.Min(1.4f, .35f + d / 7) * T.Fsz;
    void Ignite(AirRec.Plane p, byte s, ref Rand r) { p.FireT = B.T; p.FireS = s; p.FireEnd = B.T + 4 + 8 * r.F(); p.Burning = true; B.Say(new Ev { T = EvT.Fire, P = p.Pos, A = p.A.U.Id, B = p.I, F = 1, Fac = p.A.U.Fac }); }
    void NoPilot(AirBrain b, AirRec.Plane p, ref Rand r) { int c = b.T.Cop; if (c >= 0 && c < p.Cr.Length && c != p.Pilot && p.Cr[c] > 0) { p.Pilot = c; p.PilT = B.T + 2.2f + 1.5f * r.F(); Msg(b.U, $"{b.U.Name} 飞行员中弹，副驾驶接过操纵", p.Pos); } }

    static byte Reason(AirRec.Plane p, int part) => (byte)(part >= 0 ? part : 0);
    // 怎么掉的：1 断翼 2 断尾 3 机身散了 4 飞行员死了 5 起火 6 凌空爆炸 7 停车滑降 8 旋翼没了 9 尾桨没了 10 停车自旋
    public static readonly string[] WhyS = ["", "机翼被打断", "机尾被打掉", "机身解体", "飞行员中弹身亡", "起火坠落", "凌空爆炸", "发动机停车，往下滑降", "旋翼被打坏", "尾桨被打掉，打着转往下掉", "发动机停车，自旋迫降"];
    void Judge(AirBrain b, AirRec.Plane p, byte part)
    {
        if (p.Dead) return; p.Cond(); var T = b.T; int w = 0; if (p.Cr[p.Pilot] == 0) w = 4; else if (p.Wl >= 1 || p.Wr >= 1) w = 1; else if (p.Tail >= 1) w = 2; else if (p.Fuse >= 1) w = 3; else if (p.Rot >= 1) w = 8; else if (p.TRot >= 1) w = 9; else if (p.En.Length > 0 && p.EnginesOut == p.En.Length) w = p.FireT >= 0 && !T.D.Hel ? 5 : T.D.Hel ? 10 : 7; if (w > 0) Kill(b, p, (byte)w);
    }

    // ---------- 附近爆炸 ----------
    public void Blast(Vector3 q, float w, float nf, int byUnit, byte byFac, ref Rand r)
    {
        if (_n == 0) return; float reach = w < .06f ? 6 : MathF.Min(35, 9 + 15 * MathF.Pow(w, .4f)); if (q.Y > _hi.Y + reach || q.Y < _lo.Y - reach) return; for (int i = 0; i < _n; i++)
        {
            ref var e = ref _e[i]; var p = e.P; var b = e.B; if (p.Down) continue; float d = Vector3.Distance(e.C, q); if (d > reach + b.T.R * .5f) continue; bool direct = p.DirTick == B.Tick; var T = b.T; d = MathF.Max(.8f, d); float n = nf * T.Area / (4 * C.PI * d * d) * .8f, op = 45 * MathF.Pow(w, .6f) * MathF.Exp(-MathF.Max(0, d - T.D.Len * .15f) / (1.6f * MathF.Cbrt(w))); if (direct) { n = MathF.Min(n, 6) * .5f; op *= .2f; } if (n < .02f && op < .3f) continue;
            By(-1, byUnit, byFac, q, w > .02f ? Cause.Frag : Cause.Blast); int k = (int)n; if (r.P(n - k)) k++; float sc = 1; if (k > 14) { sc = k / 14f; k = 14; } p.ByMan = -1; p.ByUnit = byUnit; p.ByFac = byFac; Jolt(b, p, q); float ek = 5200 * MathF.Exp(-d / 26); for (int j = 0; j < k && !p.Dead; j++)
            {
                // 每块破片瞄着机体里随便一点飞过去
                var c = new Vector3(r.R(-1, 1), r.R(-1, 1), r.R(-1, 1)); bool wing = T.Half > 0 && r.P(.42f); var at = wing ? new Vector3(c.X * T.Half * .9f, T.Mid, (T.Zr + T.Zf) * .5f + c.Z * (T.Zf - T.Zr) * .3f) : new Vector3(c.X * T.Body.X1 * .8f, (T.Body.Y0 + T.Body.Y1) * .5f + c.Y * (T.Body.Y1 - T.Body.Y0) * .4f, (T.Body.Z0 + T.Body.Z1) * .5f + c.Z * (T.Body.Z1 - T.Body.Z0) * .5f); var from = p.Local(q); var v = at - from; float l = v.Length(); if (l < .01f) { v = Vector3.UnitZ; l = 1; } v /= l;
                int part = wing ? at.X > 0 ? PLw : PRw : T.D.Hel && r.P(.14f) ? PRot : r.P(.2f) ? PTail : PBody; Tear(b, p, part, at - v * MathF.Min(l, 1.6f), v, 1.7f * MathF.Sqrt(ek / 3000) * sc, false, ek, ref r);
            }
            if (op > 0) { p.Fuse += op / (2.4f * T.Hp); p.Wl += op / (1.9f * T.Hp) * T.Wk; p.Wr += op / (1.9f * T.Hp) * T.Wk; p.Tail += op / (2.6f * T.Hp) * (T.D.Hel ? 0 : 1); if (T.D.Hel) p.Rot += op / (.9f * T.Hp); } if (!p.Dead) Judge(b, p, PBody);
        }
    }
    void Jolt(AirBrain b, AirRec.Plane p, Vector3 q) { b.U.LastHit = p.HitT = p.FkT = B.T; b.A.HitT = B.T; b.A.HitX = q.X; b.A.HitZ = q.Z; B.Say(new Ev { T = EvT.AirHit, P = p.Pos, V = Vector3.UnitY, A = b.U.Id, B = p.I, C = -1, F = 0, Fac = b.U.Fac }); }

    // 火焰：停在地上的直升机挨着火会烧起来
    public void Burn(Vector3 q, float rad, float kw, float dt, int byUnit, byte byFac, ref Rand r)
    {
        if (_n == 0 || q.Y > _hi.Y + rad) return; for (int i = 0; i < _n; i++) { ref var e = ref _e[i]; var p = e.P; if (p.Dead || p.FireT >= 0 || MathF.Abs(p.Y - q.Y) > 4 + rad * .3f || M0.Hyp(p.X - q.X, p.Z - q.Z) > rad + 2) continue; if (r.P(1 - MathF.Exp(-kw * dt * .004f))) { By(-1, byUnit, byFac, q, Cause.Fire); Ignite(p, 0, ref r); p.Cond(); } }
    }
    // 一发大约能把一架打坏几成：电脑挑目标、算火力用
    public float Effect(AmmoDef a, Unit t, float d, float bearing) { if (t.Air == null) return 0; float v = a.V0, w = a.Burst >= 0 ? B.Ph.Bursts[a.Burst].W : 0; if (a.V0 > 1 && B.Phys.At(a, d, out float sp, out _, out _)) v = sp; return Math.Clamp(Kick(a, .5f * a.M * v * v, w) / MathF.Max(4, t.Air.Ty.Hp * .55f), 0, 1); }

    // ---------- 带着伤飞 ----------
    // 每刻：火越烧越大，油越漏越多，扑得灭扑不灭看命
    void Wounds(AirBrain b, AirRec.Plane p)
    {
        if (p.Hp >= 1 && p.FireT < 0) return; float t = B.T; if ((B.Tick + p.I * 7) % 100 == 0) { bool any = false; for (int i = 0; i < p.Tk.Length; i++) if (p.Tk[i] > .5f && p.Tk[i] < 1.3f) { p.Tk[i] += .012f; any = true; } if (any) { var r = B.Rng(b.U.O + p.I, Use.Burn, 2); foreach (float k in p.Tk) if (k > 1.25f && r.P(.05f)) { Array.Fill(p.En, 1); By(p.ByMan, p.ByUnit, p.ByFac, p.Pos, Cause.Crash); Judge(b, p, PBody); return; } } }
        if (p.FireT < 0) return; By(p.ByMan, p.ByUnit, p.ByFac, p.Pos, Cause.Fire); float ft = t - p.FireT; int tk = (int)(ft * C.HZ); if (tk == 50 || tk == 80) { var r = B.Rng(b.U.O + p.I, Use.Burn); if (r.P(p.FireS == 1 ? b.T.OldFuel ? .42f : .18f : .10f)) { if (p.FireS == 1) { int m = 0; for (int i = 1; i < p.En.Length; i++) if (p.En[i] > p.En[m]) m = i; if (p.En.Length > 0) p.En[m] = MathF.Max(1, p.En[m]); } p.FireT = -1; p.Burning = false; Judge(b, p, PBody); return; } }
        if (t >= p.FireEnd) { var r = B.Rng(b.U.O + p.I, Use.Burn, 1); float q = r.F(); byte w = q < .3f ? (byte)6 : q < .5f && !b.T.D.Hel ? (byte)1 : (byte)5; if (w == 1) p.Wl = MathF.Max(p.Wl, 1); Kill(b, p, w); }
    }
}
