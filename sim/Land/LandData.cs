using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Era.Io;

namespace Era.Sim;

// 折线：路、河、墙、战壕。查最近点用 50 米的格子加速
public sealed class Polyline
{
    public readonly float[] X, Z, S; public readonly float Len, R; readonly Dictionary<int, int[]> _b = []; const float C = 50;
    public int N => X.Length;
    public Polyline(float[] x, float[] z, float reach = 90)
    {
        X = x; Z = z; R = reach; S = new float[x.Length]; for (int i = 1; i < x.Length; i++) S[i] = S[i - 1] + MathF.Sqrt((x[i] - x[i - 1]) * (x[i] - x[i - 1]) + (z[i] - z[i - 1]) * (z[i] - z[i - 1])); Len = x.Length > 0 ? S[^1] : 0;
        var t = new Dictionary<int, List<int>>(); for (int i = 0; i + 1 < x.Length; i++) for (int b = Fl(MathF.Min(z[i], z[i + 1]) - R); b <= Fl(MathF.Max(z[i], z[i + 1]) + R); b++) for (int a = Fl(MathF.Min(x[i], x[i + 1]) - R); a <= Fl(MathF.Max(x[i], x[i + 1]) + R); a++) { int k = a * 4096 + b; if (!t.TryGetValue(k, out var l)) t[k] = l = []; l.Add(i); }
        foreach (var (k, l) in t) _b[k] = l.ToArray();
    }
    static int Fl(float v) => (int)MathF.Floor(v / C);
    public readonly record struct Near(float D, float S, int Side, int I, float T);
    // 离 (x,z) 最近的一点；超出 R 米返回 D=1e9
    public Near At(float x, float z)
    {
        if (!_b.TryGetValue(Fl(x) * 4096 + Fl(z), out var q)) return new Near(1e9f, 0, 1, 0, 0); float bd = 1e18f, s = 0, bt = 0; int sd = 1, bi = 0;
        foreach (int i in q) { float vx = X[i + 1] - X[i], vz = Z[i + 1] - Z[i], n = vx * vx + vz * vz; if (n == 0) n = 1e-9f; float t = Math.Clamp(((x - X[i]) * vx + (z - Z[i]) * vz) / n, 0, 1), dx = x - X[i] - t * vx, dz = z - Z[i] - t * vz, d = dx * dx + dz * dz; if (d < bd) { bd = d; s = S[i] + t * (S[i + 1] - S[i]); sd = vx * dz - vz * dx > 0 ? 1 : -1; bi = i; bt = t; } }
        return new Near(MathF.Sqrt(bd), s, sd, bi, bt);
    }
    // 沿线 s 米处的位置和方向
    public (float x, float z, float dx, float dz) Pt(float s) { int i = 1; while (i < S.Length - 1 && S[i] < s) i++; float l = S[i] - S[i - 1]; if (l == 0) l = 1; float t = Math.Clamp((s - S[i - 1]) / l, 0, 1); return (X[i - 1] + (X[i] - X[i - 1]) * t, Z[i - 1] + (Z[i] - Z[i - 1]) * t, (X[i] - X[i - 1]) / l, (Z[i] - Z[i - 1]) / l); }
}

public sealed class Road { public Polyline L; public float W; public string K; public int T; }
public sealed class River { public Polyline L; public float[] Lv; public float Hw; public bool Deep; }
public sealed class Lake { public float X, Z, Rx, Rz, Rot, Y; public bool Ice, Dry; }
public sealed class Bridge { public float X, Z, Nx, Nz, W, L, Y0, Y1, Arch; public string K; public int River; }
public sealed class Ford { public float X, Z, Nx, Nz, W; public int River; }
public sealed class Line { public Polyline L; public string K, S; public float H, W; }         // k: w 石墙 f 栅栏 h 树篱 d 沟 c 城墙 p 木栅 r/y/t 堤
public sealed class Fort { public int I; public float X0, X1, Z0, Z1, X, Z, W, D, Y; public string K, Name, Mat; public float T; } // Mat、T 是围墙的材料和厚度
public sealed class Passage { public float X, Z, Nx, Nz, L, W; public string K; }
public sealed class Trench { public Polyline L, Base; public string K, Name; public int To, Id; public float Hw, Dug; }
public readonly record struct Junction(int A, float Sa, int B, float Sb);
public sealed class WireSeg { public float X0, Z0, X1, Z1, W; public float X => (X0 + X1) * .5f; public float Z => (Z0 + Z1) * .5f; }
public sealed class Bag { public float X, Z, A, L, Y; public string K; }                       // bag 沙袋 hog 拒马
public sealed class Pill { public float X, Z, A, W, D, H, Y; public string Name; }
public readonly record struct Crater(float X, float Z, float R, float D, bool Wet);
public readonly record struct Plant(byte Sp, bool Stump, float X, float Z, float Scale, float Yaw);
public readonly record struct Rock(int V, float X, float Z, float R, float Yaw);

