using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Era.Io;

// 通用数据包：一段 JSON 加若干命名数据块，每块单独压缩，用到哪块才解哪块。
// 滤波：0 原样；1 字节按行差分；2 16 位按行差分、高低字节分开；stride 是一行几个元素
public sealed class Pak
{
    public JsonElement Json; readonly Dictionary<string, (int off, int len, int raw, byte flt, int stride)> _dir = []; byte[] _b;
    public IEnumerable<string> Names => _dir.Keys;
    public bool Has(string n) => _dir.ContainsKey(n);

    public readonly record struct Seg(string Name, byte[] Data, byte Filter = 0, int Stride = 1);

    public static byte[] Bytes<T>(T[] a) where T : unmanaged => MemoryMarshal.AsBytes(a.AsSpan()).ToArray();

    public static void Write(string path, byte[] json, IEnumerable<Seg> segs, int quality)
    {
        using var w = new BinaryWriter(File.Create(path)); w.Write(Encoding.ASCII.GetBytes("ERC1")); var jz = Br(json, quality); w.Write(json.Length); w.Write(jz.Length); w.Write(jz); var L = new List<(Seg s, byte[] z)>();
        foreach (var s in segs) L.Add((s, Br(Filter(s.Data, s.Filter, s.Stride), quality))); w.Write(L.Count);
        foreach (var (s, z) in L) { w.Write(s.Name); w.Write(s.Data.Length); w.Write(z.Length); w.Write(s.Filter); w.Write(s.Stride); }
        foreach (var (_, z) in L) w.Write(z);
    }

    public static Pak Read(byte[] b)
    {
        var p = new Pak { _b = b }; using var r = new BinaryReader(new MemoryStream(b)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "ERC1") throw new Exception("不是数据包");
        int raw = r.ReadInt32(), z = r.ReadInt32(); var j = new byte[raw]; Un(b.AsSpan((int)r.BaseStream.Position, z), j); r.BaseStream.Position += z; p.Json = JsonDocument.Parse(j).RootElement;
        int n = r.ReadInt32(); var L = new List<(string n, int raw, int len, byte f, int st)>(); for (int i = 0; i < n; i++) L.Add((r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadByte(), r.ReadInt32()));
        int o = (int)r.BaseStream.Position; foreach (var e in L) { p._dir[e.n] = (o, e.len, e.raw, e.f, e.st); o += e.len; }
        return p;
    }

    public byte[] Get(string n) { var e = _dir[n]; var o = new byte[e.raw]; Un(_b.AsSpan(e.off, e.len), o); return Unfilter(o, e.flt, e.stride); }
    public T[] Get<T>(string n) where T : unmanaged => MemoryMarshal.Cast<byte, T>(Get(n)).ToArray();

    static byte[] Br(byte[] a, int q) { var d = new byte[BrotliEncoder.GetMaxCompressedLength(a.Length) + 16]; if (!BrotliEncoder.TryCompress(a, d, out int w, q, 24)) throw new Exception("压缩失败"); return d.AsSpan(0, w).ToArray(); }
    static void Un(ReadOnlySpan<byte> z, Span<byte> o) { if (!BrotliDecoder.TryDecompress(z, o, out int w) || w != o.Length) throw new Exception("解压失败"); }

    static byte[] Filter(byte[] a, byte f, int st)
    {
        if (f == 0) return a; var o = new byte[a.Length];
        if (f == 1) { for (int i = 0; i < a.Length; i++) o[i] = (byte)(a[i] - (i % st == 0 ? i >= st ? a[i - st] : 0 : a[i - 1])); return o; }
        int n = a.Length / 2; var s = MemoryMarshal.Cast<byte, ushort>(a); for (int i = 0; i < n; i++) { short d = (short)(s[i] - (i % st == 0 ? i >= st ? s[i - st] : 0 : s[i - 1])); ushort z = (ushort)((d << 1) ^ (d >> 15)); o[i] = (byte)z; o[n + i] = (byte)(z >> 8); }
        return o;
    }
    static byte[] Unfilter(byte[] o, byte f, int st)
    {
        if (f == 0) return o;
        if (f == 1) { for (int i = 0; i < o.Length; i++) o[i] = (byte)(o[i] + (i % st == 0 ? i >= st ? o[i - st] : 0 : o[i - 1])); return o; }
        int n = o.Length / 2; var a = new byte[o.Length]; var s = MemoryMarshal.Cast<byte, ushort>(a.AsSpan()); for (int i = 0; i < n; i++) { int z = o[i] | o[n + i] << 8; int d = (z >> 1) ^ -(z & 1); s[i] = (ushort)(d + (i % st == 0 ? i >= st ? s[i - st] : 0 : s[i - 1])); }
        return a;
    }
}

// 不带骨骼的网格：位置 16 位、法线八面体、若干 16 位通道、若干字节通道。许多件放在一起压
public sealed class RMesh
{
    public int Verts, NX, NB; public float[] Min = new float[3], Ext = new float[3]; public ushort[] P, N, X; public byte[] B; public int[] I; // X：每顶点 NX 个；B：每顶点 NB 个
    public int Tris => I.Length / 3;

    public void SetPos(float[] p)
    {
        Verts = p.Length / 3; P = new ushort[p.Length]; for (int k = 0; k < 3; k++) { float a = 1e30f, b = -1e30f; for (int i = k; i < p.Length; i += 3) { a = MathF.Min(a, p[i]); b = MathF.Max(b, p[i]); } if (Verts == 0) a = b = 0; Min[k] = a; Ext[k] = MathF.Max(b - a, 1e-6f); for (int i = k; i < p.Length; i += 3) P[i] = (ushort)Math.Clamp((int)MathF.Round((p[i] - a) / Ext[k] * 65535), 0, 65535); }
    }
    public void Pos(int i, out float x, out float y, out float z) { const float q = 1f / 65535; x = Min[0] + P[i * 3] * q * Ext[0]; y = Min[1] + P[i * 3 + 1] * q * Ext[1]; z = Min[2] + P[i * 3 + 2] * q * Ext[2]; }

