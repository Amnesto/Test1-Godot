using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;
using Fmt = Godot.RenderingDevice.DataFormat;

namespace Era.View;

// 地上能留下的痕迹：踩踏、翻出来的土、焦痕
public enum Mark : byte { Trample, Churn, Scorch = 3 }

// 地面。地图内是 80×80 块、每块 15 米，按距离换网格；地图外是一张渐疏的大网。颜色在开场用显卡烘一次，战场上的痕迹随时往 Worn 上画
public sealed partial class TerrainPart : IPart
{
    int TN, DN; float Half, Border; const int TG = 5, TD = 30; const float TS = 15; // TG、TD：一块里有几格粗地形、几格细地形
    // ---- 给别的部件用：都是渲染服务器的贴图。Height 401² R 高度 GB 法线 xz；Macro 庄稼高/1.8、泥土、石板、垄；Kind 落叶、岩、岸、特别；Tint 底色开方、a 积水；Worn 踩踏、翻土、焦痕。后四张盖住 ±700 米
    public Rid Height, Tint, Macro, Kind, Worn, Fine; public bool HasDet; public Vector3 Soil;
    bool _sand;
    JsonElement _pal; int _ms, _ws; float[] _ha, _hb, _hc; byte[] _hgt; Image[] _lc, _ln; float[] _mean, _line, _farRiver; float[] _k; FineLand _fine; ushort[] _d0; byte[] _a0, _b0; readonly List<(Vector3[] p, Vector3[] n, int[] i)> _out = [];
    Rid _gc, _gm, _gl, _gr, _fc, _tr, _td, _ta, _tb, _rGr, _rFc, _rTd, _rTa, _rTb, _lcT, _lnT; MipChain _mTr, _mTa, _mTb; readonly List<Rid> _rs = []; readonly List<Shader> _sh = [];
    readonly Rid[] _mesh = new Rid[4], _mat = new Rid[4], _mm = new Rid[4], _in = new Rid[4], _buf = new Rid[4]; Rid _outMat, _shA, _shB, _shC; readonly float[][] _inst = new float[4][], _prev = new float[4][]; readonly int[] _n = new int[4], _pn = new int[4];
    float[] _lo, _hi, _steep; bool[] _det; Rid[] _cast; sbyte[] _castL; Vector3 _castEye = new(1e9f, 0, 0); float _tan;
    static readonly float[] Step = [.25f, .5f, 1, 3];

