using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 地面标记：选中圈、箭头、射程、掩体。这里只管画；画什么由界面（Ui/Marks.cs）每帧通过 Paint 决定
public sealed partial class MarkPart : IPart
{
    const int G = 621; const float Hm = 620, St = 2 * Hm / (G - 1); const int Max = 6000;
    public Action<MarkPart> Paint; public int N; Inst[] _d = new Inst[512]; float[] _h; Rid _mesh, _mat, _mm, _ins, _tex, _rd; Shader _sh; int _cap; bool _vis; RenderingDevice _dev; float _br = 1; // 夜里压暗一半，不晃眼
    public static readonly Color Cream = new(.93f, .90f, .80f), Red = new(.95f, .15f, .09f), Aim = new(1, .62f, .22f), Fire = new(1, .36f, .08f), Sky = new(.45f, .78f, 1), Ride = new(.55f, .92f, .48f), Strip = new(1, .78f, .28f), CovA = new(.50f, .95f, .42f), CovB = new(.96f, .86f, .34f), CovC = new(.98f, .66f, .36f);

    public void Prepare(Stage s)
    {
        _h = new float[G * G]; var g = s.Ground; Parallel.For(0, G, j => { float z = -Hm + j * St; for (int i = 0; i < G; i++) { float x = -Hm + i * St; _h[j * G + i] = g.At(x, z) == 7 ? g.Y(x, z) : g.Bare(x, z); } });
    }
    public void Load(Stage s)
    {
        _dev = RenderingServer.GetRenderingDevice(); var im = Image.CreateFromData(G, G, false, Image.Format.Rf, MemoryMarshal.AsBytes(_h.AsSpan()).ToArray()); _tex = RenderingServer.Texture2DCreate(im);
        const int K = 7; var P = new Vector3[K * K]; var I = new int[(K - 1) * (K - 1) * 6]; for (int j = 0; j < K; j++) for (int i = 0; i < K; i++) P[j * K + i] = new Vector3((float)i / (K - 1) - .5f, 0, (float)j / (K - 1) - .5f); int n = 0; for (int j = 0; j < K - 1; j++) for (int i = 0; i < K - 1; i++) { int a = j * K + i; I[n++] = a; I[n++] = a + 1; I[n++] = a + K; I[n++] = a + 1; I[n++] = a + K + 1; I[n++] = a + K; }
        var ar = new Godot.Collections.Array(); ar.Resize((int)Mesh.ArrayType.Max); ar[(int)Mesh.ArrayType.Vertex] = P; ar[(int)Mesh.ArrayType.Index] = I; _mesh = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(_mesh, RenderingServer.PrimitiveType.Triangles, ar);
        _sh = GD.Load<Shader>("res://shaders/mark.gdshader"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetParam(_mat, "hgt", _tex); bool white = s.Setup.Sky == Era.Sim.Sky.Snow || s.Land.Desc.ValueKind == System.Text.Json.JsonValueKind.Object && (s.Land.Desc.TryGetProperty("gp", out var gp) || s.Land.Desc.TryGetProperty("st", out gp)) && gp.ValueEquals("snow"); RenderingServer.MaterialSetParam(_mat, "snow", white ? 1f : 0f); RenderingServer.MaterialSetParam(_mat, "half_m", Hm); RenderingServer.MaterialSetParam(_mat, "texels", (float)G); RenderingServer.MaterialSetRenderPriority(_mat, 20);
        _mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm, _mesh); _ins = RenderingServer.InstanceCreate2(_mm, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_ins, _mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(_ins, false); RenderingServer.InstanceSetCustomAabb(_ins, new Aabb(-900, -400, -900, 1800, 1200, 1800));
    }
    public void Frame(Stage s)
    {
        float br = 1 - .5f * s.Night; if (MathF.Abs(br - _br) > .01f) RenderingServer.MaterialSetParam(_mat, "bright", _br = br); N = 0; Paint?.Invoke(this); if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(_ins, false); } return; }
        if (N > _cap) { _cap = Math.Max(512, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)N)); RenderingServer.MultimeshAllocateData(_mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); _rd = RenderingServer.MultimeshGetBufferRdRid(_mm); RenderingServer.InstanceSetCustomAabb(_ins, new Aabb(-900, -400, -900, 1800, 1200, 1800)); }
        _dev.BufferUpdate(_rd, 0, (uint)(N * 80), MemoryMarshal.AsBytes(_d.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(_mm, N); if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(_ins, true); }
    }
    public void Unload(Stage s) { Paint = null; _br = 1; foreach (var r in new[] { _ins, _mm, _mat, _mesh, _tex }) if (r.IsValid) RenderingServer.FreeRid(r); _ins = _mm = _mat = _mesh = _tex = _rd = default; _cap = 0; _vis = false; }

    // 高度图上的地面，和着色器里算的一样；人在楼上、壕里时用它换算抬高多少
    public float Hgt(float x, float z) { float u = Math.Clamp((x + Hm) / St, 0, G - 1.001f), v = Math.Clamp((z + Hm) / St, 0, G - 1.001f); int i = (int)u, j = (int)v, k = j * G + i; float f = u - i, g = v - j; return (_h[k] * (1 - f) + _h[k + 1] * f) * (1 - g) + (_h[k + G] * (1 - f) + _h[k + G + 1] * f) * g; }

    // ---- 画法。w 横向、l 纵向（沿 dir），米；kind 见着色器 ----
    public void Dec(float x, float z, float dir, float w, float l, int kind, Color c, float a, float lift = 0, float p1 = 0, float p2 = 0, bool flat = false)
    {
        if (N >= Max) return; if (N == _d.Length) Array.Resize(ref _d, _d.Length * 2); ref var q = ref _d[N++]; var (s, k) = MathF.SinCos(dir); w *= .5f; l *= .5f; q.Xx = k * w; q.Yx = 0; q.Zx = s * l; q.Ox = x; q.Xy = 0; q.Yy = 1; q.Zy = 0; q.Oy = lift; q.Xz = -s * w; q.Yz = 0; q.Zz = k * l; q.Oz = z; q.Prev = c.R; q.PrevW = c.G; q.Cut = c.B; q.Spare = a; q.F0 = kind; q.F1 = p1; q.Mix = p2; q.Tag = flat ? 1 : 0;
    }
    public void Disc(float x, float z, float r, Color c, float a, float lift = 0) => Dec(x, z, 0, 2 * r, 2 * r, 1, c, a, lift, 0, 0, r < 4);
    public void Arrow(float x, float z, float dir, float w, float l, Color c, float a) => Dec(x, z, dir, w, l, 2, c, a);
    public void Ring(float x, float z, float r, Color c, float a, float t, float gap = 0)
    {
        if (r < 1.2f) { Disc(x, z, r, c, a); return; } int n = Math.Clamp((int)(r * 6.283f / Math.Clamp(r * .12f, 1.2f, 9)), 12, 90); float sg = 2 * r * MathF.Tan(MathF.PI / n) * (1 - gap) * 1.04f; for (int i = 0; i < n; i++) { float b = i * MathF.Tau / n; var (s, k) = MathF.SinCos(b); Dec(x + s * r, z + k * r, b, sg, t, 0, c, a); }
    }
    // 转了角度的方框；front：正面那条边粗一些
    public void Box(float x, float z, float dir, float hw, float hd, Color c, float a, float t, bool front = true)
    {
        var (s, k) = MathF.SinCos(dir); void E(float u, float v, float r, float L, float th, float al) => Dec(x + k * u + s * v, z - s * u + k * v, r, L, th, 0, c, al); int n = Math.Max(1, (int)(hw / 9)), m = Math.Max(1, (int)(hd / 9));
        for (int i = 0; i < n; i++) { float u = -hw + (i + .5f) * 2 * hw / n; E(u, hd, dir, 2 * hw / n * (front ? 1.02f : .62f) + (n == 1 ? t : 0), t * (front ? 1.5f : 1), a); E(u, -hd, dir, 2 * hw / n * .58f, t, a * .65f); }
        for (int i = 0; i < m; i++) { float v = -hd + (i + .5f) * 2 * hd / m; E(hw, v, dir + MathF.PI / 2, 2 * hd / m * .62f, t, a * .65f); E(-hw, v, dir + MathF.PI / 2, 2 * hd / m * .62f, t, a * .65f); }
    }
    // 虚线，往终点流动
    public void Dash(float x0, float z0, float x1, float z1, Color c, float a, float t, float flow = 0)
    {
        float dx = x1 - x0, dz = z1 - z0, L = MathF.Sqrt(dx * dx + dz * dz); if (L < .5f) return; float dir = MathF.Atan2(dx, dz), step = Math.Clamp(t * 9, 2.2f, 14); int n = Math.Max(1, (int)MathF.Ceiling(L / 24)); float sl = L / n, reps = MathF.Max(1, MathF.Round(sl / step)); for (int i = 0; i < n; i++) { float f = (i + .5f) / n; Dec(x0 + dx * f, z0 + dz * f, dir, t, sl, 4, c, a, 0, reps, flow); }
    }
    public void Seg(float x0, float z0, float x1, float z1, Color c, float a, float t, int kind = 0) { float dx = x1 - x0, dz = z1 - z0, L = MathF.Sqrt(dx * dx + dz * dz); if (L < .05f) return; float dir = MathF.Atan2(dx, dz); int n = Math.Max(1, (int)MathF.Ceiling(L / 24)); for (int i = 0; i < n; i++) { float f = (i + .5f) / n; Dec(x0 + dx * f, z0 + dz * f, dir, t, L / n * 1.01f, kind, c, a); } }
    // 区域的边：外沿一条线，里面淡出；多边形顺时针或逆时针都行，(cx,cz) 是里面一点
    public void Zone(ReadOnlySpan<Vector2> p, float cx, float cz, Color c, float a, float t, float band)
    {
        for (int i = 0; i < p.Length; i++)
        {
            var A = p[i]; var B = p[(i + 1) % p.Length]; Seg(A.X, A.Y, B.X, B.Y, c, a, t); if (band <= 0) continue; float dx = B.X - A.X, dz = B.Y - A.Y, L = MathF.Sqrt(dx * dx + dz * dz); if (L < 1) continue; float nx = -dz / L, nz = dx / L; if ((cx - A.X) * nx + (cz - A.Y) * nz < 0) { nx = -nx; nz = -nz; }
            float dir = MathF.Atan2(-nx, -nz); int n = Math.Max(1, (int)(L / 24)); for (int k = 0; k < n; k++) { float f = (k + .5f) / n; Dec(A.X + dx * f + nx * band / 2, A.Y + dz * f + nz * band / 2, dir, L / n, band, 3, c, a * .28f); }
        }
    }
    // 降落点：圈里一个 H
    public void Pad(float x, float z, float r, Color c, float a, float t) { Ring(x, z, r, c, a, t * 1.2f); Dec(x - r * .24f, z, 0, t * 2.2f, r * .8f, 0, c, a); Dec(x + r * .24f, z, 0, t * 2.2f, r * .8f, 0, c, a); Dec(x, z, MathF.PI / 2, t * 2.2f, r * .48f, 0, c, a); }
}