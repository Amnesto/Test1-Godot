using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 海战航行自检：seamovetest [哪几组…]。组：noise map power turn speed sail roll ram ground link pilot chart web all fleet cost odd weather
// fleet 可加 min=分钟 seeds=种子数 watch=年代,海图,第几条船,从几秒,到几秒,种子 pair=年代,海图,甲,乙,种子,秒,隔几秒；all 可加 list=1 trace=船型
public static partial class SeaMoveTest
{
    static int _n, _bad; static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("  不对：" + what); } } static void Near(double a, double b, double tol, string what) => Ok(Math.Abs(a - b) <= tol, $"{what}：得 {a:0.#####}，应为 {b:0.#####} ±{tol:0.#####}");
    public static int Run(string[] a)
    {
        _n = _bad = 0; SeaParts.Stubs = SeaField.Arg(a, "stub", ""); (string, Action)[] all = [("noise", Noise), ("map", MapT), ("power", Power), ("turn", Turns), ("speed", Speeds), ("sail", SailT), ("roll", Roll), ("ram", RamT), ("ground", () => { GroundT(); Refloat(); LeeShore(); }), ("link", Linked), ("pilot", Pilot), ("chart", Charts), ("web", Web), ("all", All), ("fleet", Fleets), ("cost", Cost), ("odd", Odd), ("weather", Weather)]; var want = a.Where(q => !q.Contains('=')).ToArray(); foreach (var w in want) if (!all.Any(q => q.Item1 == w)) throw new Exception("没有这一组：" + w);
        foreach (var (k, f) in all) { if (want.Length > 0 && !want.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(); Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }

    // 噪声和网页版一位不差（ai_scen.md 14）
    static void Noise()
    {
        Near(SeaLand.H2(3, -5, 1805), .011515726, 1e-8, "h2"); Near(SeaLand.Vn(1.25, -2.5, 9), .535297887, 1e-8, "vn"); Near(SeaLand.Fb(1.25, -2.5, 9, 4), .532837807, 1e-8, "fb"); Near(SeaLand.Ridge(1.25, -2.5, 9, 5, false), .850839474, 1e-8, "rd"); Near(SeaLand.Ridge(1.25, -2.5, 9, 5, true), .793585626, 1e-8, "rr");
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    // 参考表里的一行 → 海图说明和对照点
    static (SeaMapDef d, float r, string era, (float x, float z, float grid, float exact)[] at) Ref(string line)
    {
        var c = line.Split('|'); var d = new SeaMapDef { Key = c[0] + ":" + c[1], Name = c[1], Year = int.Parse(c[2]), Base = F(c[3]), Eras = [c[0]] }; var L = new List<LandPatch>();
        foreach (var one in c[5].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = new LandPatch { H = 30 }; foreach (var q in one.Split(',')) { if (q[0] == 'g') { var g = q[1..].Split('/').Select(F).ToArray(); p.Bumps = [.. Enumerable.Range(0, g.Length / 3).Select(i => (g[i * 3], g[i * 3 + 1], g[i * 3 + 2]))]; continue; } int k = 0; while (char.IsLetter(q[k])) k++; float v = F(q[k..]); switch (q[..k]) { case "b": p.B = v; break; case "d": p.D = v; break; case "x": p.X = v; p.K = 1; break; case "z": p.Z = v; break; case "r": p.R = v; break; case "q": p.Q = v; break; case "a": p.A = v; break; case "n": p.N = v; break; case "l": p.L = v; break; case "L": p.BigL = v; break; case "A": p.BigA = v; break; case "h": p.H = v; break; case "w": p.W = v; break; case "cl": p.Cliff = v; break; case "rl": p.Ridge = v; break; case "s": p.Slope = v; break; case "top": p.Top = v; p.K = 2; break; default: throw new Exception(q); } }
            L.Add(p);
        }
        d.Land = [.. L]; return (d, F(c[4]), c[0], [.. c[6].Split(';').Select(q => { var v = q.Split(',').Select(F).ToArray(); return (v[0], v[1], v[2], v[3]); })]);
    }
    static IEnumerable<string> Lines => MapRef.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim());

    // 101 张图：整张图插出来的水深、单点直接问的水深，都和网页版差不到 .02 米
    static void MapT()
    {
        int maps = 0, parts = 0, bare = 0, shoal = 0, coast = 0; float worst = 0, one = 0; string who = ""; double ms = 0, most = 0;
        foreach (var line in Lines)
        {
            var (d, r, era, at) = Ref(line); maps++; parts += d.Land.Length; if (d.Land.Length == 0) bare++; shoal += d.Land.Count(p => p.K == 2); coast += d.Land.Count(p => p.R == 0); var sw = Stopwatch.StartNew(); var m = new SeaMap(d, r); double t = sw.Elapsed.TotalMilliseconds; ms += t; most = Math.Max(most, t);
            foreach (var (x, z, grid, exact) in at) { float e = MathF.Abs(m.Y(x, z) - grid), q = MathF.Abs(-SeaMap.DepthAt(d, r, x, z) - exact); if (e > worst) { worst = e; who = d.Key; } one = MathF.Max(one, q); }
            var twin = SeaDb.Get.Maps.FirstOrDefault(q => q.Name == d.Name && Array.IndexOf(q.Eras, era) >= 0); if (twin != null && SeaDb.Get.Real) { var k = new SeaMap(twin, r); foreach (var (x, z, grid, _) in at) Ok(MathF.Abs(k.Y(x, z) - grid) < .02f, $"资料里的 {d.Key} 在 ({x:0},{z:0}) 高 {k.Y(x, z):0.00}，网页版 {grid:0.00}"); }
        }
        Ok(maps == 101 && parts == 189 && bare == 11 && shoal == 8 && coast == 125, $"101 张 189 块（海岸 125、浅滩 8）、11 张没有陆地：得 {maps} {parts} {coast} {shoal} {bare}"); Ok(worst < .02f, $"整张图最多差 {worst:0.000} 米（{who}）"); Ok(one < .02f, $"单点最多差 {one:0.000} 米"); Console.WriteLine($"    {maps} 张，插值最多差 {worst * 1000:0.0} 毫米，单点 {one * 1000:0.0} 毫米；建一张平均 {ms / maps:0} 毫秒，最慢 {most:0}");
    }
}
