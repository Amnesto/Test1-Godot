using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Era.Sim;

namespace Era.Bench;

// 阵列脑的测试。formtest [名字…]：shape march fire charge horse shield rout press house speed same；不写就全跑
//   formtest kinds            每个兵种的装备和系数
//   formtest cmp 文件.csv      calib duel 的结果按兵种大类汇总：网页版 → 新版
public static partial class FormTest
{
    static string N(float v, string f = "0.##") => float.IsFinite(v) ? v.ToString(f, CultureInfo.InvariantCulture) : "—"; static string P(float v) => float.IsFinite(v) ? (v * 100).ToString("0", CultureInfo.InvariantCulture) : "—";
    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "kinds") return Kinds(); if (a.Length > 1 && a[0] == "cmp") return Cmp(a[1]); if (a.Length > 0 && a[0] == "track") { _track = a; Marches(); return 0; } if (a.Length > 0 && a[0] == "pic") return Pic(a); if (a.Length > 0 && a[0] == "slots") return Slots(a); if (a.Length > 0 && a[0] == "tune") return Tune(a); if (a.Length > 2 && a[0] == "duel") return Duel(a); if (a.Length > 1 && a[0] == "shots") return Shots(a[1], a.Length > 2 ? a[2].Split(',') : ["fr_line"], a.Length > 3 ? a[3].Split(',').Select(float.Parse).ToArray() : [30, 60, 90]);
        string[] all = ["shape", "march", "fire", "charge", "horse", "rout", "press", "house", "mix", "same", "speed"]; foreach (var s in a.Length > 0 ? a : all) { Console.WriteLine("== " + s); switch (s) { case "shape": Shape(); break; case "march": Marches(); break; case "fire": Fire(); break; case "charge": Charge(); break; case "horse": Horse(); break; case "rout": Rout(); break; case "press": Press(); break; case "house": House(); break; case "mix": Mix(); break; case "same": Same(); break; case "speed": Speed(); break; default: Console.WriteLine("没有这一项"); _bad++; break; } }
        Console.WriteLine(_bad == 0 ? "全部通过" : $"{_bad} 项没过"); return _bad;
    }
    static int _bad; static void Ok(bool ok, string s) { Console.WriteLine((ok ? "  通过 " : "  失败 ") + s); if (!ok) _bad++; }

    // 平地上两队对面站着：甲朝 +z，乙朝 −z，隔 d 米（中心）
    static Battle Two(string a, string b, float d, int na = 0, int nb = 0, uint seed = 7, string map = "新奥尔良", float x = -100, float z = 0, Form fa = Form.Line, Form fb = Form.Line)
    {
        var db = GameDb.Get; var s = new BattleSetup { MapFile = Skirmish.Map(map).Path, Seed = seed, TimeLimit = 3600 }; string[] k = [a, b]; int[] n = [na, nb]; Form[] f = [fa, fb]; for (int i = 0; i < 2; i++) { var K = db.Kind[k[i]]; var F = new FactionSetup { Nation = K.Nat ?? PhysDb.NatOf(K), Era = "nap", HomeZ = i == 0 ? -680 : 680, HomeDir = i == 0 ? 0 : C.PI }; F.Units.Add(new UnitSetup { Kind = K.Id, Men = n[i], X = x, Z = z + (i == 0 ? -d / 2 : d / 2), Dir = i == 0 ? 0 : C.PI, Form = f[i] }); s.Factions.Add(F); } var B = new Battle(s) { Serial = true }; foreach (var q in B.Fac) q.Cmd = null; return B;
    }
    // 一发打倒几个：和网页版每发的命中率比
    static int Shots(string shooter, string[] targets, float[] ds)
    {
        var db = GameDb.Get; var k = db.Kind[shooter]; Console.WriteLine($"{k.Label}（{PhysDb.Get.Weapons[PhysDb.Get.Of(k).Weapon].Name}）站着打，每格：发数 倒下/发 网页版 | 受伤/发");
        foreach (var tk in targets) { var e = db.Kind[tk]; var s = $"  {e.Label,-10}"; foreach (float d in ds) { int sh = 0, down = 0, hurt = 0; for (uint q = 1; q <= 3; q++) { var b = Two(shooter, tk, d, 0, 0, q); var U = b.Units; U[1].Will = false; U[1].Volley = false; while (b.T < 60) { U[1].Morale = 100; b.Step(); foreach (var v in b.Events) if (v.T is EvT.Shot or EvT.Arrow or EvT.Throw && v.A == 0) sh++; else if (v.T == EvT.Fall && v.Fac == 1) down++; b.Events.Clear(); } for (int i = U[1].O; i < U[1].O + U[1].N0; i++) hurt += b.M.Wounds[i]; } float p = k.Proj != null ? (.30f * MathF.Exp(-d / 52) + .012f) * MathF.Pow(J.F(e.Raw, "parr", 1), J.F(k.Raw, "pen", 1)) : k.Range > 150 ? .17f * MathF.Exp(-d / 95) + .02f : .36f * MathF.Exp(-d / 38) + .012f; if (e.Cls == Cls.Cav) p *= 1.12f; p *= k.Acc; s += $"   {d:0}米 {sh,4} {N((float)down / Math.Max(1, sh), "0.000")} {N(p, "0.000")} | {N((float)hurt / Math.Max(1, sh), "0.000")}"; } Console.WriteLine(s); }
        return 0;
    }
    // 一场单挑的过程：formtest duel 甲 乙 [rush|fire] [距离] [种子]
    static int Duel(string[] a)
    {
        string mode = a.Length > 3 ? a[3] : "rush"; float d = a.Length > 4 ? N(a[4]) : 120; var b = Two(a[1], a[2], d, seed: a.Length > 5 ? uint.Parse(a[5]) : 7); var U = b.Units; var go = Order.Attack(1, mode == "rush", mode == "rush"); if (mode != "fire") b.Cmd(U[0], go); var by = new int[2, 16]; int sh0 = 0, sh1 = 0, bl0 = 0, bl1 = 0; float brk = -1; string[] cn = Enum.GetNames<Cause>();
        while (b.T < 90) { b.Step(); if (mode != "fire" && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go); foreach (var u in U) foreach (var s in u.Out.Blows) if (u.Id == 0) bl0++; else bl1++; foreach (var v in b.Events) if (v.T is EvT.Shot or EvT.Arrow or EvT.Throw) { if (v.A == 0) sh0++; else sh1++; } else if (v.T == EvT.Fall) by[v.Fac, v.C]++; else if (v.T is EvT.Msg or EvT.Charge) Console.WriteLine($"      {b.T:0.0} {v.T} {v.S} {N(v.F)}"); b.Events.Clear(); if (b.Tick % 40 == 0) Console.WriteLine($"{b.T,5:0} 距 {M0.Hyp(U[0].X - U[1].X, U[0].Z - U[1].Z),5:0.0}  " + string.Join("  |  ", U.Select(u => $"{u.N,3} 气{u.Morale,4:0} 速{u.Speed,4:0.0} 乱{u.Dis,4:0.0} 战{N(u.Engaged)} 累{u.Fat:0.00} {u.State} {u.Order.T}")) + $"  射 {sh0}/{sh1} 砍 {bl0}/{bl1}"); for (int i = 0; i < 2; i++) if (brk < 0 && (U[i].State != UState.Ok || U[i].N < 1)) brk = b.T; if (brk > 0 && b.T > brk + 8 || U[0].N < 1 || U[1].N < 1) break; }
        for (int i = 0; i < 2; i++) { Console.Write($"{U[i].Name} 损失 {P(U[i].Loss)}%："); for (int c = 0; c < cn.Length && c < 16; c++) if (by[i, c] > 0) Console.Write($"{cn[c]} {by[i, c]} "); Console.WriteLine("  账：" + string.Join(" ", U[i].Ledger.Select((v, k) => (v, k)).Where(q => q.v > .5f).Select(q => $"{(Why)q.k} {q.v:0.0}"))); } return 0;
    }
    // 对射只看甲打步兵那一半：网页版的记录里乙方几乎不还手，骑兵的马在新物理里比网页版经打。
    // 按网页版的单挑结果配每个兵种的人的因素：formtest tune 年代 [轮数] [每场几个种子]。攻、守、装填、瞄准一轮轮往回修，打出要写进 phys/kinds.json cal 的行
    sealed class Lab { public string Mode, A, B; public float D; public int[] N0; public float[] Lw; public bool[] Bw; public float[] Ln = new float[2], Bn = new float[2]; public int C; }
    static int Tune(string[] a)
    {
        var eras = a[1].Split(','); int rounds = a.Length > 2 ? int.Parse(a[2]) : 5, seeds = a.Length > 3 ? int.Parse(a[3]) : 3; var db = GameDb.Get; var ph = PhysDb.Get; bool Mine(string k) { var K = db.Kind[k]; return !K.Modern && K.Big == BigK.No && K.Cls is Cls.Inf or Cls.Cav; } float[] Fs(System.Text.Json.JsonElement e, string k) => e.GetProperty(k).EnumerateArray().Select(v => v.GetSingle()).ToArray();
        var L = new List<Lab>(); foreach (var f in Directory.GetFiles(Path.Combine(Paths.Data, "local", "stat"), "duel*_*.json").OrderBy(f => f)) foreach (var e in System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(f)).RootElement.EnumerateArray()) { if (!eras.Contains(J.S(e, "era")) || J.S(e, "mode") is not ("rush" or "fire") || !Mine(J.S(e, "a")) || !Mine(J.S(e, "b"))) continue; var n0 = Fs(e, "n0"); var n = Fs(e, "n"); var b = Fs(e, "brk"); L.Add(new Lab { Mode = J.S(e, "mode"), A = J.S(e, "a"), B = J.S(e, "b"), D = J.F(e, "d"), N0 = [(int)n0[0], (int)n0[1]], Lw = [1 - n[0] / n0[0], 1 - n[1] / n0[1]], Bw = [b[0] >= 0, b[1] >= 0] }); }
        var sw = Stopwatch.StartNew(); var K0 = L.SelectMany(q => new[] { q.A, q.B }).Distinct().OrderBy(s => s).ToArray(); var mul = K0.ToDictionary(k => k, k => new float[] { 1, 1, 1 }); var org = K0.ToDictionary(k => k, k => { var p = ph.Of(db.Kind[k]); return new[] { p.SkA, p.SkD, p.PaK }; });
        for (int r = 0; r <= rounds; r++)
        {
            foreach (var q in L) { q.Ln = new float[2]; q.Bn = new float[2]; q.C = 0; } var jobs = L.SelectMany(q => Enumerable.Range(0, seeds).Select(s => (q, s))).ToArray(); System.Threading.Tasks.Parallel.ForEach(jobs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, j =>
            {
                var q = j.q; var b = Two(q.A, q.B, q.D, q.N0[0], q.N0[1], (uint)(j.s * 7919 + r * 131 + 5)); var U = b.Units; var go = Order.Attack(1, true, true); bool rush = q.Mode == "rush"; float lim = rush ? 90 : 60, brk = -1; var bn = new bool[2]; if (rush) b.Cmd(U[0], go);
                while (b.T < lim) { b.Step(); b.Events.Clear(); if (rush && b.Tick % 20 == 0 && U[0].State == UState.Ok && U[0].Order.T == Ord.Hold && U[1].Fights) b.Cmd(U[0], go); for (int i = 0; i < 2; i++) if (!bn[i] && (U[i].State != UState.Ok || U[i].N < 1)) { bn[i] = true; brk = b.T; } if (U[0].N < 1 || U[1].N < 1 || bn[0] && bn[1] || brk >= 0 && b.T > brk + 8) break; }
                lock (q) { q.C++; for (int i = 0; i < 2; i++) { q.Ln[i] += U[i].Loss; q.Bn[i] += bn[i] ? 1 : 0; } }
            });
            var dr = K0.ToDictionary(k => k, _ => (s: 0f, n: 0)); var df = K0.ToDictionary(k => k, _ => (s: 0f, w: 0f, n: 0)); float err = 0, eb = 0; int nr = 0; float[] tot = new float[8]; foreach (var q in L) for (int i = 0; i < 2; i++) { q.Ln[i] /= q.C; q.Bn[i] /= q.C; }
            foreach (var q in L.Where(q => q.Mode == "rush")) { float d = q.Lw[1] - q.Lw[0] - (q.Ln[1] - q.Ln[0]); err += MathF.Abs(d); eb += MathF.Abs((q.Bw[1] ? 1 : 0) - q.Bn[1]) + MathF.Abs((q.Bw[0] ? 1 : 0) - q.Bn[0]); nr++; dr[q.A] = (dr[q.A].s + d, dr[q.A].n + 1); dr[q.B] = (dr[q.B].s - d, dr[q.B].n + 1); tot[0] += q.Lw[0]; tot[1] += q.Lw[1]; tot[2] += q.Ln[0]; tot[3] += q.Ln[1]; tot[4] += q.Bw[0] ? 1 : 0; tot[5] += q.Bw[1] ? 1 : 0; tot[6] += q.Bn[0]; tot[7] += q.Bn[1]; }
            float fw = 0, fn = 0; int nf = 0; foreach (var q in L.Where(q => q.Mode == "fire")) { nf++; fw += q.Lw[0] + q.Lw[1]; fn += q.Ln[0] + q.Ln[1]; if (db.Kind[q.A].Range > 0 && db.Kind[q.B].Cls == Cls.Inf) df[q.A] = (df[q.A].s + q.Ln[1], df[q.A].w + q.Lw[1], df[q.A].n + 1); }
            Console.WriteLine($"第 {r} 轮 {sw.Elapsed.TotalSeconds:0} 秒  冲锋 {nr} 场：损失 {P(tot[0] / nr)}/{P(tot[1] / nr)} → {P(tot[2] / nr)}/{P(tot[3] / nr)}，溃 {P(tot[4] / nr)}/{P(tot[5] / nr)} → {P(tot[6] / nr)}/{P(tot[7] / nr)}，交换比平均差 {err / nr:0.000}，溃败差 {eb / nr / 2:0.000}；对射 {nf} 场：平均损失 {P(fw / Math.Max(1, 2 * nf))} → {P(fn / Math.Max(1, 2 * nf))}"); if (r == rounds) break;
            foreach (var k in K0) { var m = mul[k]; if (dr[k].n > 0) { float d = Math.Clamp(dr[k].s / dr[k].n, -.4f, .4f), g = .55f * MathF.Pow(.85f, r); m[0] = Math.Clamp(m[0] * MathF.Exp(d * g), .6f, 1.7f); m[1] = Math.Clamp(m[1] * MathF.Exp(d * g), .6f, 1.7f); } if (df[k].n > 0 && df[k].w > .02f) m[2] = Math.Clamp(m[2] * MathF.Pow(Math.Clamp(df[k].w / MathF.Max(.01f, df[k].s), .5f, 2), .4f), .7f, 1.4f); var p = ph.Of(db.Kind[k]); p.SkA = org[k][0] * m[0]; p.SkD = org[k][1] * m[1]; p.PaK = org[k][2] * m[2]; }
        }
        foreach (var k in K0) { var m = mul[k]; Console.WriteLine($"\"{k}\": {{\"SkA\":{N(m[0])},\"SkD\":{N(m[1])}{(MathF.Abs(m[2] - 1) > .02f ? $",\"PaK\":{N(m[2])}" : "")}}},"); } return 0;
    }
    static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static int Kinds()
    {
        var db = GameDb.Get; var ph = PhysDb.Get; string W(short i) => i < 0 ? "-" : ph.Weapons[i].Key; string Me(short i) => i < 0 ? "-" : ph.Melees[i].Key;
        foreach (var k in db.Kind.Values.Where(k => !k.Modern && k.Big == BigK.No && k.Cls is Cls.Inf or Cls.Cav or Cls.Gen && !k.Modern)) { var p = ph.Of(k); Console.WriteLine($"{k.Id} {k.Label} {k.Cls} n{k.Men} r{k.Ranks} fd{k.Fd} sk{k.Skirm} pil{k.Pil} jn{k.Jn} R{k.Range} rl{k.Reload} acc{k.Acc} a{k.Atk} d{k.Def} m{k.Mor} sp{k.Spd} pk{(k.Pike ? 1 : 0)}{(k.Sar ? 1 : 0)}{(k.Spear ? 1 : 0)}{(k.Lance ? 1 : 0)} wall{k.Wall} fury{k.Fury} st{k.Stake} nosq{k.NoSq} acav{k.Acav} pr{k.Proj} big{k.Big} | {W(p.Weapon)} {W(p.Side)} {Me(p.Melee)} {Me(p.Melee2)} A{p.SkA:0.00} D{p.SkD:0.00} pa{p.PaK:0.00} rk{p.ReloadK:0.00} body {ph.Bodies[p.Body].Key} sh {ph.Bodies[p.Body].Shield?.Key}"); }
        return 0;
    }
    static string Group(Kind k) => k.Big == BigK.Elephant ? "战象" : k.Big == BigK.Chariot ? "战车" : k.Cls == Cls.Art ? "炮" : k.Cls == Cls.Cav ? k.Range > 0 ? k.Jn > 0 ? "投枪骑" : "骑射" : k.Lance ? "枪骑" : "刀骑" : k.Pike ? "长枪" : k.Range > 0 ? k.Jn > 0 ? "投枪步" : k.Proj != null ? "弓弩" : "火枪" : k.Pil > 0 ? "重标枪" : k.Spear ? "矛" : "刀斧";
    static int Cmp(string file)
    {
        var db = GameDb.Get; var L = File.ReadAllLines(file).Skip(1).Select(s => s.Split(',')).Where(s => s.Length > 14).Select(s => (era: s[0], mode: s[1], a: db.Kind[s[2]], b: db.Kind[s[3]], v: s.Skip(7).Take(8).Select(x => x == "" ? float.NaN : float.Parse(x, CultureInfo.InvariantCulture)).ToArray())).Where(q => q.a.Cls != Cls.Art && q.b.Cls != Cls.Art && q.a.Big == BigK.No && q.b.Big == BigK.No).ToList();
        void Tab(string title, IEnumerable<IGrouping<string, (string era, string mode, Kind a, Kind b, float[] v)>> g) { Console.WriteLine(title); foreach (var q in g.OrderBy(q => q.Key)) { float A(int i) => q.Average(x => x.v[i]); Console.WriteLine($"  {q.Key,-22} {q.Count(),4} 场  损失 {P(A(0)),3}/{P(A(1)),-3} → {P(A(2)),3}/{P(A(3)),-3}  溃 {P(A(4)),3}/{P(A(5)),-3} → {P(A(6)),3}/{P(A(7)),-3}"); } }
        Tab("年代（没有炮、象、车）：甲/乙 损失 %，溃 %，网页版 → 新版", L.GroupBy(q => $"{db.Era[q.era].I:00} {q.era} {q.mode}")); Tab("冲锋，按大类", L.Where(q => q.mode == "rush").GroupBy(q => $"{Group(q.a)} → {Group(q.b)}")); Tab("对射，按大类", L.Where(q => q.mode == "fire").GroupBy(q => $"{Group(q.a)} - {Group(q.b)}"));
        return 0;
    }
}
