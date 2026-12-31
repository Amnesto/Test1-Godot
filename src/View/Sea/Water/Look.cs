using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 一片海岸的样子：草地、林木、岩石、沙；林木多少、田多少；树的种类；深水、浅水的颜色，水清到几米。数照网页版 nv_coast.js 的表
public sealed record CoastBio(Vector3 G, Vector3 F, Vector3 R, Vector3 S, float Trees, float Fields, Vector3 W, Vector3 Q, float Clear, string[] Kinds);

public static class SeaCoastLook
{
    static Vector3 V(float a, float b, float c) => new(a, b, c);
    static readonly Dictionary<string, CoastBio> T = new()
    {
        ["nile"] = new(V(.120f, .135f, .045f), V(.050f, .075f, .024f), V(.330f, .265f, .170f), V(.330f, .265f, .165f), .22f, .55f, V(.030f, .045f, .036f), V(.120f, .112f, .062f), 3, ["palm", "palm", "thorn"]),
        ["chu"] = new(V(.085f, .112f, .036f), V(.030f, .056f, .020f), V(.185f, .160f, .125f), V(.270f, .225f, .150f), .52f, .45f, V(.036f, .050f, .038f), V(.135f, .118f, .070f), 2.4f, ["willow", "bamboo", "pine", "oak2"]),
        ["dry"] = new(V(.33f, .245f, .145f), V(.105f, .110f, .045f), V(.36f, .275f, .185f), V(.46f, .36f, .235f), .10f, 0, V(.006f, .036f, .050f), V(.075f, .150f, .125f), 5, ["palm", "thorn", "bush"]),
        ["mex"] = new(V(.155f, .135f, .062f), V(.048f, .070f, .026f), V(.180f, .145f, .105f), V(.150f, .125f, .080f), .42f, .5f, V(.014f, .034f, .032f), V(.060f, .072f, .044f), 2.6f, ["oak2", "agave", "pine"]),
        ["med"] = new(V(.185f, .160f, .080f), V(.055f, .070f, .030f), V(.385f, .350f, .290f), V(.400f, .350f, .260f), .36f, .12f, V(.005f, .029f, .054f), V(.030f, .130f, .140f), 8, ["pine", "cypress", "olive", "maq"]),
        ["flem"] = new(V(.095f, .115f, .042f), V(.045f, .062f, .024f), V(.200f, .180f, .130f), V(.350f, .310f, .215f), .16f, .8f, V(.013f, .034f, .034f), V(.095f, .090f, .058f), 5, ["poplar", "oak", "willow"]),
        ["kent"] = new(V(.098f, .120f, .040f), V(.040f, .060f, .022f), V(.620f, .610f, .560f), V(.320f, .285f, .210f), .22f, .85f, V(.010f, .036f, .040f), V(.085f, .115f, .095f), 5, ["oak", "ash", "bush"]),
        ["balt"] = new(V(.092f, .112f, .040f), V(.032f, .052f, .020f), V(.230f, .200f, .150f), V(.360f, .325f, .240f), .42f, .6f, V(.010f, .031f, .036f), V(.060f, .080f, .056f), 4.5f, ["pine", "fir", "aspen"]),
        ["bret"] = new(V(.085f, .105f, .040f), V(.036f, .056f, .022f), V(.190f, .175f, .150f), V(.330f, .295f, .215f), .25f, .55f, V(.009f, .032f, .040f), V(.042f, .092f, .082f), 6, ["oak", "pine", "bush"]),
        ["moor"] = new(V(.125f, .125f, .052f), V(.060f, .066f, .030f), V(.210f, .195f, .170f), V(.360f, .330f, .255f), 0, 0, V(.008f, .030f, .042f), V(.040f, .100f, .095f), 7, ["bush"]),
        ["pont"] = new(V(.090f, .105f, .038f), V(.030f, .052f, .018f), V(.200f, .170f, .130f), V(.270f, .235f, .170f), .62f, .12f, V(.006f, .030f, .046f), V(.030f, .095f, .098f), 7, ["fir", "oak", "ash"]),
        ["jp"] = new(V(.082f, .100f, .034f), V(.026f, .048f, .017f), V(.165f, .145f, .115f), V(.300f, .265f, .195f), .74f, .35f, V(.008f, .030f, .041f), V(.036f, .090f, .084f), 6, ["sugi", "pine", "oak2", "bamboo"]),
        ["north"] = new(V(.155f, .140f, .066f), V(.050f, .062f, .026f), V(.215f, .180f, .130f), V(.300f, .260f, .180f), .20f, .25f, V(.013f, .036f, .036f), V(.110f, .096f, .056f), 7, ["aspen", "larch", "fir"]),
        ["trop"] = new(V(.070f, .105f, .026f), V(.020f, .050f, .012f), V(.190f, .155f, .110f), V(.440f, .390f, .290f), .85f, .05f, V(.004f, .036f, .056f), V(.030f, .165f, .155f), 7, ["palm", "oak2", "palm", "bush"])
    };
    static readonly CoastBio Sea = new(V(.095f, .115f, .042f), V(.040f, .058f, .024f), V(.200f, .180f, .140f), V(.340f, .300f, .215f), .3f, .4f, V(.0045f, .0235f, .0455f), V(.05f, .10f, .09f), 10, ["oak", "pine"]);
    public static CoastBio Of(string bio) => T.GetValueOrDefault(bio ?? "", Sea);
    public static SeaTint Water(SeaStage s) { var b = Of(s.Map.Def?.Bio); return new(b.W, b.Q, b.Clear); }
}

