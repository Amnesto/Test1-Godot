using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Godot;

namespace Era.View;

public sealed partial class HousePart
{
    const long SurfFmt = 1 | 8 | 64 | 128 | 256 | 4096 | (0L << 13) | (5L << 16) | (1L << 19) | 536870912L | 34359738368L; // 位置(16 位量化) 颜色 自定义0(字节) 1(两个浮点) 2(带符号字节) 索引
    const int AttSize = 20;

    // 直接交给显卡的三段数据：位置 8 字节，属性 20 字节（颜色 4、层号等 4、贴图坐标 8、法线 4），索引 2 或 4 字节
    static void Surf(Rid mesh, Vector3 lo, Vector3 ext, byte[] vb, byte[] ab, byte[] ib, int nv, int ni) => RenderingServer.MeshAddSurface(mesh, new Godot.Collections.Dictionary { ["primitive"] = (int)RenderingServer.PrimitiveType.Triangles, ["format"] = SurfFmt, ["vertex_data"] = vb, ["vertex_count"] = nv, ["attribute_data"] = ab, ["index_data"] = ib, ["index_count"] = ni, ["aabb"] = new Aabb(lo, ext) });

    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Att { public uint C; public byte L, R, I0, I1; public float U, V; public sbyte Nx, Ny, Nz, Tag; }

    [StructLayout(LayoutKind.Sequential)]
    struct Vtx { public Vector3 P, N; public Vector2 U; public uint C; public ushort Id; public byte L, R; public sbyte Tag; } // C 开方存的颜色和遮蔽；L 层号，加 32 会积雪

    static uint Pk(Vector3 c, float ao = 1) { static uint B(float v) => (uint)Math.Clamp((int)(MathF.Sqrt(MathF.Max(0, v)) * 255 + .5f), 0, 255); return B(c.X) | B(c.Y) << 8 | B(c.Z) << 16 | (uint)Math.Clamp((int)(ao * 255 + .5f), 0, 255) << 24; }
    static Vector3 Un(uint c) { float r = (c & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c >> 16 & 255) / 255f; return new Vector3(r * r, g * g, b * b); }
    static Vector3 V3(float x, float y, float z) => new(x, y, z);
    static float H2(float i, float j, float s = 0) { float x = MathF.Sin(i * 127.1f + j * 311.7f + s * 74.7f) * 43758.547f; return x - MathF.Floor(x); }

    // 随手搭网格用的：点按 CCW 给，送显卡时翻成 Godot 要的顺时针
    sealed class Geo
    {
        public readonly List<Vtx> V = []; public readonly List<int> I = []; public Vector3 O; public Basis B = Basis.Identity; public ushort Id = 65535; public byte Snow = 32; public bool Raw; public Vector3 Uo; readonly Skin _s; /* Raw：层号里直接存材质号，给 Town.Put 用；Uo：贴图坐标的起点，相邻两件接得上 */ public Geo(Skin s) { _s = s; }
        public bool Empty => I.Count == 0; public int Tris => I.Count / 3;
        public void At(Vector3 o, float yaw) { O = o; var (s, c) = MathF.SinCos(yaw); B = new Basis(V3(c, 0, -s), Vector3.Up, V3(s, 0, c)); }

        // 层号：贴图名或特殊料
        public byte Lay(string k) { if (!Raw) return Std(k); int q = Skin.K(k ?? ""); return q >= 0 ? (byte)q : k == "iron" ? (byte)23 : (byte)Skin.None; }
        byte Std(string k) => k switch { null or "" => Skin.None, "sack" => 22, "iron" => 23, "wattle" => 24, "hole" => 25, _ => _s.Layer[Skin.K(k)] };
        [MethodImpl(MethodImplOptions.AggressiveInlining)] public int Add(Vector3 p, Vector3 n, Vector2 u, uint c, byte lay, byte rough = 235) { V.Add(new Vtx { P = O + B * p, N = B * n, U = u, C = c, L = (byte)(lay | Snow), R = rough, Id = Id }); return V.Count - 1; }
        public void Tri(int a, int b, int c) { I.Add(a); I.Add(b); I.Add(c); }

