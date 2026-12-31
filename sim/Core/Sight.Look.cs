using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Era.Sim;

public sealed partial class Unit { public float Cn = .8f, SeeR = 700; }                             // Cn 有多扎眼 0..1（1 是直着身子在开阔地上跑）；SeeR 普通人多远能认出它来（米，不算遮挡）
// 照明弹：挂着小伞慢慢落，照着的人谁都看得见
public struct FlareAt { public float X, Z, Y, T, Life; public byte Fac; public int Unit; }

// 谁看得见谁。全年代一套，阵营数量不限，每半秒算一次。
// 一支队伍多远能被认出来 = 底数 × 有多扎眼 × 人多的加成 × 观察的人有什么镜子；到了这个距离以内，再抽几对人看中间有没有挡着
public sealed partial class Sight
{
    const float Man = 700, Hull = 960, Flash = 430, Lit = 130, Least = 55;                          // 一个班直着身子走 700 米认得出来，车和高射炮 960（大象和坦克差不多大，也算 960，估的）；夜里枪口的火光、照明弹照着的 430；照明弹照亮多大一圈；再怎么藏 55 米也看见了（网页版 w1_sim.js）
    const float HideWood = 75, HideCrop = 85;                                                       // 整队藏在林子里、庄稼里，要走到这么近才发现（tac.js hid）
    float[] _lt = [], _ls = []; int _n, _f; bool _go; float _r0; Action<int> _look, _list; public readonly List<FlareAt> Flares = []; public bool AutoFlares = true; float[] _next = []; // AutoFlares：步兵自己隔一阵打一发照明弹
    public float Range => _r0;                                                                       // 这一仗的天气和钟点，最远能看多远（米）

    // u 自己上次看见 e、fac 这个阵营（含盟友）上次看见 e，是多久以前（秒）；没见过是很大的数
    public float Since(Unit u, Unit e) => _go && u.Id < _n && e.Id < _n ? B.T - _lt[u.Id * _n + e.Id] : 999;
    public float Known(byte fac, Unit e) => _go && e.Id < _n && fac < _f ? B.T - _ls[e.Id * _f + fac] : 999;

    void Start()
    {
        var s = B.Setup; _go = true; _n = 0; _f = B.Fac.Count; float w = s.Night ? s.Sky switch { Sky.Sun => 190, Sky.Clear => 165, Sky.Dull => 120, Sky.Mist => 85, Sky.Rain => 95, Sky.Snow => 130, _ => 150 } : s.Sky switch { Sky.Mist => 290, Sky.Snow => 550, Sky.Rain => 800, _ => 9999 }; // 雨雪是估的：雪地夜里反光，比阴天亮
        B.SightMax = _r0 = MathF.Min(B.SightMax, w); _look = Look; _list = List; _next = new float[_f]; for (int f = 0; f < _f; f++) _next[f] = 6 + B.Rng(f, Use.View, 77).F() * 10;
    }
    void Room()
    {
        int n = B.Units.Count; if (n == _n) return; var a = new float[n * n]; var b = new float[n * _f]; Array.Fill(a, -999); Array.Fill(b, -999); for (int i = 0; i < _n; i++) { Array.Copy(_lt, i * _n, a, i * n, _n); Array.Copy(_ls, i * _f, b, i * _f, _f); } _lt = a; _ls = b; _n = n;
    }

    partial void StepX()
    {
        if (!_go) Start(); Room(); if (B.Tick > 0) { B.L.Cover?.Sweep(B.M); B.L.Cover?.Sync(); } Rooms.Census(B); if (B.Setup.Night) Fire();
        Each(_mark ??= Mark); Each(_look);
        // 汇总（串行）：盟友共享视野；4 秒以内看见过就算看得见，免得一闪一闪
        float t = B.T; for (int e = 0; e < _n; e++)
        {
            var U = B.Units[e]; float best = 999; uint bits = 0; for (int f = 0; f < _f; f++) { if (B.Fac[f].Team == B.Fac[U.Fac].Team) { bits |= 1u << f; continue; } float m = _ls[e * _f + f]; foreach (var u in B.Fac[f].Units) { float l = _lt[u.Id * _n + e]; if (l > m) m = l; } _ls[e * _f + f] = m; }
            // 残骸不会再挪。目击过残骸的阵营一直能看见它，只有生前的旧情报仍按四秒过期。
            for (int f = 0; f < _f; f++) if ((bits >> f & 1) == 0) { float m = _ls[e * _f + f]; for (int g = 0; g < _f; g++) if (B.Fac[g].Team == B.Fac[f].Team) m = MathF.Max(m, _ls[e * _f + g]); _ls[e * _f + f] = m; if (t - m < 4 || U.Veh is { Dead: true } v && m >= v.DeadT) bits |= 1u << f; best = MathF.Min(best, t - m); }
            U.SeenBy = bits; U.Seen = best;
        }
        Each(_list); foreach (var u in B.Units) if (u.RideIn >= 0 && u.RideIn < _n) { var c = B.Units[u.RideIn]; u.SeenBy = c.SeenBy; u.Seen = c.Seen; u.Near.Clear(); foreach (var k in c.Near) if (k.E.Cls != Cls.Air || u.Cls == Cls.Air) u.Near.Add(k); } // 坐在车里的：车长看见什么就知道什么
    }
    Action<int> _mark; void Each(Action<int> f) { if (B.Serial || _n < 8) for (int i = 0; i < _n; i++) f(i); else Parallel.For(0, _n, f); }