    static Vector3 V3(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    static float Num(JsonElement e, string k, float d) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : d;

    public void Prepare(Stage s)
    {
        var L = s.Land;
        Half = L.Radius; Border = L.Border; TN = L.Radius * 2 / 15; DN = L.Detail;
        int tiles = TN * TN;
        _lo = new float[tiles]; _hi = new float[tiles]; _steep = new float[tiles];
        _det = new bool[tiles]; _cast = new Rid[tiles]; _castL = new sbyte[tiles];
        var D = L.Desc; var P = _pal = SkyPart.Palette(L); _ms = s.Q.Level switch { 0 or 1 => 2048, 2 => 3072, _ => 4096 }; _ws = s.Old?.Part<TerrainPart>()?._ws ?? (s.Q.Level < 2 ? 2048 : 4096); /* 换画质时痕迹整张拷过来，大小跟旧的 */ var so = D.TryGetProperty("so", out var e) && e.ValueKind == JsonValueKind.Array ? e : P.TryGetProperty("so", out e) && e.ValueKind == JsonValueKind.Array ? e : P.GetProperty("s"); Soil = V3(so); _sand = D.TryGetProperty("gp", out var gp) && gp.GetString() == "des";
        // 贴图叠层：草、土、石板，再加落叶、岩石、岸、本地特别的一种
        string[] nm = ["grass", "dirt", "cobble", "leaf", "rock", P.GetProperty("sh").GetString(), P.GetProperty("sp").GetString()]; _lc = new Image[7]; _ln = new Image[7]; var js = JsonDocument.Parse(File.ReadAllBytes(Assets.D("tex/ground/mean.json"))).RootElement; _mean = [.351f, .327f, .12f, .073f, .044f, .031f, .13f, .12f, .11f, .. nm.Skip(3).SelectMany(n => js.GetProperty(n).EnumerateArray().Select(q => q.GetSingle()))];
        var jobs = new List<Action> { () => Fields(s), () => Outer(L), () => Tiles(s), () => Constants(L, D, P), () => Lines(L, P) }; for (int i = 0; i < 14; i++) { int k = i; jobs.Add(() => Layer(nm[k / 2], k / 2, k % 2 == 1)); } if (s.Ground.Det != null) jobs.Add(() => { _fine = new FineLand(L, s.Ground); _d0 = new ushort[DN * DN]; _a0 = new byte[DN * DN * 4]; _b0 = new byte[DN * DN * 4]; _fine.Fill(0, 0, DN, DN, _d0, _a0, _b0); }); Parallel.Invoke(jobs.ToArray());
    }

    void Layer(string n, int i, bool normal)
    {
        var im = new Image(); if (im.LoadWebpFromBuffer(File.ReadAllBytes(Assets.D((i < 3 ? "tex/" : "tex/ground/") + n + (normal ? "_n.webp" : "_c.webp")))) != Error.Ok) throw new Exception("地面贴图读不出来 " + n); im.Convert(Image.Format.Rgba8);
        if (normal && i > 2) { var b = im.GetData(); for (int k = 1; k < b.Length; k += 4) b[k] = (byte)(255 - b[k]); im.SetData(im.GetWidth(), im.GetHeight(), false, Image.Format.Rgba8, b); } // 这一批法线的绿色是反的
        if (im.GetWidth() != 1024) im.Resize(1024, 1024, Image.Interpolation.Lanczos); im.GenerateMipmaps(normal); (normal ? _ln : _lc)[i] = im;
    }

    // 矢量层的距离场（.view 文件）和高度贴图
    void Fields(Stage s)
    {
        var L = s.Land; var v = Pak.Read(File.ReadAllBytes(Path.ChangeExtension(s.Setup.MapFile, ".view"))); int n = s.Land.Grid; short[] wo = L.ExtendField(v.Get<short>("WOOD")), bo = L.ExtendField(v.Get<short>("BOG")), ya = L.ExtendField(v.Get<short>("YARD")), pa = L.ExtendField(v.Get<short>("PAD")); byte[] bu = L.ExtendField(v.Get("BUSHC")), ro = L.ExtendField(v.Get("ROCKC")), ic = L.ExtendField(v.Get("ICE")); IceMask.Fill(L, ic); L.Tread(ya = (short[])ya.Clone()); _ha = new float[n * n * 4]; _hb = new float[n * n * 4]; _hc = L.Churn;
        for (int i = 0; i < n * n; i++) { int o = i * 4; _ha[o] = L.Water[i]; _ha[o + 1] = wo[i] / 800f; _ha[o + 2] = ya[i] / 800f; _ha[o + 3] = bu[i] / 255f; _hb[o] = bo[i] / 800f; _hb[o + 1] = ro[i] / 255f; _hb[o + 2] = ic[i] / 255f; _hb[o + 3] = pa[i] / 800f; }
        int m = L.Rows, H = L.Heights; var h = new float[m * m * 4]; var X = L.Coordinates; for (int j = 0; j < m; j++) for (int i = 0; i < m; i++) { int k = (j + 57) * H + i + 57, o = (j * m + i) * 4; var N = Norm(L, i + 57, j + 57); h[o] = L.Hgt[k]; h[o + 1] = N.X; h[o + 2] = N.Z; h[o + 3] = 1; } _hgt = System.Runtime.InteropServices.MemoryMarshal.AsBytes(h.AsSpan()).ToArray();
    }
    static Vector3 Norm(LandData L, int i, int j) { int H = L.Heights; var X = L.Coordinates; int a = Math.Max(0, i - 1), b = Math.Min(H - 1, i + 1), c = Math.Max(0, j - 1), d = Math.Min(H - 1, j + 1); return new Vector3(-(L.Hgt[j * H + b] - L.Hgt[j * H + a]) / (X[b] - X[a]), 1, -(L.Hgt[d * H + i] - L.Hgt[c * H + i]) / (X[d] - X[c])).Normalized(); }

    // 地图外面的地：按 32 格一块切开，好让引擎剔掉看不见的
    void Outer(LandData L)
    {
        int H = L.Heights, B = 32; var X = L.Coordinates; for (int bj = 0; bj < H - 1; bj += B) for (int bi = 0; bi < H - 1; bi += B)
        {
            int i1 = Math.Min(H - 1, bi + B), j1 = Math.Min(H - 1, bj + B); if (bi >= 57 && bj >= 57 && i1 <= H - 58 && j1 <= H - 58) continue; int w = i1 - bi + 1; var p = new Vector3[w * (j1 - bj + 1)]; var n = new Vector3[p.Length]; var ix = new List<int>();
            for (int j = bj; j <= j1; j++) for (int i = bi; i <= i1; i++) { int k = (j - bj) * w + i - bi; p[k] = new Vector3(X[i], L.Hgt[j * H + i], X[j]); n[k] = Norm(L, i, j); if (i == i1 || j == j1 || i >= 57 && i < H - 58 && j >= 57 && j < H - 58) continue; ix.Add(k); ix.Add(k + 1); ix.Add(k + w); ix.Add(k + 1); ix.Add(k + w + 1); ix.Add(k + w); }
            if (ix.Count > 0) _out.Add((p, n, ix.ToArray()));
        }
    }

    // 每块的高低范围、坡度、有没有壕沟弹坑
    void Tiles(Stage s) { Parallel.For(0, TN * TN, k => Tile(s, k)); }
    void Tile(Stage s, int k)
    {
        int ti = k % TN, tj = k / TN; int H = s.Land.Heights; var h = s.Land.Hgt; float lo = 1e9f, hi = -1e9f, st = 0; for (int j = 0; j <= TG; j++) for (int i = 0; i <= TG; i++) { int q = (57 + tj * TG + j) * H + 57 + ti * TG + i; float y = h[q]; lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); if (i < TG) st = MathF.Max(st, MathF.Abs(h[q + 1] - y)); if (j < TG) st = MathF.Max(st, MathF.Abs(h[q + H] - y)); }
        _steep[k] = st / 3; int dlo = 0, dhi = 0; bool any = false; if (s.Ground.Det is { } D) for (int j = tj * TD; j <= Math.Min(DN - 1, tj * TD + TD); j++) for (int i = ti * TD; i <= Math.Min(DN - 1, ti * TD + TD); i++) { int v = D[j * DN + i]; if (v == 0) continue; any = true; dlo = Math.Min(dlo, v); dhi = Math.Max(dhi, v); }
        _det[k] = any; _lo[k] = lo + dlo * .01f - .1f; _hi[k] = hi + dhi * .01f + .1f;
    }

