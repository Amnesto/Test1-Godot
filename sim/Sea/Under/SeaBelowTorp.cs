using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 鱼雷：解算提前量、挑时机、转管子、一条条放出去；在水里按定速定深真跑，拐弯有快慢；碰炸看几何，磁性引信从龙骨下面过也响；自导的开机以后自己找
public sealed partial class SeaBelow
{
    struct Salvo { public int N, Shot, Tgt, NextAt, EndAt; public float Dir, Gap, Err, Far, Dr; public bool Slow, Force, Aimed, Sub; }   // 正在放的一组：几条、放了几条、打谁、下一条什么时候；扇面中线、两条之间差多少、这一组共同的误差；Dr 以为它吃水多深，Sub 以为它是水下的潜艇
    Salvo[] _sv; int[] _tNext, _tDone; Action<int> _runDo; int[] _hs = new int[256], _ord = new int[256]; float[] _hk = new float[256]; Vector3[] _hp = new Vector3[256], _hn = new Vector3[256];
    void TorpStart() { _sv = new Salvo[_n]; _tNext = new int[_n]; _tDone = new int[_n]; _runDo = Run1; for (int i = 0; i < _n; i++) _sv[i].Tgt = -1; }

    static float Gyro(TorpDef d) => d.Gyro > 0 ? d.Gyro : d.Homing || d.Wire ? 2.6f : .35f;
    // 从 (x,z) 用定速 v 去截一个匀速的目标：几秒碰上
    static bool Meet(float x, float z, float v, in Contact c, out float t)
    {
        float rx = c.X - x, rz = c.Z - z, ux = MathF.Sin(c.Dir) * c.V, uz = MathF.Cos(c.Dir) * c.V, a = v * v - ux * ux - uz * uz, b = rx * ux + rz * uz, r2 = rx * rx + rz * rz, q = b * b + a * r2; t = 0; if (q < 0) return false; q = MathF.Sqrt(q);
        if (MathF.Abs(a) < 1e-3f) { if (b >= 0) return false; t = -r2 / (2 * b); return true; } t = (b + q) / a; float t2 = (b - q) / a; if (t <= 0 || t2 > 0 && t2 < t) t = t2; return t > 0;
    }
    // 够得着就用快档；太远换慢档；都够不着返回假
    static bool Solve(TorpDef d, float x, float z, in Contact c, out float dir, out float run, out float t, out bool slow)
    {
        dir = run = t = 0; slow = false; for (int k = 0; k < 2; k++) { float v = k == 0 ? d.V : d.V2, far = k == 0 ? d.Run : d.Run2; if (v <= 0 || !Meet(x, z, v, c, out t)) continue; run = v * t; if (run > far * .92f) continue; slow = k == 1; dir = SeaM.Head(x, z, c.X + MathF.Sin(c.Dir) * c.V * t, c.Z + MathF.Cos(c.Dir) * c.V * t); return true; }
        return false;
    }
    TorpDef Def(SeaShip s) { foreach (ref readonly var d in s.H.Mounts.AsSpan()) if (d.K == MountK.Tube && d.Def >= 0) return B.Db.Torps[d.Def]; return null; }
    public override bool TorpAim(SeaShip s, SeaShip t, out float dir, out float run, out bool slow) { dir = run = 0; slow = false; var d = Def(s); return d != null && B.Sys.Sense.Knows(s, t.Id, out var c) && Solve(d, s.P.X, s.P.Z, c, out dir, out run, out _, out slow); }
    public override float TorpReach(SeaShip s) { float r = 0; if (!_tubes[s.Id]) return 0; for (int i = 0; i < s.MN; i++) { ref readonly var g = ref s.H.Mounts[i]; if (g.K != MountK.Tube || g.Def < 0) continue; ref var m = ref B.Mounts[s.MO + i]; if (m.S == MState.Ok && m.Left > 0) { var d = B.Db.Torps[g.Def]; r = MathF.Max(r, MathF.Max(d.Run, d.V2 > 0 ? d.Run2 : 0)); } } return r * .92f; }

