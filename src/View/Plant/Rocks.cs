using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 石头：四种形状，球面用几刀切平再加起伏，三档精度。大石头脚下散几块碎石，只在近处画
sealed class Rocks
{
    struct K { public Vector3 P; public float R, Yaw, Rnd, Tilt; public byte V; public bool Chip; }
    const int V = 4, Lods = 3; static readonly int[] Div = [15, 7, 2]; K[] _k = []; readonly (Vector3[] p, Vector3[] n, Color[] c, int[] i)[] _g = new (Vector3[], Vector3[], Color[], int[])[V * Lods]; readonly Rid[] _m = new Rid[V * Lods]; PBatch[] _v, _sd; ShaderMaterial _mat; ImageTexture _tc, _tn; Vector3 _stone; float _snow;

    static float H(float x, float y, float z) { double s = Math.Sin(x * 12.9898 + y * 78.233 + z * 37.719) * 43758.5453; return (float)(s - Math.Floor(s)); }
    static float Vn(float x, float y, float z) { float i = MathF.Floor(x), j = MathF.Floor(y), k = MathF.Floor(z), f = x - i, g = y - j, e = z - k, u = f * f * (3 - 2 * f), v = g * g * (3 - 2 * g), w = e * e * (3 - 2 * e); static float L(float a, float b, float t) => a + (b - a) * t; return L(L(L(H(i, j, k), H(i + 1, j, k), u), L(H(i, j + 1, k), H(i + 1, j + 1, k), u), v), L(L(H(i, j, k + 1), H(i + 1, j, k + 1), u), L(H(i, j + 1, k + 1), H(i + 1, j + 1, k + 1), u), v), w); }

