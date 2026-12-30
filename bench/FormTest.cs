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
public static class FormTest
{
    static string N(float v, string f = "0.##") => float.IsFinite(v) ? v.ToString(f, CultureInfo.InvariantCulture) : "—"; static string P(float v) => float.IsFinite(v) ? (v * 100).ToString("0", CultureInfo.InvariantCulture) : "—";
    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "kinds") return Kinds(); if (a.Length > 1 && a[0] == "cmp") return Cmp(a[1]); if (a.Length > 1 && a[0] == "shots") return Shots(a[1], a.Length > 2 ? a[2].Split(',') : ["fr_line"], a.Length > 3 ? a[3].Split(',').Select(float.Parse).ToArray() : [30, 60, 90]);
        return 0;
    }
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
