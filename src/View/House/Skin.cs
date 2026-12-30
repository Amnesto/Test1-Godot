using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    // 建筑的贴图层和材质。源图是 WebP；读进来当场压成 BC3（颜色加粗糙度）和 BC5（法线），一层两张共 2.8 MB，不压是 11 MB
    sealed class Skin
    {
        public static readonly string[] Keys = ["rubble", "pale", "ashlar", "poly", "brick", "plaster", "clay", "adobe", "plank", "dark", "thatch", "reed", "barrel", "tile", "pan", "slate", "shingle", "marble", "rock", "mud", "stony"];
        public static readonly float[] Sc = [2.4f, 2.6f, 3, 3.4f, 1.9f, 3, 3, 2.3f, 2, 2, 2.4f, 2.2f, 2.1f, 2, 2.2f, 2, 2, 3, 4.5f, 3, 3]; // 一格贴图几米
        public const byte None = 31; public static int K(string k) => Array.IndexOf(Keys, k);

        public readonly byte[] Layer = new byte[Keys.Length]; Rid _c, _n; readonly Vector4[] _mean = new Vector4[32]; readonly List<Rid> _mats = []; static readonly Dictionary<string, Shader> _sh = []; float _snow = -1, _wet = -1, _night = -1;

        // 需要哪几种就读哪几种
        public void Load(IEnumerable<string> want)
        {
            var L = new List<int>(); foreach (var k in want) { int i = K(k); if (i >= 0 && !L.Contains(i)) L.Add(i); } L.Sort(); Array.Fill(Layer, None); for (int i = 0; i < L.Count; i++) Layer[L[i]] = (byte)i;
            var mj = JsonDocument.Parse(File.ReadAllBytes(Assets.D("tex/ground/mean.json"))).RootElement; Array.Fill(_mean, Vector4.One); for (int i = 0; i < L.Count; i++) { var m = mj.GetProperty(Keys[L[i]]); _mean[i] = new Vector4(1 / m[0].GetSingle(), 1 / m[1].GetSingle(), 1 / m[2].GetSingle(), 1); }
            var C = new Image[L.Count]; var N = new Image[L.Count]; Parallel.For(0, L.Count, i => { var c = Px($"tex/ground/{Keys[L[i]]}_c.webp", out int w); var n = Px($"tex/ground/{Keys[L[i]]}_n.webp", out int v); if (w != v) throw new Exception("颜色和法线贴图大小不一 " + Keys[L[i]]); for (int k = 0; k < c.Length; k += 4) c[k + 3] = n[k + 2]; C[i] = Pack(c, w, false); N[i] = Pack(n, w, true); });
            _c = RenderingServer.Texture2DLayeredCreate(new Godot.Collections.Array<Image>(C), RenderingServer.TextureLayeredType.Layered2DArray); _n = RenderingServer.Texture2DLayeredCreate(new Godot.Collections.Array<Image>(N), RenderingServer.TextureLayeredType.Layered2DArray);
        }
        static byte[] Px(string f, out int w) { using var im = new Image(); if (im.LoadWebpFromBuffer(File.ReadAllBytes(Assets.D(f))) != Error.Ok) throw new Exception("贴图读不出来 " + f); im.Convert(Image.Format.Rgba8); w = im.GetWidth(); if (w != im.GetHeight() || (w & (w - 1)) != 0) throw new Exception("贴图不是 2 的幂 " + f); return im.GetData(); }

        // 各种材质共用一份着色器源码，用宏区分：PIECE 碎块（位置查表），TWO 双面
        public Rid Mat(string def = "")
        {
            Shader s; lock (_sh) if (!_sh.TryGetValue(def, out s)) { var d = ""; foreach (var q in def.Split(' ', StringSplitOptions.RemoveEmptyEntries)) d += $"#define {q}\n"; _sh[def] = s = new Shader { Code = $"shader_type spatial;\n{d}#include \"res://shaders/house.gdshaderinc\"\n" }; }
            var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, s.GetRid()); RenderingServer.MaterialSetParam(m, "ca", _c); RenderingServer.MaterialSetParam(m, "na", _n); RenderingServer.MaterialSetParam(m, "mean", _mean); if (_snow >= 0) Env(m); _mats.Add(m); return m;
        }
        void Env(Rid m) { RenderingServer.MaterialSetParam(m, "env", new Vector4(_snow, _wet, _night, 0)); }
        // 雪、雨、夜：变了才送
        public void Weather(float snow, float wet, float night) { if (MathF.Abs(snow - _snow) < .004f && MathF.Abs(wet - _wet) < .004f && MathF.Abs(night - _night) < .004f) return; _snow = snow; _wet = wet; _night = night; foreach (var m in _mats) Env(m); }
        public void Drop(Rid m) { if (_mats.Remove(m)) RenderingServer.FreeRid(m); }
        public void Free() { foreach (var m in _mats) RenderingServer.FreeRid(m); _mats.Clear(); if (_c.IsValid) { RenderingServer.FreeRid(_c); RenderingServer.FreeRid(_n); } }

        // ---- 压缩 ----
        static unsafe Image Pack(byte[] a, int w, bool nrm)
        {
            var o = new MemoryStream(w * w * 4 / 3 + 64); int s = w;
            byte* p = stackalloc byte[64]; for (; ; )
            {
                int b = Math.Max(1, s / 4); var q = new byte[b * b * 16];
                fixed (byte* A = a) fixed (byte* Q = q)
                {
                    for (int y = 0; y < b; y++) for (int x = 0; x < b; x++) { for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) *(uint*)(p + (j * 4 + i) * 4) = *(uint*)(A + (Math.Min(s - 1, y * 4 + j) * s + Math.Min(s - 1, x * 4 + i)) * 4); byte* d = Q + (y * b + x) * 16; if (nrm) { Bc4(p, d); Bc4(p + 1, d + 8); } else { Bc4(p + 3, d); Bc1(p, d + 8); } }
                }
                o.Write(q); if (s == 1) break; int h = s / 2; var n = new byte[h * h * 4];
                for (int y = 0; y < h; y++) for (int x = 0; x < h; x++) for (int k = 0; k < 4; k++) { int i0 = (y * 2 * s + x * 2) * 4 + k, i1 = i0 + 4, i2 = i0 + s * 4, i3 = i2 + 4; if (nrm || k == 3) n[(y * h + x) * 4 + k] = (byte)((a[i0] + a[i1] + a[i2] + a[i3] + 2) >> 2); else n[(y * h + x) * 4 + k] = (byte)(MathF.Sqrt((a[i0] * a[i0] + a[i1] * a[i1] + a[i2] * a[i2] + a[i3] * a[i3]) * .25f) + .5f); } // 颜色按近似线性光平均
                a = n; s = h;
            }
            return Image.CreateFromData(w, w, true, nrm ? Image.Format.RgtcRg : Image.Format.Dxt5, o.ToArray());
        }
        static unsafe void Bc4(byte* p, byte* o)
        {
            int lo = 255, hi = 0; for (int i = 0; i < 16; i++) { int v = p[i * 4]; if (v < lo) lo = v; if (v > hi) hi = v; }
            o[0] = (byte)hi; o[1] = (byte)lo; ulong b = 0; if (hi > lo) { int d = hi - lo; for (int i = 0; i < 16; i++) { int t = ((p[i * 4] - lo) * 14 + d) / (2 * d); ulong c = t >= 7 ? 0ul : t <= 0 ? 1ul : (ulong)(8 - t); b |= c << (i * 3); } }
            for (int i = 0; i < 6; i++) o[2 + i] = (byte)(b >> (i * 8));
        }
        // 主轴拟合：协方差矩阵迭代几次求方向，两端取投影的极值
        static unsafe void Bc1(byte* p, byte* o)
        {
            float mr = 0, mg = 0, mb = 0; for (int i = 0; i < 16; i++) { mr += p[i * 4]; mg += p[i * 4 + 1]; mb += p[i * 4 + 2]; } mr /= 16; mg /= 16; mb /= 16; float rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0;
            for (int i = 0; i < 16; i++) { float r = p[i * 4] - mr, g = p[i * 4 + 1] - mg, b = p[i * 4 + 2] - mb; rr += r * r; rg += r * g; rb += r * b; gg += g * g; gb += g * b; bb += b * b; }
            float x = rr + rg + rb, y = rg + gg + gb, z = rb + gb + bb; if (MathF.Abs(x) + MathF.Abs(y) + MathF.Abs(z) < 1e-3f) { x = y = z = 1; } for (int k = 0; k < 3; k++) { float a = x * rr + y * rg + z * rb, b = x * rg + y * gg + z * gb, c = x * rb + y * gb + z * bb, m = MathF.Max(MathF.Abs(a), MathF.Max(MathF.Abs(b), MathF.Abs(c))); if (m < 1e-6f) break; x = a / m; y = b / m; z = c / m; }
            float l = 1 / MathF.Sqrt(x * x + y * y + z * z + 1e-9f); x *= l; y *= l; z *= l; float t0 = 1e9f, t1 = -1e9f; for (int i = 0; i < 16; i++) { float t = (p[i * 4] - mr) * x + (p[i * 4 + 1] - mg) * y + (p[i * 4 + 2] - mb) * z; t0 = MathF.Min(t0, t); t1 = MathF.Max(t1, t); } float ins = (t1 - t0) / 18; t0 += ins; t1 -= ins;
            [MethodImpl(MethodImplOptions.AggressiveInlining)] static int Q5(float v) => Math.Clamp((int)(v * 31 / 255 + .5f), 0, 31); [MethodImpl(MethodImplOptions.AggressiveInlining)] static int Q6(float v) => Math.Clamp((int)(v * 63 / 255 + .5f), 0, 63);
            int c0 = Q5(mr + x * t1) << 11 | Q6(mg + y * t1) << 5 | Q5(mb + z * t1), c1 = Q5(mr + x * t0) << 11 | Q6(mg + y * t0) << 5 | Q5(mb + z * t0); if (c0 < c1) (c0, c1) = (c1, c0); uint bits = 0;
            if (c0 != c1)
            {
                float r0 = (c0 >> 11) * 255 / 31f, g0 = (c0 >> 5 & 63) * 255 / 63f, b0 = (c0 & 31) * 255 / 31f, dr = (c1 >> 11) * 255 / 31f - r0, dg = (c1 >> 5 & 63) * 255 / 63f - g0, db = (c1 & 31) * 255 / 31f - b0, k = 3 / (dr * dr + dg * dg + db * db);
                for (int i = 0; i < 16; i++) { int t = (int)(((p[i * 4] - r0) * dr + (p[i * 4 + 1] - g0) * dg + (p[i * 4 + 2] - b0) * db) * k + .5f); bits |= (t <= 0 ? 0u : t >= 3 ? 1u : (uint)(t + 1)) << (i * 2); }
            }
            o[0] = (byte)c0; o[1] = (byte)(c0 >> 8); o[2] = (byte)c1; o[3] = (byte)(c1 >> 8); *(uint*)(o + 4) = bits;
        }
    }
}
