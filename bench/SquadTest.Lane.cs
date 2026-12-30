using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 边走边打、开枪前看有没有自己人、挪几步再打
public static partial class SquadTest
{
    // squadtest stride [a=班,班] [b=靶子] [d=60,120,200] [way=walk,run,cross,dash,attack,charge] [runs=3]：走动的时候各种枪打不打、打多快
    sealed class Stride { public double T, Up; public long Shots; public readonly long[] Sp = new long[3]; public readonly double[] St = new double[3]; }
    static int StrideT()
    {
        var db = GameDb.Get; int runs = Gi("runs", 3); var ds = Gs("d", "60,120,200").Select(float.Parse).ToArray(); bool list = G("list", "0") != "0"; Console.WriteLine("走动时间里：举着枪的占几成；每人每分钟扣几次扳机（全部｜走 <2 米每秒｜慢跑 2～3.2｜快跑 >3.2）；末了是到位用时、打中敌人的子弹数、走动中倒下的人");
        foreach (string foe in Gs("foe", "still,fire")) foreach (string way in Gs("way", "walk,run,cross,dash,attack,charge"))
        {
            Console.WriteLine($"—— {(foe == "fire" ? "对面还手" : "对面不还手")} {way}"); foreach (string ka in Gs("a", "xu_rif,xd_rif,xr_smg,va_rif,vr_rif"))
            {
                string kb = G("b", db.Kind[ka].Gen == Gen.Ww2 ? ka[1] == 'd' ? "xu_rif" : "xd_rif" : ka[1] == 'a' ? "vr_rif" : "va_rif"); var S = new SortedDictionary<string, Stride>(); double go = 0, hit = 0, own = 0, down = 0; int n = 0; object l = new();
                Parallel.ForEach(ds.SelectMany(d => Enumerable.Range(0, runs).Select(k => (d, k))), new ParallelOptions { MaxDegreeOfParallelism = Gi("n", 4) }, q =>
                {
                    var b = New(Two(ka, kb, q.d, (uint)(311 + q.k * 17))); var u = b.Units[0]; var e = b.Units[1]; var M = b.M; float lim = 60, end = 0; if (foe == "still") { e.Will = false; e.Morale = e.MoraleMax = 900; } u.Morale = u.MoraleMax = 900; for (int i = 0; i < 20; i++) { b.Step(); b.Events.Clear(); }
                    b.Cmd(u, way switch { "walk" => Order.Move(u.X, u.Z - q.d + 8), "run" => Order.Move(u.X, u.Z - q.d + 8, true), "cross" => Order.Move(u.X + 90, u.Z), "dash" => Order.Move(u.X + 90, u.Z, true), "attack" => Order.Attack(1, false, false), _ => Order.Attack(1, true, true) }); var loc = new Dictionary<string, Stride>(); double h = 0, o = 0; int n0 = u.N;
                    while (b.T < lim)
                    {
                        b.Step(); for (int i = u.O; i < u.O + u.N0; i++) if (M.Alive[i] == 1 && M.V[i] > .3f && M.In[i] < 0 && M.Sta[i] != Pose.Prone && M.Arm[i] >= 0) { string key = b.Ph.Weapons[M.Arm[i]].Key; if (!loc.TryGetValue(key, out var s)) loc[key] = s = new(); int c = M.V[i] < 2 ? 0 : M.V[i] < 3.2f ? 1 : 2; s.T += C.DT; s.St[c] += C.DT; if (M.WalkT[i] >= 0) s.Up += C.DT; if (M.ShotT[i] == b.T) foreach (var v in b.Events) if (v.T == EvT.Shot && v.A == 0 && v.B == i) { s.Shots++; s.Sp[c]++; break; } }
                        foreach (var v in b.Events) if (v.T == EvT.HitMan && v.C >= 0) { if (v.A == 1 && v.Fac == 0) h++; else if (v.A == 0 && v.Fac == 0) o++; } b.Events.Clear(); if (u.N < 1 || e.N < 1 && e.Cls != Cls.Veh || b.T > 4 && u.Brain is SquadBrain { Moving: false }) break; end = b.T;
                    }
                    lock (l) { foreach (var (k, s) in loc) { if (!S.TryGetValue(k, out var t)) S[k] = t = new(); t.T += s.T; t.Up += s.Up; t.Shots += s.Shots; for (int c = 0; c < 3; c++) { t.Sp[c] += s.Sp[c]; t.St[c] += s.St[c]; } } go += end; hit += h; own += o; down += n0 - u.N; n++; }
                });
                string R(long a, double t) => t > 3 ? $"{a / t * 60:0.0}" : "—"; Console.WriteLine($"{ka,-7} " + string.Join("  ", S.Select(q => $"{q.Key[..Math.Min(4, q.Key.Length)],-4} 举{q.Value.Up / q.Value.T * 100,3:0}% {R(q.Value.Shots, q.Value.T),4}（{R(q.Value.Sp[0], q.Value.St[0])}｜{R(q.Value.Sp[1], q.Value.St[1])}｜{R(q.Value.Sp[2], q.Value.St[2])}）")) + $"   {go / n:0} 秒 中 {hit / n:0.0} 误中 {own / n:0.0} 倒 {down / n:0.0}");
            }
        }
        return 0;
    }

