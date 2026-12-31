using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 近现代机枪组、迫击炮、步兵炮、反坦克炮、榴弹炮、导弹组的测试：crewtest info|duel|… [键=值…]
public static partial class CrewTest
{
    static Dictionary<string, string> _o; static string G(string k, string d) => _o.GetValueOrDefault(k, d); static int Gi(string k, int d) => int.Parse(G(k, d.ToString())); static string[] Gs(string k, string d) => G(k, d).Split(',', StringSplitOptions.RemoveEmptyEntries); static string P(double v) => double.IsFinite(v) ? $"{v * 100:0}%" : "—";
    static readonly GameDb Db = GameDb.Get; static readonly PhysDb Ph = PhysDb.Get;
    public static int Run(string[] a)
    {
        _o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); Tune(); return (a.Length > 0 ? a[0] : "") switch { "info" => Info(), "duel" => Duel(), "mg" => MgT(), "rate" => RateT(), "trace" => TraceT(), "zone" => Zone1(), "gun" => GunT(), "observe" => ObserveT(), "first" => FirstT(), "set" => SetT(), "tows" => Tows(), "tow" => TowT(), "carry" => CarryT(), _ => 1 };
    }

    // 试校准系数：cal=迫击炮.SaK=1.5,xd_88.ReloadK=1.2（类名或者兵种号），临时乘在 phys/kinds.json 的结果上
    static void Tune() { foreach (string s in Gs("cal", "")) { var p = s.Split('.', 2); var q = p[1].Split('='); float x = float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture); foreach (var k in Db.Kinds) if (k.Id == p[0] || k.Modern && What(k.Id) == p[0]) { var v = Ph.Of(k); switch (q[0]) { case "SaK": v.SaK *= x; break; case "PaK": v.PaK *= x; break; case "ReloadK": v.ReloadK *= x; break; case "CasK": v.CasK *= x; break; case "SupK": v.SupK *= x; break; default: throw new ArgumentException(s); } } } }

    // ---- 摆场子 ----
    static readonly (string id, float x, float z) Flat = ("阿拉曼", 450, 150);
    static BattleSetup Two(string ka, string kb, float d, uint seed, int na = 0, int nb = 0) { var s = new BattleSetup { MapFile = Skirmish.Map(Flat.id).Path, Seed = seed, TimeLimit = 3600 }; for (int i = 0; i < 2; i++) { var k = Db.Kind[i == 0 ? ka : kb]; var f = Fac(k, i); f.Units.Add(new UnitSetup { Kind = k.Id, Men = i == 0 ? na : nb, X = Flat.x, Z = Flat.z + (i == 0 ? 1 : -1) * d / 2, Dir = i == 0 ? MathF.PI : 0, Form = FormOf(k) }); s.Factions.Add(f); } return s; }
    static FactionSetup Fac(Kind k, int i) => new() { Nation = k.Nat ?? PhysDb.NatOf(k), Era = Db.Eras.First(e => e.Gen == k.Gen).Key, Team = i, HomeZ = i == 0 ? 680 : -680, HomeDir = i == 0 ? MathF.PI : 0 }; static Form FormOf(Kind k) => k.Modern ? k.Cls == Cls.Art ? Form.Battery : Form.Loose : Form.Line;
    static BattleSetup Many(string map, uint seed, params (string kind, int fac, float x, float z, float dir)[] L) { var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600 }; int nf = L.Max(q => q.fac) + 1; for (int i = 0; i < nf; i++) { var f = Fac(Db.Kind[L.First(q => q.fac == i).kind], i); foreach (var q in L) if (q.fac == i) f.Units.Add(new UnitSetup { Kind = q.kind, X = q.x, Z = q.z, Dir = q.dir, Form = FormOf(Db.Kind[q.kind]) }); s.Factions.Add(f); } return s; }
    static Battle New(BattleSetup s, bool serial = true) { var b = new Battle(s) { Serial = serial }; foreach (var f in b.Fac) f.Cmd = null; return b; }

    // 跟踪一场遭遇战里某种机枪、火炮的第一门：crewtest trace map=索姆河 side=wb:ww:40000,wd:ww:40000 k=wb_vic from=20 to=30 step=.5
    static int TraceT()
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(G("map", "索姆河")), Seed = (uint)Gi("seed", 1), Minutes = 20, Hour = 12, Sky = Sky.Clear }; foreach (var s in Gs("side", "wb:ww:40000,wd:ww:40000")) { var p = s.Split(':'); o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Funds = p.Length > 2 ? int.Parse(p[2]) : 10000, Human = false }); }
        Registry.Init(); var b = new Battle(Skirmish.Build(o)); float t0 = float.Parse(G("from", "20")), t1 = float.Parse(G("to", "30")), st = float.Parse(G("step", ".5")); int every = Math.Max(1, (int)MathF.Round(st / C.DT)); var us = b.Units.Where(u => u.K.Id == G("k", "wb_vic")).Take(Gi("n", 3)).ToArray(); Console.WriteLine($"{b.Units.Count} 队，跟踪 {us.Length} 队");
        while (b.T < t1)
        {
            b.Step(); if (b.T >= t0) foreach (var u in us) { foreach (var e in b.Events) if (e.A == u.Id && e.T is EvT.Shot or EvT.Gun && e.A == u.Id) Console.WriteLine($"    {b.T:0.00} {u.Id} 开火 口 {e.P.X:0.0},{e.P.Y:0.0},{e.P.Z:0.0} 向 {MathF.Atan2(e.V.X, e.V.Z):0.00} 仰 {MathF.Atan2(e.V.Y, M0.Hyp(e.V.X, e.V.Z)) * 57.3f:0.0}° 发 {e.F}"); if (b.Tick % every == 0 && u.Guns != null) foreach (var g in u.Guns) Console.WriteLine($"{b.T:0.00} {u.Id} 枪 {g.X:0.0},{g.Y:0.0},{g.Z:0.0} 地 {b.L.Y(g.X, g.Z):0.0} 向 {g.Dir:0.00} 仰 {g.Pitch * 57.3f:0.0}° 上次 {b.T - g.T0:0.0} 秒前 目标 {u.Tgt?.K.Id} {u.TgtD:0} 米 人 {u.N} 压 {u.Sup:0}"); } b.Events.Clear();
        }
        return 0;
    }
    static int Info()
    {
        foreach (var k in Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art)) { var f = Ph.GunOf(k); var p = Ph.Of(k); Console.WriteLine($"{k.Id,-7} {k.Gen} {k.Label} 人{k.Men} 价{k.Cost} {(k.Mg ? "机枪 " : "")}{(k.Mo ? "迫击 " : "")}{(k.Lob ? "曲 " : "")}{(k.Bl ? "bl " : "")}{(k.At ? "反坦 " : "")}{(k.Aa ? "防空 " : "")}{(k.Rl ? "无后 " : "")}{(k.Hand ? "手推 " : "")}{(k.Aag ? "高炮 " : "")}{(k.Ags ? "榴发 " : "")}{(k.Hill ? "山 " : "")}射{k.Near}-{k.Range} 隔{k.Reload} 准{k.Acc} 士{k.Mor} 弹{k.Mn} 火箭{k.Rk} 管{k.Tubes} 压{k.Su} 声{k.Ns} 牵{k.Tow} 模{k.Model} 组{k.Crew} 键{k.GunKey} 枪{k.ArmKey}/{string.Join("+", k.Arms)} 导{k.Msl} Sq{p.Squad?.Length} | " + (f == null ? "没有炮" : string.Join(" ", Enumerable.Range(0, 7).Where(i => f.By[i] != null).Select(i => $"{(Rd)i}:{f.By[i].Key}{(f.By[i] == f.Main ? "*" : "")}({f.By[i].Ammo.Key} V{f.By[i].Ammo.V0:0} 发{f.By[i].Per}×{f.By[i].MagN} 周{f.By[i].Cycle} 装{f.By[i].Reload} Sa{f.By[i].Sa * 1000:0.0} Sm{f.By[i].Sm * 1000:0.0} Er{f.By[i].Er} 高{f.By[i].High} Y{f.By[i].MuzzleY} F{f.By[i].MuzzleF} Pa{f.By[i].Pa:0.00} Su{f.By[i].Su:0.00})")))); } return 0;
    }

    // ---- 打靶：对面一个班站着、蹲着、趴着不动也不还手 ----
    static readonly string[] Mgs = ["wb_vic", "wd_mg8", "xb_vic", "xd_mg4", "va_m2", "zr_nsv", "za_mk19"];
    static IEnumerable<Kind> Pickk(string def) { var g = Gs("a", def); return g.SelectMany(s => s.Length <= 2 && Db.Era.ContainsKey(s) ? Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art && k.Gen == Db.Era[s].Gen) : s == "mg" ? Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art && (k.Mg || k.Aag)) : s == "all" ? Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art) : Db.Kind.TryGetValue(s, out var q) ? [q] : []).Where((_, i) => i % Gi("every", 1) == 0); }
    static string Foe0(Kind k) => k.Gen switch { Gen.Ww1 => k.Nat == "wd" ? "wb_rif" : "wd_rif", Gen.Ww2 => "xd_rif", _ => "vr_rif" };
    static void Meek(Battle b, int u, string pose) { var U = b.Units[u]; U.Morale = U.MoraleMax = 900; U.Will = false; U.Shock = 0; if (U.Brain is SquadBrain q) q.Mode = pose == "stand" ? 1 : pose == "crouch" ? 2 : 3; }
    static int MgT()
    {
        string pose = G("pose", "stand"); int runs = Gi("runs", 6); Console.WriteLine($"对面的班{pose}着。每格：每分钟几梭子、每梭子打倒几个（网页版该是几个）、每梭子的压制"); foreach (var k in Pickk(string.Join(",", Mgs))) { var line = $"{k.Id,-8}{k.Label,-12}"; foreach (string ds in Gs("d", "50,100,200,300,450,600")) { float d = float.Parse(ds); if (d > k.Range || d < k.Near) continue; int sh = 0, hit = 0; double time = 0, sup = 0; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { var b = New(Two(k.Id, Foe0(k), d, (uint)(31 + q))); var U = b.Units; int n0 = U[1].N, s = 0; double su = 0; float s0 = 0; while (b.T < 60 && U[1].N > n0 / 2) { Meek(b, 1, pose); U[1].Sup = 0; b.Step(); foreach (var e in b.Events) if (e.T is EvT.Shot or EvT.Gun && e.A == 0) s++; b.Events.Clear(); su += U[1].Sup - s0; s0 = 0; } lock (l) { sh += s; hit += n0 - U[1].N; time += b.T; sup += su; } }); float w = k.Ags ? float.NaN : (k.Nb > 0 ? k.Nb : 5) * (.007f + .05f * k.Acc * MathF.Exp(-d / 250)) * (pose == "stand" ? 1 : pose == "crouch" ? .56f : .3f); line += $" | {d,3} 米 {sh / time * 60,3:0} {(double)hit / Math.Max(1, sh):0.000}({w:0.000}) 压{sup / Math.Max(1, sh),4:0.0}"; } Console.WriteLine(line); }
        return 0;
    }
    // 射速和压制：各年代的机枪打一队线列步兵（站着不动、够不着还手）和一个现代步兵班，一分钟打多少发、放倒几个、压成什么样、多久散开或趴下、多久溃退
    static int RateT()
    {
        int runs = Gi("runs", 6); float lim = Gi("t", 60); Console.WriteLine($"{lim:0} 秒，{runs} 次平均。每格：每挺每分钟几发、每挺每分钟放倒几个 | 平均压制、趴着或散开的时间、溃退的时间");
        foreach (var k in Gs("a", "bx_gat,uz_gat,bw_mg,wb_vic,wf_hot,wd_mg8,wr_max,xb_vic,xd_mg,xu_mg,xr_max,xj_92,va_m2,vb_gpm,vr_dsk,za_m2,zr_nsv").Select(s => Db.Kind[s])) foreach (string foe in Gs("foe", "fr_line,mod"))
        {
            var e = Db.Kind[foe == "mod" ? Foe0(k.Modern ? k : Db.Kind["wb_vic"]) : foe]; var line = $"{k.Id,-7}×{Math.Max(1, New(Two(k.Id, e.Id, 200, 1)).Units[0].Guns?.Length ?? 1)} {e.Id,-8}"; foreach (string ds in Gs("d", "150,250,400"))
            {
                float d = float.Parse(ds); if (d > k.Range) continue; double sh = 0, hit = 0, time = 0, sup = 0, low = 0, brk = 0, lowT = 0; int nb = 0, nl = 0; object l = new();
                Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 6) }, q =>
                {
                    var b = New(Two(k.Id, e.Id, d, (uint)(31 + q))); var U = b.Units; int n0 = U[1].N, g = Math.Max(1, U[0].Guns?.Length ?? 1); double s = 0, su = 0, lo = 0, t1 = -1; var f0 = U[1].Form;
                    while (b.T < lim && U[1].State == UState.Ok && U[1].N > 0) { U[1].Will = false; b.Step(); foreach (var v in b.Events) if (v.T is EvT.Shot or EvT.Gun && v.A == 0) s += v.F; b.Events.Clear(); su += U[1].Sup; if (U[1].Low || U[1].Pinned || U[1].Form != f0) { lo++; if (t1 < 0) t1 = b.T; } }
                    double n = b.T / C.DT; lock (l) { sh += s / g; hit += (n0 - U[1].N) / (double)g; time += b.T; sup += su / n; low += lo / n; if (t1 >= 0) { lowT += t1; nl++; } if (U[1].State != UState.Ok) { brk += b.T; nb++; } }
                });
                line += $" | {d,3} 米 {sh / time * 60,4:0} 发 {hit / time * 60,5:0.0} 人 压{sup / runs,3:0} 趴{low / runs * 100,3:0}%{(nl > 0 ? $"({lowT / nl:0}秒)" : ""),-6} 溃 {(nb > 0 ? $"{nb}/{runs} {brk / nb:0} 秒" : "—"),-10}";
            }
            Console.WriteLine(line);
        }
        return 0;
    }
    // 弹着区：照着空地上一点打两分钟，量子弹落地的左右、远近散布
    static int Zone1()
    {
        foreach (var k in Pickk("wb_vic,wd_mg8,xb_vic")) foreach (string ds in Gs("d", "200,400,600")) { float d = float.Parse(ds); var b = New(Two(k.Id, Foe0(k), 1100, 9)); var U = b.Units[0]; float x = U.X, z = U.Z - d; var o = new Order { T = Ord.Bomb, X = x, Z = z, R = 2, House = -1, Target = -1 }; b.Cmd(U, o); var lx = new List<float>(); var lz = new List<float>(); while (b.T < 60) { b.Step(); foreach (var e in b.Events) if (e.T == EvT.Impact && e.A == 0) { lx.Add(e.P.X - x); lz.Add(z - e.P.Z); } b.Events.Clear(); } lx.Sort(); lz.Sort(); float Q(List<float> l, float p) => l.Count == 0 ? float.NaN : l[(int)((l.Count - 1) * p)]; Console.WriteLine($"{k.Id,-8} {d,3} 米：落地 {lx.Count} 颗；左右一半在 {Q(lx, .25f):0.0}..{Q(lx, .75f):0.0}，九成 {Q(lx, .05f):0.0}..{Q(lx, .95f):0.0}；远近一半在 {Q(lz, .25f):0}..{Q(lz, .75f):0}，九成 {Q(lz, .05f):0}..{Q(lz, .95f):0} 米"); }
        return 0;
    }
    // 炮：每分钟几发、每发打倒几个（和按网页版公式对着同一群人掷出来的比）、第几发的弹着离目标多远
    static float WebShell(Kind k, Battle b, Unit e, float d, int adj, ref Rand r)
    {
        var M = b.M; int j = -1; for (int q = 0; q < 20 && j < 0; q++) { int v = e.O + r.I(e.N0); if (M.Here(v)) j = v; } if (j < 0) return 0; float s = (k.Lob ? .034f : k.Gen == Gen.Ww1 ? .013f : .010f) * (1.5f - .2f * adj), D = r.Tri() * d * s * (k.Mo ? 1 : k.Lob ? 1.25f : 1.8f), a = r.Tri() * s * (k.Lob ? .7f : .6f) * d, x = M.X[j] + a, z = M.Z[j] + D, R = k.R * 1.25f, n = 0; for (int i = e.O; i < e.O + e.N0; i++) if (M.Here(i)) { float q = M0.Hyp(M.X[i] - x, M.Z[i] - z); if (q < R) n += MathF.Min(1, k.Kp * (k.Kg > 3 ? .36f : .66f) * (1 - MathF.Pow(q / R, 1.1f)) * (M.Sta[i] == Pose.Prone ? .42f : M.Sta[i] == Pose.Crouch ? .75f : 1)); } return n;
    }
    static int GunT()
    {
        string pose = G("pose", "stand"); int runs = Gi("runs", 6); Console.WriteLine($"对面的班{pose}着。每格：每分钟几发、每发打倒几个（网页版该是几个）、第 1、2、3、4 发以后的弹着平均离目标中心几米"); foreach (var k in Pickk("ww,w2,c6,c8").Where(k => !k.Mg && !k.Aag && k.Msl == null)) { var line = $"{k.Id,-7}{k.Label,-14}"; foreach (string ds in Gs("d", "150,300,600")) { float d = float.Parse(ds); if (d > k.Range || d < k.Near) continue; int sh = 0, hit = 0; double time = 0, web = 0; var off = new double[4]; var on = new int[4]; object l = new(); Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { var b = New(Two(k.Id, Foe0(k), d, (uint)(31 + q))); var U = b.Units; int n0 = U[1].N, s = 0, bo = 0; var r = new Rand(5, 0, q, Use.Setup); while (b.T < Gi("t", 90) && U[1].N > n0 / 2) { Meek(b, 1, pose); U[1].Sup = 0; b.Step(); foreach (var e in b.Events) { if (e.T is EvT.Gun or EvT.Launch && e.A == 0) { double v = 0; for (int m = 0; m < 40; m++) v += WebShell(k, b, U[1], d, Math.Min(4, s), ref r); s++; lock (l) web += v / 40; } if (e.T == EvT.Boom && e.F > .02f) { int c = Math.Min(3, bo++); lock (l) { on[c]++; off[c] += Math.Min(60, M0.Hyp(e.P.X - U[1].X, e.P.Z - U[1].Z)); } } } b.Events.Clear(); } lock (l) { sh += s; hit += n0 - U[1].N; time += b.T; } }); line += $" | {d,3} 米 {sh / time * 60,4:0.0} {(double)hit / Math.Max(1, sh):0.00}({web / Math.Max(1, sh):0.00}) {string.Join(" ", off.Select((v, i) => on[i] > 0 ? $"{v / on[i]:0}" : "—"))}"; } Console.WriteLine(line); }
        return 0;
    }
    // 同一门炮连打两发，第二发出膛时首发仍在空中。只有能看见实际爆点的自己人才能报弹着。
    static int ObserveT()
    {
        int bad = 0;
        foreach (var mode in new[] { "炮组自观", "无人观察", "只有敌军", "盟军观察", "中途换点" })
        {
            bool ally = mode is "盟军观察" or "中途换点", change = mode == "中途换点";
            var s = Many(Flat.id, 9, ("xu_81", 0, 450, 350, MathF.PI), ("xd_rif", 1, 450, -350, 0),
                ("xu_rif", 2, 500, 0, -MathF.PI / 2));
            s.Sight = mode == "炮组自观" ? 900 : 120;
            if (mode == "无人观察" || mode == "炮组自观") s.Factions.RemoveAt(2);
            else s.Factions[2].Team = ally ? 0 : 1;
            var b = New(s); var u = b.Units[0]; var a = ((SquadBrain)u.Brain).Piece;
            bool Aim(float z) => b.Cmd(u, new Order { T = Ord.Bomb, X = 450, Z = z, R = 2, House = -1, Target = -1 });
            bool ok = Aim(0); int fired = 0, landed = 0, first = -1; float er = 0, el = 0;
            while (b.T < 45 && landed < 2)
            {
                for (int i = 1; i < b.Units.Count; i++) Meek(b, i, "stand");
                b.Step();
                if (u.Out.Shots.Count > 0)
                {
                    fired++;
                    if (fired == 1) { if (change) ok &= Aim(-45); a.P.Tm = 1; }
                    else { ok &= landed == 0; a.P.Tm = 60; er = a.Er; el = a.El; }
                }
                foreach (var ev in b.Events) if (ev.T == EvT.Boom && ev.Fac == 0)
                {
                    landed++;
                    if (landed == 1) first = a.Adj;
                }
                if (landed == 0) ok &= a.Adj == 0;
                b.Events.Clear();
            }
            int want = mode switch { "无人观察" or "只有敌军" => 0, "中途换点" => 1, _ => 2 };
            ok &= fired == 2 && landed == 2 && first == (want == 2 ? 1 : 0) && a.Adj == want
                && (er != 0 || el != 0) && a.Er == er / (1 << want) && a.El == el / (1 << want);
            if (!ok) bad++;
            Console.WriteLine($"{(ok ? "  " : "! ")}{mode} 发射 {fired} 起爆 {landed} 首次起爆时校正 {first} 最终 {a.Adj}/{want}");
        }
        return bad == 0 ? 0 : 1;
    }

    // 主武器的开火事件。炮组里的警戒兵有时先开步枪，不能把那一枪当首发。
    static bool MainFire(Battle b, Unit u, SquadBrain.Arty a)
    {
        var ev = a.Msl || a.K.Rk > 0 ? EvT.Launch : a.Mg || a.Aag && a.F.Main.Ammo.Burst < 0 ? EvT.Shot : EvT.Gun;
        return a.P.T0 == b.T && b.Events.Any(e => e.A == u.Id && e.T == ev &&
            (ev == EvT.Gun ? e.B == 0 : e.B >= u.O && e.B < u.O + u.N0) &&
            (ev != EvT.Shot || e.C == a.F.Main.Ammo.Id || e.C == a.F[Rd.He]?.Ammo.Id));
    }
    static bool FirstSupply(SquadBrain.Arty a, float full) => a.F.InfiniteBelts ? a.Rounds == full && a.Hot == 1 : a.Rounds < full;

    // 网页 sim.js 的 art 开局共用 4～12 秒。
    static int FirstT()
    {
        int n = 0, bad = 0;
        foreach (var k in Pickk("all").Where(k => k.Modern && k.Cls == Cls.Art))
        {
            var b = New(Two(k.Id, k.Msl != null ? "va_113" : Foe0(k), MathF.Min(k.Range * .7f, 500), (uint)(31 + n)));
            var u = b.Units[0]; var a = ((SquadBrain)u.Brain).Piece; var g = a.P;
            float wait = g.Tm, rounds = a.Rounds, fire = -1;
            bool ok = g.Set && wait == 4 + 8 * b.Rng(u.Id, Use.Crew).F();
            while (b.T < 30 && fire < 0)
            {
                Meek(b, 1, "stand"); b.Step();
                if (MainFire(b, u, a)) fire = b.T;
                b.Events.Clear();
            }
            // 靶子在正前方，炮组满员。火箭炮准许在准备完的下一刻发射第一管。
            ok &= fire + C.DT >= wait && fire <= wait + 2 * C.DT && g.Set && !g.Moving && !g.Limbered && FirstSupply(a, rounds);
            n++; if (!ok) bad++; Console.WriteLine($"{(ok ? "  " : "! ")}{k.Id,-7}{k.Label,-16} 准备 {wait:0.00} 秒  首发 {fire:0.00} 秒");
        }
        Console.WriteLine($"{n} 种，失败 {bad}"); return n == 0 || bad > 0 ? 1 : 0;
    }
    // 挪 40 米再架好：几秒到、几秒架好、几秒打出第一发
    static int SetT()
    {
        int n = 0, bad = 0;
        foreach (var k in Pickk("all").Where(k => k.Modern && k.Cls == Cls.Art))
        {
            // 反坦克导弹不主动打步兵。只算主武器的开火事件，别把警戒兵的步枪也算进去。
            var b = New(Two(k.Id, k.Msl != null ? "va_113" : Foe0(k), MathF.Min(k.Range * .7f, 500), 3)); var u = b.Units[0]; var a = ((SquadBrain)u.Brain).Piece; var g = a.P;
            float at = -1, set = -1, fire = -1, gx = u.X + 40, gz = u.Z, rounds = a.Rounds; bool ok = b.Cmd(u, Order.Move(gx, gz, Gi("run", 0) != 0));
            while (b.T < 150 && fire < 0)
            {
                Meek(b, 1, "stand"); b.Step();
                if (at < 0 && !g.Set && !g.Moving && M0.Hyp(g.X - gx, g.Z - gz) < 2) at = b.T;
                if (g.Set && set < 0) set = b.T;
                if ((a.Hot > 0 || a.Rounds < rounds) && (!g.Set || g.Moving || g.Limbered)) ok = false;
                if (MainFire(b, u, a)) fire = b.T;
                b.Events.Clear();
            }
            float miss = M0.Hyp(g.X - gx, g.Z - gz);
            ok &= g.Model == k.GunKey && System.IO.File.Exists(System.IO.Path.Combine(Paths.Data, "proc", $"gun_{g.Model}.prc")); // 画面按这个名字找炮的模型，填成炮手就会画出假人
            ok &= at > 0 && set > at && fire > set && FirstSupply(a, rounds) && g.Set && !g.Moving && !g.Limbered && miss < 2 && g.Crew == u.N0;
            n++; if (!ok) bad++; Console.WriteLine($"{(ok ? "  " : "! ")}{k.Id,-7}{k.Label,-16} 停 {at,5:0.0} 架好 {set,5:0.0} 开火 {fire,5:0.0} 秒  炮离目的地 {miss:0.0} 米 组 {g.Crew} 人");
        }
        Console.WriteLine($"{n} 种，失败 {bad}"); return n == 0 || bad > 0 ? 1 : 0;
    }

    // 拉炮：在 maps 上给 kinds 的炮下命令去远处（run=1 快走），量多久挂上、走多快、多久到、架好时离目的地多远、朝向差多少
    static int TowT()
    {
        var ks = Pickk("wb_18,wf_155,xd_105,xb_17p,va_102,zr_t12").Where(k => k.Modern && k.Cls == Cls.Art).ToArray(); bool one = Gi("log", 0) != 0; int bad = 0; var maps = Gs("maps", "m084,m061,m101,m059,m001"); if (ks.Length == 0 || maps.Length == 0) return 1; foreach (var m in maps)
        {
            var D = LandData.Load(Skirmish.Map(m).Path); var nav = new Nav(new LandState(D)); for (int q = 0; q < ks.Length; q++)
            {
                var k = ks[q]; var r = new Rand((uint)Gi("seed", 3), 0, q * 31 + int.Parse(m[1..]), Use.Setup); float x = 0, z = 0, X = 0, Z = 0, len = 0; bool ok = false; for (int w = 0; w < 300 && !ok; w++) { x = r.R(-420, 420); z = r.R(-420, 420); X = r.R(-420, 420); Z = r.R(-420, 420); if (M0.Hyp(X - x, Z - z) is < 160 or > 320 || nav.Cost(NavC.Gun, x, z) > 4 || nav.Cost(NavC.Gun, X, Z) > 4 || !nav.Reach(NavC.Gun, x, z, X, Z)) continue; len = Nav.Length(nav.Route(NavC.Gun, x, z, X, Z), x, z); ok = len < 420; } if (!ok) { bad++; Console.WriteLine($"! {m} {k.Id} 找不到合适的起点终点"); continue; }
                var b = New(Many(m, 5, (k.Id, 0, x, z, r.R(0, C.TAU)), (Foe0(k), 1, x > 0 ? -560 : 560, z > 0 ? -560 : 560, 0))); var U = b.Units[0]; var g = U.Guns[0]; b.Units[1].Will = false; float dir = r.R(0, C.TAU); var o = Order.Move(X, Z, Gi("run", 1) != 0); o.HasDir = o.Face = true; o.Dir = dir; bool safe = b.Cmd(U, o); float hook = -1, off = -1, set = -1, vmax = 0, odo = 0, jump = 0, sep = 0; int ride = 0; float lx = g.X, lz = g.Z; while (b.T < Gi("t", 320) && !(set > 0 && b.T > set + 1)) { b.Step(); b.Events.Clear(); if (g.Set && (g.Limbered || g.Moving)) safe = false; float st = M0.Hyp(g.X - lx, g.Z - lz); lx = g.X; lz = g.Z; odo += st; jump = MathF.Max(jump, st); if (g.Limbered) { if (hook < 0) hook = b.T; vmax = MathF.Max(vmax, st / C.DT); off = b.T; int n = 0; for (int i = U.O; i < U.O + U.N0; i++) if (b.M.Fl[i] > .5f) n++; ride = Math.Max(ride, n); float hx = g.LimX - g.X, hz = g.LimZ - g.Z; sep = MathF.Max(sep, M0.Hyp(hx, hz)); } if (g.Set && b.T > 2 && set < 0) set = b.T; if (one && b.Tick % 100 == 0) Console.WriteLine($"    {b.T,5:0} 炮 {g.X:0.0},{g.Z:0.0} 朝 {g.Dir * 57.3f:0} 车 {g.LimX:0.0},{g.LimZ:0.0} 挂 {g.Limbered} 架 {g.Set} {U.Order.T} 走 {g.Odo:0.0} {((SquadBrain)U.Brain).Towing}"); }
                float miss = M0.Hyp(g.X - X, g.Z - Z), turn = MathF.Abs(M0.Wrap(g.Dir - dir)) * 57.3f; bool fine = safe && set > 0 && g.Set && miss < 8 && turn < 5 && jump < 1 && (hook < 0 || off > hook && ride > 0 && vmax > 1); if (!fine) bad++; Console.WriteLine($"{(fine ? "  " : "! ")}{m} {k.Id,-6}{k.Label,-14} 路 {len,3:0} 米：{hook,4:0} 秒挂上，坐上 {ride} 人，最快 {vmax:0.0} 米每秒，{off,4:0} 秒摘钩，{set,4:0} 秒架好；离目的地 {miss:0.0} 米，朝向差 {turn:0} 度；炮走了 {odo:0} 米，一刻最多 {jump:0.00} 米，挂钩离炮轴最远 {sep:0.0}");
            }
        }
        return bad > 0 ? 1 : 0;
    }
    // 哪些炮用什么拉；哪些车能载人
    static int Tows()
    {
        foreach (var k in Db.Kinds.Where(k => k.Modern && k.Cls == Cls.Art && !k.Mg && !k.Mo && !k.Hand)) { var e = J.E(k.Raw, "tow"); if (e.ValueKind != System.Text.Json.JsonValueKind.Object) e = J.E(J.E(J.E(GameDb.Get.Raw, "resolved"), k.Id), "tow"); Console.WriteLine($"{k.Id,-7}{k.Gen,-5}{k.Label,-16} 口径 {Ph.GunOf(k)?.Main?.Ammo.DRef * 1000,4:0} 山 {k.Hill} 飞 {k.Aag} 火箭 {k.Rk} {(e.ValueKind == System.Text.Json.JsonValueKind.Object ? e.GetRawText() : "没有")}"); }
        foreach (var v in Db.Veh.Values.Where(v => v.Cap > 0)) Console.WriteLine($"{v.Key} {v.Name} 坐 {v.Cap} 长 {v.Len} 宽 {v.Wid} 速 {v.V} 履带 {v.Trk} 用的兵种 {string.Join(",", Db.Kinds.Where(k => k.Vh == v.Key).Select(k => k.Id))}"); return 0;
    }

    // ---- 和网页版记录的单挑比：两边至少有一边是架着武器的，另一边是步兵（或者也是炮组）。同类归成一行 ----
    sealed class Du { public string Era, Mode, A, B; public float D; public int[] N0; public float[] Lw = new float[2], Ln = new float[2], Bw = new float[2], Bn = new float[2]; public float Tw, T; public int[] C = new int[26]; }
    static float[] Nums(JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(v => v.GetSingle()).ToArray();
    static string What(string k) { var K = Db.Kind[k]; return K.Cls is Cls.Inf or Cls.Gen ? "班" : K.Cls == Cls.Veh ? "车" : K.Cls == Cls.Air ? "机" : K.Msl != null ? "导弹" : K.Aag ? "高炮" : K.Mg ? "机枪" : K.Mo ? "迫击炮" : K.Lob ? "榴弹炮" : K.At ? "反坦克" : "野炮"; }
    static int Duel()
    {
        var eras = Gs("era", "ww,w2,c6,c8").ToHashSet(); var modes = Gs("mode", "att,rush").ToHashSet(); int step = Gi("step", 1), seeds = Gi("seeds", 1); string only = G("kind", ""), pair = G("pair", ""); bool veh = Gi("veh", 0) != 0; var L = new List<Du>(); foreach (var f in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "duel*_*.json").OrderBy(f => f)) foreach (var e in JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray())
            { string A = J.S(e, "a"), B = J.S(e, "b"); if (!eras.Contains(J.S(e, "era")) || !modes.Contains(J.S(e, "mode")) || Db.Kind[A].Cls != Cls.Art && Db.Kind[B].Cls != Cls.Art || !veh && (What(A) is "车" or "机" || What(B) is "车" or "机") || only != "" && A != only && B != only || pair != "" && What(A) + "→" + What(B) != pair) continue; var n0 = Nums(e, "n0"); var n = Nums(e, "n"); var b = Nums(e, "brk"); L.Add(new Du { Era = J.S(e, "era"), Mode = J.S(e, "mode"), A = A, B = B, D = J.F(e, "d"), N0 = [(int)n0[0], (int)n0[1]], Lw = [1 - n[0] / n0[0], 1 - n[1] / n0[1]], Bw = [b[0] >= 0 ? 1 : 0, b[1] >= 0 ? 1 : 0], Tw = J.F(e, "t") }); }
        L = L.Where((_, i) => i % step == 0).ToList(); if (L.Count == 0) { Console.WriteLine("没有符合的场次"); return 1; } var sw = Stopwatch.StartNew(); Parallel.ForEach(L, new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q => { for (int k = 0; k < seeds; k++) One(q, (uint)(1020 + k * 77), 1f / seeds); });
        Console.WriteLine($"{L.Count} 场 ×{seeds}，{sw.Elapsed.TotalSeconds:0} 秒。网页版 → 新版"); Console.WriteLine("年代  打法   谁打谁            场数   甲损失        乙损失        甲溃          乙溃          时长        一致"); void Row(string name, List<Du> l, bool cause) { string T(Func<Du, float> x, Func<Du, float> y) => $"{P(l.Average(x)),4} → {P(l.Average(y)),-5}"; var dec = l.Where(q => MathF.Abs(q.Lw[0] - q.Lw[1]) > .15f).ToList(); Console.WriteLine($"{name,-24} {l.Count,4}  {T(q => q.Lw[0], q => q.Ln[0])}  {T(q => q.Lw[1], q => q.Ln[1])}  {T(q => q.Bw[0], q => q.Bn[0])}  {T(q => q.Bw[1], q => q.Bn[1])}  {l.Average(q => q.Tw),3:0} → {l.Average(q => q.T),-3:0}   {(dec.Count > 0 ? P(dec.Average(q => (q.Lw[0] - q.Lw[1]) * (q.Ln[0] - q.Ln[1]) > 0 ? 1 : 0)) : "—")}（{dec.Count}）"); if (!cause) return; string Cs(int f) { var c = Enumerable.Range(0, 13).Select(i => l.Sum(q => q.C[f * 13 + i])).ToArray(); return string.Join(" ", Enumerable.Range(0, 13).Where(i => c[i] > 0).Select(i => $"{(Cause)i} {P((double)c[i] / c.Sum())}")); } Console.WriteLine($"        甲死于 {Cs(0)}；乙死于 {Cs(1)}"); }
        foreach (var g in L.GroupBy(q => (q.Era, q.Mode)).OrderBy(g => Db.Era[g.Key.Era].I)) { foreach (var p in g.GroupBy(q => What(q.A) + "→" + What(q.B)).OrderBy(p => p.Key, StringComparer.Ordinal)) Row($"{g.Key.Era,-5} {g.Key.Mode,-5} {p.Key}", p.ToList(), false); Row($"{g.Key.Era,-5} {g.Key.Mode,-5} 合计", g.ToList(), true); }
        var sc = L.SelectMany(q => new[] { (q.Era, k: q.A, w: q.Lw[1] - q.Lw[0], n: q.Ln[1] - q.Ln[0]), (q.Era, k: q.B, w: q.Lw[0] - q.Lw[1], n: q.Ln[0] - q.Ln[1]) }).GroupBy(q => (q.Era, q.k)).Select(g => (g.Key.Era, g.Key.k, w: g.Average(q => q.w), n: g.Average(q => q.n), c: g.Count())).ToList(); Console.WriteLine($"交换比差得最多的兵种（正数占便宜），平均差 {sc.Average(q => MathF.Abs(q.n - q.w)):0.00}："); foreach (var q in sc.OrderByDescending(q => MathF.Abs(q.n - q.w)).Take(Gi("top", 16))) Console.WriteLine($"  {q.Era,-4} {q.k,-8} {Db.Kind[q.k].Label,-10} {q.w,6:0.00} → {q.n,6:0.00}   {q.c} 场");
        if (G("list", "") != "") foreach (var q in L) Console.WriteLine($"  {q.Era} {q.Mode,-4} {q.A,-8} {q.B,-8} 损失 {P(q.Lw[0])}/{P(q.Lw[1])} → {P(q.Ln[0])}/{P(q.Ln[1])}  溃 {q.Bw[0]}/{q.Bw[1]} → {q.Bn[0]:0.#}/{q.Bn[1]:0.#}  {q.Tw:0} → {q.T:0} 秒"); return 0;
    }
    static void One(Du q, uint seed, float w)
    {
        var b = New(Two(q.A, q.B, q.D, seed, q.N0[0], q.N0[1])); var U = b.Units; var go = Order.Attack(1, q.Mode == "rush", q.Mode == "rush"); b.Cmd(U[0], go); float brk = -1, lim = q.Mode == "att" ? 240 : 120; var bn = new bool[2]; while (b.T < lim)
        {
            b.Step(); foreach (var e in b.Events) if (e.T == EvT.Fall) q.C[e.Fac * 13 + e.C]++; b.Events.Clear(); if (q.Mode == "rush" && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go); for (int i = 0; i < 2; i++) if (!bn[i] && (U[i].State != UState.Ok || U[i].N < 1)) { bn[i] = true; brk = b.T; } if (U[0].N < 1 || U[1].N < 1 || bn[0] && bn[1] || brk >= 0 && b.T > brk + 8) break;
        }
        q.T += b.T * w; for (int i = 0; i < 2; i++) { q.Ln[i] += (1 - (float)U[i].N / U[i].N0) * w; q.Bn[i] += bn[i] ? w : 0; }
    }
}