// 墙的材料。A 强度帕 B 随速度增大 T 厚度米 Bl 爆破半径系数 Sp 破口外扩 Cr 震裂 Fi 着火机会 Bs 每秒烧掉几成
public sealed class WallMat { public string K; public float A, B, T, Bl, Sp, Cr, Fi, Bs; public bool Wood, Solid; }

public sealed class House
{
    public int I, Rec, Rw; public string St, K, Wk; public float X, Z, A, W, D, H, R, Pr, V, By, Gd; public bool Ruined, Hard, Cored, Cut; public int Seg, SegN; public Opening[] Ops; public WallMat Mat; public RoomPlan Rooms; public float C, S; public WallTop Top; public string Look; public bool New; public House Twin() => (House)MemberwiseClone(); // New：地图文件里没有，读进来以后加的（LandData.Fill）。 Top 不是 null：墙顶能上人；Look 不是 null：画面不用文件里的网格，照这个样子现搭
    public void Local(float x, float z, out float lx, out float lz) { float dx = x - X, dz = z - Z; lx = C * dx - S * dz; lz = S * dx + C * dz; }
    public void World(float lx, float lz, out float x, out float z) { x = X + C * lx + S * lz; z = Z - S * lx + C * lz; }
}
// 墙面：0 前 +z，1 右 +x，2 后 −z，3 左 −x
public readonly record struct Opening(bool Door, int Side, float U, float Y, float W, float H);

// 房间布局，房屋自己的坐标系，见 docs/spec/sim_modern.md 14.1
public sealed class RoomPlan
{
    public float T, W, D, Sx, Sz, Top, Ix, Iz; public float[] Fl; public bool Hull, Hall; public Room[] Rm; public Win[] Wins; public Ext[] Exts; public Post[] Posts; public Stair[] Stairs; public InDoor[] Doors; public Furn[] Furns; public JsonElement Raw;
    public sealed class Room { public int Id, F, I, J; public float X0, X1, Z0, Z1, Y; public Link[] Nb; }
    public sealed class Link { public int R, S; public float[] P; public int St = -1; }     // P 是经过的点 x,z 成对；S 上楼 1 下楼 −1；St 楼梯号
    public sealed class Win { public int S, F, R; public float U, Y, W, H, X, Z, Nx, Nz; public bool Up, Cut; }
    public sealed class Ext { public int S, F, R; public char K; public float U, W, H, Nx, Nz, Ix, Iz, Ox, Oz, Mx, Mz; } // K：d 门 h 洞 w 窗
    public sealed class Post { public float X, Z, Nx, Nz; public int F, R, E; }
    public sealed class Stair { public JsonElement Raw; }
    public sealed class InDoor { public int F, A, B, Ax; public float X, Z, W; }
    public sealed class Furn { public string K; public float X, Z, A, Sx, Sz, V; public int R; }
}

