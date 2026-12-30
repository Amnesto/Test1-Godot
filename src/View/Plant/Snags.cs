using System;
using System.Collections.Generic;
using Godot;

namespace Era.View;

// 炮火打断的树桩：四种样子，断口露着白茬。运行时算出来，不占文件
sealed class Snags
{
    static readonly (float h, float r, uint seed)[] Kind = [(4.6f, .20f, 3), (3.1f, .23f, 9), (6.4f, .21f, 21), (2.0f, .27f, 40)];
    struct S { public Vector3 P; public float K, Yaw, Up; public int V; } readonly List<S> _s = []; readonly (Vector3[] p, Vector3[] n, Vector2[] u, Color[] c, int[] i)[] _g = new (Vector3[], Vector3[], Vector2[], Color[], int[])[8]; readonly Rid[] _m = new Rid[8]; PBatch[] _v, _sd; Rid _mat;
    public void Add(float x, float y, float z, float k, float yaw, int v, float up = 1) => _s.Add(new S { P = new(x, y, z), K = k, Yaw = yaw, Up = up, V = Math.Clamp(v, 0, 3) }); // up 高度另外乘的倍数
    public void Stump(float x, float y, float z, float r, float yaw) => Add(x, y, z, r / Kind[3].r, yaw, 3, (.45f + .5f * r) / (r / Kind[3].r * Kind[3].h)); // 树倒了留下的桩：和树干一样粗，半米来高