    // 一条雷大约几成把握：瞄歪了多少、目标航向航速估错了多少，和它露出来的宽度比；跑得越久目标越可能已经拐弯
    float Odds(SeaShip s, TorpDef d, SeaShip t, in Contact c, float dir, float run, float time)
    {
        if (c.Sub || d.Homing && s.K.N.Homing > 0) return Seeker(s) * .8f * MathF.Exp(-time / 900); float rel = c.Dir - dir, wide = MathF.Abs(MathF.Sin(rel)) * t.T.L + MathF.Abs(MathF.Cos(rel)) * t.T.B, a = run * Aim(s) * .408f, b = Guess(s, c) * time + c.Err * .5f, off = MathF.Sqrt(a * a + b * b) + 1; return Erf(wide * .5f / (1.414f * off)) * MathF.Min(1, .1f + MathF.Exp(-time / 240)) * MathF.Min(.98f, Works(d, s.K.N));
    }
    // 目标航速估错几米每秒：盯的时间越长、火控越好越准，再好也差几分之一节
    float Guess(SeaShip s, in Contact c) => s.K.N.TorpErr * (.15f + c.V * .3f * (1 - s.K.Lead) * (1 + 1.5f * MathF.Exp(-(B.Tick - c.First) * SeaC.DT / 60)));
    static float Aim(SeaShip s) => s.K.N.TorpErr * (s.T.Sub ? .035f : .055f) * (1.6f - Math.Clamp(s.K.Skill, .2f, 1));   // 一组雷共同偏多少（弧度，三角分布的半宽）：潜艇稳稳地瞄，水面舰一边打炮一边放
    static float Works(TorpDef d, Navy n) => d.Reli * (n == null ? 1 : n.TorpOk / .9f);              // 可靠率：资料里型号本身的，再按这一国保养得好不好上下调（.9 是一般）
    static float Seeker(SeaShip s) => MathF.Min(1, 1.7f * s.K.N.Homing);                             // 自导头管用的几成：早年的声自导十条里也就五六条

    void Tubes(SeaShip s, SeaOut o)
    {
        int me = s.Id; ref var q = ref _sv[me]; var ms = s.Mounts; float hands = s.Men.All > 0 ? M0.Clamp01(s.Hands / (s.Men.All * .6f)) : 1; int ready = 0;
        for (int i = 0; i < ms.Length; i++)
        {
            ref readonly var g = ref s.H.Mounts[i]; if (g.K != MountK.Tube || g.Def < 0) continue; ref var m = ref ms[i]; int full = Math.Min((int)m.Barrels, m.Left); if (m.In > full) m.In = (byte)full;
            if (m.In < full && s.K.TorpReload > 0 && m.S == MState.Ok) { if (m.Load >= 1) m.Load = 0; m.Load += SeaC.DT / s.K.TorpReload * hands; if (m.Load >= 1) { m.Load = 1; m.In = (byte)full; } } else if (m.In == 0) m.Load = 0; if (m.S == MState.Ok) ready += m.In;
            if (q.N == 0 && m.Yaw != g.Dir) { m.YawWant = g.Dir; m.Yaw = M0.To(m.Yaw, g.Dir, .12f * SeaC.DT); }
        }
        if (!s.Fights) { q.N = 0; return; } if (q.N > 0) { Pour(s, o, ref q); return; } if (ready == 0) return;
        ref var p = ref s.Plan; bool force = p.TorpAt > _tDone[me]; if (force && B.Tick - p.TorpAt > 200) { _tDone[me] = p.TorpAt; force = false; } if (!B.Due(me, 5) || !force && (p.Torp != TorpP.Free || B.Tick < _tNext[me])) return;
        var d = Def(s); if (s.Sub.Depth > SeaWatch.Peri && !d.Homing && !d.Wire) return; int want = force && p.TorpTgt >= 0 ? p.TorpTgt : -1, best = -1; float bv = 0, bg = 0; Salvo bs = default; var eye = B.Sys.Sense; float reach = TorpReach(s);
        for (int j = want >= 0 ? want : 0; j < (want >= 0 ? want + 1 : _n); j++)
        {
            var t = B.Ships[j]; if (!t.Here || !B.Foe(s, t) || t.S is SState.Sinking or SState.Struck && !force || !eye.Knows(s, j, out var c) || !B.Fresh(c, force ? 30 : 8)) continue; float dx = c.X - s.P.X, dz = c.Z - s.P.Z, far = MathF.Sqrt(dx * dx + dz * dz); if (far > reach * 1.3f || far < d.ArmRun + 60 || c.Err > 40 + .15f * far && !d.Homing) continue;
            if (c.Sub ? (d.Roles & Role.Sub) == 0 || !d.Homing || s.K.N.Homing <= 0 || Chased(B.TeamOf(s), j) > 1 : (d.Roles & Role.Ship) == 0 && d.Roles != 0 || c.Known > 1 && t.T.Dr < 1.5f + d.Dia && !d.Homing || c.Known > 1 && t.T.Small && !force) continue;   // 打潜艇只有自导的才行；定深再浅也要从小船底下过去
            if (!Solve(d, s.P.X, s.P.Z, c, out float dir, out float run, out float time, out bool slow)) continue; if (!Bears(s, d, dir, out _)) continue;
            float ok = Odds(s, d, t, c, dir, run, time), floor = c.Sub ? .1f : s.T.Sub ? .3f : s.T.Small ? .2f : s.T.Dd ? .08f : .07f, away = MathF.Cos(c.Dir - dir) * c.V; if (away > 4) floor *= .65f; floor *= s.K.N.TorpBold;                             // 目标越走越远：再不放就没机会了
            if (!force && ok < floor || !Clear(s, dir, MathF.Min(run, 3000))) continue; float worth = ok * (c.Known > 1 ? MathF.Max(20, t.Cost) : 200) * (j == p.Tgt ? 2 : 1) * (j == want ? 9 : 1); if (worth <= bv) continue;
            float wide = MathF.Abs(MathF.Sin(c.Dir - dir)) * t.T.L + MathF.Abs(MathF.Cos(c.Dir - dir)) * t.T.B; int n = c.Sub ? 1 : d.Homing && s.K.N.Homing > 0 ? 2 : s.T.Sub ? s.K.Director && s.T.Tubes > 4 ? 4 : 2 : s.T.Small ? 2 : s.T.Dd ? Math.Max(2, (ready + 1) / 2) : 4;
            bv = worth; best = j; bg = time; bs = new Salvo { N = Math.Min(n, ready), Tgt = j, Dir = dir, Gap = n < 2 ? 0 : Math.Clamp(.7f * wide / run, .008f, .05f), Far = far, Slow = slow, Force = force, Sub = c.Sub, Dr = Deep(t, c), NextAt = B.Tick, EndAt = B.Tick + 250 };
        }
        if (best < 0) return; { var r = B.Rng(me, Use.SeaTorp); eye.Knows(s, best, out var c); bs.Err = r.Tri() * Aim(s) + r.Gauss() * Guess(s, c) * MathF.Abs(MathF.Sin(c.Dir - bs.Dir)) / MathF.Max(5, bs.Slow ? d.V2 : d.V); } q = bs; _tNext[me] = B.Tick + 250 + (int)(Math.Clamp(bg * .5f, 10, 150) * SeaC.HZ); if (force) _tDone[me] = p.TorpAt;
    }

