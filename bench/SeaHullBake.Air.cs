using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 飞机、直升机、导弹：读 tools/sea/bake/air.mjs 倒出来的临时文件，和船一样清理、补背面、减面、量化。用法：SeaHullBake 临时目录 air [键…] [q=] [par=] [out=]
public static partial class SeaHullBake
{
    static readonly float[] AirFine = [1, 4, 10, 25], AirUvs = [.002f, .006f, .015f, .04f]; static readonly int[] AirBits = [2, 5, 10, 14];
    static int Air(string dir, HashSet<string> keys, string[] a)
    {
        string to = SeaField.Arg(a, "out", Path.Combine(Paths.Data, "sea", "air")); Directory.CreateDirectory(to); int q = int.Parse(SeaField.Arg(a, "q", "11")), par = int.Parse(SeaField.Arg(a, "par", "4")), bad = 0, n = 0; long all = 0; var sw = Stopwatch.StartNew(); var say = new object();
        var files = Directory.GetFiles(dir, "*.raw").Where(f => keys.Count == 0 || keys.Contains(Path.GetFileNameWithoutExtension(f))).Order(StringComparer.Ordinal).ToArray(); if (SeaField.Arg(a, "rev", "0") == "1") Array.Reverse(files);
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = par }, f =>
        {
            string key = Path.GetFileNameWithoutExtension(f); try { string p = Path.Combine(to, key + ".prc"), s = One(new RawShip(f), p, q); long z = new FileInfo(p).Length; lock (say) { n++; all += z; Console.WriteLine($"  {key}：{z / 1024} KB {s}"); } }
            catch (Exception e) { lock (say) { bad++; Console.WriteLine($"  {key} 没烘成：{e}"); } }
        });
        Console.WriteLine($"烘了 {n} 种飞机和弹，坏 {bad}；共 {all / 1048576.0:0.00} MB，{sw.Elapsed.TotalSeconds:0} 秒"); return bad;
    }
    // 同一种零件的三角排在一起；船的那个排法先看零件号，这里零件号是铆钉板
    static Soup ByKind(Soup s) { int n = s.Tris; var ord = Enumerable.Range(0, n).ToArray(); int K(int t) { int v = s.I[t * 3]; return s.B[v * s.NB + ShipPack.Kind] << 16 | s.Num(v, ShipPack.Which); } Array.Sort(ord, (x, y) => K(x) != K(y) ? K(x).CompareTo(K(y)) : x.CompareTo(y)); var I = new int[n * 3]; for (int t = 0; t < n; t++) Array.Copy(s.I, ord[t] * 3, I, t * 3, 3); return new Soup { P = s.P, N = s.N, U = s.U, B = s.B, I = I, NU = s.NU, NB = s.NB }; }
    static string One(RawShip r, string path, int q)
    {
        var J = JsonNode.Parse(r.J.GetRawText()).AsObject(); int gone = 0, flip = 0, back = 0, turn = 0, dark = 0; var m0 = Clean(r.M["M0"], 40, ref gone, ref flip); int raw = m0.Tris; m0 = ByKind(Peep.Run(Sides.Run(m0, ref back, ref turn, ref dark, 1), 40, 1500, ref back));
        var bare = new Soup { P = m0.P, N = m0.N, U = m0.U, B = (byte[])m0.B.Clone(), I = m0.I, NU = m0.NU, NB = m0.NB }; for (int v = 0; v < bare.Verts; v++) bare.B[v * bare.NB + ShipPack.Part] = bare.B[v * bare.NB + ShipPack.Part + 1] = 0;
        bool small = m0.Tris < 4000; float[] k = small ? [.6f, .36f, .2f] : [.35f, .12f, .045f]; var M = new Soup[4]; M[0] = m0; var last = bare; var mask = new Mask(bare, 300, .02f); for (int i = 1; i < 4; i++) { var from = last; M[i] = last = ByKind(Alike(mask, Math.Max(small ? 60 : 300, (int)(m0.Tris * k[i - 1])), Math.Max(400, from.Tris * 9 / 10), c => Thin.Run(from, c, small ? 4 : 1), null, i < 3 ? .03f : .06f)); if (from.Tris < 3000 && mask.Off(last) > (i < 3 ? .04f : .08f)) M[i] = last = from; }
        float[] lo = [1e9f, 1e9f, 1e9f], hi = [-1e9f, -1e9f, -1e9f]; for (int v = 0; v < m0.Verts; v++) if (m0.B[v * m0.NB + ShipPack.Kind] is AirModel.Body or AirModel.Wing or AirModel.Boost) for (int c = 0; c < 3; c++) { lo[c] = MathF.Min(lo[c], m0.P[v * 3 + c]); hi[c] = MathF.Max(hi[c], m0.P[v * 3 + c]); }
        J["len"] ??= MathF.Round(hi[2] - lo[2], 2); J["span"] ??= MathF.Round(hi[0] - lo[0], 2); float len = J["len"].GetValue<float>(), st = Math.Clamp(len * 2.5e-5f, .0002f, .0006f); J["lo"] = Arr(lo, 3); J["hi"] = Arr(hi, 3); J["cnt"] = new JsonObject { ["m"] = new JsonArray([.. M.Select(m => (JsonNode)m.Tris)]), ["d"] = 0, ["back"] = back, ["turn"] = turn, ["gone"] = gone };
        var J2 = new JsonObject { ["v"] = 1 }; var uv = Range(M, 2); J2["uv"] = Arr(uv); var segs = new List<Pak.Seg> { new("M", RMesh.Join([.. M.Select((m, i) => Pack(m, uv, true, st * AirFine[i], AirUvs[i], AirBits[i]))])) };
        if (r.M.TryGetValue("D0", out var d) && d.Tris > 0) { var w = Range([d], 2); J2["mark"] = Arr(w); segs.Add(new("D", RMesh.Join([Pack(d, w, true, st, .002f, 2)]))); J["cnt"]["d"] = d.Tris; }
        J2["air"] = J; Pak.Write(path, Encoding.UTF8.GetBytes(J2.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })), segs, q);
        float span = J["span"]?.GetValue<float>() ?? 0; return $"三角 {string.Join('/', M.Select(m => m.Tris))} 标志 {d?.Tris ?? 0} 原 {raw} 补背面 {back} 翻面 {turn}  宽 {hi[0] - lo[0]:0.00}（该 {span:0.00}） 长 {hi[2] - lo[2]:0.00}（该 {len:0.00}） 高 {lo[1]:0.00}~{hi[1]:0.00}";
    }
}
