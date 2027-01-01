using System;
using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Godot;

namespace Era.Ui;

// 界面要知道而快照里没有的东西：分批去问模拟，或者用画面这一份地形慢慢算，每帧只花一点点时间
public sealed partial class Play
{
    public struct Info { public int Target, House, Fort, Kills, InH, Riders; public float R, PathT, T; public bool Gen; public float[] Led; public List<System.Numerics.Vector2> Path; }
    Info[] _p; Info[] _probe { get => _p; set { _p = value; for (int i = 0; i < value.Length; i++) { ref var q = ref value[i]; q.Target = q.House = q.Fort = q.InH = -1; q.PathT = q.T = -9; } } } public ref Info InfoOf(int i) => ref _p[i];
    double _askT, _facT, _covT; bool _asking; readonly List<int> _ids = [];

    void Probe(float d)
    {
        if (!Now_(ref _askT, .2)) { Fans(); Hits(); Slots_(); return; } for (int i = 0; i < U.Length; i++) _p[i].InH = U[i].Cls is Cls.Veh or Cls.Air ? -1 : Txt.InHouse(S, i); foreach (var i in Sel.Where(i => !Live(i) || !Mine(i) && !Obs).ToArray()) { Sel.Remove(i); Hud.Dirty(); } if (Sel.Count == 0 && Mode == Md.Air) Mode = Md.No;
        _ids.Clear(); foreach (var i in Sel) { if (_ids.Count >= 12) break; _ids.Add(i); } if (Hov >= 0 && Friend(Hov) && !_ids.Contains(Hov)) _ids.Add(Hov); if (_ids.Count > 0 && !_asking) Ask_(); if (Now_(ref _facT, 1)) S.Host.Ask(b => { var r = new (bool, int, int)[b.Fac.Count]; for (int i = 0; i < r.Length; i++) r[i] = (b.Fac[i].Out, b.Fac[i].Kills, b.Fac[i].Lost); return r; }, r => FacN = r);
        Fans(); Hits(); Slots_();
    }
    public (bool gone, int kills, int lost)[] FacN; bool Now_(ref double t, double step) { if (Now < t) return false; t = Now + step; return true; }
    // 选中的几支：士气账本、战果、命令目标、路径
    void Ask_()
    {
        var ids = _ids.ToArray(); var want = new bool[ids.Length]; int left = 6; for (int k = 0; k < ids.Length; k++) if (left > 0 && Mine(ids[k]) && S.T - _p[ids[k]].PathT > 2 || S.T < _p[ids[k]].PathT) { want[k] = true; left--; } bool live = !Deploy && S.Host.Battle.Tick > 0; if (Deploy) { foreach (var id in ids) Take_(id, One(S.Host.Battle, id, false)); return; } _asking = true;
        S.Host.Ask(b => { var r = new Info[ids.Length]; for (int k = 0; k < ids.Length; k++) r[k] = One(b, ids[k], want[k]); return r; }, r => { _asking = false; for (int k = 0; k < r.Length; k++) if (ids[k] < U.Length) { if (want[k]) r[k].PathT = S.T; else { r[k].Path = _p[ids[k]].Path; r[k].PathT = _p[ids[k]].PathT; } Take_(ids[k], r[k]); } });
    }
    void Take_(int id, in Info q) { int h = _p[id].InH; _p[id] = q; _p[id].InH = h; _p[id].T = S.T; }
    static Info One(Battle b, int id, bool path)
    {
        var u = b.Units[id]; var o = u.Order; var q = new Info { Target = o.T is Ord.Attack or Ord.Pick ? o.Target : u.Tgt?.Id ?? -1, House = o.House, Fort = o.Fort, R = o.R, Kills = u.Kills, Riders = u.Riders?.Count ?? 0, Gen = u.GenNear, Led = (float[])u.Ledger.Clone() }; if (!path || u.State != UState.Ok || Plane(u.K) || u.K.Hel) return q; float x = o.X, z = o.Z; if (o.T == Ord.Attack && o.Target >= 0) { var t = b.Units[o.Target]; if (!b.Sight.Hidden(t, u.Fac)) { x = t.X; z = t.Z; } else return q; } if (o.T is Ord.Move or Ord.Attack or Ord.Garrison or Ord.Load or Ord.Pick && M0.Hyp(x - u.X, z - u.Z) > 4) q.Path = b.Nav.Path(NavOf(u.K), u.X, u.Z, x, z); return q;
    }

