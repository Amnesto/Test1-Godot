using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 3×4 矩阵，按行存，排法和 MultiMesh 的实例、骨头贴图一样
[StructLayout(LayoutKind.Sequential)]
public struct M34
{
    public float Xx, Yx, Zx, Ox, Xy, Yy, Zy, Oy, Xz, Yz, Zz, Oz;
    public static readonly M34 Id = new() { Xx = 1, Yy = 1, Zz = 1 };
    public static M34 At(float x, float y, float z) => new() { Xx = 1, Yy = 1, Zz = 1, Ox = x, Oy = y, Oz = z };
    // 位置 + 航向、俯仰（抬头为正）、侧倾（左边抬起为正）
    public static M34 Pose(float x, float y, float z, float h, float p = 0, float r = 0)
    {
        var (sy, cy) = MathF.SinCos(h); var (sx, cx) = MathF.SinCos(-p); var (sz, cz) = MathF.SinCos(r);
        return new M34 { Xx = cy * cz + sy * sx * sz, Yx = -cy * sz + sy * sx * cz, Zx = sy * cx, Ox = x, Xy = cx * sz, Yy = cx * cz, Zy = -sx, Oy = y, Xz = -sy * cz + cy * sx * sz, Yz = sy * sz + cy * sx * cz, Zz = cy * cx, Oz = z };
    }
    public static M34 From(JsonElement e) { var o = new M34(); var f = MemoryMarshal.CreateSpan(ref o.Xx, 12); int i = 0; foreach (var v in e.EnumerateArray()) f[i++] = v.GetSingle(); return o; }
    public static M34 operator *(in M34 a, in M34 b) => new()
    {
        Xx = a.Xx * b.Xx + a.Yx * b.Xy + a.Zx * b.Xz, Yx = a.Xx * b.Yx + a.Yx * b.Yy + a.Zx * b.Yz, Zx = a.Xx * b.Zx + a.Yx * b.Zy + a.Zx * b.Zz, Ox = a.Xx * b.Ox + a.Yx * b.Oy + a.Zx * b.Oz + a.Ox,
        Xy = a.Xy * b.Xx + a.Yy * b.Xy + a.Zy * b.Xz, Yy = a.Xy * b.Yx + a.Yy * b.Yy + a.Zy * b.Yz, Zy = a.Xy * b.Zx + a.Yy * b.Zy + a.Zy * b.Zz, Oy = a.Xy * b.Ox + a.Yy * b.Oy + a.Zy * b.Oz + a.Oy,
        Xz = a.Xz * b.Xx + a.Yz * b.Xy + a.Zz * b.Xz, Yz = a.Xz * b.Yx + a.Yz * b.Yy + a.Zz * b.Yz, Zz = a.Xz * b.Zx + a.Yz * b.Zy + a.Zz * b.Zz, Oz = a.Xz * b.Ox + a.Yz * b.Oy + a.Zz * b.Oz + a.Oz
    };
    public readonly Vector3 Pt(float x, float y, float z) => new(Xx * x + Yx * y + Zx * z + Ox, Xy * x + Yy * y + Zy * z + Oy, Xz * x + Yz * y + Zz * z + Oz);
    public readonly Vector3 Pt(Vector3 p) => Pt(p.X, p.Y, p.Z);
    public readonly Vector3 Vec(Vector3 v) => new(Xx * v.X + Yx * v.Y + Zx * v.Z, Xy * v.X + Yy * v.Y + Zy * v.Z, Xz * v.X + Yz * v.Y + Zz * v.Z);
    public readonly Vector3 O => new(Ox, Oy, Oz);
    public readonly Vector3 Fwd => new(Zx, Zy, Zz);
    // 只有转动和平移时的逆
    public readonly M34 Inv() => new() { Xx = Xx, Yx = Xy, Zx = Xz, Ox = -(Xx * Ox + Xy * Oy + Xz * Oz), Xy = Yx, Yy = Yy, Zy = Yz, Oy = -(Yx * Ox + Yy * Oy + Yz * Oz), Xz = Zx, Yz = Zy, Zz = Zz, Oz = -(Zx * Ox + Zy * Oy + Zz * Oz) };
    public readonly M34 Scaled(float s) { var o = this; o.Xx *= s; o.Yx *= s; o.Zx *= s; o.Xy *= s; o.Yy *= s; o.Zy *= s; o.Xz *= s; o.Yz *= s; o.Zz *= s; return o; }
    public readonly float Yaw => MathF.Atan2(Zx, Zz);
}

