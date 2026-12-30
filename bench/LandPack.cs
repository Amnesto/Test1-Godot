using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Era.Io;

namespace Era.Bench;

// 浏览器导出的临时文件：ERL0 + JSON（含 chunks 目录）+ 按 4 字节对齐的数据
public sealed class Dump
{
    public JsonNode Json; readonly byte[] _b; readonly int _o; readonly Dictionary<string, (int o, int n)> _c = [];
    public Dump(string f) { _b = File.ReadAllBytes(f); if (Encoding.ASCII.GetString(_b, 0, 4) != "ERL0") throw new Exception("不是导出文件 " + f); int j = BitConverter.ToInt32(_b, 4); Json = JsonNode.Parse(Encoding.UTF8.GetString(_b, 8, j)); _o = 8 + j; foreach (var (k, v) in Json["chunks"].AsObject()) _c[k] = ((int)v[0], (int)v[1]); Json.AsObject().Remove("chunks"); }
    public bool Has(string k) => _c.ContainsKey(k);
    public byte[] Raw(string k) { var (o, n) = _c[k]; return _b.AsSpan(_o + o, n).ToArray(); }
    public T[] Get<T>(string k) where T : unmanaged => MemoryMarshal.Cast<byte, T>(Raw(k)).ToArray();
}

static class LandPack
{
    static byte[] J(JsonNode n) => Encoding.UTF8.GetBytes(n.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    // 房屋一件一件切出来，剩下的（栅栏、桥、矮墙）按格子各成一件。B 通道：颜色 3 + 遮蔽 1 + 贴图层、粗糙、标记、积雪；X 通道：uv 两个 16 位，按件量化
    static (List<RMesh> L, JsonArray dir) Parts(Dump d, string pre, JsonArray cells, JsonArray recs)
    {
        var L = new List<RMesh>(); var dir = new JsonArray(); for (int c = 0; c < cells.Count; c++)
        {
            var q = pre + c; var P = d.Get<float>(q + "P"); var N = d.Get<sbyte>(q + "N"); var U = d.Get<float>(q + "U"); var C = d.Raw(q + "C"); var La = d.Raw(q + "L"); var I = d.Get<int>(q + "I"); var used = new bool[I.Length / 3];
            void Add(int rec, List<int> tri)
            {
                if (tri.Count == 0) return; var map = new Dictionary<int, int>(); var vs = new List<int>(); var idx = new int[tri.Count]; for (int i = 0; i < idx.Length; i++) { if (!map.TryGetValue(tri[i], out int v)) { v = vs.Count; vs.Add(tri[i]); map[tri[i]] = v; } idx[i] = v; }
                int n = vs.Count; var m = new RMesh { NX = 2, NB = 8 }; var p = new float[n * 3]; for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) p[i * 3 + k] = P[vs[i] * 3 + k]; m.SetPos(p); m.N = new ushort[n * 2]; m.X = new ushort[n * 2]; m.B = new byte[n * 8]; m.I = idx; float u0 = 1e9f, u1 = -1e9f, v0 = 1e9f, v1 = -1e9f; foreach (int v in vs) { u0 = MathF.Min(u0, U[v * 2]); u1 = MathF.Max(u1, U[v * 2]); v0 = MathF.Min(v0, U[v * 2 + 1]); v1 = MathF.Max(v1, U[v * 2 + 1]); }
                float du = MathF.Max(u1 - u0, 1e-5f), dv = MathF.Max(v1 - v0, 1e-5f); for (int i = 0; i < n; i++) { int v = vs[i]; var (a, b) = MeshTier.Oct(N[v * 4] / 127f, N[v * 4 + 1] / 127f, N[v * 4 + 2] / 127f, 10); m.N[i * 2] = a; m.N[i * 2 + 1] = b; m.X[i * 2] = (ushort)MathF.Round((U[v * 2] - u0) / du * 65535); m.X[i * 2 + 1] = (ushort)MathF.Round((U[v * 2 + 1] - v0) / dv * 65535); for (int k = 0; k < 4; k++) { m.B[i * 8 + k] = C[v * 4 + k]; m.B[i * 8 + 4 + k] = La[v * 4 + k]; } }
                m.Weld(); L.Add(m); dir.Add(new JsonArray(rec, c, R(u0), R(v0), R(du), R(dv)));
            }
            for (int r = 0; r < recs.Count; r++) { if ((int)recs[r][3] != c) continue; int a = (int)recs[r][6], b = (int)recs[r][7]; var t = new List<int>(b - a); for (int i = a; i < b; i++) t.Add(I[i]); for (int i = a / 3; i < b / 3; i++) used[i] = true; Add(r, t); }
            var rest = new List<int>(); for (int i = 0; i < used.Length; i++) if (!used[i]) { rest.Add(I[i * 3]); rest.Add(I[i * 3 + 1]); rest.Add(I[i * 3 + 2]); }
            Add(-1, rest);
        }
        return (L, dir);
    }
    static float R(float v) => MathF.Round(v * 1e4f) / 1e4f;

