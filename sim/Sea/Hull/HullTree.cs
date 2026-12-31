using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Era.Io;

namespace Era.Sim.Sea;

[StructLayout(LayoutKind.Auto)] internal struct Cross { public float T; public int I; }             // 线段比例；第几个三角

// 模型第一档（离近了看的下一档，和精细档差一两厘米）的三角和包围盒树。不动的三角进树：规则要的（船身、舵、螺旋桨、归某件上层建筑的零件、炮座的座圈）一棵，栏杆、通风筒、系缆桩这些小零件和雷达另一棵，画面问“碰到模型哪儿”的时候才建、才查；会转的炮座不进树，按座连着放在后面，求交时把线转进炮座自己的坐标再试。
// 建好不再变，任何线程都能查，查的时候不分配内存
internal sealed class HullTree
{
    struct Node { public Vector3 Lo; public int A; public Vector3 Hi; public int N; }             // N > 0 是叶子：从第 A 个三角起 N 个；N = 0 时 A 是左孩子，右孩子是 A+1
    Node[] _n; int _c; public int Fixed; public Vector3[] V, E1, E2, Nn; public byte[] Kind, Mat; public short[] Part, Which; RMesh _m; int[] _q;

    // small = false 是规则那一棵，true 是小零件那一棵
    public static HullTree Make(RMesh m, PieceDef[] pc, bool small = false)
    {
        var t = new HullTree { _m = m }; int n = m.Tris, nb = m.NB; var P = new Vector3[m.Verts]; for (int i = 0; i < P.Length; i++) { m.Pos(i, out float x, out float y, out float z); P[i] = new Vector3(x, y, z); }
        var ord = new int[n]; int f = 0, g = 0; var move = new int[n]; for (int i = 0; i < n; i++) { byte k = m.B[m.I[i * 3] * nb + ShipPack.Kind]; if (k is ShipPack.Mast or ShipPack.Oar) continue; if (k is ShipPack.Gun or ShipPack.Launcher) { if (!small) move[g++] = i; continue; } int p = ShipPack.Num(m, m.I[i * 3], ShipPack.Part); bool rule = k is ShipPack.Rudder or ShipPack.Screw || k == ShipPack.Fixed && (p == 0 || p < pc.Length && (pc[p].Def >= 0 || pc[p].Ring)); if (rule != small) ord[f++] = i; }
        Array.Sort(move, 0, g, System.Collections.Generic.Comparer<int>.Create((a, b) => { int x = ShipPack.Num(m, m.I[a * 3], ShipPack.Which), y = ShipPack.Num(m, m.I[b * 3], ShipPack.Which); return x != y ? x.CompareTo(y) : a.CompareTo(b); })); Array.Copy(move, 0, ord, f, g); n = f + g; t.Fixed = f; t._q = ord;
        t.V = new Vector3[n]; t.E1 = new Vector3[n]; t.E2 = new Vector3[n]; t.Nn = new Vector3[n]; t.Kind = new byte[n]; t.Mat = new byte[n]; t.Part = new short[n]; t.Which = new short[n]; if (f > 0) t.Build(m, P, ord, f);
        for (int i = 0; i < n; i++) { int q = ord[i] * 3, a = m.I[q], b = m.I[q + 1], c = m.I[q + 2]; t.V[i] = P[a]; t.E1[i] = P[b] - P[a]; t.E2[i] = P[c] - P[a]; var nn = Vector3.Cross(t.E2[i], t.E1[i]); float l = nn.Length(); t.Nn[i] = l > 0 ? nn / l : Vector3.UnitY; t.Kind[i] = m.B[a * nb + ShipPack.Kind]; t.Mat[i] = m.B[a * nb + ShipPack.Mat]; t.Part[i] = (short)ShipPack.Num(m, a, ShipPack.Part); t.Which[i] = (short)ShipPack.Num(m, a, ShipPack.Which); }
        return t;
    }
    // 第 q 个三角上这一点的真法线：船壳是圆的，三角是平的，照三个角的法线插出来，弹着角才不会一格一格地跳。插出来的和三角差得太远（棱上）就用三角自己的
    public Vector3 Round(int q, Vector3 p)
    {
        var e1 = E1[q]; var e2 = E2[q]; var d = p - V[q]; float a = Vector3.Dot(e1, e1), b = Vector3.Dot(e1, e2), c = Vector3.Dot(e2, e2), x = Vector3.Dot(d, e1), y = Vector3.Dot(d, e2), w = a * c - b * b, u = w > 1e-12f ? Math.Clamp((c * x - b * y) / w, 0, 1) : 0, v = w > 1e-12f ? Math.Clamp((a * y - b * x) / w, 0, 1 - u) : 0; int k = _q[q] * 3; var n = At(_m.I[k]) * (1 - u - v) + At(_m.I[k + 1]) * u + At(_m.I[k + 2]) * v; float l = n.Length(); if (l < .3f) return Nn[q]; n /= l; return Vector3.Dot(n, Nn[q]) > .7f ? n : Nn[q];
    }
    Vector3 At(int i) { var (x, y, z) = MeshTier.UnOct(_m.N[i * 2], _m.N[i * 2 + 1], 10); return new Vector3(x, y, z); }
    void Build(RMesh m, Vector3[] P, int[] ord, int n)
    {
        var C = new Vector3[n]; var L = new Vector3[n]; var H = new Vector3[n]; var id = new int[n]; for (int i = 0; i < n; i++) { int q = ord[i] * 3; var a = P[m.I[q]]; var b = P[m.I[q + 1]]; var c = P[m.I[q + 2]]; L[i] = Vector3.Min(a, Vector3.Min(b, c)); H[i] = Vector3.Max(a, Vector3.Max(b, c)); C[i] = (L[i] + H[i]) * .5f; id[i] = i; }
        _n = new Node[n * 2]; _c = 1; const int NB = 12; var bl = new Vector3[NB]; var bh = new Vector3[NB]; var bn = new int[NB]; var rl = new Vector3[NB]; var rh = new Vector3[NB]; var stack = new System.Collections.Generic.Stack<(int node, int at, int n)>(); stack.Push((0, 0, n));
        while (stack.Count > 0)
        {
            var (at, s, k) = stack.Pop(); Vector3 lo = new(1e9f), hi = new(-1e9f), cl = lo, ch = hi; for (int i = s; i < s + k; i++) { int q = id[i]; lo = Vector3.Min(lo, L[q]); hi = Vector3.Max(hi, H[q]); cl = Vector3.Min(cl, C[q]); ch = Vector3.Max(ch, C[q]); } ref var d = ref _n[at]; d.Lo = lo - new Vector3(1e-3f); d.Hi = hi + new Vector3(1e-3f); d.A = s; d.N = k; if (k <= 2) continue;
            int axis = -1, cut = 0; float best = k * Area(lo, hi); for (int x = 0; x < 3; x++)
            {
                float w = ch[x] - cl[x]; if (w < 1e-5f) continue; for (int b = 0; b < NB; b++) { bl[b] = new(1e9f); bh[b] = new(-1e9f); bn[b] = 0; } for (int i = s; i < s + k; i++) { int q = id[i], b = Math.Min(NB - 1, (int)((C[q][x] - cl[x]) / w * NB)); bn[b]++; bl[b] = Vector3.Min(bl[b], L[q]); bh[b] = Vector3.Max(bh[b], H[q]); }
                Vector3 a0 = new(1e9f), a1 = new(-1e9f); for (int b = NB - 1; b > 0; b--) { a0 = Vector3.Min(a0, bl[b]); a1 = Vector3.Max(a1, bh[b]); rl[b] = a0; rh[b] = a1; } a0 = new(1e9f); a1 = new(-1e9f); int c = 0; for (int b = 0; b < NB - 1; b++) { a0 = Vector3.Min(a0, bl[b]); a1 = Vector3.Max(a1, bh[b]); c += bn[b]; if (c == 0 || c == k) continue; float v = 1.2f * Area(lo, hi) + c * Area(a0, a1) + (k - c) * Area(rl[b + 1], rh[b + 1]); if (v < best) { best = v; axis = x; cut = b; } }
            }
            if (axis < 0) continue; { float w = ch[axis] - cl[axis]; int i = s, j = s + k - 1; while (i <= j) { if (Math.Min(NB - 1, (int)((C[id[i]][axis] - cl[axis]) / w * NB)) <= cut) i++; else { (id[i], id[j]) = (id[j], id[i]); j--; } } int c = i - s; d.A = _c; d.N = 0; stack.Push((_c, s, c)); stack.Push((_c + 1, i, k - c)); _c += 2; }
        }
        var o2 = new int[n]; for (int i = 0; i < n; i++) o2[i] = ord[id[i]]; Array.Copy(o2, ord, n); Array.Resize(ref _n, _c);
    }
    static float Area(Vector3 a, Vector3 b) { var d = b - a; return d.X < 0 ? 0 : d.X * d.Y + d.Y * d.Z + d.Z * d.X; }

