using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 海岸：一张跟着镜头换粗细的地形（近处一格几米，远处几百米，接缝处慢慢变过去），上面的林子、镇子、炮台、码头另外两个文件。海底也是它
public sealed partial class SeaCoast : ISeaPart
{
    const int G = 32; [StructLayout(LayoutKind.Sequential)] struct Node { public Vector4 A, B, C, D; }
    SeaRelief _r; public SeaRelief Relief => _r; CoastBio _bio; float _cell, _root, _rk, _deep, _eh = 1, _hs; int _top; Row16<Node> _row; Rid _mesh, _mat, _hf, _hw, _cov, _lit, _cov2, _lit2, _arr; Shader _sh; readonly Dictionary<long, (float lo, float hi)> _box = []; Image[] _tex; SeaCover _c; Vector3 _sun; bool _under;
    public Rid Mat => _mat; public bool Any => _r != null;

    public void Prepare(SeaStage s)
    {
        _r = SeaRelief.Of(s.Map); if (_r == null) return; _bio = SeaCoastLook.Of(s.Map.Def?.Bio); _sun = s.Light(SkyPart.Palette(s.Desc)).Sun; int q = s.Q.Level; _cell = _r.Cell * (q < 1 ? 1 : .5f); _rk = q switch { 0 => 2.6f, 1 => 3.6f, 2 => 5, _ => 7 }; _root = _cell * G; _top = 0; while (_root < _r.Wf * 2) { _root *= 2; _top++; }
        _deep = 2.85f * _bio.Clear; _c = new SeaCover(_r, _bio, _sun, s.Map.Def, _r.W) { Far = new SeaCover(_r, _bio, _sun, s.Map.Def, _r.Wf) }; Parallel.Invoke(() => _c.Fill(), () => _c.Far.Fill(), () => _tex = Textures(q, Names), () => Homes(s)); Parallel.Invoke(_c.Shade, _c.Far.Shade); Woods(s);
    }
    // 地面贴图：每种存 明暗、法线、偏黄偏蓝，颜色由地方的配色给，所以十四种地貌共用一套
    static readonly string[] Names = ["grass", "ground/rock", "ground/sand", "ground/pebble", "dirt", "ground/mud"];
    static Image[] Textures(int q, string[] Names)
    {
        var o = new Image[Names.Length]; Parallel.For(0, o.Length, i =>
        {
            Image L(string f) { var im = new Image(); if (im.LoadWebpFromBuffer(File.ReadAllBytes(Assets.D("tex/" + Names[i] + f))) != Error.Ok) throw new Exception("海岸贴图读不出来 " + Names[i]); im.Convert(Image.Format.Rgba8); int z = q < 2 ? 512 : 1024; if (im.GetWidth() != z) im.Resize(z, z, Image.Interpolation.Lanczos); return im; }
            using var c = L("_c.webp"); using var n = L("_n.webp"); var a = c.GetData(); var b = n.GetData(); double sum = 0, tint = 0; int m = a.Length / 4; Span<float> lin = stackalloc float[256]; for (int k = 0; k < 256; k++) lin[k] = MathF.Pow(k / 255f, 2.2f); for (int k = 0; k < m; k++) { float r = lin[a[k * 4]], g = lin[a[k * 4 + 1]], l = lin[a[k * 4 + 2]]; sum += .3f * r + .55f * g + .15f * l; tint += (r - l) / (r + g + l + .001f); } float mean = (float)(sum / m), mt = (float)(tint / m); bool flip = Names[i].StartsWith("ground/");
            for (int k = 0; k < m; k++) { float r = lin[a[k * 4]], g = lin[a[k * 4 + 1]], l = lin[a[k * 4 + 2]], y = (.3f * r + .55f * g + .15f * l) / mean, t = (r - l) / (r + g + l + .001f) - mt; a[k * 4] = (byte)Math.Clamp(y * 85, 0, 255); a[k * 4 + 1] = b[k * 4]; a[k * 4 + 2] = flip ? (byte)(255 - b[k * 4 + 1]) : b[k * 4 + 1]; a[k * 4 + 3] = (byte)Math.Clamp(128 + t * 300, 0, 255); }
            var im = Image.CreateFromData(c.GetWidth(), c.GetHeight(), false, Image.Format.Rgba8, a); im.GenerateMipmaps(); o[i] = im;
        }); return o;
    }

