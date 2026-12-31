using System;
using System.Threading.Tasks;
using Godot;

namespace Era.View.Sea;

// 白沫的花纹，开战前算一张：R 沫（大大小小的圆孔把一片沫撑开，剩下的是粗细不匀的筋），G 细泡，B 大块的浓淡，A 高低。R 按名次摊平：取 1−c 做门槛，盖住的正好是 c 成
static class SeaFoam
{
    public const int N = 1024;
    static float H(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xffffff) / 16777216f; }
    static float Val(float x, float y, int p, int s) { int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float u = x - i, v = y - j; int W(int a) => ((a % p) + p) % p; float G(int m, int n) { var (sn, cs) = MathF.SinCos(H(W(i + m), W(j + n), s) * MathF.Tau); return cs * (u - m) + sn * (v - n); } float a = G(0, 0), b = G(1, 0), c = G(0, 1), d = G(1, 1); u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10); return .5f + .85f * (a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v); }
    static float Fbm(float x, float y, int p, int s, int o) { float v = 0, a = .5f; for (int i = 0; i < o; i++) { v += a * Val(x, y, p, s + i); x *= 2; y *= 2; p *= 2; a *= .5f; } return v / (1 - a * 2); }
    // 离最近的孔心多远，按孔的大小折过：0 在孔心，1 上下在两孔之间的筋上。孔有大有小、有的地方根本没有孔，筋就有粗有细，不是一张匀匀的网
    static float Hole(float x, float y, int p, int s)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float a = 9; for (int n = -2; n < 3; n++) for (int m = -2; m < 3; m++) { int cx = ((i + m) % p + p) % p, cy = ((j + n) % p + p) % p; float r = H(cx, cy, s + 13); r = .34f + .95f * r * r; float dx = i + m + H(cx, cy, s) - x, dy = j + n + H(cx, cy, s + 7) - y, k = .75f + .5f * H(cx, cy, s + 17), d = (dx * dx * k + dy * dy / k) / (r * r); if (d < a) a = d; }
        return MathF.Min(MathF.Sqrt(a), 1.6f) / 1.6f;
    }
    public static Image Make()
    {
        var v = new float[N * N]; var px = new byte[N * N * 4]; Parallel.For(0, N, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u0 = x / (float)N, w0 = y / (float)N, wx = Fbm(u0 * 6, w0 * 6, 6, 11, 5) - .5f, wy = Fbm(u0 * 6, w0 * 6, 6, 31, 5) - .5f, fx = Fbm(u0 * 40, w0 * 40, 40, 51, 3) - .5f, fy = Fbm(u0 * 40, w0 * 40, 40, 71, 3) - .5f, u = u0 + wx * .13f + fx * .010f, w = w0 + wy * .13f + fy * .010f;
                float a = Hole(u * 8, w * 8, 8, 3), b = Hole(u * 21, w * 21, 21, 5), c = Hole(u * 57, w * 57, 57, 9), big = Fbm(u0 * 4 + wx * .3f, w0 * 4 + wy * .3f, 4, 91, 5), mid = Fbm(u0 * 17 + wx, w0 * 17 + wy, 17, 131, 4), fine = Fbm(u0 * 90, w0 * 90, 90, 171, 3);
                // 大孔、中孔、小孔从一片沫里挖掉；big 决定哪儿厚哪儿薄。厚的地方只剩小孔，薄的地方只剩筋
                float th = Math.Clamp((big - .30f) * 2.5f, 0, 1), l = (big - .5f) * .62f + (mid - .5f) * .62f + (a - .5f) * (.52f - .18f * th) + (b - .5f) * .46f + (c - .5f) * .24f + (fine - .5f) * .16f; v[y * N + x] = l; int o = (y * N + x) * 4;
                px[o + 1] = (byte)(Math.Clamp(c * .75f + (fine - .5f) * .9f + .10f, 0, 1) * 255); px[o + 2] = (byte)(Math.Clamp((big - .5f) * 2.2f + .5f, 0, 1) * 255); px[o + 3] = (byte)(Math.Clamp(.5f + l * .55f + (b - .5f) * .3f, 0, 1) * 255);
            }
        });
        var ix = new int[N * N]; for (int i = 0; i < ix.Length; i++) ix[i] = i; var key = (float[])v.Clone(); Array.Sort(key, ix); for (int i = 0; i < ix.Length; i++) px[ix[i] * 4] = (byte)(i * 255L / ix.Length);
        var im = Image.CreateFromData(N, N, false, Image.Format.Rgba8, px); im.GenerateMipmaps(); return im;
    }
    // 查花纹：盖住一成、两成……时各是什么样，拼一张（只给看图工具用）
    public static Image Sheet()
    {
        using var im = Make(); var px = im.GetData(); float[] cs = [.06f, .15f, .3f, .5f, .7f, .9f]; const int S = 640; var o = Image.CreateEmpty(S * 3, S * 2, false, Image.Format.Rgb8); for (int k = 0; k < 6; k++) for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { int i = (y * N + x) * 4; float r = px[i] / 255f, g = px[i + 1] / 255f, h = px[i + 3] / 255f, c = cs[k], t = r + (g - .5f) * .12f - (1 - c), a = Math.Clamp((t + .04f) / .26f, 0, 1); a = a * (2 - a); float w = .62f + .3f * h; o.SetPixel(k % 3 * S + x, k / 3 * S + y, new Color(.05f + a * (w - .05f), .16f + a * (w - .15f), .21f + a * (w - .19f))); }
        return o;
    }
}