    // squadtest lane [名字…]：开枪不伤自己人、让一步再打。人摆好以后钉在原地，只看开枪的那个
    static int _laneBad; static void Ok(bool ok, string s) { if (!ok) _laneBad++; Console.WriteLine((ok ? "  " : "! ") + s); }
    static Battle Lay(uint seed, bool serial, params (string kind, int fac, float x, float z, int men)[] L)
    {
        var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(Flat.id).Path, Seed = seed, TimeLimit = 3600 }; for (int f = 0; f <= L.Max(q => q.fac); f++) { var k = db.Kind[L.First(q => q.fac == f).kind]; var g = new FactionSetup { Nation = k.Nat, Era = db.Eras.First(e => e.Gen == k.Gen).Key, Team = f, HomeZ = f == 0 ? 680 : -680, HomeDir = f == 0 ? MathF.PI : 0 }; foreach (var q in L) if (q.fac == f) g.Units.Add(new UnitSetup { Kind = q.kind, Men = q.men, X = q.x, Z = q.z, Dir = g.HomeDir, Form = db.Kind[q.kind].Modern ? Form.Loose : Form.Line }); s.Factions.Add(g); }
        var b = New(s, serial); foreach (var u in b.Units) { u.Morale = u.MoraleMax = 900; if (u.Brain is SquadBrain q) q.Mode = 1; } return b;
    }
    static void Pin(Battle b, int i, float x, float z, Pose p = Pose.Stand) { var M = b.M; M.X[i] = M.Px[i] = x; M.Z[i] = M.Pz[i] = z; M.Y[i] = M.Py[i] = b.L.Y(x, z); M.Vx[i] = M.Vz[i] = M.V[i] = 0; if (M.Sta[i] != p) M.SetPose(i, p, b.T - 5); }
    // 一个兵打 d 米外不还手的敌人，前头按 (偏右, 往前) 摆几个自己人。mine：摆的是不是同班的。返回：几秒内开了几枪、头一枪什么时候、走开多远、来回换了几次方向
    sealed class Shy { public int Shots, Turns, Hits; public float First = -1, Off, Max; public SquadBrain Q; }
    static Shy Post(float d, float sec, (float r, float f, Pose p)[] pals, uint seed = 5, Action<Battle, int> each = null, bool free = true, string kind = "wb_rif", (float r, float f)[] foes = null, bool serial = true)
    {
        var (x, z) = (Flat.x, Flat.z); foes ??= [(0, 0), (1.2f, 0), (-1.2f, 0)]; int np = Math.Max(1, pals.Length); var b = Lay(seed, serial, (kind, 0, x, z, 1), ("wb_rif", 0, x + (pals.Length > 0 ? 0 : 300), z + 40, np), ("wd_rif", 1, x, z - d, foes.Length)); var M = b.M; b.Units[1].Will = b.Units[2].Will = false; if (pals.Any(q => q.p == Pose.Prone)) ((SquadBrain)b.Units[1].Brain).Mode = 3; int i = b.Units[0].O, po = b.Units[1].O, eo = b.Units[2].O; var o = new Shy { Q = (SquadBrain)b.Units[0].Brain }; float lx = x, dir = 0; Pin(b, i, x, z);
        for (int t = 0; t < sec * C.HZ; t++)
        {
            for (int k = 0; k < pals.Length; k++) Pin(b, po + k, x - pals[k].r, z - pals[k].f, pals[k].p); for (int k = 0; k < foes.Length; k++) if (M.Alive[eo + k] == 1) Pin(b, eo + k, x - foes[k].r, z - d - foes[k].f); if (!free) { M.X[i] = M.Px[i] = x; M.Z[i] = M.Pz[i] = z; } each?.Invoke(b, i); b.Units[0].Sup = 0; b.Units[2].Morale = 900; b.Step();
            foreach (var e in b.Events) { if (e.T == EvT.Shot && e.B == i) { o.Shots++; if (o.First < 0) { o.First = b.T; o.Off = M0.Hyp(M.X[i] - x, M.Z[i] - z); } } else if (e.T == EvT.HitMan && e.A == b.Units[1].Id) o.Hits++; } b.Events.Clear(); if (M.Alive[i] != 1) break; float mv = M.X[i] - lx; if (MathF.Abs(mv) > .02f) { if (dir != 0 && MathF.Sign(mv) != dir) o.Turns++; dir = MathF.Sign(mv); } lx = M.X[i]; o.Max = MathF.Max(o.Max, M0.Hyp(M.X[i] - x, M.Z[i] - z));
        }
        return o;
    }
    static int LaneT(string[] only)
    {
        _laneBad = 0; var P0 = Pose.Stand; var all = new (string n, Action a)[] { ("run", RunShot), ("block", () => {
            foreach (var (r, f, d, far) in new[] { (0f, 3f, 80f, ""), (0f, 10f, 80f, ""), (0f, 25f, 80f, ""), (0f, 60f, 80f, ""), (0f, 84f, 80f, "") }) { var q = Post(d, 12, [(r, f, P0)], foes: [(0, 0)], free: false); Ok(q.Shots == 0, $"自己人在线上 {f} 米（目标 {d} 米）：开 {q.Shots} 枪，挡了 {q.Q.Lane.Held} 回"); }
            }), ("edge", () => {
            foreach (var (r, f, d) in new[] { (3f, 6f, 120f), (4f, 30f, 120f), (7f, 100f, 120f), (-8f, 100f, 150f), (12f, 100f, 200f), (5f, 90f, 90f) }) { var q = Post(d, 25, [(r, f, P0), (r + MathF.Sign(r) * 1.5f, f, P0), (r + MathF.Sign(r) * 3, f + 2, P0)], foes: [(0, 0)], free: false); Ok(q.Shots >= 3 && q.Q.Lane.Held == 0, $"三个自己人在 {f} 米处、偏 {MathF.Abs(r)} 米（目标 {d} 米）：开 {q.Shots} 枪，挡了 {q.Q.Lane.Held} 回"); }
            }), ("beside", () => {
            var q = Post(100, 25, [(1, 0, P0), (-1, .2f, P0), (2, -.3f, P0), (-2, .4f, P0)], free: false); Ok(q.Shots >= 5 && q.Q.Lane.Held == 0, $"肩并肩：开 {q.Shots} 枪，挡了 {q.Q.Lane.Held} 回");
            }), ("prone", () => {
            foreach (float f in new[] { 3f, 6f, 12f }) { var q = Post(100, 25, [(0, f, Pose.Prone)], free: false); Ok(q.Shots >= 5, $"自己人趴在正前头 {f} 米：开 {q.Shots} 枪，挡了 {q.Q.Lane.Held} 回"); }
            }), ("melee", () => {
            foreach (float d in new[] { 25f, 60f, 110f }) { var q = Post(d, 14, [(.6f, d, P0), (-.7f, d + .3f, P0)], foes: [(0, 0)], free: false); Ok(q.Shots == 0, $"敌人正和两个自己人扭在一起，{d} 米：开 {q.Shots} 枪"); }
            }), ("other", () => {
            var q = Post(80, 10, [(0, 8, P0)], foes: [(0, 0), (30, 0), (32, 1)], free: false); Ok(q.Shots >= 1 && q.First < 5 && q.Q.Lane.Swap > 0, $"正面让自己人挡着、旁边还有敌人：{q.First:0.0} 秒后打旁边的，开 {q.Shots} 枪");
            }), ("step", () => {
            for (uint k = 0; k < 4; k++) { var q = Post(80, 14, [(0, 5, P0)], 5 + k * 9, foes: [(0, 0)]); Ok(q.First is > 0 and < 7 && q.Off is > .8f and < 3.3f && q.Max < 4.5f && q.Turns == 0, $"自己人站在正前方 5 米：{q.First:0.0} 秒开头一枪，让开 {q.Off:0.0} 米，14 秒里开 {q.Shots} 枪，最远走开 {q.Max:0.0} 米，折返 {q.Turns} 次"); }
            }), ("swing", () => {
            var q = Post(80, 60, [(0, 5, P0)], 5, (b, i) => { float x = b.M.X[i]; int p = b.Units[1].O; Pin(b, p, x, Flat.z - 5); }, foes: [(0, 0)]); Ok(q.Q.Lane.Side <= 10 && q.Max < 4.6f && q.Turns <= 4, $"挡路的人老跟着他走：一分钟挪 {q.Q.Lane.Side} 回，折返 {q.Turns} 次，最远离原位 {q.Max:0.0} 米");
            }), ("boxed", () => {
            var L = new List<(float, float, Pose)>(); for (float r = -7; r <= 7; r += .9f) L.Add((r, 4, P0)); var q = Post(80, 14, L.ToArray(), foes: [(0, 0)]); Ok(q.Shots == 0 && q.Max < .5f, $"左右都站着人：开 {q.Shots} 枪，走开 {q.Max:0.0} 米");
            }), ("burst", BurstT), ("slot", SlotT), ("same", SameT) };
        if (only.Any(x => all.All(t => t.n != x))) { Console.WriteLine("squadtest lane [" + string.Join(" ", all.Select(t => t.n)) + "]"); return 1; } foreach (var t in all) if (only.Length == 0 || only.Contains(t.n)) t.a(); Console.WriteLine($"射界失败 {_laneBad} 项"); return _laneBad == 0 ? 0 : 1;
    }
    // 边跑边打：半自动、自动的打，拉栓的不打
    static void RunShot()
    {
        foreach (var (a, foe, key, fires) in new[] { ("xu_rif", "xd_rif", "gar", true), ("va_rif", "vr_rif", "m16", true), ("vr_rif", "va_rif", "akm", true), ("xr_smg", "xd_rif", "pps", true), ("xd_rif", "xu_rif", "kar", false), ("xr_rif", "xd_rif", "mn", false) })
        {
            var b = New(Two(a, foe, 110, 7)); var u = b.Units[0]; var M = b.M; b.Units[1].Will = false; b.Units[1].Morale = u.Morale = u.MoraleMax = b.Units[1].MoraleMax = 900; for (int k = 0; k < 20; k++) { b.Step(); b.Events.Clear(); } b.Cmd(u, Order.Move(u.X, u.Z - 95, true)); int n = 0; double t = 0; var who = new HashSet<int>(); var same = new Dictionary<int, int>(); float z0 = u.Z, t0 = b.T, z1 = z0;
            while (b.T < t0 + 24) { b.Step(); for (int i = u.O; i < u.O + u.N0; i++) if (M.Alive[i] == 1 && M.V[i] > 3 && b.Ph.Weapons[M.Arm[i]].Key.Split('.')[0] == key) t += C.DT; foreach (var e in b.Events) if (e.T == EvT.Shot && e.A == 0 && M.V[e.B] > 3 && b.Ph.Weapons[M.Arm[e.B]].Key.Split('.')[0] == key) { n++; who.Add(e.B); same[b.Tick] = same.GetValueOrDefault(b.Tick) + 1; } b.Events.Clear(); z1 = u.Z; }
            float v = (z0 - z1) / 24; Ok(fires ? n / t * 60 > 6 && who.Count >= 6 && (same.Count == 0 || same.Values.Max() <= 3) : n == 0, $"{a} 跑着冲过去，{key}：每人每分钟 {n / Math.Max(.01, t) * 60:0.0} 枪，{who.Count} 个人打过，同一刻最多 {(same.Count > 0 ? same.Values.Max() : 0)} 个一起打；平均 {v:0.0} 米每秒");
        }
    }
    // 轻机枪打着打着，有人从枪口前头走过去
    static void BurstT()
    {
        var (x, z) = (Flat.x, Flat.z); int cut = 0, runs = 0, bad = 0, all = 0; for (uint k = 0; k < 12; k++)
        {
            var b = Lay(20 + k, true, ("wd_m08", 0, x, z, 1), ("wb_rif", 0, x + 9, z + 30, 1), ("wb_rif", 1, x, z - 60, 3)); var M = b.M; b.Units[1].Will = b.Units[2].Will = false; int i = b.Units[0].O, p = b.Units[1].O, e0 = b.Units[2].O; float go = -1; int per = 0, fired = 0; Pin(b, i, x, z);
            for (int t = 0; t < 30 * C.HZ; t++) { for (int q = 0; q < 3; q++) if (M.Alive[e0 + q] == 1) Pin(b, e0 + q, x + (q - 1) * .9f, z - 60); M.X[i] = M.Px[i] = x; M.Z[i] = M.Pz[i] = z; float px = go < 0 ? x + 9 : x + MathF.Max(0, .5f - (b.T - go) * 4); Pin(b, p, px, z - 6); if (go >= 0) M.Vx[p] = px > x ? -4 : 0; b.Step(); foreach (var s in b.Units[0].Out.Shots) if (s.Man == i && go >= 0) { fired++; if (b.T > go + .25f) bad++; } foreach (var e in b.Events) if (go < 0 && e.T == EvT.Shot && e.B == i) { go = b.T; per = (int)e.F; fired = 1; } b.Events.Clear(); if (go >= 0 && b.T > go + 1.5f) break; }
            if (go < 0) continue; runs++; all += per; if (fired < per) cut++;
        }
        Ok(runs >= 8 && cut >= runs - 1 && bad <= 1, $"点射打到一半有人走进来：{runs} 梭子里掐断 {cut} 梭子，人进来 .25 秒以后还打出 {bad} 颗（一梭子 {all / Math.Max(1, runs)} 颗）");
    }
    // 战壕里、窗口上的人让自己人挡住了也不爬出去
    static void SlotT()
    {
        int men = 0, left = 0, held = 0, rooms = 0; foreach (var m in Modern(3).Take(8))
        {
            var b0 = Skirmish.Map(m.Id); var land = new Battle(Two("wb_rif", "wd_rif", 60, 3, map: m.Id, x: 0)).L; var hs = land.D.Houses.Where(h => MathF.Abs(h.X) < 400 && MathF.Abs(h.Z) < 400 && Rooms.Livable(land, h.I)).Take(3).ToList(); foreach (var h in hs)
            {
                var b = New(Many(m.Id, 9, ("xu_rif", 0, h.X, h.Z, MathF.PI, h.I), ("xu_rif", 0, h.X, h.Z - 14, MathF.PI, -1), ("xd_rif", 1, h.X, h.Z - 90, 0, -1))); var u = b.Units[0]; var M = b.M; b.Units[1].Will = b.Units[2].Will = false; foreach (var q in b.Units) q.Morale = q.MoraleMax = 900; for (int t = 0; t < 40; t++) { b.Step(); b.Events.Clear(); } var at = new int[u.N0]; for (int k = 0; k < u.N0; k++) at[k] = M.In[u.O + k]; if (at.All(q => q < 0)) continue; rooms++;
                for (int t = 0; t < 20 * C.HZ; t++) { foreach (var q in b.Units) { q.Sup = 0; q.Shock = 0; } b.Step(); b.Events.Clear(); } for (int k = 0; k < u.N0; k++) if (at[k] >= 0 && M.Alive[u.O + k] == 1) { men++; if (M.In[u.O + k] != at[k]) left++; } held += ((SquadBrain)u.Brain).Lane.Held;
            }
        }
        Ok(rooms >= 3 && men > 10 && left == 0, $"守在屋里、门前站着自己人：{rooms} 栋 {men} 人，挡了 {held} 回，跑出去 {left} 个"); int trench = 0, outs = 0, side = 0, th = 0; foreach (var m in Modern(1).Take(24))
        {
            Battle b; try { b = New(Two("wb_rif", "wd_rif", 90, 3, map: m.Id, x: 0, z: 0)); } catch { continue; } var tr = b.L.D.Lines.Where(l => l.K is "t" or "c" or "d").FirstOrDefault(); var M = b.M; var u = b.Units[0]; float best = 0, bx = 0, bz = 0; for (float X = -300; X <= 300; X += 3) for (float Z = -300; Z <= 300; Z += 3) if (b.L.Deep(X, Z) is > 1.2f and < 2.4f && b.L.Deep(X, Z) > best) { best = b.L.Deep(X, Z); bx = X; bz = Z; } if (best < 1.2f) continue; b = New(Many(m.Id, 9, ("wb_rif", 0, bx, bz, MathF.PI, -1), ("wb_rif", 0, bx, bz - 9, MathF.PI, -1), ("wd_rif", 1, bx, bz - 80, 0, -1))); M = b.M; u = b.Units[0]; b.Units[1].Will = b.Units[2].Will = false; foreach (var q in b.Units) q.Morale = q.MoraleMax = 900; for (int t = 0; t < 40; t++) { b.Step(); b.Events.Clear(); } var deep = Enumerable.Range(u.O, u.N0).Where(i => M.Deep[i] > .9f).ToList(); if (deep.Count < 3) continue; trench++;
            for (int t = 0; t < 25 * C.HZ; t++) { foreach (var q in b.Units) { q.Sup = 0; q.Shock = 0; } b.Units[1].Sup = 0; b.Step(); b.Events.Clear(); foreach (int i in deep) if (M.Alive[i] == 1 && M.Deep[i] < .5f) { outs++; } } side += ((SquadBrain)u.Brain).Lane.Side; th += ((SquadBrain)u.Brain).Lane.Held;
        }
        Ok(trench >= 3 && outs == 0, $"守在战壕里、壕前站着自己人：{trench} 处，挡了 {th} 回，沿着壕换位子 {side} 回，爬出去 {outs} 人刻");
    }
    // 单线程和多线程一模一样
    static void SameT()
    {
        foreach (var (a, e) in new[] { ("xu_rif", "xd_rif"), ("va_rif", "vr_rif") }) { ulong[] h = new ulong[2]; int side = 0, held = 0; for (int k = 0; k < 2; k++) { var (x, z) = (Flat.x, Flat.z); var L = new List<(string, int, float, float, int)>(); for (int i = 0; i < 10; i++) { L.Add((a, 0, x - 60 + i % 5 * 24, z + 40 + i / 5 * 14, 0)); L.Add((e, 1, x - 60 + i % 5 * 24, z - 40 - i / 5 * 14, 0)); } var b = Lay(77, k == 0, L.ToArray()); foreach (var u in b.Units) { u.Morale = u.MoraleMax = 85; ((SquadBrain)u.Brain).Mode = 0; if (u.Id % 3 == 0) b.Cmd(u, Order.Attack(b.Units.First(q => q.Fac != u.Fac).Id, u.Id % 2 == 0, true)); } for (int t = 0; t < 60 * C.HZ; t++) { b.Step(); b.Events.Clear(); } h[k] = Sum(b); if (k == 0) foreach (var u in b.Units) { side += ((SquadBrain)u.Brain).Lane.Side; held += ((SquadBrain)u.Brain).Lane.Held; } } Ok(h[0] == h[1] && held > 50, $"{a} 对 {e} 各十个班打一分钟，单线程 {h[0]:X} 多线程 {h[1]:X}，挡了 {held} 回，挪步 {side} 回"); }
    }
}