    public static int Run(string src, string dst, int quality, string only)
    {
        Directory.CreateDirectory(Path.Combine(dst, "land")); var files = Directory.GetFiles(Path.Combine(src, "land"), "m*.bin").Order().ToArray(); if (only != null) files = files.Where(f => Path.GetFileName(f).StartsWith("m" + only)).ToArray(); var sw = Stopwatch.StartNew(); long sim = 0, vis = 0, bld = 0; long t0 = 0, t1 = 0, vtx = 0; var index = new JsonArray(); var rows = new JsonNode[files.Length]; int fail = 0;
        Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = 12 }, fi =>
        {
            try
            {
                var d = new Dump(files[fi]); var j = d.Json.AsObject(); var id = Path.GetFileNameWithoutExtension(files[fi]); var recs = j["recs"].AsArray(); var recs1 = j["recs1"].AsArray();
                var (L0, d0) = Parts(d, "a", j["mesh0"].AsArray(), recs); var (L1, d1) = Parts(d, "b", j["mesh1"].AsArray(), recs1);
                var bj = new JsonObject { ["id"] = j["id"].DeepClone(), ["parts0"] = d0, ["parts1"] = d1, ["recs"] = recs.DeepClone(), ["keys"] = j["keys"].DeepClone(), ["smoke"] = j["smoke"]?.DeepClone(), ["camp"] = j["camp"]?.DeepClone(), ["mills"] = j["mills"]?.DeepClone() };
                foreach (var k in new[] { "recs", "recs1", "mesh0", "mesh1", "keys", "smoke", "camp", "mills" }) j.Remove(k);
                var H = d.Get<float>("HGT"); float lo = H.Min(), hi = H.Max(), kq = 65535 / MathF.Max(hi - lo, 1e-3f); var hq = new ushort[H.Length]; for (int i = 0; i < H.Length; i++) hq[i] = (ushort)MathF.Round((H[i] - lo) * kq); j["lo"] = lo; j["hi"] = hi;
                var seg = new List<Pak.Seg> { new("HGT", Pak.Bytes(hq), 2, 515), new("GCOD", d.Raw("GCOD"), 0, 350), new("CROP", d.Raw("CROP"), 1, 350), new("TREE", d.Raw("TREE")), new("BUSH", d.Raw("BUSH")), new("TRNK", d.Raw("TRNK")), new("ROCK", d.Raw("ROCK")) };
                /* 离水多远、弹坑翻耕程度：规则也要用 */
                var c16 = d.Get<short>("CH16"); var c8 = d.Raw("CHU8"); int n2 = 350 * 350; seg.Add(new("WATR", Pak.Bytes(c16.AsSpan(n2, n2).ToArray()), 2, 350)); if (d.Has("DETL")) { seg.Add(new("CHRN", c8.AsSpan(3 * n2, n2).ToArray(), 1, 350)); seg.Add(new("DETL", d.Raw("DETL"), 2, 2400)); seg.Add(new("WIRE", d.Raw("WIRE"))); seg.Add(new("TGRD", d.Raw("TGRD"))); }
                var probe = j["probe"].DeepClone(); j.Remove("probe"); var f1 = Path.Combine(dst, "land", id + ".land"); Pak.Write(f1, J(j), seg, quality);
                Directory.CreateDirectory(Path.Combine(src, "probe")); File.WriteAllBytes(Path.Combine(src, "probe", id + ".json"), J(probe));
                /* 只给画面用的 */
                var vs = new List<Pak.Seg> { new("ROAD", Pak.Bytes(c16.AsSpan(0, n2).ToArray()), 2, 350), new("WOOD", Pak.Bytes(c16.AsSpan(2 * n2, n2).ToArray()), 2, 350), new("BOG", Pak.Bytes(c16.AsSpan(3 * n2, n2).ToArray()), 2, 350), new("YARD", Pak.Bytes(c16.AsSpan(4 * n2, n2).ToArray()), 2, 350), new("PAD", Pak.Bytes(c16.AsSpan(5 * n2, n2).ToArray()), 2, 350), new("BUSHC", c8.AsSpan(0, n2).ToArray(), 1, 350), new("ROCKC", c8.AsSpan(n2, n2).ToArray(), 1, 350), new("ICE", c8.AsSpan(2 * n2, n2).ToArray(), 1, 350), new("FART", d.Raw("FART")), new("PLAN", d.Raw("PLAN")), new("H0", RMesh.Join(L0)), new("H1", RMesh.Join(L1)) };
                var f2 = Path.Combine(dst, "land", id + ".view"); Pak.Write(f2, J(bj), vs, quality); var bk = Pak.Read(File.ReadAllBytes(f2)); var q0 = RMesh.Split(bk.Get("H0")); if (q0.Length != L0.Count || q0.Where((m, i) => !m.P.AsSpan().SequenceEqual(L0[i].P) || !m.I.AsSpan().SequenceEqual(L0[i].I) || !m.B.AsSpan().SequenceEqual(L0[i].B) || !m.X.AsSpan().SequenceEqual(L0[i].X)).Any()) throw new Exception("读回来不一样"); var h2 = Pak.Read(File.ReadAllBytes(f1)).Get<ushort>("HGT"); if (!h2.AsSpan().SequenceEqual(hq)) throw new Exception("高度读回来不一样");
                Interlocked.Add(ref sim, new FileInfo(f1).Length); Interlocked.Add(ref vis, new FileInfo(f2).Length); Interlocked.Add(ref t0, L0.Sum(m => (long)m.Tris)); Interlocked.Add(ref t1, L1.Sum(m => (long)m.Tris)); Interlocked.Add(ref vtx, L0.Sum(m => (long)m.Verts));
                rows[fi] = new JsonObject { ["f"] = id, ["id"] = j["id"].DeepClone(), ["t"] = j["desc"]?["t"]?.DeepClone(), ["st"] = j["desc"]?["st"]?.DeepClone(), ["ww"] = j["ww"].DeepClone(), ["hs"] = j["houses"].AsArray().Count, ["tris"] = L0.Sum(m => m.Tris) };
            }
            catch (Exception e) { Interlocked.Increment(ref fail); Console.WriteLine(files[fi] + ": " + e.Message); }
        });
        if (only == null) { foreach (var r in rows) if (r != null) index.Add(r); File.WriteAllBytes(Path.Combine(dst, "land", "maps.json"), J(index)); File.Copy(Path.Combine(src, "land", "common.json"), Path.Combine(dst, "land", "common.json"), true); }
        Console.WriteLine($"地图 {files.Length} 失败 {fail}，规则 {sim / 1048576.0:f1} MB，画面 {vis / 1048576.0:f1} MB，近档三角 {t0 / 1e6:f2} M 顶点 {vtx / 1e6:f2} M，远档 {t1 / 1e6:f2} M，用时 {sw.Elapsed.TotalSeconds:f1} 秒"); return fail;
    }
}
