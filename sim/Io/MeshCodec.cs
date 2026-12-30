using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Era.Io;

// 一档网格。位置量化到 16 位（人高 2 米时一格 0.03 毫米），法线用八面体编码
public sealed class MeshTier
{
    public string Name; public int Verts; public float[] Min = new float[3], Ext = new float[3];
    public ushort[] P, N, U; public byte[] C, J, W, M; public int[] I;
    public int Tris => I.Length / 3;

    public static (ushort x, ushort y) Oct(float x, float y, float z, int bits)
    {
        float s = MathF.Abs(x) + MathF.Abs(y) + MathF.Abs(z); if (s < 1e-9f) { x = 0; y = 1; z = 0; s = 1; }
        x /= s; y /= s; z /= s;
        if (z < 0) { float a = (1 - MathF.Abs(y)) * (x >= 0 ? 1 : -1), b = (1 - MathF.Abs(x)) * (y >= 0 ? 1 : -1); x = a; y = b; }
        int m = (1 << bits) - 1; return ((ushort)Math.Clamp((int)MathF.Round((x * .5f + .5f) * m), 0, m), (ushort)Math.Clamp((int)MathF.Round((y * .5f + .5f) * m), 0, m));
    }
    public static (float x, float y, float z) UnOct(int a, int b, int bits)
    {
        float m = (1 << bits) - 1, x = a / m * 2 - 1, y = b / m * 2 - 1, z = 1 - MathF.Abs(x) - MathF.Abs(y), t = MathF.Max(-z, 0);
        x += x >= 0 ? -t : t; y += y >= 0 ? -t : t; float l = 1 / MathF.Sqrt(x * x + y * y + z * z); return (x * l, y * l, z * l);
    }
}

// 网格压缩：顶点按出场顺序重排、去重，各分量分开做差分，再交给 Brotli
public static class MeshCodec
{
    public const int NB = 11; // 法线每个分量的位数

    // 合并一模一样的顶点，并按三角形用到的先后重排
    public static void Weld(MeshTier t)
    {
        int n = t.Verts; var map = new int[n]; Array.Fill(map, -1); var seen = new Dictionary<Key, int>(n); var ord = new List<int>(n);
        for (int q = 0; q < t.I.Length; q++)
        {
            int v = t.I[q]; if (map[v] < 0)
            {
                var k = new Key(MemoryMarshal.Read<ulong>(Pad(t.P, v)), (uint)(t.N[v * 2] | t.N[v * 2 + 1] << 16), (uint)(t.U[v * 2] | t.U[v * 2 + 1] << 16), U4(t.C, v), U4(t.J, v), U4(t.W, v), U4(t.M, v));
                if (!seen.TryGetValue(k, out int o)) { o = ord.Count; ord.Add(v); seen[k] = o; }
                map[v] = o;
            }
            t.I[q] = map[v];
        }
        // 量化后面积为零的三角丢掉
        var I = new List<int>(t.I.Length); for (int q = 0; q < t.I.Length; q += 3) { int a = t.I[q], b = t.I[q + 1], c = t.I[q + 2]; if (a != b && b != c && a != c) { I.Add(a); I.Add(b); I.Add(c); } }
        t.I = I.ToArray(); int m = ord.Count; t.P = Re(t.P, ord, 3); t.N = Re(t.N, ord, 2); t.U = Re(t.U, ord, 2); t.C = Re(t.C, ord, 4); t.J = Re(t.J, ord, 4); t.W = Re(t.W, ord, 4); t.M = Re(t.M, ord, 4); t.Verts = m;
    }
    readonly record struct Key(ulong p, uint n, uint u, uint c, uint j, uint w, uint m);
    static uint U4(byte[] a, int v) => BitConverter.ToUInt32(a, v * 4);
    static byte[] Pad(ushort[] p, int v) { var b = new byte[8]; BitConverter.TryWriteBytes(b.AsSpan(0), p[v * 3]); BitConverter.TryWriteBytes(b.AsSpan(2), p[v * 3 + 1]); BitConverter.TryWriteBytes(b.AsSpan(4), p[v * 3 + 2]); return b; }
    static T[] Re<T>(T[] a, List<int> o, int k) { var r = new T[o.Count * k]; for (int i = 0; i < o.Count; i++) Array.Copy(a, o[i] * k, r, i * k, k); return r; }