    static (Vector3[], Vector3[], Color[], int[]) Make(int q, int div)
    {
        // 二十面体每边切 div+1 段，边上的点合并
        float t = (1 + MathF.Sqrt(5)) / 2; Vector3[] b = [new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1)]; int[] f = [0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1];
        var p = new List<Vector3>(); var x = new List<int>(); var at = new Dictionary<(int, int, int), int>(); int n = div + 1; int Pt(Vector3 v) { v = v.Normalized(); var k = ((int)MathF.Round(v.X * 4096), (int)MathF.Round(v.Y * 4096), (int)MathF.Round(v.Z * 4096)); if (!at.TryGetValue(k, out int i)) { at[k] = i = p.Count; p.Add(v); } return i; }
        for (int s = 0; s < 60; s += 3) { var A = b[f[s]]; var B = b[f[s + 1]]; var C = b[f[s + 2]]; Vector3 G(int i, int j) => A + (B - A) * ((float)i / n) + (C - A) * ((float)j / n); for (int i = 0; i < n; i++) for (int j = 0; j < n - i; j++) { int u = Pt(G(i, j)), v = Pt(G(i + 1, j)), w = Pt(G(i, j + 1)); x.AddRange([u, w, v]); if (j < n - i - 1) { int z = Pt(G(i + 1, j + 1)); x.AddRange([v, w, z]); } } }
        var cut = new (Vector3 d, float r)[7]; for (int i = 0; i < 7; i++) { float a = H(q, i, 1) * 6.283f, e = H(q, i, 2) * 1.7f - .35f; cut[i] = (new(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e)), .52f + .34f * H(q, i, 3)); } float sy = .62f + .2f * H(q, 9, 1), sz = .72f + .4f * H(q, 8, 1);
        var o = new Vector3[p.Count]; var c = new Color[p.Count]; for (int i = 0; i < o.Length; i++) { var v = p[i]; float l = 1; foreach (var (d, r) in cut) { float m = v.Dot(d); if (m > r) l = MathF.Min(l, r / m); } l *= 1 + .20f * (Vn(v.X * 2.1f + q * 7, v.Y * 2.1f, v.Z * 2.1f) - .5f) + .10f * (Vn(v.X * 5 + q, v.Y * 5, v.Z * 5) - .5f) + (div > 6 ? .045f * (Vn(v.X * 13 + q, v.Y * 13, v.Z * 13) - .5f) : 0); o[i] = new(v.X * l, v.Y * l * sy, v.Z * l * sz); float cav = Math.Clamp(.62f + (l - .72f) * 1.1f, .45f, 1); c[i] = new(cav, cav, cav); }
        var N = new Vector3[o.Length]; for (int i = 0; i < x.Count; i += 3) { var e = (o[x[i + 2]] - o[x[i]]).Cross(o[x[i + 1]] - o[x[i]]); N[x[i]] += e; N[x[i + 1]] += e; N[x[i + 2]] += e; } for (int i = 0; i < N.Length; i++) N[i] = N[i].Normalized(); return (o, N, c, x.ToArray());
    }

    public void Prepare(Stage s)
    {
        var L = s.Land; var P = Trees.Pal(s); var k = P.GetProperty("k"); _stone = new(k[0].GetSingle(), k[1].GetSingle(), k[2].GetSingle()); _snow = P.GetProperty("sn").GetSingle(); if (L.Rocks.Length == 0) return; Parallel.For(0, V * Lods, i => _g[i] = Make(i / Lods, Div[i % Lods])); _tc = Assets.Tex("tex/ground/rock_c.webp"); _tn = Assets.Tex("tex/ground/rock_n.webp"); var o = new List<K>();
        foreach (var r in L.Rocks)
        {
            float f = r.Yaw * 7.13f % 1; o.Add(new K { P = new(r.X, L.Bare(r.X, r.Z) + r.R * .10f, r.Z), R = r.R, Yaw = r.Yaw, Rnd = f, V = (byte)(r.V & 3) }); int n = r.R > .5f ? 3 + (int)(f * 5) : 0;
            for (int i = 0; i < n; i++) { float a = H(r.X, r.Z, i) * 6.283f, d = r.R * (.95f + 1.3f * H(r.Z, r.X, i + 9)), z = r.R * (.07f + .20f * MathF.Pow(H(r.X + 3, r.Z, i + 5), 2)), x = r.X + MathF.Cos(a) * d, y = r.Z + MathF.Sin(a) * d; o.Add(new K { P = new(x, L.Bare(x, y) + z * .15f, y), R = z, Yaw = a * 3, Rnd = H(i, r.X, r.Z), Tilt = (H(r.X, i, r.Z) - .5f) * .8f, V = (byte)(i & 3), Chip = true }); }
        }
        _k = o.ToArray();
    }
    public void Load(Stage s)
    {
        if (_k.Length == 0) return; _mat = new ShaderMaterial { Shader = Assets.Code("shader_type spatial;\n" + Species.Env + "#include \"res://shaders/rock.gdshaderinc\"\n") }; _mat.SetShaderParameter("tc", _tc); _mat.SetShaderParameter("tn", _tn); _mat.SetShaderParameter("mean", new Vector3(.2362f, .1462f, .0818f)); _mat.SetShaderParameter("stone", _stone); _mat.SetShaderParameter("snow", _snow); _v = new PBatch[_m.Length]; _sd = new PBatch[V];
        for (int i = 0; i < _m.Length; i++) { var (p, n, c, x) = _g[i]; var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.Color] = c; a[(int)Mesh.ArrayType.Index] = x; _m[i] = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(_m[i], RenderingServer.PrimitiveType.Triangles, a); _v[i] = new PBatch(_m[i], s.Scenario, false, 6, _mat.GetRid()); _g[i] = default; }
        for (int i = 0; i < V; i++) _sd[i] = new PBatch(_m[i * Lods + 1], s.Scenario, true, 6, _mat.GetRid());
    }
    public void Frame(Stage s)
    {
        if (_v == null) return; foreach (var b in _v) b.N = 0; foreach (var b in _sd) b.N = 0; float zk = 1 / s.Fovk, far = s.Q.TreeFull / 62; var sun = s.Sun; float el = MathF.Max(sun.Y, .1f);
        foreach (ref var k in _k.AsSpan())
        {
            float d = (k.P - s.Eye).Length(), q = d * zk / MathF.Max(k.R, .05f); if (k.Chip && q > 420 * far) continue; bool see = s.Sees(k.P, k.R * 1.3f), sh = d < s.Q.ShadowFar && q < 160 && (see || s.Sees(k.P - new Vector3(sun.X, 0, sun.Z) / el * k.R, k.R * 2)); if (!see && !sh) continue; var b = new Basis(Vector3.Up, k.Yaw); if (k.Tilt != 0) b *= new Basis(Vector3.Right, k.Tilt);
            if (see) { int l = q < 16 * far ? 0 : q < 60 * far ? 1 : 2; ref var p = ref _v[k.V * Lods + l].Add(); p.Set(b, k.P, k.R); p.A = k.Rnd; p.B = k.R; p.C = p.D = 0; } if (sh) { ref var p = ref _sd[k.V].Add(); p.Set(b, k.P, k.R); p.A = k.Rnd; p.B = k.R; p.C = p.D = 0; }
        }
        foreach (var b in _v) b.Flush(); foreach (var b in _sd) b.Flush();
    }
    public string Stat() => _v == null ? "" : $"石 {string.Join('/', Enumerable.Range(0, Lods).Select(l => Enumerable.Range(0, V).Sum(v => _v[v * Lods + l].N)))}";
    public void Free() { if (_v != null) foreach (var b in _v.Concat(_sd)) b.Free(); foreach (var m in _m) if (m.IsValid) RenderingServer.FreeRid(m); _v = _sd = null; _mat?.Dispose(); _mat = null; _tc?.Dispose(); _tn?.Dispose(); _tc = _tn = null; }
}