    // 线段 a + v·t（t 在 t0 到 t1 之间）穿过的所有不动的三角，不排序；装不下就截断
    public int All(Vector3 a, Vector3 v, float t0, float t1, Span<Cross> o)
    {
        if (_n == null) return 0; var inv = new Vector3(Inv(v.X), Inv(v.Y), Inv(v.Z)); Span<int> st = stackalloc int[64]; int sp = 0, n = 0, at = 0;
        while (true)
        {
            ref readonly var d = ref _n[at]; if (Box(d.Lo, d.Hi, a, inv, t0, t1)) { if (d.N == 0) { st[sp++] = d.A + 1; at = d.A; continue; } for (int i = d.A, e = d.A + d.N; i < e; i++) if (Tri(i, a, v, t0, t1, out float t) && n < o.Length) { o[n].T = t; o[n++].I = i; } }
            if (sp == 0) return n; at = st[--sp];
        }
    }
    static float Inv(float v) => 1 / (MathF.Abs(v) < 1e-9f ? v < 0 ? -1e-9f : 1e-9f : v);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static bool Box(Vector3 lo, Vector3 hi, Vector3 a, Vector3 inv, float t0, float t1) { var p = (lo - a) * inv; var q = (hi - a) * inv; var u = Vector3.Min(p, q); var w = Vector3.Max(p, q); return MathF.Max(MathF.Max(u.X, u.Y), MathF.Max(u.Z, t0)) <= MathF.Min(MathF.Min(w.X, w.Y), MathF.Min(w.Z, t1)); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public bool Tri(int i, Vector3 a, Vector3 v, float t0, float t1, out float t)
    {
        t = 0; var p = Vector3.Cross(v, E2[i]); float det = Vector3.Dot(E1[i], p); if (MathF.Abs(det) < 1e-12f) return false; float k = 1 / det; var s = a - V[i]; float u = Vector3.Dot(s, p) * k; if (u < -1e-5f || u > 1.00001f) return false; var q = Vector3.Cross(s, E1[i]); float w = Vector3.Dot(v, q) * k; if (w < -1e-5f || u + w > 1.00001f) return false; t = Vector3.Dot(E2[i], q) * k; return t >= t0 && t <= t1;
    }
}