        // 平面多边形，贴图坐标按米数平铺。ao 逐点给，不给就是 1
        public void Face(string k, ReadOnlySpan<Vector3> p, Vector3 col, ReadOnlySpan<float> ao = default, float sc = 0, byte rough = 235, bool turn = false)
        {
            var n = Vector3.Zero; for (int i = 2; i < p.Length; i++) n += (p[i - 1] - p[0]).Cross(p[i] - p[0]); if (n.LengthSquared() < 1e-12f) return; n = n.Normalized(); var t = MathF.Abs(n.Y) > .9f ? Vector3.Right : V3(n.Z, 0, -n.X).Normalized(); var b = n.Cross(t); if (turn) (t, b) = (b, -t);
            byte l = Lay(k); int ki = Skin.K(k ?? ""); float s = 1 / (sc > 0 ? sc : ki >= 0 ? Skin.Sc[ki] : 1); int o = V.Count; for (int i = 0; i < p.Length; i++) Add(p[i], n, new Vector2((p[i] + Uo).Dot(t) * s, -(p[i] + Uo).Dot(b) * s), Pk(col, ao.Length > i ? ao[i] : 1), l, rough); for (int i = 2; i < p.Length; i++) Tri(o, o + i - 1, o + i);
        }
        // 箱子：底面中心在 (x,y,z)。bot 为真时底面也画
        public void Box(string k, float x, float y, float z, float w, float h, float d, Vector3 col, float ao = 1, bool bot = false, float sc = 0, byte rough = 235, bool top = true)
        {
            float a = x - w / 2, b = x + w / 2, c = z - d / 2, e = z + d / 2, f = y + h; Span<float> A = [ao * .8f, ao * .8f, ao, ao]; bool v = h > MathF.Max(w, d) * 1.6f; Span<float> one = [ao, ao, ao, ao];
            Face(k, [V3(a, y, e), V3(b, y, e), V3(b, f, e), V3(a, f, e)], col, A, sc, rough, v); Face(k, [V3(b, y, c), V3(a, y, c), V3(a, f, c), V3(b, f, c)], col, A, sc, rough, v); Face(k, [V3(b, y, e), V3(b, y, c), V3(b, f, c), V3(b, f, e)], col, A, sc, rough, v); Face(k, [V3(a, y, c), V3(a, y, e), V3(a, f, e), V3(a, f, c)], col, A, sc, rough, v);
            if (top) Face(k, [V3(a, f, e), V3(b, f, e), V3(b, f, c), V3(a, f, c)], col, one, sc, rough, d > w); if (bot) Face(k, [V3(a, y, c), V3(b, y, c), V3(b, y, e), V3(a, y, e)], col * .7f, one, sc, rough, d > w);
        }
        // 两点之间的方料，宽 w 高 h；木纹顺着长向
        public void Beam(string k, Vector3 p, Vector3 q, float w, float h, Vector3 col, float ao = 1, bool caps = true)
        {
            var d = q - p; float l = d.Length(); if (l < 1e-4f) return; var f = d / l; var r = (MathF.Abs(f.Y) > .95f ? f.Cross(Vector3.Back) : V3(f.Z, 0, -f.X)).Normalized(); var u = f.Cross(r); byte ly = Lay(k); int ki = Skin.K(k ?? ""); float s = 1 / (ki >= 0 ? Skin.Sc[ki] : 1); uint c = Pk(col, ao), ce = Pk(col * 1.25f, ao); float off = (p.X * 3.1f + p.Z * 7.7f + p.Y * 1.3f) % 1;
            Span<Vector2> S = [new(1, -1), new(1, 1), new(-1, 1), new(-1, -1)];
            for (int i = 0; i < 4; i++) { var a = S[i]; var b = S[(i + 1) & 3]; var A = r * (a.X * w / 2) + u * (a.Y * h / 2); var B_ = r * (b.X * w / 2) + u * (b.Y * h / 2); var n = (r * (a.X + b.X) + u * (a.Y + b.Y)).Normalized(); float wd = (A - B_).Length() * s; int o = Add(p + A, n, new Vector2(off, 0), c, ly); Add(p + B_, n, new Vector2(off + wd, 0), c, ly); Add(q + B_, n, new Vector2(off + wd, l * s), c, ly); Add(q + A, n, new Vector2(off, l * s), c, ly); Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3); }
            if (!caps) return; for (int e = 0; e < 2; e++) { var m = e == 0 ? p : q; var n = e == 0 ? -f : f; int o = V.Count; for (int i = 0; i < 4; i++) { var a = S[e == 0 ? 3 - i : i]; Add(m + r * (a.X * w / 2) + u * (a.Y * h / 2), n, new Vector2(a.X * w * s, a.Y * h * s), ce, ly); } Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3); }
        }

        // 压成显卡格式。返回网格；空的返回默认值
        public Rid Mesh(out Aabb box) => Mesh(V, I, out box);
        public static Rid Mesh(List<Vtx> V, List<int> I, out Aabb box)
        {
            box = default; if (I.Count == 0) return default; int nv = V.Count, ni = I.Count; var vs = CollectionsMarshal.AsSpan(V); Vector3 lo = vs[0].P, hi = lo; foreach (ref var v in vs) { lo = lo.Min(v.P); hi = hi.Max(v.P); }
            var e = (hi - lo).Max(V3(.01f, .01f, .01f)); box = new Aabb(lo, e); var vb = new byte[nv * 8]; var ab = new byte[nv * AttSize]; var P = MemoryMarshal.Cast<byte, ushort>(vb.AsSpan()); var A = MemoryMarshal.Cast<byte, Att>(ab.AsSpan()); var k = V3(65535 / e.X, 65535 / e.Y, 65535 / e.Z);
            for (int i = 0; i < nv; i++) { ref var v = ref vs[i]; var q = (v.P - lo) * k; P[i * 4] = (ushort)(q.X + .5f); P[i * 4 + 1] = (ushort)(q.Y + .5f); P[i * 4 + 2] = (ushort)(q.Z + .5f); A[i] = new Att { C = v.C, L = v.L, R = v.R, I0 = (byte)v.Id, I1 = (byte)(v.Id >> 8), U = v.U.X, V = v.U.Y, Nx = Sn(v.N.X), Ny = Sn(v.N.Y), Nz = Sn(v.N.Z), Tag = v.Tag }; }
            var ib = Idx(CollectionsMarshal.AsSpan(I), nv); var m = RenderingServer.MeshCreate(); Surf(m, lo, e, vb, ab, ib, nv, ni); return m;
        }
        public Rid Mesh() => Mesh(out _);
        public void Clear() { V.Clear(); I.Clear(); }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] static sbyte Sn(float v) => (sbyte)Math.Clamp((int)MathF.Round(v * 127), -127, 127);
    // 一块不规则的石头、碎砖：八个角各自歪一点
    static void Lumpy(Geo g, Vector3 p, float s, float yaw, float tilt, Vector3 col, byte ly, int id, Span<Vector3> q)
    {
        var b = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, tilt); for (int i = 0; i < 8; i++) q[i] = p + b * V3(((i & 1) != 0 ? 1 : -1) * s * (.55f + .6f * H2(id, i, 1)), ((i & 2) != 0 ? 1 : -1) * s * (.40f + .45f * H2(id, i, 2)), ((i & 4) != 0 ? 1 : -1) * s * (.5f + .55f * H2(id, i, 3))); uint c = Pk(col, 1), cd = Pk(col, .72f);
        void F4(Span<Vector3> q, int a, int b, int c0, int d) { var n = (q[b] - q[a]).Cross(q[d] - q[a]).Normalized(); int o = g.V.Count; float u = id * .37f % 1; g.Add(q[a], n, new Vector2(u, 0), a < 2 || a is 4 or 5 ? cd : c, ly); g.Add(q[b], n, new Vector2(u + s * .6f, 0), b < 2 || b is 4 or 5 ? cd : c, ly); g.Add(q[c0], n, new Vector2(u + s * .6f, s * .6f), c, ly); g.Add(q[d], n, new Vector2(u, s * .6f), c, ly); g.Tri(o, o + 1, o + 2); g.Tri(o, o + 2, o + 3); }
        F4(q, 4, 5, 7, 6); F4(q, 1, 0, 2, 3); F4(q, 5, 1, 3, 7); F4(q, 0, 4, 6, 2); F4(q, 6, 7, 3, 2);
    }
    // 六万五千个顶点以内用 16 位索引（Godot 按顶点数自己认）；顺手把正面翻成顺时针
    static byte[] Idx(ReadOnlySpan<int> I, int nv)
    {
        if (nv <= 65536) { var b = new byte[I.Length * 2]; var o = MemoryMarshal.Cast<byte, ushort>(b.AsSpan()); for (int i = 0; i < I.Length; i += 3) { o[i] = (ushort)I[i]; o[i + 1] = (ushort)I[i + 2]; o[i + 2] = (ushort)I[i + 1]; } return b; }
        else { var b = new byte[I.Length * 4]; var o = MemoryMarshal.Cast<byte, int>(b.AsSpan()); for (int i = 0; i < I.Length; i += 3) { o[i] = I[i]; o[i + 1] = I[i + 2]; o[i + 2] = I[i + 1]; } return b; }
    }
}