    // 沿海低地的方池是盐田，不种秧苗。cr 只列旱地作物，不能用来判断水田。
    internal static bool SaltPans(LandData land) =>
        land.Sea.HasValue && land.Desc.TryGetProperty("gp", out var gp) && gp.GetString() == "hol";

    void Constants(LandData L, JsonElement D, JsonElement P)
    {
        var k = _k = new float[31 * 4]; void V(int i, Vector3 v, float w = 0) { k[i * 4] = v.X; k[i * 4 + 1] = v.Y; k[i * 4 + 2] = v.Z; k[i * 4 + 3] = w; } bool Arr(JsonElement e, string n, out JsonElement a) => e.TryGetProperty(n, out a) && a.ValueKind == JsonValueKind.Array; var cc = LandData.Common(Paths.Data + "/land").GetProperty("CC"); var cm = V3(P.GetProperty("cm")); bool crops = Arr(D, "cr", out var A) && A.GetArrayLength() > 0; int nc = crops ? A.GetArrayLength() : 0;
        V(0, V3(P.GetProperty("g")[0]), SaltPans(L) ? 1 : 0); V(1, V3(P.GetProperty("g")[1])); V(2, V3(P.GetProperty("d"))); V(3, V3(P.GetProperty("s"))); V(4, V3(P.GetProperty("r"))); V(5, V3(P.GetProperty("k"))); V(6, V3(P.GetProperty("lf"))); V(7, V3(P.GetProperty("b"))); V(8, L.Sea is { } e ? new Vector3(e.nx, e.nz, e.d) : new Vector3(0, 0, 1e6f), L.Churn != null ? 1 : 0); V(9, V3(P.GetProperty("wt")), Math.Max(1, nc)); V(10, Soil, L.Seed);
        string bk = D.TryGetProperty("bogk", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : ""; bool wc = D.TryGetProperty("wetc", out b) && b.ValueKind != JsonValueKind.False && b.ToString() != "0"; V(11, new Vector3(Num(P, "dn", .35f), Num(P, "sn", 0), Num(D, "fs", 0) is var fs && fs > 0 ? fs : 1), crops ? Num(D, "fl", .5f) : 0); V(12, new Vector3(Num(D, "gh", .2f), Num(D, "fw", .5f), bk == "ice" ? 1 : bk == "mud" ? 2 : 0), wc ? .95f : Num(P, "cw", .35f));
        for (int i = 0; i < 2; i++) if (Arr(D, "nf", out var nf) && nf.GetArrayLength() > i) V(13 + i, V3(nf[i]), nf[i][3].GetSingle()); else V(13 + i, new Vector3(1e5f, 1e5f, 1), 1);
        for (int i = 0; i < 8; i++) { int c = 3; float h = .2f; if (nc > 0) { var a = A[i < nc ? i : 0]; c = a[0].GetInt32(); h = a[1].GetSingle(); } var q = cc[c]; V(15 + i, V3(q) * cm, h); V(23 + i, new Vector3(q[3].GetSingle(), 0, 0)); }
    }

    // 路、墙、沟的带子：每个顶点八个数（位置，离中线、半宽、石板、种类）
    void Lines(LandData L, JsonElement P)
    {
        var o = new List<float>(); void Band(Polyline l, float w, float paved, float kind, float R)
        {
            Span<float> v = stackalloc float[8]; for (int i = 0; i + 1 < l.N; i++) { for (int e = 0; e < 2; e++) { int q = i + e, a = Math.Max(0, q - 1), b = Math.Min(l.N - 1, q + 1); float vx = l.X[b] - l.X[a], vz = l.Z[b] - l.Z[a], n = MathF.Max(MathF.Sqrt(vx * vx + vz * vz), 1e-6f); for (int k = 0; k < 2; k++) { float sg = k * 2 - 1; v[e * 4 + k * 2] = l.X[q] - vz / n * sg * R; v[e * 4 + k * 2 + 1] = l.Z[q] + vx / n * sg * R; } } ReadOnlySpan<int> tri = [0, 1, 2, 1, 3, 2]; foreach (int t in tri) { o.Add(v[t * 2]); o.Add(v[t * 2 + 1]); o.Add(0); o.Add(0); o.Add((t & 1) == 0 ? -R : R); o.Add(w); o.Add(paved); o.Add(kind); } }
        }
        foreach (var r in L.Roads) Band(r.L, r.W, r.K == "pave" ? 1 : 0, 0, r.W + 8); bool marsh = L.Desc.TryGetProperty("ms", out var bog) && bog.ValueKind == JsonValueKind.Array && bog.GetArrayLength() > 0;
        foreach (var l in L.Lines)
        {
            // 沼泽边的大水渠，区别于浅沟和干燥地带的反坦克壕。
            bool ditch = marsh && l.K == "d" && l.H < -1 && l.W > 2.4f;
            Band(l.L, l.W > 0 ? l.W : 2, ditch ? 1 : 0, l.K switch { "h" => .35f, "c" => .6f, "y" => .8f, _ => 1 }, 9);
        } _line = o.ToArray();
        // 远景底图每像素约六米。道路在边界外沿末段方向延伸，河面用更宽一圈的水色压住亮岸。
        o.Clear();
        void FarBand(Polyline line, float w, Vector3 colour, float alpha)
        {
            int first = o.Count; Band(line, 0, 0, 0, w);
            for (int i = first; i < o.Count; i += 8)
            {
                o[i + 4] = MathF.Sqrt(colour.X); o[i + 5] = MathF.Sqrt(colour.Y);
                o[i + 6] = MathF.Sqrt(colour.Z); o[i + 7] = alpha;
            }
        }
        var road = V3(P.GetProperty("r")).Lerp(V3(P.GetProperty("g")[0]), .33f);
        foreach (var r in L.Roads)
        {
            var l = r.L; if (l.N < 2) continue;
            float width = MathF.Max(3.1f, r.W);
            FarBand(l, width, road, 0);
            void Extend(int i, int j)
            {
                var a = new Vector2(l.X[i], l.Z[i]);
                if (MathF.Max(MathF.Abs(a.X), MathF.Abs(a.Y)) < 680) return;
                var d = (a - new Vector2(l.X[j], l.Z[j])).Normalized();
                if (a.Dot(d) < 150) return;
                var b = a + d * 280; var c = b + d.Rotated(.22f * d.Y) * 460;
                FarBand(new Polyline([a.X, b.X, c.X], [a.Y, b.Y, c.Y], 0), width, road, 0);
            }
            int sample = Math.Min(6, l.N - 1);
            Extend(0, sample); Extend(l.N - 1, l.N - 1 - sample);
        }
        var wt = V3(P.GetProperty("wt")) * .35f + new Vector3(.038f, .083f, .116f);
        // 九百米以内有真的水面网格，底图上再涂水色会染到岸上，只涂更远的
        foreach (var r in L.Rivers) for (int i = 0, a = -1; i <= r.L.N; i++) { bool far = i < r.L.N && MathF.Max(MathF.Abs(r.L.X[i]), MathF.Abs(r.L.Z[i])) > 860; if (far && a < 0) a = i; else if (!far && a >= 0) { int k = Math.Max(0, a - 1), e = Math.Min(r.L.N, i + 1); if (a > 0 && MathF.Max(MathF.Abs(r.L.X[k]), MathF.Abs(r.L.Z[k])) < 700) { var (x0, z0) = (r.L.X[k], r.L.Z[k]); var (x1, z1) = (r.L.X[a], r.L.Z[a]); float t = (870 - MathF.Max(MathF.Abs(x0), MathF.Abs(z0))) / MathF.Max(1, MathF.Max(MathF.Abs(x1), MathF.Abs(z1)) - MathF.Max(MathF.Abs(x0), MathF.Abs(z0))); t = Math.Clamp(t, 0, 1); FarBand(new Polyline([x0 + (x1 - x0) * t, x1], [z0 + (z1 - z0) * t, z1], 0), MathF.Max(r.Hw * 1.23f, 5.7f), wt, 1); k = a; } if (i < r.L.N && MathF.Max(MathF.Abs(r.L.X[i]), MathF.Abs(r.L.Z[i])) < 700) { var (x0, z0) = (r.L.X[i], r.L.Z[i]); var (x1, z1) = (r.L.X[i - 1], r.L.Z[i - 1]); float m0 = MathF.Max(MathF.Abs(x0), MathF.Abs(z0)), m1 = MathF.Max(MathF.Abs(x1), MathF.Abs(z1)), t = Math.Clamp((870 - m0) / MathF.Max(1, m1 - m0), 0, 1); FarBand(new Polyline([x0 + (x1 - x0) * t, x1], [z0 + (z1 - z0) * t, z1], 0), MathF.Max(r.Hw * 1.23f, 5.7f), wt, 1); e = i; } if (e - k > 1) FarBand(new Polyline(r.L.X[k..e], r.L.Z[k..e], 0), MathF.Max(r.Hw * 1.23f, 5.7f), wt, 1); a = -1; } }
        _farRiver = o.ToArray();
    }

    // ---- 上传 ----
    public void Load(Stage s)
    {
        Globals.Init(); var im = Image.CreateFromData(s.Land.Rows, s.Land.Rows, false, Image.Format.Rgbaf, _hgt); Height = Keep(RenderingServer.Texture2DCreate(im)); _hgt = null; Bake(s); _lcT = Keep(RenderingServer.Texture2DLayeredCreate([.. _lc], RenderingServer.TextureLayeredType.Layered2DArray)); _lnT = Keep(RenderingServer.Texture2DLayeredCreate([.. _ln], RenderingServer.TextureLayeredType.Layered2DArray)); foreach (var q in _lc) q.Dispose(); foreach (var q in _ln) q.Dispose(); _lc = _ln = null;
        Stamps(); if (_d0 != null) { MakeDet(); Put(0, 0, DN, DN, _d0, _a0, _b0); _d0 = null; _a0 = _b0 = null; } Tint = Wrap(_gc); Macro = Wrap(_gm); Kind = Wrap(_gl); Worn = Wrap(_tr); _rGr = Wrap(_gr); _rFc = Wrap(_fc);
        string[] geo = ["#define GEO 0\n#define STEP .25", "#define GEO 1\n#define STEP .5", "#define GEO 1\n#define STEP 1.", "#define GEO 0\n#define STEP 3."]; _mesh[0] = Grid(60, .25f); _mesh[1] = Soup(30, .5f); _mesh[2] = Soup(15, 1); _mesh[3] = Grid(TG, 3);
        for (int i = 0; i < 4; i++) { _mat[i] = Mat(geo[i], false); _mm[i] = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm[i], _mesh[i]); RenderingServer.MultimeshAllocateData(_mm[i], TN * TN, RenderingServer.MultimeshTransformFormat.Transform3D, false, true); _buf[i] = RenderingServer.MultimeshGetBufferRdRid(_mm[i]); _inst[i] = new float[TN * TN * 16]; _prev[i] = new float[TN * TN * 16]; _pn[i] = -1; _in[i] = RenderingServer.InstanceCreate2(_mm[i], s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_in[i], _mat[i]); RenderingServer.InstanceGeometrySetCastShadowsSetting(_in[i], RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(_in[i], new Aabb(-Half, s.Land.Lo - 4, -Half, 2 * Half, s.Land.Hi - s.Land.Lo + 8, 2 * Half)); }
        _outMat = Mat("#define GEO 2\n#define STEP 3.", false); foreach (var (p, n, ix) in _out) { var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.Index] = ix; var m = Keep(RenderingServer.MeshCreate()); Era.View.Assets.UploadTriangles(m, a); var r = RenderingServer.InstanceCreate2(m, s.Scenario); _rs.Insert(0, r); RenderingServer.InstanceGeometrySetMaterialOverride(r, _outMat); RenderingServer.InstanceGeometrySetCastShadowsSetting(r, RenderingServer.ShadowCastingSetting.Off); } _out.Clear();
        _shA = Mat(geo[1], true); _shB = Mat(geo[2], true); _shC = Mat(geo[3], true); float el = MathF.Asin(Math.Clamp(s.Sun.Y, .02f, 1)); _tan = MathF.Tan(el) * .6f; Hills(s); Feed(); _tick = 0; Recall(s);
    }
    Rid Keep(Rid r) { _rs.Add(r); return r; }
    static Rid Wrap(Rid rd) => RenderingServer.TextureRdCreate(rd);

