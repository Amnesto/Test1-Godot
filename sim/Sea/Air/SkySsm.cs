using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim.Sea;

// 反舰导弹：够不够得着、打谁、打几枚由舰长一秒想一次；出筒、助推、贴着巡航高度飞向算好的那一点，开导引头自己找，末段压低，撞上船交给弹丸那一套去穿甲。
// 每枚恰好一个结局：打中 MslHit、被打掉 MslDead、落空 MslMiss
public sealed partial class SeaSky
{
    sealed class SsmS { public SeaMsl D; public short Def; public short[] M; public int Salvo, Go, Tgt = -1; public float Next; public float[] Eff; public bool Vert; }
    sealed class SsmKit { public SsmS[] S; }
    SsmKit[] _ssm; struct Decoy { public int Id; public bool Used; public Vector3 P; } Decoy[] _dec; int[] _decN; const int DecN = 24;

    void SsmStart()
    {
        _ssm = new SsmKit[_n]; _dec = new Decoy[_n * DecN]; _decN = new int[_n]; foreach (var s in B.Ships)
        {
            var L = new List<SsmS>(); var done = new HashSet<short>(); for (int i = 0; i < s.MN; i++) { ref readonly var d = ref s.H.Mounts[i]; if (d.K is not (MountK.Rail or MountK.Vls or MountK.Sam) || d.Def < 0 || B.Db.Msls[d.Def].Sam || !done.Add(d.Def)) continue; var q = B.Db.Msls[d.Def]; int sal = 0; foreach (var g in s.T.Ssm) if (g.Key == q.Key) sal = Math.Max(sal, g.Salvo); L.Add(new SsmS { D = q, Def = d.Def, M = Racks(s, d.Def), Salvo = Math.Max(1, sal), Eff = Blank(_n), Vert = d.K == MountK.Vls || s.T.Sub }); }
            if (L.Count > 0) _ssm[s.Id] = new SsmKit { S = [.. L] };
        }
    }
    static float[] Blank(int n) { var a = new float[n]; Array.Fill(a, -1); return a; }

    // 一枚能废掉它几成。每种弹对每条船只算一次
    float Eff(SsmS q, int j) { if (q.Eff[j] >= 0) return q.Eff[j]; var w = B.Ships[j]; return q.Eff[j] = MathF.Max(.02f, q.D.Ammo >= 0 ? B.Sys.Shots.Effect(B.Db.AmmoOf(q.D.Ammo), w, MathF.Min(q.D.Range * .5f, 20000), 1.2f) : .1f); }

