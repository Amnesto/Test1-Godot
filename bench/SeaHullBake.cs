using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;

namespace Era.Bench;

// 烘船的第二步：读 tools/sea/bake/ship.mjs 倒出来的临时文件，清掉坏三角、合并顶点、减出中间两档、翻成 Godot 的绕向、量化，算船体资料，压成 data/sea/ship/<键>.prc。
// 用法：Bench.dll SeaHullBake 临时目录 [船键…] [q=11 压缩档] [par=4 几条线程] [out=写到哪]；飞机和导弹见 SeaHullBake.Air.cs（SeaHullBake 临时目录 air）
public static partial class SeaHullBake
{
    // 一份没量化的网格。U 每顶点 NU 个小数，B 每顶点 NB 个字节
    public sealed class Soup
    {
        public float[] P, N, U; public byte[] B; public int[] I; public int NU, NB; public int Verts => P.Length / 3; public int Tris => I.Length / 3;
        public int Num(int v, int at) => B[v * NB + at] | B[v * NB + at + 1] << 8;
        // 只留 keep 说要的三角，顺手去掉没人用的顶点
        public Soup Pick(Func<int, bool> keep)
        {
            var map = new int[Verts]; Array.Fill(map, -1); var ord = new List<int>(); var I2 = new List<int>(I.Length); for (int t = 0; t < I.Length; t += 3) if (keep(t / 3)) for (int k = 0; k < 3; k++) { int v = I[t + k]; if (map[v] < 0) { map[v] = ord.Count; ord.Add(v); } I2.Add(map[v]); }
            T[] Re<T>(T[] a, int n) { if (a == null || n == 0) return []; var r = new T[ord.Count * n]; for (int i = 0; i < ord.Count; i++) Array.Copy(a, ord[i] * n, r, i * n, n); return r; }
            return new Soup { P = Re(P, 3), N = Re(N, 3), U = Re(U, NU), B = Re(B, NB), I = [.. I2], NU = NU, NB = NB };
        }
    }
    public sealed class RawShip
    {
        public JsonElement J; public readonly Dictionary<string, Soup> M = [];
        public RawShip(string file)
        {
            var b = File.ReadAllBytes(file); int nh = BitConverter.ToInt32(b, 0), nd = BitConverter.ToInt32(b, 4), o0 = 8 + nh + nd; J = JsonDocument.Parse(b.AsMemory(8, nh)).RootElement; var dir = JsonDocument.Parse(b.AsMemory(8 + nh, nd)).RootElement;
            foreach (var e in dir.EnumerateArray())
            {
                string[] n = e[0].GetString().Split('.'); int off = o0 + e[1].GetInt32(), len = e[2].GetInt32(); if (!M.TryGetValue(n[0], out var s)) M[n[0]] = s = new Soup { NU = n[0][0] == 'S' ? 8 : n[0][0] == 'R' ? 4 : 2, NB = n[0][0] == 'S' ? 4 : n[0][0] == 'R' ? 8 : ShipPack.NB }; float[] F() { var a = new float[len / 4]; Buffer.BlockCopy(b, off, a, 0, len); return a; }
                switch (n[1]) { case "P": s.P = F(); break; case "N": s.N = F(); break; case "uv" or "X": s.U = F(); break; case "B": s.B = b.AsSpan(off, len).ToArray(); break; case "I": s.I = new int[len / 4]; Buffer.BlockCopy(b, off, s.I, 0, len); break; }
            }
            foreach (var s in M.Values) { s.U ??= new float[s.Verts * s.NU]; }
        }
    }