    // 已经有几条自导雷、几枚反潜导弹冲着这条潜艇去了：两条就够
    int Chased(int team, int j) { int n = 0; foreach (ref var q in B.Torps.Span) if (!q.Dead && q.Tgt == j && B.Fac[q.Fac].Team == team) n++; foreach (ref var q in B.Charges.Span) if (!q.Dead && q.Tgt == j && _asTorp[q.Def] >= 0 && B.Fac[q.Fac].Team == team) n++; return n; }

    // 这个方向有没有一座管子放得出去：管子自己转得到，或者出管以后靠陀螺拐过去
    bool Bears(SeaShip s, TorpDef d, float dir, out int at)
    {
        at = -1; float br = M0.Wrap(dir - s.P.Dir), gy = Gyro(d), bo = 1e9f; var ms = s.Mounts; for (int i = 0; i < ms.Length; i++) { ref readonly var g = ref s.H.Mounts[i]; if (g.K != MountK.Tube || g.Def != d.Id || ms[i].S != MState.Ok || ms[i].In == 0 || ms[i].Crew <= 0 && ms[i].Full > 0) continue; float off = MathF.Abs(M0.Wrap(br - g.Dir)), over = MathF.Max(0, off - g.Arc); if (over > gy) continue; float turn = Fixed(s, g) ? off : MathF.Abs(M0.Wrap(br - ms[i].Yaw)) * .5f + over; if (turn < bo) { bo = turn; at = i; } }
        return at >= 0;
    }
    static bool Fixed(SeaShip s, in MountDef g) => s.T.Sub || g.Arc < .1f;                         // 潜艇和快艇的管子焊死在船上，对准靠船头和陀螺
    // 雷要走的路上有没有自己人
    bool Clear(SeaShip s, float dir, float run)
    {
        float sx = MathF.Sin(dir), cz = MathF.Cos(dir); int team = B.TeamOf(s); foreach (var q in B.Ships) { if (q == s || !q.Here || B.TeamOf(q) != team || q.Sub.Depth > 8) continue; float dx = q.P.X - s.P.X, dz = q.P.Z - s.P.Z, u = dx * sx + dz * cz; if (u > 0 && u < run && MathF.Abs(dx * cz - dz * sx) < q.T.L * .6f + u * .05f + 20) return false; }
        return true;
    }

