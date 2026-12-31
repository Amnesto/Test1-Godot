using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using Era.Sim;
using Godot;

namespace Era.View;

// 草和庄稼。每帧由计算着色器在镜头看得见的地里撒：哪一格长什么、多高、什么颜色、踩倒了没有。显卡自己数出要画几丛，处理器只发几条命令
sealed class Grass
{
    [StructLayout(LayoutKind.Sequential)] struct Push { public Vector4 F0, F1, F2, F3, Eye, R; public int X, Z, Cap, Flag; public Vector4 K; }
    // 一批：一个网格加显卡写的实例表
    sealed class Batch
    {
        public readonly Rid Mm, Ins, Buf, Cmd; public readonly int Cap; bool _on;
        public Batch(Rid mesh, Rid mat, int cap, Rid scenario) { Cap = cap; Mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(Mm, mesh); RenderingServer.MultimeshAllocateData(Mm, cap, RenderingServer.MultimeshTransformFormat.Transform3D, false, false, true); Buf = RenderingServer.MultimeshGetBufferRdRid(Mm); Cmd = RenderingServer.MultimeshGetCommandBufferRdRid(Mm); Ins = RenderingServer.InstanceCreate2(Mm, scenario); RenderingServer.InstanceGeometrySetMaterialOverride(Ins, mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(Ins, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(Ins, new Aabb(-1000, -200, -1000, 2000, 800, 2000)); RenderingServer.InstanceSetVisible(Ins, false); }
        public void Show(bool v) { if (v == _on) return; _on = v; RenderingServer.InstanceSetVisible(Ins, v); }
        public void Clear() => Gpu.D.BufferUpdate(Cmd, 4, 4, Zero);
        public void Free() { RenderingServer.FreeRid(Ins); RenderingServer.FreeRid(Mm); }
    }
    sealed class Ring { public Batch B; public float R0, R1, Cell; public Rid Set, Mesh, Mat; }
    sealed class Row { public int Kind; public float Gap, Step, Soft; public Batch Near, Far; public Rid Set, Mat; }
    static readonly byte[] Zero = new byte[4]; readonly byte[] _pb = new byte[128];

    readonly List<Ring> _ring = []; readonly List<Row> _row = []; Rid _shG, _ppG, _shR, _ppR, _setG, _setR; int _flag; Soil _soil; int[] _kinds; readonly List<ShaderMaterial> _mat = [];

    public void Prepare(Stage s)
    {
        var P = Trees.Pal(s); float sn = P.GetProperty("sn").GetSingle(); _flag = (sn > .9f ? 2 : 0) | (s.Land.Det != null ? 4 : 0); var k = new SortedSet<int> { 100 }; if (s.Land.Desc.TryGetProperty("cr", out var cr) && cr.ValueKind == JsonValueKind.Array) foreach (var c in cr.EnumerateArray()) if (c[0].GetInt32() + 1 is var t && t is 6 or 10 or 11 or 14 or 16 or 17) k.Add(t); _kinds = [.. k];
    }

    static Rid Clump(int blades, int seg)
    {
        var p = new Vector3[blades * (seg * 2 + 1)]; var x = new int[blades * (seg * 2 - 1) * 3]; int o = 0, i = 0; for (int b = 0; b < blades; b++) { int a = o; for (int s = 0; s < seg; s++) { p[o++] = new(-1, (float)s / seg, b); p[o++] = new(1, (float)s / seg, b); } p[o++] = new(0, 1, b); for (int s = 0; s < seg - 1; s++, a += 2) { x[i++] = a; x[i++] = a + 1; x[i++] = a + 3; x[i++] = a; x[i++] = a + 3; x[i++] = a + 2; } x[i++] = a; x[i++] = a + 1; x[i++] = a + 2; }
        var q = new Godot.Collections.Array(); q.Resize((int)Mesh.ArrayType.Max); q[(int)Mesh.ArrayType.Vertex] = p; q[(int)Mesh.ArrayType.Index] = x; var m = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(m, q); return m;
    }
    Rid Mat(string file, string def) { var m = new ShaderMaterial { Shader = Assets.Code("shader_type spatial;\n" + Species.Env + def + $"#include \"res://shaders/{file}\"\n") }; _mat.Add(m); return m.GetRid(); }

    float _radius;
    public void Load(Stage s, Soil soil, Wear wear)
    {
        _radius = s.Land.Radius;
        var D = Gpu.D; _soil = soil; _noise = Assets.Tex("tex/noise.webp", false); var noise = RenderingServer.TextureGetRdTexture(_noise.GetRid()); using var ss = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Linear, MagFilter = RenderingDevice.SamplerFilter.Linear, RepeatU = RenderingDevice.SamplerRepeatMode.Repeat, RepeatV = RenderingDevice.SamplerRepeatMode.Repeat }; _rep = D.SamplerCreate(ss);
        _shG = Gpu.Compute("grass_sow.gdshaderinc", "#define SOW\n" + "#define DN " + s.Land.Detail + "\n"); _ppG = D.ComputePipelineCreate(_shG); _shR = Gpu.Compute("grass_sow.gdshaderinc", "#define ROW\n" + "#define DN " + s.Land.Detail + "\n"); _ppR = D.ComputePipelineCreate(_shR); const RenderingDevice.UniformType st = RenderingDevice.UniformType.SamplerWithTexture, sb = RenderingDevice.UniformType.StorageBuffer;
        Rid Base(Rid sh) => D.UniformSetCreate([Gpu.U(0, sb, wear.Buf), Gpu.U(1, st, soil.Lin, soil.C), Gpu.U(2, st, soil.Lin, soil.M), Gpu.U(3, st, soil.Pt, soil.T), Gpu.U(4, st, soil.Pt, soil.H), Gpu.U(5, st, _rep, noise)], sh, 0); _setG = Base(_shG); _setR = Base(_shR);
        var q = s.Q; float bl = q.Blade / 150f; int n = q.Blades; if (n > 0) { Add(0, 0, 24 * bl, .20f, Math.Max(6, n), 5, 1, 26000); Add(1, 17 * bl, 76 * bl, .46f, Math.Max(5, (int)(n * .70f)), 2, 1.45f, 52000); } Add(2, n > 0 ? 58 * bl : 0, MathF.Min(200, q.Grass > 0 ? q.Grass * .6f : 150), 1.02f, 8, 1, 1.5f, 60000); Add(3, 150, Math.Max(q.Grass * 1.3f, q.Crop * .8f), 2.3f, 8, 1, 2.1f, 60000); if (q.Grass <= 0) _flag |= 1;
        void Add(int i, float r0, float r1, float cell, int blades, int seg, float wd, int cap) { var g = new Ring { R0 = r0, R1 = r1, Cell = cell, Mesh = Clump(blades, seg), Mat = Mat("grass.gdshaderinc", $"#define RG {i}\n#define CC {cell.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)}\n#define WD {wd.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}\n") }; g.B = new Batch(g.Mesh, g.Mat, cap, s.Scenario); g.Set = D.UniformSetCreate([Gpu.U(0, sb, g.B.Buf), Gpu.U(1, sb, g.B.Cmd)], _shG, 1); _ring.Add(g); }
        foreach (int k in _kinds)
        {
            var (gap, step, soft) = k switch { 11 => (.683f, .30f, .10f), 10 => (.683f, .24f, .14f), 6 => (.683f, .42f, .03f), 17 => (.683f, .34f, .04f), 14 => (1.366f, 1.05f, .02f), 16 => (2.732f, 2.6f, 0f), _ => (.52f, .52f, .24f) }; var w = new Row { Kind = k, Gap = gap, Step = step, Soft = soft, Mat = Mat("crop.gdshaderinc", "") }; RenderingServer.MaterialSetParam(w.Mat, "soft", soft); w.Near = new Batch(CropMesh.Get(k, false).Mesh, w.Mat, 9000, s.Scenario); w.Far = new Batch(CropMesh.Get(k, true).Mesh, w.Mat, 40000, s.Scenario);
            w.Set = D.UniformSetCreate([Gpu.U(0, sb, w.Near.Buf), Gpu.U(1, sb, w.Near.Cmd), Gpu.U(2, sb, w.Far.Buf), Gpu.U(3, sb, w.Far.Cmd)], _shR, 1); _row.Add(w);
        }
    }
    Rid _rep; Texture2D _noise; // 贴图对象要留着，被回收了参数组也跟着没
    // 成行的庄稼网格画到多远，再远用叶片
    public static float RowFar(Stage s) => s.Q.Blade > 0 ? s.Q.Blade * .72f : 60;

