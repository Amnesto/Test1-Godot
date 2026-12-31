using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 高炮和近防炮。一门炮瞄的是“弹飞到的那一刻目标在哪”，弹在路上的几秒里目标拐了弯、放慢了，就打空，不另外掷骰子。
// 小口径靠直接碰上：一束弹散在瞄准点周围，目标露出多大面积，就有几发碰得上（泊松）；大口径靠破片：定时引信在算好的那一秒炸，近炸引信在擦过的时候炸，离多近、弹多重，决定挨多少。
// 挨打按能量累计：炸药每千克四点六兆焦加上弹自己的动能，和 E0 比；加满 Hp 就掉下来。人的因素只有瞄准误差（弧度）和估目标速度的误差（比例）
public sealed partial class SeaSky
{
    const float Frag = .27f;                                                                         // 大口径弹在旁边炸：炸药的能量大约一半变成破片的动能（格尼公式，5 寸弹破片初速约 860 米每秒），破片里又大约一半太碎，打不穿发动机和油箱
    public const float E0 = 242e3f;                                                                 // 打掉“经打程度 1”的飞机平均要多少焦：大约三发 20 毫米爆破弹，或者一发 40 毫米
    public sealed class GunP                                                                        // 一种高炮的本事，开局算好
    {
        public SeaGun G; public AmmoDef A; public short Ammo; public float W, Rate, Reach, He, Disp; public bool Heavy, Close; public float[] Tt, Vt; public const float Cell = 50;
        public float Tof(float d) { float u = Math.Clamp(d / Cell, 0, Tt.Length - 1.001f); int i = (int)u; return Tt[i] + (Tt[i + 1] - Tt[i]) * (u - i); }
        public float Vel(float d) { float u = Math.Clamp(d / Cell, 0, Vt.Length - 1.001f); int i = (int)u; return Vt[i] + (Vt[i + 1] - Vt[i]) * (u - i); }
    }
    [StructLayout(LayoutKind.Auto)] struct AaM { public short I, Gun; public int Id; public float Reach, Ex, Ey, Ev, Acc, Said, SaidN, At; public byte Look; public bool Msl, Radar; }     // 一座：瞄着谁，瞄准误差现在偏到哪（弧度、弧度、速度的几成），攒着几发
    [StructLayout(LayoutKind.Auto)] struct Burst { public int Id; public short Gun, Mount; public bool Msl, Vt; public Vector3 P, U; public float T, N, D; }                                 // 已经打出去、还在路上的一束或一轮
    [StructLayout(LayoutKind.Auto)] struct AaHit { public int Id; public bool Msl; public short Gun; public float E; public int N; }
    sealed class AaKit { public AaM[] M; public Lot<Burst> Air = new(64); public Lot<AaHit> Hit = new(8); public float Reach; public bool Hot; public Fl[] Near = new Fl[24]; public float[] Dist = new float[24]; public int N; }
    AaKit[] _aa; public GunP[] Guns; float _seaK = 1;
    public long[] GunShots, GunHits, GunKills; public bool Count;                                   // 自检用：每种炮打了几发、碰上几发（大口径是几块够分量的破片团）、最后一下打掉几架

    // 直射弹飞 d 米要几秒、还剩多快。按海面空气算，稍微偏保守；瞄准和结算用同一张表，误差抵消
    public static GunP Profile(SeaDb db, SeaGun g)
    {
        if (g.Shells.Length == 0) return null; short am = g.Shells[0]; float best = -1; foreach (short i in g.Shells) { int si = i - SeaC.AmmoBase; var q = si >= 0 && si < db.Shells.Length ? db.Shells[si] : ShellK.Bolt; var a = db.AmmoOf(i); float w = q == ShellK.Aa ? 3 : q == ShellK.He ? 2 : a.Burst >= 0 ? 1 : 0; if (w > best) { best = w; am = i; } }
        var A = db.AmmoOf(am); var p = new GunP { G = g, A = A, Ammo = am, W = A.Burst >= 0 ? db.BurstOf(A.Burst).W : 0, Rate = g.Rpm > 0 ? g.Rpm / 60 : 1 / MathF.Max(.5f, g.Reload), Disp = MathF.Max(g.Disp, .0008f) }; p.Heavy = g.Cal >= 57 || g.Rpm <= 0 && g.Cal > 45; p.Close = g.Rpm >= 2500; p.He = p.W * 4.6e6f * (p.Heavy ? Frag : 1);
        Table(p, A.V0, p.Heavy ? 17 : p.Close ? 2.1f : g.Cal < 30 ? 2.8f : 4.4f, p.Heavy ? 9500 : p.Close ? 1800 : 3500); return p;
    }
    // 飞到每五十米要几秒、还剩多快；lim 最多飞几秒就不值得打了，cap 最远打多远
    static void Table(GunP p, float v0, float lim, float cap)
    {
        var ts = new List<float> { 0 }; var vs = new List<float> { v0 }; float t = 0, v = v0, kb = Drag.Kb(p.A); while (ts.Count < 260 && t < lim * 1.6f && v > 120) { for (int k = 0; k < 5; k++) { float h = GunP.Cell / 5 / v, w = v / (1 + kb * Drag.Cd(p.A.Shape, v) * v * h); t += GunP.Cell / 5 / ((v + w) * .5f); v = w; } ts.Add(t); vs.Add(v); if (t <= lim) p.Reach = (ts.Count - 1) * GunP.Cell; }
        p.Reach = MathF.Min(p.Reach, cap); p.Tt = [.. ts]; p.Vt = [.. vs];
    }