    // ---- 有多扎眼 ----
    void Mark(int id)
    {
        var u = B.Units[id]; u.Hid = 0; if (!u.Here && u.Veh?.Dead != true || u.Cls == Cls.Air) return; var M = B.M; var L = B.L; var cv = L.Cover; float t = B.T, since = t - u.ShotT; bool loud = u.K.Proj == null;                    // 弓弩投枪没有火光、没有响声
        if (u.Cls == Cls.Veh) { u.Cn = since < 6 ? 1 : (u.Still > 20 ? .75f : 1) * (L.At(u.X, u.Z) == 1 ? .6f : 1); u.SeeR = Hull * u.Cn; return; }
        int st = Math.Max(1, u.N0 / 40), n = 0, wood = 0, crop = 0; float s = 0; for (int i = u.O + id % st; i < u.O + u.N0; i += st) // 大队伍抽 40 个人
        {
            if (!M.Here(i)) continue; n++; float x = M.X[i], z = M.Z[i]; int c = cv.Of(i); if (M.In[i] >= 0) { s += M.Rm[i] < 0 ? .8f : c >= 0 && cv.S[c].K == CovK.Win ? .34f : .12f; continue; }
            bool horse = M.Mnt[i] is Mount.Horse or Mount.Elephant or Mount.Chariot; float dp = L.Deep(x, z), h = horse ? 2.4f : M.Sta[i] switch { Pose.Prone => .45f, Pose.Crouch => 1.1f, _ => 1.7f }, v = M.V[i] > .7f && M.Sta[i] == Pose.Stand ? dp > 1.2f ? .3f : 1 : c >= 0 ? .34f : dp > 1.2f ? .2f : M.Sta[i] switch { Pose.Prone => .3f, Pose.Crouch => .5f, _ => .8f };
            if (horse) v = MathF.Min(1.3f, v * 1.25f); int g = L.At(x, z); if (g == 1) { wood++; v *= .55f; } else if (g == 2 && !horse) v *= .8f; if (g != 1 && L.CropAt(x, z) > (h - dp) * .8f && L.CropAt(x, z) > .35f) { crop++; v *= .3f; } s += v;
        }
        if (n == 0) { u.Cn = .3f; u.SeeR = Least; return; } float cn = s / n; bool fired = since < 4; if (fired) cn = MathF.Max(cn, loud ? u.K.At ? MathF.Max(.3f, u.K.Ns) * .9f : u.Guns != null && u.K.Ns > .8f && !u.K.Mg ? .8f : .9f : .6f); // 带消声、无后坐的反坦克武器 Ns 小
        u.Cn = MathF.Min(1, cn); float r = (u.K.Aa || u.Big == BigK.Elephant ? Hull : Man) * cn * Size(u.N); if ((wood + crop) * 5 >= n * 4 && u.State == UState.Ok && !u.Charge && u.Engaged <= 0 && since > (loud ? 7 : 3)) { u.Hid = (wood >= crop ? HideWood : HideCrop) * (u.Speed > .4f ? 1.7f : 1); r = MathF.Min(r, u.Hid); } u.SeeR = MathF.Max(Least, r);
    }
    // 人多了目标大：12 人是 1，120 人 2.5，500 人 4.4。远处认不出单个人，认得出一片
    static float Size(int n) => n <= 12 ? 1 : MathF.Pow(n / 12f, .4f);
    // 观察的一方有什么镜子：狙击镜、导弹瞄准镜、将军的千里镜和参谋。白天的车：冷战坦克的稳像高倍镜 1.35（网页版把这一条记在被看的一方头上，大乱斗里会让古代兵隔着 900 米认出坦克，改记在有镜子的一方），二战的车长镜 1.15 是估的，一战的车只有一条缝
    float Glass(Unit u) => u.K.Snp ? 1.4f : u.K.Msl != null ? 1.3f : u.Cls == Cls.Gen ? 1.2f : u.Cls == Cls.Veh && !B.Setup.Night && u.K.Vh != null && B.Db.Veh.TryGetValue(u.K.Vh, out var v) ? v.Cw ? 1.35f : v.W2 ? 1.15f : 1 : 1;
    float Nv(Unit u) { if (!B.Setup.Night) return 1; int k = 0; if (u.Cls == Cls.Veh && u.K.Vh != null && B.Db.Veh.TryGetValue(u.K.Vh, out var v)) k = v.Nv; else if (u.Cls == Cls.Air && u.K.Ac != null && B.Db.Air.TryGetValue(u.K.Ac, out var a)) k = J.I(a.Raw, "nv"); return k switch { 0 => 1, 1 => 1.5f, 2 => 2.1f, _ => 3.6f }; } // 红外灯、微光、热像
    public bool InFlare(float x, float z) { foreach (var f in Flares) if (M0.Hyp(f.X - x, f.Z - z) < Lit) return true; return false; }