    static Vector4 V(Plane p) => new(p.Normal.X, p.Normal.Y, p.Normal.Z, p.D);
    public void Frame(Stage s)
    {
        var fr = s.Cam.GetFrustum(); var eye = s.Eye; float zk = Math.Clamp(s.Fovk, 1, 3), alt = eye.Y - s.Land.Bare(Math.Clamp(eye.X, -_radius, _radius), Math.Clamp(eye.Z, -_radius, _radius)); Span<Vector3> dir = stackalloc Vector3[9]; var vp = s.Root.GetViewport().GetVisibleRect().Size; for (int i = 0; i < 9; i++) dir[i] = s.Cam.ProjectRayNormal(new Vector2(vp.X * (i % 3) * .5f, vp.Y * (i / 3) * .5f)); // 含边框中点，球面鼓出去的部分也罩得住
        var p = new Push { F0 = V(fr[2]), F1 = V(fr[3]), F2 = V(fr[4]), F3 = V(fr[5]) }; foreach (var g in _ring) g.B.Clear(); foreach (var w in _row) { w.Near.Clear(); w.Far.Clear(); }
        float rf = RowFar(s) * zk; long l = -1; var D = Gpu.D;
        foreach (var g in _ring)
        {
            float r1 = g.R1 * zk, r0 = g.R0 * zk; if (alt > r1 * .96f || !Box(eye, dir, r1, out var a, out var b)) { g.B.Show(false); continue; } g.B.Show(true); if (l < 0) l = D.ComputeListBegin(); D.ComputeListBindComputePipeline(l, _ppG); D.ComputeListBindUniformSet(l, _setG, 0); D.ComputeListBindUniformSet(l, g.Set, 1); int i0 = (int)MathF.Floor(a.X / g.Cell) - 1, j0 = (int)MathF.Floor(a.Y / g.Cell) - 1, i1 = (int)MathF.Ceiling(b.X / g.Cell) + 1, j1 = (int)MathF.Ceiling(b.Y / g.Cell) + 1;
            p.Eye = new(eye.X, eye.Y, eye.Z, g.Cell); p.R = new(r0 * .80f, r0 > 0 ? r0 * 1.12f : 0, r1 * .74f, r1); p.X = i0; p.Z = j0; p.Cap = g.B.Cap; p.Flag = _flag; p.K = new(rf, 0, 0, 0); Go(l, p, i1 - i0, j1 - j0);
        }
        foreach (var w in _row)
        {
            float r1 = rf; bool on = alt < r1 && Box(eye, dir, r1, out _, out _); w.Near.Show(on); w.Far.Show(on); if (!on) continue; Box(eye, dir, r1, out var a, out var b); if (l < 0) l = D.ComputeListBegin(); D.ComputeListBindComputePipeline(l, _ppR); D.ComputeListBindUniformSet(l, _setR, 0); D.ComputeListBindUniformSet(l, w.Set, 1);
            p.Eye = new(eye.X, eye.Y, eye.Z, 0); p.R = new(0, 0, r1 * .82f, r1); p.Cap = w.Near.Cap; p.Flag = w.Far.Cap; for (int d = 0; d < 2; d++)
            {
                if (w.Kind > 99 && d == 1) break; float x0, x1, z0, z1; if (w.Kind > 99) { x0 = a.X; x1 = b.X; z0 = a.Y; z1 = b.Y; } else { x0 = z0 = 1e9f; x1 = z1 = -1e9f; for (int c = 0; c < 4; c++) { float x = (c & 1) == 0 ? a.X : b.X, z = c < 2 ? a.Y : b.Y, u = x * .9928f + z * .1197f + 9 * MathF.Sin(z / 210), v = -x * .1197f + z * .9928f + 10 * MathF.Sin(x / 260 + 1); if (d == 1) (u, v) = (v, u); x0 = MathF.Min(x0, u - 3); x1 = MathF.Max(x1, u + 3); z0 = MathF.Min(z0, v - 3); z1 = MathF.Max(z1, v + 3); } }
                int i0 = (int)MathF.Floor(x0 / w.Step), i1 = (int)MathF.Ceiling(x1 / w.Step), j0 = (int)MathF.Floor(z0 / w.Gap) - 1, j1 = (int)MathF.Ceiling(z1 / w.Gap) + 1; p.X = i0; p.Z = j0; p.K = new(d == 1 ? -w.Kind : w.Kind, w.Gap, w.Step, MathF.Min(24 * zk * MathF.Max(.5f, s.Q.Blade / 150f), r1 * .4f)); Go(l, p, i1 - i0, j1 - j0);
            }
        }
        if (l >= 0) D.ComputeListEnd();
    }
    void Go(long l, in Push p, int nx, int nz) { MemoryMarshal.Write(_pb, p); Gpu.D.ComputeListSetPushConstant(l, _pb, 128); Gpu.D.ComputeListDispatch(l, (uint)((nx + 7) / 8), (uint)((nz + 7) / 8), 1); }
    // 镜头里 r 米以内罩住的地面范围
    bool Box(Vector3 e, ReadOnlySpan<Vector3> d, float r, out Vector2 a, out Vector2 b) { a = b = new(e.X, e.Z); foreach (var v in d) { var q = new Vector2(e.X + v.X * r, e.Z + v.Z * r); a = a.Min(q); b = b.Max(q); } a = a.Max(new Vector2(-_radius, -_radius)); b = b.Min(new Vector2(_radius, _radius)); return a.X < b.X && a.Y < b.Y; }

    // 开发用：每一批实际画了几丛
    public string Stat() { var D = Gpu.D; string N(Batch b) => BitConverter.ToUInt32(D.BufferGetData(b.Cmd, 4, 4)).ToString(); var a = new List<string>(); foreach (var g in _ring) a.Add(N(g.B)); foreach (var w in _row) a.Add($"{w.Kind}:{N(w.Near)}+{N(w.Far)}"); return "草 " + string.Join(' ', a); }
    public void Free() { var D = Gpu.D; foreach (var g in _ring) { D.FreeRid(g.Set); g.B.Free(); RenderingServer.FreeRid(g.Mesh); } foreach (var w in _row) { D.FreeRid(w.Set); w.Near.Free(); w.Far.Free(); } _ring.Clear(); _row.Clear(); foreach (var r in (Rid[])[_setG, _setR, _ppG, _ppR, _shG, _shR, _rep]) if (r.IsValid) D.FreeRid(r); foreach (var m in _mat) m.Dispose(); _mat.Clear(); _noise?.Dispose(); _noise = null; }
}