    void FlakStart()
    {
        var db = B.Db; Guns = new GunP[db.Guns.Length]; GunShots = new long[Guns.Length]; GunHits = new long[Guns.Length]; GunKills = new long[Guns.Length]; _aa = new AaKit[_n]; foreach (var s in B.Ships)
        {
            if (s.K.AaK <= 0) continue; var L = new List<AaM>(); float far = 0; for (int i = 0; i < s.MN; i++) { ref readonly var d = ref s.H.Mounts[i]; if (d.Gun < 0 || (d.Roles & Role.Air) == 0 && d.K != MountK.Ciws) continue; var g = Guns[d.Gun] ??= Profile(db, db.Guns[d.Gun]); if (g == null) continue; L.Add(new AaM { I = (short)i, Gun = d.Gun, Reach = g.Reach, Look = (byte)(i % 5), Radar = d.K == MountK.Ciws }); far = MathF.Max(far, g.Reach); }
            if (L.Count > 0) _aa[s.Id] = new AaKit { M = [.. L], Reach = far };
        }
        _seaK = 1 + .15f * MathF.Min(3, B.Env.Waves.Hs);
    }

    // 人和瞄具能瞄多准：σ 弧度；lead 估目标速度差几成；tau 误差多久变一变；prox 有没有近炸引信
    void Aimer(SeaShip s, GunP g, bool own, out float sig, out float lead, out float tau, out bool prox)
    {
        // AaK 是网页版按国家给的“防空本事”（二战美国 2.1、日本 .62，八十年代美国 4.2），里面把雷达、指挥仪、近炸引信都算进去了；这里设备一件件真算，国家的数只留人的那点差别，所以开方压小，不然同一件东西算两遍
        var K = s.K; bool rad = RadarOk(s), comp = K.Computer && rad, dir = K.Director && s.W.Command > .3f; prox = K.Computer && g.Heavy; bool hand = !g.Heavy && g.G.Cal < 30; float skill = MathF.Pow(Cl(K.AaK, .3f, 6), .3f) * (.6f + .4f * K.Skill), k = K.N.AaErr * _seaK / skill;
        if (own && g.Close) { bool loop = SpotsOwn(g.G); sig = !rad ? .009f : loop ? .0021f : .0085f; lead = !rad ? .1f : loop ? .023f : .08f; tau = loop ? .5f : 1.2f; k = K.N.AaErr * _seaK; }                              // 近防炮从头到尾是机器在瞄，和炮手熟不熟没关系；会盯着自己弹道修正的准得多；AK-630 两座一组共用一部炮瞄雷达，通行说法拦一枚亚音速反舰弹五六成
        else if (comp) { sig = g.Heavy ? .008f : hand ? .02f : .012f; lead = g.Heavy ? .04f : hand ? .12f : .07f; tau = 1.5f; }
        else if (dir) { sig = g.Heavy ? .017f : hand ? .036f : .028f; lead = g.Heavy ? .10f : hand ? .22f : .17f; tau = 2; } else { sig = g.Heavy ? .028f : .036f; lead = .22f; tau = 2.5f; }         // 按二战几千发、几百发一架的统计定的
        sig *= k; lead *= k; if (!rad) sig *= 1 + 2.5f * B.Env.Night;
    }