// 挡人挡炮的盒子。W、D 是半长；顶面 Y+H；Lo>0 时下面是门洞；Thin 只挡人不挡视线
public sealed class Box
{
    public float X, Z, C, S, W, D, H, R, Y, Lo; public bool Bar, Thin; public int[] Hs; public int Pill = -1; public int Id; public bool Gone => R < 0; // Gone：已经拆掉，编号留着不用
    public bool Has(float x, float z, float e = 0) { float a = x - X, b = z - Z; return MathF.Abs(C * a - S * b) < W + e && MathF.Abs(S * a + C * b) < D + e; }
    // 水平线段穿不穿过
    public bool Slab(float x0, float z0, float x1, float z1, float e = 0) => Slab(x0, z0, x1, z1, e, out _, out _);
    public bool Slab(float x0, float z0, float x1, float z1, float e, out float t0, out float t1)
    {
        float a = x0 - X, b = z0 - Z, ux = C * a - S * b, uz = S * a + C * b, p = x1 - X, r = z1 - Z, vx = C * p - S * r - ux, vz = S * p + C * r - uz; t0 = 0; t1 = 1;
        return Ax(ux, vx, W + e, ref t0, ref t1) && Ax(uz, vz, D + e, ref t0, ref t1);
    }
    static bool Ax(float o, float v, float h, ref float t0, ref float t1) { if (MathF.Abs(v) < 1e-9f) return MathF.Abs(o) <= h; float m = (-h - o) / v, n = (h - o) / v; if (m > n) (m, n) = (n, m); t0 = MathF.Max(t0, m); t1 = MathF.Min(t1, n); return t0 <= t1; }
}

// 一张地图。读进来就不再改，几场仗可以共用；会变的东西在 LandState
public sealed partial class LandData
{
    public const int NN = 350, HN = 515, DN = 2400, WN = 600, TN = 300; public const float MapHalf = 700, Half = 600;
    public string Id; public int N, Seed; public bool Ww; public float Lo, Hi; public JsonElement Desc, Json;
    public static readonly float[] Axis = MakeAxis();
    public float[] Hgt; public byte[] Code, Crop; public float[] Water; public float[] Churn; public short[] Det; public byte[] Wire; public short[] TrenchId;   // Crop 厘米；Det 厘米；Water 小于 0 是水里
    public Road[] Roads; public River[] Rivers; public Lake[] Lakes; public (float nx, float nz, float d, float y)? Sea; public Bridge[] Bridges; public Ford[] Fords; public Line[] Lines, Low; public Fort[] Forts; public Passage[] Passages; public House[] Houses; public Box[] Boxes;
    public Trench[] Trenches = []; public Junction[] Junctions = []; public (float x, float z, float dx, float dz, float l)[] Causeways = []; public WireSeg[] WireSegs = []; public Bag[] Bags = []; public Pill[] Pills = []; public Crater[] Craters = [];
    public string[] Species; public Dictionary<string, float> Tall = []; public Plant[] Trees, Bushes; public Rock[] Rocks; public float[] Trunk; public int[] TrunkHead, TrunkNext; // Trunk：x,z,半径

    static float[] MakeAxis() { var a = new float[HN]; for (int i = 0; i <= 400; i++) a[57 + i] = -600 + 3 * i; for (int k = 1; k <= 57; k++) { float v = 600 + 4 * (float)((Math.Pow(1.105, k) - 1) / .105); a[57 - k] = -v; a[457 + k] = v; } return a; }

    // ---- 地形高度：和网页版同一套三角剖分 ----
    float Idx(float v)
    {
        if (v >= -Radius && v < Radius) return 57 + (v + Radius) / 3; var a = Coordinates; int HN = Heights; if (v <= a[0]) return 0; if (v >= a[HN - 1]) return HN - 1.001f; int l = 0, r = HN - 1; while (r - l > 1) { int c = (l + r) >> 1; if (a[c] <= v) l = c; else r = c; }
        return l + (v - a[l]) / (a[r] - a[l]);
    }
    public float Bare(float x, float z)
    {
        int HN = Heights; float u = Idx(x), v = Idx(z); int i = (int)u, j = (int)v; float f = u - i, g = v - j; int k = j * HN + i; float a = Hgt[k], b = Hgt[k + 1], c = Hgt[k + HN], d = Hgt[k + HN + 1];
        return f + g < 1 ? a + (b - a) * f + (c - a) * g : d + (c - d) * (1 - f) + (b - d) * (1 - g);
    }
    public static int Cell(float x, float z) { if (x < -MapHalf || z < -MapHalf) return -1; int i = (int)((x + MapHalf) * .25f), j = (int)((z + MapHalf) * .25f); return i >= NN || j >= NN ? -1 : j * NN + i; }