    public static int Run(string[] a)
    {
        var keys = a.Skip(1).Where(q => !q.Contains('=')).ToHashSet(); if (a[0] == "size") return Sizes([.. a.Skip(1)]); if (a[0] == "fight") return Fights([.. a.Skip(1)]); if (a[0] == "ray") return Peek([.. a.Skip(1)]); if (keys.Remove("air")) return Air(a[0], keys, a); string to = SeaField.Arg(a, "out", Path.Combine(Paths.Data, "sea", "ship")); Directory.CreateDirectory(to); int q = int.Parse(SeaField.Arg(a, "q", "11")), par = int.Parse(SeaField.Arg(a, "par", "4")), bad = 0, n = 0; long all = 0, tri = 0; var sw = Stopwatch.StartNew(); var say = new object();
        Need = int.Parse(SeaField.Arg(a, "need", "5")); Quick = SeaField.Arg(a, "quick", "0") == "1"; Raw = SeaField.Arg(a, "seal", "1") == "0"; var paint = File.Exists(Path.Combine(a[0], "paint.json")) ? JsonNode.Parse(File.ReadAllText(Path.Combine(a[0], "paint.json"))) : null; var files = Directory.GetFiles(a[0], "*.raw").Where(f => keys.Count == 0 || keys.Contains(Path.GetFileNameWithoutExtension(f))).OrderByDescending(f => new FileInfo(f).Length).ToArray(); if (SeaField.Arg(a, "rev", "0") == "1") Array.Reverse(files);
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = par }, f =>
        {
            string key = Path.GetFileNameWithoutExtension(f); try { string p = Path.Combine(to, key + ".prc"); var raw = new RawShip(f); var log = Ship(raw, paint, p, q); if (Shuffle(raw, key, p)) log = Ship(raw, paint, p, q); long z = new FileInfo(p).Length; lock (say) { n++; all += z; tri += log.tri; if (files.Length < 40 || log.warn.Length > 0 || log.text.Contains("两条船身")) Console.WriteLine($"  {key}：{z / 1024} KB {log.text}{(log.warn.Length > 0 ? "  注意：" + log.warn : "")}"); } }
            catch (Exception e) { lock (say) { bad++; Console.WriteLine($"  {key} 没烘成：{e}"); } }
        });
        Console.WriteLine($"烘了 {n} 种，坏 {bad}；共 {all / 1048576.0:0.0} MB，精细档 {tri} 个三角，{sw.Elapsed.TotalSeconds:0} 秒"); return bad;
    }

    // 模型上有几座是资料里没有的（不会打的），它们的号排到最后：炮座的网格号不许超过炮座的个数。先照原来的号烘一遍、认领一遍，超了才换号重烘
    static bool Shuffle(RawShip r, string key, string path)
    {
        if (!SeaDb.Get.Ship.TryGetValue(key, out var t)) return false; var d = SeaHulls.Make(t, ShipPack.Open(path)); if (d.Mounts.All(m => m.Group < d.Mounts.Length)) return false; var to = new int[d.ByGroup.Length]; int n = 0; for (int i = 0; i < to.Length; i++) if (d.ByGroup[i] >= 0) to[i] = n++; for (int i = 0; i < to.Length; i++) if (d.ByGroup[i] < 0) to[i] = n++;
        foreach (string k in (string[])["M0", "M3"]) { var s = r.M[k]; for (int v = 0; v < s.Verts; v++) { int o = v * s.NB; if (s.B[o + ShipPack.Kind] is not (ShipPack.Gun or ShipPack.Launcher)) continue; int w = to[s.Num(v, ShipPack.Which)]; s.B[o + ShipPack.Which] = (byte)w; s.B[o + ShipPack.Which + 1] = (byte)(w >> 8); } }
        var J = JsonNode.Parse(r.J.GetRawText()); foreach (var q in J["tags"].AsArray()) if ((string)q["k"] is "g" or "c" or "l" or "t" or "a" or "b" && (int)q["w"] is >= 0 and var w && w < to.Length) q["w"] = to[w]; r.J = JsonDocument.Parse(J.ToJsonString()).RootElement; return true;
    }

    static (string text, string warn, long tri) Ship(RawShip r, JsonNode paint, string path, int q)
    {
        var J = r.J; float L = J.GetProperty("L").GetSingle(), lim = 1.2f * L + 60, st = Math.Clamp(L * 2.5e-5f, .0005f, .003f), fight = 0; var warn = new List<string>(); var M = new Soup[4]; int gone = 0, flip = 0;
        int plug = 0, p3 = 0; Seal.Twin = false; M[0] = Shut(Clean(r.M["M0"], lim, ref gone, ref flip), L, ref plug); M[3] = Shut(Clean(r.M["M3"], lim, ref gone, ref flip), L, ref p3); fight = Fight.Run(M[0], st * Fine[0]); Fight.Run(M[3], st * Fine[0]); float ra = M[3].Tris / (float)M[0].Tris; int n0 = M[0].Tris, back = 0, turn = 0, dark = 0, t3 = 0, more = 0; var shell = M[3];
        // 减面只减正面，每一档减完了再按那一档的远近补看得见的背面；两面都留着去减，三角白白花一倍，还减得走样
        M[0] = Sides.Run(M[0], ref back, ref turn, ref dark, Need); M[3] = Sides.Run(M[3], ref t3, ref t3, ref t3, Need); Fight.Run(M[0], st * Fine[0]); Fight.Run(M[3], st * Fine[0]); /* 有的面到这一步才翻正，再理一遍 */ var one = Front(M[0], n0); var web3 = M[3]; var far = Front(M[3], shell.Tris); var mask = new Mask(one); if (Quick) M[1] = M[2] = far; else { M[1] = Alike(mask, Math.Max(3000, (int)(n0 * MathF.Max(.25f, MathF.Pow(ra, .47f)))), n0, c => Thin.Run(one, c)); M[2] = Alike(mask, Math.Max(1400, (int)(n0 * MathF.Max(.075f, MathF.Pow(ra, .86f)))), Math.Max(3000, M[1].Tris * 4 / 5), c => Second(M[1], far, c)); if (M[1].Tris < 6500 && mask.Off(M[2]) > .03f) M[2] = M[1]; { var m2 = M[2]; var web = far; far = Alike(mask, Math.Max(Math.Min(1100, n0 / 4), shell.Tris), Math.Max(1200, m2.Tris * 9 / 10), c => Third(m2, web, c), far); if (m2.Tris < 5000 && mask.Off(far) > .03f) far = m2; } } /* 最远一档先用网页版的远档，剪影不像才从第二档减；小船总共没几个三角，哪一档还不像就直接用上一档 */
        if (Quick) { M[0] = Sort(Peep.Run(M[0], 200, 1500, ref more)); M[1] = M[2] = M[3] = Sort(far); } else { M[0] = Sort(Peep.Run(M[0], 200, 1500, ref more)); Fight.Run(M[0], st * Fine[0]); M[1] = Sort(Peep.Run(M[1], 72, 1300, ref t3)); M[2] = Sort(Peep.Run(M[2], 48, 900, ref t3)); M[3] = Sort(Peep.Run(far, 48, 900, ref t3)); }
        var inn = r.M.TryGetValue("I0", out var i0) ? Clean(i0, lim, ref gone, ref flip) : null; var facts = Facts(r, M[0], web3, warn);
        for (int i = 1; i < 4; i++) { if (i > 1 && ReferenceEquals(M[i], M[i - 1])) continue; Fight.Run(M[i], st * Fine[i]); }
        var segs = new List<Pak.Seg>(); var J2 = new JsonObject { ["v"] = 1 }; float[] uv = Range(M.Append(inn).Where(m => m != null), 2); J2["uv"] = Arr(uv); RMesh[] MP = [.. M.Select((m, i) => Pack(m, uv, true, st * Fine[i], Uvs[i], Bits[i]))], SP = [], RP = []; segs.Add(new("M", RMesh.Join(MP))); if (inn != null) segs.Add(new("I", RMesh.Join([Pack(inn, uv, true, st * 6, .03f, 8)])));
        var S = new[] { "S0", "S1" }.Where(r.M.ContainsKey).Select(k => r.M[k]).ToArray(); if (S.Length > 0) { foreach (var s in S) s.N = Smooth(s); var w = Range(S, 8); J2["sail"] = Arr(w); segs.Add(new("S", RMesh.Join(SP = [.. S.Select(m => Pack(m, w, false))]))); }
        var R = new[] { "R0", "R1" }.Where(r.M.ContainsKey).Select(k => r.M[k]).ToArray(); if (R.Length > 0) { foreach (var s in R) s.N = new float[s.P.Length]; var w = Range(R, 4); J2["rig"] = Arr(w); segs.Add(new("R", RMesh.Join(RP = [.. R.Select(m => Pack(m, w, false))]))); }
        /* 求交用第一档（见 SeaHulls.cs），不另放粗壳 */ var cnt = new JsonObject { ["hull"] = new JsonArray([.. MP.Select(m => (JsonNode)m.Tris)]), ["inner"] = inn?.Tris ?? 0, ["sail"] = new JsonArray([.. SP.Select(m => (JsonNode)m.Tris)]), ["rig"] = new JsonArray([.. RP.Select(m => (JsonNode)m.Tris)]), ["gone"] = gone, ["back"] = back + more, ["turn"] = turn, ["plug"] = plug, ["raw"] = JsonNode.Parse(J.GetProperty("num").GetRawText()) }; foreach (var e in J.GetProperty("cnt").EnumerateObject()) cnt[e.Name] = e.Value.GetInt32();
        facts["cnt"] = cnt; J2["hull"] = facts; J2["view"] = Look(r, paint); Pak.Write(path, Encoding.UTF8.GetBytes(J2.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })), segs, q);
        return ($"三角 {string.Join('/', M.Select(m => m.Tris))} 帆 {string.Join('/', S.Select(m => m.Tris))} 索 {string.Join('/', R.Select(m => m.Tris))} 里 {inn?.Tris ?? 0} 去掉 {gone} 反 {flip} 原 {n0} 补背面 {back} 翻面 {turn} 看不见 {dark} 封口 {plug}/{p3} 再补 {more} 叠 {fight:0.0}{(Seal.Twin ? " 两条船身" : "")}", string.Join("；", warn), M[0].Tris);
    }
    static Soup Front(Soup s, int n) => new() { P = s.P, N = s.N, U = s.U, B = s.B, I = s.I[..(n * 3)], NU = s.NU, NB = s.NB };
    static bool Raw; static Soup Shut(Soup s, float L, ref int plug) => Raw ? s : Seal.Run(s, L, ref plug); // seal=0：不封口、不补缝，看一处毛病是造型里带来的还是补出来的
    static bool Quick; // quick=1：不减面，后三档都用网页版的远档，只为快快地核对船体资料和最精细的一档
    static int Need = 5; // 背面有几个方向看得见才补
    static readonly float[] Fine = [1.9f, 7, 13, 14], Uvs = [.01f, .025f, .05f, .05f]; static readonly int[] Bits = [4, 8, 14, 14];
    static Soup Only(Soup s, int kd) => s.Pick(t => s.B[s.I[t * 3] * s.NB + ShipPack.Kind] == kd);
    // 第二档：木船的桅、桁、桨这些细管子减到这么少会塌成一条线，远看就缺胳膊少腿；远档里它们本来就是按几条棱画的，粗细对，直接借来，省下的三角给船身。
    // 远档里的桅不像（铁船的远档不画桁和天线）就不借，桅和雷达单独减，至少留六成，桨一根不减（减一成半，俯看就细掉一成七）：杆子细，和船身混在一起减的话头一个塌掉的就是它们
    static Soup Second(Soup m1, Soup far, int cap)
    {
        Soup got = null; foreach (int kd in (ReadOnlySpan<int>)[ShipPack.Mast, ShipPack.Oar, ShipPack.Radar]) { var a = Only(m1, kd); var b = Only(far, kd); if (a.Tris == 0) continue; var k = new Mask(a); float d = b.Tris == 0 || b.Tris > Math.Max(a.Tris, 400) ? 9 : k.Off(b); if (d > .06f) { var e = kd == ShipPack.Oar ? a : Thin.Run(a, Math.Max(a.Tris * Math.Min(cap, m1.Tris) / m1.Tris, a.Tris * 60 / 100)); if (k.Off(e) < d) b = e; } got = got == null ? b : Join(got, b); var m = m1; m1 = m.Pick(t => m.B[m.I[t * 3] * m.NB + ShipPack.Kind] != kd); }
        return got == null ? Thin.Run(m1, cap) : Join(Thin.Run(m1, Math.Max(cap - got.Tris, cap / 2)), got);
    }
    // 最远一档，网页版的远档不像的时候：一类一类零件挑，像的照用，不像的从第二档减，三角按远档里这一类占的份分
    static Soup Third(Soup m2, Soup far, int cap)
    {
        Soup got = null; for (int kd = 0; kd < 8; kd++) { var a = Only(m2, kd); var b = Only(far, kd); if (a.Tris == 0) continue; if (b.Tris == 0 || b.Tris > a.Tris || new Mask(a).Off(b) > (kd == 0 ? .012f : .12f)) b = Thin.Run(a, Math.Max(60, (int)(cap * MathF.Max(b.Tris / (float)far.Tris, .5f * a.Tris / m2.Tris)))); got = got == null ? b : Join(got, b); }
        return got;
    }
    static Soup Join(Soup a, Soup b) { var I = new int[a.I.Length + b.I.Length]; Array.Copy(a.I, I, a.I.Length); for (int i = 0; i < b.I.Length; i++) I[a.I.Length + i] = b.I[i] + a.Verts; return new Soup { P = [.. a.P, .. b.P], N = [.. a.N, .. b.N], U = [.. a.U, .. b.U], B = [.. a.B, .. b.B], I = I, NU = a.NU, NB = a.NB }; }
    static JsonArray Arr(IEnumerable<float> a, int digits = 5) => new([.. a.Select(v => (JsonNode)MathF.Round(v, digits))]);

    // 去掉坐标飞到天边的、压成一条线的三角；法线朝外而三角绕反了的翻过来（网页版远档的船底是双面画的，没人发现）
    static Soup Clean(Soup s, float lim, ref int gone, ref int flip)
    {
        int n = 0, f = 0; var P = s.P; var r = s.Pick(t =>
        {
            int a = s.I[t * 3], b = s.I[t * 3 + 1], c = s.I[t * 3 + 2]; for (int k = 0; k < 3; k++) { float x = P[a * 3 + k], y = P[b * 3 + k], z = P[c * 3 + k]; if (!(MathF.Abs(x) < lim && MathF.Abs(y) < lim && MathF.Abs(z) < lim)) { n++; return false; } }
            var (nx, ny, nz) = Face(P, a, b, c); double l = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 2e-6) { n++; return false; } double d = 0; if (s.N != null) foreach (int v in (ReadOnlySpan<int>)[a, b, c]) d += nx * s.N[v * 3] + ny * s.N[v * 3 + 1] + nz * s.N[v * 3 + 2]; if (d / l < -.3) { f++; (s.I[t * 3 + 1], s.I[t * 3 + 2]) = (c, b); } return true;
        }); gone += n; flip += f; return r;
    }
    static (double, double, double) Face(float[] P, int a, int b, int c) { double ux = P[b * 3] - P[a * 3], uy = P[b * 3 + 1] - P[a * 3 + 1], uz = P[b * 3 + 2] - P[a * 3 + 2], vx = P[c * 3] - P[a * 3], vy = P[c * 3 + 1] - P[a * 3 + 1], vz = P[c * 3 + 2] - P[a * 3 + 2]; return (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx); }
    // 帆只有位置：法线照三角现算，画面里还要按风重算
    static float[] Smooth(Soup s) { var n = new float[s.P.Length]; for (int t = 0; t < s.I.Length; t += 3) { var (x, y, z) = Face(s.P, s.I[t], s.I[t + 1], s.I[t + 2]); for (int k = 0; k < 3; k++) { int v = s.I[t + k] * 3; n[v] += (float)x; n[v + 1] += (float)y; n[v + 2] += (float)z; } } for (int i = 0; i < n.Length; i += 3) { float l = MathF.Sqrt(n[i] * n[i] + n[i + 1] * n[i + 1] + n[i + 2] * n[i + 2]); if (l > 0) { n[i] /= l; n[i + 1] /= l; n[i + 2] /= l; } } return n; }

    // 船身在前，然后桅、桨、螺旋桨、舵，再按零件号排：每个零件、每根桅的三角连成一段
    static Soup Sort(Soup s)
    {
        int n = s.Tris; var key = new long[n]; var ord = new int[n]; for (int t = 0; t < n; t++) { int v = s.I[t * 3], k = s.B[v * s.NB + ShipPack.Kind], p = s.Num(v, ShipPack.Part), w = s.Num(v, ShipPack.Which); int g = p > 0 ? 9 : k; key[t] = (long)g << 48 | (long)p << 32 | (uint)(k << 20 | w); ord[t] = t; }
        Array.Sort(ord, (a, b) => key[a] != key[b] ? key[a].CompareTo(key[b]) : a.CompareTo(b)); var I = new int[n * 3]; for (int t = 0; t < n; t++) Array.Copy(s.I, ord[t] * 3, I, t * 3, 3); return new Soup { P = s.P, N = s.N, U = s.U, B = s.B, I = I, NU = s.NU, NB = s.NB };
    }

    static float[] Range(IEnumerable<Soup> L, int n) { var o = new float[n * 2]; for (int k = 0; k < n; k++) { float a = 1e30f, b = -1e30f; foreach (var s in L) for (int i = k; i < s.U.Length; i += n) { float v = s.U[i]; if (float.IsNaN(v)) throw new Exception("贴图坐标里有坏数"); a = MathF.Min(a, v); b = MathF.Max(b, v); } o[k * 2] = a; o[k * 2 + 1] = MathF.Max(b - a, 1e-6f); } return o; }
    // 每个顶点属于哪一块，返回那一块的第一个顶点。位置一样的点算连着，块和块之间才不会裂开缝
    static int[] Homes(Soup s)
    {
        int n = s.Verts; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Root(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; } void Tie(int a, int b) { a = Root(a); b = Root(b); if (a < b) up[b] = a; else up[a] = b; }
        var at = new Dictionary<(float, float, float), int>(n); for (int i = 0; i < n; i++) { var k = (s.P[i * 3], s.P[i * 3 + 1], s.P[i * 3 + 2]); if (at.TryGetValue(k, out int o)) Tie(i, o); else at[k] = i; } for (int t = 0; t < s.I.Length; t += 3) { Tie(s.I[t], s.I[t + 1]); Tie(s.I[t + 1], s.I[t + 2]); } for (int i = 0; i < n; i++) up[i] = Root(i); return up;
    }
    readonly record struct Key4(ulong A, ulong B, ulong C, ulong D);
    // 量化、合并一样的顶点、按用到的先后重排；flip 把网页版逆时针的正面翻成 Godot 的顺时针
    // 位置取到 pos 米、贴图坐标取到 uv 米、法线丢掉末尾 nb 位：零头本来就看不出来，去掉以后压得小三成
    static RMesh Pack(Soup s, float[] w, bool flip, float pos = 0, float uv = 0, int nd = 1)
    {
        var m = new RMesh { NX = s.NU, NB = s.NB }; m.SetPos(s.P); int n = s.Verts, nx = s.NU, nb = s.NB; static int Near(float step, float ext) { int k = 1; while (k < 4096 && k * 2 * ext / 65535 <= step) k *= 2; return k; } static ushort Snap(float v, float at, int k) => (ushort)Math.Clamp((int)MathF.Floor(at / k + .5f) * k + (int)MathF.Floor((v - at) / k + .4371f) * k, 0, 65535);
        // 连在一起的一块，先给第一个点取整，别的点记离它多远再取整：一样的舷窗、栏杆、炮，不管摆在哪，存下来的数一模一样，压缩时只算一份
        var home = pos > 0 ? Homes(s) : null; for (int c = 0; c < 3 && pos > 0; c++) { int k = Near(pos, m.Ext[c]); float lv = 65535 / m.Ext[c]; for (int i = 0; i < n; i++) m.P[i * 3 + c] = Snap((s.P[i * 3 + c] - m.Min[c]) * lv, (s.P[home[i] * 3 + c] - m.Min[c]) * lv, k); }
        var N = new ushort[n * 2]; var X = new ushort[n * nx]; var kx = new int[nx]; for (int k = 0; k < nx; k++) kx[k] = uv > 0 ? Near(uv, w[k * 2 + 1]) : 1; for (int i = 0; i < n; i++) { var (na, nc) = MeshTier.Oct(s.N[i * 3], s.N[i * 3 + 1], s.N[i * 3 + 2], 10); N[i * 2] = (ushort)Math.Min(1023, (na + nd / 2) / nd * nd); N[i * 2 + 1] = (ushort)Math.Min(1023, (nc + nd / 2) / nd * nd); for (int k = 0; k < nx; k++) { float lv = 65535 / w[k * 2 + 1], v = (s.U[i * nx + k] - w[k * 2]) * lv; X[i * nx + k] = kx[k] > 1 && home != null ? Snap(v, (s.U[home[i] * nx + k] - w[k * 2]) * lv, kx[k]) : (ushort)Math.Clamp((int)MathF.Round(v), 0, 65535); } }
        var map = new int[n]; Array.Fill(map, -1); var seen = new Dictionary<Key4, int>(n); var ord = new List<int>(n); var I = new List<int>(s.I.Length); Span<byte> by = stackalloc byte[32]; Span<int> q = stackalloc int[3];
        for (int t = 0; t < s.I.Length; t += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int v = s.I[t + k]; if (map[v] < 0) { by.Clear(); int c = 0; foreach (ushort u in m.P.AsSpan(v * 3, 3)) { by[c++] = (byte)u; by[c++] = (byte)(u >> 8); } foreach (ushort u in N.AsSpan(v * 2, 2)) { by[c++] = (byte)u; by[c++] = (byte)(u >> 8); } foreach (ushort u in X.AsSpan(v * nx, nx)) { by[c++] = (byte)u; by[c++] = (byte)(u >> 8); } s.B.AsSpan(v * nb, nb).CopyTo(by[c..]); var e = new Key4(BitConverter.ToUInt64(by), BitConverter.ToUInt64(by[8..]), BitConverter.ToUInt64(by[16..]), BitConverter.ToUInt64(by[24..])); if (!seen.TryGetValue(e, out int o)) { o = ord.Count; ord.Add(v); seen[e] = o; } map[v] = o; }
                q[k] = map[v];
            }
            if (q[0] == q[1] || q[1] == q[2] || q[0] == q[2]) continue; bool Same(int a, int b) { int x = ord[a] * 3, y = ord[b] * 3; return m.P[x] == m.P[y] && m.P[x + 1] == m.P[y + 1] && m.P[x + 2] == m.P[y + 2]; } if (flip && (Same(q[0], q[1]) || Same(q[1], q[2]) || Same(q[0], q[2]))) continue; I.Add(q[0]); if (flip) { I.Add(q[2]); I.Add(q[1]); } else { I.Add(q[1]); I.Add(q[2]); }
        }
        T[] Re<T>(T[] a, int k) { var r = new T[ord.Count * k]; for (int i = 0; i < ord.Count; i++) Array.Copy(a, ord[i] * k, r, i * k, k); return r; }
        m.P = Re(m.P, 3); m.N = Re(N, 2); m.X = Re(X, nx); m.B = Re(s.B, nb); m.I = [.. I]; m.Verts = ord.Count; return Again(m);
    }
    // 丢掉退化三角以后可能有没人用的顶点；编号按第一次用到排，压得小
    static RMesh Again(RMesh m)
    {
        var map = new int[m.Verts]; Array.Fill(map, -1); int c = 0; var ord = new List<int>(m.Verts); for (int i = 0; i < m.I.Length; i++) { int v = m.I[i]; if (map[v] < 0) { map[v] = c++; ord.Add(v); } m.I[i] = map[v]; } T[] Re<T>(T[] a, int k) { var r = new T[ord.Count * k]; for (int i = 0; i < ord.Count; i++) Array.Copy(a, ord[i] * k, r, i * k, k); return r; }
        m.P = Re(m.P, 3); m.N = Re(m.N, 2); m.X = Re(m.X, m.NX); m.B = Re(m.B, m.NB); m.Verts = c; return m;
    }
    // 求交用的粗壳：只留位置、材质、种类、零件号
}
