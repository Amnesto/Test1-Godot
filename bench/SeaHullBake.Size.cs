using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Era.Io;
using Era.Sim.Sea;

namespace Era.Bench;

public static partial class SeaHullBake
{
    // 看一包里每一样东西压完多大：SeaHullBake size 文件…
    static int Sizes(string[] files)
    {
        var sum = new SortedDictionary<string, long>(StringComparer.Ordinal); void Add(string k, byte[] b) { var d = new byte[BrotliEncoder.GetMaxCompressedLength(b.Length) + 16]; BrotliEncoder.TryCompress(b, d, out int w, 9, 24); sum[k] = sum.GetValueOrDefault(k) + w; }
        foreach (var f in files)
        {
            var p = ShipPack.Open(f); Add("json", System.Text.Encoding.UTF8.GetBytes(p.J.GetRawText())); foreach (var e in p.J.GetProperty("hull").EnumerateObject()) Add("json.hull." + e.Name, System.Text.Encoding.UTF8.GetBytes(e.Value.GetRawText())); if (p.J.TryGetProperty("view", out var vw)) foreach (var e in vw.EnumerateObject()) Add("json.view." + e.Name, System.Text.Encoding.UTF8.GetBytes(e.Value.GetRawText()));
            foreach (string s in p.P.Names) { var b = p.P.Get(s); Add("seg." + s, b); var L = RMesh.Split(b); for (int i = 0; i < L.Length; i++) { var m = L[i]; string k = s + i; Add("seg." + k, RMesh.Join([m])); byte[] D16(ushort[] a, int n, int c) { int N = a.Length / n; var o = new byte[N * 2]; int q = 0; for (int j = 0; j < N; j++) { int v = a[j * n + c]; short d = (short)(v - q); q = v; ushort z = (ushort)((d << 1) ^ (d >> 15)); o[j] = (byte)z; o[N + j] = (byte)(z >> 8); } return o; } byte[] D8(byte[] a, int n, int c) { int N = a.Length / n; var o = new byte[N]; byte q = 0; for (int j = 0; j < N; j++) { o[j] = (byte)(a[j * n + c] - q); q = a[j * n + c]; } return o; } if (s == "M" || s == "C") { for (int c = 0; c < 3; c++) Add($"{k}.p{c}", D16(m.P, 3, c)); for (int c = 0; c < 2; c++) Add($"{k}.n{c}", D16(m.N, 2, c)); for (int c = 0; c < m.NX; c++) Add($"{k}.x{c}", D16(m.X, m.NX, c)); for (int c = 0; c < m.NB; c++) Add($"{k}.b{c}", D8(m.B, m.NB, c)); var ms = new MemoryStream(); int h = 0; foreach (int v in m.I) { uint d = (uint)(h - v); if (v == h) h++; while (d >= 128) { ms.WriteByte((byte)(d | 128)); d >>= 7; } ms.WriteByte((byte)d); } Add($"{k}.i", ms.ToArray()); } } }
        }
        foreach (var (k, v) in sum) Console.WriteLine($"{k,-20} {v / 1024.0,9:0.0} KB"); return 0;
    }
}
