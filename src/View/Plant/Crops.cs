using System;
using System.Collections.Generic;
using Godot;

namespace Era.View;

// 成行庄稼和芦苇的网格：高 1 的一株，用时乘实际高度。叶子是带中折的弯条，秆是几棱的锥柱
sealed class CropMesh
{
    readonly List<Vector3> _p = [], _n = []; readonly List<Vector2> _u = []; readonly List<Color> _c = []; readonly List<int> _i = []; uint _s; readonly bool _far;
    CropMesh(int seed, bool far) { _s = (uint)seed * 2654435761u + 77; _far = far; }
    float R() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xffffff) / 16777216f; }
    static Color C(float r, float g, float b, bool leaf) => leaf ? new Color(MathF.Sqrt(r / 4), MathF.Sqrt(g / 4), MathF.Sqrt(b / 4), 1) : new Color(MathF.Sqrt(r), MathF.Sqrt(g), MathF.Sqrt(b), 0); // 叶子的数是倍数
    static Color G(float r, float g, float b) => new(MathF.Sqrt(r), MathF.Sqrt(g), MathF.Sqrt(b), .2f); // 穗：带颗粒
    int V(Vector3 p, Vector3 n, float u, float v, Color c) { _p.Add(p); _n.Add(n); _u.Add(new(u, v)); _c.Add(c); return _p.Count - 1; }
    void Q(int a, int b, int c, int d) => _i.AddRange([a, b, c, a, c, d]);

    // 叶子：从 o 出发，朝 az，起始仰角 e0，走到尖上弯掉 bend 弧度；w 最宽处半宽；fold 中折深度
    void Leaf(Vector3 o, float az, float e0, float bend, float len, float w, Color c, int seg, float fold = .35f, float at = .35f)
    {
        var (sn, cs) = MathF.SinCos(az); var f = new Vector3(cs, 0, sn); var s = new Vector3(-sn, 0, cs); var p = o; int pl = -1, pm = -1, pr = -1; if (_far) { seg = Math.Max(1, seg / 2); w *= 1.25f; }
        for (int i = 0; i <= seg; i++)
        {
            float t = (float)i / seg, e = e0 - bend * t, x = t < at ? .35f + .65f * MathF.Sin(t / at * 1.5708f) : MathF.Pow(MathF.Max(0, 1 - (t - at) / (1 - at)), .75f), hw = w * x; var (se, ce) = MathF.SinCos(e); var d = f * ce + Vector3.Up * se; var n = Vector3.Up * ce - f * se; if (i > 0) p += d * (len / seg);
            if (i == seg) { int q = V(p, n, 0, 1, c); if (_far) _i.AddRange([pl, pr, q]); else _i.AddRange([pl, pm, q, pm, pr, q]); break; }
            var lift = n * hw * fold; int l = V(p - s * hw + lift, (n + s * fold).Normalized(), -1, t, c), r = V(p + s * hw + lift, (n - s * fold).Normalized(), 1, t, c), m = _far ? -1 : V(p, n, 0, t, c);
            if (i > 0) { if (_far) Q(pl, pr, r, l); else { Q(pl, pm, m, l); Q(pm, pr, r, m); } } pl = l; pr = r; pm = m;
        }
    }
    // 秆、穗、桩：沿折线一圈圈串起来
    void Tube(ReadOnlySpan<Vector3> p, ReadOnlySpan<float> r, Color c, int sides)
    {
        int prev = -1; if (_far) sides = 3; for (int i = 0; i < p.Length; i++) { var d = (p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(i - 1, 0)]).Normalized(); var x = d.Cross(MathF.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized(); var z = d.Cross(x); int o = _p.Count; for (int k = 0; k <= sides; k++) { var (s, q) = MathF.SinCos(k * MathF.Tau / sides); var n = x * q + z * s; V(p[i] + n * r[i], n, (float)k / sides * 2 - 1, (float)i / (p.Length - 1), c); } if (prev >= 0) for (int k = 0; k < sides; k++) Q(prev + k, prev + k + 1, o + k + 1, o + k); prev = o; }
    }
    void Stalk(Vector3 a, Vector3 b, float r0, float r1, Color c, int sides = 5) => Tube([a, (a + b) / 2, b], [r0, (r0 + r1) / 2, r1], c, sides);
    void Ear(Vector3 a, Vector3 d, float len, float r, Color c, int sides = 7) { if (_far) Tube([a, a + d * len * .5f, a + d * len], [r * .4f, r, r * .15f], c, 3); else Tube([a, a + d * len * .15f, a + d * len * .45f, a + d * len * .8f, a + d * len], [r * .4f, r * .85f, r, r * .7f, r * .1f], c, sides); }

    static readonly Dictionary<(int, bool), (Rid Mesh, int Tris)> _made = [];
    // 种类号就是地块贴图里记的：6 土豆 10 高粱 11 玉米 14 葡萄 16 龙舌兰 17 豆 100 芦苇
    public static (Rid Mesh, int Tris) Get(int kind, bool far)
    {
        if (_made.TryGetValue((kind, far), out var v)) return v; var m = new CropMesh(kind, far); m.Build(kind); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = m._p.ToArray(); a[(int)Mesh.ArrayType.Normal] = m._n.ToArray(); a[(int)Mesh.ArrayType.TexUV] = m._u.ToArray(); a[(int)Mesh.ArrayType.Color] = m._c.ToArray(); a[(int)Mesh.ArrayType.Index] = m._i.ToArray(); var r = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(r, RenderingServer.PrimitiveType.Triangles, a); return _made[(kind, far)] = (r, m._i.Count / 3);
    }
    public static void Clear() { foreach (var v in _made.Values) RenderingServer.FreeRid(v.Mesh); _made.Clear(); }

    void Build(int kind)
    {
        float gold = 2.39996f; switch (kind)
        {
            case 11: // 玉米：叶子左右对生，顶上天花，腰里一两个棒子
            {
                Stalk(Vector3.Zero, new(.01f, .88f, .01f), .0125f, .006f, C(.085f, .115f, .032f, false)); int n = _far ? 7 : 12; for (int i = 0; i < n; i++) { float t = (i + .5f) / n, y = .08f + .76f * t; Leaf(new(0, y, 0), i * MathF.PI + (R() - .5f) * .9f, 1.15f - .25f * R(), 1.9f + .7f * R() - .7f * t, .47f * (1.05f - .5f * MathF.Abs(t - .45f)), .031f, i < 2 ? C(1.15f, .85f, .6f, true) : C(.52f + .16f * R(), .72f + .1f * R(), .50f, true), 6, .3f); }
                for (int i = 0; i < (_far ? 2 : 6); i++) { float a = i * gold; Leaf(new(0, .86f, 0), a, i == 0 ? 1.5f : 1.25f, .5f, .15f, _far ? .006f : .0032f, C(2.6f, 1.75f, 1.2f, true), 2, 0, .2f); } for (int i = 0; i < (_far ? 1 : 2); i++) { float a = i * 2.8f + .6f; var (s, c) = MathF.SinCos(a); var d = new Vector3(c * .42f, .9f, s * .42f).Normalized(); var o = new Vector3(c * .012f, .40f + i * .09f, s * .012f); Ear(o, d, .15f, .017f, G(.13f, .15f, .045f)); if (!_far) Ear(o + d * .14f, (d + Vector3.Down * .5f).Normalized(), .045f, .007f, C(.12f, .055f, .02f, false), 4); }
                break;
            }
            case 10: // 高粱：叶子窄一点，头上一蓬红褐的穗
            {
                Stalk(Vector3.Zero, new(.008f, .87f, 0), .011f, .0055f, C(.105f, .115f, .038f, false)); int n = _far ? 6 : 10; for (int i = 0; i < n; i++) { float t = (i + .5f) / n, y = .10f + .70f * t; Leaf(new(0, y, 0), i * MathF.PI + (R() - .5f) * 1.1f, 1.2f - .3f * R(), 2.0f + .6f * R() - .6f * t, .44f * (1.05f - .5f * MathF.Abs(t - .5f)), .027f, i < 2 ? C(1.2f, .8f, .55f, true) : C(.56f + .16f * R(), .72f + .1f * R(), .50f, true), 6, .3f); }
                Ear(new(.008f, .85f, 0), new Vector3(.12f, 1, .05f).Normalized(), .16f, .0175f, G(.115f, .038f, .020f)); if (!_far) for (int i = 0; i < 9; i++) { float a = i * gold, y = .865f + .012f * i; var (s, c) = MathF.SinCos(a); Ear(new(.010f + (y - .85f) * .12f, y, 0), new Vector3(c * .42f, 1, s * .42f).Normalized(), .048f, .0085f, G(.135f, .044f, .022f), 4); } break;
            }
            case 100: // 芦苇：一丛几根细秆，灰褐的芦花
            {
                int n = _far ? 4 : 7; for (int i = 0; i < n; i++) { float a = i * gold, r = .10f * MathF.Sqrt(i + .3f); var (s, c) = MathF.SinCos(a); var o = new Vector3(c * r, 0, s * r); float h = .72f + .30f * R(); var b = o + new Vector3((R() - .5f) * .12f, h, (R() - .5f) * .12f); Stalk(o, b, .0042f, .0022f, C(.17f, .155f, .06f, false), 3); int m = _far ? 2 : 4; for (int k = 0; k < m; k++) { float t = (k + .8f) / (m + .6f); Leaf(o.Lerp(b, t), a + k * 2.6f, 1.2f, 1.1f + .6f * R(), .26f, .0085f, C(1f, 1f, .75f, true), 4, .2f, .25f); } if (i % 3 != 2) Leaf(b - Vector3.Up * .02f, a, 1.35f, .9f, .15f, .014f, C(1.9f, 1.35f, 1.5f, true), 3, .5f, .4f); }
                break;
            }
            case 14: // 葡萄：木桩、老藤、一蓬大叶
            {
                Stalk(new(.03f, 0, 0), new(.03f, 1.06f, 0), .026f, .022f, C(.13f, .098f, .066f, false), 4); Tube([new(-.04f, 0, .02f), new(-.02f, .22f, .03f), new(.02f, .45f, -.02f), new(0, .62f, .02f)], [.032f, .026f, .022f, .012f], C(.085f, .062f, .042f, false), 5);
                int n = _far ? 14 : 40; for (int i = 0; i < n; i++) { float a = i * gold, t = (i + .5f) / n, r = .30f * MathF.Sin(MathF.PI * (.15f + .75f * t)) * (.7f + .5f * R()); var (s, c) = MathF.SinCos(a); Leaf(new(c * r * .6f, .30f + .74f * t, s * r * .6f), a + (R() - .5f), .5f + .5f * R(), 1.1f, _far ? .30f : .20f, _far ? .12f : .085f, C(.72f + .5f * R(), .98f + .25f * R(), .60f, true), 2, .15f, .5f); } if (!_far) for (int i = 0; i < 4; i++) { var (s, c) = MathF.SinCos(i * 1.7f); Ear(new(c * .16f, .52f + .05f * i, s * .16f), Vector3.Down, .13f, .035f, C(.045f, .022f, .06f, false), 6); }
                break;
            }
            case 16: // 龙舌兰：一圈肥厚的尖叶
            {
                int n = _far ? 9 : 20; for (int i = 0; i < n; i++) { float t = (float)i / n; Leaf(new(0, .02f + .10f * t, 0), i * gold, .25f + 1.15f * t, -.15f + .35f * R(), .95f - .10f * t, .066f, C(.80f + .15f * R(), 1.0f, 1.25f, true), 4, .55f, .3f); } break;
            }
            default: // 土豆、豆子：贴地一蓬小叶
            {
                bool bean = kind == 17; int n = _far ? 12 : 34; for (int i = 0; i < n; i++) { float t = (i + .5f) / n, a = i * gold, r = 1.0f * MathF.Sqrt(1 - t * .85f); var (s, c) = MathF.SinCos(a); float y = .12f + .80f * t * (.8f + .25f * R()); Leaf(new(c * r * .55f, y * .85f, s * r * .55f), a + (R() - .5f), .55f + .4f * R(), 1.1f, _far ? .72f : .50f, (_far ? .22f : .155f) * (bean ? 1.15f : 1), C(.75f + .35f * R(), .95f + .25f * R(), .65f, true), 2, .2f, .45f); } if (!_far) for (int i = 0; i < 5; i++) { var (s, c) = MathF.SinCos(i * 1.257f); Stalk(Vector3.Zero, new(c * .32f, .62f, s * .32f), .018f, .010f, C(.09f, .11f, .035f, false), 3); }
                if (!bean && !_far) for (int i = 0; i < 4; i++) { float a = i * gold + 1; var (s, c) = MathF.SinCos(a); Leaf(new(c * .18f, .97f, s * .18f), a, .9f, .3f, .07f, .035f, C(4, 3.6f, 3.9f, true), 1, 0, .5f); } break;
            }
        }
    }
}
