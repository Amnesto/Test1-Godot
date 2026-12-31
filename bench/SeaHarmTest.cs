using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 海战损伤那一组的自检：弹道、穿甲、进水、稳性、火、弹药库、断裂、沉没，再加几条有名的史实。seaharmtest [哪几组…]
public static partial class SeaHarmTest
{
    static int _n, _bad; static readonly List<string> _notes = [];
    static void Ok(bool ok, string what) { _n++; if (!ok) { _bad++; Console.WriteLine("  不对：" + what); } }
    static void Near(float a, float b, float tol, string what) => Ok(MathF.Abs(a - b) <= tol, $"{what}：得 {a:0.####}，应为 {b:0.####} ±{tol:0.####}");
    static void Pct(float a, float b, float pct, string what) => Ok(MathF.Abs(a / b - 1) <= pct * .01f, $"{what}：得 {a:0.###}，应为 {b:0.###}，差 {(a / b - 1) * 100:+0.0;-0.0}%，许 ±{pct}%");
    public static int Run(string[] a)
    {
        SeaParts.Stubs = SeaField.Arg(a, "stub", ""); _loud = SeaField.Num(a, "loud", 0) > 0; if (a.Length > 0 && a[0] == "audit") { Audit(a); return _bad; } if (a.Length > 0 && a[0] == "shot") { Shot(a); return 0; } if (a.Length > 0 && a[0] == "one") { One(a); return 0; } if (a.Length > 0 && a[0] == "grid") { Grid(a); return 0; } if (a.Length > 0 && a[0] == "volley") { Volley(a); return 0; } if (a.Length > 0 && a[0] == "ram") { Rams(a); return 0; } if (a.Length > 0 && a[0] == "duel") { Duel(a); return 0; } if (a.Length > 0 && a[0] == "raid") { Raid(a); return 0; } if (a.Length > 0 && a[0] == "timber") { Timbers(a); return 0; } var want = a.Where(q => !q.Contains('=')).ToArray(); (string, Action)[] all = [("arc", Arc), ("pen", Pen), ("water", Water), ("fire", Fires), ("walk", Walk), ("works", Works), ("deep", Deep), ("book", Books), ("oak", Oak), ("iron", Iron), ("wood", Woods), ("odd", Odd), ("steel", Steel), ("carrier", Carrier), ("roof", WeatherDeck), ("impact", Impact)];
        foreach (var (k, f) in all) { if (want.Length > 0 && !want.Contains(k)) continue; int n0 = _n, b0 = _bad; var sw = Stopwatch.StartNew(); Console.WriteLine($"[{k}]"); f(); Console.WriteLine($"  {k}：{_n - n0} 项，{_bad - b0} 项不对，{sw.ElapsedMilliseconds} 毫秒"); }
        Console.WriteLine($"共 {_n} 项，{_bad} 项不对"); return _bad;
    }
    static AmmoDef Shell(string key, float kg, float mm, float f, float v0, float p0 = 0, DragShape s = DragShape.G7, Contact2 c = Contact2.Shot) => new() { Key = key, Name = key, M = kg, DRef = mm * .001f, Dc = mm * .001f, F = f, V0 = v0, Shape = s, Kind = c, P0 = p0 };

