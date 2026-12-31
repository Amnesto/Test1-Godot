using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 海图的高度场：水面 0，陆地为正，水深为负。一张方格，双线性插值，出界取边上的值。开局算一次，以后不变，哪个线程都能读。
// 岛和岸挡视线、挡雷达、挡炮弹、挡鱼雷，搁浅也从这里看。怎么生成由航行那一组写在 sim/Sea/Move/（实现 Gen）；没有实现时是一片平底
public sealed partial class SeaMap
{
    public readonly SeaMapDef Def; public readonly float R, W, Cell; public readonly int N; public readonly float[] H; public float Max = -1e9f, Deepest = 1e9f; public bool Any; // R 战场半径；W 格子半边长；Any 有没有露出水面的陆地
    // 格数按战场大小取：小图每格几十米，大图二百多米
    public SeaMap(SeaMapDef d, float r) { Def = d; R = r; W = 1.75f * r + 2200; N = r > 25000 ? 520 : r > 12000 ? 400 : 300; Cell = 2 * W / N; H = new float[(N + 1) * (N + 1)]; bool done = false; Gen(ref done); if (!done) Array.Fill(H, -d.Base); foreach (float h in H) { Max = MathF.Max(Max, h); Deepest = MathF.Min(Deepest, h); } Any = Max > 0; }
    partial void Gen(ref bool done);
    // 用过的几张留着：判“太浅”、摆船、开打、换画质要的是同一张，一张十几万到二十几万格，不重复算。建好就不变，几场仗共用没关系
    static readonly List<SeaMap> _kept = [];
    public static SeaMap Get(SeaMapDef d, float r)
    {
        lock (_kept) { int i = _kept.FindIndex(q => q.Def == d && q.R == r); if (i >= 0) { var m = _kept[i]; _kept.RemoveAt(i); _kept.Add(m); return m; } } var n = new SeaMap(d, r); lock (_kept) { if (_kept.Count >= 4) _kept.RemoveAt(0); _kept.Add(n); } return n;
    }
    // 只问一两点有多深，不建整张图：选图页要给一百张图判“太浅”。航行那一组和 Gen 一起实现（同一条式子，不插值）；没有实现时老老实实建一张
    public static float DepthAt(SeaMapDef d, float r, float x, float z) { float y = 0; bool done = false; DepthX(d, r, x, z, ref y, ref done); return done ? y : Get(d, r).Depth(x, z); }
    static partial void DepthX(SeaMapDef d, float r, float x, float z, ref float depth, ref bool done);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Y(float x, float z)
    {
        float u = Math.Clamp((x + W) / Cell, 0, N - .001f), v = Math.Clamp((z + W) / Cell, 0, N - .001f); int i = (int)u, j = (int)v, o = j * (N + 1) + i; u -= i; v -= j; return (H[o] * (1 - u) + H[o + 1] * u) * (1 - v) + (H[o + N + 1] * (1 - u) + H[o + N + 2] * u) * v;
    }
    public float Depth(float x, float z) => -Y(x, z);
    // 水往哪边变深（单位向量），没有坡就是 0
    public Vector2 Deeper(float x, float z) { float e = Cell, a = Y(x + e, z) - Y(x - e, z), b = Y(x, z + e) - Y(x, z - e), l = MathF.Sqrt(a * a + b * b); return l < 1e-4f ? default : new Vector2(-a / l, -b / l); }
    // 一条线段碰没碰到陆地（或海底）。t 是比例。看得见看不见、炮弹撞山都用它
    public bool Hit(Vector3 a, Vector3 b, out float t)
    {
        t = 1; if (!Any && MathF.Min(a.Y, b.Y) >= 0 || MathF.Min(a.Y, b.Y) > Max) return false; var d = b - a; float l = MathF.Sqrt(d.X * d.X + d.Z * d.Z); int n = Math.Clamp((int)(l / (Cell * .5f)) + 1, 1, 2000); float pt = 0;
        for (int i = 0; i <= n; i++) { float q = i / (float)n; var p = a + d * q; if (p.Y < Y(p.X, p.Z)) { float lo = pt, hi = q; for (int k = 0; k < 8; k++) { float m = (lo + hi) * .5f; p = a + d * m; if (p.Y < Y(p.X, p.Z)) hi = m; else lo = m; } t = hi; return true; } pt = q; }
        return false;
    }
}
