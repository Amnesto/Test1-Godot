using System;
using System.Runtime.InteropServices;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 画在海面上的线和圈：选中的船、要去哪、射界、误差圈。这里只管画；画什么由 SeaPlay 每帧通过 Paint 决定。做法同陆战的 MarkPart，高度跟着浪走
public sealed partial class SeaMarks : ISeaPart
{
    const int Max = 9000; public Action<SeaMarks> Paint; public int N; Inst[] _d = new Inst[512]; Rid _mesh, _mat, _mm, _ins, _rd; int _cap; bool _vis; RenderingDevice _dev; float _br = 1, _w, _step = 24;
    public static readonly Color Cream = new(.93f, .90f, .80f), Red = new(.95f, .15f, .09f), Aim = new(1, .62f, .22f), Fire = new(1, .36f, .08f), Sky = new(.45f, .78f, 1), Good = new(.55f, .92f, .48f), Msl = new(1, .78f, .28f);
    public void Prepare(SeaStage s) { }
    public void Load(SeaStage s)
    {
        _dev = RenderingServer.GetRenderingDevice(); const int K = 7; var P = new Vector3[K * K]; var I = new int[(K - 1) * (K - 1) * 6]; for (int j = 0; j < K; j++) for (int i = 0; i < K; i++) P[j * K + i] = new Vector3((float)i / (K - 1) - .5f, 0, (float)j / (K - 1) - .5f); int n = 0; for (int j = 0; j < K - 1; j++) for (int i = 0; i < K - 1; i++) { int a = j * K + i; I[n++] = a; I[n++] = a + 1; I[n++] = a + K; I[n++] = a + 1; I[n++] = a + K + 1; I[n++] = a + K; }
        var ar = new Godot.Collections.Array(); ar.Resize((int)Mesh.ArrayType.Max); ar[(int)Mesh.ArrayType.Vertex] = P; ar[(int)Mesh.ArrayType.Index] = I; _mesh = RenderingServer.MeshCreate(); Assets.UploadTriangles(_mesh, ar); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, Assets.Gd("sea_mark_line").GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, 20);
        var w = s.Env.Waves; var A = new Vector4[Waves.N]; var D = new Vector4[Waves.N]; for (int i = 0; i < Waves.N; i++) { A[i] = new(w.A[i], w.Kx[i], w.Kz[i], MathF.Tau / w.K[i]); D[i] = new(w.Dx[i], w.Dz[i], w.K[i], 0); } RenderingServer.MaterialSetParam(_mat, "wa", A); RenderingServer.MaterialSetParam(_mat, "wd", D); RenderingServer.MaterialSetParam(_mat, "ws", w.S);
        _w = s.Host.Battle.R * 3; _mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm, _mesh); _ins = RenderingServer.InstanceCreate2(_mm, s.Scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_ins, _mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(_ins, false); Box0();
    }
    void Box0() => RenderingServer.InstanceSetCustomAabb(_ins, new Aabb(-_w, -200, -_w, 2 * _w, 400, 2 * _w));
    public void Frame(SeaStage s)
    {
        float br = 1 - .5f * s.Night; if (MathF.Abs(br - _br) > .01f) RenderingServer.MaterialSetParam(_mat, "bright", _br = br); N = 0; _step = Math.Clamp((s.Rig?.D ?? 400) * .07f, 24, 1500); Paint?.Invoke(this); if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(_ins, false); } return; }
        RenderingServer.MaterialSetParam(_mat, "wp", s.PhEye); RenderingServer.MaterialSetParam(_mat, "mid", s.Mid); if (N > _cap) { _cap = Math.Max(512, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)N)); RenderingServer.MultimeshAllocateData(_mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); _rd = RenderingServer.MultimeshGetBufferRdRid(_mm); Box0(); }
        _dev.BufferUpdate(_rd, 0, (uint)(N * 80), MemoryMarshal.AsBytes(_d.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(_mm, N); if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(_ins, true); }
    }
    public void Unload(SeaStage s) { Paint = null; _br = 1; foreach (var r in new[] { _ins, _mm, _mat, _mesh }) if (r.IsValid) RenderingServer.FreeRid(r); _ins = _mm = _mat = _mesh = _rd = default; _cap = 0; _vis = false; }

    // ---- 画法。w 横向、l 纵向（沿 dir），米；kind 见着色器 ----
    public void Dec(float x, float z, float dir, float w, float l, int kind, Color c, float a, float p1 = 0, float p2 = 0)
    {
        if (N >= Max) return; if (N == _d.Length) Array.Resize(ref _d, _d.Length * 2); ref var q = ref _d[N++]; var (s, k) = MathF.SinCos(dir); w *= .5f; l *= .5f; q.Xx = k * w; q.Yx = 0; q.Zx = s * l; q.Ox = x; q.Xy = 0; q.Yy = 1; q.Zy = 0; q.Oy = 0; q.Xz = -s * w; q.Yz = 0; q.Zz = k * l; q.Oz = z; q.Prev = c.R; q.PrevW = c.G; q.Cut = c.B; q.Spare = a; q.F0 = kind; q.F1 = p1; q.Mix = p2; q.Tag = 0;
    }
    public void Disc(float x, float z, float r, Color c, float a) => Dec(x, z, 0, 2 * r, 2 * r, 1, c, a);
    public void Arrow(float x, float z, float dir, float w, float l, Color c, float a) => Dec(x, z, dir, w, l, 2, c, a);
    // 椭圆：a 横向半轴，b 纵向半轴（沿 dir）。gap 每段空出几成，虚线圈用
    public void Oval(float x, float z, float dir, float a, float b, Color c, float al, float t, float gap = 0, int seg = 0)
    {
        int n = seg > 0 ? seg : Math.Clamp((int)(MathF.Max(a, b) * 6.283f / Math.Clamp(MathF.Max(a, b) * .12f, 1.2f, _step)), 28, 120); var (s, k) = MathF.SinCos(dir); float px = 0, pz = b; for (int i = 1; i <= n; i++) { var (si, co) = MathF.SinCos(MathF.Tau * i / n); float u = a * si, v = b * co, mx = (u + px) / 2, mz = (v + pz) / 2, dx = u - px, dz = v - pz, L = MathF.Sqrt(dx * dx + dz * dz); Dec(x + k * mx + s * mz, z - s * mx + k * mz, dir + MathF.Atan2(dx, dz), t, L * (1 - gap) * 1.03f, 0, c, al); px = u; pz = v; }
    }
    public void Ring(float x, float z, float r, Color c, float a, float t, float gap = 0, int seg = 0) => Oval(x, z, 0, r, r, c, a, t, gap, seg);
    // 虚线，往终点流动
    public void Dash(float x0, float z0, float x1, float z1, Color c, float a, float t, float flow = 0)
    {
        float dx = x1 - x0, dz = z1 - z0, L = MathF.Sqrt(dx * dx + dz * dz); if (L < 1) return; float dir = MathF.Atan2(dx, dz), step = MathF.Max(t * 9, 3); int n = Math.Clamp((int)MathF.Ceiling(L / _step), 1, 60); float sl = L / n, reps = MathF.Max(1, MathF.Round(sl / step)); for (int i = 0; i < n; i++) { float f = (i + .5f) / n; Dec(x0 + dx * f, z0 + dz * f, dir, t, sl, 4, c, a, reps, flow); }
    }
    public void Seg(float x0, float z0, float x1, float z1, Color c, float a, float t) { float dx = x1 - x0, dz = z1 - z0, L = MathF.Sqrt(dx * dx + dz * dz); if (L < .1f) return; float dir = MathF.Atan2(dx, dz); int n = Math.Clamp((int)MathF.Ceiling(L / _step), 1, 60); for (int i = 0; i < n; i++) { float f = (i + .5f) / n; Dec(x0 + dx * f, z0 + dz * f, dir, t, L / n * 1.01f, 0, c, a); } }
    // 从外沿往 (cx,cz) 那边淡进去的一条
    public void Band(float x0, float z0, float x1, float z1, float cx, float cz, float w, Color c, float a) { float dx = x1 - x0, dz = z1 - z0, L = MathF.Sqrt(dx * dx + dz * dz); if (L < .1f) return; float mx = (x0 + x1) / 2, mz = (z0 + z1) / 2, ix = cx - mx, iz = cz - mz, il = MathF.Max(1, MathF.Sqrt(ix * ix + iz * iz)); w = MathF.Min(w, il); ix /= il; iz /= il; Dec(mx + ix * w / 2, mz + iz * w / 2, MathF.Atan2(-ix, -iz), L * 1.02f, w, 3, c, a); }
}
public sealed partial class SeaViewParts { static partial void UiReg(SeaViewParts p) => p.Marks = new SeaMarks(); }
