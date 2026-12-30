using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;

namespace Era.Bench;

public static partial class CrewAnim
{
    static Dictionary<string, string> _o; static string G(string k, string d) => _o.GetValueOrDefault(k, d); static float Gf(string k, float d) => _o.TryGetValue(k, out var s) ? F(s) : d; static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    public static int Run(string[] a)
    {
        _o = a.Skip(1).Select(s => s.Split('=', 2)).Where(s => s.Length == 2).ToDictionary(s => s[0], s => s[1]); return (a.Length > 0 ? a[0] : "") switch { "info" => Info(), "sheet" => SheetT(), "guns" => GunsT(), "try" => TryT(), "make" => MakeT(), _ => 1 };
    }
    static int Info() { _talk = true; Open(); if (_o.TryGetValue("cmp", out var cp)) { var B = AnimFile.Read(cp); foreach (var k in _an.Order) if (!B.Clips.TryGetValue(k, out var q)) Console.Write($"{k} é£è¾¹æ²¡æ; "); else if (!q.Raw.AsSpan().SequenceEqual(_an.Clips[k].Raw)) Console.Write($"{k} ä¸å; "); Console.WriteLine(); return 0; } if (_o.TryGetValue("clip", out var one)) { var f0 = Get(one)[(int)Gf("k", 0)]; for (int j = 0; j < NB; j++) Console.Write($"{BN[j]} {f0.P[j]:0.00}; "); Console.WriteLine(); return 0; } for (int j = 0; j < NB; j++) Console.Write($"{BN[j]} {RJ[j]:0.000}; "); Console.WriteLine(); foreach (var k in _an.Order) { var c = _an.Clips[k]; Console.Write($"{k} {c.S},{c.N},{c.Loop},{c.V:0.##},{c.T:0.##}; "); } Console.WriteLine($"共 {_an.Clips.Values.Sum(c => c.N)} 帧"); return 0; }

    // 画动作：m=动作:左:前:转[:错开几成],动作… gun=枪号 f=几帧 yaw pitch dist at=x:y:z
    static int SheetT()
    {
        Open(); int n = (int)Gf("f", 8), cw = (int)Gf("w", 220), ch = (int)Gf("h", 240); var sh = new Sheet((int)Gf("cols", n), cw, ch); var at = G("at", "0:.7:0").Split(':').Select(F).ToArray(); float gy = Gf("gy", 0), t0 = Gf("t0", 0), t1 = Gf("t1", 1);
        foreach (var row in G("m", "mgG:0:0:0").Split(';')) foreach (var yaw in G("yaw", ".7").Split(',').Select(F)) for (int k = 0; k < n; k++)
        {
            var v = new View(cw, ch); v.Cam(new(at[0], at[1], at[2]), Gf("dist", 4), yaw, Gf("pitch", .25f)); v.Ground(0); foreach (var q in row.Split(',')) { var p = q.Split(':'); var L = Get(p[0]); var c = _an.Clips[p[0]]; float x = t0 + (t1 - t0) * k / (c.Loop == 1 ? n : Math.Max(1, n - 1)) + (p.Length > 4 ? F(p[4]) : 0); x -= MathF.Floor(x) == x && x > 0 && c.Loop == 0 ? 0 : MathF.Floor(x); float fr = x * (c.Loop == 1 ? c.N : c.N - 1); v.Man(G("kind", "wb_crw"), L[Math.Min((int)MathF.Round(fr), c.N - 1) % c.N], F(p[1]), F(p[2]), F(p[3]), 0, G("tier", "l1")); }
            if (_o.TryGetValue("box", out var bx)) { var q = bx.Split(':').Select(F).ToArray(); v.Box(new(q[0], q[1], q[2]), new(q[3], q[4], q[5]), new(.5f, .42f, .3f)); }
            if (_o.ContainsKey("gun")) { if (gy > 0 && !_o.ContainsKey("nobox")) v.Box(new(-1, 0, -.45f), new(1, gy, .8f), new(.5f, .42f, .3f)); v.Gun(G("gun", ""), M3.Euler(Gf("gd", 0), Gf("gp", 0), Gf("gr", 0)), new(Gf("gx", 0), gy, Gf("gz", 0)), Gf("el", .03f), G("shut", "0") == "1", Gf("bx", 1)); } sh.Add(v);
        }
        sh.Save(G("out", "shots/crewanim.png")); return 0;
    }
    // 只在内存里做出来，画给自己看（参数同 sheet）
    static int TryT() { Open(); Make(); foreach (var (k, c) in _new) { _an.Clips[k] = c; if (!_an.Order.Contains(k)) _an.Order.Add(k); } return SheetT(); }
    static int MakeT() { Open(); if (_o.ContainsKey("idle")) Idle(); else Make(); foreach (var (k, c) in _new) { _an.Clips[k] = c; if (!_an.Order.Contains(k)) _an.Order.Add(k); } _an.Write(AnimPath); Console.WriteLine($"新做、重做 {_new.Count} 段 {_new.Values.Sum(c => c.N)} 帧；全组 {_an.Order.Count} 段 {_an.Clips.Values.Sum(c => c.N)} 帧，{new FileInfo(AnimPath).Length / 1e6:0.00} MB"); return 0; }
    // 所有轻家伙并排，侧面和正面，格子半米
    static int GunsT()
    {
        Open(); var ks = G("k", "wb_vic,wd_mg8,wf_hot,wu_brw,wr_max,xd_mg42,va_m2,vb_gpm,vr_dsk,zr_nsv,za_mk19,zr_ags,ww_stk,wd_mw,xu_81,xr_120,va_106,vr_b10,za_tow").Split(','); int cw = 260, ch = 200; var sh = new Sheet((int)Gf("cols", 6), cw, ch); foreach (var k in ks) { var g = GunOf(k); Vector3 lo = new(9), hi = new(-9); foreach (var (n, p) in g.Part) { var o = n is "top" or "tube" ? g.Pv : default; if (n is "wh" or "bcl") continue; foreach (var q in p.P) { lo = Vector3.Min(lo, q + o); hi = Vector3.Max(hi, q + o); } } Console.WriteLine($"{k,-8} 件 {string.Join(",", g.Part.Keys)} 轴 {g.Pv:0.00} 轮 {string.Join(" ", g.Wh.Select(w => $"{w:0.00}"))} 从 {lo:0.00} 到 {hi:0.00}"); foreach (float yaw in new[] { 1.5708f, .5f, 2.6f }) { var v = new View(cw, ch); v.Cam(new(0, .35f, 0), 3.4f, yaw, .2f); v.Ground(0, 1.5f); v.Gun(k, M3.Id, default, G("el", "") != "" ? Gf("el", 0) : .03f); sh.Add(v); } }
        sh.Save(G("out", "shots/guns.png")); return 0;
    }
}