    // 一组雷一条条放：先把管子转过去，转到了再按这一刻的位置重算一次提前量
    void Pour(SeaShip s, SeaOut o, ref Salvo q)
    {
        if (B.Tick > q.EndAt || !B.Ships[q.Tgt].Here) { q.N = 0; return; } var d = Def(s); if (!Bears(s, d, q.Dir, out int at)) { q.N = 0; return; } ref var m = ref s.Mounts[at]; ref readonly var g = ref s.H.Mounts[at]; float br = M0.Wrap(q.Dir - s.P.Dir), face = g.Dir;
        if (!Fixed(s, g)) { face = g.Dir + Math.Clamp(M0.Wrap(br - g.Dir), -g.Arc, g.Arc); m.YawWant = face; m.Yaw = M0.To(m.Yaw, face, .16f * SeaC.DT); if (MathF.Abs(M0.Wrap(m.Yaw - face)) > .02f) return; }                                // 一秒转九度
        if (!q.Aimed) { q.Aimed = true; if (B.Sys.Sense.Knows(s, q.Tgt, out var c)) { if (!Solve(d, s.P.X, s.P.Z, c, out float dir, out _, out _, out bool slow) || !q.Force && !Clear(s, dir, 3000)) { q.N = 0; return; } q.Dir = dir; q.Slow = slow; q.Sub = c.Sub; q.Dr = Deep(B.Ships[q.Tgt], c); if (MathF.Abs(M0.Wrap(dir - s.P.Dir - br)) > .02f) return; } }
        if (B.Tick < q.NextAt) return; float go = s.P.Dir + face, want = q.Dir + q.Err + (q.Shot - (q.N - 1) * .5f) * q.Gap; bool sunk = s.T.Sub || g.P.Y < 0; var p = s.World(g.P + new Vector3(((q.Shot & 3) - 1.5f) * (Fixed(s, g) ? 0 : .6f), 0, 0)); float push = sunk ? 12 : 14; var v = new Vector3(MathF.Sin(go) * push, sunk ? 0 : 1.5f, MathF.Cos(go) * push) + s.Vel;
        var x = B.Rng(s.Id, Use.SeaTorp, 100 + q.Shot); bool sub = q.Sub && (d.Roles & Role.Sub) != 0; float max = q.Slow ? d.Run2 : d.Run; o.Torp.Add(new Torp { Made = true, Wet = sunk, P = p, V = v, Def = (short)d.Id, Fac = s.Own, Ship = s.Id, Tgt = q.Tgt, Dir = M0.Wrap(go), Want = M0.Wrap(want), Speed = sunk ? 8 : 0, Top = q.Slow ? d.V2 : d.V, Max = max, Depth = sub ? 30 : SetDepth(d, q.Dr, x.Gauss()), Far = q.Far, Wake = d.Wake, Homing = d.Homing && x.P(Seeker(s)), Wired = d.Wire, SeekAt = MathF.Max(d.ArmRun, q.Far - MathF.Max(900, d.Seek)), N = 1, X0 = p.X, Z0 = p.Z });
        ref var e = ref o.Go(EvT.TorpGo, PoolK.Torp, p, s.Id, d.Id); e.V = v; e.Fac = s.Own; s.Tally.TorpGo++; s.TubeAt = B.Tick; m.In--; m.Left--; m.FiredAt = B.Tick; if (m.In == 0) m.Load = 0; q.NextAt = B.Tick + 8; if (++q.Shot >= q.N) q.N = 0;                                                                     // 两条之间隔不到一秒，太密了前一条的尾流会把后一条带歪
    }
    // 定深：碰炸的打在水线以下、龙骨以上；磁性引信的要从龙骨下面一米过。定深机构自己有半米误差
    static float SetDepth(TorpDef d, float dr, float g) => MathF.Max(1.2f, ((d.Fuze & 2) != 0 ? dr + .8f : MathF.Min(d.Depth, dr * .75f)) + g * .4f);
    static float Deep(SeaShip t, in Contact c) => c.Known > 1 ? t.T.Dr : 5;                          // 认出是哪一型才查得到吃水，没认出来的当作吃水五米的一般船

