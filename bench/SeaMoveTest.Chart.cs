using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 在 101 张真海图上问路、开船
public static partial class SeaMoveTest
{
    static readonly string[] EraKeys = [.. GameDb.Get.SeaEras.Select(e => e.Key)];
    static string ShipFor(string era, int k) { int i = Array.IndexOf(EraKeys, era), nap = Array.IndexOf(EraKeys, "nap"), acw = Array.IndexOf(EraKeys, "acw"), ww = Array.IndexOf(EraKeys, "ww"), w2 = Array.IndexOf(EraKeys, "w2"), in_ = Array.IndexOf(EraKeys, "in"); return i < 0 ? "t_74" : i < in_ && i < 9 && i < nap - 4 ? "t_olym" : i <= nap ? "t_74" : i <= acw + 1 ? "t_war" : i <= ww ? k % 2 == 0 ? "t_yash" : "t_tbd" : k % 3 == 0 ? "t_iowa" : "t_flet"; }

    // 一张图上从 a 出发，照格子一格一格漫过去，到每一格最少几米（只走水深够的）
    static float[] Fill(SeaMap m, float need, float room, SeaRoads rd, float ax, float az)
    {
        int w = m.N + 1; var d = new float[w * w]; Array.Fill(d, 1e9f); var q = new PriorityQueue<int, float>(); int i0 = (int)MathF.Round((ax + m.W) / m.Cell), j0 = (int)MathF.Round((az + m.W) / m.Cell), o0 = j0 * w + i0; d[o0] = 0; q.Enqueue(o0, 0);
        while (q.TryDequeue(out int o, out float v)) { if (v > d[o]) continue; int i = o % w, j = o / w; for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) { int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= w || b >= w || di == 0 && dj == 0) continue; int p = b * w + a; if (rd.Far(-m.W + a * m.Cell, -m.W + b * m.Cell) <= room) continue; float t = v + m.Cell * MathF.Sqrt(di * di + dj * dj); if (t < d[p] - .01f) { d[p] = t; q.Enqueue(p, t); } } }
        return d;
    }
    static void Voyage()
    {
        Setup(); int stuck = 0, sum = 0, noway = 0, wrong = 0, asks = 0, bump = 0, arrive = 0; double build = 0, most = 0; float worst = 0; string who = ""; long askT = 0;
        foreach (var line in Lines)
        {
            var (d, r, era, _) = Ref(line); if (d.Land.Length == 0) continue; d.WindKt = 14; d.SwellH = .6f; d.SwellL = 50; SeaDb.Get.Map[d.Key] = d; string[] ty = [.. Enumerable.Range(0, 8).Select(k => ShipFor(era, k))]; var t = new Tank(r, d.Key, 0, ty);
            var map = t.B.Map; var sw = Stopwatch.StartNew(); var rd = new SeaRoads(map, 1.45f * t.S.H.Dr + .8f); double ms = sw.Elapsed.TotalMilliseconds; build += ms; most = Math.Max(most, ms); var rnd = new Rand(77, 0, d.Year, Use.SeaMove, 92);
            (float, float) Pick(SeaShip s) { for (int i = 0; i < 400; i++) { float a = rnd.R(0, C.TAU), q = MathF.Sqrt(rnd.F()) * r * .85f, x = MathF.Sin(a) * q, z = MathF.Cos(a) * q; if (map.Depth(x, z) > 1.5f * s.H.Dr + 1 && s.Roads.Far(x, z) > .5f * s.H.L) return (x, z); } return (0, 0); }
            // 问路：和一格一格漫出来的最短路比
            for (int k = 0; k < 3; k++) { var (ax, az) = Pick(t.S); var f = Fill(map, rd.Need, 60, rd, ax, az); for (int j = 0; j < 12; j++) { var (bx, bz) = Pick(t.S); float real = f[(int)MathF.Round((bz + map.W) / map.Cell) * (map.N + 1) + (int)MathF.Round((bx + map.W) / map.Cell)]; long t0 = Stopwatch.GetTimestamp(); bool ok = rd.Path(ax, az, bx, bz, .3f * t.S.H.L, out _, out float left); askT += Stopwatch.GetTimestamp() - t0; asks++; if (real > 1e8f) continue; if (!ok) { noway++; if (noway < 12) Console.WriteLine($"    {d.Key} 问不到路：({ax:0},{az:0}) → ({bx:0},{bz:0}) 实际 {real:0} 米"); } else if (left > real * 1.35f + 300) { wrong++; Console.WriteLine($"    绕远 {d.Key} ({ax:0},{az:0}) → ({bx:0},{bz:0}) 实际 {real:0} 问到 {left:0}，路口 {rd.Nodes} 格 {map.Cell:0} 水道格 {2 * MathF.Min(map.W, r * 1.33f) / 160:0} 半径 {r:0}"); } if (ok && left / MathF.Max(500, real) > worst) { worst = left / MathF.Max(500, real); who = d.Key; } } }
            var go = new (float x, float z)[8]; for (int i = 0; i < 8; i++) { var s = t.B.Ships[i]; for (int g = 0; g < 50; g++) { (s.P.X, s.P.Z) = Pick(s); bool far = true; for (int j = 0; j < i; j++) if (s.To(t.B.Ships[j]) < s.H.L + 200) far = false; if (far) break; } go[i] = Pick(s); s.P.Dir = SeaM.Head(s.P.X, s.P.Z, go[i].x, go[i].z); s.Plan.HasGo = true; s.Plan.Pace = SpeedP.Auto; s.Plan.Speed = .8f * MathF.Max(s.Keel.Vm, s.Keel.VSail); t.Run(s.Plan.Speed / SeaC.Knot * .7f, s.P.Dir, i); s.SailTo = 1; }
            t.Open(); foreach (var s in t.B.Ships) s.A = new Axes(s.P); t.Go(900, s => { if ((t.B.Tick + s.Id) % 20 != 0) return; int i = s.Id; t.M.Path(s, go[i].x, go[i].z, out s.Plan.Dir, out float left); if (left < 3 * s.H.L) { go[i] = Pick(s); arrive++; } }, think: true, touch: true);
            int g0 = t.Ev.Count(e => e.T == EvT.Aground), b0 = t.Ev.Count(e => e.T is EvT.Bump or EvT.Ram), st = t.B.Ships.Count(s => s.Way.Aground); sum += g0; bump += b0; stuck += st; if (g0 > 0 && sum < 40) Console.WriteLine($"    {d.Key} {ty[0]} 搁浅 {g0} 次，还搁着 {st} 条：{string.Join(' ', t.Ev.Where(e => e.T == EvT.Aground).Take(4).Select(e => $"#{e.A}@{e.Time:0}秒 ({e.P.X:0},{e.P.Z:0}) {e.F:0.0}米/秒"))}");
        }
        Ok(noway == 0, $"有 {noway} 处明明走得通却说不通"); Ok(wrong <= 5, $"{asks} 次问路有 {wrong} 次绕远三成半"); Ok(sum <= 6, $"720 条船开十五分钟搁浅 {sum} 次"); Ok(bump <= 4, $"相撞 {bump} 次"); Ok(arrive > 250, $"只到了 {arrive} 个地方"); Ok(most < 60, $"水道图最慢 {most:0} 毫秒"); Ok(askT * 1e6 / Stopwatch.Frequency / asks < 15, "问一次路太慢");
        Console.WriteLine($"    水道图平均 {build / 90:0.0} 毫秒，最慢 {most:0}；问路 {asks} 次每次 {askT * 1e6 / Stopwatch.Frequency / asks:0.0} 微秒，不通 {noway}，绕远三成半 {wrong}，最绕 {worst:0.00} 倍（{who}）；开船：搁浅 {sum} 次，十五分钟后还搁着 {stuck} 条（共 720 条），相撞 {bump} 次，到过 {arrive} 个地方");
    }

    // 航行这一组一步花多少：200 条船，引水、走、碰分开量，都是一个线程算的（正式打仗时前两样分到各个线程上）
    static void Cost()
    {
        foreach (var (c, name) in new[] { (SeaField.Big(8, 200, "bz", "rr", "dis", "syw", "nap", "bx", "ww", "c8"), "八方八个年代"), (SeaField.Big(2, 112, "nap"), "两方风帆"), (SeaField.Big(8, 200, "w2"), "八方二战") })
        {
            var b = SeaField.Make(c); if (b.Sys.Motion is not Motion m) return; SeaField.Run(b, 60); var o = new SeaOut(); long think = 0, move = 0, touch = 0, a0 = 0, al = 0; const int n = 400; for (int i = 0; i < n; i++) { b.Step(); b.Events.Clear(); a0 = GC.GetAllocatedBytesForCurrentThread(); long t0 = Stopwatch.GetTimestamp(); foreach (var s in b.Ships) if (s.Alive) m.Think(s, o); long t1 = Stopwatch.GetTimestamp(); foreach (var s in b.Ships) if (s.Here) m.Move(s, o); long t2 = Stopwatch.GetTimestamp(); m.Touch(); long t3 = Stopwatch.GetTimestamp(); think += t1 - t0; move += t2 - t1; touch += t3 - t2; if (i > 50) al += GC.GetAllocatedBytesForCurrentThread() - a0; o.Ev.Clear(); o.Harm.Clear(); }
            double k = 1e3 / Stopwatch.Frequency / n; Console.WriteLine($"    {name} {b.Ships.Length} 条：引水 {think * k:0.000} 毫秒，走 {move * k:0.000}，碰 {touch * k:0.000}；分配 {al} 字节"); Ok((think + move) * k / 6 + touch * k < .4, $"{name}：一步 {(think + move) * k:0.00} + {touch * k:0.00} 毫秒"); Ok(al == 0, $"{name}：航行分配了 {al} 字节");
        }
    }

    // 网页版自己的航行代码（nv_sim.move、nv_ai.goto、pilot）在 Node 里离线跑出来的。网页船速是真速的两倍（MV=2），所以它的秒数乘二再比
    static readonly (string map, string ship, float ax, float az, float bx, float bz, float from, float kt, float sec)[] WebRun = [("syw:基伯龙湾", "t_74", -1500, -1500, 1500, 1800, 290, 21, 799.75f), ("tyw:科尔贝格海德", "t_74", -1500, -1500, 1500, 1500, 250, 11, 1048), ("in:利萨", "t_war", -2500, 1500, 2500, -1500, 315, 12, 449.75f), ("in:下关海峡", "t_war", 2500, 1500, -2500, -2000, 80, 6, 469.75f), ("bx:马尼拉湾", "t_war", 3500, 3000, -3500, -3000, 60, 5, 703)];
    static void Web()
    {
        Setup(); foreach (var (map, ship, ax, az, bx, bz, from, kt, sec) in WebRun)
        {
            var (d, r, _, _) = Ref(Lines.First(q => q.StartsWith(map.Replace(':', '|') + "|"))); d.WindKt = kt; d.WindFrom = from; d.SwellH = .8f; d.SwellL = 60; SeaDb.Get.Map[d.Key] = d; var t = new Tank(r, d.Key, 0, [ship]); var s = t.S; s.P.X = ax; s.P.Z = az; t.Run(2, SeaM.Head(ax, az, bx, bz)); s.Plan.HasGo = true; s.Plan.Pace = SpeedP.Full; s.Plan.Speed = 30; s.A = new Axes(s.P); t.B.Wind = t.Wind; float T = 0; s.NoGo = 1.17f; s.SailTo = 1;
            for (int i = 0; i < 400 && T == 0; i++) t.Go(10, q => { if (t.B.Tick % 20 == 0) t.M.Path(q, bx, bz, out q.Plan.Dir, out _); if (T == 0 && M0.Hyp(q.P.X - bx, q.P.Z - bz) < 150) T = t.B.T; }, think: true);
            Console.WriteLine($"    {map} {ship} 风 {from:0} 度 {kt} 节：{T:0} 秒，网页 {sec:0} 秒 × 2 = {sec * 2:0}，{T / sec / 2:0.00} 倍；搁浅 {t.Ev.Count(e => e.T == EvT.Aground)}"); Ok(T > 0 && T < sec * 2 * 1.25f && T > sec * .8f, $"{map} 走了 {T:0} 秒，网页版 {sec * 2:0}");
        }
    }
}