    // 桥面高度，不在桥上返回 NaN
    public float Deck(float x, float z)
    {
        foreach (var b in Bridges) { float X = x - b.X, Z = z - b.Z, u = X * b.Nx + Z * b.Nz; if (MathF.Abs(u) > b.L + .6f || MathF.Abs(X * b.Nz - Z * b.Nx) > b.W / 2 + .25f) continue; float t = Math.Clamp((u / b.L + 1) / 2, 0, 1), q = 2 * t - 1; return b.Y0 + (b.Y1 - b.Y0) * t + b.Arch * (1 - q * q); }
        return float.NaN;
    }
    // 水面高度，没有水返回 NaN
    public float Level(float x, float z)
    {
        float y = float.NaN; void Up(float v) { if (!(y >= v)) y = v; }
        foreach (var r in Rivers) { var o = r.L.At(x, z); if (o.D < r.Hw * 1.4f + 3) { float a = r.Lv[o.I], b = o.I + 1 < r.Lv.Length ? r.Lv[o.I + 1] : a; Up(a + (b - a) * o.T); } }
        foreach (var l in Lakes) { float c = MathF.Cos(l.Rot), s = MathF.Sin(l.Rot), a = x - l.X, b = z - l.Z, u = (a * c + b * s) / l.Rx, w = (-a * s + b * c) / l.Rz; if (u * u + w * w < 1.4f) Up(l.Y); }
        if (Sea is { } e && x * e.nx + z * e.nz > e.d - 20) Up(e.y); return y;
    }

    // ---- 读文件 ----
    static readonly ConcurrentDictionary<string, LandData> _all = new();
    public static LandData Load(string file) => _all.GetOrAdd(Path.GetFullPath(file), f => { var d = Raw(f); d._file = f; _ = int.TryParse(Path.GetFileNameWithoutExtension(f).TrimStart('m'), out d.Num); (d.Year, d.Zone) = Locale.Of(f); d.Mend(); d.Local(); return d; }); public int Year; public string Zone;                           // 哪一年、什么地方（Locale）
    static readonly ConcurrentDictionary<string, JsonElement> _cm = new();
    public static JsonElement Common(string dir) => _cm.GetOrAdd(dir, d => JsonDocument.Parse(File.ReadAllBytes(Path.Combine(d, "common.json"))).RootElement);