    // ---- 水里 ----
    void Prep(ref Torp q)   // 别组扔下来的（飞机、直升机）只填了几样，这里补齐
    {
        var d = B.Db.Torps[q.Def]; q.Made = true; var n = B.Fac[q.Fac].Navy; q.Dir = q.Want = MathF.Atan2(q.V.X, q.V.Z); q.Wake = d.Wake; int team = B.Fac[q.Fac].Team; bool only = (d.Roles & Role.Sub) != 0 && (d.Roles & Role.Ship) == 0, deep = only || q.Tgt >= 0 && (d.Roles & Role.Sub) != 0 && B.Of(team, q.Tgt).Sub; q.Depth = q.Depth > 0 ? q.Depth : deep ? 30 : q.Tgt >= 0 ? SetDepth(d, Deep(B.Ships[q.Tgt], B.Of(team, q.Tgt)), 0) : d.Depth; float far = q.Tgt >= 0 ? SeaM.Dist(q.P.X, q.P.Z, B.Ships[q.Tgt].P.X, B.Ships[q.Tgt].P.Z) : 0; bool slow = far > d.Run * .9f && d.V2 > 0; q.Top = slow ? d.V2 : d.V; q.Max = slow ? d.Run2 : d.Run; q.Far = far; q.Homing = d.Homing && B.Rng(q.Id, Use.SeaTorp, 7).P(MathF.Min(1, 1.7f * (n?.Homing ?? 0))); q.SeekAt = d.ArmRun; q.Tgt = q.Tgt < 0 ? -1 : q.Tgt; if (q.N == 0) q.N = 1;
    }
    void Run1(int i)
    {
        ref var q = ref B.Torps.A[i]; _hs[i] = -1; if (q.Dead) return; if (!q.Made) Prep(ref q); var d = B.Db.Torps[q.Def]; const float h = SeaC.DT; var p = q.P; q.T += h;
        if (!q.Wet) { q.V.Y -= C.Grav * h; q.P += q.V * h; if (q.P.Y <= B.WaterY(q.P.X, q.P.Z)) { q.Wet = true; q.Speed = MathF.Min(30, MathF.Sqrt(q.V.X * q.V.X + q.V.Z * q.V.Z) * .7f); q.V.Y = MathF.Max(-9, q.V.Y * .4f); } else if (q.T > 60) q.Dead = true; return; }   // 从甲板或飞机上落进水里，会先往下扎一下
        // 定速、定深、转向。这一步走的路正好是 速度 × 时间
        q.Speed += Math.Clamp(q.Top - q.Speed, -12 * h, 12 * h); float vy = Math.Clamp((-q.Depth - q.P.Y) * .6f, -3.5f, 3.5f); q.V.Y += Math.Clamp(vy - q.V.Y, -4 * h, 4 * h); if (q.Homing) Steer(ref q, d); q.Dir = M0.Wrap(M0.To(q.Dir, q.Want, d.Turn * h)); var (sn, cs) = MathF.SinCos(q.Dir); q.V = new Vector3(sn * q.Speed, q.V.Y, cs * q.Speed); q.P += new Vector3(q.V.X * h, q.V.Y * h, q.V.Z * h); q.Run += q.Speed * h; if (!q.Armed && q.Run > d.ArmRun) q.Armed = true;
        // 船也在动：两头都换到船坐标里再求交。没跑出安全距离的碰上了也不响
        float bt = 2; int who = -1; Vector3 bn = default; bool below = false; Span<int> id = stackalloc int[64]; int n = B.Near(q.P.X, q.P.Z, B.RadMax + 6, id); for (int k = 0; k < n; k++)
        {
            var o = B.Ships[id[k]]; if (!o.Here || o.Id == q.Ship && q.Run < 300) continue; var a = o.A0.Local(p); var b = o.A.Local(q.P); float hb = o.T.B * .5f + 2, hl = o.T.L * .5f + 2; if (MathF.Min(a.X, b.X) > hb || MathF.Max(a.X, b.X) < -hb || MathF.Min(a.Z, b.Z) > hl || MathF.Max(a.Z, b.Z) < -hl) continue;
            if (B.Sys.Hulls.Ray(o, a, b, out var x) && (x.T < bt || x.T == bt && o.Id < who)) { bt = x.T; who = o.Id; bn = new Vector3(Vector3.Dot(Vector3.Normalize(b - a), x.N), 0, 0); below = false; }
            else if ((d.Fuze & 2) != 0 && q.Armed && o.T.Hull >= Hull0.Iron && MathF.Abs(b.Z) < o.T.L * .48f && b.Y < 0 && b.Y > -o.H.Dr - 3.5f && (a.X * b.X <= 0 || MathF.Abs(b.X) < .6f || MathF.Abs(b.X) >= MathF.Abs(a.X) && MathF.Abs(b.X) < o.T.B * .3f)) { if (1 < bt) { bt = 1; who = o.Id; below = true; } }   // 磁性引信：到了龙骨正下方，磁场最强又开始变弱的那一下
        }
        if (who >= 0) { _hs[i] = who; _hk[i] = bt; _hp[i] = Vector3.Lerp(p, q.P, MathF.Min(1, bt)); _hn[i] = below ? new Vector3(0, 1, 0) : bn; return; }
        if (q.Run > q.Max || B.Map.Depth(q.P.X, q.P.Z) < -q.P.Y + .3f) { _hs[i] = -2; _hk[i] = 1; _hp[i] = q.P; }                                                                                                              // 跑完了，或者冲上浅滩
    }