    // 有敌机、来袭导弹时每条船每步一遍
    void Flak(SeaShip s, AaKit k, int t, bool up, SeaOut o)
    {
        if (k.Air.N > 0) Arrive(s, k, o); if (!up || s.Under) { if (k.Hot) Rest(s, k); return; }
        // 附近的威胁，近的急的在前面
        k.N = 0; float far = k.Reach * 1.25f + 600; bool hold = s.Plan.Fire == FireP.Hold; var me = s.P; for (int i = 0; i < _fn; i++)
        {
            ref var f = ref _f[i]; float dx = f.P.X - me.X, dz = f.P.Z - me.Z, d2 = dx * dx + dz * dz; if (d2 > far * far || f.Team == t || (f.Seen >> t & 1) == 0 || hold && f.Ship != s.Id) continue; float d = MathF.Sqrt(d2 + f.P.Y * f.P.Y), close = -(dx * (f.V.X - s.Vel.X) + dz * (f.V.Z - s.Vel.Z)) / MathF.Max(1, MathF.Sqrt(d2)), w = d / MathF.Max(40, close > 0 ? close : f.Msl ? 1 : 40) * f.Threat * (f.Ship == s.Id ? .6f : 1);
            if (f.Msl && close <= 0 && d > 400) continue; int j = k.N < k.Near.Length ? k.N++ : k.Dist[^1] > w ? k.N - 1 : -1; if (j < 0) continue; while (j > 0 && k.Dist[j - 1] > w) { k.Dist[j] = k.Dist[j - 1]; k.Near[j] = k.Near[j - 1]; j--; } k.Dist[j] = w; k.Near[j] = f;
        }
        if (k.N == 0) { if (k.Hot) Rest(s, k); return; } k.Hot = true; var r = B.Rng(s.Id, Use.SeaFlak); int slot = B.Tick % 5; float power = s.W.Power, hands = Crewed(s); var ms = s.Mounts; bool surf = s.Plan.Tgt >= 0;
        for (int i = 0; i < k.M.Length; i++)
        {
            ref var a = ref k.M[i]; ref var m = ref ms[a.I]; ref readonly var d = ref s.H.Mounts[a.I]; var g = Guns[a.Gun]; if (m.S != MState.Ok || m.Left <= 0 || m.Barrels == 0) { a.Id = 0; m.Duty = 0; m.TgtPlane = -1; continue; }
            var mz = s.A.World(d.P); int at = -1; if (a.Id > 0) for (int j = 0; j < k.N; j++) if (k.Near[j].Id == a.Id && k.Near[j].Msl == a.Msl) { at = j; break; }
            if (at < 0 || a.Look == slot) { float bs = at >= 0 ? Score(s, k, at, g, d, mz) * .75f : 1e9f; for (int j = 0; j < k.N; j++) { float q = Score(s, k, j, g, d, mz); if (q >= 1e8f) continue; q *= .8f + .45f * Frac((a.I * 7919 + k.Near[j].Id * 104729) & 1023); if (q < bs) { bs = q; at = j; } } if (bs >= 1e8f) at = -1; }
            if (at < 0 || g.G.Cal >= 150 && surf) { a.Id = 0; m.Duty = 0; m.TgtPlane = -1; continue; }
            ref var f = ref k.Near[at]; if (a.Id != f.Id || a.Msl != f.Msl) { a.Id = f.Id; a.Msl = f.Msl; a.At = B.T; a.Ex = 1.5f * r.Gauss(); a.Ey = 1.5f * r.Gauss(); a.Ev = 1.3f * r.Gauss(); } m.Duty = 1; m.TgtPlane = f.Id; m.Tgt = -1;
            // 提前量：弹飞过去的时间里目标走多远，算两遍就够
            Aimer(s, g, a.Radar, out float sig, out float lead, out float tau, out bool vt); var v = f.V; var p = f.P; float dist = Vector3.Distance(p, mz), tf = g.Tof(dist); p = f.P + v * tf; dist = Vector3.Distance(p, mz); tf = g.Tof(dist); p = f.P + v * tf; dist = Vector3.Distance(p, mz);
            var u = (p - mz) / MathF.Max(1, dist); var w = s.A.UnRot(u); float el = MathF.Asin(Cl(w.Y, -1, 1)) + 4.9f * tf * tf / MathF.Max(30, dist), yaw = MathF.Atan2(w.X, w.Z), off = M0.Wrap(yaw - d.Dir); m.YawWant = yaw; m.ElWant = el; if (MathF.Abs(off) > d.Arc && d.Arc < 3.1f || el > d.ElMax + .02f || dist > g.Reach * 1.15f) { m.Load = MathF.Min(1, m.Load + SeaC.DT * g.Rate); continue; }
            float turn = SeaC.DT * (power > .2f || !g.Heavy ? 1 : .25f), dy = M0.Wrap(yaw - m.Yaw), de = el - m.El, sy = g.G.Turn * turn, se = g.G.Elev * turn; m.Yaw = M0.Wrap(m.Yaw + Cl(dy, -sy, sy)); m.El += Cl(de, -se, se); float ready = MathF.Max(MathF.Abs(dy) - sy, 0) * MathF.Cos(MathF.Min(1.3f, el)) + MathF.Max(MathF.Abs(de) - se, 0);
            float crew = (m.Full > 0 ? .3f + .7f * M0.Clamp01(m.Crew / (float)m.Full) : 1) * hands * (1 - .6f * M0.Clamp01(s.W.Fire)), rate = g.Rate * m.Barrels * crew;
            if (g.Heavy) { m.Load = MathF.Min(1, m.Load + SeaC.DT * g.Rate * crew); if (m.Load < 1 || ready > .012f || dist > g.Reach) continue; }
            else { if (ready > .035f || dist > g.Reach) continue; a.Acc += rate * SeaC.DT; if ((B.Tick + a.I) % 3 != 0) continue; }
            int n = g.Heavy ? Math.Min(m.Left, m.Barrels) : Math.Min(m.Left, (int)a.Acc); if (n <= 0) continue; if (!g.Heavy) a.Acc -= n; m.Left -= n; m.FiredAt = B.Tick; if (Count) System.Threading.Interlocked.Add(ref GunShots[a.Gun], n);
            float h = g.Heavy ? 1 / MathF.Max(.05f, g.Rate) : .3f, c = MathF.Exp(-h / tau), e = MathF.Sqrt(1 - c * c); a.Ex = a.Ex * c + e * r.Gauss(); a.Ey = a.Ey * c + e * r.Gauss(); a.Ev = a.Ev * c + e * r.Gauss(); var sx = Norm(new Vector3(u.Z, 0, -u.X)); var sz = Vector3.Cross(u, sx);
            k.Air.Add() = new Burst { Id = f.Id, Msl = f.Msl, Gun = a.Gun, Mount = a.I, P = p + (sx * a.Ex + sz * a.Ey) * (sig * dist) + v * (a.Ev * lead * tf), U = u, T = B.T - SeaC.DT + tf, N = n, D = dist, Vt = vt };
            var muz = s.A.World(d.P + new Vector3(MathF.Sin(m.Yaw), 0, MathF.Cos(m.Yaw)) * (d.Len * MathF.Cos(m.El)) + new Vector3(0, d.Len * MathF.Sin(m.El), 0)); m.Ammo = g.Ammo;
            if (g.Heavy) { m.Load = 0; ref var ev = ref o.Say(EvT.Gun, muz, s.Id, a.I, g.Ammo, n); ev.V = u * g.A.V0; ev.Fac = s.Own; s.Tally.Shots += n; }
            else { a.SaidN += n; if (B.T - a.Said >= 1) { a.Said = B.T; ref var ev = ref o.Say(EvT.Ciws, muz, s.Id, a.I, g.Ammo, a.SaidN, dist); ev.V = u; ev.Fac = s.Own; a.SaidN = 0; } }
        }
    }
    static float Frac(int i) => (i * 37 & 255) / 255f;
    void Rest(SeaShip s, AaKit k) { k.Hot = false; var ms = s.Mounts; for (int i = 0; i < k.M.Length; i++) { k.M[i].Id = 0; ref var m = ref ms[k.M[i].I]; m.Duty = 0; m.TgtPlane = -1; } }
    // 这座炮打它合不合适：越小越先打。够不着、转不过去的不要
    float Score(SeaShip s, AaKit k, int j, GunP g, in MountDef d, Vector3 mz)
    {
        ref var f = ref k.Near[j]; float dist = Vector3.Distance(f.P, mz); if (dist > g.Reach * 1.2f + (g.Heavy ? 500 : 250)) return 1e9f; var w = s.A.UnRot(f.P - mz); if (MathF.Abs(M0.Wrap(MathF.Atan2(w.X, w.Z) - d.Dir)) > d.Arc && d.Arc < 3.1f || w.Y > MathF.Sin(MathF.Min(1.55f, d.ElMax)) * dist * 1.02f) return 1e9f; return k.Dist[j] * (dist > g.Reach ? 1.6f : 1) * (f.Msl ? .5f : 1) + .5f;
    }

