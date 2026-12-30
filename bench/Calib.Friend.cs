using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// calib friend era=w2 [seed=1] [max=3] [n=4] [runs=1]：整场会战里子弹误伤多少自己人、开枪那一刻有多险、班里的人被自己人挡住多久
public static partial class Calib
{
    // 这里另写一遍误伤机会，不借用模拟里的那份，好拿来对照。V 是散布以前的方向
    internal static float Danger(Battle b, in Ev e, float pa, float sa, float su, float sm, out float near, double[] by = null)
    {
        near = 0; var M = b.M; float v = e.V.Length(), h = M0.Hyp(e.V.X, e.V.Z), all = 0, top = 0; if (v < 1 || h < 1) return 0; float ex = e.V.X / h, ez = e.V.Z / h, sl = e.V.Y / h, drop = C.Grav / (2 * .8f * h * h); int un = e.A; float s1 = MathF.Sqrt(sa * sa + sm * sm), s2 = MathF.Sqrt(su * su + sm * sm);
        for (int u = 0; u < b.Units.Count; u++)
        {
            var q = b.Units[u]; if (!q.Here || q.Fac != e.Fac && b.Foe(e.Fac, q.Fac) || q.Veh != null || q.Air != null || q.N < 1) continue; float ux = q.X - e.P.X, uz = q.Z - e.P.Z, rad = MathF.Max(40, q.Hw + q.Hd + 10); if (ux * ex + uz * ez < -rad || ux * ex + uz * ez > 250 + rad) continue;
            for (int j = q.O; j < q.O + q.N0; j++)
            {
                if (j == e.B || !M.Here(j) || M.Mnt[j] == Mount.Riding) continue; float rx = M.Px[j] - e.P.X, rz = M.Pz[j] - e.P.Z, al = rx * ex + rz * ez; if (al < 1 || al > 250 || u == un && rx * rx + rz * rz < 16) continue; float la = MathF.Abs(rx * ez - rz * ex); if (la > .3f + 3 * s2 * al) continue;
                float y = e.P.Y + sl * al - drop * al * al, y0 = M.Py[j] - y, y1 = y0 + (M.Sta[j] switch { Pose.Prone => .35f, Pose.Crouch => 1.05f, _ => M.Mnt[j] == Mount.Foot ? 1.75f : 2.5f }), p = pa * Box(la, y0, y1, s1 * al, 0) + (1 - pa) * Box(la, y0, y1, s2 * al, .05f * al); all += p; if (by != null) { by[al < 5 ? 0 : al < 10 ? 1 : al < 20 ? 2 : al < 40 ? 3 : al < 80 ? 4 : 5] += p * e.F; by[la < .5f ? 6 : la < 1 ? 7 : la < 2 ? 8 : la < 4 ? 9 : 10] += p * e.F; if (u == un) by[11] += p * e.F; by[12] += p * e.F; } if (p > top) { top = p; near = al; }
            }
        }
        return all;
    }
    static float Box(float la, float y0, float y1, float s, float up) => (Phi((la + .25f) / s) - Phi((la - .25f) / s)) * (Phi((y1 - up) / s) - Phi((y0 - up) / s));
    static float Phi(float x) { float t = 1 / (1 + .2316419f * MathF.Abs(x)), d = .3989423f * MathF.Exp(-x * x / 2) * t * (.3193815f + t * (-.3565638f + t * (1.781478f + t * (-1.821256f + t * 1.330274f)))); return x > 0 ? 1 - d : d; }