    // ---- 眼睛在哪儿 ----
    // 这个兵的眼睛的绝对高度。在掩体里的按露出来多少算；在屋里的按楼层算
    public float EyeY(int i)
    {
        var M = B.M; var L = B.L; float x = M.X[i], z = M.Z[i]; int h = M.In[i]; if (h >= 0) return L.D.Houses[h].By + M.Fl[i] + (M.Sta[i] == Pose.Crouch ? 1f : M.Sta[i] == Pose.Prone ? .42f : 1.5f);
        float g = L.At(x, z) == 7 ? L.Y(x, z) : L.D.Bare(x, z); int c = L.Cover.Of(i); if (c >= 0) { ref var s = ref L.Cover.S[c]; if (MathF.Abs(s.X - x) + MathF.Abs(s.Z - z) < 2.5f && M.V[i] < .3f) return g + (s.K switch { CovK.Step => M.Up[i] != 0 ? .62f : .45f, CovK.Comm => .2f, CovK.Pill => 1.2f, CovK.Hole or CovK.Rub or CovK.Bank => .62f, CovK.Bag or CovK.Wall or CovK.Ruin => 1.12f, _ => 1.35f }); }
        return g + MathF.Max(.15f, Eye(i) - L.Deep(x, z) * .82f);
    }
    // 一个人看不看得见另一个人（不管扎不扎眼，只看中间挡没挡）。屋里的人从窗口往外看
    public bool Clear(int i, int j)
    {
        var M = B.M; if (M.In[i] >= 0 && M.In[i] == M.In[j]) return Rooms.SeeIn(B.L, M, i, j); float x = M.X[i], z = M.Z[i]; if (!Rooms.Looks(B.L, M, i, M.X[j], M.Z[j])) return false;
        if (M.In[i] < 0 && M.In[j] < 0 && M0.Hyp(M.X[j] - x, M.Z[j] - z) < 12 && B.L.Deep(x, z) > .8f && B.L.Deep(M.X[j], M.Z[j]) > .8f) return true;                  // 在一条壕里碰上
        return From(x, z, Peek(i), j);
    }
    float Peek(int i) => B.M.In[i] >= 0 ? EyeY(i) : MathF.Max(B.L.D.Bare(B.M.X[i], B.M.Z[i]) + .5f, EyeY(i));   // 要看就得探出半个头：不然战壕里的人都是瞎子
    // 从 (x,z,y) 看不看得见第 j 个人；飞机、车长、炮兵观察员用。y 是绝对高度
    public bool From(float x, float z, float y, int j)
    {
        var M = B.M; var L = B.L; float X = M.X[j], Z = M.Z[j]; if (!Rooms.Looks(L, M, j, x, z)) return false; float e = EyeY(j); if (M.In[j] >= 0) return L.LosY(x, z, y, X, Z, e); float g = L.D.Bare(X, Z), dp = L.Deep(X, Z);
        // 整个人在壕底、坑底：要从高处或者走到跟前往下看才看得见。壕口半宽按 1 米算（估的）；跑着的会露头，不算
        if (dp > .8f && M.V[j] < 2.5f) { int c = L.Cover.Of(j); float top = M.Sta[j] switch { Pose.Prone => .35f, Pose.Crouch => 1.05f, _ => 1.65f } - dp; if (top < .1f && !(c >= 0 && L.Cover.S[c].K is CovK.Step or CovK.Hole or CovK.Pill) && y - g < (.1f - top) * M0.Hyp(X - x, Z - z)) return false; }
        return L.LosY(x, z, y, X, Z, MathF.Max(g + .3f, e));
    }
    int Any(Unit u, ref Rand r) { var M = B.M; for (int q = 0; q < 6; q++) { int i = u.O + r.I(u.N0); if (M.Here(i)) return i; } int o = r.I(u.N0); for (int q = 0; q < u.N0; q++) { int i = u.O + (o + q) % u.N0; if (M.Here(i)) return i; } return -1; }
    // 观察的人挑一个看得到外面的：全在里屋就随便一个
    int AnyO(Unit u, ref Rand r) { int i = Any(u, ref r); var M = B.M; var cv = B.L.Cover; for (int q = 0; q < 4 && i >= 0 && M.In[i] >= 0 && M.Rm[i] >= 0 && !(cv.Of(i) is var c && c >= 0 && cv.S[c].K == CovK.Win); q++) i = Any(u, ref r); return i; }
    static float VehY(Unit u, float up) => u.Veh.Y + (u.Veh.Hh > .4f ? MathF.Max(1.2f, 2 * u.Veh.Hh - .4f) : 2) * up;
    float Gy(float x, float z) => B.L.Y(x, z);

