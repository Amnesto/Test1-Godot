using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Era.Sim;

namespace Era.Bench;

// 每张图拿导出时记下的 600 个点、400 条视线核对，再测速度
static class LandTest
{
    public static int Run(string data)
    {
        var files = Directory.GetFiles(Path.Combine(data, "land"), "m*.land").Order().ToArray(); var sw = Stopwatch.StartNew(); long np = 0, by = 0, ys = 0, codes = 0, lv = 0, wet = 0, nq = 0, los = 0, wwq = 0, wwl = 0; var worst = new ConcurrentBag<(float, string)>(); int local = 0;
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 10 }, f =>
        {
            var d = LandData.Load(f); string id = Path.GetFileNameWithoutExtension(f), probe = Path.Combine(data, "local", "probe", id + ".json");
            // 六场推演保留原战场地形和碰撞，用原版同一地貌的采样点和视线复测。
            if (!File.Exists(probe) && ModernExtraTest.Sites.FirstOrDefault(s=>s.Index==d.N && s.Map==d.Id) is { Base: >0 } site)
                probe=Path.Combine(data,"local","probe",$"m{site.Base:000}.json");
            if (!File.Exists(probe) && PowderMapsTest.Maps.Any(m=>id==$"m{m.Num:000}" && m.Name==d.Id))
            {
                PowderMapsTest.Terrain(d);
                Interlocked.Increment(ref local); return;
            }
            if (!File.Exists(probe) && MedievalTest.Maps.Any(m=>id==$"m{m.Num:000}" && m.Name==d.Id))
            {
                MedievalTest.Terrain(d);
                Interlocked.Increment(ref local); return;
            }
            if (!File.Exists(probe) && (id, d.Id) is ("m138","彭城") or ("m139","垓下") or ("m140","夷陵") or ("m141","街亭"))
            {
                RrMapsTest.Terrain(d);
                Interlocked.Increment(ref local); return;
            }
            var s = new LandState(d); var pr = JsonDocument.Parse(File.ReadAllBytes(probe)).RootElement;
            foreach (var p in pr.GetProperty("P").EnumerateArray())
            {
                float x = p[0].GetSingle(), z = p[1].GetSingle(); Interlocked.Increment(ref np); if (MathF.Abs(s.Bare(x, z) - p[2].GetSingle()) > .005f) Interlocked.Increment(ref by); float e = MathF.Abs(s.Y(x, z) - p[3].GetSingle()); if (e > .02f) { Interlocked.Increment(ref ys); worst.Add((e, $"{d.Id} {x:f2},{z:f2} code {s.At(x, z)}")); }
                if (s.At(x, z) != p[4].GetInt32()) Interlocked.Increment(ref codes); float l = d.Level(x, z); bool hl = p[5].ValueKind == JsonValueKind.Number; if (hl != !float.IsNaN(l) || hl && MathF.Abs(l - p[5].GetSingle()) > .02f) Interlocked.Increment(ref lv); if (s.Wet(x, z) != (p[6].GetInt32() == 1)) Interlocked.Increment(ref wet);
            }
            foreach (var q in pr.GetProperty("Q").EnumerateArray()) { bool same = s.Los(q[0].GetSingle(), q[1].GetSingle(), 1.6f, q[2].GetSingle(), q[3].GetSingle(), 1.6f) == (q[4].GetInt32() == 1); Interlocked.Increment(ref nq); if (!same) Interlocked.Increment(ref los); if (d.Ww) { Interlocked.Increment(ref wwq); if (!same) Interlocked.Increment(ref wwl); } }
        });
        if (local>0) Console.WriteLine($"本地新增 {local} 张图没有网页样本，已单独核对营垒、村舍、植被和水系");
        Console.WriteLine($"网页对照 {files.Length-local} 张图，{sw.Elapsed.TotalSeconds:f1} 秒。{np} 个点：地形不符 {by}，站立高度不符 {ys}，地形码不符 {codes}，水面不符 {lv}，能否涉水不符 {wet}"); foreach (var w in worst.OrderByDescending(w => w.Item1).Take(6)) Console.WriteLine($"  差 {w.Item1:f3} 米 {w.Item2}");
        Console.WriteLine($"{nq} 条视线不符 {los}（{100.0 * los / nq:f2}%）；其中战壕地图 {wwq} 条不符 {wwl}（{100.0 * wwl / wwq:f2}%），古代地图规则改过，允许不同");
        // 速度
        var D = LandData.Load(files.First(f => f.Contains("m059"))); var S = new LandState(D); var r = new Random(1); int n = 400000; var a = new Vector3[n]; var b = new Vector3[n]; for (int i = 0; i < n; i++) { float x = (float)r.NextDouble() * 1100 - 550, z = (float)r.NextDouble() * 1100 - 550, g = (float)r.NextDouble() * 6.28f; a[i] = new(x, S.Y(x, z) + 1.5f, z); b[i] = a[i] + new Vector3(MathF.Sin(g) * 20, (float)r.NextDouble() * 2 - 1.2f, MathF.Cos(g) * 20); }
        sw.Restart(); int hit = 0; for (int i = 0; i < n; i++) if (S.Ray(a[i], b[i], out _)) hit++; Console.WriteLine($"20 米弹道：{sw.Elapsed.TotalMilliseconds * 1e3 / n:f2} 微秒一条，命中 {100.0 * hit / n:f0}%"); sw.Restart(); float t = 0; for (int i = 0; i < n; i++) t += S.Y(a[i].X, a[i].Z); Console.WriteLine($"高度查询：{sw.Elapsed.TotalMilliseconds * 1e6 / n:f0} 纳秒"); return by + codes + lv + wet > 0 ? 1 : 0;
    }
}