// 一个顶点：位置、法线、颜色（开方）加材质号、板面坐标、贴花、骨头号 + 迷彩标记 + 泥
public struct RV { public Vector3 P, N; public uint C; public ulong U, D; public uint B; }

// 骨头管什么
public enum Bone : byte { Hull, TrackL, TrackR, BrokenL, BrokenR, Axle, Tur, Gun, Tyre, Base, Closed, Bog, Top, Tube, Wheel, Body, WingL, WingR, Tail, Prop, Rotor, Ramp, ClamL, ClamR, Gear }
public struct RBone { public Bone K; public sbyte Side, On; public byte I; public M34 Rest, Loc; public float R; } // I 第几件（炮塔、武器、旋翼）；On 装在第几座炮塔上，−1 车身；Loc 相对炮塔；R 轮子半径

// 一种模型在显卡上的全部东西。骨头矩阵每帧算好放进骨头贴图，一台机器只占一个实例
public sealed class RigModel
{
    public const int NL = 5; public string Key; public RBone[] Bones; public readonly Rid[] Mesh = new Rid[NL], Blend = new Rid[NL]; public readonly int[] Tris = new int[NL]; public Rid MatNear, MatFar, MatBlend; public float R = 4, Step = .15f, PlateSign = -1, Foot; public Vector3 Lo, Hi; public bool Cloth; public byte Blades = 2;
    public JsonElement Json, V2; public Vector3[] Solid, Lo2, Hi2; public byte[] SolidB; public float TurR = .9f, TurH = .7f;                  // Foot：履带、车轮最低点在车体原点上面多高。Solid：中档网格的三角形（各骨头自己的坐标），给弹孔找落点用
    internal readonly RigMesh.Soup[] Cpu = new RigMesh.Soup[NL]; internal JsonElement Camo;
    public int Find(Bone k, int side = 0, int i = 0) { for (int q = 0; q < Bones.Length; q++) if (Bones[q].K == k && (side == 0 || Bones[q].Side == side) && Bones[q].I == i) return q; return -1; }
    public void Free() { for (int i = 0; i < NL; i++) { if (Mesh[i].IsValid) RenderingServer.FreeRid(Mesh[i]); if (Blend[i].IsValid) RenderingServer.FreeRid(Blend[i]); Mesh[i] = Blend[i] = default; } foreach (var m in new[] { MatNear, MatFar, MatBlend }) if (m.IsValid) RenderingServer.FreeRid(m); MatNear = MatFar = MatBlend = default; }
}

// 从数据包拼出模型：近两档直接用包里的，远三档在这里简化（一辆车几十毫秒，后台线程做）
public static class RigMesh
{
    public sealed class Soup { public readonly List<RV> V = []; public readonly List<int> I = []; public int Tris => I.Count / 3; }

    public static uint Rgbm(byte[] b, int i) => (uint)(b[i] | b[i + 1] << 8 | b[i + 2] << 16 | b[i + 3] << 24);
    public static int Mat(uint c) => (int)(c >> 24);
    public static float H(ulong u, int k) => (float)BitConverter.UInt16BitsToHalf((ushort)(u >> (k * 16)));

