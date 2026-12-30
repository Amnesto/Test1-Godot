using System;
using System.Runtime.InteropServices;
using Godot;

namespace Era.View;

// 全局着色器参数。名字和含义见 shaders/globals.gdshaderinc；g_noise g_soil g_dust 由 Assets.Init 先建好
public static class Globals
{
    static readonly StringName Time = "g_time", Wind = "g_wind", Sun = "g_sun", SunCol = "g_suncol", Night = "g_night", Wet = "g_wet", Snow = "g_snow", Zen = "g_zen", Hor = "g_hor", Gnd = "g_gnd", Fgc = "g_fgc", Glo = "g_glo", Fg = "g_fg", Soil = "g_soil", Dust = "g_dust"; static bool _on;

    public static void Init()
    {
        if (_on) return; _on = true; void F(StringName n, float v) => RenderingServer.GlobalShaderParameterAdd(n, RenderingServer.GlobalShaderParameterType.Float, v); void V(StringName n, float x, float y, float z, float w) => RenderingServer.GlobalShaderParameterAdd(n, RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(x, y, z, w));
        F(Time, 0); F(Night, 0); F(Wet, 0); F(Snow, 0); V(Wind, 2.2f, 0, .8f, .3f); V(Sun, -.576f, .628f, .523f, 39); V(SunCol, 3.05f, 2.78f, 2.35f, 0); V(Zen, .34f, .45f, .68f, 0); V(Hor, .52f, .56f, .62f, 0); V(Gnd, .17f, .155f, .115f, 0); V(Fgc, .545f, .61f, .69f, 0); V(Glo, 1.05f, .96f, .80f, 0); V(Fg, 1, 1, 0, 1);
    }

    static Vector4 V4(Vector3 v, float w = 0) => new(v.X, v.Y, v.Z, w);
    static void Set(StringName n, Variant v) => RenderingServer.GlobalShaderParameterSet(n, v);

    // 天气、时刻变了才调
    public static void Light(in Mood m, Vector3 wind) { Set(Sun, V4(m.Sun, m.El)); Set(SunCol, V4(m.SunC, m.Clear)); Set(Zen, V4(m.Zen)); Set(Hor, V4(m.Hor)); Set(Gnd, V4(m.Gnd)); Set(Fgc, V4(m.FgC)); Set(Glo, V4(m.Glo)); Set(Fg, m.Fg); Set(Night, m.Night); Set(Wind, V4(wind, Mathf.Clamp(wind.Length() / 12, 0, 1))); }
    public static void Tick(float t) => Set(Time, t);
    public static void Ground(float wet, float snow) { Set(Wet, wet); Set(Snow, snow); }
    // 地上的土色、扬尘的颜色；worn 衣服旧的程度 0..1
    public static void Earth(Vector3 soil, Vector3 dust, float worn) { Set(Soil, V4(soil, worn)); Set(Dust, V4(dust)); }
}

// 直接让显卡干活的小工具：计算着色器、画进贴图、只改贴图的一块。都在主线程调用
static class Rd
{
    public static RenderingDevice D => RenderingServer.GetRenderingDevice();
    static string Src(string files, string def, string stage) { var s = "#version 450\n#extension GL_KHR_vulkan_glsl : enable\n#define " + stage + "\n" + def + "\n"; foreach (var f in files.Split('+')) s += FileAccess.GetFileAsString("res://shaders/" + f + ".gdshaderinc") + "\n"; return s; }

    // files 用 + 连接几个文件，按顺序拼起来
    public static Rid Compute(string files, string def = "") { using var s = new RDShaderSource { Language = RenderingDevice.ShaderLanguage.Glsl, SourceCompute = Src(files, def, "COMPUTE") }; using var b = D.ShaderCompileSpirVFromSource(s, true); if (b.CompileErrorCompute != "") throw new Exception(files + "：" + b.CompileErrorCompute); return D.ShaderCreateFromSpirV(b, files); }
    public static Rid Draw(string files, string def = "") { using var s = new RDShaderSource { Language = RenderingDevice.ShaderLanguage.Glsl, SourceVertex = Src(files, def, "VERT"), SourceFragment = Src(files, def, "FRAG") }; using var b = D.ShaderCompileSpirVFromSource(s, true); if (b.CompileErrorVertex + b.CompileErrorFragment != "") throw new Exception(files + "：" + b.CompileErrorVertex + b.CompileErrorFragment); return D.ShaderCreateFromSpirV(b, files); }