    void Ssms(SeaShip s, SsmKit k, int t, SeaOut o)
    {
        if (Crewed(s) < .1f) { foreach (var q in k.S) q.Go = 0; return; }
        float now = B.T; foreach (var q in k.S) if (q.Go > 0 && now >= q.Next) { if (s.Plan.Msl == MslP.Hold || s.Plan.Fire == FireP.Hold || !B.Ships[q.Tgt].Fights) q.Go = 0; else { SsmGo(s, q, o); q.Go--; q.Next = now + (q.Go > 0 ? q.D.Gap : 34 + 14 * B.Rng(s.Id, Use.SeaMsl, 50).F()); } }
        if (!B.Due(s.Id, 10) || s.Plan.Msl == MslP.Hold || s.Plan.Fire == FireP.Hold || s.Plan.Act == Act.Flee && s.Plan.ByPlayer || s.W.Power < .05f) return; var r = B.Rng(s.Id, Use.SeaMsl, 51); var me = s.P; bool sub = s.T.Sub; foreach (var q in k.S)
        {
            if (q.Go > 0 || now < q.Next) continue; int left = Left(s, q.M); if (left == 0) continue; var d = q.D; if (sub && (d.Surf ? s.Sub.Depth > 1 : s.Sub.Depth > 16)) continue; float bs = 0; int best = -1, num = 0; bool named = s.Plan.Msl == MslP.Named; for (int j = 0; j < _n; j++)
            {
                var w = B.Ships[j]; if (!w.Fights || !B.Foe(s, w) || named && j != s.Plan.Tgt || !B.Sys.Sense.Knows(s, j, out var c) || c.Sub || c.Known == 0) continue; float dist = SeaM.Dist(me.X, me.Z, c.X, c.Z); if (dist < d.Min || dist > .92f * d.Range || !B.Fresh(c, d.Mid ? 60 : 20)) continue; bool own = B.Sys.Sense.Sees(s, j); if (s.T.Small && !s.K.Link && !own) continue;
                if (d.Seek <= 0 && (!own || dist > SeaM.Horizon(s.Eye.RadarHigh, w.H.Top, true))) continue; if (c.Err + c.V * dist / d.V * .25f > (d.Mid ? 1f : .45f) * MathF.Max(2000, d.Seek)) continue;                                        // 位置太含糊，导引头开机时框不住它
                if (Behind(new Vector3(me.X, 0, me.Z), new Vector3(c.X, 0, c.Z), d)) continue;
                bool ask = j == s.Plan.Tgt, what = c.Known >= 2; float len = what ? w.T.L : 130; if (len < 75 && !ask && (d.W > 250 && d.End > 20 || r.P(.6f))) continue; float eff = Eff(q, what ? j : s.Id), str = what ? MathF.Max(.25f, w.Str) : 1;      // 还没看出是什么船：当它和自己差不多
                int want = Math.Clamp((int)MathF.Ceiling(MathF.Max(.4f, str * .75f / eff) * 1.9f), 1, 3 * q.Salvo), way = (int)_wayN[t * _n + j]; if (way >= want) continue;
                float v = (what ? w.Cost : s.Cost) * (len < 75 ? .35f : 1) * (1 - .45f * way / want) * (1 - .25f * dist / d.Range) * (what && w.T.Carrier ? 1.6f : 1) * (ask ? 6 : 1) * (.85f + .3f * r.F()); if (v > bs) { bs = v; best = j; num = want - way; }
            }
            if (best < 0) continue; q.Tgt = best; q.Go = Math.Min(left, Math.Min(q.Salvo, num)); q.Next = now;
        }
    }

    void SsmGo(SeaShip s, SsmS q, SeaOut o)
    {
        if (!B.Sys.Sense.Knows(s, q.Tgt, out var c)) return; int at = -1, most = 0; var ms = s.Mounts; foreach (short i in q.M) { ref var m = ref ms[i]; if (m.S == MState.Ok && m.Left > most) { most = m.Left; at = i; } } if (at < 0) { q.Go = 1; return; }
        ref var g = ref ms[at]; g.Left--; g.FiredAt = B.Tick; g.Tgt = q.Tgt; ref readonly var h = ref s.H.Mounts[at]; var p = s.A.World(h.P + new Vector3(0, 1, 0)); if (s.T.Sub) p.Y = MathF.Max(p.Y, 1); float dist = SeaM.Dist(p.X, p.Z, c.X, c.Z), lead = dist / q.D.V; var (sn, cs) = MathF.SinCos(c.Dir); var aim = new Vector3(c.X + sn * c.V * lead, 0, c.Z + cs * c.V * lead);
        float dir = MathF.Atan2(aim.X - p.X, aim.Z - p.Z); if (!q.Vert) { float off = M0.Wrap(dir - s.P.Dir - h.Dir), lim = MathF.Min(h.Arc, 2.4f); g.Yaw = M0.Wrap(h.Dir + Cl(off, -lim, lim)); dir = s.P.Dir + g.Yaw; } float el = q.Vert ? 1.35f : .3f; var u = new Vector3(MathF.Sin(dir) * MathF.Cos(el), MathF.Sin(el), MathF.Cos(dir) * MathF.Cos(el));
        o.Msl.Add(Make(q.D, q.Def, p, u * MathF.Max(25, 0) + s.Vel, dir, aim, s.Own, s.Id, -1, (short)at, q.Tgt, B.Rng(s.Id, Use.SeaMsl, 60 + q.Def), dist, s.K.N.MslOk)); ref var e = ref o.Go(EvT.MslGo, PoolK.Msl, p, s.Id, q.Def, 0); e.V = u * q.D.V; e.Fac = s.Own; s.Tally.MslGo++; s.FiredAt = B.Tick;
    }
    // 造一枚反舰弹。dud：引信、发动机、制导出毛病的，飞到半路就掉下来
    Msl Make(SeaMsl d, short def, Vector3 p, Vector3 v, float dir, Vector3 aim, byte fac, int ship, int plane, short mount, int tgt, Rand r, float dist, float ok)
    {
        float fine = MathF.Min(.97f, d.Reli * (.8f + .2f * ok)); bool dud = !r.P(fine); var w = B.Ships[tgt]; float hand = d.Seek > 0 ? 1 : 2.2f; return new Msl { P = p, V = v, Dir = dir, Aim = aim, Def = def, Fac = fac, Ship = ship, Plane = plane, Mount = mount, Tgt = tgt, TgtMsl = -1, TgtPlane = -1, Fuel = d.Burn, Far = 1.12f * d.Range, Hp = d.Hp, Dud = dud, Fail = dud ? dist * (.1f + .8f * r.F()) : 0, Off = new Vector3(hand * 2.2f * r.Gauss(), hand * 1.3f * r.Gauss(), w.T.L * .16f * r.Gauss()), Water = d.Water };
    }