    // 自导：开机以后往前面一个锥里听。咬住了照提前量追；没咬住的反潜雷绕着圈找，反舰雷直着走
    void Steer(ref Torp q, TorpDef d)
    {
        if (q.Run < q.SeekAt) return; float seek = MathF.Max(600, d.Seek), sx = MathF.Sin(q.Dir), cz = MathF.Cos(q.Dir); int team = B.Fac[q.Fac].Team, tick = B.Tick; bool deep = (d.Roles & Role.Sub) != 0; if (q.Fooled) { if (deep) q.Want = q.Dir + d.Turn * .4f; return; }                                     // 上了当的一直绕着诱饵转，跑完为止
        if (q.Lock) { var o = B.Ships[q.Tgt]; float dx = o.P.X - q.P.X, dz = o.P.Z - q.P.Z, r = MathF.Sqrt(dx * dx + dz * dz), off = MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - q.Dir)); if (!o.Here || r > seek * 1.4f || off > 1.6f && r < 260) { q.Lock = false; q.LostAt = tick; } else { Chase(ref q, o); return; } }
        if ((tick + q.Id) % 3 != 0) { if (deep && tick - q.LostAt > 30) q.Want = q.Dir + d.Turn * .4f; return; } Span<int> id = stackalloc int[96]; int n = B.Near(q.P.X, q.P.Z, seek, id), best = -1; float br = 1e9f;
        for (int k = 0; k < n; k++)
        {
            var o = B.Ships[id[k]]; if (!o.Here || o.S == SState.Sinking || B.TeamOf(o) == team || (o.Under ? !deep : (d.Roles & Role.Ship) == 0 && d.Roles != 0) || o.T.Dr < 2) continue;                              // 放之前核对过自己人的位置，自导头只认另一头的
            float dx = o.P.X - q.P.X, dz = o.P.Z - q.P.Z, r = MathF.Sqrt(dx * dx + dz * dz), cone = (dx * sx + dz * cz) / MathF.Max(1, r); if (cone < .35f && r > 60) continue; float hear = seek * Math.Clamp(MathF.Pow(MathF.Max(.02f, o.Loud), .25f), .5f, 1) * (o.Sub.Depth > B.Env.Layer != -q.P.Y > B.Env.Layer ? .82f : 1); if (r > hear) continue; if (r < br || r == br && o.Id < best) { br = r; best = o.Id; }
        }
        if (best >= 0)
        {
            q.Tgt = best; var o = B.Ships[best]; if (!q.Tried) { q.Tried = true; if (B.Rng(q.Id, Use.SeaTorp, 11).P(o.Under ? .4f * o.K.N.Ecm * (o.T.Nuke ? 1 : .5f) + (o.Sub.Depth > B.Env.Layer ? .15f : 0) : .3f * o.K.N.Ecm * (o.K.Ecm > 0 ? 1 : .5f))) { q.Fooled = true; return; } }                       // 诱饵、气泡、温跃层：头一回咬上的不一定是真的
            q.Lock = true; Chase(ref q, o);
        }
        else if (deep && tick - q.LostAt > 30) q.Want = q.Dir + d.Turn * .4f;
    }
    void Chase(ref Torp q, SeaShip o)
    {
        float dx = o.P.X - q.P.X, dz = o.P.Z - q.P.Z, r = MathF.Sqrt(dx * dx + dz * dz), t = r / MathF.Max(5, q.Speed); for (int i = 0; i < 2; i++) { float ax = dx + o.Vel.X * t, az = dz + o.Vel.Z * t; t = MathF.Sqrt(ax * ax + az * az) / MathF.Max(5, q.Speed); } t = MathF.Min(t, 40); q.Want = MathF.Atan2(dx + o.Vel.X * t, dz + o.Vel.Z * t);
        q.Depth = o.Under ? MathF.Max(3, -o.P.Y + o.H.Dr * .4f) : (B.Db.Torps[q.Def].Fuze & 2) != 0 ? o.F.Draft + .5f : MathF.Max(2, o.F.Draft * .7f);
    }

    void FlyTorps()
    {
        var L = B.Torps; int n = L.N; if (_hs.Length < n) { int c = L.A.Length; _hs = new int[c]; _ord = new int[c]; _hk = new float[c]; _hp = new Vector3[c]; _hn = new Vector3[c]; } if (B.Tick % 10 == 0) Wires(); B.Par(n, _runDo, 4); int m = 0; for (int i = 0; i < n; i++) if (_hs[i] != -1) { int k = m++; while (k > 0 && _hk[_ord[k - 1]] > _hk[i]) { _ord[k] = _ord[k - 1]; k--; } _ord[k] = i; }
        for (int k = 0; k < m; k++)
        {
            int i = _ord[k], w = _hs[i]; ref var q = ref L.A[i]; if (q.Dead) continue; q.Dead = true; var d = B.Db.Torps[q.Def]; q.P = _hp[i]; if (w < 0) { ref var e = ref B.Main.Say(EvT.TorpDud, q.P, -1, q.Id, d.Id); e.Fac = q.Fac; continue; }
            var o = B.Ships[w]; bool below = _hn[i].Y > 0; var r = B.Rng(q.Id, Use.SeaTorp); float ok = q.Homing ? 1 : MathF.Min(.98f, Works(d, B.Fac[q.Fac].Navy)); if (!below && MathF.Abs(_hn[i].X) < .3f) ok *= .5f;     // 擦着船壳过去的，触发针常常碰不实
            if (!q.Armed || !r.P(ok)) { ref var e = ref B.Main.Say(EvT.TorpDud, q.P, w, q.Id, d.Id); e.Fac = q.Fac; continue; }
            { ref var e = ref B.Main.Say(EvT.TorpHit, q.P, w, q.Id, d.Id, d.W, below ? MathF.Max(0, -o.H.Dr - o.A.Local(q.P).Y) : 0); e.V = q.V; e.Fac = q.Fac; } if ((uint)q.Ship < _n) B.Ships[q.Ship].Tally.TorpHit++; Blow(q.P, d.W, q.Ship, q.Fac, Weap.Torp);
        }
    }
    // 线导：放雷的船看得见目标，就一直把雷往会遇点引，到自导头管得着为止。放雷的船没了线就断了
    void Wires()
    {
        foreach (ref var q in B.Torps.Span)
        {
            if (!q.Wired || q.Dead || q.Lock || !q.Wet || q.Tgt < 0) continue; if ((uint)q.Ship >= _n || !B.Ships[q.Ship].Fights) { q.Wired = false; continue; } var s = B.Ships[q.Ship]; if (!B.Sys.Sense.Knows(s, q.Tgt, out var c) || !B.Fresh(c, 60)) continue; if (Meet(q.P.X, q.P.Z, MathF.Max(5, q.Top), c, out float t) && q.Run + t * q.Top < q.Max * 1.05f) { q.Want = SeaM.Head(q.P.X, q.P.Z, c.X + MathF.Sin(c.Dir) * c.V * t, c.Z + MathF.Cos(c.Dir) * c.V * t); float left = SeaM.Dist(q.P.X, q.P.Z, c.X, c.Z); q.SeekAt = q.Run + MathF.Max(0, left - MathF.Max(900, B.Db.Torps[q.Def].Seek)); }
        }
    }
}
