using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 电脑指挥官的测试
//   aitest odds                         各年代两两相遇，开局时怎么估双方火力、选哪种打法（_dash、_mow 的门槛就照这张表定）
//   aitest era   [era=] [seed=1]        18 个年代同代 1 对 1
//   aitest mixed [n=44] [from=0]        隔着年代的 1 对 1
//   aitest team  [n=]                   2 对 2、4 对 4、8 家混战、3 家混战
//   aitest hold  [n=]                   攻守，看攻方到不到得了据点、守方守不守得住
//   aitest skill                        难对易
//   aitest det                          单线程和多线程、重复跑，结果逐位一致
//   aitest orders [case=] [s=180] [seed=1] [funds=3000] [log=1]   用真实部队逐方查发令、敌我和命令冲突
//   aitest full [case=mixed] [seed=1] [funds=0]   真实部队打到结算，0 用游戏默认军费，case=all 跑全组
//   aitest tactics                      用真实部队查打法选择、攻院和炮组移防
//   aitest say                          参谋（Advice）给的话对不对
//   aitest one a=fr:nap b=gb:nap [rule=hold] [map=] [log=1]   打一场，逐分钟看两边在想什么
// 队伍的脑子默认用这个文件里的木偶（整块走路、按 Lore 的火力表换人、会溃散），real=1 用各模块登记的真脑子
public static partial class AiTest
{
    static readonly object _lk = new(); static int _bad; static bool _real;
    static void Ok(bool ok, string s) { lock (_lk) { Console.WriteLine((ok ? "  通过 " : "  不对 ") + s); if (!ok) _bad++; } }

