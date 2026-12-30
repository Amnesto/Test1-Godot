using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Era.Bench;

// 读浏览器导出的成品模型（见网页版 _bake.js）
public sealed class Baked
{
    public string K; public JsonElement H; public byte[] B; public int O;
    JsonDocument _d;
    public static Baked Load(string f)
    {
        var b = File.ReadAllBytes(f); int n = BitConverter.ToInt32(b, 0); var d = JsonDocument.Parse(new ReadOnlyMemory<byte>(b, 4, n));
        return new Baked { K = Path.GetFileNameWithoutExtension(f), H = d.RootElement, B = b, O = 4 + n, _d = d };
    }
    public ReadOnlySpan<byte> Raw(JsonElement e)
    {
        int o = e[0].GetInt32(), c = e[1].GetInt32(), s = e[2].GetString() switch { "f4" or "u4" => 4, "u2" or "i2" => 2, _ => 1 };
        return B.AsSpan(O + o, c * s);
    }
    public float[] F(JsonElement e)
    {
        var r = Raw(e); int c = e[1].GetInt32(); var o = new float[c];
        switch (e[2].GetString())
        {
            case "f4": MemoryMarshal.Cast<byte, float>(r).CopyTo(o); break;
            case "i2": { var q = MemoryMarshal.Cast<byte, short>(r); for (int i = 0; i < c; i++) o[i] = q[i] / 32767f; break; }
            case "i1": { var q = MemoryMarshal.Cast<byte, sbyte>(r); for (int i = 0; i < c; i++) o[i] = q[i] / 127f; break; }
            default: throw new Exception("类型 " + e[2].GetString());
        }
        return o;
    }
    public int[] Ix(JsonElement e)
    {
        var r = Raw(e); int c = e[1].GetInt32(); var o = new int[c];
        if (e[2].GetString() == "u4") MemoryMarshal.Cast<byte, int>(r).CopyTo(o); else { var q = MemoryMarshal.Cast<byte, ushort>(r); for (int i = 0; i < c; i++) o[i] = q[i]; }
        return o;
    }

    // 各兵种之间有多少零件是一模一样的（脸、手、靴子、枪）：按相连的块取哈希
    public static int Stat(string dir)
    {
        var files = Directory.GetFiles(dir, "*.bin"); long tris = 0, uniq = 0, comps = 0; var seen = new ConcurrentDictionary<ulong, int>(); var per = new ConcurrentDictionary<string, (long t, long u)>(); var texU = new ConcurrentDictionary<string, byte>();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 8 }, f =>
        {
            var b = Load(f);
            foreach (var t in b.H.GetProperty("tiers").EnumerateArray())
            {
                var name = t.GetProperty("name").GetString(); if (name[0] != 'k') continue;
                var at = t.GetProperty("at"); var P = MemoryMarshal.Cast<byte, float>(b.Raw(at.GetProperty("position"))); var C = b.Raw(at.GetProperty("color")); var ix = b.Ix(t.GetProperty("ix")); int nv = P.Length / 3;
                var p = new int[nv]; for (int i = 0; i < nv; i++) p[i] = i;
                int Find(int i) { while (p[i] != i) i = p[i] = p[p[i]]; return i; }
                for (int i = 0; i < ix.Length; i += 3) { int a = Find(ix[i]), c = Find(ix[i + 1]); p[a] = c; a = Find(ix[i + 2]); p[a] = Find(c); }
                var hash = new Dictionary<int, (ulong h, int n)>();
                for (int i = 0; i < ix.Length; i += 3)
                {
                    int r = Find(ix[i]); hash.TryGetValue(r, out var q); if (q.n == 0) q.h = 14695981039346656037UL;
                    for (int j = 0; j < 3; j++) { int v = ix[i + j]; for (int m = 0; m < 3; m++) { q.h = (q.h ^ (ulong)(uint)(int)MathF.Round(P[v * 3 + m] * 20000)) * 1099511628211UL; } q.h = (q.h ^ BitConverter.ToUInt32(C.Slice(v * 4, 4))) * 1099511628211UL; }
                    hash[r] = (q.h, q.n + 1);
                }
                long tt = 0, uu = 0; foreach (var (h, n) in hash.Values) { tt += n; Interlocked.Increment(ref comps); if (seen.TryAdd(h, n)) uu += n; }
                Interlocked.Add(ref tris, tt); Interlocked.Add(ref uniq, uu); per.AddOrUpdate(name, (tt, uu), (_, o) => (o.t + tt, o.u + uu));
            }
        });
        Console.WriteLine($"{files.Length} 个兵种，块 {comps}，三角 {tris / 1e6:F1} M，去重后 {uniq / 1e6:F1} M"); foreach (var (k, v) in per) Console.WriteLine($"  {k}: {v.t / 1e6:F1} M -> {v.u / 1e6:F1} M");
        return 0;
    }
}
