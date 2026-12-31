using System;
using System.Collections.Generic;
using Godot;

namespace Era.View.Sea;

// 泥瓦匠：盖房子、炮台、码头用的几样积木，全拼进一张网格。坐标系 F：脚下的点、朝向，局部 x 往右 y 往上 z 往前
public sealed class Mason
{
    // 材料的次序和 SeaCoast.HomeTex 一致
    public const int Plaster = 0, Brick = 1, Adobe = 2, Ashlar = 3, Rubble = 4, Plank = 5, Tile = 6, Slate = 7, Thatch = 8, Plain = 9;
    // 墙上开什么：0 没有 1 小洞口 2 欧式窗 3 东亚的格子门窗 4 仓库的高窗；5 灯 6 浮在水上的
    public readonly List<Vector3> P = [], N = []; public readonly List<Vector2> U = [], K = []; public readonly List<Color> C = []; public readonly List<int> I = [];
    public readonly record struct F(Vector3 O, float Yaw) { public Vector3 At(float x, float y, float z) { var (s, c) = MathF.SinCos(Yaw); return new(O.X + x * c + z * s, O.Y + y, O.Z - x * s + z * c); } public F Shift(float x, float y, float z, float turn = 0) => new(At(x, y, z), Yaw + turn); }
    public struct M { public int Mat, Kind; public Vector3 Tint; public float Seed; public M(int mat, Vector3 tint, float seed, int kind = 0) { Mat = mat; Tint = tint; Seed = seed; Kind = kind; } public readonly M Of(float k) => new(Mat, Tint * k, Seed, Kind); public readonly M Bare => new(Mat, Tint, Seed, Kind == 6 ? 6 : 0); }