    public static int Run(string[] a)
    {
        var o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); string G(string k, string d) => o.GetValueOrDefault(k, d); int I(string k, int d) => int.Parse(G(k, d.ToString()));
        _real = a.FirstOrDefault() is "orders" or "full" or "tactics" || G("real", "0") == "1"; Registry.Init(); if (!_real) Battle.Brains.Insert(0, (b, u) => new Bot(b, u));
        var sw = Stopwatch.StartNew();
        switch (a.Length > 0 ? a[0] : "")
        {
            case "odds": OddsTable(I("s", 60)); break; case "ways": Ways(I("from", 0), I("n", 20)); break; case "era": Eras(G("era", ""), (uint)I("seed", 1)); break; case "mixed": Mixed(I("from", 0), I("n", 44)); break; case "team": Teams(I("from", 0), I("n", 9)); break; case "hold": Holds(I("from", 0), I("n", 16)); break; case "skill": Skills(I("n", 12), G("k1", "1.35"), G("k2", ".55"), G("e", "nap,ww,rr,w2,gp,c8,syw,hm")); break; case "det": Det(); break; case "say": Say(); break;
            case "one": { var r = Play(Opt(G("map", ""), G("rule", "meet") == "hold" ? Rule.Hold : Rule.Meet, I("min", 20), (uint)I("seed", 1), G("a", "fr:nap"), G("b", "gb:nap")), G("log", "0") == "1", true, 0, I("who", -1), I("t0", 0)); Console.WriteLine(r.Line()); break; }
            case "orders": Orders(G("case", ""), I("s", 180), (uint)I("seed", 1), I("funds", 3000), I("log", 0) == 1); break;
            case "full": Orders(G("case", "mixed"), 0, (uint)I("seed", 1), I("funds", 0), I("log", 0) == 1, true); break;
            case "tactics": Tactics(); break;
            default: Console.WriteLine("aitest odds|era|mixed|team|hold|skill|det|say|one|orders|full|tactics"); return 1;
        }
        Console.WriteLine($"用时 {sw.Elapsed.TotalSeconds:f1} 秒，{(_bad == 0 ? "全部通过" : _bad + " 项不对")}"); return _bad == 0 ? 0 : 1;
    }

    // ---------- 开局 ----------
    static readonly string[] MapKeys = [.. Skirmish.Maps.Select(m => m.File)];
    static string MapFor(int k, bool modern) { var l = Skirmish.Maps.Where(m => m.Ww == modern).ToArray(); if (l.Length == 0) l = Skirmish.Maps; return l[k % l.Length].File; }
    // 每方写成 国家:年代[/队][@难度]
    static Skirmish.Options Opt(string map, Rule rule, int min, uint seed, params string[] sides)
    {
        var o = new Skirmish.Options { Seed = seed, Rule = rule, Minutes = min }; bool mod = false; foreach (var s0 in sides) { var s = s0; float sk = 1; int at = s.IndexOf('@'); if (at > 0) { sk = float.Parse(s[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture); s = s[..at]; } int team = -1, sl = s.IndexOf('/'); if (sl > 0) { team = int.Parse(s[(sl + 1)..]); s = s[..sl]; } var p = s.Split(':'); mod |= GameDb.Get.Era[p[1]].Modern; o.Sides.Add(new Skirmish.Side { Nation = p[0], Era = p[1], Team = team, Skill = sk, Funds = Skirmish.DefaultFunds(sides.Length), Attacker = rule == Rule.Hold && (team < 0 ? o.Sides.Count == 0 : team == 0) }); }
        o.Map = map != "" ? Skirmish.Map(map) : Skirmish.Map(MapFor((int)seed, mod)); return o;
    }
    static string Duo(string era, bool swap = false) { var (x, y) = Skirmish.DefaultPair(era); return (swap ? y : x) + ":" + era; }

    // ---------- 打一场 ----------
    sealed class Res
    {
        public string Name, Why; public float T, First = -1, Quiet; public int Win = -1, Units, Def = -1; public float[] Loss; public float PerMin, Flips; public double Ms, MsMax, Bytes; public ulong Hash; public int Orders; public string[] Side; public float Reached = -1;
        public string Line() => $"{Name}：{T:f0} 秒，{(Win < 0 ? "平" : Side[Win] + " 赢")}（{Why}），损失 {string.Join(" / ", Loss.Select(l => $"{l * 100:f0}%"))}，{First:f0} 秒接上火，最长 {Quiet:f0} 秒没动静，每队每分钟 {PerMin:f1} 道命令，来回变 {Flips:f2}，指挥官每秒 {Ms:f2} 毫秒（最多 {MsMax:f1}）、{Bytes / 1024:f0} KB";
    }
    // 命令来回变：十二秒内掉头去相反的方向，或者两个目标换来换去，又没挨打、跟前也没有敌人。每秒看一次
    struct Eye
    {
        public int Flips; bool _started; float _x, _z, _t, _ta; int _a, _b; public void Look(Battle b, Unit u)
        {
            if (!_started) { _started = true; _a = _b = -1; _t = _ta = -99; } // 目标 0 是合法编队，不能把初次命令当成折返
            float t = b.T; if (t - u.LastHit < 15 || u.Near.Count > 0 && u.Near[0].D < 130) { _t = _ta = -99; _a = _b = -1; return; } var o = u.Order; if (o.T == Ord.Move && (MathF.Abs(o.X - _x) > 1 || MathF.Abs(o.Z - _z) > 1)) { float ax = _x - u.X, az = _z - u.Z, bx = o.X - u.X, bz = o.Z - u.Z; if (t - _t < 12 && M0.Hyp(ax, az) > 20 && M0.Hyp(bx, bz) > 20 && MathF.Abs(M0.Wrap(MathF.Atan2(ax, az) - MathF.Atan2(bx, bz))) > 1.8f) Flips++; _x = o.X; _z = o.Z; _t = t; }
            if (o.T == Ord.Attack && o.Target != _a) { if (o.Target == _b && t - _ta < 14) Flips++; _b = _a; _a = o.Target; _ta = t; }
        }
    }
    static Battle Match(Skirmish.Options o, bool serial)
    {
        var b = new Battle(Skirmish.Build(o)) { Serial = serial };
        if (!_real)
        {
            // 木偶自带简化的车体和上下车逻辑，不能把它的空车壳交给实车模块。
            b.Carriers.Clear();
            b.Hulls.Clear();
            b.Hulls.Add(new Tin(b));
        }
        return b;
    }
    static Res Play(Skirmish.Options o, bool log = false, bool serial = true, int naive = 0, int who = -1, int t0 = 0)
    {
        var b = Match(o, serial); var r = new Res { Name = string.Join(" 对 ", o.Sides.Select(s => $"{s.Nation}:{s.Era}{(s.Team >= 0 ? "/" + s.Team : "")}")) + " " + o.Map.File + (o.Rule == Rule.Hold ? " 攻守" : ""), Side = [.. o.Sides.Select(s => s.Nation + ":" + s.Era)], Units = b.Units.Count, Def = b.DefTeam };
        for (int f = 0; f < b.Fac.Count && naive > 0; f++) if ((naive >> f & 1) != 0 && b.Fac[f].Cmd is Chief q0) q0.Naive = true; var eye = new Eye[b.Units.Count]; int lost = 0; float near = 1e9f, still = 0, up = 0; int max = (int)((o.Minutes * 60 + 5) * C.HZ); double ms = 0; var C0 = b.Fac.Select(f => f.Cmd as Chief).ToArray(); double[] was = new double[C0.Length]; for (int i = 0; i < max && !b.Over; i++)
        {
            b.Step(); b.Events.Clear(); if (b.Tick % C.HZ != 0) continue; int l = 0; double s = 0; foreach (var f in b.Fac) l += f.Lost; for (int k = 0; k < C0.Length; k++) if (C0[k] != null) s += C0[k].Spent - was[k] is var q && (was[k] = C0[k].Spent) > 0 ? q : 0; ms += s; r.MsMax = Math.Max(r.MsMax, b.T > 3 ? s : 0); foreach (var u in b.Units) if (u.Fights) { up++; eye[u.Id].Look(b, u); }
            float gap = 1e9f; foreach (var u in b.Units) if (u.Fights && u.Cls != Cls.Air) foreach (var e in b.Units) if (e.Fights && e.Cls != Cls.Air && b.Foe(u, e)) gap = MathF.Min(gap, M0.Hyp(u.X - e.X, u.Z - e.Z)); if (l != lost) near = gap; else if (gap < near - 15) { near = gap; still = b.T; } if (l != lost) { if (r.First < 0) r.First = b.T; lost = l; still = b.T; } else if (r.First >= 0) r.Quiet = MathF.Max(r.Quiet, b.T - still); if (b.DefTeam >= 0 && b.Goals.Count > 0 && r.Reached < 0) foreach (var u in b.Units) if (u.Fights && b.Fac[u.Fac].Team != b.DefTeam && M0.Hyp(u.X - b.Goals[0].X, u.Z - b.Goals[0].Z) < b.Goals[0].R + 20) { r.Reached = b.T; break; }
            if (who >= 0 && b.T >= t0 && b.Tick % (C.HZ * 10) == 0) { Console.WriteLine($"{b.T:f0} 秒"); foreach (var u in b.Fac[who].Units) if (u.State != UState.Gone) Console.WriteLine($"   {u.Id} {u.K.Id} {u.N}/{u.N0} ({u.X:f0},{u.Z:f0}) {u.State} {u.Order.T}{(u.Charge ? "冲" : "")} 去 ({u.Order.X:f0},{u.Order.Z:f0}) 靶 {u.Order.Target} 房 {u.Order.House} 士气 {u.Morale:f0} 压 {u.Sup:f0} 累 {u.Fat:f1} 速 {u.Speed:f1} 掩 {u.Cover:f1} 队形 {u.Form} 最近 {(u.Near.Count > 0 ? u.Near[0].D : -1):f0}"); }
            if (log && b.Tick % (C.HZ * 20) == 0) { Console.WriteLine($"{b.T,5:f0} 秒"); foreach (var f in b.Fac) Console.WriteLine($"      {f.Name} 剩 {f.Str * 100:f0}% 杀 {f.Kills}  {(f.Cmd as Chief)?.Mood} 估 {(f.Cmd as Chief)?.Odds}  命令：{string.Join(" ", f.Units.Where(u => u.Fights).GroupBy(u => u.Order.T + (u.Charge ? "冲" : "")).Select(g => g.Key + g.Count()))} 中心 {f.Units.Where(u => u.Fights).Select(u => u.X).DefaultIfEmpty().Average():f0},{f.Units.Where(u => u.Fights).Select(u => u.Z).DefaultIfEmpty().Average():f0} 溃 {f.Units.Count(u => u.State == UState.Rout)}"); }
        }
        r.T = b.T; r.Win = b.Winner; r.Why = b.Over ? b.Why : "没分出胜负"; r.Loss = [.. b.Fac.Select(f => 1 - f.Str)]; r.Orders = C0.Sum(c => c?.Sent ?? 0); r.PerMin = r.Orders / MathF.Max(1, up / 60); r.Flips = eye.Sum(e => e.Flips) / MathF.Max(1, up / 60); r.Ms = ms / Math.Max(1, b.T); r.Bytes = C0.Sum(c => c?.Garbage ?? 0) / Math.Max(1, b.T);
        ulong h = 14695981039346656037; void H(float v) { h = (h ^ BitConverter.SingleToUInt32Bits(v)) * 1099511628211; } foreach (var u in b.Units) { H(u.X); H(u.Z); H(u.N); H(u.Morale); H((int)u.State); H((int)u.Order.T); H(u.Order.X); } r.Hash = h ^ (ulong)r.Orders; return r;
    }
    static Res[] All(IReadOnlyList<Skirmish.Options> l) { var r = new Res[l.Count]; Parallel.For(0, l.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { try { r[i] = Play(l[i]); lock (_lk) Console.WriteLine("  " + r[i].Line()); } catch (Exception e) { lock (_lk) { _bad++; Console.WriteLine($"  出错 {string.Join(" 对 ", l[i].Sides.Select(s => s.Nation + ":" + s.Era))} {l[i].Map.File}：{e}"); } } }); return [.. r.Where(x => x != null)]; }
    static float Med(IEnumerable<float> v) { var l = v.OrderBy(x => x).ToArray(); return l.Length == 0 ? 0 : l[l.Length / 2]; }
    static void Sum(string n, Res[] R, float limit, float msMax)
    {
        int time = R.Count(r => r.T >= limit - 1); Console.WriteLine($"  —— {n} {R.Length} 场：中位 {Med(R.Select(r => r.T)):f0} 秒（{R.Min(r => r.T):f0}–{R.Max(r => r.T):f0}），打满时间 {time} 场，命令每队每分钟 {R.Average(r => r.PerMin):f1}，来回变 {R.Average(r => r.Flips):f2}，指挥官每秒 {R.Average(r => r.Ms):f2} 毫秒（最多 {R.Max(r => r.Ms):f2}）");
        Ok(time <= R.Length * .2f, $"{n}：打满时间的不超过两成（{time}/{R.Length}）"); Ok(R.All(r => r.First >= 0 && r.First < 330), $"{n}：都接上了火，最晚 {R.Max(r => r.First < 0 ? 9999 : r.First):f0} 秒"); Ok(R.All(r => r.Quiet < 170), $"{n}：没有长时间干站着，最长 {R.Max(r => r.Quiet):f0} 秒没人倒下"); Ok(R.Average(r => r.PerMin) < 9 && R.All(r => r.PerMin < 16), $"{n}：命令不多，每队每分钟平均 {R.Average(r => r.PerMin):f1}，最多 {R.Max(r => r.PerMin):f1}"); Ok(R.Average(r => r.Flips) < .35f, $"{n}：不来回变主意，每队每分钟 {R.Average(r => r.Flips):f2} 次"); Ok(R.All(r => r.Ms < msMax), $"{n}：指挥官每秒最多 {R.Max(r => r.Ms):f2} 毫秒（要在 {msMax} 以内）");
    }

    // ---------- 各项测试 ----------
    static void Eras(string only, uint seed) { var l = Skirmish.Eras.Where(e => only == "" || only.Split(',').Contains(e.Key)).Select((e, i) => Opt("", Rule.Meet, 20, seed + (uint)i, Duo(e.Key), Duo(e.Key, true))).ToList(); var R = All(l); Sum("同代 1 对 1", R, 1200, 6); }
    static (string a, string b) Pair(int i) { var E = Skirmish.Eras; int n = E.Length, x = i * 7 % n, y = (x + 1 + i * 5 % (n - 1)) % n; if (i % 3 == 0 && !E[x].Modern == !E[y].Modern) y = n - 1 - i / 3 % 4; if (x == y) y = (y + 9) % n; var A = Skirmish.Nations(E[x].Key).ToArray(); var B = Skirmish.Nations(E[y].Key).ToArray(); return (A[i % A.Length].Key + ":" + E[x].Key, B[i * 3 % B.Length].Key + ":" + E[y].Key); }
    static void Mixed(int from, int n) { var l = new List<Skirmish.Options>(); for (int i = from; i < from + n; i++) { var (x, y) = Pair(i); l.Add(Opt(MapKeys[i * 5 % MapKeys.Length], Rule.Meet, 20, (uint)(100 + i), x, y)); } Sum("隔代 1 对 1", All(l), 1200, 6); }
    static void Teams(int from, int n)
    {
        string[][] T = [["fr:nap/1", "gb:nap/2", "xb:w2/1", "xd:w2/2"], ["ro:rr/1", "xd:w2/2", "eg:bz/1", "za:c8/2"], ["fr:nap/1", "ro:rr/2", "gb:nap/1", "eg:bz/2"], [.. Enumerable.Range(0, 8).Select(i => Duo(Skirmish.Eras[i * 2 + 1].Key, i % 2 == 1) + "/" + i % 2)], [.. Enumerable.Range(0, 8).Select(i => Duo(Skirmish.Eras[(i * 5 + 2) % 18].Key, i % 2 == 0) + "/" + i / 4)], [.. Enumerable.Range(0, 8).Select(i => Duo(Skirmish.Eras[i * 2].Key, i % 2 == 1))], [.. Enumerable.Range(0, 8).Select(i => Duo(Skirmish.Eras[(i * 7 + 3) % 18].Key))], ["ro:rr", "fr:nap", "xd:w2"], [.. Enumerable.Range(0, 8).Select(i => Duo("nap", i % 2 == 1))]];
        var R = All([.. T.Skip(from).Take(n).Select((s, i) => Opt("", Rule.Meet, 25, (uint)(40 + from + i), s))]); Sum("几家和几队", R, 1500, 20);
    }
    static void Holds(int from, int n)
    {
        var l = new List<Skirmish.Options>(); for (int i = from; i < from + n; i++) { string x, y; if (i % 2 == 0) { var e = Skirmish.Eras[i * 5 % 18].Key; x = Duo(e); y = Duo(e, true); } else (x, y) = Pair(i + 3); l.Add(Opt("", Rule.Hold, 20, (uint)(200 + i), x, y)); }
        var R = All(l); int far = R.Count(r => r.Reached < 0 && !(r.Win >= 0 && r.Win == 0)), won = R.Count(r => r.Win == 0); Console.WriteLine($"  攻方赢 {won}/{R.Length}；到了据点的 {R.Count(r => r.Reached >= 0)}，中位 {Med(R.Where(r => r.Reached >= 0).Select(r => r.Reached)):f0} 秒"); Ok(far <= R.Length * .35f, $"攻守：攻方没走到据点也没打赢的 {far}/{R.Length}"); Ok(R.All(r => r.Quiet < 260), $"攻守：最长 {R.Max(r => r.Quiet):f0} 秒没动静"); Ok(R.All(r => r.Ms < 6), $"攻守：指挥官每秒最多 {R.Max(r => r.Ms):f2} 毫秒");
    }
    // 隔代的打法有没有用：同一场仗打四遍，古代一方摸近齐冲或者照老办法，近现代一方远远地打或者照老办法，比两边的损失
    static void Ways(int from, int n)
    {
        string[] O = ["ro:rr", "gk:gp", "eg:bz", "nm:em", "en:lm", "sw:tyw", "fr:nap", "mo:hm"], N = ["xd:w2", "wb:ww", "za:c8", "vn:c6"], S = ["古摸近 今远打", "古老法 今远打", "古摸近 今老法", "古老法 今老法"]; var R = new Res[n * 4]; Parallel.For(0, n * 4, new ParallelOptions { MaxDegreeOfParallelism = 4 }, q => { int k = q / 4 + from; R[q] = Play(Opt(MapKeys[k * 7 % MapKeys.Length], Rule.Meet, 20, (uint)(500 + k), O[k % O.Length], N[(k / O.Length + k) % N.Length]), false, true, q % 4); });
        for (int i = 0; i < n; i++) Console.WriteLine($"  {R[i * 4].Name}：古 / 今损失 " + string.Join("，", Enumerable.Range(0, 4).Select(w => { var r = R[i * 4 + w]; return $"{r.Loss[0] * 100:f0}/{r.Loss[1] * 100:f0} {r.T:f0} 秒{(r.Win == 0 ? " 古赢" : "")}"; })));
        float[] m = new float[4]; for (int w = 0; w < 4; w++) { var l = Enumerable.Range(0, n).Select(i => R[i * 4 + w]).ToArray(); m[w] = l.Average(r => r.Loss[1]); Console.WriteLine($"  {S[w]}：古代损失 {l.Average(r => r.Loss[0]) * 100:f0}%，近现代损失 {m[w] * 100:f0}%，古代赢 {l.Count(r => r.Win == 0)}/{n}"); } Ok(m[0] > m[1] - .02f && m[2] > m[3] - .02f, "摸近再冲不比排着队走过去差"); Ok(m[0] < m[2] + .02f && m[1] < m[3] + .02f, "远远地打不比凑上去差");
    }
    // 难度：同一张图、同样的两支军队，难易对调着打两遍，地形和兵种的便宜就抵消了
    static void Skills(int n, string k1, string k2, string eras)
    {
        string[] E = eras.Split(','), K = ["@" + k1, "@" + k2]; var R = new Res[n * 2]; Parallel.For(0, n * 2, new ParallelOptions { MaxDegreeOfParallelism = 4 }, q => { string e = E[q / 2 % E.Length]; int w = q % 2; R[q] = Play(Opt("", Rule.Meet, 20, (uint)(300 + q / 2), Duo(e) + K[w], Duo(e, true) + K[1 - w])); });
        float d = 0; int win = 0, lose = 0; for (int q = 0; q < n * 2; q++) { int h = q % 2; d += (R[q].Loss[1 - h] - R[q].Loss[h]) / (n * 2); if (R[q].Win == h) win++; else if (R[q].Win >= 0) lose++; } for (int e = 0; e < E.Length && e < n; e++) { float x = 0; int c = 0; for (int q = 0; q < n * 2; q++) if (q / 2 % E.Length == e) { x += R[q].Loss[1 - q % 2] - R[q].Loss[q % 2]; c++; } Console.Write($"  {E[e]} {x / c * 100:+0;-0}%"); }
        Console.WriteLine($"\n  困难对容易 {n * 2} 场：困难赢 {win}、输 {lose}，困难的平均少丢 {d * 100:f0}%"); Ok(win > lose && d > .04f, "困难的电脑打得更好");
    }
    static void Det() { foreach (var s in new[] { new[] { "fr:nap", "gb:nap" }, ["ro:rr", "xd:w2"], ["fr:nap/1", "xb:w2/2", "eg:bz/2", "za:c8/1"] }) { var o = Opt("", Rule.Meet, 5, 77, s); var x = Play(o); var y = Play(o, false, false); var z = Play(o); Ok(x.Hash == y.Hash && x.Hash == z.Hash, $"{x.Name}：打 5 分钟，单线程、多线程、再来一次，结果一样（{x.Hash:x16} {y.Hash:x16} {z.Hash:x16}，{x.Orders} 道命令）"); } }
    static void OddsTable(int sec)
    {
        var E = Skirmish.Eras; Console.WriteLine($"开打 {sec} 秒时横行军队的估计：走过去丢几成 / 能打掉对面几成。D 摸近再齐冲，M 远远地打"); Console.WriteLine("        " + string.Join(" ", E.Select(e => $"{e.Key,10}"))); var S = new string[18, 18]; var Fl = new char[18, 18]; Parallel.For(0, 18, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { for (int j = i; j < 18; j++) { var b = Match(Opt(MapFor(1, E[i].Modern || E[j].Modern), Rule.Meet, 20, 5, Duo(E[i].Key), Duo(E[j].Key, true)), true); for (int k = 0; k < sec * C.HZ && !b.Over; k++) { b.Step(); b.Events.Clear(); } for (int f = 0; f < 2; f++) { var c = (Chief)b.Fac[f].Cmd; char m = c.Mood.Contains("摸近") || c.Mood.Contains("齐冲") ? 'D' : c.Mood.Contains("远远打") ? 'M' : ' '; int x = f == 0 ? i : j, y = f == 0 ? j : i; S[x, y] = $"{c.Odds.grim,4:f1}/{c.Odds.bite,4:f1}{m}"; Fl[x, y] = m; } } });
        for (int i = 0; i < 18; i++) Console.WriteLine($"{E[i].Key,5}   " + string.Join(" ", Enumerable.Range(0, 18).Select(j => $"{S[i, j],10}"))); bool same = true; for (int i = 0; i < 18; i++) same &= Fl[i, i] == ' '; Ok(same, "同代对打不会用隔代的打法");
    }
    static void Say()
    {
        var b = Match(Opt("", Rule.Meet, 20, 9, "fr:nap", "xd:w2"), true); for (int i = 0; i < 6000 && !b.Over; i++) { b.Step(); b.Events.Clear(); if (b.Units.Any(u => u.Fac == 0 && u.Cls == Cls.Inf && u.Fights && u.Near.Any(c => c.L && c.E.Cls == Cls.Veh))) break; } var l = new List<Tip>(); int n = 0; bool tank = false, order = true; foreach (var u in b.Units)
        {
            if (!u.Fights || u.Cls is Cls.Gen or Cls.Air) continue; Advice.For(b, u, l, 5); for (int i = 1; i < l.Count; i++) order &= l[i - 1].Odds <= l[i].Odds; if (l.Count == 0) continue; n++; if (n <= 8 || u.Cls == Cls.Veh && n < 30) Console.WriteLine($"  {b.Fac[u.Fac].Name} {u.Name}：" + string.Join("；", l.Select(t => $"{t.E.Name} {t.Odds} {t.Dist:f0} 米 给 {t.Give:f2} 挨 {t.Take:f2} {t.Say}"))); foreach (var e in b.Units) if (e.Cls == Cls.Veh && b.Foe(u, e) && u.Cls == Cls.Inf && !u.K.Modern && !e.Veh.Dead) tank |= Advice.On(b, u, e).Odds == Odds.Useless;
        }
        Ok(n > 5 && order, $"{n} 支队伍有建议，按合算程度排好"); Ok(tank || !b.Units.Any(u => u.Cls == Cls.Veh), "拿破仑步兵打坦克：说打不动"); var far = Advice.On(b, b.Units.First(u => u.Fac == 0 && u.Cls == Cls.Inf), b.Units.First(u => u.Fac == 1 && u.Cls != Cls.Air && u.Cls != Cls.Gen)); Ok(far.Say.Length > 0 && float.IsFinite(far.Give + far.Take), $"单问一个目标：{far.Say}");
    }

    // ---------- 铁皮车的壳：只按“这种弹能打穿几毫米”给个大概 ----------
    sealed class Tin(Battle b) : IHulls
    {
        public bool Ray(Vector3 a, Vector3 c, int skip, out HullHit h) { h = default; return false; } public void Hit(in HullHit h, ref Threat t, in Shot s, ref Rand r) => t.E = 0; public void Blast(Vector3 p, float w, float nFrag, int byUnit, byte byFac, ref Rand r) { } public void Burn(Vector3 p, float r, float kw, float dt, int byUnit, byte byFac, ref Rand rnd) { }
        public float Effect(AmmoDef a, Unit e, float d, float bearing)
        {
            if (e.Veh == null || e.Veh.Dead || !b.Db.Veh.TryGetValue(e.K.Vh ?? "", out var V)) return 0; int f = bearing < .8f ? 0 : 1; bool jet = a.Kind == Contact2.Jet; var ar = jet && V.Ah is { Length: > 1 } ? V.Ah : V.Arm; float arm = ar is { Length: > 1 } ? ar[f] : 10, pen, cal = a.DRef * 1000; if (a.Burst >= 0 && !jet && a.P0 <= 0) { float kg = MathF.Min(a.M, 20 * b.Ph.Bursts[a.Burst].W); pen = 9 + 2.6f * kg; } else { var t = Terminal.Of(a, jet ? a.V0 : a.V0 * MathF.Exp(-Drag.Kb(a) * .5f * d)); pen = t.Kind is Contact2.Rod or Contact2.Jet ? t.P : Terminal.Thick(t.E, t.Q, t.Dc, 1); }
            float p = Math.Clamp((pen / (1.03f * arm) - .82f) / .42f, 0, 1); return p * (cal >= 75 || jet ? .5f : cal >= 37 ? .4f : cal >= 18 ? .07f : .02f);
        }
    }

    // ---------- 木偶：整块走路、按火力表换人、会累会怕会溃散。只为了让指挥官有东西可指挥，伤亡是估的，不能拿来量平衡 ----------
    sealed class Bot(Battle b, Unit u) : Brain(b, u)
    {
        const float Eff = .22f; float[] _ox, _oz; List<Vector2> _way; int _wi, _load = -1; float _give, _take, _again, _busy = -99, _fear, _routs; bool _deep;
        NavC Nc => U.Cls == Cls.Veh ? B.Db.Veh[U.K.Vh].Whl ? NavC.Wheel : NavC.Tank : U.Big == BigK.Elephant ? NavC.Elephant : U.Big == BigK.Chariot ? NavC.Chariot : U.Horse ? NavC.Horse : U.Cls == Cls.Art && !U.K.Modern ? NavC.Gun : U.K.Modern ? NavC.Skirm : NavC.Foot; AirDef Ad => U.K.Ac != null ? B.Db.Air[U.K.Ac] : null;
        public override void Deploy()
        {
            Lay(U.Form); if (U.Cls == Cls.Veh) { var V = B.Db.Veh[U.K.Vh]; U.Veh = new VehRec { Key = U.K.Vh, X = U.X, Z = U.Z, Dir = U.Dir, Hw = V.Wid / 2, Hl = V.Len / 2, Hh = V.Hgt / 2 }; U.Hw = U.Hd = 3; }
            if (U.Cls == Cls.Air) { U.Air = new AirRec { Key = U.K.Ac }; if (Ad.Hel) U.Air.Planes.Add(new AirRec.Plane { X = U.X, Z = U.Z, Y = B.L.Y(U.X, U.Z) + 30 }); } if (U.Cls is Cls.Veh or Cls.Air) for (int i = U.O; i < U.O + U.N0; i++) B.M.Mnt[i] = Mount.Riding; Put();
        }
        void Lay(Form f)
        {
            U.Form = f; var (w, d) = Skirmish.SizeOf(new UnitSetup { Kind = U.Kind, Men = U.N0, Form = f }); U.Hw = MathF.Max(1, w); U.Hd = MathF.Max(1, d); int n = U.N0, nx = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(n * U.Hw / U.Hd)), 1, n), nz = (n + nx - 1) / nx; _ox ??= new float[n]; _oz ??= new float[n]; for (int i = 0; i < n; i++) { _ox[i] = nx < 2 ? 0 : (i % nx / (nx - 1f) * 2 - 1) * U.Hw; _oz[i] = nz < 2 ? 0 : (1 - i / nx / (nz - 1f) * 2) * U.Hd; } U.Files = nx; U.Ranks = nz;
        }
        void Put() { var M = B.M; float c = MathF.Cos(U.Dir), s = MathF.Sin(U.Dir); for (int i = 0; i < U.N0; i++) { int j = U.O + i; if (M.Alive[j] == 0) continue; M.X[j] = U.X + c * _ox[i] + s * _oz[i]; M.Z[j] = U.Z - s * _ox[i] + c * _oz[i]; M.Dir[j] = U.Dir; M.V[j] = U.Speed; } }
        void In(int h) { for (int i = U.O; i < U.O + U.N0; i++) B.M.In[i] = (short)h; _deep = h >= 0; if (h < 0) U.Cover = 0; }


        public override bool Cmd(in Order o0)
        {
            var o = o0; if (U.Cls == Cls.Air) return Sky(o); if (U.RideIn >= 0) { var v = B.Units[U.RideIn]; if (v.Cls == Cls.Air && M0.Hyp(v.X, v.Z) < 900 && v.Speed > 1) return false; Out(v); } switch (o.T)
            {
                case Ord.Halt: case Ord.Hold: Stop(); return true; case Ord.Form: if (U.K.Modern || o.Form == Form.Square && U.K.NoSq || o.Form == Form.Skirm && U.K.Skirm == 0) return false; Lay(o.Form); Put(); return true;
                case Ord.Stance: U.Low = !U.Low; for (int i = U.O; i < U.O + U.N0; i++) B.M.SetPose(i, U.Low ? Pose.Prone : Pose.Stand, B.T); return true; case Ord.Bomb: if (!U.K.Lob || U.Still < 5) return false; U.Order = o; U.Charge = false; return true;
                case Ord.Load: { var v = B.Units[o.Target]; if (!v.Fights && v.Cls != Cls.Air || v.State != UState.Ok) return false; if (M0.Hyp(v.X - U.X, v.Z - U.Z) < 25) { Ride(v); return true; } _load = v.Id; U.Order = o; Way(v.X, v.Z); return true; }
                case Ord.Unload: if (U.Riders is not { Count: > 0 }) return false; Drop(); Stop(); return true;
                case Ord.Attack: { var e = B.Units[o.Target]; if (!e.Fights || !B.Foe(U, e) || !Lore.Of(B).Hurts(U, e)) return false; if (U.Low) return false; U.Order = o; U.Charge = o.Charge; U.Run = o.Run; _again = 0; return true; }
                case Ord.Garrison: if (o.Fort < 0) return false; goto case Ord.Move; case Ord.Move: if (U.Low || U.Veh?.Immobile == true) return false; if (_deep) In(-1); U.Order = o; U.Charge = false; U.Run = o.Run; if (U.Form == Form.Garrison) Lay(Form.Line); Way(o.X, o.Z); return true; default: return false;
            }
        }
        void Stop() { _way = null; _load = -1; U.Order = Order.Of(Ord.Hold); U.Charge = U.Run = false; } void Way(float x, float z) { _way = B.Nav.Path(Nc, U.X, U.Z, x, z); _wi = 0; }
        void Ride(Unit v) { Stop(); U.RideIn = v.Id; (v.Riders ??= []).Add(U.Id); for (int i = U.O; i < U.O + U.N0; i++) B.M.Mnt[i] = Mount.Riding; } void Out(Unit v) { v.Riders.Remove(U.Id); U.RideIn = -1; for (int i = U.O; i < U.O + U.N0; i++) B.M.Mnt[i] = Mount.Foot; float a = v.Dir + C.PI + U.Id % 3 * .7f - .7f, x = v.X + MathF.Sin(a) * 9, z = v.Z + MathF.Cos(a) * 9; B.Nav.Snap(NavC.Foot, ref x, ref z); U.X = x; U.Z = z; Put(); }
        void Drop() { while (U.Riders is { Count: > 0 } r) ((Bot)B.Units[r[^1]].Brain).Out(U); }

        // 直升机飞过去、悬停、降落；固定翼叫一次来一趟，二十秒后炸弹落地，再过一分钟才能再来
        bool Sky(in Order o)
        {
            if (B.T < _busy) return false; if (Ad.Hel) { if (o.T is not (Ord.Move or Ord.Attack or Ord.Land or Ord.Pick) || o.T == Ord.Pick && B.Units[o.Target].Brain is not Bot) return false; U.Order = o; return true; } if (o.T is not (Ord.Attack or Ord.Call or Ord.Cap)) return false; U.Order = o; _busy = B.T + 80; _again = B.T + 20; return true;
        }
        void Air()
        {
            U.N = U.N0; if (!Ad.Hel) { if (U.Order.T == Ord.Attack && _again > 0 && B.T > _again) { _again = 0; var e = B.Units[U.Order.Target]; if (e.Fights) Deal(e, e.Veh != null ? .25f : MathF.Min(9, e.N * .16f) * (1 - .6f * e.Cover), Cause.Blast); U.Order = Order.Of(Ord.Hold); } return; }
            var p = U.Air.Planes[0]; float gx = U.X, gz = U.Z; if (U.Order.T is Ord.Attack or Ord.Pick) { var e = B.Units[U.Order.Target]; if (!e.Fights) { U.Order = Order.Of(Ord.Hold); return; } float d = M0.Hyp(e.X - U.X, e.Z - U.Z); if (U.Order.T == Ord.Pick) { gx = e.X; gz = e.Z; if (d < 15) { ((Bot)e.Brain).Ride(U); U.Order = Order.Of(Ord.Hold); } } else if (d > 320) { gx = e.X; gz = e.Z; } else if (B.Tick % 20 == 0) Deal(e, e.Veh != null ? .012f : .35f * (1 - .6f * e.Cover), Cause.Bullet); } else if (U.Order.T is Ord.Move or Ord.Land) { gx = U.Order.X; gz = U.Order.Z; }
            float l = M0.Hyp(gx - U.X, gz - U.Z); U.Speed = l > 3 ? 32 : 0; if (l > 3) { float s = MathF.Min(l, 32 * C.DT); U.Dir = MathF.Atan2(gx - U.X, gz - U.Z); U.X += (gx - U.X) / l * s; U.Z += (gz - U.Z) / l * s; } else if (U.Order.T is Ord.Move or Ord.Land) { if (U.Order.T == Ord.Land && U.Order.V == 1) Drop(); U.Order = Order.Of(Ord.Hold); } p.X = U.X; p.Z = U.Z; p.Y = B.L.Y(U.X, U.Z) + (U.Order.T == Ord.Land && l < 60 ? l * .5f : 30);
            if (B.Tick % 20 == 0) foreach (var e in B.Units) if (e.Fights && B.Foe(U, e) && (e.K.Aam || e.K.Aag || e.K.Mg) && M0.Hyp(e.X - U.X, e.Z - U.Z) < 600 && B.Rng(U.Id, Use.Ai, e.Id).P(e.K.Mg ? .002f : .012f)) { Drop(); U.State = UState.Gone; p.Dead = p.Gone = true; return; }
        }

        public override void Think()
        {
            if (U.Cls == Cls.Air) { Air(); return; } if (U.RideIn >= 0) { var v = B.Units[U.RideIn]; if (v.State == UState.Gone) { Out(v); return; } U.X = v.X; U.Z = v.Z; U.Speed = v.Speed; return; } float t = B.T; if (U.N < 1) return; bool sec = (B.Tick + U.Id * 7) % C.HZ == 0;
            if (U.State == UState.Rout) { Flee(sec); return; } if (U.Morale < 14 && U.Cls != Cls.Veh) { U.State = UState.Rout; U.RoutT = t; U.Charge = false; U.Order = Order.Of(Ord.Hold); if (_deep) In(-1); _way = null; _routs++; Lay(U.K.Modern ? Form.Loose : U.Form == Form.Battery ? Form.Battery : Form.Column); return; }
            Unit tg = null; float td = 0; if (U.Order.T == Ord.Attack) { tg = B.Units[U.Order.Target]; if (!tg.Fights || B.Sight.Known(U.Fac, tg) > 20) { Stop(); tg = null; } else { td = M0.Hyp(tg.X - U.X, tg.Z - U.Z); float stand = U.Charge ? U.Hd * .5f + tg.Hd * .5f : Lore.Of(B).Reach(U.K, tg.K) * .75f; if (td < MathF.Max(3, stand)) _way = null; else if (t > _again) { _again = t + 2.5f; if (td < 40) { _way = [new(tg.X, tg.Z)]; _wi = 0; } else Way(tg.X, tg.Z); } } }
            if (_load >= 0) { var v = B.Units[_load]; if (v.State != UState.Ok || U.Order.T != Ord.Load) { _load = -1; if (U.Order.T == Ord.Load) Stop(); } else if (M0.Hyp(v.X - U.X, v.Z - U.Z) < 12) { Ride(v); return; } else if (sec) Way(v.X, v.Z); }
            bool fixedNow = U.Engaged > 0 || U.K.Modern && U.Sup > 75; float sp = fixedNow ? 0 : Pace(); Go(sp); if (U.Order.T is Ord.Move or Ord.Garrison && _way == null) Arrive(); if (sec) Second(tg, td);
        }
        float Pace() { bool r = U.Run || U.Charge; if (U.Cls == Cls.Veh) return MathF.Min(9, B.Db.Veh[U.K.Vh].V); float k = U.K.Spd > 0 ? U.K.Spd : 1, v = U.Big == BigK.Elephant ? r ? 3.6f : 1.4f : U.Horse || U.Big == BigK.Chariot ? r ? U.Charge ? 7.5f : 5 : 2.4f : U.Cls == Cls.Art ? U.K.Modern ? .9f : 1.1f : U.K.Modern ? r ? 3.2f : 1.7f : r ? 2.4f : 1.25f; return v * k * (1 - .35f * U.Fat); }
        void Go(float sp)
        {
            float want = float.IsFinite(U.Want) ? U.Want : U.Dir; bool mv = _way != null && sp > 0; if (mv) { var p = _way[_wi]; float dx = p.X - U.X, dz = p.Y - U.Z, l = M0.Hyp(dx, dz); while (l < 1.5f && ++_wi < _way.Count) { p = _way[_wi]; dx = p.X - U.X; dz = p.Y - U.Z; l = M0.Hyp(dx, dz); } if (_wi >= _way.Count) { _way = null; mv = false; } else { want = MathF.Atan2(dx, dz); float c = Math.Clamp(B.Nav.Cost(Nc, U.X, U.Z), 1, 3.5f), off = MathF.Abs(M0.Wrap(want - U.Dir)), s = MathF.Min(l, sp / c * C.DT * (off > .9f ? .25f : 1)); U.X += dx / l * s; U.Z += dz / l * s; U.Speed = s / C.DT; U.Want = float.NaN; } }
            if (!mv) { U.Speed = 0; if (U.Order.HasDir && U.Order.T == Ord.Move) want = U.Order.Dir; } float q = M0.Wrap(want - U.Dir), tr = (U.K.Modern || U.Horse ? 2.5f : .8f) * C.DT; bool turn = MathF.Abs(q) > .02f; if (turn) U.Dir = M0.Wrap(U.Dir + Math.Clamp(q, -tr, tr)); U.Still = mv ? 0 : U.Still + C.DT; if (U.Veh != null) { U.Veh.X = U.X; U.Veh.Z = U.Z; U.Veh.Dir = U.Dir; } if (mv || turn || B.Tick % 10 == 0) Put();
        }
        void Arrive()
        {
            var o = U.Order; Stop(); if (o.HasDir) U.Want = o.Dir; if (o.T == Ord.Garrison && M0.Hyp(o.X - U.X, o.Z - U.Z) < 30) { Lay(Form.Garrison); return; } if (o.House >= 0 && M0.Hyp(B.L.D.Houses[o.House].X - U.X, B.L.D.Houses[o.House].Z - U.Z) < 25) { In(o.House); U.Cover = .85f; return; }
            if (U.K.Modern && U.Cls != Cls.Veh) { var l = new List<int>(); float a = U.Dir; B.Cover.Find(U.X, U.Z, MathF.Sin(a), MathF.Cos(a), U.N0, 15, i => B.Cover.Free(i, U.O, U.N0), l); float c = 0; foreach (int i in l) c += Cover.Kinds[(int)B.Cover.S[i].K].Q; U.Cover = M0.Clamp01(c / U.N0); }
        }
        // 一秒一次：找目标、开火、白刃、喘气
        void Second(Unit tg, float td)
        {
            var lo = Lore.Of(B); U.Sup = MathF.Max(0, U.Sup - 5); U.Pinned = U.Sup > 60; U.Danger = U.Sup > 25 || B.T - U.LastHit < 6; U.Fat = Math.Clamp(U.Fat + (U.Speed > 0 && (U.Run || U.Charge) ? .006f : U.Speed > 0 ? .0006f : -.004f), 0, 1); if (B.T - U.LastHit > 12) U.Morale = MathF.Min(U.MoraleMax, U.Morale + .35f); U.Recent = B.T - U.LastHit < 12 ? 20 : 0; if (_deep) U.Cover = .85f; else if (U.Speed > 0) U.Cover = 0;
            U.Engaged = 0; Unit m = null; foreach (var c in U.Near) { if (c.D > 70) break; if (!c.E.Fights || c.E.Cls is Cls.Veh or Cls.Air || U.Cls == Cls.Veh) continue; float gap = c.D - (U.Hd + c.E.Hd) * .5f - 3; if (gap < 4 && (U.Charge || c.E.Charge || c.D < 12)) { m = c.E; break; } } if (m != null) { U.Engaged = 1.5f; float me = Power(U, m), it = MathF.Max(1, Power(m, U)); Deal(m, m.N0 * .05f * me / (me + it), Cause.Melee); return; }
            float mv = U.Speed <= .1f ? 1 : U.Cls == Cls.Veh ? .4f : U.HorseArcher ? .7f : U.K.Modern && U.Cls == Cls.Inf ? .3f : U.Form == Form.Skirm ? .3f : 0; mv *= U.Form == Form.Column ? .3f : U.Form == Form.Square ? .5f : 1; if (U.Cls == Cls.Art && U.Still < 6) mv = 0; U.CanFire = mv > 0; Unit e = null; float d = 0; if (tg != null && !U.Charge) foreach (var c in U.Near) if (c.E == tg && c.L && lo.Rate(U, tg, c.D) > 1e-5f) { e = tg; d = c.D; } if (e == null) foreach (var c in U.Near) if (c.L && c.E.Fights && lo.Rate(U, c.E, c.D) > 1e-5f) { e = c.E; d = c.D; break; }
            U.Tgt = e; U.TgtD = d; if (e == null && U.Order.T == Ord.Bomb && U.K.Lob) { foreach (var q in B.Units) if (q.Fights && B.Foe(U, q) && M0.Hyp(q.X - U.Order.X, q.Z - U.Order.Z) < 25) { Deal(q, q.N0 * lo.Rate(U, q, M0.Hyp(q.X - U.X, q.Z - U.Z)) * Eff * .4f, Cause.Blast); U.ShotT = B.T; break; } return; } if (e == null || mv <= 0) return; if (U.Order.T == Ord.Hold && MathF.Abs(M0.Wrap(MathF.Atan2(e.X - U.X, e.Z - U.Z) - U.Dir)) > .5f) U.Want = MathF.Atan2(e.X - U.X, e.Z - U.Z);
            float k = lo.Rate(U, e, d) * Eff * mv * (1 - .008f * U.Sup); U.ShotT = B.T; Deal(e, k * (e.Veh != null ? 1 : e.N0), Cause.Bullet); if (e.K.Modern) e.Sup = MathF.Min(100, e.Sup + 4 + k * 500);
        }
        static float Power(Unit u, Unit e) { float p = Lore.Might(u) * (.5f + .5f * M0.Clamp01(u.Morale / 60)), fl = MathF.Abs(M0.Wrap(MathF.Atan2(u.X - e.X, u.Z - e.Z) - e.Dir)); if (u.Horse && e.Fights) p *= e.Form == Form.Square ? .15f : fl < 1.1f && e.Pike ? .2f : fl < 1.1f && e.Spear ? .5f : 1; if (u.Charge) p *= 1.4f; return fl > 1.9f ? p * 1.5f : p; }
        void Deal(Unit e, float k, Cause c)
        {
            if (k <= 0) return; if (e.Brain is not Bot q) { _give += k * 1.2f; for (int i = e.O; i < e.O + e.N0 && _give >= 1; i++) if (B.M.Alive[i] == 1) { _give--; B.Hurt(i, Outcome.Dead, c, -1, U.Id, U.Fac, U.X, U.Z); } _give = MathF.Min(_give, 1); return; } if (e.Veh != null) { e.Veh.Hp -= k; e.LastHit = B.T; if (e.Veh.Hp <= 0 && !e.Veh.Dead) { e.Veh.Dead = true; q.Drop(); for (int i = e.O; i < e.O + e.N0; i++) if (B.M.Alive[i] == 1) B.Hurt(i, Outcome.Dead, c, -1, U.Id, U.Fac, U.X, U.Z); } return; }
            q._take += k; for (int i = e.O; i < e.O + e.N0 && q._take >= 1; i++) { int j = e.O + (i - e.O + B.Tick * 7) % e.N0; if (B.M.Alive[j] != 1) continue; q._take--; B.Hurt(j, Outcome.Dead, c, -1, U.Id, U.Fac, U.X, U.Z); } q._take = MathF.Min(q._take, 1);
        }
        public override void OnLoss(in Loss l) { U.Morale -= (U.K.Modern ? 85 : 105) / (float)U.N0 * (l.By == Cause.Melee ? 1.25f : 1); }
        void Flee(bool sec)
        {
            var f = B.Fac[U.Fac]; if (sec) { var e = U.Near.Count > 0 ? U.Near[0] : default; bool near = e.E != null && e.D < 140; if (!near && !f.Out) { U.Morale += 1.3f; if (U.Morale > 38 && _routs < 3 && U.N > U.N0 * .3f) { U.State = UState.Ok; Lay(U.K.Modern ? U.Cls == Cls.Art ? Form.Battery : Form.Loose : U.Cls == Cls.Art ? Form.Battery : Form.Line); _way = null; return; } } _fear = near ? MathF.Atan2(U.X - e.E.X, U.Z - e.E.Z) : MathF.Atan2(f.HomeX - U.X, f.HomeZ - U.Z); }
            float s = (U.Horse ? 6 : 2.8f) * C.DT; U.X += MathF.Sin(_fear) * s; U.Z += MathF.Cos(_fear) * s; U.Dir = _fear; U.Speed = s / C.DT; if (MathF.Max(MathF.Abs(U.X), MathF.Abs(U.Z)) > 590) { U.State = UState.Gone; for (int i = U.O; i < U.O + U.N0; i++) B.M.Set(i, Do.Off, B.T); return; } Put();
        }
    }
}