    // ---- 射程 ----
    readonly Dictionary<Kind, (float r, float near)> _rg = [];
    // 末架退出前仍由无人机组操控，之后恢复普通步枪射界。
    bool UsesFpv(int i) => S.B.U[i].FpvStock > 0 || S.B.U[i].FpvBusy;
    public float RangeOf(int i, out float near)
    {
        var K = U[i].K;
        // 只缓存步枪射程。同一兵种的各组可能分别还有无人机或已全部用完。
        if (UsesFpv(i)) { near = K.Near; return K.Range; }
        if (!_rg.TryGetValue(K, out var q)) { bool rifle = S.B.U[i].FpvMax > 0; float r = rifle ? 0 : K.Range; if (K.Cls == Cls.Veh) { r = PhysDb.Get.VehAa(K.Vh)?.Main?.Range ?? 0; foreach (var w in S.Db.Veh[K.Vh].W) r = MathF.Max(r, w.K == 'r' && S.Db.Msl.TryGetValue(w.M ?? "", out var m) ? m.R1 : MathF.Max(w.R, w.Gun?.R ?? 0)); } else if (K.Cls == Cls.Air) r = K.Hel ? 700 : 0; else if (K.Msl != null && S.Db.Msl.TryGetValue(K.Msl, out var m)) r = m.R1; else if (K.Modern && r <= 0) foreach (var a in K.Sq) if (S.Db.Arm.TryGetValue(a, out var A)) r = MathF.Max(r, A.R); q = _rg[K] = (r, rifle ? 0 : K.Near); } near = q.near; return q.r + (S.B.U[i].Form == Form.Garrison && !K.Modern && q.r > 0 ? 40 : 0);
    }
    // 开火的半张角；近现代的班组和战车朝哪边都能打
    public float ArcOf(int i) { var K = U[i].K; if (S.B.U[i].Form is Form.Square or Form.Garrison) return MathF.PI; return K.Modern ? K.Cls == Cls.Art && !K.Mg && !K.Mo && K.Msl == null ? 1.25f : MathF.PI : K.Cls == Cls.Art ? .62f : K.Skirm > 0 ? 1.2f : .75f; }
    bool Lobs(Kind K) => K.Mo || K.Lob || K.Cls == Cls.Art && K.Modern && !K.Mg && K.Msl == null && K.Q == null;
    float Eye(int i) { ref var q = ref S.B.U[i]; if (U[i].Cls == Cls.Veh) return MathF.Max(1.6f, S.Db.Veh[U[i].K.Vh].Hgt * .8f); if (U[i].Cls == Cls.Air) { float y = q.AirN > 0 ? S.B.Planes[q.AirO].Y - S.Ground.D.Bare(q.X, q.Z) : 60; return MathF.Max(2, y); } for (int k = q.O; k < q.O + q.N0; k++) if (S.B.Alive[k] != 0) return MathF.Max(.5f, S.B.Y[k] - S.Ground.D.Bare(S.B.X[k], S.B.Z[k]) + (S.B.Mnt[k] is Mount.Horse or Mount.Elephant or Mount.Chariot ? 2.4f : 1.55f)); return 1.6f; }
    // 自己人的队伍挡在当中吗
    int Wall(int a, float x, float z, float stop) { ref var p = ref S.B.U[a]; for (int i = 0; i < U.Length; i++) { if (i == a || !Friend(i) || U[i].Cls is Cls.Air || U[i].K.Modern || !Live(i)) continue; ref var q = ref S.B.U[i]; if (q.State != UState.Ok) continue; var (s, c) = MathF.SinCos(q.Dir); float ax = p.X - q.X, az = p.Z - q.Z, bx = x - q.X, bz = z - q.Z, u0 = c * ax - s * az, v0 = s * ax + c * az, u1 = c * bx - s * bz, v1 = s * bx + c * bz, t0 = 0, t1 = 1; if (!Slab(u0, u1 - u0, q.Hw, ref t0, ref t1) || !Slab(v0, v1 - v0, q.Hd, ref t0, ref t1)) continue; if (t0 > .02f && t0 < stop) return i; } return -1; }
    static bool Slab(float o, float d, float h, ref float a, ref float b) { if (MathF.Abs(d) < 1e-4f) return MathF.Abs(o) < h; float p = (-h - o) / d, q = (h - o) / d; if (p > q) (p, q) = (q, p); a = MathF.Max(a, p); b = MathF.Min(b, q); return a < b; }