    // 爆点能否报给炮组。只在曲射弹实际炸开时查友军视线，不借此揭示附近的敌人。
    internal bool SeesBurst(byte fac, Vector3 p)
    {
        var m = B.M;
        foreach (var u in B.Units)
        {
            if (!u.Fights || B.Foe(fac, u.Fac) || u.RideIn >= 0) continue;
            float range = B.Setup.Night ? MathF.Max(Flash, _r0 * Nv(u)) : _r0;
            if (u.Air != null)
            {
                foreach (var v in u.Air.Planes)
                    if (!v.Dead && !v.Gone && !(v.Gear && v.Y < Gy(v.X, v.Z) + 3)
                        && M0.Hyp(v.X - p.X, v.Z - p.Z) <= range && B.L.LosY(v.X, v.Z, v.Y, p.X, p.Z, p.Y)) return true;
                continue;
            }
            if (M0.Hyp(u.X - p.X, u.Z - p.Z) > range) continue;
            if (u.Veh != null)
            {
                if (B.L.LosY(u.X, u.Z, VehY(u, 1), p.X, p.Z, p.Y)) return true;
                continue;
            }
            for (int i = u.O; i < u.O + u.N0; i++)
                if (m.Here(i) && Rooms.Looks(B.L, m, i, p.X, p.Z)
                    && B.L.LosY(m.X[i], m.Z[i], Peek(i), p.X, p.Z, p.Y)) return true;
        }
        return false;
    }