    // 弹道，reuse.md 9.2 的 1–5
    static void Arc()
    {
        var a = Shell("406", 1225, 406, 1.10f, 762, 829); var t = SeaArc.Of(a, a.V0); Pct(t.Max, 38700, 2, "406 毫米最远"); float u = t.Find(18288); Pct(t.El(18288) * 57.29578f, 11.9f, 3, "406 毫米 18288 米仰角"); Pct(t.Time(u), 29.8f, 3, "飞多久"); Pct(t.Speed(u), 521, 3, "落速"); Pct(t.Fall(u) * 57.29578f, 15.2f, 3, "落角");
        foreach (var (n, kg, mm, f, v0, far) in new[] { ("127/38", 25f, 127f, 1.316f, 792f, 15900f), ("152/47", 59f, 152.4f, 1.191f, 762f, 21500f), ("203/55", 152f, 203.2f, 1.078f, 762f, 27500f) }) { var s = SeaArc.Of(Shell(n, kg, mm, f, v0), v0); Console.WriteLine($"    {n} 最远 {s.Max:0} 米"); Pct(s.Max, far, 3, n + " 最远"); }
        var ball = Shell("24磅", 10.9f, 144, 1, 450, 0, DragShape.Sphere, Contact2.Ball); var tb = SeaArc.Of(ball, 450); Console.WriteLine($"    24 磅圆弹 5 度 {tb.Reach(5 / 57.29578f):0} 米，10 度 {tb.Reach(10 / 57.29578f):0} 米；406 毫米最远 {t.Max:0} 米"); Pct(tb.Reach(5 / 57.29578f), 1550, 5, "24 磅圆弹 5 度"); Pct(tb.Reach(10 / 57.29578f), 2230, 5, "24 磅圆弹 10 度");
        // 随机一千个距离，按瞄准给的方向用细得多的步子飞，看落在哪
        var r = new Rand(7, 0, 0, Use.Misc); float worst = 0; int n5 = 0, k5 = 0; var sw = Stopwatch.StartNew(); foreach (var q in new[] { a, ball, Shell("127", 25, 127, 1.316f, 792), Shell("40", .9f, 40, 1.4f, 880), Shell("弩矢", 1.2f, 40, 1.2f, 75, 0, DragShape.G1, Contact2.Point) }) { var tq = SeaArc.Of(q, q.V0); var b = new SeaArc.Body(q); for (int i = 0; i < 200; i++) { float d = tq.Max * r.R(.02f, .97f), h = r.R(1, 25); bool high = i % 5 == 0 && d > tq.Max * .5f; Vector3 from = new(0, h, 0), to = new(d * .6f, r.R(0, 6), d * .8f), vs = new(r.R(-15, 15), 0, r.R(-15, 15)), vt = new(r.R(-15, 15), 0, r.R(-15, 15)), w = new(r.R(-10, 10), 0, r.R(-10, 10)); if (q.V0 < 100) { vs *= .2f; vt *= .2f; d *= .8f; to = new(d * .6f, to.Y, d * .8f); } if (!SeaArc.Aim(q, q.V0, from, to, vt, vs, w, high, out var v, out float tof)) { k5++; if (d < tq.Max * .8f) Ok(false, $"{q.Key} {d:0} 米说打不到（高弹道 {high}，{from} → {to}，自己 {vs} 它 {vt} 风 {w}，差 {(v + vs)}，{tof}）"); continue; } var p = from; var u0 = v + vs; float s = 0; float miss = 1e9f; while (s < tof + 1) { var p0 = p; SeaArc.Step(ref p, ref u0, b, w, .01f); var g0 = p0 - to - vt * s; s += .01f; var g1 = p - to - vt * s - g0; miss = MathF.Min(miss, (g0 + g1 * Math.Clamp(-Vector3.Dot(g0, g1) / MathF.Max(1e-9f, g1.LengthSquared()), 0, 1)).Length()); } float lim = MathF.Max(5, d * 5e-4f); worst = MathF.Max(worst, miss); n5++; Ok(miss < lim, $"{q.Key} {d:0} 米{(high ? "高弹道" : "")}：偏 {miss:0.0} 米"); } }
        Console.WriteLine($"    {n5} 次瞄准，最大误差 {worst:0.0} 米，{k5} 次说打不到"); long aim0 = Stopwatch.GetTimestamp(); int c = 0; for (int i = 0; i < 4000; i++) if (SeaArc.Aim(i % 2 == 0 ? a : ball, i % 2 == 0 ? 762 : 450, new(0, 5, 0), new((i % 2 == 0 ? 15000 : 600) + i, 0, 0), new(3, 0, 3), default, default, false, out _, out _)) c++; Console.WriteLine($"    瞄准一次 {Stopwatch.GetElapsedTime(aim0).TotalMilliseconds * 1000 / 4000:0.0} 微秒");
        // 打天上的：4000 米远、2500 米高、横着飞的飞机
        { var q = Shell("127", 25, 127, 1.316f, 792); Vector3 from = new(0, 10, 0), to = new(4000, 2500, 500), vt = new(-60, -5, 120); bool ok = SeaArc.Aim(q, 792, from, to, vt, new(8, 0, 8), default, false, out var v, out float tof); var p = from; var u0 = v + new Vector3(8, 0, 8); var b = new SeaArc.Body(q); int m = (int)(tof / .005f); for (int i = 0; i < m; i++) SeaArc.Step(ref p, ref u0, b, default, tof / m); float miss = Vector3.Distance(p, to + vt * tof); Ok(ok && miss < 3, $"打飞机：偏 {miss:0.0} 米，{tof:0.0} 秒"); }
    }
}