    // 打不打得着：0 能打 1 太远 2 太近 3 看不见 4 自己人挡着 5 不在正面 6 打不了
    public int Reach(int a, int e, out float d, bool los = true)
    {
        ref var p = ref S.B.U[a]; ref var q = ref S.B.U[e]; float dx = q.X - p.X, dz = q.Z - p.Z; d = M0.Hyp(dx, dz); float r = RangeOf(a, out float near); var K = U[a].K;
        // 依靠全队侦察起飞，射程不受单兵直视距离截断。飞行途中仍可能撞上障碍物。
        if (UsesFpv(a)) return U[e].Cls == Cls.Air ? 6 : d > r ? 1 : d < near ? 2 : 0;
        if (r <= 0 || U[e].Cls == Cls.Air && !(K.Aa || K.Mg || K.Cls is Cls.Veh or Cls.Air || K.Sq?.Length > 0)) return 6; float edge = K.Modern ? 0 : MathF.Min(q.Hw, q.Hd) + p.Hd; if (d - edge > r) return 1; if (d < near) return 2; if (los && !Lobs(K) && !S.Ground.Los(p.X, p.Z, Eye(a), q.X, q.Z, Eye(e))) return 3; if (!K.Modern && MathF.Abs(M0.Wrap(MathF.Atan2(dx, dz) - p.Dir)) > ArcOf(a) + MathF.Atan2(q.Hw, MathF.Max(1, d))) return 5; if (!K.Modern && !Lobs(K) && Wall(a, q.X, q.Z, 1 - (q.Hd + 6) / MathF.Max(1, d)) >= 0) return 4; return 0;
    }
    // 正面 0、侧翼 1、背后 2：从 a 打 e 会打在哪一面
    public int Face(int a, int e) { ref var q = ref S.B.U[e]; if (U[e].K.Modern && U[e].Cls != Cls.Veh || q.Form is Form.Square or Form.Garrison) return 0; float dir = q.Veh >= 0 ? S.B.Vehs[q.Veh].Dir : q.Dir, w = MathF.Abs(M0.Wrap(MathF.Atan2(S.B.U[a].X - q.X, S.B.U[a].Z - q.Z) - dir)); return w < 1.05f ? 0 : w < 2.36f ? 1 : 2; }

    // 旗标描橙边：选中的部队现在打得着的敌人。每帧看几对
    public bool[] Hit = []; int _hc; int _hk;
    void Hits() { if (Hit.Length != U.Length) Hit = new bool[U.Length]; if (Sel.Count == 0 || Deploy) { if (_hk != 0) { Array.Clear(Hit); _hk = 0; } return; } _hk = 1; int left = 14; for (int n = 0; n < U.Length && left > 0; n++) { _hc = (_hc + 1) % U.Length; int e = _hc; if (!Enemy(e)) { Hit[e] = false; continue; } bool ok = false; int c = 0; foreach (var a in Sel) { if (c++ >= 8 || !Mine(a) || !Live(a) || U[a].Cls == Cls.Air) continue; int k = Reach(a, e, out _, false); if (k is 1 or 2 or 6) continue; left--; if (Reach(a, e, out _) == 0) { ok = true; break; } } Hit[e] = ok; } }