    // ---- 每支队伍看一遍所有敌人 ----
    // 首次发现残骸仍要通过距离和遮挡检查。List 只收活目标，残骸不进接敌名单。
    bool NeedLook(Unit e, byte fac) => e.Here || e.Veh is { Dead: true } v && _ls[e.Id * _f + fac] < v.DeadT;
    void Look(int id)
    {
        var u = B.Units[id]; if (!u.Here || u.RideIn >= 0) return; if (u.Cls == Cls.Air) { Fly(u); return; } if (u.N < 1 && u.Cls != Cls.Veh) return; float t = B.T, nv = Nv(u), s0 = _r0, gl = Glass(u); bool night = B.Setup.Night, dim = s0 < 500; int step = B.Tick / 10; bool veh = u.Cls == Cls.Veh;
        for (int e = 0; e < _n; e++)
        {
            var E = B.Units[e]; if (!NeedLook(E, u.Fac) || E.RideIn >= 0 || !B.Foe(u.Fac, E.Fac)) continue; float dx = E.X - u.X, dz = E.Z - u.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (E.Cls == Cls.Air) { if (Sky1(u, E, night, nv)) _lt[id * _n + e] = t; continue; }
            if (d > 1600) continue; bool lit = night && (E.K.Proj == null && t - E.ShotT < 3 || Flares.Count > 0 && InFlare(E.X, E.Z)); if (d > (lit ? Flash : s0 * nv)) continue; float ago = t - _lt[id * _n + e];
            float see = lit ? Flash * 1.15f * MathF.Max(.5f, E.Cn) : dim ? MathF.Max(Least, MathF.Min(E.Hid > 0 ? E.Hid : 9999, s0 * nv * MathF.Min(1, E.Cn * Size(E.N)))) : E.SeeR; see = MathF.Max(Least, see * gl) * (u.K.Skirm > 0 ? 1.1f : 1); if (d > (ago < 6 ? see * 1.5f : see)) continue; // 盯住了的，再退远一点也跟得住
            if (d > 260 && (id + e + step) % (d > 520 && ago < 1.1f ? 3 : 2) != 0 && !(ago > 2 && t - E.ShotT < .6f)) continue;   // 远处的隔一次再看，已经看见的隔两次；刚开火的马上看
            var r = B.Rng(id * 4096 + e, Use.View); bool l = false; int tries = d < 60 ? 5 : 3; float ux = u.X, uz = u.Z, uy = 0; if (veh) uy = u.Veh != null ? VehY(u, 1) : Gy(ux, uz) + 2; bool ev = E.Cls == Cls.Veh; float ey = ev ? E.Veh != null ? VehY(E, .75f) : Gy(E.X, E.Z) + 1.6f : 0;
            for (int q = 0; q < tries && !l; q++)
            {
                int i = veh ? -1 : AnyO(u, ref r), j = ev ? -1 : Any(E, ref r); if (!veh && i < 0 || !ev && j < 0) break;
                l = veh ? ev ? B.L.LosY(ux, uz, uy, E.X, E.Z, ey) : From(ux, uz, uy, j) : ev ? Rooms.Looks(B.L, B.M, i, E.X, E.Z) && B.L.LosY(B.M.X[i], B.M.Z[i], Peek(i), E.X, E.Z, ey) : Clear(i, j); if (veh && ev) break;
            }
            if (l) _lt[id * _n + e] = t;
        }
    }
    // 地上的人看天上的飞机：白天 2.5 公里以内看得见（大飞机更远），夜里只听得见，照到、开火才看得见
    bool Sky1(Unit u, Unit e, bool night, float nv) { if (e.Air == null) return false; float span = e.K.Ac != null && B.Db.Air.TryGetValue(e.K.Ac, out var a) && a.Span > 0 ? a.Span : 12, r = MathF.Min(_r0 < 500 && !night ? _r0 * 1.5f : 9999, 2500 * MathF.Sqrt(span / 12)); foreach (var p in e.Air.Planes) { if (p.Dead || p.Gone) continue; float x = p.X - u.X, z = p.Z - u.Z, y = p.Y - Gy(u.X, u.Z), d = MathF.Sqrt(x * x + z * z + y * y); if (d < (night ? B.T - p.ShotT < 3 ? 900 : MathF.Max(260, _r0 * nv) : r) && (y > d * .35f || B.L.LosY(u.X, u.Z, Gy(u.X, u.Z) + 1.6f, p.X, p.Z, p.Y))) return true; } return false; }
    // 飞机往下看：直升机能悬着找，1500 米；飞得快的看不仔细，打七五折。夜里靠夜视
    void Fly(Unit u)
    {
        if (u.Air == null) return; bool night = B.Setup.Night, hel = u.K.Ac != null && B.Db.Air.TryGetValue(u.K.Ac, out var a) && a.Hel; float t = B.T, nv = Nv(u), far = night ? MathF.Max(.5f, nv * .65f) * 900 : _r0 < 500 ? _r0 * 1.6f : 1500; far = night ? MathF.Min(far, nv > 1 ? 2100 : 450) : far; int k = 0; foreach (var p in u.Air.Planes)
        {
            if (p.Dead || p.Gone || p.Gear && p.Y < Gy(p.X, p.Z) + 3) continue; if (++k > 3) break; for (int e = 0; e < _n; e++) // 三架长机看就够了
            {
                var E = B.Units[e]; if (!NeedLook(E, u.Fac) || E.RideIn >= 0 || !B.Foe(u.Fac, E.Fac) || _lt[u.Id * _n + e] == t) continue; float d = M0.Hyp(E.X - p.X, E.Z - p.Z); if (E.Cls == Cls.Air) { if (E.Air == null) continue; foreach (var q in E.Air.Planes) if (!q.Dead && !q.Gone && M0.Hyp(q.X - p.X, q.Z - p.Z) < (night ? 700 * nv : 3500)) { _lt[u.Id * _n + e] = t; break; } continue; }
                bool lit = night && (E.K.Proj == null && t - E.ShotT < 3 || InFlare(E.X, E.Z)); float see = MathF.Min(lit ? MathF.Max(far, 900) : far, E.Cls == Cls.Veh ? 1450 * E.Cn : 900 * MathF.Max(.25f, E.Cn) * MathF.Min(1.6f, Size(E.N))) * (hel ? 1 : .75f); if (E.Hid > 0) see = MathF.Min(see, E.Hid * 3); if (d > see) continue; // 从上头看，树冠、庄稼缝里漏得多一些
                var r = B.Rng(u.Id * 4096 + e, Use.View, k); int j = E.Cls == Cls.Veh ? -1 : Any(E, ref r); if (j < 0 && E.Cls != Cls.Veh) continue; if (j < 0 ? B.L.LosY(p.X, p.Z, p.Y, E.X, E.Z, Gy(E.X, E.Z) + 1.6f) : B.M.In[j] >= 0 ? t - E.ShotT < 4 && B.L.LosY(p.X, p.Z, p.Y, B.M.X[j], B.M.Z[j], EyeY(j)) : From(p.X, p.Z, p.Y, j)) _lt[u.Id * _n + e] = t;
            }
        }
    }

