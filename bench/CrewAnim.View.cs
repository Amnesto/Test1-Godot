using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using Era.Io;

namespace Era.Bench;

// 看动作用的小画板：把人和枪画成一格一格的小图，拼成一张 PNG
public static partial class CrewAnim
{
    public struct Vtx { public Vector3 P, N, C; }
    sealed class Man { public MeshTier M; public Vector3[] P, N, C; public int[] J; public float[] W; }
    public sealed class GunMesh { public readonly Dictionary<string, (Vector3[] P, Vector3[] N, Vector3[] C, int[] I)> Part = []; public Vector3 Pv; public List<Vector3> Wh = []; public System.Text.Json.JsonElement Meta; }
    static readonly Dictionary<string, Man> _men = []; static readonly Dictionary<string, GunMesh> _guns = [];

    static Man ManOf(string k, string tier)
    {
        if (_men.TryGetValue(k + tier, out var m)) return m; var u = UnitFile.Read(File.ReadAllBytes(Path.Combine(Era.Sim.Paths.Data, "units", k + ".u"))); var t = u.Tiers[tier]; int n = t.Verts; m = new Man { M = t, P = new Vector3[n], N = new Vector3[n], C = new Vector3[n], J = new int[n * 4], W = new float[n * 4] };
        for (int i = 0; i < n; i++) { m.P[i] = new(t.Min[0] + t.P[i * 3] / 65535f * t.Ext[0], t.Min[1] + t.P[i * 3 + 1] / 65535f * t.Ext[1], t.Min[2] + t.P[i * 3 + 2] / 65535f * t.Ext[2]); var (x, y, z) = MeshTier.UnOct(t.N[i * 2], t.N[i * 2 + 1], MeshCodec.NB); m.N[i] = new(x, y, z); m.C[i] = new Vector3(t.C[i * 4], t.C[i * 4 + 1], t.C[i * 4 + 2]) / 255; float s = 0; for (int q = 0; q < 4; q++) { m.J[i * 4 + q] = t.J[i * 4 + q]; s += m.W[i * 4 + q] = t.W[i * 4 + q]; } for (int q = 0; q < 4; q++) m.W[i * 4 + q] /= s; }
        return _men[k + tier] = m;
    }
    public static GunMesh GunOf(string k)
    {
        if (_guns.TryGetValue(k, out var g)) return g; var pk = Pak.Read(File.ReadAllBytes(Path.Combine(Era.Sim.Paths.Data, "proc", $"gun_{k}.prc"))); var all = RMesh.Split(pk.Get("M")); g = new GunMesh { Meta = pk.Json.TryGetProperty("meta", out var me) ? me : default };
        foreach (var e in pk.Json.GetProperty("parts").EnumerateArray()) { string p = e.GetProperty("k").GetString(); if (e.GetProperty("q").GetInt32() != 0 && g.Part.ContainsKey(p)) continue; var m = all[e.GetProperty("m").GetInt32()]; var P = new Vector3[m.Verts]; var N = new Vector3[m.Verts]; var C = new Vector3[m.Verts]; for (int i = 0; i < m.Verts; i++) { m.Pos(i, out float x, out float y, out float z); P[i] = new(x, y, z); var (a, b, c) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); N[i] = new(a, b, c); C[i] = m.NB >= 3 ? new Vector3(m.B[i * m.NB], m.B[i * m.NB + 1], m.B[i * m.NB + 2]) / 255 : new(.4f); } g.Part[p] = (P, N, C, m.I); }
        if (g.Meta.ValueKind != default && g.Meta.TryGetProperty("pv", out var pv)) { g.Pv = new(pv[0].GetSingle(), pv[1].GetSingle(), pv[2].GetSingle()); if (g.Meta.TryGetProperty("wheels", out var wh)) foreach (var w in wh.EnumerateArray()) g.Wh.Add(new(w[0].GetSingle(), w[1].GetSingle(), w[2].GetSingle())); } return _guns[k] = g;
    }

    public sealed class View
    {
        public readonly int W, H; readonly float[] _z; readonly Vector3[] _c; Vector3 _eye, _x, _y, _f; float _k; static readonly Vector3 Sun = Nz(new(-.5f, .75f, .45f));
        public View(int w, int h) { W = w; H = h; _z = new float[w * h * 4]; _c = new Vector3[w * h * 4]; Array.Fill(_z, 1e9f); for (int i = 0; i < _c.Length; i++) _c[i] = new(.80f, .83f, .86f); }
        public void Cam(Vector3 at, float dist, float yaw, float pitch, float fov = 32) { var (sy, cy) = MathF.SinCos(yaw); var (sp, cp) = MathF.SinCos(pitch); _f = -new Vector3(sy * cp, sp, cy * cp); _eye = at - _f * dist; _x = Nz(Vector3.Cross(_f, Vector3.UnitY)); _y = Vector3.Cross(_x, _f); _k = H / MathF.Tan(fov * MathF.PI / 360); }
        Vector3 Prj(Vector3 p) { var d = p - _eye; float z = MathF.Max(.05f, Vector3.Dot(d, _f)); return new(W + Vector3.Dot(d, _x) / z * _k, H - Vector3.Dot(d, _y) / z * _k, z); }
        public void Tri(in Vtx a, in Vtx b, in Vtx c, bool lit = true)
        {
            var A = Prj(a.P); var B = Prj(b.P); var C = Prj(c.P); int w2 = W * 2, h2 = H * 2, x0 = Math.Max(0, (int)MathF.Min(A.X, MathF.Min(B.X, C.X))), x1 = Math.Min(w2 - 1, (int)MathF.Max(A.X, MathF.Max(B.X, C.X)) + 1), y0 = Math.Max(0, (int)MathF.Min(A.Y, MathF.Min(B.Y, C.Y))), y1 = Math.Min(h2 - 1, (int)MathF.Max(A.Y, MathF.Max(B.Y, C.Y)) + 1); float D = (B.X - A.X) * (C.Y - A.Y) - (C.X - A.X) * (B.Y - A.Y); if (MathF.Abs(D) < 1e-6f) return;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + .5f, py = y + .5f, u = ((B.X - px) * (C.Y - py) - (C.X - px) * (B.Y - py)) / D, v = ((C.X - px) * (A.Y - py) - (A.X - px) * (C.Y - py)) / D, w = 1 - u - v; if (u < 0 || v < 0 || w < 0) continue; float z = u * A.Z + v * B.Z + w * C.Z; int i = y * w2 + x; if (z >= _z[i]) continue; _z[i] = z; var col = u * a.C + v * b.C + w * c.C; if (lit) { var n = Nz(u * a.N + v * b.N + w * c.N); if (Vector3.Dot(n, _f) > 0) n = -n; float l = .42f + .75f * MathF.Max(0, Vector3.Dot(n, Sun)) + .12f * n.Y; col *= l; } _c[i] = col; }
        }
        public void Ground(float y, float r = 2.4f) { for (float x = -r; x < r; x += .5f) for (float z = -r; z < r; z += .5f) { float s = ((int)MathF.Floor(x * 2) + (int)MathF.Floor(z * 2)) % 2 == 0 ? .52f : .60f; var c = new Vector3(s * .95f, s * .92f, s * .78f); Vtx V(float a, float b) => new() { P = new(a, y, b), N = Vector3.UnitY, C = c }; Tri(V(x, z), V(x + .5f, z), V(x + .5f, z + .5f), false); Tri(V(x, z), V(x + .5f, z + .5f), V(x, z + .5f), false); } }
        public void Box(Vector3 lo, Vector3 hi, Vector3 c) { Vector3 P(int i) => new((i & 1) != 0 ? hi.X : lo.X, (i & 2) != 0 ? hi.Y : lo.Y, (i & 4) != 0 ? hi.Z : lo.Z); int[] q = [0, 1, 3, 2, 4, 5, 7, 6, 0, 1, 5, 4, 2, 3, 7, 6, 0, 2, 6, 4, 1, 3, 7, 5]; for (int f = 0; f < 6; f++) { var a = P(q[f * 4]); var b = P(q[f * 4 + 1]); var d = P(q[f * 4 + 2]); var e = P(q[f * 4 + 3]); var n = Nz(Vector3.Cross(b - a, d - a)); Vtx V(Vector3 p) => new() { P = p, N = n, C = c }; Tri(V(a), V(b), V(d)); Tri(V(a), V(d), V(e)); } }
        // 人：f 是每根骨头的朝向和关节位置；x z 站在哪，d 朝哪
        public void Man(string kind, Frm f, float x, float z, float d, float y = 0, string tier = "l1")
        {
            var m = ManOf(kind, tier); var R = M3.Rot(Vector3.UnitY, d); var o = new Vector3(x, y, z); int n = m.P.Length; var V = new Vtx[n]; Span<Vector3> t = stackalloc Vector3[NB]; for (int j = 0; j < NB; j++) t[j] = f.P[j] - f.R[j] * RJ[j];
            for (int i = 0; i < n; i++) { Vector3 p = default, q = default; for (int k = 0; k < 4; k++) { float w = m.W[i * 4 + k]; if (w <= 0) continue; int j = Math.Min(m.J[i * 4 + k], NB - 1); p += w * (f.R[j] * m.P[i] + t[j]); q += w * (f.R[j] * m.N[i]); } V[i] = new Vtx { P = R * p + o, N = R * q, C = m.C[i] }; }
            var I = m.M.I; for (int i = 0; i < I.Length; i += 3) { if (Vector3.DistanceSquared(V[I[i]].P, V[I[i + 1]].P) + Vector3.DistanceSquared(V[I[i]].P, V[I[i + 2]].P) < 1e-10f) continue; Tri(V[I[i]], V[I[i + 1]], V[I[i + 2]]); }
        }
        public void Part(GunMesh g, string part, in M3 R, Vector3 o) { if (!g.Part.TryGetValue(part, out var p)) return; var V = new Vtx[p.P.Length]; for (int i = 0; i < V.Length; i++) V[i] = new Vtx { P = R * p.P[i] + o, N = R * p.N[i], C = p.C[i] }; for (int i = 0; i < p.I.Length; i += 3) Tri(V[p.I[i]], V[p.I[i + 1]], V[p.I[i + 2]]); }
        // 整挺枪：架子、上身（绕转轴抬 el）、轮子
        public void Gun(string key, in M3 R, Vector3 o, float el, bool shut = false, float bx = 1) { var g = GunOf(key); if (shut && g.Part.ContainsKey("bcl")) Part(g, "bcl", R, o); else { var B = R; B.X *= bx; Part(g, "base", B, o); } var T = R * M3.Rot(Vector3.UnitX, -el); var p = R * g.Pv + o; Part(g, "top", T, p); Part(g, "tube", T, p); foreach (var w in g.Wh) Part(g, "wh", R, R * w + o); }
        public void Line(Vector3 a, Vector3 b, Vector3 c, float r = .006f) { var d = Nz(b - a); var s = Nz(Vector3.Cross(d, _f)) * r; Vtx V(Vector3 p) => new() { P = p, N = -_f, C = c }; Tri(V(a - s), V(a + s), V(b + s), false); Tri(V(a - s), V(b + s), V(b - s), false); }
        public byte[] Rgb() { var o = new byte[W * H * 3]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int i = y * 2 * W * 2 + x * 2; var c = (_c[i] + _c[i + 1] + _c[i + W * 2] + _c[i + W * 2 + 1]) / 4; for (int k = 0; k < 3; k++) o[(y * W + x) * 3 + k] = (byte)Math.Clamp(c[k] * 255, 0, 255); } return o; }
    }

    // 一格一格拼成一张
    sealed class Sheet(int cols, int cw, int ch)
    {
        readonly List<byte[]> _cell = []; public void Add(View v) => _cell.Add(v.Rgb());
        public void Save(string f)
        {
            int rows = (_cell.Count + cols - 1) / cols, W = cols * (cw + 2), H = rows * (ch + 2); var a = new byte[(W * 3 + 1) * H]; for (int q = 0; q < _cell.Count; q++) for (int y = 0; y < ch; y++) Array.Copy(_cell[q], y * cw * 3, a, (q / cols * (ch + 2) + y) * (W * 3 + 1) + 1 + q % cols * (cw + 2) * 3, cw * 3); Png(f, W, H, a); Console.WriteLine($"{f} {W}×{H}");
        }
        static void Png(string f, int w, int h, byte[] raw)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(f))); using var s = File.Create(f); s.Write([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10]); var hd = new byte[13]; System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(hd, w); System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(hd.AsSpan(4), h); hd[8] = 8; hd[9] = 2; Chunk(s, "IHDR", hd); var m = new MemoryStream(); using (var z = new ZLibStream(m, CompressionLevel.Fastest, true)) z.Write(raw); Chunk(s, "IDAT", m.ToArray()); Chunk(s, "IEND", []);
        }
        static void Chunk(Stream s, string t, byte[] d) { var b = new byte[d.Length + 4]; for (int i = 0; i < 4; i++) b[i] = (byte)t[i]; d.CopyTo(b, 4); Span<byte> n = stackalloc byte[4]; System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(n, d.Length); s.Write(n); s.Write(b); uint c = 0xffffffff; foreach (byte v in b) { c ^= v; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xedb88320 : c >> 1; } System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(n, ~c); s.Write(n); }
    }
}