    internal sealed class Fri { public long Pull, Bul, Hit, Own; public readonly long[] Hi = new long[4], Far = new long[3]; public double Man, Block, Wait, Len; public double SideWait; public long Ask, Held, Swap, Side, SideShot, SideOut, Cut, Waits; public readonly long[] By = new long[5]; public readonly double[] Exp = new double[13]; }
    static readonly string[] _kinds = ["步兵班", "机枪组", "横队"];
    static int KindOf(Unit u) => u.Brain is SquadBrain ? u.Cls == Cls.Art ? 1 : 0 : 2;
    internal static void Watch(Battle b, Fri[] o)
    {
        foreach (var u in b.Units) if (u.Out.Shots.Count > 0) { int k = KindOf(u); foreach (var s in u.Out.Shots) if (s.Man >= 0 && b.Ph.Ammo[s.Ammo].Burst < 0) o[k].Bul++; }
        foreach (var e in b.Events)
        {
            if (e.T == EvT.HitMan && e.C >= 0 && b.Ph.Ammo[e.C].Burst < 0 && b.Ph.Ammo[e.C].M < .05f) { if (b.Foe(e.Fac, b.Units[e.A].Fac)) o[3].Hit++; else o[3].Own++; }
            else if (e.T == EvT.Shot && e.B >= 0) { var u = b.Units[e.A]; int k = KindOf(u); var q = o[k]; q.Pull++; var kp = b.Ph.Of(u.K); int a = b.M.Arm[e.B]; var w = a >= 0 ? b.Ph.Weapons[a] : null; bool own = w != null && w.Ammo?.Id == e.C; float d = Danger(b, e, own ? w.Pa * .6f : .15f, own ? w.Sa * kp.SaK : .004f, own ? MathF.Max(w.Sa, w.Su) : .13f, own ? w.Sm : .002f, out float at, q.Exp); if (d > .01f) q.Hi[0]++; if (d > .02f) q.Hi[1]++; if (d > .05f) q.Hi[2]++; if (d > .1f) q.Hi[3]++; if (d > .02f) q.Far[at < 15 ? 0 : at < 50 ? 1 : 2]++; }
        }
    }
    internal static void Lanes(Battle b, Fri f) { foreach (var u in b.Units) if (u.Brain is SquadBrain q) { var s = q.Lane; f.Held += s.Held; f.Swap += s.Swap; f.Ask += s.Ask; f.SideWait += s.SideWait; f.Side += s.Side; f.SideShot += s.SideShot; f.SideOut += s.SideOut; f.Cut += s.Cut; f.Block += s.BlockT; f.Wait += s.WaitT; f.Waits += s.WaitN; f.Len += s.Len; for (int i = 0; i < 5; i++) f.By[i] += s.By[i]; } }
    internal static void Say(string name, Fri[] o)
    {
        string R(double a, double c) => c > 0 ? $"{a / c * 100:0.00}%" : "—"; Console.WriteLine($"{name}：子弹打中敌人 {o[3].Hit}，打中自己人 {o[3].Own}（{R(o[3].Own, o[3].Own + o[3].Hit)}）"); for (int k = 0; k < 3; k++) if (o[k].Pull > 0) Console.WriteLine($"   {_kinds[k]} 扣扳机 {o[k].Pull} 子弹 {o[k].Bul}；每颗碰到自己人的机会 >1% {R(o[k].Hi[0], o[k].Pull)} >2% {R(o[k].Hi[1], o[k].Pull)} >5% {R(o[k].Hi[2], o[k].Pull)} >10% {R(o[k].Hi[3], o[k].Pull)}；>2% 的里头最险的人在 15 米内 {R(o[k].Far[0], o[k].Hi[1])} 50 米内 {R(o[k].Far[1], o[k].Hi[1])} 更远 {R(o[k].Far[2], o[k].Hi[1])}；估计误中 {o[k].Exp[12]:0.0} 颗：同班的 {R(o[k].Exp[11], o[k].Exp[12])}，远近 5、10、20、40、80 米内、更远 {string.Join(" ", Enumerable.Range(0, 6).Select(z => R(o[k].Exp[z], o[k].Exp[12])))}，偏 .5、1、2、4 米内、更远 {string.Join(" ", Enumerable.Range(6, 5).Select(z => R(o[k].Exp[z], o[k].Exp[12])))}");
        var f = o[3]; if (f.Held > 0) Console.WriteLine($"   没敢打 {f.Held} 次（扣扳机的 {R(f.Held, f.Held + o[0].Pull + o[1].Pull)}），挡的人在 5 米内 {R(f.By[0], f.Held)} 15 米内 {R(f.By[1], f.Held)} 40 米内 {R(f.By[2], f.Held)} 80 米内 {R(f.By[3], f.Held)} 更远 {R(f.By[4], f.Held)}；换目标 {f.Swap} 掐断点射 {f.Cut}\n   挡住 {f.Block:0} 人秒，占能打的时间 {R(f.Block, f.Man)}，{f.Waits} 回、平均 {f.Wait / Math.Max(1, f.Waits):0.0} 秒后打出去；想挪 {f.Ask} 回，找到地方挪过去 {f.Side} 回（{R(f.Side, f.Ask)}），打出去 {f.SideShot}（从挡住到打出去平均 {f.SideWait / Math.Max(1, f.SideShot):0.0} 秒），作废 {f.SideOut}，平均 {f.Len / Math.Max(1, f.Side):0.0} 米");
    }
    static int Friend(Dictionary<string, string> a)
    {
        string G(string k, string d) => a.GetValueOrDefault(k, d); var seeds = G("seed", "1").Split(',').Select(int.Parse).ToHashSet(); int max = int.Parse(G("max", "3")), runs = int.Parse(G("runs", "1")); float lim = float.Parse(G("t", "9999")); bool brief = G("brief", "0") != "0", why = G("why", "0") != "0"; var bl = new Blame(); string map = G("map", ""); if (a.ContainsKey("cost")) return Cost(G("map", "奥马哈海滩"), G("side", "xu:w2,xd:w2"), int.Parse(G("funds", "60000")), double.Parse(a["cost"]), G("watch", ""));
        foreach (string era in G("era", "ww,w2,c6,c8").Split(','))
        {
            var L = Rows("setup_*.json").Where(e => J.S(e, "era") == era && seeds.Contains(J.I(e, "seed")) && (map == "" || J.S(e, "id") == map)).Take(max).SelectMany(e => Enumerable.Range(0, runs).Select(k => (e, k))).ToList(); var o = new Fri[] { new(), new(), new(), new() }; var line = new string[L.Count]; var sw = Stopwatch.StartNew(); double tm = 0, l0 = 0, l1 = 0; long own = 0, lost = 0; int w0 = 0, w1 = 0;
            Parallel.For(0, L.Count, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(G("n", "4")) }, i =>
            {
                var (e, k) = L[i]; var b = new Battle(SetupOf(e, BattleSeed(J.I(e, "seed") + k * 10))) { Serial = true }; var q = new Fri[] { new(), new(), new(), new() }; var wl = new Blame(); while (!b.Over && b.T < MathF.Min(lim, b.Setup.TimeLimit + 5)) { b.Step(); Watch(b, q); if (why) wl.Step(b); if (b.Tick % 20 == 0) foreach (var u in b.Units) if (u.Brain is SquadBrain && u.Will && u.Tgt != null && u.State == UState.Ok) q[3].Man += u.N; b.Events.Clear(); }
                Lanes(b, q[3]); var s = b.Report().Sides; float[] ls = new float[2]; for (int f = 0; f < 2; f++) { int n0 = b.Fac[f].Units.Sum(u => u.N0), n = b.Fac[f].Units.Sum(u => u.N); ls[f] = 1 - (float)n / Math.Max(1, n0); }
                lock (o) { bl.Merge(wl); for (int z = 0; z < 4; z++) Add(o[z], q[z]); tm += b.T; l0 += ls[0]; l1 += ls[1]; own += s[0].Own + s[1].Own; lost += s[0].Lost + s[1].Lost; if (b.Winner == 0) w0++; else if (b.Winner == 1) w1++; } line[i] = $"   {J.S(e, "id")} 赢家 {b.Winner} {b.T:0} 秒 损失 {P(ls[0])}/{P(ls[1])} 误伤倒下 {s[0].Own}+{s[1].Own}（损失 {s[0].Lost}+{s[1].Lost}） 子弹误中 {q[3].Own}/{q[3].Hit}";
            });
            string head = $"{era} {L.Count} 场 {sw.Elapsed.TotalSeconds:0} 秒，平均 {tm / L.Count:0} 秒，损失 {l0 / L.Count * 100:0.0}%/{l1 / L.Count * 100:0.0}%，胜 {w0}:{w1}，误伤倒下 {own}（全部损失的 {100.0 * own / Math.Max(1, lost):0.0}%）"; if (brief) Console.WriteLine($"{head} 打中敌人 {o[3].Hit} 自己人 {o[3].Own}（{100.0 * o[3].Own / Math.Max(1, o[3].Own + o[3].Hit):0.0}%） 扣扳机 {o[0].Pull}+{o[1].Pull}+{o[2].Pull} 挡住占 {100 * o[3].Block / Math.Max(1, o[3].Man):0.00}% 80 米外挡的 {100.0 * o[3].By[4] / Math.Max(1, o[3].Held):0.0}% 40～80 {100.0 * o[3].By[3] / Math.Max(1, o[3].Held):0.0}% 掐 {o[3].Cut} 挪 {o[3].Side}→{o[3].SideShot} 等 {o[3].Wait / Math.Max(1, o[3].Waits):0.0} 秒"); else Say(head, o); if (why) bl.Say(); bl = new(); if (!brief && G("list", "1") != "0") foreach (var l in line) Console.WriteLine(l);
        }
        return 0;
    }
    // calib friend cost=秒 [side=xu:w2,xd:w2 或 xu:w2:xu_rif*100+xu_mg*10,…] [funds=60000] [map=奥马哈海滩]：只看一刻要算多少毫秒；watch=xu_rif 改成每秒报头一个这种班在干什么，和游戏里 t=秒 截图是同一仗
    static int Cost(string map, string side, int funds, double end, string watch)
    {
        var o = new Skirmish.Options { Map = Skirmish.Map(map), Seed = 1 }; foreach (var s in side.Split(',')) o.Sides.Add(new Skirmish.Side { Nation = s.Split(':')[0], Era = s.Split(':')[1], Funds = funds, Army = s.Split(':').Length > 2 ? s.Split(':')[2].Split('+').ToDictionary(z => z.Split('*')[0], z => int.Parse(z.Split('*')[1])) : null }); var b = new Battle(Skirmish.Build(o)); var ms = new List<double>(); long shots = 0; int n0 = b.Units.Sum(u => u.N0);
        while (b.T < end && !b.Over) { var w = Stopwatch.StartNew(); b.Step(); if (b.T > 10) ms.Add(w.Elapsed.TotalMilliseconds); foreach (var e in b.Events) if (e.T == EvT.Shot) shots++;
            if (watch != "" && b.Units.FirstOrDefault(u => u.K.Id == watch && u.N > 0) is { } q && b.Tick % C.HZ == 0) { var M = b.M; int up = 0, run = 0, fire = 0, side1 = 0; for (int i = q.O; i < q.O + q.N0; i++) if (M.Alive[i] == 1) { if (M.V[i] > 2) run++; if (M.WalkT[i] >= 0) up++; if (b.T - M.ShotT[i] < 1) fire++; if (M.V[i] is > 1 and < 1.35f && M.WalkT[i] < 0 && M.Sta[i] == Pose.Stand) side1++; } if (up + run + fire > 0) Console.WriteLine($"{b.T:0} 秒 {q.Id} 剩 {q.N} 在跑 {run} 端枪 {up} 一秒内开过枪 {fire} 慢慢挪 {side1} 压 {q.Sup:0} 命令 {q.Order.T}"); } b.Events.Clear(); }
        if (watch != "") { Console.WriteLine(string.Join(" ", b.Units.GroupBy(u => u.K.Id).Select(g => $"{g.Key}*{g.Count()}"))); return 0; }
        ms.Sort(); Console.WriteLine($"{side} {b.Units.Count} 队 {n0} 人，{b.T:0} 秒，扣扳机 {shots} 次；一刻平均 {ms.Average():0.00} 毫秒，中位 {ms[ms.Count / 2]:0.00}，最慢的百分之一 {ms[ms.Count * 99 / 100]:0.00}"); return 0;
    }
    static void Add(Fri a, Fri b) { a.Pull += b.Pull; a.Bul += b.Bul; a.Hit += b.Hit; a.Own += b.Own; for (int i = 0; i < 4; i++) a.Hi[i] += b.Hi[i]; for (int i = 0; i < 3; i++) a.Far[i] += b.Far[i]; for (int i = 0; i < 5; i++) a.By[i] += b.By[i]; for (int i = 0; i < 13; i++) a.Exp[i] += b.Exp[i]; a.Man += b.Man; a.Block += b.Block; a.Wait += b.Wait; a.Waits += b.Waits; a.Len += b.Len; a.Held += b.Held; a.Swap += b.Swap; a.Ask += b.Ask; a.SideWait += b.SideWait; a.Side += b.Side; a.SideShot += b.SideShot; a.SideOut += b.SideOut; a.Cut += b.Cut; }
}