    public void Load(SeaStage s)
    {
        if (_r == null) return; void P(string n, Variant v) => RenderingServer.MaterialSetParam(_mat, n, v);
        var p = new Vector3[(G + 1) * (G + 1)]; var ix = new int[G * G * 6]; for (int j = 0; j <= G; j++) for (int i = 0; i <= G; i++) p[j * (G + 1) + i] = new(i, 0, j); for (int j = 0, k = 0; j < G; j++) for (int i = 0; i < G; i++) { int a = j * (G + 1) + i, b = a + 1, c = a + G + 1, d = c + 1; if (((i ^ j) & 1) == 0) { ix[k++] = a; ix[k++] = b; ix[k++] = d; ix[k++] = a; ix[k++] = d; ix[k++] = c; } else { ix[k++] = a; ix[k++] = b; ix[k++] = c; ix[k++] = b; ix[k++] = d; ix[k++] = c; } }
        _mesh = FxMesh.Make(p, ix); _sh = Assets.Gd("sea_coast"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); _hf = _r.Tex(); _hw = _r.TexF(); P("hf", _hf); P("hw", _hw); P("hfw", new Vector4(_r.W, _r.Cell, _r.N + 1, _r.Wf)); P("hww", new Vector4(_r.Wf, _r.CellF, SeaRelief.Nf + 1, _rk));
        _cov = _c.Tex(false); _lit = _c.Tex(true); _cov2 = _c.Far.Tex(false); _lit2 = _c.Far.Tex(true); P("cov", _cov); P("lit", _lit); P("cov2", _cov2); P("lit2", _lit2); P("covw", new Vector4(_r.W, SeaCover.N, _r.Wf, 0)); var im = new Godot.Collections.Array<Image>(_tex); _arr = RenderingServer.Texture2DLayeredCreate(im, RenderingServer.TextureLayeredType.Layered2DArray); foreach (var i in _tex) i.Dispose(); _tex = null; P("mats", _arr);
        P("cG", _bio.G); P("cF", _bio.F); P("cR", _bio.R); P("cS", _bio.S); P("bk", new Vector4(_bio.Trees, _bio.Fields, _canopy, s.Map.Def?.Bio == "kent" ? 1 : 0)); P("alp", s.Map.Def?.Bio switch { "north" => new Vector2(330, 620), "moor" => new Vector2(260, 1500), "med" => new Vector2(1100, 2600), "pont" => new Vector2(950, 2400), "bret" => new Vector2(420, 1800), _ => new Vector2(1500, 4000) }); P("runup", .8f + MathF.Min(s.Env.Waves.Hs, 4) * .35f); P("treed", _treeFar);
        _row = new Row16<Node>(_mesh, _mat, s.Scenario, 512, new Aabb(-_r.Wf, -4000, -_r.Wf, 2 * _r.Wf, 8000, 2 * _r.Wf)); LoadWoods(s); LoadHomes(s);
    }