    // 四角按逆时针（从外面看）；u v 米数
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, in M m, float u0, float u1, float v0, float v1) { var n = (b - a).Cross(d - a); if (n.LengthSquared() < 1e-9f) n = (c - b).Cross(d - b); Quad(a, b, c, d, n, n, m, new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1)); }
    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n0, Vector3 n1, in M m, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int o = P.Count; P.Add(a); P.Add(b); P.Add(c); P.Add(d); n0 = n0.Normalized(); n1 = n1.Normalized(); N.Add(n0); N.Add(n1); N.Add(n1); N.Add(n0); U.Add(ua); U.Add(ub); U.Add(uc); U.Add(ud); var q = new Color(m.Tint.X, m.Tint.Y, m.Tint.Z); var k = new Vector2(m.Kind + m.Mat * 16, m.Seed); for (int i = 0; i < 4; i++) { C.Add(q); K.Add(k); }
        I.Add(o); I.Add(o + 2); I.Add(o + 1); I.Add(o); I.Add(o + 3); I.Add(o + 2);
    }
    public void Tri(Vector3 a, Vector3 b, Vector3 c, in M m, Vector2 ua, Vector2 ub, Vector2 uc) { var n = (b - a).Cross(c - a).Normalized(); int o = P.Count; P.Add(a); P.Add(b); P.Add(c); U.Add(ua); U.Add(ub); U.Add(uc); var q = new Color(m.Tint.X, m.Tint.Y, m.Tint.Z); for (int i = 0; i < 3; i++) { N.Add(n); C.Add(q); K.Add(new(m.Kind + m.Mat * 16, m.Seed)); } I.Add(o); I.Add(o + 2); I.Add(o + 1); }

    // 方块，上口可以收（t 每边缩进几米）。没有底
    public void Box(in F f, float x0, float x1, float y0, float y1, float z0, float z1, in M w, in M top, float t = 0, bool lid = true)
    {
        Vector3 a = f.At(x0, y0, z1), b = f.At(x1, y0, z1), c = f.At(x1, y0, z0), d = f.At(x0, y0, z0), e = f.At(x0 + t, y1, z1 - t), g = f.At(x1 - t, y1, z1 - t), h = f.At(x1 - t, y1, z0 + t), i = f.At(x0 + t, y1, z0 + t); float X = x1 - x0, Z = z1 - z0;
        Quad(a, b, g, e, w, 0, X, y0, y1); Quad(b, c, h, g, w, 50, 50 + Z, y0, y1); Quad(c, d, i, h, w, 100, 100 + X, y0, y1); Quad(d, a, e, i, w, 150, 150 + Z, y0, y1); if (lid) Quad(e, g, h, i, top.Bare, 0, X, 0, Z);
    }
    // 人字顶的房子：脊沿 x。ov 出檐
    public void Gable(in F f, float w, float l, float h, float rh, float ov, in M wall, in M roof, float below = 1.5f)
    {
        float x = w / 2, z = l / 2; Vector3 a = f.At(-x, -below, z), b = f.At(x, -below, z), c = f.At(x, -below, -z), d = f.At(-x, -below, -z), e = f.At(-x, h, z), g = f.At(x, h, z), k = f.At(x, h, -z), i = f.At(-x, h, -z), r0 = f.At(-x, h + rh, 0), r1 = f.At(x, h + rh, 0);
        Quad(a, b, g, e, wall, 0, w, -below, h); Quad(b, c, k, g, wall, 50, 50 + l, -below, h); Quad(c, d, i, k, wall, 100, 100 + w, -below, h); Quad(d, a, e, i, wall, 150, 150 + l, -below, h); Tri(g, k, r1, wall.Bare, new(0, h), new(l, h), new(z, h + rh)); Tri(i, e, r0, wall.Bare, new(0, h), new(l, h), new(z, h + rh));
        float s = rh / z, ey = h - ov * s, sl = MathF.Sqrt((z + ov) * (z + ov) + (rh + ov * s) * (rh + ov * s)), xo = x + ov * .7f; Vector3 p0 = f.At(-xo, ey, z + ov), p1 = f.At(xo, ey, z + ov), q0 = f.At(-xo, h + rh, 0), q1 = f.At(xo, h + rh, 0), s0 = f.At(-xo, ey, -z - ov), s1 = f.At(xo, ey, -z - ov); Quad(p0, p1, q1, q0, roof, 0, 2 * xo, 0, sl); Quad(s1, s0, q0, q1, roof, 0, 2 * xo, 0, sl);
        float th = .16f; Quad(f.At(-xo, ey - th, z + ov), f.At(xo, ey - th, z + ov), p1, p0, roof.Of(.6f), 0, 2 * xo, 0, th); Quad(f.At(xo, ey - th, -z - ov), f.At(-xo, ey - th, -z - ov), s0, s1, roof.Of(.6f), 0, 2 * xo, 0, th); // 檐口的厚
        Quad(f.At(xo, ey - th, z + ov), f.At(xo, h + rh - th, 0), q1, p1, roof.Of(.6f), 0, sl, 0, th); Quad(f.At(xo, h + rh - th, 0), f.At(xo, ey - th, -z - ov), s1, q1, roof.Of(.6f), 0, sl, 0, th); Quad(f.At(-xo, h + rh - th, 0), f.At(-xo, ey - th, z + ov), p0, q0, roof.Of(.6f), 0, sl, 0, th); Quad(f.At(-xo, ey - th, -z - ov), f.At(-xo, h + rh - th, 0), q0, s0, roof.Of(.6f), 0, sl, 0, th);
        Quad(p1, p0, f.At(-xo, h, 0), f.At(xo, h, 0), roof.Of(.35f), 0, 1, 0, 1); Quad(s0, s1, f.At(xo, h, 0), f.At(-xo, h, 0), roof.Of(.35f), 0, 1, 0, 1); // 檐底
    }
    // 四坡顶；k 上半截多陡（东亚的顶上陡下缓，檐角翘起 up 米）
    public void Hip(in F f, float w, float l, float h, float rh, float ov, in M wall, in M roof, float k = 1, float up = 0, float below = 1.5f, bool walls = true)
    {
        float x = w / 2, z = l / 2; if (walls) Box(f, -x, x, -below, h, -z, z, wall, wall, 0, false); float X = x + ov, Z = z + ov, rx = MathF.Max(0, x - z * .55f), mx = Mathf.Lerp(X, rx, .55f), mz = Z * .45f, my = h + rh * (1 - .45f * k), ey = h - ov * .25f; var mo = roof; var ff = f;
        void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e, Vector3 g, float len) { Quad(a, b, c, d, mo, 0, len, 0, 3); if (e.IsEqualApprox(g)) Tri(d, c, e, mo, new(0, 3), new(len, 3), new(len / 2, 6)); else Quad(d, c, g, e, mo, 0, len, 3, 6); Quad(ff.At(0, 0, 0) + (a - ff.O) - Vector3.Up * .2f, ff.At(0, 0, 0) + (b - ff.O) - Vector3.Up * .2f, b, a, mo.Of(.55f), 0, len, 0, .2f); }
        Vector3 A = f.At(-X, ey + up, Z), B = f.At(X, ey + up, Z), Cc = f.At(X, ey + up, -Z), D = f.At(-X, ey + up, -Z), a1 = f.At(-mx, my, mz), b1 = f.At(mx, my, mz), c1 = f.At(mx, my, -mz), d1 = f.At(-mx, my, -mz), r0 = f.At(-rx, h + rh, 0), r1 = f.At(rx, h + rh, 0);
        Side(A, B, b1, a1, r0, r1, 2 * X); Side(B, Cc, c1, b1, r1, r1, 2 * Z); Side(Cc, D, d1, c1, r1, r0, 2 * X); Side(D, A, a1, d1, r0, r0, 2 * Z); Quad(B, A, D, Cc, mo.Of(.35f), 0, 1, 0, 1);
    }
    // 圆柱、圆台、圆顶、锥
    public void Drum(in F f, float r0, float r1, float y0, float y1, int seg, in M w, bool lid = true, float x = 0, float z = 0)
    {
        for (int i = 0; i < seg; i++) { var (s0, c0) = MathF.SinCos(i * MathF.Tau / seg); var (s1, c1) = MathF.SinCos((i + 1) * MathF.Tau / seg); var fr = f; Vector3 q(float s, float c, float r, float y) => fr.At(x + s * r, y, z + c * r); Vector3 nn(float s, float c) => fr.At(s, 0, c) - fr.O; float u0 = i * MathF.Tau / seg * r0, u1 = (i + 1) * MathF.Tau / seg * r0; if (r1 > .01f) Quad(q(s0, c0, r0, y0), q(s1, c1, r0, y0), q(s1, c1, r1, y1), q(s0, c0, r1, y1), nn(s0, c0) + Vector3.Up * (r0 - r1) / (y1 - y0), nn(s1, c1) + Vector3.Up * (r0 - r1) / (y1 - y0), w, new(u0, y0), new(u1, y0), new(u1, y1), new(u0, y1)); else Tri(q(s0, c0, r0, y0), q(s1, c1, r0, y0), q(0, 0, 0, y1), w, new(u0, 0), new(u1, 0), new((u0 + u1) / 2, y1 - y0)); if (lid && r1 > .01f) Tri(q(s0, c0, r1, y1), q(s1, c1, r1, y1), q(0, 0, 0, y1), w.Bare, new(s0 * r1, c0 * r1), new(s1 * r1, c1 * r1), Vector2.Zero); }
    }
    public void Dome(in F f, float r, float y, float k, int seg, in M w, float x = 0, float z = 0) { const int R = 5; for (int j = 0; j < R; j++) { var (s0, c0) = MathF.SinCos(j * MathF.PI / 2 / R); var (s1, c1) = MathF.SinCos((j + 1) * MathF.PI / 2 / R); Drum(f, r * c0, j == R - 1 ? 0 : r * c1, y + r * k * s0, y + r * k * s1, seg, w.Bare, false, x, z); } }
    // 两点之间的一根梁，粗 r
    public void Beam(Vector3 a, Vector3 b, float r, in M m) { var d = b - a; float l = d.Length(); if (l < .01f) return; d /= l; var s = MathF.Abs(d.Y) > .95f ? Vector3.Right : d.Cross(Vector3.Up).Normalized(); var t = s.Cross(d); s *= r; t *= r; Vector3 a0 = a + s + t, a1 = a - s + t, a2 = a - s - t, a3 = a + s - t; d *= l; Quad(a1, a0, a0 + d, a1 + d, m, 0, r * 2, 0, l); Quad(a0, a3, a3 + d, a0 + d, m, 0, r * 2, 0, l); Quad(a3, a2, a2 + d, a3 + d, m, 0, r * 2, 0, l); Quad(a2, a1, a1 + d, a2 + d, m, 0, r * 2, 0, l); }
    // 城垛：沿着一段墙顶
    public void Merlon(in F f, float x0, float x1, float y, float z, float th, in M m) { int n = Math.Max(1, (int)((x1 - x0) / 2.6f)); float s = (x1 - x0) / n; for (int i = 0; i < n; i++) Box(f, x0 + i * s + s * .2f, x0 + i * s + s * .8f, y, y + 1.1f, z - th, z + th, m.Bare, m.Bare); }

    public Aabb Bound() { if (P.Count == 0) return default; Vector3 a = P[0], b = a; foreach (var p in P) { a = a.Min(p); b = b.Max(p); } return new Aabb(a, b - a); }
    public Godot.Collections.Array Pack() { var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = P.ToArray(); a[(int)Mesh.ArrayType.Normal] = N.ToArray(); a[(int)Mesh.ArrayType.TexUV] = U.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = K.ToArray(); a[(int)Mesh.ArrayType.Color] = C.ToArray(); a[(int)Mesh.ArrayType.Index] = I.ToArray(); return a; }
}