    // 合并完全一样的顶点，按三角形用到的先后重排
    public void Weld()
    {
        var seen = new Dictionary<string, int>(); var map = new int[Verts]; Array.Fill(map, -1); var ord = new List<int>(); var I2 = new List<int>(I.Length); var key = new char[5 + NX + (NB + 1) / 2];
        int M(int v) { if (map[v] >= 0) return map[v]; int c = 0; for (int k = 0; k < 3; k++) key[c++] = (char)P[v * 3 + k]; key[c++] = (char)N[v * 2]; key[c++] = (char)N[v * 2 + 1]; for (int k = 0; k < NX; k++) key[c++] = (char)X[v * NX + k]; for (int k = 0; k < NB; k += 2) key[c++] = (char)(B[v * NB + k] | (k + 1 < NB ? B[v * NB + k + 1] << 8 : 0)); var s = new string(key, 0, c); if (!seen.TryGetValue(s, out int o)) { o = ord.Count; ord.Add(v); seen[s] = o; } return map[v] = o; }
        for (int i = 0; i < I.Length; i += 3) { int a = M(I[i]), b = M(I[i + 1]), c = M(I[i + 2]); if (a != b && b != c && a != c) { I2.Add(a); I2.Add(b); I2.Add(c); } }
        I = I2.ToArray(); P = Re(P, ord, 3); N = Re(N, ord, 2); X = Re(X, ord, NX); B = Re(B, ord, NB); Verts = ord.Count;
    }
    static T[] Re<T>(T[] a, List<int> o, int k) { var r = new T[o.Count * k]; for (int i = 0; i < o.Count; i++) Array.Copy(a, o[i] * k, r, i * k, k); return r; }

    static void P16(Stream s, ushort[] a, int k) { if (k == 0) return; int n = a.Length / k; var lo = new byte[n]; var hi = new byte[n]; for (int c = 0; c < k; c++) { int p = 0; for (int i = 0; i < n; i++) { int v = a[i * k + c]; short d = (short)(v - p); p = v; ushort z = (ushort)((d << 1) ^ (d >> 15)); lo[i] = (byte)z; hi[i] = (byte)(z >> 8); } s.Write(lo); s.Write(hi); } }
    static void P8(Stream s, byte[] a, int k) { if (k == 0) return; int n = a.Length / k; var o = new byte[n]; for (int c = 0; c < k; c++) { byte p = 0; for (int i = 0; i < n; i++) { byte v = a[i * k + c]; o[i] = (byte)(v - p); p = v; } s.Write(o); } }

    public static byte[] Join(IReadOnlyList<RMesh> L)
    {
        var s = new MemoryStream(); var w = new BinaryWriter(s); w.Write(L.Count); foreach (var m in L) { w.Write(m.Verts); w.Write(m.I.Length); w.Write((byte)m.NX); w.Write((byte)m.NB); foreach (var f in m.Min) w.Write(f); foreach (var f in m.Ext) w.Write(f); }
        foreach (var m in L) { P16(s, m.P, 3); P16(s, m.N, 2); P16(s, m.X, m.NX); P8(s, m.B, m.NB); }
        foreach (var m in L) { int h = 0; foreach (int v in m.I) { uint d = (uint)(h - v); if (v == h) h++; while (d >= 128) { s.WriteByte((byte)(d | 128)); d >>= 7; } s.WriteByte((byte)d); } }
        return s.ToArray();
    }
    public static RMesh[] Split(byte[] b)
    {
        using var r = new BinaryReader(new MemoryStream(b)); var L = new RMesh[r.ReadInt32()]; var ni = new int[L.Length]; for (int i = 0; i < L.Length; i++) { var m = L[i] = new RMesh { Verts = r.ReadInt32() }; ni[i] = r.ReadInt32(); m.NX = r.ReadByte(); m.NB = r.ReadByte(); for (int k = 0; k < 3; k++) m.Min[k] = r.ReadSingle(); for (int k = 0; k < 3; k++) m.Ext[k] = r.ReadSingle(); }
        int o = (int)r.BaseStream.Position; ushort[] G16(int n, int k) { var a = new ushort[n * k]; for (int c = 0; c < k; c++) { int p = 0; for (int i = 0; i < n; i++) { int z = b[o + i] | b[o + n + i] << 8; p = (p + ((z >> 1) ^ -(z & 1))) & 0xffff; a[i * k + c] = (ushort)p; } o += n * 2; } return a; }
        byte[] G8(int n, int k) { var a = new byte[n * k]; for (int c = 0; c < k; c++) { byte p = 0; for (int i = 0; i < n; i++) { p += b[o + i]; a[i * k + c] = p; } o += n; } return a; }
        foreach (var m in L) { m.P = G16(m.Verts, 3); m.N = G16(m.Verts, 2); m.X = G16(m.Verts, m.NX); m.B = G8(m.Verts, m.NB); }
        for (int q = 0; q < L.Length; q++) { int h = 0; var I = L[q].I = new int[ni[q]]; for (int i = 0; i < I.Length; i++) { uint d = 0; int sh = 0; byte c; do { c = b[o++]; d |= (uint)(c & 127) << sh; sh += 7; } while (c >= 128); int v = h - (int)d; if (d == 0) h++; I[i] = v; } }
        return L;
    }
}