// 画用的地形：和模拟同一条式子，格子细得多。模拟认的是粗格子插出来的高，那里算水的地方画面一定也是水，船不会开到画出来的沙滩上
public sealed class SeaRelief
{
    public readonly int N; public readonly float W, Cell; public readonly float[] H; public readonly SeaMap Map;
    public const int Nf = 768; public readonly float Wf, CellF; public readonly float[] F;                                 // 图外面接着铺到五倍远的粗格子：岸不会断在图边上
    static readonly ConditionalWeakTable<SeaMap, Lazy<SeaRelief>> _all = [];
    // 整片都深过三十米、又没有陆地：不用画海底
    public static bool Any(SeaMap m) => m.Max > -30; public static SeaRelief Of(SeaMap m) => Any(m) ? _all.GetValue(m, k => new Lazy<SeaRelief>(() => new SeaRelief(k))).Value : null;
    SeaRelief(SeaMap m)
    {
        Map = m; W = m.W; N = m.W < 9000 ? 1536 : 2560; Cell = 2 * W / N; H = new float[(N + 1) * (N + 1)]; var f = new SeaLand(m.Def); bool cl = Array.Exists(m.Def.Land, p => p.Cliff > 3);
        // 粗格子里四个角都很深的地方照抄，不必细算
        Parallel.For(0, N + 1, j => { float z = -W + j * Cell; for (int i = 0; i <= N; i++) { float x = -W + i * Cell, b = m.Y(x, z), h = b < -45 ? b : (float)f.At(x, z); if (b < 0) h = MathF.Min(h, b * .35f); else if (h > 1.3f && cl) h = Steep(m.Def, x, z, h); H[j * (N + 1) + i] = h; } });
        Wf = MathF.Min(W * 5, 72000); CellF = 2 * Wf / Nf; F = new float[(Nf + 1) * (Nf + 1)]; Parallel.For(0, Nf + 1, j => { float z = -Wf + j * CellF; for (int i = 0; i <= Nf; i++) F[j * (Nf + 1) + i] = (float)f.At(-Wf + i * CellF, z); });
    }
    // 崖：式子里的崖是一道四十多度的坡，画面上收成陡壁，脚下留一窄条滩。陡不陡沿岸变着来，有的地方塌成缓坡
    static float Steep(SeaMapDef d, float x, float z, float h)
    {
        float best = -1e9f, c = 0; foreach (var p in d.Land) { if (p.K == 2) continue; float v; if (p.R > 0) { var (sa, ca) = MathF.SinCos(Mathf.DegToRad(p.A)); float dx = x - p.X, dz = z - p.Z, u = dx * sa - dz * ca, w = (dx * ca + dz * sa) * p.Q; v = p.R - MathF.Sqrt(u * u + w * w); } else { var (sb, cb) = MathF.SinCos(Mathf.DegToRad(p.B)); v = x * sb - z * cb - p.D; if (p.Bumps.Length > 0) { float t = x * cb + z * sb; foreach (var (at, w, k) in p.Bumps) { float q = ((float)t - (float)at) / (float)w; v += (float)k * MathF.Exp(-q * q); } } } if (v > best) { best = v; c = (float)p.Cliff; } }
        if (c < 3 || h > 1.2f + c) return h; float n = (float)SeaLand.Fb(x / 420, z / 420, d.Year + 5, 2), t0 = (h - 1.2f) / c, a = .22f + .16f * n, e = Mathf.Lerp(.16f, .75f, M0.Ss(.52f, .70f, n)); return 1.2f + c * (.06f * t0 + .94f * M0.Ss(a, MathF.Min(a + e, 1), t0));
    }
    static float Bil(float[] h, int n, float w, float cell, float x, float z) { float u = Math.Clamp((x + w) / cell, 0, n - .001f), v = Math.Clamp((z + w) / cell, 0, n - .001f); int i = (int)u, j = (int)v, o = j * (n + 1) + i; u -= i; v -= j; return (h[o] * (1 - u) + h[o + 1] * u) * (1 - v) + (h[o + n + 1] * (1 - u) + h[o + n + 2] * u) * v; }
    // 和着色器里 land_y 同一套：图里细格子，靠边换成粗格子
    public float Y(float x, float z) { float k = M0.Ss(.93f, .995f, MathF.Max(MathF.Abs(x), MathF.Abs(z)) / W); if (k <= 0) return Bil(H, N, W, Cell, x, z); float q = Bil(F, Nf, Wf, CellF, x, z); return k >= 1 ? q : Mathf.Lerp(Bil(H, N, W, Cell, x, z), q, k); }
    public float Slope(float x, float z) { float e = MathF.Max(8, Cell); float a = Y(x + e, z) - Y(x - e, z), b = Y(x, z + e) - Y(x, z - e); return MathF.Sqrt(a * a + b * b) / (2 * e); }
    // 找落脚点：从场子中间朝某个方位走，第一块干地（和网页版同一种走法）
    public bool Shore(float bearing, float into, out Vector3 p) { float a = Mathf.DegToRad(bearing), x = MathF.Sin(a), z = -MathF.Cos(a); for (float d = 300; d < W * .97f; d += 12) if (Y(x * d, z * d) > 1.6f) { p = new(x * (d + into), 0, z * (d + into)); p.Y = Y(p.X, p.Z); return true; } p = default; return false; }
    public Rid Tex() => Tex(H, N + 1); public Rid TexF() => Tex(F, Nf + 1); static Rid Tex(float[] h, int n) { using var im = Image.CreateFromData(n, n, false, Image.Format.Rf, Rd.B<float>(h).ToArray()); return RenderingServer.Texture2DCreate(im); }
}