    sealed class B
    {
        public readonly List<Vector3> P = [], N = []; public readonly List<Vector2> U = []; public readonly List<Color> C = []; public readonly List<int> I = [];
        // 一段圆管。r 是各点粗细；flare 让根部外撇带棱
        public void Tube(Vector3[] p, float[] r, int n, bool flare, float ao0)
        {
            int o = P.Count; float len = 0; var s = Vector3.Zero; for (int i = 0; i < p.Length; i++) { var d = (p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(i - 1, 0)]).Normalized(); if (i == 0) s = (MathF.Abs(d.Y) > .9f ? Vector3.Right : Vector3.Up).Cross(d).Normalized(); s = (s - d * s.Dot(d)).Normalized(); var t = d.Cross(s); if (i > 0) len += (p[i] - p[i - 1]).Length(); for (int j = 0; j <= n; j++) { float a = j * MathF.Tau / n; var k = s * MathF.Cos(a) + t * MathF.Sin(a); float q = r[i]; if (flare) { float e = MathF.Exp(-MathF.Max(0, p[i].Y) * 2.2f); q *= 1 + .7f * e + (.06f + .20f * e) * MathF.Sin(a * 5 + 1.3f); } P.Add(p[i] + k * q); N.Add(k); U.Add(new(j / (float)n * MathF.Max(1, MathF.Round(9 * r[0])), len / 1.4f)); C.Add(new(MathF.Min(1, ao0 + p[i].Y * .5f), .5f, .5f, 0)); } }
            for (int i = 0; i + 1 < p.Length; i++) for (int j = 0; j < n; j++) { int a = o + i * (n + 1) + j, b = a + n + 1; I.Add(a); I.Add(b); I.Add(a + 1); I.Add(a + 1); I.Add(b); I.Add(b + 1); }
        }
        // 一根木茬：三棱锥
        public void Shard(Vector3 b, Vector3 d, float w, float l, float a) { var x = d.Cross(new Vector3(MathF.Sin(a), .1f, MathF.Cos(a))).Normalized(); var y = d.Cross(x); var tip = b + d * l; for (int k = 0; k < 3; k++) { float p = k * 2.094f + a, q = p + 2.094f; var u = b + (x * MathF.Cos(p) + y * MathF.Sin(p)) * w; var v = b + (x * MathF.Cos(q) + y * MathF.Sin(q)) * w; var n = (v - u).Cross(tip - u).Normalized(); int o = P.Count; foreach (var c in new[] { u, v, tip }) { P.Add(c); N.Add(n); U.Add(new(c.X * 3, c.Y * 3)); C.Add(new(.9f, .5f, .5f, 1)); } I.Add(o); I.Add(o + 2); I.Add(o + 1); } }
    }
    static B Build(int v, bool near)
    {
        var (h, r, seed) = Kind[v]; var R = new Sim.Rand(seed, 0, 0, Sim.Use.View); var b = new B(); int m = near ? 7 : 4, n = near ? 10 : 5; var p = new Vector3[m]; var w = new float[m]; float bx = R.R(-.10f, .10f), bz = R.R(-.10f, .10f); for (int i = 0; i < m; i++) { float t = i / (m - 1f); p[i] = new(bx * h * t * t + .05f * h * MathF.Sin(t * 5 + v) * .3f, t * h - .15f * (1 - t), bz * h * t * t); w[i] = r * (1 - .34f * t); } b.Tube(p, w, n, true, .45f);
        var top = p[^1]; var ax = (p[^1] - p[^2]).Normalized(); int k = near ? 11 : 4; for (int i = 0; i < k; i++) { float a = i * MathF.Tau / k + R.F() * .5f; var q = top - ax * .06f + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * w[^1] * R.R(.35f, .85f); b.Shard(q, (ax + new Vector3(R.R(-.16f, .16f), 0, R.R(-.16f, .16f))).Normalized(), w[^1] * (near ? .34f : .55f), R.R(.18f, .85f) * (.6f + h * .1f), a); }
        for (int i = 0; i < (h > 3 ? near ? 4 : 2 : 0); i++) { float t = R.R(.45f, .92f), a = i * 2.4f + R.F(); int j = Math.Min((int)(t * (m - 1)), m - 2); var q = p[j].Lerp(p[j + 1], t * (m - 1) - j); var d = new Vector3(MathF.Sin(a), R.R(.25f, .9f), MathF.Cos(a)).Normalized(); float l = R.R(.35f, 1.5f), x = r * R.R(.24f, .4f); b.Tube([q, q + d * l * .5f, q + d * l + new Vector3(0, .1f * l, 0)], [x, x * .8f, x * .6f], near ? 6 : 3, false, .5f); b.Shard(q + d * l + new Vector3(0, .1f * l, 0), d, x * .6f, R.R(.1f, .3f), a); }
        return b;
    }
    public void Prepare() { for (int i = 0; i < 8; i++) { var b = Build(i & 3, i < 4); _g[i] = (b.P.ToArray(), b.N.ToArray(), b.U.ToArray(), b.C.ToArray(), b.I.ToArray()); } }
    public void Load(Stage s, Texture2D bark, float snow)
    {
        _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, Species.Sh("WOOD")); void M(string k, Variant v) => RenderingServer.MaterialSetParam(_mat, k, v); M("tall", 60f); M("bark", bark.GetRid()); M("bkc", new Vector4(.072f, .062f, .050f, .72f)); M("snow", snow > .9f ? .8f : snow * .5f); _v = new PBatch[8]; _sd = new PBatch[8];
        for (int i = 0; i < 8; i++) { var (p, n, u, c, ix) = _g[i]; var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = p; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.TexUV] = u; a[(int)Mesh.ArrayType.Color] = c; a[(int)Mesh.ArrayType.Index] = ix; _m[i] = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(_m[i], RenderingServer.PrimitiveType.Triangles, a); RenderingServer.MeshSurfaceSetMaterial(_m[i], 0, _mat); _v[i] = new PBatch(_m[i], s.Scenario, false, 9); _sd[i] = new PBatch(_m[i], s.Scenario, true, 9); }
    }
    public void Frame(Stage s)
    {
        if (_s.Count == 0) return; for (int i = 0; i < 8; i++) _v[i].N = _sd[i].N = 0; var eye = s.Eye; float near = 45 * s.Fovk, sf = MathF.Min(s.Q.ShadowFar, 260);
        foreach (ref readonly var q in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_s)) { float r = 3.6f * q.K, d = (q.P - eye).Length(); var c = q.P + new Vector3(0, r, 0); bool on = s.Sees(c, r * 1.3f); if (!on && (d > sf || !s.Sees(c, r * 4))) continue; int l = (d < near ? 0 : 4) + q.V; var b = new Basis(Vector3.Up, q.Yaw); b.Y *= q.Up; if (on) { ref var p = ref _v[l].Add(); p.Set(b, q.P, q.K); p.A = q.Yaw; p.B = 1; p.C = 0; p.D = 1; } if (d < sf) { ref var p = ref _sd[4 + q.V].Add(); p.Set(b, q.P, q.K); p.A = q.Yaw; p.B = 1; p.C = 0; p.D = 1; } }
        for (int i = 0; i < 8; i++) { _v[i].Flush(); _sd[i].Flush(); }
    }
    public void Free() { if (_v == null) return; for (int i = 0; i < 8; i++) { _v[i].Free(); _sd[i].Free(); RenderingServer.FreeRid(_m[i]); } RenderingServer.FreeRid(_mat); _v = null; }
}
