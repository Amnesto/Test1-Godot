using System;
using System.Runtime.InteropServices;
using Godot;

namespace Era.View;

// 直接用显卡做的活：烘替身贴图、烘地面、撒草
static class Gpu
{
    public static RenderingDevice D => RenderingServer.GetRenderingDevice();
    static string Src(string file, string def, string stage) => "#version 450\n#extension GL_KHR_vulkan_glsl : enable\n#define " + stage + "\n" + def + "\n" + FileAccess.GetFileAsString("res://shaders/" + file);

    public static Rid Compute(string file, string def = "")
    {
        using var s = new RDShaderSource { Language = RenderingDevice.ShaderLanguage.Glsl, SourceCompute = Src(file, def, "COMPUTE") }; using var b = D.ShaderCompileSpirVFromSource(s, true); if (b.CompileErrorCompute != "") throw new Exception(file + "：" + b.CompileErrorCompute); return D.ShaderCreateFromSpirV(b, file);
    }
    public static Rid Draw(string file, string def = "")
    {
        using var s = new RDShaderSource { Language = RenderingDevice.ShaderLanguage.Glsl, SourceVertex = Src(file, def, "VERT"), SourceFragment = Src(file, def, "FRAG") }; using var b = D.ShaderCompileSpirVFromSource(s, true); if (b.CompileErrorVertex + b.CompileErrorFragment != "") throw new Exception(file + "：" + b.CompileErrorVertex + b.CompileErrorFragment); return D.ShaderCreateFromSpirV(b, file);
    }
    public static Rid Tex(int w, int h, RenderingDevice.DataFormat f, RenderingDevice.TextureUsageBits use, int mips = 1, RenderingDevice.TextureSamples smp = RenderingDevice.TextureSamples.Samples1, byte[] data = null)
    {
        using var t = new RDTextureFormat { Width = (uint)w, Height = (uint)h, Format = f, UsageBits = use, Mipmaps = (uint)mips, Samples = smp }; using var v = new RDTextureView(); return D.TextureCreate(t, v, data == null ? null : [data]);
    }
    public static RDUniform U(int bind, RenderingDevice.UniformType t, params Rid[] ids) { var u = new RDUniform { Binding = bind, UniformType = t }; foreach (var r in ids) u.AddId(r); return u; }
    public static ReadOnlySpan<byte> B<T>(ReadOnlySpan<T> a) where T : unmanaged => MemoryMarshal.AsBytes(a);

    // 逐级缩小：每级是上一级 2×2 的平均。颜色、法线都是乘过覆盖率的，直接平均就对
    public static void Mips(Rid tex, int size, int mips)
    {
        var sh = Compute("tree_mip.gdshaderinc"); var pipe = D.ComputePipelineCreate(sh); using var view = new RDTextureView(); var sl = new Rid[mips]; for (int i = 0; i < mips; i++) sl[i] = D.TextureCreateSharedFromSlice(view, tex, 0, (uint)i, 1, RenderingDevice.TextureSliceType.Slice2D);
        var sets = new Rid[mips]; for (int i = 1; i < mips; i++) sets[i] = D.UniformSetCreate([U(0, RenderingDevice.UniformType.Image, sl[i - 1]), U(1, RenderingDevice.UniformType.Image, sl[i])], sh, 0);
        for (int i = 1; i < mips; i++) { var l = D.ComputeListBegin(); D.ComputeListBindComputePipeline(l, pipe); D.ComputeListBindUniformSet(l, sets[i], 0); uint n = (uint)Math.Max(1, ((size >> i) + 7) / 8); D.ComputeListDispatch(l, n, n, 1); D.ComputeListEnd(); }
        for (int i = 1; i < mips; i++) D.FreeRid(sets[i]); foreach (var r in sl) D.FreeRid(r); D.FreeRid(pipe); D.FreeRid(sh);
    }
}

// 植物实例：3×4 矩阵加四个数，64 字节
[StructLayout(LayoutKind.Sequential)]
struct PInst
{
    public float Xx, Yx, Zx, Ox, Xy, Yy, Zy, Oy, Xz, Yz, Zz, Oz; public float A, B, C, D;
    public void Set(in Basis b, Vector3 o, float s) { Xx = b.X.X * s; Yx = b.Y.X * s; Zx = b.Z.X * s; Ox = o.X; Xy = b.X.Y * s; Yy = b.Y.Y * s; Zy = b.Z.Y * s; Oy = o.Y; Xz = b.X.Z * s; Yz = b.Y.Z * s; Zz = b.Z.Z * s; Oz = o.Z; }
}

// 一种网格的一批植物
sealed class PBatch
{
    readonly Rid _mm, _ins; Rid _rd; public PInst[] D = new PInst[16]; public int N; int _cap; bool _vis; readonly float _r; readonly RenderingDevice _dev;
    public PBatch(Rid mesh, Rid scenario, bool shadow, float r, Rid mat = default)
    {
        _dev = Gpu.D; _r = r; _mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm, mesh); _ins = RenderingServer.InstanceCreate2(_mm, scenario); if (mat.IsValid) RenderingServer.InstanceGeometrySetMaterialOverride(_ins, mat);
        RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, shadow ? RenderingServer.ShadowCastingSetting.ShadowsOnly : RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(_ins, false);
    }
    public ref PInst Add() { if (N == D.Length) Array.Resize(ref D, N * 2); return ref D[N++]; }
    public void Flush()
    {
        if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(_ins, false); } return; }
        if (N > _cap) { _cap = Math.Max(16, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)N)); RenderingServer.MultimeshAllocateData(_mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, false, true); _rd = RenderingServer.MultimeshGetBufferRdRid(_mm); }
        float x0 = 1e9f, y0 = 1e9f, z0 = 1e9f, x1 = -1e9f, y1 = -1e9f, z1 = -1e9f; foreach (ref readonly var q in D.AsSpan(0, N)) { x0 = MathF.Min(x0, q.Ox); x1 = MathF.Max(x1, q.Ox); y0 = MathF.Min(y0, q.Oy); y1 = MathF.Max(y1, q.Oy); z0 = MathF.Min(z0, q.Oz); z1 = MathF.Max(z1, q.Oz); }
        RenderingServer.InstanceSetCustomAabb(_ins, new Aabb(x0 - _r, y0 - 2, z0 - _r, x1 - x0 + 2 * _r, y1 - y0 + 2 + 2 * _r, z1 - z0 + 2 * _r)); _dev.BufferUpdate(_rd, 0, (uint)(N * 64), MemoryMarshal.AsBytes(D.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(_mm, N);
        if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(_ins, true); }
    }
    public void Free() { RenderingServer.FreeRid(_ins); RenderingServer.FreeRid(_mm); }
}