    // 一块地最低、最高多少。头一次用到才算
    (float lo, float hi) Box(int l, int i, int j, float x, float z, float S)
    {
        long k = (long)l << 56 | (long)(i + (1 << 20)) << 28 | (uint)(j + (1 << 20)); if (_box.TryGetValue(k, out var b)) return b; float lo = 1e9f, hi = -1e9f; for (int v = 0; v <= 10; v++) for (int u = 0; u <= 10; u++) { float y = _r.Y(x + u * S / 10, z + v * S / 10); lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); } float pad = S * .02f; return _box[k] = (lo - 3 - pad, hi + 3 + pad + (hi > 2 ? _canopy : 0));
    }
    public void Frame(SeaStage s)
    {
        if (_r == null) return; _under = s.Eye.Y < s.WaterY(s.Eye.X, s.Eye.Z); _eh = MathF.Max(1, s.Eye.Y - s.WaterY(s.Eye.X, s.Eye.Z)); _hs = s.Env.Waves.Hs * .5f; _row.N = 0; Pick(s, _top, 0, 0, -_root / 2, -_root / 2, _root); _row.Flush(); FrameWoods(s); FrameHomes(s);
    }
    void Pick(SeaStage s, int l, int i, int j, float x, float z, float S)
    {
        if (x > _r.Wf || z > _r.Wf || x + S < -_r.Wf || z + S < -_r.Wf) return; var (lo, hi) = Box(l, i, j, x, z, S); float h = (hi - lo) * .5f; var c = new Vector3(x + S * .5f, (lo + hi) * .5f, z + S * .5f); if (!s.Sees(c, MathF.Sqrt(S * S * .5f + h * h))) return;
        float dx = MathF.Max(0, MathF.Abs(s.Eye.X - c.X) - S * .5f), dz = MathF.Max(0, MathF.Abs(s.Eye.Z - c.Z) - S * .5f), dy = MathF.Max(0, MathF.Abs(s.Eye.Y - c.Y) - h), d = MathF.Sqrt(dx * dx + dy * dy + dz * dz) * s.Fovk; if (hi < -1 && !_under && hi + _hs < -_deep / (.9f + .75f * MathF.Sqrt(1 + (dx * dx + dz * dz) / (_eh * _eh)))) return; // 从这个角度透不过水看见的海底不画
        if (l > 0 && d < S * .5f * _rk) { float H = S * .5f; for (int k = 0; k < 4; k++) Pick(s, l - 1, i * 2 + (k & 1), j * 2 + (k >> 1), x + (k & 1) * H, z + (k >> 1) * H, H); return; }
        ref var n = ref _row.Add(); n.A = new(x, z, S / G, S * _rk / s.Fovk);
    }
    public void Unload(SeaStage s) { FreeWoods(); FreeHomes(); _row?.Free(); _row = null; Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); Rd.FreeRs(ref _hf); Rd.FreeRs(ref _hw); Rd.FreeRs(ref _cov); Rd.FreeRs(ref _lit); Rd.FreeRs(ref _cov2); Rd.FreeRs(ref _lit2); Rd.FreeRs(ref _arr); if (_tex != null) foreach (var i in _tex) i?.Dispose(); _tex = null; }
}

