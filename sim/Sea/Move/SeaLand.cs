using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Era.Sim.Sea;

// 海图的高度场，照网页版 nv_land.js 的 field 逐项移植（ai_scen.md 5.3）：同一张说明、同一个种子（年份）算出来的水深和网页版相同。
// 全程双精度：岸线的曲折是几层噪声叠的，单精度在几万米外会差出几厘米。方位 B、A 都是罗盘度
public sealed partial class SeaMap
{
    partial void Gen(ref bool done)
    {
        var f = new SeaLand(Def); Parallel.For(0, N + 1, j => { double z = -(double)W + j * (2.0 * W / N); int o = j * (N + 1); for (int i = 0; i <= N; i++) H[o + i] = (float)f.At(-(double)W + i * (2.0 * W / N), z); }); done = true;
    }
    // 只问一点：同一条式子直接算，不插值。和整张图插出来的差在一格以内的弯曲上，岸边陡坡处差得最多
    static partial void DepthX(SeaMapDef d, float r, float x, float z, ref float depth, ref bool done) { double w = 1.75 * r + 2200; depth = (float)-new SeaLand(d).At(Math.Clamp(x, -w, w), Math.Clamp(z, -w, w)); done = true; }
}

// 一张海图的式子。建一个很便宜（只备几个三角函数），整张图和单点都用它
public sealed class SeaLand
{
    struct Bit { public LandPatch P; public double Sin, Cos, Over; public bool Isle, Shoal; }       // Over：曲折最多把岸线往外推多远。推到头也比底还深的地块不用细算，结果一样，快好几倍
    readonly Bit[] _p; readonly double _base; readonly int _seed;
    public SeaLand(SeaMapDef d)
    {
        _base = d.Base > 0 ? d.Base : 34; _seed = d.Year != 0 ? d.Year : 1; _p = new Bit[d.Land.Length];
        for (int i = 0; i < _p.Length; i++) { var p = d.Land[i]; double a = (p.R > 0 ? p.A : p.B) * Math.PI / 180; _p[i] = new Bit { P = p, Sin = Math.Sin(a), Cos = Math.Cos(a), Isle = p.R > 0, Shoal = p.K == 2, Over = Math.Abs(p.N) + (p.BigL > 0 ? 1.3 * Math.Abs(p.BigA) : 0) }; }
    }

    // (x,z) 的高：陆地为正，水深为负
    public double At(double x, double z)
    {
        double h0 = -_base - 6 * Fb(x / 1400, z / 1400, _seed + 90, 2);
        for (int i = 0; i < _p.Length; i++)
        {
            ref readonly var b = ref _p[i]; var p = b.P; double v = Shore(b, x, z), most = v + b.Over, top = b.Shoal ? p.Top : 0; if (most < 0 && top + most / p.Slope <= h0) continue;
            double s = v + Wind(b, x, z, i + _seed), h;
            if (b.Shoal) h = p.Top - Math.Max(0, -s) / p.Slope;
            else if (s > 0) { double t = Ss(s / p.W), r = Ridge(x / p.Ridge, z / p.Ridge, _seed + i * 7 + 3, 5, p.BigL > 0); h = 1.2 + Math.Min(p.Cliff, s * .9) + p.H * t * (.35 + .9 * r * r) + s * .002 + 2.5 * Fb(x / 160, z / 160, _seed + i, 3) * Math.Min(1, s / 80); }
            else h = s / p.Slope;
            if (h > h0) h0 = h;
        }
        return h0;
    }
    // 到平直岸线（或岛边）的距离，陆地为正
    static double Shore(in Bit b, double x, double z)
    {
        var p = b.P; if (b.Isle) { double dx = x - p.X, dz = z - p.Z, u = dx * b.Sin - dz * b.Cos, w = (dx * b.Cos + dz * b.Sin) * p.Q; return p.R - Math.Sqrt(u * u + w * w); }
        double v = x * b.Sin - z * b.Cos - p.D; if (p.Bumps.Length > 0) { double t = x * b.Cos + z * b.Sin; foreach (var (at, w, k) in p.Bumps) { double q = (t - at) / w; v += k * Math.Exp(-(q * q)); } } return v;
    }
    // 岸线的曲折：小的一层，大海湾和岬角再一层
    static double Wind(in Bit b, double x, double z, int i)
    {
        var p = b.P; double n = (Fb(x / p.L + 7, z / p.L - 3, i * 31 + 5, 4) - .5) * 2 * p.N; if (p.BigL > 0) n += (Fb((x * .8 - z * .6) / p.BigL + 11, (x * .6 + z * .8) / p.BigL + 4, i * 13 + 41, 2) - .5) * 2.6 * p.BigA; return n;
    }

    static double Ss(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    // 噪声：整数哈希、平滑插值、分形、山脊。和网页版一位不差：右移都是无符号的，乘法 32 位溢出
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double H2(int x, int y, int s) { unchecked { int n = x * 374761393 + y * 668265263 + s * 1274126177; n = (n ^ (int)((uint)n >> 13)) * 1103515245; return ((uint)n ^ ((uint)n >> 16)) / 4294967296.0; } }
    public static double Vn(double x, double y, int s)
    {
        double a = Math.Floor(x), b = Math.Floor(y), u = x - a, v = y - b, p = u * u * (3 - 2 * u), q = v * v * (3 - 2 * v); int i = (int)a, j = (int)b;
        return (H2(i, j, s) * (1 - p) + H2(i + 1, j, s) * p) * (1 - q) + (H2(i, j + 1, s) * (1 - p) + H2(i + 1, j + 1, s) * p) * q;
    }
    public static double Fb(double x, double y, int s, int n) { double a = 0, k = .5, t = 0; for (int i = 0; i < n; i++) { a += k * Vn(x, y, s + i * 17); t += k; k *= .5; x *= 2.03; y *= 2.03; } return a / t; }
    // turn：每层转个角度，山脊就不会顺着格子排成方块
    public static double Ridge(double x, double y, int s, int n, bool turn)
    {
        double a = 0, k = .5, t = 0; for (int i = 0; i < n; i++) { a += k * (1 - Math.Abs(Vn(x, y, s + i * 17) * 2 - 1)); t += k; k *= .5; if (turn) { double u = (x * .80 - y * .60) * 2.07; y = (x * .60 + y * .80) * 2.07; x = u; } else { x *= 2.07; y *= 2.07; } } return a / t;
    }
}