    static float F(JsonElement e, string k, float d = 0) => e.TryGetProperty(k, out var v) ? v.ValueKind == JsonValueKind.Number ? v.GetSingle() : v.ValueKind == JsonValueKind.True ? 1 : d : d;
    static int Int(JsonElement e, string k, int d = 0) => (int)F(e, k, d);
    static bool B(JsonElement e, string k) => F(e, k) != 0;
    static string St(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static T[] Arr<T>(JsonElement e, string k, Func<JsonElement, T> f) { if (!e.TryGetProperty(k, out var v) || v.ValueKind != JsonValueKind.Array) return []; var o = new T[v.GetArrayLength()]; int i = 0; foreach (var q in v.EnumerateArray()) o[i++] = f(q); return o; }
    static float[] Fs(JsonElement v) { var o = new float[v.GetArrayLength()]; int i = 0; foreach (var q in v.EnumerateArray()) o[i++] = q.ValueKind == JsonValueKind.Number ? q.GetSingle() : 0; return o; }
    static Polyline Pl(JsonElement v, float reach = 90) { int n = v.GetArrayLength(); var x = new float[n]; var z = new float[n]; int i = 0; foreach (var q in v.EnumerateArray()) { x[i] = q[0].GetSingle(); z[i++] = q[1].GetSingle(); } return new Polyline(x, z, reach); }
    static WallMat Wm(JsonElement e) { var k = St(e, "k"); return new WallMat { K = k, A = F(e, "a"), B = k switch { "clay" => 3.5e-5f, "wood" or "cloth" => 2e-5f, "earth" => 1e-4f, _ => 1.5e-5f }, T = F(e, "t"), Bl = F(e, "bl"), Sp = F(e, "sp"), Cr = F(e, "cr"), Fi = F(e, "fi"), Bs = F(e, "bs"), Wood = B(e, "wd"), Solid = B(e, "solid") }; }
    public static WallMat MatOf(JsonElement common, string k) => Wm(common.GetProperty("WMAT").GetProperty(k));

    static RoomPlan Rp(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null; var p = new RoomPlan { Raw = e, T = F(e, "t"), W = F(e, "W"), D = F(e, "D"), Sx = F(e, "sx_"), Sz = F(e, "sz_"), Top = F(e, "top"), Ix = F(e, "ix"), Iz = F(e, "iz"), Hull = B(e, "hull"), Hall = B(e, "hall"), Fl = Arr(e, "fl", q => q.GetSingle()) };
        p.Rm = Arr(e, "rm", q => new RoomPlan.Room { Id = Int(q, "id"), F = Int(q, "f"), I = Int(q, "i"), J = Int(q, "j"), X0 = F(q, "x0"), X1 = F(q, "x1"), Z0 = F(q, "z0"), Z1 = F(q, "z1"), Y = F(q, "y"), Nb = Arr(q, "nb", b => { var L = new List<float>(); if (b.TryGetProperty("p", out var pp)) foreach (var a in pp.EnumerateArray()) { L.Add(a[0].GetSingle()); L.Add(a[1].GetSingle()); } return new RoomPlan.Link { R = Int(b, "r"), S = Int(b, "s"), P = L.ToArray(), St = Int(b, "st", -1) }; }) });
        p.Wins = Arr(e, "win", q => new RoomPlan.Win { S = Int(q, "s"), U = F(q, "u"), Y = F(q, "y"), W = F(q, "w"), H = F(q, "h"), F = Int(q, "f"), X = F(q, "x"), Z = F(q, "z"), Nx = F(q, "nx"), Nz = F(q, "nz"), R = Int(q, "r"), Up = B(q, "up"), Cut = B(q, "cut") });
        p.Exts = Arr(e, "ext", q => new RoomPlan.Ext { S = Int(q, "s"), U = F(q, "u"), W = F(q, "w"), H = F(q, "h"), K = (St(q, "k") ?? "d")[0], Nx = F(q, "nx"), Nz = F(q, "nz"), Ix = F(q, "ix"), Iz = F(q, "iz"), Ox = F(q, "ox"), Oz = F(q, "oz"), Mx = F(q, "mx"), Mz = F(q, "mz"), F = Int(q, "f"), R = Int(q, "r") });
        p.Posts = Arr(e, "post", q => new RoomPlan.Post { X = F(q, "x"), Z = F(q, "z"), Nx = F(q, "nx"), Nz = F(q, "nz"), F = Int(q, "f"), R = Int(q, "r"), E = Int(q, "e", -1) });
        p.Stairs = Arr(e, "st", q => new RoomPlan.Stair { Raw = q }); p.Doors = Arr(e, "dr", q => new RoomPlan.InDoor { F = Int(q, "f"), Ax = Int(q, "ax"), X = F(q, "x"), Z = F(q, "z"), W = F(q, "w"), A = Int(q, "a"), B = Int(q, "b") }); p.Furns = Arr(e, "fu", q => new RoomPlan.Furn { K = St(q, "k"), X = F(q, "x"), Z = F(q, "z"), A = F(q, "a"), Sx = F(q, "sx"), Sz = F(q, "sz"), R = Int(q, "r"), V = F(q, "v") }); return p;
    }

    Plant[] Pls(Pak p, string k) { var b = p.Get(k); var o = new Plant[b.Length / 20]; for (int i = 0; i < o.Length; i++) { var f = MemoryMarshal.Cast<byte, float>(b.AsSpan(i * 20 + 4, 16)); o[i] = new Plant(b[i * 20], b[i * 20 + 1] == 1, f[0], f[1], f[2], f[3]); } return o; }

    LandData(Pak p, JsonElement common)
    {
        var j = Json = p.Json; Id = St(j, "id"); N = Int(j, "n"); Seed = Int(j, "sd"); Ww = B(j, "ww"); Lo = F(j, "lo"); Hi = F(j, "hi"); Desc = j.GetProperty("desc");
        var hq = p.Get<ushort>("HGT"); Hgt = new float[hq.Length]; float k = (Hi - Lo) / 65535; for (int i = 0; i < hq.Length; i++) Hgt[i] = Lo + hq[i] * k; Code = p.Get("GCOD"); Crop = p.Get("CROP"); var w = p.Get<short>("WATR"); Water = new float[w.Length]; for (int i = 0; i < w.Length; i++) Water[i] = w[i] / 800f;
        Roads = Arr(j, "roads", e => new Road { L = Pl(e.GetProperty("L")), W = F(e, "w"), K = St(e, "k"), T = Int(e, "t") }); Rivers = Arr(j, "rivers", e => new River { L = Pl(e.GetProperty("L"), MathF.Max(90, F(e, "hw") * 1.4f + 10)), Lv = Fs(e.GetProperty("lv")), Hw = F(e, "hw"), Deep = B(e, "deep") });
        Lakes = Arr(j, "lakes", e => { var q = e.GetProperty("e"); float A(int i) => i < q.GetArrayLength() && q[i].ValueKind == JsonValueKind.Number ? q[i].GetSingle() : 0; return new Lake { X = A(0), Z = A(1), Rx = A(2), Rz = A(3), Rot = A(5), Y = F(e, "y"), Ice = B(e, "ice"), Dry = B(e, "dry") }; });
        if (j.TryGetProperty("sea", out var se) && se.ValueKind == JsonValueKind.Object) Sea = (F(se, "nx"), F(se, "nz"), F(se, "d"), F(se, "y"));
        Bridges = Arr(j, "bridges", e => new Bridge { X = F(e, "x"), Z = F(e, "z"), Nx = F(e, "nx"), Nz = F(e, "nz"), W = F(e, "w"), L = F(e, "L"), Y0 = F(e, "y0"), Y1 = F(e, "y1"), Arch = F(e, "arch"), K = St(e, "k"), River = Int(e, "river", -1) }); Fords = Arr(j, "fords", e => new Ford { X = F(e, "x"), Z = F(e, "z"), Nx = F(e, "nx"), Nz = F(e, "nz"), W = F(e, "w"), River = Int(e, "river", -1) });
        Lines = Arr(j, "lines", e => new Line { L = Pl(e.GetProperty("L")), K = St(e, "k"), H = F(e, "H"), W = F(e, "w"), S = St(e, "s") }); Low = Array.FindAll(Lines, l => l.K is "w" or "f");
        var ft = common.GetProperty("FT"); int fi = 0; Forts = Arr(j, "forts", e => { var o = new Fort { I = fi++, X0 = F(e, "x0"), X1 = F(e, "x1"), Z0 = F(e, "z0"), Z1 = F(e, "z1"), X = F(e, "x"), Z = F(e, "z"), W = F(e, "w"), D = F(e, "d"), Y = F(e, "y"), K = St(e, "k"), Name = St(e, "name") }; if (o.K != null && ft.TryGetProperty(o.K, out var q)) { o.Mat = q[0].GetString(); o.T = q[1].GetSingle(); } else { o.Mat = "stone"; o.T = .5f; } return o; });
        Passages = Arr(j, "passages", e => new Passage { X = F(e, "x"), Z = F(e, "z"), Nx = F(e, "nx"), Nz = F(e, "nz"), L = F(e, "L"), W = F(e, "w"), K = St(e, "k") });
        int hi = 0; Houses = Arr(j, "houses", e => { float a = F(e, "a"); return new House { I = hi++, Rec = Int(e, "rec", -1), Rw = Int(e, "rw", -1), St = St(e, "st"), K = St(e, "k"), Wk = St(e, "wk"), X = F(e, "x"), Z = F(e, "z"), A = a, C = MathF.Cos(a), S = MathF.Sin(a), W = F(e, "w"), D = F(e, "d"), H = F(e, "h"), R = F(e, "r"), Pr = F(e, "pr"), V = F(e, "v"), By = F(e, "by"), Gd = F(e, "gd"), Ruined = B(e, "ru"), Hard = B(e, "hard"), Cored = B(e, "cored"), Seg = Int(e, "i"), SegN = Int(e, "n"), Mat = Wm(e.GetProperty("mat")), Ops = Arr(e, "ops", q => new Opening(q[0].GetString() == "d", (int)q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q[4].GetSingle(), q[5].GetSingle())), Rooms = Rp(e.GetProperty("rooms")) }; });
        int bi = 0; Boxes = Arr(j, "boxes", e => new Box { Id = bi++, X = F(e, "x"), Z = F(e, "z"), C = F(e, "c"), S = F(e, "s"), W = F(e, "w"), D = F(e, "d"), H = F(e, "h"), R = F(e, "r"), Y = F(e, "y"), Bar = B(e, "bar"), Thin = B(e, "thin"), Lo = F(e, "lo"), Pill = Int(e, "pb", -1), Hs = e.TryGetProperty("hs", out var q) && q.ValueKind == JsonValueKind.Array ? Arr(e, "hs", v => v.ValueKind == JsonValueKind.Number ? v.GetInt32() : -1) : [] });
        Species = Arr(j, "species", e => e.GetString()); foreach (var e in j.GetProperty("SC").EnumerateObject()) Tall[e.Name] = e.Value.GetSingle(); Trees = Pls(p, "TREE"); Bushes = Pls(p, "BUSH"); var rk = p.Get<float>("ROCK"); Rocks = new Rock[rk.Length / 5]; for (int i = 0; i < Rocks.Length; i++) Rocks[i] = new Rock((int)rk[i * 5], rk[i * 5 + 1], rk[i * 5 + 2], rk[i * 5 + 3], rk[i * 5 + 4]);
        Trunk = p.Get<float>("TRNK"); TrunkHead = new int[NN * NN]; Array.Fill(TrunkHead, -1); TrunkNext = new int[Trunk.Length / 3]; for (int i = 0; i < TrunkNext.Length; i++) { int c = Cell(Trunk[i * 3], Trunk[i * 3 + 1]); if (c < 0) { TrunkNext[i] = -1; continue; } TrunkNext[i] = TrunkHead[c]; TrunkHead[c] = i; }
        if (!Ww) return; var ch = p.Get("CHRN"); Churn = new float[ch.Length]; for (int i = 0; i < ch.Length; i++) Churn[i] = ch[i] / 255f; Det = p.Get<short>("DETL"); Wire = p.Get("WIRE"); TrenchId = p.Get<short>("TGRD");
        Trenches = Arr(j, "trenches", e => new Trench { L = Pl(e.GetProperty("L")), Base = e.TryGetProperty("base", out var q) && q.ValueKind == JsonValueKind.Array ? Pl(q) : null, K = St(e, "k"), Name = St(e, "name"), To = Int(e, "to"), Id = Int(e, "id"), Hw = F(e, "hw"), Dug = F(e, "dug", 1) }); Junctions = Arr(j, "junctions", e => new Junction(Int(e, "a"), F(e, "sa"), Int(e, "b"), F(e, "sb"))); Causeways = Arr(j, "causeways", e => (F(e, "x"), F(e, "z"), F(e, "dx"), F(e, "dz"), F(e, "l")));
        WireSegs = Arr(j, "wire", e => new WireSeg { X0 = e[0].GetSingle(), Z0 = e[1].GetSingle(), X1 = e[2].GetSingle(), Z1 = e[3].GetSingle(), W = e[4].GetSingle() }); Bags = Arr(j, "bags", e => new Bag { X = F(e, "x"), Z = F(e, "z"), A = F(e, "a"), L = F(e, "l"), Y = F(e, "y"), K = St(e, "k") }); Pills = Arr(j, "pills", e => new Pill { X = F(e, "x"), Z = F(e, "z"), A = F(e, "a"), W = F(e, "w"), D = F(e, "d"), H = F(e, "h"), Y = F(e, "y"), Name = St(e, "n") }); Craters = Arr(j, "craters", e => new Crater(F(e, "x"), F(e, "z"), F(e, "r"), F(e, "d"), B(e, "wet")));
    }
}