// 每一颗误中的子弹是谁、从哪儿、照着哪儿打的：calib friend why=1
sealed class Blame
{
    struct Rec { public float T; public Vector3 P, V, I; public int Man, Ammo; public byte Fac; public bool First; } readonly List<Rec> _r = []; readonly Dictionary<int, (Vector3 v, float t)> _aim = []; readonly Dictionary<string, int> _n = []; public int All;
    void Add(string k) => _n[k] = _n.GetValueOrDefault(k) + 1;
    public void Step(Battle b)
    {
        foreach (var e in b.Events) if (e.T == EvT.Shot && e.B >= 0) _aim[e.B] = (e.V, b.T);
        foreach (var u in b.Units) foreach (var s in u.Out.Shots) if (s.Man >= 0 && b.Ph.Ammo[s.Ammo].Burst < 0) { var a = _aim.GetValueOrDefault(s.Man); _r.Add(new Rec { T = b.T, P = s.P, V = s.V, I = a.v, Man = s.Man, Ammo = s.Ammo, Fac = s.Fac, First = a.t == b.T }); } _r.RemoveAll(q => q.T < b.T - 1.5f);
        foreach (var e in b.Events) if (e.T == EvT.HitMan && e.C >= 0 && b.Ph.Ammo[e.C].Burst < 0 && b.Ph.Ammo[e.C].M < .05f && !b.Foe(e.Fac, b.Units[e.A].Fac))
        {
            float bd = 1.2f; Rec? w = null; foreach (var q in _r) { if (q.Ammo != e.C || q.Fac != e.Fac) continue; var d = Vector3.Normalize(q.V); var r = e.P - q.P; float al = Vector3.Dot(r, d); if (al < 0 || al / q.V.Length() > b.T - q.T + .1f) continue; float o = M0.Hyp(r.X - d.X * al, r.Z - d.Z * al) + .3f * MathF.Abs(r.Y - d.Y * al) + 2 * MathF.Max(0, b.T - q.T - al / (q.V.Length() * .6f)); if (o < bd) { bd = o; w = q; } } All++; if (w is not { } s) { Add("找不到"); continue; }
            var M = b.M; var su = b.Units[M.Un[s.Man]]; float dist = M0.Hyp(e.P.X - s.P.X, e.P.Z - s.P.Z), ang = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(s.V), Vector3.Normalize(s.I)), -1, 1)), lat = MathF.Abs((e.P.X - s.P.X) * s.I.Z - (e.P.Z - s.P.Z) * s.I.X) / MathF.Max(1, M0.Hyp(s.I.X, s.I.Z)); string k = su.Cls == Cls.Art ? "机枪" : su.Brain is SquadBrain ? "班" : "队"; Add("兵种 " + k); Add($"远近 {(dist < 5 ? "<5" : dist < 10 ? "<10" : dist < 20 ? "<20" : dist < 40 ? "<40" : dist < 80 ? "<80" : ">80")}"); Add(e.A == M.Un[s.Man] ? "同班" : "别班"); Add(ang < .04f ? "瞄准的" : "没瞄准的"); Add($"离瞄准线 {(lat < .5f ? "<.5" : lat < 1 ? "<1" : lat < 2 ? "<2" : lat < 4 ? "<4" : ">4")}"); Add(s.First ? "头一颗" : "后几颗"); Add($"{k} 倒霉的人 {(M.V[e.B] > .5f ? "在动" : "没动")} {M.Sta[e.B]}"); Add($"开枪的 {(M.V[s.Man] > .5f ? "在动" : "没动")}"); if (dist < 20) Add($"20 米内 {k} {(ang < .04f ? "瞄准" : "没瞄准")} 偏{(lat < 1 ? "<1" : lat < 2 ? "<2" : ">2")} {(s.First ? "头颗" : "后颗")} {M.Sta[s.Man]}→{M.Sta[e.B]}");
        }
    }
    public void Merge(Blame o) { All += o.All; foreach (var (k, v) in o._n) _n[k] = _n.GetValueOrDefault(k) + v; }
    public void Say() { Console.WriteLine($"误中 {All}：" + string.Join("；", _n.OrderBy(q => q.Key).Where(q => q.Value * 60 > All).Select(q => $"{q.Key} {100 * q.Value / Math.Max(1, All)}%"))); }
}