    static void Put16(Stream s, ushort[] a, int k)
    {
        int n = a.Length / k; var lo = new byte[n]; var hi = new byte[n];
        for (int c = 0; c < k; c++) { int p = 0; for (int i = 0; i < n; i++) { int v = a[i * k + c]; short d = (short)(v - p); p = v; ushort z = (ushort)((d << 1) ^ (d >> 15)); lo[i] = (byte)z; hi[i] = (byte)(z >> 8); } s.Write(lo); s.Write(hi); }
    }
    static void Put8(Stream s, byte[] a, int k) { int n = a.Length / k; var o = new byte[n]; for (int c = 0; c < k; c++) { byte p = 0; for (int i = 0; i < n; i++) { byte v = a[i * k + c]; o[i] = (byte)(v - p); p = v; } s.Write(o); } }

    public static byte[] Encode(MeshTier t, int quality)
    {
        var s = new MemoryStream(); Put16(s, t.P, 3); Put16(s, t.N, 2); Put16(s, t.U, 2); Put8(s, t.C, 4); Put8(s, t.J, 4); Put8(s, t.W, 4); Put8(s, t.M, 4);
        // 索引：离“下一个新顶点”多远。绝大多数是 0 或很小的数
        int h = 0; var ib = new MemoryStream(); foreach (int v in t.I) { uint d = (uint)(h - v); if (v == h) h++; while (d >= 128) { ib.WriteByte((byte)(d | 128)); d >>= 7; } ib.WriteByte((byte)d); }
        s.Write(BitConverter.GetBytes((int)ib.Length)); ib.WriteTo(s);
        var src = s.ToArray(); var dst = new byte[BrotliEncoder.GetMaxCompressedLength(src.Length)]; if (!BrotliEncoder.TryCompress(src, dst, out int w, quality, 24)) throw new Exception("压缩失败");
        var o = new MemoryStream(); var bw = new BinaryWriter(o); bw.Write(src.Length); bw.Write(t.Verts); bw.Write(t.I.Length); foreach (var f in t.Min) bw.Write(f); foreach (var f in t.Ext) bw.Write(f); bw.Write(dst, 0, w); return o.ToArray();
    }

    static ushort[] Get16(ReadOnlySpan<byte> b, ref int o, int n, int k)
    {
        var a = new ushort[n * k]; for (int c = 0; c < k; c++) { var lo = b.Slice(o, n); var hi = b.Slice(o + n, n); o += n * 2; int p = 0; for (int i = 0; i < n; i++) { int z = lo[i] | hi[i] << 8; p = (p + ((z >> 1) ^ -(z & 1))) & 0xffff; a[i * k + c] = (ushort)p; } }
        return a;
    }
    static byte[] Get8(ReadOnlySpan<byte> b, ref int o, int n, int k) { var a = new byte[n * k]; for (int c = 0; c < k; c++) { var q = b.Slice(o, n); o += n; byte p = 0; for (int i = 0; i < n; i++) { p += q[i]; a[i * k + c] = p; } } return a; }

    public static MeshTier Decode(ReadOnlySpan<byte> e, string name)
    {
        int raw = BitConverter.ToInt32(e), n = BitConverter.ToInt32(e[4..]), ni = BitConverter.ToInt32(e[8..]); var t = new MeshTier { Name = name, Verts = n };
        for (int i = 0; i < 3; i++) { t.Min[i] = BitConverter.ToSingle(e[(12 + i * 4)..]); t.Ext[i] = BitConverter.ToSingle(e[(24 + i * 4)..]); }
        var buf = System.Buffers.ArrayPool<byte>.Shared.Rent(raw);
        try
        {
            if (!BrotliDecoder.TryDecompress(e[36..], buf, out int w) || w != raw) throw new Exception("解压失败 " + name);
            ReadOnlySpan<byte> b = buf.AsSpan(0, raw); int o = 0; t.P = Get16(b, ref o, n, 3); t.N = Get16(b, ref o, n, 2); t.U = Get16(b, ref o, n, 2); t.C = Get8(b, ref o, n, 4); t.J = Get8(b, ref o, n, 4); t.W = Get8(b, ref o, n, 4); t.M = Get8(b, ref o, n, 4);
            o += 4; int h = 0; t.I = new int[ni]; for (int i = 0; i < ni; i++) { uint d = 0; int sh = 0; byte c; do { c = b[o++]; d |= (uint)(c & 127) << sh; sh += 7; } while (c >= 128); int v = h - (int)d; if (d == 0) h++; t.I[i] = v; }
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buf); }
        return t;
    }
}