    public const RenderingDevice.TextureUsageBits Use = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanUpdateBit | RenderingDevice.TextureUsageBits.CanCopyToBit | RenderingDevice.TextureUsageBits.CanCopyFromBit;
    public static Rid Tex(int w, int h, RenderingDevice.DataFormat f, int mips = 1, bool target = false, byte[] data = null)
    {
        using var t = new RDTextureFormat { Width = (uint)w, Height = (uint)h, Format = f, UsageBits = Use | (target ? RenderingDevice.TextureUsageBits.ColorAttachmentBit : 0), Mipmaps = (uint)mips }; if (f == RenderingDevice.DataFormat.R8G8B8A8Unorm) { t.AddShareableFormat(f); t.AddShareableFormat(RenderingDevice.DataFormat.R8G8B8A8Srgb); }
        using var v = new RDTextureView(); var r = D.TextureCreate(t, v, data == null ? [] : [data]); if (!r.IsValid) throw new Exception($"显存里建不出 {w}×{h} 的贴图"); return r;
    }
    public static Rid Mip(Rid tex, int m) { using var v = new RDTextureView(); return D.TextureCreateSharedFromSlice(v, tex, 0, (uint)m, 1, RenderingDevice.TextureSliceType.Slice2D); }
    public static int Mips(int n) { int m = 1; while (n > 1) { n >>= 1; m++; } return m; }
    public static Rid Sampler(bool linear, bool repeat = false) { using var s = new RDSamplerState { MinFilter = linear ? RenderingDevice.SamplerFilter.Linear : RenderingDevice.SamplerFilter.Nearest, MagFilter = linear ? RenderingDevice.SamplerFilter.Linear : RenderingDevice.SamplerFilter.Nearest, MipFilter = RenderingDevice.SamplerFilter.Nearest, RepeatU = repeat ? RenderingDevice.SamplerRepeatMode.Repeat : RenderingDevice.SamplerRepeatMode.ClampToEdge, RepeatV = repeat ? RenderingDevice.SamplerRepeatMode.Repeat : RenderingDevice.SamplerRepeatMode.ClampToEdge }; return D.SamplerCreate(s); }
    public static RDUniform Img(int bind, Rid tex) { var u = new RDUniform { Binding = bind, UniformType = RenderingDevice.UniformType.Image }; u.AddId(tex); return u; }
    public static RDUniform Smp(int bind, Rid sampler, Rid tex) { var u = new RDUniform { Binding = bind, UniformType = RenderingDevice.UniformType.SamplerWithTexture }; u.AddId(sampler); u.AddId(tex); return u; }
    public static RDUniform Buf(int bind, Rid buf, bool uniform = false) { var u = new RDUniform { Binding = bind, UniformType = uniform ? RenderingDevice.UniformType.UniformBuffer : RenderingDevice.UniformType.StorageBuffer }; u.AddId(buf); return u; }
    public static Rid Set(Rid shader, params RDUniform[] u) { var a = new Godot.Collections.Array<RDUniform>(u); var r = D.UniformSetCreate(a, shader, 0); foreach (var q in u) q.Dispose(); if (!r.IsValid) throw new Exception("着色器参数对不上"); return r; }
    public static ReadOnlySpan<byte> B<T>(ReadOnlySpan<T> a) where T : unmanaged => MemoryMarshal.AsBytes(a);
    public static void Free(ref Rid r) { if (r.IsValid) D.FreeRid(r); r = default; }
    public static void FreeRs(ref Rid r) { if (r.IsValid) RenderingServer.FreeRid(r); r = default; }

    public static void Run(Rid pipe, Rid set, int w, int h, int group, ReadOnlySpan<byte> push = default)
    {
        var l = D.ComputeListBegin(); D.ComputeListBindComputePipeline(l, pipe); D.ComputeListBindUniformSet(l, set, 0); if (push.Length > 0) D.ComputeListSetPushConstant(l, push, (uint)push.Length); D.ComputeListDispatch(l, (uint)((w + group - 1) / group), (uint)((h + group - 1) / group), 1); D.ComputeListEnd();
    }
}

// 逐级缩小一张 RGBA8 贴图；只改过一块时只重算那一块
sealed class MipChain
{
    readonly Rid _sh, _pipe; readonly Rid[] _view, _set; readonly int _n, _m;
    public MipChain(Rid tex, int size, int mips) { _n = size; _m = mips; _sh = Rd.Compute("ground_mip"); _pipe = Rd.D.ComputePipelineCreate(_sh); _view = new Rid[mips]; _set = new Rid[mips]; for (int i = 0; i < mips; i++) _view[i] = Rd.Mip(tex, i); for (int i = 1; i < mips; i++) _set[i] = Rd.Set(_sh, Rd.Img(0, _view[i - 1]), Rd.Img(1, _view[i])); }
    public Rid Top => _view[0];
    public void Run() => Run(0, 0, _n, _n);
    // x0..x1、z0..z1 是最大那级里改过的像素
    public void Run(int x0, int y0, int x1, int y1)
    {
        Span<int> p = stackalloc int[4]; for (int i = 1; i < _m; i++) { int s = Math.Max(1, _n >> i); x0 = Math.Clamp((x0 >> 1) - 1, 0, s - 1); y0 = Math.Clamp((y0 >> 1) - 1, 0, s - 1); x1 = Math.Clamp((x1 >> 1) + 2, x0 + 1, s); y1 = Math.Clamp((y1 >> 1) + 2, y0 + 1, s); p[0] = x0; p[1] = y0; p[2] = 0; p[3] = 0; Rd.Run(_pipe, _set[i], x1 - x0, y1 - y0, 8, Rd.B<int>(p)); }
    }
    public void Free() { for (int i = 1; i < _m; i++) Rd.Free(ref _set[i]); for (int i = 0; i < _m; i++) Rd.Free(ref _view[i]); var a = _pipe; var b = _sh; Rd.Free(ref a); Rd.Free(ref b); }
}