    // ---- 射程扇面：最多三支，几十条射线分几帧算完 ----
    public sealed class Fan { public int U = -1, K; public float X, Z, Dir, R, Near, Arc; public float T = -9; public readonly float[] Len = new float[45]; public readonly byte[] St = new byte[45]; public int N; public bool Done; } public readonly Fan[] FanL = [new(), new(), new()]; static readonly float[] Cuts = [1, .82f, .66f, .52f, .4f, .3f, .2f, .12f];
    // 近现代四面都能打、处处被地形挡，几个班叠在一起就成了乱线，所以只选一支时才画
    void Fans()
    {
        int s = 0; foreach (var i in Sel) { if (s >= 3 || Sel.Count > 3) break; if (!Live(i) || !Mine(i) && !Obs || U[i].Cls == Cls.Air || S.B.U[i].RideIn >= 0 || RangeOf(i, out _) <= 0 || U[i].K.Modern && Sel.Count > 1) continue; ref var q = ref S.B.U[i]; var f = FanL[s++]; float dir = q.Veh >= 0 ? S.B.Vehs[q.Veh].Dir : q.Dir; if (f.U != i || q.FpvMax > 0 && f.R != RangeOf(i, out _) || f.Done && (Now - f.T > 1 && (MathF.Abs(f.X - q.X) + MathF.Abs(f.Z - q.Z) > 1.5f || MathF.Abs(M0.Wrap(f.Dir - dir)) > .03f) || Now - f.T > 2.5)) { if (f.U != i) Array.Clear(f.Len); f.U = i; f.K = 0; f.Done = false; f.X = q.X; f.Z = q.Z; f.Dir = dir; f.R = RangeOf(i, out f.Near); f.Arc = ArcOf(i); f.N = U[i].K.Modern ? 44 : 18; } }
        for (int k = s; k < 3; k++) FanL[k].U = -1; int left = 26; foreach (var f in FanL) while (f.U >= 0 && !f.Done && left > 0) { bool full = f.Arc > 3.1f; float a = full ? f.Dir + MathF.Tau * f.K / f.N : f.Dir - f.Arc + 2 * f.Arc * f.K / f.N; var (sn, cs) = MathF.SinCos(a); var K = U[f.U].K; float e = Eye(f.U); if (Lobs(K) || UsesFpv(f.U)) { f.Len[f.K] = 1; f.St[f.K] = 0; left--; } else if (K.Modern) { float l = .06f; foreach (var c in Cuts) { left--; float r = f.R * c; if (S.Ground.Los(f.X, f.Z, e, f.X + sn * r, f.Z + cs * r, 1.1f)) { l = c; break; } } f.Len[f.K] = l; f.St[f.K] = 0; } else { left--; float r = f.R, x = f.X + sn * r, z = f.Z + cs * r; f.Len[f.K] = 1; f.St[f.K] = Wall(f.U, x, z, .92f) >= 0 ? (byte)1 : S.Ground.Los(f.X, f.Z, e, x, z, 1.6f) ? (byte)0 : (byte)2; } if (++f.K > f.N) { f.Done = true; f.T = (float)Now; } }
    }

    // ---- 小队落点：每个人会占哪个掩体 ----
    public readonly record struct Spot3(float X, float Z, float Y, byte Q)
    {
        // Y 是脚底的世界高度。标记着色器会自己加上地表高度，壕底的差值可以为负。
        public float Lift(Era.View.MarkPart m) => Y - m.Hgt(X, Z);
    }
    public Spot3[] CovL = []; public string CovText; public int CovN, CovMen; bool _covBusy;
    static (float tx, float tz) SlotFace(Battle b, Unit u, Goal g)
    {
        float dir = g.HasDir ? g.Dir : b.Fac[u.Fac].HomeDir;
        if (u.Near.Count > 0) { var e = u.Near[0].E; if (M0.Hyp(e.X - g.X, e.Z - g.Z) < 500) dir = MathF.Atan2(e.X - g.X, e.Z - g.Z); }
        return MathF.SinCos(dir);
    }
    public static Func<Battle, Unit, Goal, HashSet<int>, List<int>> Slots = (b, u, g, taken) =>
    {
        var (tx, tz) = SlotFace(b, u, g); var C = b.Cover; var picks = new List<int>();
        bool Free(int i) => !taken.Contains(i) && C.Free(i, u.O, u.N0);
        if (g.House < 0) C.Find(g.X, g.Z, tx, tz, u.N, 26, Free, picks);
        else if (Rooms.Livable(b.L, g.House)) Rooms.Berths(b.L, g.House, tx, tz, u.N, Free, picks, u.Cls == Cls.Art);
        return picks;
    };
    void Slots_()
    {
        if (_covBusy || Now < _covT) return; _covT = Now + .11; if (!GndOk || OverGui || Obs || Ended || Mode != Md.No || Sel.Count == 0 || _dg == Dg.Box && _on || Hov >= 0 && !Lining) { if (CovL.Length > 0) { CovL = []; CovText = null; } return; } var G = Ground_(); if (!G.Exists(i => Txt.Class(U[i].K) is "inf" or "wpn" or "gen" && U[i].K.Modern) || !Lining && Now - _hovT > 9) return; var L = Lining ? Line(_g0, Gnd, G) : Carrying ? Carry() : Move(HovHouse >= 0 ? S.Land.Houses[HovHouse].X : Gnd.X, HovHouse >= 0 ? S.Land.Houses[HovHouse].Z : Gnd.Z, G, HovHouse >= 0 && S.Land.Houses[HovHouse].Rooms != null ? HovHouse : -1); L.RemoveAll(g => !OnFoot(U[g.U].K) || !U[g.U].K.Modern); if (L.Count > 8) L.RemoveRange(8, L.Count - 8); if (L.Count == 0) { CovL = []; return; }
        (Spot3[], string, int, int) F(Battle b)
        {
            var O = new List<Spot3>(); var taken = new HashSet<int>(); var kinds = new Dictionary<string, int>(); int men = 0;
            foreach (var g in L)
            {
                var u = b.Units[g.U]; men += u.N; if (b.Cover.S.Length == 0) continue; var (tx, tz) = SlotFace(b, u, g);
                foreach (var i in Slots(b, u, g, taken))
                {
                    if (!taken.Add(i)) continue; ref var c = ref b.Cover.S[i]; var K = Cover.Kinds[(int)c.K];
                    b.Cover.Pos(i, tx, tz, out float x, out float z, out _, out _);
                    float y = c.K is CovK.Win or CovK.Post ? b.L.D.Houses[c.Ref].By + b.Cover.Floor(i) : b.L.Y(x, z);
                    O.Add(new Spot3(x, z, y, K.W >= .8f ? (byte)0 : K.W >= .6f ? (byte)1 : (byte)2)); kinds[K.Name] = kinds.GetValueOrDefault(K.Name) + 1;
                }
            }
            return (O.ToArray(), string.Join("、", kinds.OrderByDescending(k => k.Value).Take(3).Select(k => $"{k.Key} {k.Value}")), O.Count, men);
        }
        void Got((Spot3[] o, string t, int n, int men) r) { _covBusy = false; CovL = r.o; CovText = r.t; CovN = r.n; CovMen = r.men; } if (Deploy) Got(F(S.Host.Battle)); else { _covBusy = true; S.Host.Ask(F, Got); }
    }