    void Missiles()
    {
        for (int i = 0; i < B.Msls.N; i++) { ref var q = ref B.Msls.A[i]; if (q.Dead) continue; var d = B.Db.Msls[q.Def]; if (q.Sam) SamFly(ref q, d); else SsmFly(ref q, d); }
    }
    void MslOff(ref Msl q, int by, EvT e) { if (q.Dead) return; q.Dead = true; if (e == EvT.MslDead) { if (by >= 0) B.Ships[by].Tally.Killed++; B.Say(e, q.P, by, q.Id, q.Def, fac: q.Fac); } else B.Say(e, q.P, q.Tgt, q.Id, q.Def, fac: q.Fac); }

    // 导引头扫一遍：开角以内、够得着、没在海平线下面的敌船里，挑回波强的、近的、正前方的。自己人的不要（敌我识别和攻击扇面）
    int Seeker(ref Msl q, SeaMsl d, float cone, float far, int skip)
    {
        int best = -1, t = B.Fac[q.Fac].Team; float bs = 1e18f, h = 4120 * MathF.Sqrt(MathF.Max(1, q.P.Y)); for (int j = 0; j < _n; j++)
        {
            var w = B.Ships[j]; if (!w.Here || j == skip || B.TeamOf(w) == t || w.Under) continue; float dx = w.P.X - q.P.X, dz = w.P.Z - q.P.Z, x = MathF.Sqrt(dx * dx + dz * dz), rc = MathF.Sqrt(MathF.Sqrt(MathF.Max(1, w.Eye.Rcs) / 26000)); if (x > far * Cl(rc, .25f, 1.25f) || x > h + 4120 * MathF.Sqrt(w.H.Top)) continue; float off = MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - q.Dir)); if (off > cone) continue; float k = x * (1 + 2.2f * off) / MathF.Max(.2f, rc); if (k < bs) { bs = k; best = j; }
        }
        return best;
    }

    void SsmFly(ref Msl q, SeaMsl d)
    {
        const float dt = SeaC.DT; q.T += dt; float v = q.V.Length(); var p0 = q.P; if (q.Gone0 > q.Far) { MslOff(ref q, -1, EvT.MslMiss); return; }
        if (q.Dud && q.Gone0 > q.Fail) { v = MathF.Max(60, v * (1 - .3f * dt)); q.V = Norm(q.V) * v; q.V.Y -= 14 * dt; q.P += q.V * dt; if (q.P.Y <= B.WaterY(q.P.X, q.P.Z)) MslOff(ref q, -1, EvT.MslMiss); return; }
        var w = B.Ships[q.Tgt]; bool boost = q.T < 3; v += (d.V - v) * MathF.Min(1, dt * (q.Mount < 0 ? .55f : .8f)); float ax = q.Aim.X - q.P.X, az = q.Aim.Z - q.P.Z, dist = MathF.Sqrt(ax * ax + az * az), high = MathF.Max(d.Cruise, 6), rate = MathF.Min(d.Turn * C.Grav / MathF.Max(150, v), .42f);
        // 跟着谁飞：没有导引头的靠打它的人一直照着、修着；有的开机以后自己跟
        if (!boost && q.Stage == 0) q.Stage = 1; bool led = d.Seek <= 0; if (led)
        {
            if (!q.Fooled && !Watched(ref q, w)) { q.Fooled = true; q.Far = MathF.Min(q.Far, q.Gone0 + 4000); } if (!q.Fooled) { q.Aim = new Vector3(w.P.X, 0, w.P.Z); if (q.Stage == 1 && dist < MathF.Max(5200, (q.P.Y - d.End) / .2f + 1500)) q.Stage = 2; }
        }
        else if (q.Stage == 1)
        {
            if (d.Mid && !q.Fooled && (B.Tick + q.Id) % 20 == 0 && q.Ship >= 0 && B.Ships[q.Ship] is { Fights: true } m && !m.Under && B.Sys.Sense.Knows(m, q.Tgt, out var c)) { float l = dist / d.V; var (sn, cs) = MathF.SinCos(c.Dir); q.Aim = new Vector3(c.X + sn * c.V * l, 0, c.Z + cs * c.V * l); }
            if (!q.Fooled && !q.Seek && dist < MathF.Max(MathF.Min(10500, d.Seek), .55f * d.Seek)) q.Seek = true; if (q.Fooled && dist < 400 && q.Miss == 0) { q.Miss = 1; q.Far = MathF.Min(q.Far, q.Gone0 + 9000); if (B.Rng(q.Id, Use.SeaJam, 3).P(.3f)) { q.Seek = true; q.Fooled = false; } }
            if (q.Seek && (B.Tick + q.Id) % 5 == 0) { int j = Seeker(ref q, d, q.Miss > 0 ? .35f : d.Cone, q.Miss > 0 ? 7000 : d.Seek, q.Miss == 1 ? q.Tgt : -1); if (j >= 0) { q.Tgt = j; w = B.Ships[j]; q.Stage = 2; q.Tried = false; if (w.K.Ecm > 0 || Array.Exists(w.K.Sensors, Esm)) B.Say(EvT.Lock, q.P, j, q.Id, q.Def, fac: w.Own); } }
            if (q.Seek && q.Stage == 1 && q.Miss == 0 && ax * MathF.Sin(q.Dir) + az * MathF.Cos(q.Dir) < 0) { q.Miss = 2; q.Far = MathF.Min(q.Far, q.Gone0 + 9000); }    // 飞过了那一点还没找到，接着往前搜九公里
        }
        float want = q.Dir, vy, end = d.End + .35f * B.Env.Waves.Hs; if (q.Stage == 2 && !q.Fooled)
        {
            var a = w.A.World(new Vector3(q.Off.X * .2f, Cl(w.H.Fb * .55f, 1.5f, 9) + q.Off.Y * .4f, q.Off.Z)); ax = a.X - q.P.X; az = a.Z - q.P.Z; dist = MathF.Sqrt(ax * ax + az * az); if (!w.Here || w.Under) { q.Stage = 1; q.Miss = 2; q.Seek = !led; if (led) q.Fooled = true; q.Far = MathF.Min(q.Far, q.Gone0 + 9000); }
            float tg = dist / MathF.Max(60, v); want = MathF.Atan2(ax + w.Vel.X * tg + q.Off.X * Norm(new Vector3(az, 0, -ax)).X, az + w.Vel.Z * tg + q.Off.X * Norm(new Vector3(az, 0, -ax)).Z); if (!led && !q.Tried && dist < 6800) Fooling(ref q, d, w);
            if (ax * MathF.Sin(q.Dir) + az * MathF.Cos(q.Dir) < 0 && dist > 60) { q.Stage = 1; q.Miss = 2; q.Far = MathF.Min(q.Far, q.Gone0 + 9000); if (led) q.Fooled = true; }    // 错过去了
            if (dist < MathF.Max(5200, (q.P.Y - end) / .2f + 2500)) high = end; if (dist < MathF.Max(v * 1.2f, (q.P.Y - a.Y) / .22f)) high = -1; vy = high < 0 ? (a.Y + q.Off.Y - q.P.Y) / MathF.Max(dt, tg) : (high - q.P.Y) * .55f;
        }
        else { if (dist > 150 && (q.Miss == 0 || q.Fooled)) want = MathF.Atan2(ax, az); vy = boost ? v * MathF.Sin(q.Mount >= 0 && q.T < 1 ? MathF.Asin(Cl(q.V.Y / MathF.Max(1, q.V.Length()), -1, 1)) : q.P.Y < high ? .3f : 0) : (high - q.P.Y) * .55f; if (q.Seek && q.P.Y > 1000) vy = MathF.Min(vy, 0); }
        if (q.T > .7f) { float dd = M0.Wrap(want - q.Dir); q.Dir = M0.Wrap(q.Dir + Cl(dd, -rate * dt * (boost ? 2 : 1), rate * dt * (boost ? 2 : 1))); }
        float lim = boost ? .95f * v : .3f * v, now = q.V.Y, gy = d.Turn * C.Grav * dt; vy = Cl(vy, high < 0 ? -.7f * v : -.22f * v, lim); vy = Cl(vy, now - gy * 1.5f, now + gy); float vh = MathF.Sqrt(MathF.Max(1, v * v - vy * vy)); q.V = new Vector3(MathF.Sin(q.Dir) * vh, vy, MathF.Cos(q.Dir) * vh); q.P += q.V * dt; q.Gone0 += v * dt;
        if (Strike(ref q, d, p0)) return; if (q.P.Y < B.WaterY(q.P.X, q.P.Z)) { if (boost) q.P.Y = 2; else { MslOff(ref q, -1, EvT.MslMiss); return; } } if (B.Map.Any && q.P.Y < B.Map.Max && B.Map.Hit(p0, q.P, out _)) MslOff(ref q, -1, EvT.MslMiss);
    }
    static readonly Predicate<SensorDef> Esm = q => q.K == SenseK.Esm;
    // 靠人盯着飞的弹：飞机还在、还看得见目标；或者打它的船还照着
    bool Watched(ref Msl q, SeaShip w)
    {
        if (!w.Here || w.Under) return false; if (q.Mount >= 0) return B.Ships[q.Ship] is { Fights: true } s && RadarOk(s) && B.Sys.Sense.Knows(s, w.Id, out var c) && B.Fresh(c, 10); int j = B.Planes.Find(q.Plane); return j >= 0 && !B.Planes.A[j].Dead && B.Planes.A[j].S != PlaneS.Fall;
    }

    // 船舷、上层建筑、炮塔、桅：这一步飞过的一段碰上谁就是谁。撞上以后变成一发弹，穿甲、爆炸、起火都归弹丸和损伤那一组
    bool Strike(ref Msl q, SeaMsl d, Vector3 p0)
    {
        if (MathF.Min(p0.Y, q.P.Y) > B.TopMax + 3) return false; Span<int> id = stackalloc int[32]; var mid = (p0 + q.P) * .5f; float len = Vector3.Distance(p0, q.P); int n = B.Near(mid.X, mid.Z, B.RadMax + len * .5f + 4, id), who = -1; float bt = 2; ShipHit bh = default; for (int i = 0; i < n; i++)
        {
            var o = B.Ships[id[i]]; if (!o.Here || o.Id == q.Ship && q.T < 6) continue; var a = o.A0.Local(p0); var b = o.A.Local(q.P); if (q.Water && o.Id == q.Tgt && !q.Dud) { if (WaterHit(ref q, d, o, a, b)) return true; } if (B.Sys.Hulls.Ray(o, a, b, out var h) && (h.T < bt || h.T == bt && o.Id < who)) { bt = h.T; who = o.Id; bh = h; }
        }
        if (who < 0) return false; var w = B.Ships[who]; var at = p0 + (q.P - p0) * bt; Hit(ref q, d, w, at); var u = Norm(q.V); if (d.Ammo >= 0) B.Shots.Add(new SeaShot { P = at - u * MathF.Min(4, len * bt), P0 = at, V = q.V, Ammo = d.Ammo, Mount = -1, Fac = q.Fac, Arm = Weap.Missile, Ship = q.Ship, Tgt = who, Plane = q.Plane, N = 1, Dud = q.Dud }); return true;
    }
    void Hit(ref Msl q, SeaMsl d, SeaShip w, Vector3 at) { q.P = at; q.Dead = true; B.Say(EvT.MslHit, at, w.Id, q.Id, q.Def, d.W, -1, fac: q.Fac); if (q.Ship >= 0) B.Ships[q.Ship].Tally.MslHit++; }
    // 末段钻进水里、在船壳外面水下炸的那种（“扫帚”）
    bool WaterHit(ref Msl q, SeaMsl d, SeaShip o, Vector3 a, Vector3 b)
    {
        float half = o.H.B * .5f + 30; if (MathF.Abs(b.X) > half || MathF.Abs(b.Z) > o.H.L * .5f || MathF.Sign(a.X) != MathF.Sign(b.X) && MathF.Abs(a.X) > half) return false; float side = a.X >= 0 ? 1 : -1, z = Cl(b.Z, -o.H.L * .48f, o.H.L * .48f); var p = o.A.World(new Vector3(side * (o.H.HalfAt(z, -o.H.Dr * .6f) + 1), -o.H.Dr * .6f, z)); Hit(ref q, d, o, p); B.Say(EvT.UnderBoom, p, o.Id, f: d.W, g: o.H.Dr * .6f, fac: q.Fac); B.Sys.Harm.Under(p, d.W, q.Ship, q.Fac, Weap.Missile, B.Main); return true;
    }

    // ---- 干扰和箔条 ----
    // 并行段：发现有弹锁着自己，来得及就打一发箔条。每枚弹只理一次
    void Chaffs(SeaShip s, int t, SeaOut o)
    {
        for (int i = _planeN; i < _fn; i++)
        {
            ref var f = ref _f[i]; if (f.Ship != s.Id || f.Team == t || (f.Seen >> t & 1) == 0) continue; ref var q = ref B.Msls.A[f.Idx]; if (q.Stage != 2 || q.Fooled || q.Tried) continue; float dx = f.P.X - s.P.X, dz = f.P.Z - s.P.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d > 11000 || FindDec(s.Id, f.Id) >= 0) continue;
            var r = B.Rng(s.Id, Use.SeaJam, f.Id & 1023); ref var k = ref _dec[s.Id * DecN + _decN[s.Id]++ % DecN]; k = new Decoy { Id = f.Id }; if (s.ChaffLeft <= 0 || !r.P(.62f + .33f * MathF.Min(1, s.K.N.Ecm)) || s.W.Command < .2f) continue;
            s.ChaffLeft--; float dir = MathF.Atan2(dx, dz) + (r.P(.5f) ? 1 : -1) * (.9f + .7f * r.F()), far = 210 + 190 * r.F(); k.Used = true; k.P = new Vector3(s.P.X + MathF.Sin(dir) * far, 40, s.P.Z + MathF.Cos(dir) * far); o.Cloud.Add(new Cloud { K = 3, P = k.P, V = B.Wind * .8f, R = 28, H = 45, Den = .8f, Life = 70, Fac = s.Own, Ship = s.Id }); ref var e = ref o.Say(EvT.Chaff, s.World(s.H.Bridge), s.Id); e.V = k.P; e.Fac = s.Own;
        }
    }
    int FindDec(int ship, int id) { for (int j = 0; j < DecN; j++) if (_dec[ship * DecN + j].Id == id) return ship * DecN + j; return -1; }
    // 逐个段：弹离船六七公里时判一次，骗走了就飞向箔条
    void Fooling(ref Msl q, SeaMsl d, SeaShip w)
    {
        q.Tried = true; if (!w.Fights || _bare != null && _bare[w.Id]) return; int k = FindDec(w.Id, q.Id); bool used = k >= 0 && _dec[k].Used; var at = used ? _dec[k].P : default; float p = FoolP(d, w, used); var r = B.Rng(q.Id, Use.SeaJam, 1); if (!r.P(p)) return; q.Fooled = true; q.Seek = false; q.Stage = 1; q.Miss = 0;
        if (!used) { float a = q.Dir + (r.P(.5f) ? 1 : -1) * .12f; at = q.P + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 9000; } q.Aim = new Vector3(at.X, 0, at.Z); q.Far = MathF.Min(q.Far, q.Gone0 + 16000); if (w.K.Ecm > 0) B.Say(EvT.Jam, w.World(w.H.Bridge), w.Id, q.Id, q.Def, fac: w.Own);
    }
    // 被骗走的把握：箔条一份、有源干扰一份
    public float FoolP(SeaMsl d, SeaShip w, bool used)
    {
        float el = MathF.Min(1, w.K.N.Ecm), pc = used ? .52f + .38f * el : 0, pe = RadarOk(w) ? MathF.Min(1, w.K.Ecm * .5f) : 0; return MathF.Min(.93f, 1 - (1 - d.Decoy * pc) * (1 - d.Decoy * pe));
    }
}