    // 整齐的网格
    static Rid Grid(int n, float st)
    {
        var p = new Vector3[(n + 1) * (n + 1)]; var ix = new int[n * n * 6]; int q = 0; for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) p[j * (n + 1) + i] = new Vector3(i * st, 0, j * st); for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int k = j * (n + 1) + i; ix[q++] = k; ix[q++] = k + 1; ix[q++] = k + n + 1; ix[q++] = k + 1; ix[q++] = k + n + 2; ix[q++] = k + n + 1; } return Make(p, ix);
    }
    // 每个方块六个顶点，y 是第几个；对角线由着色器挑
    static Rid Soup(int n, float st) { var p = new Vector3[n * n * 6]; int q = 0; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) for (int k = 0; k < 6; k++) p[q++] = new Vector3(i * st, k, j * st); return Make(p, null); }
    static Rid Make(Vector3[] p, int[] ix) { var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; if (ix != null) a[(int)Mesh.ArrayType.Index] = ix; var m = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(m, a); return m; }

    Rid Mat(string def, bool shade) { var sh = Assets.Code("shader_type spatial;\nrender_mode " + (shade ? "cull_disabled, unshaded" : "cull_back, specular_schlick_ggx, diffuse_lambert") + ";\n" + "#define LAND_R " + (int)Half + ".0\n" + def + (shade ? "\n#define SHADE" : "") + "\n#include \"res://shaders/ground.gdshaderinc\"\n"); _sh.Add(sh); var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, sh.GetRid()); return m; }
    IEnumerable<Rid> Mats() { foreach (var m in _mat) yield return m; yield return _outMat; yield return _shA; yield return _shB; yield return _shC; }
    // 把贴图和数填给每个材质
    void Feed()
    {
        var mn = new Vector3[7]; for (int i = 0; i < 7; i++) mn[i] = new Vector3(_mean[i * 3], _mean[i * 3 + 1], _mean[i * 3 + 2]); foreach (var m in Mats()) { void P(string n, Variant v) => RenderingServer.MaterialSetParam(m, n, v); P("ht", Height); P("gc", Tint); P("gm", Macro); P("gmv", Macro); P("gl", Kind); P("gr", _rGr); P("fc", _rFc); P("tr", Worn); P("lc", _lcT); P("ln", _lnT); P("mn", mn); P("so", Soil); P("sand", _sand ? 1f : 0f); P("snw", Num(_pal, "sn", 0)); } FeedDet();
    }
    void FeedDet() { foreach (var m in Mats()) { RenderingServer.MaterialSetParam(m, "det", HasDet ? 1f : 0f); if (HasDet) { RenderingServer.MaterialSetParam(m, "td", _rTd); RenderingServer.MaterialSetParam(m, "ta", _rTa); RenderingServer.MaterialSetParam(m, "tb", _rTb); } } }

    // 用显卡烘地面，见 shaders/ground_bake.gdshaderinc
    void Bake(Stage s)
    {
        var D = Rd.D; int M = _ms, mp = Rd.Mips(M); int n = s.Land.Grid; var lin = Rd.Sampler(true); Rid F(int w, Fmt f, float[] d) => Rd.Tex(w, w, f, 1, false, Rd.B<float>(d).ToArray()); var ta = F(n, Fmt.R32G32B32A32Sfloat, _ha); var tb = F(n, Fmt.R32G32B32A32Sfloat, _hb); var tc = _hc != null ? F(n, Fmt.R32Sfloat, _hc) : F(1, Fmt.R32Sfloat, [0]);
        _gr = Rd.Tex(2048, 2048, Fmt.R8G8B8A8Unorm, 1, true); Paint("LINE", _gr, _line, Border, RenderingDevice.BlendOperation.Maximum, true); _gc = Rd.Tex(M, M, Fmt.R8G8B8A8Unorm, mp); _gm = Rd.Tex(M, M, Fmt.R8G8B8A8Unorm, mp); _gl = Rd.Tex(M, M, Fmt.R8G8B8A8Unorm, mp); int fs = Math.Min(2048, M), fm = Rd.Mips(fs); _fc = Rd.Tex(fs, fs, Fmt.R8G8B8A8Unorm, fm, true); var kb = D.StorageBufferCreate((uint)_k.Length * 4, Rd.B<float>(_k), 0);
        MipChain a = new(_gc, M, mp), b = new(_gm, M, mp), c = new(_gl, M, mp), f = new(_fc, fs, fm); var sh = Rd.Compute("ground_bake"); var pi = D.ComputePipelineCreate(sh); var set = Rd.Set(sh, Rd.Smp(0, lin, ta), Rd.Smp(1, lin, tb), Rd.Smp(2, lin, tc), Rd.Smp(3, lin, _gr), Rd.Buf(4, kb), Rd.Img(5, a.Top), Rd.Img(6, b.Top), Rd.Img(7, c.Top)); Rd.Run(pi, set, M, M, 8); a.Run(); b.Run(); c.Run();
        var sf = Rd.Compute("ground_bake", "#define FAR"); var pf = D.ComputePipelineCreate(sf); var sg = Rd.Set(sf, Rd.Smp(0, lin, ta), Rd.Smp(1, lin, tb), Rd.Smp(2, lin, tc), Rd.Smp(3, lin, _gr), Rd.Buf(4, kb), Rd.Img(5, f.Top)); Rd.Run(pf, sg, fs, fs, 8); if (_farRiver.Length > 0) Paint("FLAT", f.Top, _farRiver, 6000, RenderingDevice.BlendOperation.Add, false); f.Run();
        foreach (var r in new[] { set, sg, pi, pf, sh, sf, kb, ta, tb, tc, lin }) D.FreeRid(r); a.Free(); b.Free(); c.Free(); f.Free(); _ha = _hb = _hc = null; _line = _farRiver = null;
    }

    // 一次性地把三角形画进贴图。v 每个顶点八个数
    static void Paint(string kind, Rid tex, float[] v, float half, RenderingDevice.BlendOperation op, bool clear)
    {
        var D = Rd.D; var fb = D.FramebufferCreate([tex]); if (v.Length == 0) { if (clear) D.TextureClear(tex, new Color(0, 0, 0, 0), 0, 1, 0, 1); D.FreeRid(fb); return; } var sh = Rd.Draw("ground_paint", "#define " + kind); var pipe = Raster(sh, D.FramebufferGetFormat(fb), op, op == RenderingDevice.BlendOperation.Maximum, RenderingDevice.RenderPrimitive.Triangles); var buf = D.StorageBufferCreate((uint)v.Length * 4, Rd.B<float>(v), 0); var set = Rd.Set(sh, Rd.Buf(0, buf)); ReadOnlySpan<float> q = [1 / half, 0, 0, 0];
        long l = D.DrawListBegin(fb, clear ? RenderingDevice.DrawFlags.ClearColor0 : RenderingDevice.DrawFlags.DefaultAll, (ReadOnlySpan<Color>)[new Color(0, 0, 0, 0)], 1f, 0u, (Rect2?)null, 0u); D.DrawListBindRenderPipeline(l, pipe); D.DrawListBindUniformSet(l, set, 0); D.DrawListSetPushConstant(l, Rd.B(q), 16); D.DrawListDraw(l, false, 1, (uint)(v.Length / 8)); D.DrawListEnd(); foreach (var r in new[] { set, buf, pipe, sh, fb }) D.FreeRid(r);
    }
    static Rid Raster(Rid sh, long fmt, RenderingDevice.BlendOperation op, bool blend, RenderingDevice.RenderPrimitive prim)
    {
        using var ra = new RDPipelineRasterizationState(); using var mu = new RDPipelineMultisampleState(); using var ds = new RDPipelineDepthStencilState(); using var at = new RDPipelineColorBlendStateAttachment { EnableBlend = blend, SrcColorBlendFactor = RenderingDevice.BlendFactor.One, DstColorBlendFactor = RenderingDevice.BlendFactor.One, SrcAlphaBlendFactor = RenderingDevice.BlendFactor.One, DstAlphaBlendFactor = RenderingDevice.BlendFactor.One, ColorBlendOp = op, AlphaBlendOp = op }; using var bl = new RDPipelineColorBlendState { Attachments = [at] }; return Rd.D.RenderPipelineCreate(sh, fmt, -1, prim, ra, mu, ds, bl);
    }

    // ---- 细节高度的三张贴图 ----
    void MakeDet() { int m = 6; _td = Rd.Tex(DN, DN, Fmt.R16Sfloat); _ta = Rd.Tex(DN, DN, Fmt.R8G8B8A8Unorm, m); _tb = Rd.Tex(DN, DN, Fmt.R8G8B8A8Unorm, m); Rd.D.TextureClear(_td, new Color(0, 0, 0, 0), 0, 1, 0, 1); const float h = 128 / 255f; Rd.D.TextureClear(_ta, new Color(h, h, h, h), 0, (uint)m, 0, 1); Rd.D.TextureClear(_tb, new Color(1, 0, 0, 1), 0, (uint)m, 0, 1); _mTa = new MipChain(_ta, DN, m); _mTb = new MipChain(_tb, DN, m); _rTd = Fine = Wrap(_td); _rTa = Wrap(_ta); _rTb = Wrap(_tb); HasDet = true; }
    // 只换一块：先传到一张小贴图，再在显存里拷过去
    void Put(int i0, int j0, int i1, int j1, ushort[] d, byte[] a, byte[] b)
    {
        int w = i1 - i0, h = j1 - j0; var D = Rd.D; void One(Rid to, Fmt f, ReadOnlySpan<byte> v) { var t = Rd.Tex(w, h, f, 1, false, v.ToArray()); D.TextureCopy(t, to, Vector3.Zero, new Vector3(i0, j0, 0), new Vector3(w, h, 1), 0, 0, 0, 0); D.FreeRid(t); }
        One(_td, Fmt.R16Sfloat, Rd.B<ushort>(d.AsSpan(0, w * h))); One(_ta, Fmt.R8G8B8A8Unorm, a.AsSpan(0, w * h * 4)); One(_tb, Fmt.R8G8B8A8Unorm, b.AsSpan(0, w * h * 4)); _mTa.Run(i0, j0, i1, j1); _mTb.Run(i0, j0, i1, j1);
    }
    ushort[] _wd = []; byte[] _wa = [], _wb = [];
    // 地面的细节高度改过了（弹坑、塌了的壕沟）：重算 (x,z) 周围 r 米
    public void Refresh(Stage s, float x, float z, float r)
    {
        if (s.Ground.Det == null) return; int i0 = Math.Clamp((int)((x - r + Half) * 2) - 3, 0, DN - 1), j0 = Math.Clamp((int)((z - r + Half) * 2) - 3, 0, DN - 1), i1 = Math.Clamp((int)((x + r + Half) * 2) + 4, i0 + 1, DN), j1 = Math.Clamp((int)((z + r + Half) * 2) + 4, j0 + 1, DN), n = (i1 - i0) * (j1 - j0); if (!HasDet) { MakeDet(); FeedDet(); } _fine ??= new FineLand(s.Land, s.Ground); if (_wd.Length < n) { _wd = new ushort[n]; _wa = new byte[n * 4]; _wb = new byte[n * 4]; }
        _fine.Fill(i0, j0, i1, j1, _wd, _wa, _wb); Put(i0, j0, i1, j1, _wd, _wa, _wb); for (int b = j0 / TD; b <= Math.Min(TN - 1, j1 / TD); b++) for (int a = i0 / TD; a <= Math.Min(TN - 1, i1 / TD); a++) { Tile(s, b * TN + a); _castEye.X = 1e9f; }
    }

    // ---- 每帧 ----
    public void Frame(Stage s) { Trace(s); Pick(s); Cast(s); }

    // 挑每块用哪档网格。0 近处平地 1 半米 2 一米 3 三米；挨着粗档的边告诉着色器怎么接
    void Pick(Stage s)
    {
        var Q = s.Q; float f = Q.Far, r0 = Q.Level == 0 ? 0 : 27 * MathF.Min(1.3f, f), r1 = Q.Level switch { 0 => 35, 1 => 60, 2 => 90, _ => 150 } * f, r2 = Q.Level switch { 0 => 100, 1 => 180, 2 => 270, _ => 450 } * f; if (r0 != _nr) { _nr = r0; foreach (var m in _mat) RenderingServer.MaterialSetParam(m, "near_r", MathF.Max(r0, .01f)); }
        var e = s.Eye; int Lod(int k) { float x = -Half + k % TN * TS, z = -Half + k / TN * TS, dx = MathF.Max(MathF.Max(x - e.X, e.X - x - TS), 0), dz = MathF.Max(MathF.Max(z - e.Z, e.Z - z - TS), 0), dy = MathF.Max(MathF.Max(_lo[k] - e.Y, e.Y - _hi[k]), 0), d = MathF.Sqrt(dx * dx + dy * dy + dz * dz); return _det[k] ? d < r1 ? 1 : d < r2 ? 2 : 3 : d < r0 ? 0 : 3; }
        Array.Clear(_n); const int BK = 8; float lo = s.Land.Lo - 4, hb = (s.Land.Hi - s.Land.Lo) / 2 + 4, rb = MathF.Sqrt(TS * BK * TS * BK / 2 + hb * hb); for (int bj = 0; bj < TN; bj += BK) for (int bi = 0; bi < TN; bi += BK) // 先整片地剔，再一块块剔
        {
            if (!s.Sees(new Vector3(-Half + (bi + BK / 2) * TS, lo + hb, -Half + (bj + BK / 2) * TS), rb)) continue; for (int j = bj; j < bj + BK; j++) for (int i = bi; i < bi + BK; i++)
            {
                int k = j * TN + i; float x = -Half + i * TS, z = -Half + j * TS, hh = (_hi[k] - _lo[k]) / 2; if (!s.Sees(new Vector3(x + TS / 2, _lo[k] + hh, z + TS / 2), MathF.Sqrt(TS * TS / 2 + hh * hh))) continue; int l = Lod(k); var o = _inst[l]; int p = _n[l]++ * 16; o[p] = o[p + 5] = o[p + 10] = 1; o[p + 1] = o[p + 2] = o[p + 4] = o[p + 6] = o[p + 8] = o[p + 9] = 0; o[p + 3] = x; o[p + 7] = 0; o[p + 11] = z;
                float Nb(bool ok, int q) { if (!ok || l == 3) return 0; int m = Lod(q); return m > l && (l > 0 || m < 3) ? Step[m] : 0; } o[p + 12] = Nb(i > 0, k - 1); o[p + 13] = Nb(i < TN - 1, k + 1); o[p + 14] = Nb(j > 0, k - TN); o[p + 15] = Nb(j < TN - 1, k + TN);
            }
        }
        for (int l = 0; l < 4; l++) { int n = _n[l]; var v = _inst[l].AsSpan(0, n * 16); if (n == _pn[l] && v.SequenceEqual(_prev[l].AsSpan(0, n * 16))) continue; if (n > 0) Rd.D.BufferUpdate(_buf[l], 0, (uint)n * 64, Rd.B<float>(v)); v.CopyTo(_prev[l]); if ((n > 0) != (_pn[l] > 0) || _pn[l] < 0) RenderingServer.InstanceSetVisible(_in[l], n > 0); _pn[l] = n; if (n > 0) RenderingServer.MultimeshSetVisibleInstances(_mm[l], n); }
    }
    float _nr = -1;

    // 地形的影子：只有壕沟弹坑、或者坡比太阳还陡的块才投，用单独的粗网格，平地不会自己遮自己
    void Cast(Stage s)
    {
        if (s.Eye.DistanceSquaredTo(_castEye) < 16) return; _castEye = s.Eye; float far = MathF.Max(s.Q.ShadowFar, s.Eye.Y * 4) + 40; for (int k = 0; k < TN * TN; k++)
        {
            bool st = _steep[k] > _tan && s.Q.Level > 0; int l = -1; if (_det[k] || st) { float d = new Vector2(-Half + k % TN * TS + TS / 2 - s.Eye.X, -Half + k / TN * TS + TS / 2 - s.Eye.Z).Length(); l = d > far ? -1 : _det[k] && d < 60 ? 1 : _det[k] && d < 240 ? 2 : st ? 3 : -1; } sbyte w = (sbyte)(l + 1); if (w == _castL[k]) continue; _castL[k] = w; var r = _cast[k];
            if (l < 0) { if (r.IsValid) RenderingServer.InstanceSetVisible(r, false); continue; } if (!r.IsValid) { _cast[k] = r = RenderingServer.InstanceCreate(); RenderingServer.InstanceSetScenario(r, s.Scenario); RenderingServer.InstanceSetTransform(r, new Transform3D(Basis.Identity, new Vector3(-Half + k % TN * TS, 0, -Half + k / TN * TS))); RenderingServer.InstanceGeometrySetCastShadowsSetting(r, RenderingServer.ShadowCastingSetting.ShadowsOnly); }
            RenderingServer.InstanceSetBase(r, _mesh[l]); RenderingServer.InstanceGeometrySetMaterialOverride(r, l == 1 ? _shA : l == 2 ? _shB : _shC); RenderingServer.InstanceSetCustomAabb(r, new Aabb(0, _lo[k], 0, TS, _hi[k] - _lo[k] + .1f, TS)); RenderingServer.InstanceSetVisible(r, true);
        }
    }

    public void Unload(Stage s)
    {
        for (int k = 0; k < _cast.Length; k++) { Rd.FreeRs(ref _cast[k]); _castL[k] = 0; } _castEye = new(1e9f, 0, 0); for (int i = 0; i < 4; i++) { Rd.FreeRs(ref _in[i]); Rd.FreeRs(ref _mm[i]); Rd.FreeRs(ref _mat[i]); Rd.FreeRs(ref _mesh[i]); _pn[i] = -1; } foreach (var r in _rs) RenderingServer.FreeRid(r); _rs.Clear(); Rd.FreeRs(ref _outMat); Rd.FreeRs(ref _shA); Rd.FreeRs(ref _shB); Rd.FreeRs(ref _shC); _sh.Clear();
        Rd.FreeRs(ref Tint); Rd.FreeRs(ref Macro); Rd.FreeRs(ref Kind); Rd.FreeRs(ref Worn); Rd.FreeRs(ref _rGr); Rd.FreeRs(ref _rFc); Rd.FreeRs(ref _rTd); Rd.FreeRs(ref _rTa); Rd.FreeRs(ref _rTb); Height = Fine = default; FreeStamps(); _mTa?.Free(); _mTb?.Free(); _mTa = _mTb = null; Rd.Free(ref _gc); Rd.Free(ref _gm); Rd.Free(ref _gl); Rd.Free(ref _gr); Rd.Free(ref _fc); Rd.Free(ref _tr); Rd.Free(ref _td); Rd.Free(ref _ta); Rd.Free(ref _tb); HasDet = false; _fine = null; _nr = -1;
    }
}