    // 网格 → 三角汤。包里正反面不一定一致：按法线把每个三角形摆正，再换成 Godot 的顺时针
    public static Soup Read(RMesh m)
    {
        var s = new Soup(); for (int i = 0; i < m.Verts; i++)
        {
            m.Pos(i, out float x, out float y, out float z); var (nx, ny, nz) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); ulong U = 0, D = 0; for (int k = 0; k < 4; k++) { U |= (ulong)m.X[i * 8 + k] << (k * 16); D |= (ulong)m.X[i * 8 + 4 + k] << (k * 16); }
            s.V.Add(new RV { P = new Vector3(x, y, z), N = new Vector3(nx, ny, nz), C = Rgbm(m.B, i * 4), U = U, D = D });
        }
        for (int i = 0; i < m.I.Length; i += 3) Tri(s, m.I[i], m.I[i + 1], m.I[i + 2]); return s;
    }
    static void Tri(Soup s, int a, int b, int c) { var V = CollectionsMarshal.AsSpan(s.V); var n = (V[b].P - V[a].P).Cross(V[c].P - V[a].P); if (n.LengthSquared() < 1e-16f) return; s.I.Add(a); if (n.Dot(V[a].N + V[b].N + V[c].N) >= 0) { s.I.Add(c); s.I.Add(b); } else { s.I.Add(b); s.I.Add(c); } }

    // 把一件接到总网格上。pick 给出每个三角形跟哪根骨头（返回 −1 不要）；camo 是这件的迷彩底色
    public static void Append(Soup to, Soup s, Func<Vector3, int> pick, Color? camo, byte mud)
    {
        var map = new Dictionary<long, int>(s.V.Count); var S = CollectionsMarshal.AsSpan(s.V); for (int t = 0; t < s.I.Count; t += 3)
        {
            int a = s.I[t], b = s.I[t + 1], c = s.I[t + 2]; int bo = pick((S[a].P + S[b].P + S[c].P) / 3); if (bo < 0) continue; for (int k = 0; k < 3; k++) { int v = s.I[t + k]; long key = (long)v << 8 | (uint)bo; if (!map.TryGetValue(key, out int o)) { var q = S[v]; o = to.V.Count; map[key] = o; q.B = (uint)bo | (camo is { } cc && Same(q.C, cc) ? 0xff00u : 0) | (uint)mud << 16; to.V.Add(q); } to.I.Add(o); }
        }
    }
    static bool Same(uint c, Color a) { int m = Mat(c); if (m != 0 && m != 4 && m != 12) return false; float r = (c & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c >> 16 & 255) / 255f; r = r * r - a.R; g = g * g - a.G; b = b * b - a.B; return r * r + g * g + b * b < .015f * .015f; }

    // w = −9 只是说这块没有板缝；又带贴花的才是单独贴上去的字
    public static bool Loose(in RV v) => H(v.U, 2) < -8 && H(v.D, 3) > .5f && Mat(v.C) != 2; public static bool IsBlend(in RV v) => Mat(v.C) == 21 || Loose(v);

    // 单独贴的字是平板，机身一斜一圆就被吞掉大半（原版就缺字）：每块切成 36 片，顶点顺着法线挪到外皮上面 6 毫米
    public static void Stick(Soup s)
    {
        const int K = 6; const float far = .16f; var I = new List<int>(s.I.Count); var L = new List<int>(); for (int t = 0; t < s.I.Count; t += 3) if (Loose(s.V[s.I[t]])) L.Add(t); else { I.Add(s.I[t]); I.Add(s.I[t + 1]); I.Add(s.I[t + 2]); } if (L.Count == 0) return;
        int solid = I.Count; var near = new List<int>(); var ix = new int[(K + 1) * (K + 2) / 2]; foreach (int t in L)
        {
            var a = s.V[s.I[t]]; var b = s.V[s.I[t + 1]]; var c = s.V[s.I[t + 2]]; var n = a.N; uint bone = a.B & 255; var lo = a.P.Min(b.P).Min(c.P) - Vector3.One * far; var hi = a.P.Max(b.P).Max(c.P) + Vector3.One * far; near.Clear();
            for (int q = 0; q < solid; q += 3) { var A = s.V[I[q]]; if ((A.B & 255) != bone) continue; var B = s.V[I[q + 1]].P; var C = s.V[I[q + 2]].P; var l = A.P.Min(B).Min(C); var h = A.P.Max(B).Max(C); if (h.X < lo.X || h.Y < lo.Y || h.Z < lo.Z || l.X > hi.X || l.Y > hi.Y || l.Z > hi.Z || (B - A.P).Cross(C - A.P).Normalized().Dot(n) > -.35f || Mat(A.C) == 21) continue; near.Add(q); }
            ulong Mix(ulong x, ulong y, ulong z, float u, float v) { ulong o = 0; for (int k = 0; k < 4; k++) o |= (ulong)BitConverter.HalfToUInt16Bits((Half)(H(x, k) * (1 - u - v) + H(y, k) * u + H(z, k) * v)) << (k * 16); return o; }
            int m = 0; for (int i = 0; i <= K; i++) for (int j = 0; j <= K - i; j++)
                {
                    float u = i / (float)K, v = j / (float)K; var p = a.P * (1 - u - v) + b.P * u + c.P * v; float top = -9; foreach (int q in near) { var A = s.V[I[q]].P; var e1 = s.V[I[q + 1]].P - A; var e2 = s.V[I[q + 2]].P - A; var h = n.Cross(e2); float d = e1.Dot(h); if (MathF.Abs(d) < 1e-9f) continue; var w = p - A; float x = w.Dot(h) / d; if (x < -.001f || x > 1.001f) continue; var g = w.Cross(e1); float y = n.Dot(g) / d; if (y < -.001f || x + y > 1.001f) continue; float z = e2.Dot(g) / d; if (z > top && MathF.Abs(z) < far) top = z; }
                    ix[m++] = s.V.Count; s.V.Add(a with { P = top > -9 ? p + n * (top + .006f) : p, U = Mix(a.U, b.U, c.U, u, v), D = Mix(a.D, b.D, c.D, u, v) });
                }
            int At(int i, int j) => ix[i * (K + 1) - i * (i - 1) / 2 + j]; for (int i = 0; i < K; i++) for (int j = 0; j < K - i; j++) { I.Add(At(i, j)); I.Add(At(i + 1, j)); I.Add(At(i, j + 1)); if (j < K - i - 1) { I.Add(At(i + 1, j)); I.Add(At(i + 1, j + 1)); I.Add(At(i, j + 1)); } }
        }
        s.I.Clear(); s.I.AddRange(I);
    }

    // 上传。far 档把玻璃当深色实面，单独贴的字也不要了
    public static (Rid mesh, Rid blend, int tris) Upload(Soup s, bool far)
    {
        var a = new List<int>(s.I.Count); var b = new List<int>(); var V = CollectionsMarshal.AsSpan(s.V); for (int t = 0; t < s.I.Count; t += 3) { ref var v = ref V[s.I[t]]; bool bl = IsBlend(v); if (bl && far) { if (Mat(v.C) != 21) continue; bl = false; for (int k = 0; k < 3; k++) V[s.I[t + k]].C = 0x06262626; } var L = bl ? b : a; L.Add(s.I[t]); L.Add(s.I[t + 1]); L.Add(s.I[t + 2]); }
        return (Make(V, a), Make(V, b), a.Count / 3);
    }
    static Rid Make(Span<RV> V, List<int> I)
    {
        if (I.Count == 0) return default; var map = new int[V.Length]; Array.Fill(map, -1); int n = 0; var idx = new int[I.Count]; for (int i = 0; i < idx.Length; i++) { ref int m = ref map[I[i]]; if (m < 0) m = n++; idx[i] = m; }
        var P = new Vector3[n]; var N = new Vector3[n]; var c0 = new byte[n * 4]; var c1 = new byte[n * 8]; var c2 = new byte[n * 8]; var c3 = new byte[n * 4]; for (int i = 0; i < V.Length; i++) { int o = map[i]; if (o < 0) continue; ref var v = ref V[i]; P[o] = v.P; N[o] = v.N; BitConverter.TryWriteBytes(c0.AsSpan(o * 4), v.C); BitConverter.TryWriteBytes(c1.AsSpan(o * 8), v.U); BitConverter.TryWriteBytes(c2.AsSpan(o * 8), v.D); BitConverter.TryWriteBytes(c3.AsSpan(o * 4), v.B); }
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.Custom0] = c0; a[(int)Godot.Mesh.ArrayType.Custom1] = c1; a[(int)Godot.Mesh.ArrayType.Custom2] = c2; a[(int)Godot.Mesh.ArrayType.Custom3] = c3; a[(int)Godot.Mesh.ArrayType.Index] = idx;
        const long half = (long)RenderingServer.ArrayCustomFormat.RgbaHalf; long f = half << (int)RenderingServer.ArrayFormat.FormatCustom1Shift | half << (int)RenderingServer.ArrayFormat.FormatCustom2Shift;
        var mesh = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(mesh, RenderingServer.PrimitiveType.Triangles, a, null, null, (RenderingServer.ArrayFormat)f); return mesh;
    }
    public static (Vector3 lo, Vector3 hi) Bound(Soup s, RBone[] B) { var lo = Vector3.One * 1e9f; var hi = -lo; foreach (var v in s.V) { var b = B[v.B & 255]; if (b.K is Bone.BrokenL or Bone.BrokenR or Bone.Closed or Bone.Bog) continue; var p = b.Rest.Pt(v.P); lo = lo.Min(p); hi = hi.Max(p); } return (lo, hi); }
}

