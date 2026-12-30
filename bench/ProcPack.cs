using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Era.Io;

namespace Era.Bench;

// 火炮、载具、枪械、炮弹、飞机、树木。一个导出文件变成一个 .prc 包
static class ProcPack
{
    static byte[] J(JsonNode n) => Encoding.UTF8.GetBytes(n.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    static byte S(float v) => (byte)Math.Clamp((int)MathF.Round(MathF.Sqrt(MathF.Max(v, 0)) * 255), 0, 255);

    // B 通道：颜色开方 3 + 材质号 1；X 通道：u 四个半精度 + d 四个半精度
    static RMesh Rigid(Dump d, int i)
    {
        var P = d.Get<float>(i + "P"); var N = d.Get<sbyte>(i + "N"); var C = d.Get<float>(i + "C"); var U = d.Get<float>(i + "U"); var D = d.Get<float>(i + "D"); int n = P.Length / 3; var m = new RMesh { NX = 8, NB = 4, I = d.Get<int>(i + "I") }; m.SetPos(P); m.N = new ushort[n * 2]; m.X = new ushort[n * 8]; m.B = new byte[n * 4];
        for (int v = 0; v < n; v++) { var (a, b) = MeshTier.Oct(N[v * 4] / 127f, N[v * 4 + 1] / 127f, N[v * 4 + 2] / 127f, 10); m.N[v * 2] = a; m.N[v * 2 + 1] = b; for (int k = 0; k < 4; k++) { m.X[v * 8 + k] = BitConverter.HalfToUInt16Bits((Half)U[v * 4 + k]); m.X[v * 8 + 4 + k] = BitConverter.HalfToUInt16Bits((Half)D[v * 4 + k]); } for (int k = 0; k < 3; k++) m.B[v * 4 + k] = S(C[v * 4 + k]); m.B[v * 4 + 3] = (byte)MathF.Round(C[v * 4 + 3]); }
        m.Weld(); return m;
    }
    // 树：B 颜色 4；X uv 两个半精度
    static RMesh Tree(Dump d, int i)
    {
        var P = d.Get<float>(i + "P"); var N = d.Get<short>(i + "N"); var U = d.Get<float>(i + "U"); var C = d.Raw(i + "C"); int n = P.Length / 3; var m = new RMesh { NX = 2, NB = 4, I = d.Get<int>(i + "I"), B = C }; m.SetPos(P); m.N = new ushort[n * 2]; m.X = new ushort[n * 2]; for (int v = 0; v < n; v++) { var (a, b) = MeshTier.Oct(N[v * 4] / 32767f, N[v * 4 + 1] / 32767f, N[v * 4 + 2] / 32767f, 10); m.N[v * 2] = a; m.N[v * 2 + 1] = b; m.X[v * 2] = BitConverter.HalfToUInt16Bits((Half)U[v * 2]); m.X[v * 2 + 1] = BitConverter.HalfToUInt16Bits((Half)U[v * 2 + 1]); }
        m.Weld(); return m;
    }

    public static int Run(string src, string dst, int quality)
    {
        var o = Path.Combine(dst, "proc"); Directory.CreateDirectory(o); var files = Directory.GetFiles(Path.Combine(src, "proc"), "*.bin").Order().ToArray(); var sw = Stopwatch.StartNew(); long tot = 0; int fail = 0; var cat = new Dictionary<string, long>(); var lk = new object();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = 14 }, f =>
        {
            try
            {
                var id = Path.GetFileNameWithoutExtension(f); var d = new Dump(f); var parts = d.Json["parts"].AsArray(); bool tree = id.StartsWith("tree_"); var L = new List<RMesh>(); var seen = new Dictionary<string, int>();
                for (int i = 0; i < parts.Count; i++) { var m = tree ? Tree(d, i) : Rigid(d, i); var h = Convert.ToHexString(SHA1.HashData(RMesh.Join([m]))); if (!seen.TryGetValue(h, out int at)) { at = L.Count; L.Add(m); seen[h] = at; } var p = parts[i].AsObject(); p["m"] = at; p["tris"] = m.Tris; p.Remove("nv"); p.Remove("ni"); p.Remove("bad"); }
                d.Json.AsObject().Remove("tex"); var fo = Path.Combine(o, id + ".prc"); Pak.Write(fo, J(d.Json), [new("M", RMesh.Join(L))], quality); var back = RMesh.Split(Pak.Read(File.ReadAllBytes(fo)).Get("M")); for (int i = 0; i < L.Count; i++) if (!back[i].P.AsSpan().SequenceEqual(L[i].P) || !back[i].I.AsSpan().SequenceEqual(L[i].I) || !back[i].X.AsSpan().SequenceEqual(L[i].X) || !back[i].B.AsSpan().SequenceEqual(L[i].B)) throw new Exception("读回来不一样");
                long z = new FileInfo(fo).Length; lock (lk) { tot += z; var c = id.Split('_')[0]; cat[c] = cat.GetValueOrDefault(c) + z; }
            }
            catch (Exception e) { Interlocked.Increment(ref fail); Console.WriteLine(f + ": " + e.Message); }
        });
        foreach (var f in Directory.GetFiles(Path.Combine(src, "proc"), "*.json")) File.Copy(f, Path.Combine(o, Path.GetFileName(f)), true);
        Directory.CreateDirectory(Path.Combine(dst, "db")); File.Copy(Path.Combine(src, "data", "all.json"), Path.Combine(dst, "db", "game.json"), true);
        Console.WriteLine($"模型包 {files.Length} 失败 {fail}，共 {tot / 1048576.0:f1} MB：" + string.Join(" ", cat.Select(e => $"{e.Key} {e.Value / 1048576.0:f1}")) + $"，用时 {sw.Elapsed.TotalSeconds:f1} 秒"); return fail;
    }
}