    // ---- 每秒看一遍：要不要提醒 ----
    float _wT = -9; readonly Dictionary<(char, int), float> _warned = []; bool Warn(char k, int u, float cd) { if (_warned.TryGetValue((k, u), out var t) && S.T - t < cd) return false; _warned[(k, u)] = S.T; return true; } readonly List<float> _led = []; readonly Dictionary<int, float> _fl = [];
    void Watch(float d)
    {
        if (Deploy || Obs || S.T - _wT < 1) return; _wT = S.T; int me = Me; S.Host.Ask(b => { var L = new List<(int u, float f, float r)>(); foreach (var u in b.Fac[me].Units) if (u.State == UState.Ok) { float f = u.Ledger[(int)Why.Flank], r = u.Ledger[(int)Why.Rear]; if (f + r > 8) L.Add((u.Id, f, r)); } return L; }, L => { foreach (var (u, f, r) in L) if (Warn('f', u, 45)) Msg($"{U[u].Name} {(r > f ? "背后" : "侧翼")}正在挨打", 'b', u); });
        for (int i = 0; i < U.Length; i++)
        {
            if (!Mine(i) || !Live(i) || S.B.U[i].State != UState.Ok) continue; ref var q = ref S.B.U[i]; var K = U[i].K; if (K.Cls is Cls.Air or Cls.Veh) continue; if (q.Morale < (K.Modern ? 28 : 30) && q.MoraleTrend < 0 && Warn('w', i, 50)) Msg($"{U[i].Name} 快撑不住了", 'b', i); if (K.Modern && q.Sup > 82 && Warn('s', i, 60)) Msg($"{U[i].Name} 被压得抬不起头", 'b', i);
            for (int e = 0; e < U.Length; e++)
            {
                if (Friend(e) || !Live(e) || !S.Shown(e) || S.B.U[e].State != UState.Ok) continue; var E = U[e].K; ref var x = ref S.B.U[e]; float ds = M0.Hyp(x.X - q.X, x.Z - q.Z); if (K.Modern && E.Cls == Cls.Veh && ds < 150 && K.Cls == Cls.Inf && S.Db.Veh[E.Vh].Arm?[0] > 5) { if (Warn('t', i, 70)) Msg($"敌坦克逼近 {U[i].Name}", 'b', i); continue; } if (K.Modern || E.Cls != Cls.Cav || K.Cls != Cls.Inf || q.N < 20 || q.Form is Form.Square or Form.Garrison || ds > 210 || !(x.Tgt == i || ds < 120 && x.Speed > 3)) continue; bool spear = K.Pike || K.Spear, face = MathF.Abs(M0.Wrap(MathF.Atan2(x.X - q.X, x.Z - q.Z) - q.Dir)) < .8f; if (spear && face || !Warn('c', i, 35)) continue;
                Msg(E.Big != BigK.No ? $"{(E.Big == BigK.Elephant ? "战象" : "战车")}冲向 {U[i].Name}{(spear ? "，枪阵没正对着它，快转过去" : K.Skirm > 0 ? "，散开放箭、掷投枪，别让它踩上" : "，列横队站稳，队伍会让开通道")}" : $"敌骑冲向 {U[i].Name}{(spear ? "，枪阵没正对着它，快转过去" : K.NoSq ? "，快躲到长枪阵后面" : "，快结方阵（3）")}", 'b', i, true); break;
            }
        }
        for (int e = 0; e < U.Length; e++) if (!Friend(e) && U[e].Cls == Cls.Air && Live(e) && S.Shown(e) && Flying(e) && Warn('a', U[e].K.Hel ? e : -1 - U[e].Fac, U[e].K.Hel ? 60 : 20)) Msg(U[e].K.Hel ? $"敌直升机：{U[e].K.Label}" : "敌机来了，找掩体躲一躲", 'b', e);
    }