// 边折叠简化。同一位置的顶点先并起来，折叠时每个角找落点上最像自己的那份颜色、法线，所以接缝和硬边不会花
public static class Decim
{
    struct Quad
    {
        public double A, B, C, D, E, F, G, H, I, J, W; // 对称 4×4 加总权重
        public void Plane(Vector3 n, float d, double w) { A += w * n.X * n.X; B += w * n.X * n.Y; C += w * n.X * n.Z; D += w * n.X * d; E += w * n.Y * n.Y; F += w * n.Y * n.Z; G += w * n.Y * d; H += w * n.Z * n.Z; I += w * n.Z * d; J += w * d * d; W += w; }
        public void Add(in Quad q) { A += q.A; B += q.B; C += q.C; D += q.D; E += q.E; F += q.F; G += q.G; H += q.H; I += q.I; J += q.J; W += q.W; }
        public readonly double At(Vector3 p) { double x = p.X, y = p.Y, z = p.Z; return A * x * x + 2 * B * x * y + 2 * C * x * z + 2 * D * x + E * y * y + 2 * F * y * z + 2 * G * y + H * z * z + 2 * I * z + J; }
    }

    // err 允许走样多少米；cull 比这还小的零件整件去掉；cap 三角形超过这个数就不管误差继续减
    public static RigMesh.Soup Run(RigMesh.Soup s, float err, float cull, int cap)
    {
        int nv = s.V.Count, nt = s.I.Count / 3; var V = new List<RV>(s.V); var pid = new int[nv]; var key = new Dictionary<(int, int, int), int>(nv); var P = new List<Vector3>(nv);
        for (int i = 0; i < nv; i++) { var p = V[i].P * 5000; var k = ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z)); if (!key.TryGetValue(k, out int q)) { q = P.Count; key[k] = q; P.Add(V[i].P); } pid[i] = q; }
        int np = P.Count; var tv = s.I.ToArray(); var tp = new int[nt * 3]; var live = new bool[nt]; int alive = 0; for (int t = 0; t < nt; t++) { for (int k = 0; k < 3; k++) tp[t * 3 + k] = pid[tv[t * 3 + k]]; live[t] = tp[t * 3] != tp[t * 3 + 1] && tp[t * 3 + 1] != tp[t * 3 + 2] && tp[t * 3] != tp[t * 3 + 2]; }
        // 连在一起的一块块：太小的整块扔掉
        var up = new int[np]; for (int i = 0; i < np; i++) up[i] = i; int Root(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
        for (int t = 0; t < nt; t++) if (live[t]) { int a = Root(tp[t * 3]); up[Root(tp[t * 3 + 1])] = a; up[Root(tp[t * 3 + 2])] = a; }
        var lo = new Vector3[np]; var hi = new Vector3[np]; Array.Fill(lo, Vector3.One * 1e9f); Array.Fill(hi, Vector3.One * -1e9f); for (int i = 0; i < np; i++) { int r = Root(i); lo[r] = lo[r].Min(P[i]); hi[r] = hi[r].Max(P[i]); }
        for (int t = 0; t < nt; t++) if (live[t]) { int r = Root(tp[t * 3]); var e = hi[r] - lo[r]; if (e.X * e.X + e.Y * e.Y + e.Z * e.Z < cull * cull) live[t] = false; else alive++; }
        var head = new int[np]; Array.Fill(head, -1); var next = new int[nt * 3]; var tail = new int[np]; Array.Fill(tail, -1); var Q = new Quad[np]; var edge = new Dictionary<long, (int t, int n, bool seam)>(nt * 2);
        for (int t = 0; t < nt; t++) if (live[t])
            {
                int a = tp[t * 3], b = tp[t * 3 + 1], c = tp[t * 3 + 2]; var n = (P[b] - P[a]).Cross(P[c] - P[a]); float ar = n.Length() * .5f; if (ar > 1e-10f) { n /= ar * 2; float d = -n.Dot(P[a]); double w = Math.Max(ar, .15f * MathF.Max(P[a].DistanceSquaredTo(P[b]), MathF.Max(P[b].DistanceSquaredTo(P[c]), P[c].DistanceSquaredTo(P[a])))); Q[a].Plane(n, d, w); Q[b].Plane(n, d, w); Q[c].Plane(n, d, w); } // 细长条按边长算分量，不然机翼、尾翼的薄边没人管，整片会缩掉
                for (int k = 0; k < 3; k++) { int q = tp[t * 3 + k]; next[t * 3 + k] = -1; if (tail[q] < 0) head[q] = t * 3 + k; else next[tail[q]] = t * 3 + k; tail[q] = t * 3 + k; int r = tp[t * 3 + (k + 1) % 3]; long ek = (long)Math.Min(q, r) << 32 | (uint)Math.Max(q, r); edge[ek] = edge.TryGetValue(ek, out var o) ? (o.t, o.n + 1, o.seam || Differ(V[tv[o.t * 3]], V[tv[t * 3]])) : (t, 1, false); }
            }
        // 边界和换颜色的缝：加一块垂直的平面，让它只沿着自己缩
        foreach (var (ek, o) in edge) if (o.n == 1 || o.seam) { int a = (int)(ek >> 32), b = (int)(ek & 0xffffffff), t = o.t; var n = (P[tp[t * 3 + 1]] - P[tp[t * 3]]).Cross(P[tp[t * 3 + 2]] - P[tp[t * 3]]); var e = P[b] - P[a]; var m = e.Cross(n); float l = m.Length(); if (l < 1e-9f) continue; m /= l; float d = -m.Dot(P[a]); double w = e.LengthSquared() * (o.n == 1 ? 1.0 : .5); Q[a].Plane(m, d, w); Q[b].Plane(m, d, w); }
        var ver = new int[np]; var gone = new bool[np]; var pq = new PriorityQueue<(int u, int v, int a, int b), float>(edge.Count * 2);
        float Cost(int u, int v) { var q = Q[u]; q.Add(Q[v]); return q.W <= 0 ? 0 : (float)(Math.Max(0, q.At(P[v])) / q.W); }
        void Push(int a, int b) { float x = Cost(a, b), y = Cost(b, a); if (x <= y) pq.Enqueue((a, b, ver[a], ver[b]), x + P[a].DistanceSquaredTo(P[b]) * 1e-6f); else pq.Enqueue((b, a, ver[b], ver[a]), y + P[a].DistanceSquaredTo(P[b]) * 1e-6f); }
        foreach (var ek in edge.Keys) Push((int)(ek >> 32), (int)(ek & 0xffffffff)); float max = err * err; var near = new List<int>();
        while (alive > 0 && pq.TryDequeue(out var c, out float cost))
        {
            if (cost > max && alive <= cap) break; int u = c.u, v = c.v; if (gone[u] || gone[v] || ver[u] != c.a || ver[v] != c.b) continue;
            bool ok = true; for (int h = head[u]; h >= 0 && ok; h = next[h]) { int t = h / 3; if (!live[t]) continue; int a = tp[t * 3], b = tp[t * 3 + 1], d = tp[t * 3 + 2]; if (a == v || b == v || d == v) continue; var n0 = (P[b] - P[a]).Cross(P[d] - P[a]); var pa = a == u ? P[v] : P[a]; var pb = b == u ? P[v] : P[b]; var pd = d == u ? P[v] : P[d]; var n1 = (pb - pa).Cross(pd - pa); float l0 = n0.Length(), l1 = n1.Length(); if (l1 < 1e-9f || n0.Dot(n1) < .25f * l0 * l1) ok = false; }
            if (!ok) continue;
            for (int h = head[u]; h >= 0; h = next[h])
            {
                int t = h / 3; if (!live[t]) continue; if (tp[t * 3] == v || tp[t * 3 + 1] == v || tp[t * 3 + 2] == v) { live[t] = false; alive--; continue; }
                var me = V[tv[h]]; int best = -1; float bd = .55f; for (int g = head[v]; g >= 0; g = next[g]) { int tt = g / 3; if (!live[tt]) continue; var w = V[tv[g]]; if (Differ(me, w)) continue; float d = w.N.Dot(me.N); if (d > bd) { bd = d; best = tv[g]; } }
                if (best < 0) { me.P = P[v]; best = V.Count; V.Add(me); } tp[h] = v; tv[h] = best;
            }
            if (head[u] >= 0) { if (tail[v] < 0) head[v] = head[u]; else next[tail[v]] = head[u]; tail[v] = tail[u]; } Q[v].Add(Q[u]); gone[u] = true; ver[v]++;
            near.Clear(); for (int h = head[v]; h >= 0; h = next[h]) { int t = h / 3; if (!live[t]) continue; for (int k = 0; k < 3; k++) { int q = tp[t * 3 + k]; if (q != v && !near.Contains(q)) near.Add(q); } } foreach (int q in near) Push(v, q);
        }
        var o2 = new RigMesh.Soup(); var map = new Dictionary<int, int>(); for (int t = 0; t < nt; t++) if (live[t]) for (int k = 0; k < 3; k++) { int v = tv[t * 3 + k]; if (!map.TryGetValue(v, out int q)) { q = o2.V.Count; map[v] = q; var w = V[v]; w.P = P[tp[t * 3 + k]]; o2.V.Add(w); } o2.I.Add(q); }
        return o2;
    }
    // 两份顶点算不算“不同的面”：材质、贴花不同，或者颜色差得多
    static bool Differ(in RV a, in RV b)
    {
        if (a.C >> 24 != b.C >> 24) return true; if (MathF.Round(RigMesh.H(a.D, 3)) != MathF.Round(RigMesh.H(b.D, 3)) && a.C >> 24 != 2) return true; if (RigMesh.Loose(a) != RigMesh.Loose(b)) return true;
        int d = Math.Abs((int)(a.C & 255) - (int)(b.C & 255)) + Math.Abs((int)(a.C >> 8 & 255) - (int)(b.C >> 8 & 255)) + Math.Abs((int)(a.C >> 16 & 255) - (int)(b.C >> 16 & 255)); return d > 30;
    }

    // 远处的履带：一块块板换成一圈带子
    public static RigMesh.Soup Band(RigMesh.Soup s, int segs)
    {
        var o = new RigMesh.Soup(); foreach (int side in new[] { 1, -1 })
        {
            RV tmpl = default; bool any = false; var pts = new List<Vector3>(); float x0 = 9, x1 = -9; foreach (var v in s.V) if (RigMesh.Mat(v.C) == 2 && RigMesh.H(v.D, 3) > .5f && v.P.X * side > 0) { if (!any) { tmpl = v; any = true; } x0 = MathF.Min(x0, v.P.X); x1 = MathF.Max(x1, v.P.X); pts.Add(v.P); }
            if (!any) continue;
            var hull = Outline(pts, segs); var mid = Vector3.Zero; foreach (var p in hull) mid += p; mid /= hull.Count;
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i]; var b = hull[(i + 1) % hull.Count]; var t = (b - a).Normalized(); var n = new Vector3(0, -t.Z, t.Y); if (n.Dot((a + b) / 2 - mid) < 0) n = -n; float th = .07f; var ia = a - (a - mid).Normalized() * th * 1.6f; var ib = b - (b - mid).Normalized() * th * 1.6f;
                Qd(new(x0, a.Y, a.Z), new(x1, a.Y, a.Z), new(x1, b.Y, b.Z), new(x0, b.Y, b.Z), n); Qd(new(x0, ia.Y, ia.Z), new(x1, ia.Y, ia.Z), new(x1, ib.Y, ib.Z), new(x0, ib.Y, ib.Z), -n); Qd(new(x1, a.Y, a.Z), new(x1, b.Y, b.Z), new(x1, ib.Y, ib.Z), new(x1, ia.Y, ia.Z), Vector3.Right); Qd(new(x0, a.Y, a.Z), new(x0, b.Y, b.Z), new(x0, ib.Y, ib.Z), new(x0, ia.Y, ia.Z), Vector3.Left);
            }
            void Qd(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { int k = o.V.Count; foreach (var p in new[] { a, b, c, d }) { var v = tmpl; v.P = p; v.N = n; v.D = 0; o.V.Add(v); } if ((b - a).Cross(c - a).Dot(n) > 0) o.I.AddRange([k, k + 2, k + 1, k, k + 3, k + 2]); else o.I.AddRange([k, k + 1, k + 2, k, k + 2, k + 3]); }
        }
        return o;
    }
    // 侧面看过去的外轮廓（凸包就够了），取 n 段
    static List<Vector3> Outline(List<Vector3> p, int n)
    {
        var o = p.Select(v => (z: v.Z, y: v.Y)).Distinct().OrderBy(v => v.z).ThenBy(v => v.y).ToList(); var h = new List<(float z, float y)>(); static float X((float z, float y) a, (float z, float y) b, (float z, float y) c) => (b.z - a.z) * (c.y - a.y) - (b.y - a.y) * (c.z - a.z);
        foreach (int pass in new[] { 0, 1 }) { int b0 = h.Count; foreach (var q in pass == 0 ? o : Enumerable.Reverse(o)) { while (h.Count >= b0 + 2 && X(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); } h.RemoveAt(h.Count - 1); }
        while (h.Count > n) { int bi = 0; float ba = 1e9f; for (int i = 0; i < h.Count; i++) { float a = MathF.Abs(X(h[(i + h.Count - 1) % h.Count], h[i], h[(i + 1) % h.Count])); if (a < ba) { ba = a; bi = i; } } h.RemoveAt(bi); }
        return h.Select(q => new Vector3(0, q.y, q.z)).ToList();
    }
}