    // 打出去的到了：目标这会儿真在哪，偏多少，碰没碰上
    void Arrive(SeaShip s, AaKit k, SeaOut o)
    {
        float now = B.T - SeaC.DT; int m = 0; var r = B.Rng(s.Id, Use.SeaFuse); for (int i = 0; i < k.Air.N; i++)
        {
            ref var b = ref k.Air[i]; if (b.T > now) { if (m != i) k.Air[m] = b; m++; continue; } int at = FindF(b.Id, b.Msl); var g = Guns[b.Gun]; if (at < 0) { if (g.Heavy && !b.Vt) { ref var ev = ref o.Say(EvT.Airburst, b.P, g.Ammo, f: g.W); ev.Fac = s.Own; } continue; }
            ref var f = ref _f[at]; var tp = f.P - f.V * (now - b.T); var off = b.P - tp; float a = Area(f, b.U), v = g.Vel(b.D), e = 0; int hits = 0;
            if (!g.Heavy)
            {
                off -= b.U * Vector3.Dot(off, b.U); float q = g.Disp * b.D, s2 = q * q + a * .16f, lam = b.N * MathF.Min(1, a / (C.TAU * s2)) * MathF.Exp(-off.LengthSquared() / (2 * s2)); if (lam < 1e-5f) continue; hits = Poisson(lam, ref r); if (hits > b.N) hits = (int)b.N; if (hits == 0) continue; var rel = b.U * v - f.V; float one = (g.He + .5f * g.A.M * MathF.Min(rel.LengthSquared(), 2.5e6f)) / E0; for (int j = 0; j < hits; j++) e += one * -MathF.Log(1 - r.F());
            }
            else
            {
                var sx = Norm(new Vector3(b.U.Z, 0, -b.U.X)); var sz = Vector3.Cross(b.U, sx); float q = g.Disp * b.D, low = b.Vt && f.P.Y < 15 ? .45f : 1; Vector3 say = b.P; bool boom = false; for (int j = 0; j < (int)b.N; j++)
                {
                    var p = off + sx * (q * r.Gauss()) + sz * (q * r.Gauss()); float along = Vector3.Dot(p, b.U); var side = p - b.U * along; float r2; if (b.Vt) { r2 = side.LengthSquared(); float set = f.Msl ? 8 : 18; if (r2 > set * set || !r.P(.75f * low)) continue; along = 0; } else { along += v * .09f * r.Gauss() + .006f * b.D * r.Gauss(); r2 = side.LengthSquared() + along * along; }        // 定时引信差个百分之几秒就是几十米
                    boom = true; say = tp + side + b.U * along; float x = g.He * a / (4 * C.PI * MathF.Max(r2, MathF.Max(1, a * .1f))) / E0; if (x < .004f) continue; e += x * -MathF.Log(1 - r.F()); hits++;
                }
                if (boom || !b.Vt) { ref var ev = ref o.Say(EvT.Airburst, say, g.Ammo, f: g.W); ev.Fac = s.Own; }
            }
            if (e > 0) { k.Hit.Add() = new AaHit { Id = b.Id, Msl = b.Msl, Gun = b.Gun, E = e, N = hits }; }
        }
        k.Air.N = m;
    }
    static int Poisson(float l, ref Rand r) { if (l > 30) return Math.Max(0, (int)(l + MathF.Sqrt(l) * r.Gauss() + .5f)); float p = MathF.Exp(-l), x = r.F(); int n = 0; float c = p; while (x > c && n < 60) { n++; p *= l / n; c += p; } return n; }