    // ---- 要点 ---- 归谁、占到几成、守了多久都由模拟每秒算一次，快照里带着
    public GoalSnap? Main => S.B.Goals is { Length: > 0 } g && g[0].K == GoalK.Point ? g[0] : null; public float HoldNeed => Tale?.Hold ?? (Teams > 2 ? 90 : 60); int _def = -2; public int DefT { get { if (_def == -2) { _def = -1; if (S.Setup.Rule == Rule.Hold) foreach (var f in S.Setup.Factions) if (!f.Attacker) { _def = f.Team; break; } } return _def; } }
    public bool Counts(in GoalSnap g) => g.Owner >= 0 && (Teams > 2 || Team(g.Owner) != DefT);              // 占着它正在读秒吗：守方守着自己的据点不读
    public string GoalText(in GoalSnap g)
    {
        // 滑铁卢要两处都拿下才读秒，所以农庄也写上
        if (Tale is Waterloo) { int k = Array.FindIndex(S.B.Goals, q => q.K == GoalK.Fort && M0.Hyp(q.X - Waterloo.FarmX, q.Z - Waterloo.FarmZ) < 60); if (k >= 0) { var q = S.B.Goals[k]; string farm = "拉海圣：" + (q.Contested ? "争夺中" : q.Owner >= 0 || S.T < 2 ? FacName(Math.Max(q.Owner, S.T < 2 ? 1 : 0)) + "守着" : "空着"); string s = Counts(g) && q.Owner >= 0 && Team(q.Owner) != DefT ? "" : Counts(g) && g.Taker < 0 ? $"{g.Name}：{TeamName(Team(g.Owner))}占着，还差拉海圣" : ""; return s != "" ? farm + "　" + s : farm + "　" + Point(g); } }
        return Point(g);
    }
    string Point(in GoalSnap g)
    {
        string n = g.Name; if (g.Taker >= 0) return $"{n}：{TeamName(Team(g.Taker))}正在占领 {g.Cap * 100:0}%"; if (g.Owner < 0) return n + (g.Contested ? "：争夺中" : "：还没人占住"); string o = TeamName(Team(g.Owner)); if (!Counts(g)) return $"{n}：{o}守着"; string left = $"再守 {MathF.Max(0, MathF.Ceiling(HoldNeed - g.Hold)):0} 秒就赢"; return $"{n}：{o}占着，{(g.Contested ? "有人来夺，停住了，" : "")}{left}";
    }
    // 一队的叫法：一家就是它自己的名字，几家用简称连起来
    readonly Dictionary<int, string> _tn = []; public string TeamName(int t) { if (_tn.TryGetValue(t, out var s)) return s; var F = Enumerable.Range(0, S.Setup.Factions.Count).Where(f => Team(f) == t).ToList(); return _tn[t] = F.Count == 1 ? FacName(F[0]) : string.Join("、", F.Select(ShortName)); }
    public string ShortName(int f) => S.Setup.Factions.Count(q => q.Nation == S.Setup.Factions[f].Nation) > 1 ? FacName(f) : S.Db.Nat[S.Setup.Factions[f].Nation].Short ?? FacName(f);
}