// 地上长着什么：林子、田、镇子占的地；太阳照不照得到、天露出几成。开场在后台算好，一格十几到几十米
public sealed class SeaCover(SeaRelief r, CoastBio bio, Vector3 sun, SeaMapDef def, float w)
{
    public const int N = 1024; readonly byte[] _c = new byte[N * N * 4], _l = new byte[N * N * 4]; readonly float _w = w; public SeaCover Far; // Far 图外面接着铺的那一张，格子粗些：林子和田不会断在图边上
    readonly int _s = (def?.Year ?? 0) + 7; public readonly List<(float x, float z, float r)> Clear = []; // Clear 镇子、炮台：不长树、不种田
    static float Fb(float x, float z, int s, int n) => Math.Clamp(((float)SeaLand.Fb(x, z, s, n) - .5f) * 2.1f + .5f, 0, 1);
    public void Fill() => Parallel.For(0, N, j =>
    {
        float z = -_w + (j + .5f) * 2 * _w / N; for (int i = 0; i < N; i++)
        {
            float x = -_w + (i + .5f) * 2 * _w / N, h = r.Y(x, z); int o = (j * N + i) * 4; if (h < .5f) continue; float sl = r.Slope(x, z), n1 = Fb(x / 900, z / 900, _s, 2), n2 = Fb(x / 260, z / 260, _s + 9, 2), n3 = _w > 40 * N ? .5f : Fb(x / 70, z / 70, _s + 21, 2), n = n1 * .42f + n2 * .38f + n3 * .20f;
            // 田开在平缓、不靠海浪的地方；林子长在山坡、沟里和田不要的地方
            float fd = bio.Fields <= 0 ? 0 : M0.Ss(.24f, .10f, sl) * M0.Ss(2.5f, 6, h) * M0.Ss(180, 90, h) * M0.Ss(1.02f - bio.Fields * .95f, .88f - bio.Fields * .95f, 1 - Fb(x / 1100, z / 1100, _s + 40, 2));
            float t0 = .66f - bio.Trees * .42f - M0.Ss(.10f, .30f, sl) * .06f, fo = bio.Trees <= 0 ? 0 : M0.Ss(t0, t0 + .07f, n) * M0.Ss(.75f, .48f, sl) * M0.Ss(2.6f, 6, h) * M0.Ss(900, 600, h + n2 * 200) * (1 - .92f * fd); _c[o] = B(fo); _c[o + 1] = B(fd * (1 - fo)); _c[o + 3] = B(n2);
        }
    });
    static byte B(float v) => (byte)Math.Clamp(v * 255 + .5f, 0, 255);
    public float Wood(float x, float z) => At(_c, 0, x, z); public float Field(float x, float z) => At(_c, 1, x, z); public float Town(float x, float z) => At(_c, 2, x, z);
    float At(byte[] a, int c, float x, float z) { if (Far != null && MathF.Max(MathF.Abs(x), MathF.Abs(z)) > _w * .98f) return Far.At(a == _c ? Far._c : Far._l, c, x, z); float u = Math.Clamp((x + _w) / (2 * _w) * N - .5f, 0, N - 1.001f), v = Math.Clamp((z + _w) / (2 * _w) * N - .5f, 0, N - 1.001f); int i = (int)u, j = (int)v, o = (j * N + i) * 4 + c; u -= i; v -= j; return ((a[o] * (1 - u) + a[o + 4] * u) * (1 - v) + (a[o + N * 4] * (1 - u) + a[o + N * 4 + 4] * u) * v) / 255f; }
    // 镇子里外、山的影子、山谷里暗多少
    public void Shade()
    {
        foreach (var (cx, cz, cr) in Clear) { int i0 = Ix(cx - cr * 1.5f), i1 = Ix(cx + cr * 1.5f), j0 = Ix(cz - cr * 1.5f), j1 = Ix(cz + cr * 1.5f); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float x = -_w + (i + .5f) * 2 * _w / N, z = -_w + (j + .5f) * 2 * _w / N, k = M0.Ss(cr * 1.35f, cr * .8f, MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz))); if (k <= 0) continue; int o = (j * N + i) * 4; _c[o] = (byte)(_c[o] * (1 - k)); _c[o + 1] = (byte)(_c[o + 1] * (1 - k)); _c[o + 2] = Math.Max(_c[o + 2], B(k)); } }
        float top = 0; foreach (float h in r.H) top = MathF.Max(top, h); float sl = MathF.Sqrt(sun.X * sun.X + sun.Z * sun.Z), ux = sun.X / MathF.Max(sl, .01f), uz = sun.Z / MathF.Max(sl, .01f), up = sun.Y / MathF.Max(sl, .01f), step = 2 * _w / N;
        Parallel.For(0, N, j =>
        {
            float z = -_w + (j + .5f) * step; for (int i = 0; i < N; i++)
            {
                float x = -_w + (i + .5f) * step, h = r.Y(x, z); int o = (j * N + i) * 4; if (h < -1) { _l[o] = _l[o + 1] = 255; continue; } h = MathF.Max(h, 0) + 1.5f; float lit = 1, d = step * 1.2f; for (int k = 0; k < 90 && h + d * up < top + 5; k++) { float over = r.Y(x + ux * d, z + uz * d) - (h + d * up); lit = MathF.Min(lit, 1 - over / (d * .03f + 2)); if (lit <= 0) break; d *= 1.07f; d += step * .5f; }
                float sky = 0; for (int a = 0; a < 8; a++) { var (sa, ca) = MathF.SinCos(a * MathF.Tau / 8 + .3f); float m = 0; for (float q = step * 1.5f; q < 1400; q *= 1.9f) m = MathF.Max(m, (r.Y(x + sa * q, z + ca * q) - h) / q); float si = m / MathF.Sqrt(1 + m * m); sky += 1 - si; } _l[o] = B(Math.Clamp(lit, 0, 1)); _l[o + 1] = B(sky / 8);
            }
        });
    }
    int Ix(float v) => Math.Clamp((int)((v + _w) / (2 * _w) * N), 0, N - 1); public float Sky(float x, float z) => At(_l, 1, x, z); public float Lit(float x, float z) => At(_l, 0, x, z);
    public Rid Tex(bool light) { using var im = Image.CreateFromData(N, N, false, Image.Format.Rgba8, light ? _l : _c); im.GenerateMipmaps(); return RenderingServer.Texture2DCreate(im); }
}