    // 逐个段：把各船打中的记到飞机、导弹身上
    // 来袭的弹打坏得太晚，残骸照样砸在船上：离船三分之一秒的路就不算拦住了
    void FlakDone()
    {
        for (int i = 0; i < _n; i++)
        {
            var k = _aa[i]; if (k == null || k.Hit.N == 0) continue; foreach (ref var h in k.Hit.Span)
            {
                if (Count) GunHits[h.Gun] += h.N; if (h.Msl) { int j = B.Msls.Find(h.Id); if (j < 0 || B.Msls.A[j].Dead) continue; ref var q = ref B.Msls.A[j]; q.Worn += h.E; if (q.Worn >= B.Db.Msls[q.Def].Hp && !(q.Tgt >= 0 && Vector3.Distance(q.P, B.Ships[q.Tgt].A.O) < B.Ships[q.Tgt].H.L * .2f + .35f * q.V.Length())) MslOff(ref q, i, EvT.MslDead); }
                else { int j = B.Planes.Find(h.Id); if (j < 0 || B.Planes.A[j].Dead) continue; ref var c = ref B.Planes.A[j]; bool up = c.S != PlaneS.Fall; Harmed(ref c, h.E, i, -1); if (Count && up && (c.Dead || c.S == PlaneS.Fall)) GunKills[h.Gun]++; }
            }
            k.Hit.Clear();
        }
    }
}
