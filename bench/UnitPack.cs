using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Era.Io;

namespace Era.Bench;

// 浏览器导出的成品 → 游戏用的兵种包
public static class UnitPack
{
    static MeshTier Tier(Baked b, JsonElement t)
    {
        var at = t.GetProperty("at"); var P = b.F(at.GetProperty("position")); int n = P.Length / 3; var o = new MeshTier { Name = t.GetProperty("name").GetString(), Verts = n, P = new ushort[n * 3], N = new ushort[n * 2], U = new ushort[n * 2], C = new byte[n * 4], J = new byte[n * 4], W = new byte[n * 4], M = new byte[n * 4], I = b.Ix(t.GetProperty("ix")) };
        var bad = new HashSet<int>(); for (int i = 0; i < n; i++) if (!float.IsFinite(P[i * 3] + P[i * 3 + 1] + P[i * 3 + 2])) { bad.Add(i); P[i * 3] = P[i * 3 + 1] = P[i * 3 + 2] = 0; }
        if (bad.Count > 0) { int was = o.I.Length; var I = new List<int>(); for (int i = 0; i < was; i += 3) if (!bad.Contains(o.I[i]) && !bad.Contains(o.I[i + 1]) && !bad.Contains(o.I[i + 2])) I.AddRange([o.I[i], o.I[i + 1], o.I[i + 2]]); o.I = I.ToArray(); Console.WriteLine($"{b.K} {o.Name}: 坏顶点 {bad.Count}，去掉三角 {(was - o.I.Length) / 3}"); }
        for (int c = 0; c < 3; c++) { float lo = 1e9f, hi = -1e9f; for (int i = 0; i < n; i++) { float v = P[i * 3 + c]; lo = MathF.Min(lo, v); hi = MathF.Max(hi, v); } o.Min[c] = lo; o.Ext[c] = MathF.Max(hi - lo, 1e-6f); for (int i = 0; i < n; i++) o.P[i * 3 + c] = (ushort)MathF.Round((P[i * 3 + c] - lo) / o.Ext[c] * 65535); }
        var ne = at.GetProperty("normal"); var N = b.F(ne); int ns = ne[3].GetInt32(); for (int i = 0; i < n; i++) (o.N[i * 2], o.N[i * 2 + 1]) = MeshTier.Oct(N[i * ns], N[i * ns + 1], N[i * ns + 2], MeshCodec.NB);
        var ue = at.GetProperty("uv"); if (ue[2].GetString() != "u2") throw new Exception("贴图坐标类型 " + ue[2]); System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(b.Raw(ue)).CopyTo(o.U);
        void B4(string k, byte[] dst, uint def) { if (!at.TryGetProperty(k, out var e)) { for (int i = 0; i < n; i++) BitConverter.TryWriteBytes(dst.AsSpan(i * 4), def); return; } if (e[2].GetString() != "u1") throw new Exception(k + " 类型 " + e[2]); var r = b.Raw(e); int s = e[3].GetInt32(); for (int i = 0; i < n; i++) for (int c = 0; c < s; c++) dst[i * 4 + c] = r[i * s + c]; }
        B4("color", o.C, 0xffffffff); B4("aJ", o.J, 0); B4("aW", o.W, 255); B4("aM", o.M, 0xff000000);
        // 没用到的骨骼号清零，压得更小
        for (int i = 0; i < n * 4; i++) if (o.W[i] == 0) o.J[i] = 0;
        return o;
    }

    public static int Run(string bake, string web, string data, int q, string only)
    {
        var ou = Directory.CreateDirectory(Path.Combine(data, "units")).FullName; var of = Directory.CreateDirectory(Path.Combine(data, "fine")).FullName;
        var files = Directory.GetFiles(bake, "*.bin").Where(f => only == null || Path.GetFileName(f).StartsWith(only)).ToArray(); var err = new ConcurrentBag<string>(); long a = 0, c = 0, tex = 0; var tier = new ConcurrentDictionary<string, long>(); int done = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 12 }, f =>
        {
            var k = Path.GetFileNameWithoutExtension(f);
            try
            {
                var b = Baked.Load(f); var h = JsonNode.Parse(b.H.GetRawText()).AsObject(); JsonNode pl = null;
                foreach (var t in h["tiers"].AsArray()) if (t["ud"]?["pl"] is JsonNode p) pl = p.DeepClone();
                bool stk = h["tiers"].AsArray().Any(t => t["ud"]?["stk"] != null); h.Remove("tiers"); h.Remove("dyed"); if (pl != null) h["pl"] = pl; if (stk) h["stk"] = 1; var js = Encoding.UTF8.GetBytes(h.ToJsonString());
                var main = new List<(string, byte[])>(); var fine = new List<(string, byte[])>();
                foreach (var t in b.H.GetProperty("tiers").EnumerateArray()) { var m = Tier(b, t); MeshCodec.Weld(m); var e = MeshCodec.Encode(m, q); (m.Name == "k1" ? fine : main).Add((m.Name, e)); tier.AddOrUpdate(m.Name, e.Length, (_, o) => o + e.Length); Check(m, e); }
                if (b.H.TryGetProperty("size", out _))
                {
                    using var d = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(web, "units", k + ".json"))); var r = d.RootElement; byte[] col = b.H.TryGetProperty("dyed", out var dy) ? b.Raw(dy).ToArray() : r[2].GetBytesFromBase64(), nor = r[3].GetBytesFromBase64(); main.Add(("c", col)); main.Add(("n", nor)); Interlocked.Add(ref tex, col.Length + nor.Length);
                }
                var p1 = Path.Combine(ou, k + ".u"); UnitFile.Write(p1, js, main); Interlocked.Add(ref a, new FileInfo(p1).Length); if (fine.Count > 0) { var p2 = Path.Combine(of, k + ".u"); UnitFile.Write(p2, js, fine); Interlocked.Add(ref c, new FileInfo(p2).Length); }
                Interlocked.Increment(ref done);
            }
            catch (Exception e) { err.Add(k + ": " + e.Message); }
        });
        Console.WriteLine($"{done}/{files.Length}  基本包 {a / 1e6:F0} MB（贴图 {tex / 1e6:F0}）  精细包 {c / 1e6:F0} MB  {sw.Elapsed.TotalSeconds:F0} s"); foreach (var (k, v) in tier.OrderBy(x => x.Key)) Console.WriteLine($"  {k} {v / 1e6:F1} MB"); foreach (var e in err.Take(20)) Console.WriteLine("ERR " + e); return err.IsEmpty ? 0 : 1;
    }

    // 压完立刻解开比一遍
    static void Check(MeshTier m, byte[] e)
    {
        var d = MeshCodec.Decode(e, m.Name); if (d.Verts != m.Verts || !d.I.AsSpan().SequenceEqual(m.I) || !d.P.AsSpan().SequenceEqual(m.P) || !d.N.AsSpan().SequenceEqual(m.N) || !d.U.AsSpan().SequenceEqual(m.U) || !d.C.AsSpan().SequenceEqual(m.C) || !d.J.AsSpan().SequenceEqual(m.J) || !d.W.AsSpan().SequenceEqual(m.W) || !d.M.AsSpan().SequenceEqual(m.M)) throw new Exception("解开后对不上 " + m.Name);
    }
}