    // ---- 每支队伍知道的敌人，近的在前 ----
    // L：自己现在看得见（1.6 秒内）。L=false：45 米内听得见；队友 8 秒内看见过；120 米内队友 20 秒内看见过。飞机只进飞机自己的名单
    void List(int id)
    {
        var u = B.Units[id]; var N = u.Near; N.Clear(); if (!u.Here || u.RideIn >= 0) return; float t = B.T; bool air = u.Cls == Cls.Air; for (int e = 0; e < _n; e++)
        {
            var E = B.Units[e]; if (!E.Here || E.RideIn >= 0 || E.Cls == Cls.Air && !air || !B.Foe(u.Fac, E.Fac)) continue; float own = t - _lt[id * _n + e], kn = t - _ls[e * _f + u.Fac]; bool l = own < 1.6f; float dx = E.X - u.X, dz = E.Z - u.Z, d2 = dx * dx + dz * dz; if (!l && kn > 8 && !(d2 < 2025 && !air) && !(d2 < 14400 && kn < 20)) continue;
            N.Add(new Contact(E, MathF.Sqrt(d2), l));
        }
        if (N.Count > 1) N.Sort(_by);
    }
    static readonly Comparison<Contact> _by = (a, b) => a.D != b.D ? a.D < b.D ? -1 : 1 : a.E.Id.CompareTo(b.E.Id);

    // ---- 照明弹（串行）----
    // 有信号枪的步兵隔一阵往对面打一发：打最近的、听得见动静的敌人
    void Fire()
    {
        float t = B.T; Flares.RemoveAll(f => t - f.T >= f.Life); if (!AutoFlares) return; for (int f = 0; f < _f; f++)
        {
            if (t < _next[f]) continue; var r = B.Rng(f, Use.View, 78); _next[f] = t + 19 + r.F() * 14; Unit a = null, b = null; float bd = 460; foreach (var u in B.Fac[f].Units) { if (!u.K.Modern || !u.Fights || u.K.Mg || u.RideIn >= 0 || u.Cls is not (Cls.Inf or Cls.Gen)) continue; foreach (var e in B.Units) { if (!e.Here || e.Cls == Cls.Air || !B.Foe(u.Fac, e.Fac)) continue; float d = M0.Hyp(e.X - u.X, e.Z - u.Z); if (d < bd && d > 50 && (d < 230 || t - e.ShotT < 8 || Known((byte)f, e) < 30 && d < 330)) { bd = d; a = u; b = e; } } }
            if (a != null) Light(a, b.X + r.Tri() * 45, b.Z + r.Tri() * 45);
        }
    }
    // 打一发照明弹到 (x,z) 上空；电脑和命令都走这里
    public void Light(Unit u, float x, float z) { float g = Gy(Math.Clamp(x, -600, 600), Math.Clamp(z, -600, 600)); Flares.Add(new FlareAt { X = x, Z = z, Y = g + 95, T = B.T, Life = 27, Fac = u.Fac, Unit = u.Id }); B.Say(new Ev { T = EvT.Flare, P = new Vector3(x, g + 95, z), A = u.Id, F = 27, Fac = u.Fac }); }
}
