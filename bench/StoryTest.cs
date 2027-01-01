using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 历史战役。
//   storytest                     序列、站位、援军到场、胜负条件、重复跑结果一致
//   storytest war [n=6] [from=1]  双方都交给电脑打完，看战局走得像不像当年、两边各赢几场；fr= gb= 两边的难度，free=0|1 这一方改用平常的指挥官
//   storytest log [seed=1]        一场，每分钟报一次
static class StoryTest
{
    static int _n, _bad; static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("  不对：" + what); } }
    static Skirmish.Options Opt(uint seed, float fr = 1, float gb = 1) { var o = new Skirmish.Options { Story = "waterloo", Map = Skirmish.Map("滑铁卢"), Seed = seed, Rule = Rule.Hold, Minutes = 16, Sky = Sky.Dull, Hour = 14 }; o.Sides.Add(new() { Nation = "fr", Era = "nap", Team = 0, Attacker = true, Skill = fr }); o.Sides.Add(new() { Nation = "gb", Era = "nap", Team = 1, Skill = gb }); return o; }
    public static Battle New(uint seed, float fr = 1, float gb = 1, int free = -1) { var s = Skirmish.Build(Opt(seed, fr, gb)); ((Waterloo)s.Story).Free = free; return new(s) { Serial = true }; }
    static void Run(Battle b, float until, Action<Battle> each = null) { while (!b.Over && b.T < until) { b.Step(); each?.Invoke(b); b.Events.Clear(); } }

    public static int Run(string[] a)
    {
        string V(string k, string d) => a.FirstOrDefault(q => q.StartsWith(k + "=")) is { } s ? s[(k.Length + 1)..] : d;
        if (a.Length > 0 && a[0] == "war") { War(int.Parse(V("n", "6")), uint.Parse(V("from", "1")), float.Parse(V("fr", "1")), float.Parse(V("gb", "1")), int.Parse(V("free", "-1"))); return 0; }
        if (a.Length > 0 && a[0] == "log") { Log(uint.Parse(V("seed", "1"))); return 0; }
        var sw = Stopwatch.StartNew(); Place(); Parallel.Invoke(Arrivals, Win, Same, Farm); Console.WriteLine($"共 {_n} 项，{_bad} 项不对，{sw.Elapsed.TotalSeconds:0} 秒"); return _bad > 0 ? 1 : 0;
    }
    static void Place()
    {
        var set = Skirmish.Build(Opt(1)); var W = Skirmish.Field.Of(set.MapFile, set.Wide); var w = (Waterloo)set.Story; int men = 0, late = 0;
        for (int f = 0; f < 2; f++) foreach (var u in set.Factions[f].Units)
            {
                var K = GameDb.Get.Kind[u.Kind]; men += u.Men; if (u.Wait) late++; if (u.Form == Form.Garrison) { Ok(u.Fort >= 0, u.Name + " 没进院子"); continue; } int q = Skirmish.BadAt(W, K, u.X, u.Z); Ok(q == 0, $"{u.Name} ({u.X},{u.Z}) 站不住：{q}");
                foreach (var v in set.Factions[f].Units) if (v != u && v.Wait == u.Wait && Skirmish.Overlap(u, v, -1)) Ok(false, $"{u.Name} 和 {v.Name} 叠在一起");
            }
        Ok(w.Clock(0) == 830 && MathF.Abs(w.Clock(960) - 1215) < .01f, "钟点"); Ok(w.Next(0).name == "兰伯特旅" && w.Next(959).name == "天黑" && w.Next(960).name == null, "下一件大事"); Console.WriteLine($"  法军 {set.Factions[0].Units.Count} 队，联军 {set.Factions[1].Units.Count} 队，共 {men} 人，{late} 队后到");
    }
    static void Arrivals()
    {
        var b = New(3); var w = (Waterloo)b.Setup.Story; var due = b.Units.Where(u => u.State == UState.Wait).ToDictionary(u => u, u => w.Of(u).At); var said = new List<string>(); float str = b.Fac[1].Str0;
        foreach (var u in due.Keys) for (int i = u.O; i < u.O + u.N0; i++) if (b.M.Here(i)) { Ok(false, u.Name + " 没到就在场上"); break; }
        Run(b, 760, q =>
        {
            foreach (var e in q.Events) if (e.T == EvT.Msg) said.Add(e.S); foreach (var (u, t) in due) if (q.Tick % 20 == 10) { if (q.T < t - 1 && u.State != UState.Wait) Ok(false, $"{u.Name} 早到了"); if (q.T > t + 2 && u.State == UState.Wait) Ok(false, $"{u.Name} 到点没来"); if (q.T > t + 1 && q.T < t + 2.1f && u.State == UState.Ok) { int c = 0; float far = 0; for (int i = u.O; i < u.O + u.N0; i++) if (b.M.Here(i)) { c++; far = MathF.Max(far, MathF.Abs(b.M.Y[i] - b.L.Y(b.M.X[i], b.M.Z[i]))); } Ok(c >= u.N0 * .9f, $"{u.Name} 只来了 {c}/{u.N0} 人"); Ok(far < 1.5f, $"{u.Name} 有人不在地面上 {far:0.0}"); } }
        });
        Ok(b.Over || said.Any(s => s.Contains("兰伯特")), "没报兰伯特旅"); Ok(b.Over || said.Any(s => s.Contains("普鲁士")), "没报普鲁士军"); Ok(str > 0 && b.Units.Where(u => u.Extra).All(u => u.Fac == 1), "普军不该算家底");
    }
    // 法军占住十字路口，农庄没到手就不读秒；到手了守 80 秒赢
    static void Win()
    {
        var b = New(5); foreach (var f in b.Fac) f.Cmd = null; Run(b, 3); var g = b.Goals[0]; var farm = ((Waterloo)b.Setup.Story).Farm; Ok(farm != null && farm.Owner == 1, "拉海圣一开始该在联军手里"); foreach (var u in b.Units) { if (u.Fac == 1 && u.State == UState.Ok) { if (u.Form != Form.Garrison) { u.Morale = 100; Move(b, u, -560 + u.Id % 9 * 6, -560 + u.Id * 3); } } else if (u.Fac == 0 && u.Cls == Cls.Inf && u.State == UState.Ok) Move(b, u, 17 + u.Id % 3 * 12, -250 + u.Id % 4 * 9); }
        Run(b, 40); Ok(g.Owner == 0, "十字路口没占下"); Ok(g.Hold == 0, "农庄没到手就读秒了"); var k = b.Units.First(u => u.Form == Form.Garrison); for (int i = k.O; i < k.O + k.N0; i++) b.Hurt(i, Outcome.Dead, Cause.Ball, -1, -1, 0, 0, 0); var s = b.Units.First(u => u.Fac == 0 && u.Name.StartsWith("第54")); Move(b, s, -22, -6); Run(b, 60); Ok(farm.Owner == 0, "拉海圣没占下"); Run(b, 170); Ok(b.Over && b.Winner == 0 && b.Why.Contains("切断"), $"守满了没赢：{b.T:0} 秒 {b.Over} {b.Winner} {b.Why} 读秒 {g.Hold}");
    }
    static void Move(Battle b, Unit u, float x, float z) { float dx = x - u.X, dz = z - u.Z; u.X = x; u.Z = z; for (int i = u.O; i < u.O + u.N0; i++) { b.M.X[i] += dx; b.M.Z[i] += dz; b.M.Y[i] = b.L.Y(b.M.X[i], b.M.Z[i]); b.M.Px[i] = b.M.X[i]; b.M.Py[i] = b.M.Y[i]; b.M.Pz[i] = b.M.Z[i]; } u.Brain.Cmd(Order.Of(Ord.Halt)); }
    static void Same()
    {
        ulong H(bool serial) { var b = New(7); b.Serial = serial; Run(b, 60); ulong h = 14695981039346656037; foreach (var u in b.Units) { h = (h ^ (uint)u.N) * 1099511628211; h = (h ^ BitConverter.SingleToUInt32Bits(u.X)) * 1099511628211; h = (h ^ BitConverter.SingleToUInt32Bits(u.Z)) * 1099511628211; } return h; } ulong x = H(true), y = H(false); Ok(x == y, "单线程和多线程结果不一样");
    }
    static void Farm() { var b = New(2); var g = b.Units.First(u => u.Form == Form.Garrison); Ok(g.Ammo == Waterloo.Rifle && g.N0 == 114, "拉海圣守军的子弹"); Run(b, 240); Ok(g.N > 0 && g.State == UState.Ok, $"拉海圣四分钟就丢了：剩 {g.N} 人"); }

    sealed class Tale { public uint Seed; public int Win; public string Why, Say = ""; public float T, Farm = -1, Cross = -1, Guard = -1, F, G; public int Kf, Kg, Crossed; }
    static Tale One(uint seed, float fr, float gb, int free)
    {
        var b = New(seed, fr, gb, free); var w = (Waterloo)b.Setup.Story; var t = new Tale { Seed = seed }; Run(b, 1000, q => { if (q.Tick % 20 != 5) return; if (t.Farm < 0 && w.Farm.Owner == 0) t.Farm = q.T; if (t.Cross < 0 && w.Cross.Owner == 0) t.Cross = q.T; if (w.Cross.Owner == 0) t.Crossed++; if (t.Guard < 0 && w.Broken) t.Guard = q.T; }); t.Win = b.Winner; t.Why = b.Why; t.T = b.T; t.F = b.Fac[0].Str; t.G = b.Fac[1].Str; t.Kf = b.Fac[0].Lost; t.Kg = b.Fac[1].Lost; return t;
    }
    static void War(int n, uint from, float fr, float gb, int free)
    {
        var sw = Stopwatch.StartNew(); var R = new Tale[n]; Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => R[i] = One(from + (uint)i, fr, gb, free)); string C(float t) => t < 0 ? "没有" : Story.Hm(Waterloo.ClockAt(t));
        foreach (var t in R) Console.WriteLine($"  {t.Seed,3}：{(t.Win == 0 ? "法军" : t.Win == 1 ? "联军" : "平")}赢，打到 {C(t.T)}；拉海圣失守 {C(t.Farm)}，十字路口丢过 {C(t.Cross)}（{t.Crossed} 秒），近卫军退 {C(t.Guard)}；战力 法 {t.F:0.00} 联 {t.G:0.00}；损失 {t.Kf}/{t.Kg}；{t.Why}");
        Console.WriteLine($"{n} 场：法军赢 {R.Count(t => t.Win == 0)}，联军赢 {R.Count(t => t.Win == 1)}；拉海圣失守 {R.Count(t => t.Farm >= 0)} 场；{sw.Elapsed.TotalSeconds:0} 秒");
    }
    static void Log(uint seed)
    {
        var b = New(seed); var w = (Waterloo)b.Setup.Story; float next = 0; Run(b, 1000, q =>
        {
            foreach (var e in q.Events) if (e.T == EvT.Msg || e.T == EvT.Over) Console.WriteLine($"{Story.Hm(w.Clock(q.T))} {q.T,4:0}  {(e.Fac == 0 ? "[法] " : e.Fac == 1 ? "[联] " : "")}{e.S}"); if (q.T < next) return; next += 60; var g = q.Units.First(u => u.Name.Contains("第2轻步兵营")); Console.WriteLine($"{Story.Hm(w.Clock(q.T))} {q.T,4:0}  战力 {q.Fac[0].Str:0.00}/{q.Fac[1].Str:0.00} 损失 {q.Fac[0].Lost}/{q.Fac[1].Lost} 农庄 {w.Farm.Owner}（守军 {g.N} 人 {g.Ammo:0.0} 发 士气 {g.Morale:0}）路口 {w.Cross.Owner} {w.Cross.Cap:0.0} {w.Cross.Hold:0}");
            foreach (var f in q.Fac) Console.WriteLine($"        {(f.I == 0 ? "法" : "联")} " + string.Join(" ", f.Units.Where(u => u.Here).Select(u => $"{u.Name[..Math.Min(5, u.Name.Length)]}({u.X:0},{u.Z:0}){u.N}{(u.State == UState.Rout ? "溃" : "")}{u.Form.ToString()[0]}{u.Order.T.ToString()[0]}{u.Morale:0}")));
        });
    }
}
