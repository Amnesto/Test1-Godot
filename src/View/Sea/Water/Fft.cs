using System;
using System.Threading.Tasks;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 细浪。模拟只管十二道大浪（船坐在上面的那种），比它们短的、夹在它们中间的由这里补：三层 512×512 的方块水波，每帧在显卡上算。
// 第 0 层大（几百米）：只当法线用，把十二道浪的整齐劲打散；第 1 层几十米：比模拟里最短的浪还短的风浪，真的起伏；第 2 层几米：细纹。
// 贴图带 11 级缩小，每级记着坡度的平均和平方的平均：远处看不清的细浪变成粗糙度，反光该糊就糊，不闪
public sealed class SeaFft
{
    public const int N = 512, Mips = 10; public readonly Vector3 Size; public readonly float Mss; public Rid Slope, Shift; public static readonly float[] Turn = [.41f, 1.23f, 2.27f];   // 三层各转一个角度，方格的边不会对齐
    readonly byte[][] _h0 = new byte[3][]; Rid _t0, _a, _b, _s, _d, _sh0, _sh1, _sh2, _p0, _p1, _p2, _u0, _u1, _m1, _m2; readonly Rid[] _v = new Rid[Mips]; readonly float _j; double _last = double.NaN;

    // 开战前算好初相。u 风速；风吹去的朝向
    public SeaFft(Waves w, Vector3 wind, uint seed)
    {
        float u = MathF.Sqrt(wind.X * wind.X + wind.Z * wind.Z), to = u > .01f ? MathF.Atan2(wind.X, wind.Z) : 0, kp = MathF.Pow(MathF.Tau / Waves.WindTp(u), 2) / 9.81f, ks = w.K[Waves.Wind - 1] * 1.25f; Mss = .003f + .00512f * MathF.Max(u, 1.2f);
        float L1 = Math.Clamp(MathF.Tau / ks * 7, 34, 420), L2 = Math.Clamp(L1 / 10.7f, 5.1f, 23); Size = new(Math.Clamp(MathF.Tau / kp * 7.3f, 190, 2400), L1, L2); _j = Math.Clamp(.93f - u * .006f, .80f, .93f);
        float B = Mss * 1.05f / MathF.Log(MathF.Max(3, 400 / kp)), cut1 = MathF.Tau / L1 * 85; var nt = new float[65]; for (int i = 0; i < 65; i++) nt[i] = Norm(1 + i * .125f);                                                        // 每一段波长分到的坡度差不多；加起来等于实测的海面（Cox-Munk）

        for (int l = 0; l < 3; l++)
        {
            int L = l; float size = Size[l], dk = MathF.Tau / size, turn = Turn[l]; var h = new Vector2[N * N];
            Parallel.For(0, N, z =>
            {
                var r = new System.Random((int)(seed * 7919 + L * 65537 + z * 131)); float G() { double a = 1 - r.NextDouble(), b = r.NextDouble(); return (float)(Math.Sqrt(-2 * Math.Log(a)) * Math.Cos(Math.Tau * b)); }
                for (int x = 0; x < N; x++)
                {
                    float g0 = G(), g1 = G(); int nx = x < N / 2 ? x : x - N, nz = z < N / 2 ? z : z - N; if (nx == 0 && nz == 0 || nx == -N / 2 || nz == -N / 2) continue; float kx = nx * dk, kz = nz * dk, k = MathF.Sqrt(kx * kx + kz * kz), S = 0;
                    float dir = MathF.Atan2(kx, kz) - turn - to, c = MathF.Cos(dir * .5f), q = k / kp;                                                        // 贴图的方向和世界差 turn
                    if (L == 0) { S = B * .55f / (k * k * k) * MathF.Exp(-1.25f / (q * q)) * M0Ss(ks * 2.2f, ks * .8f, k); }                                      // 中间那一段：六成劲，只改法线
                    else if (L == 1) S = B / (k * k * k) * M0Ss(ks * .75f, ks * 1.15f, k) * M0Ss(cut1 * 1.35f, cut1 * .75f, k);
                    else S = B / (k * k * k) * M0Ss(cut1 * .75f, cut1 * 1.35f, k) * MathF.Exp(-k * k / (900f * 900f));
                    float sp = Math.Clamp(9f / MathF.Pow(MathF.Max(q, 1), .42f), 1.1f, 9), D = nt[(int)((sp - 1) * 8 + .5f)] * MathF.Pow(MathF.Abs(c), 2 * sp) * .94f + .06f / MathF.Tau; float a = MathF.Sqrt(S / k * D * dk * dk * .25f); h[z * N + x] = new(g0 * a, g1 * a);
                }
            });
            var o = new Vector4[N * N]; for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) { var p = h[z * N + x]; var m = h[(N - z) % N * N + (N - x) % N]; o[z * N + x] = new(p.X, p.Y, m.X, -m.Y); } _h0[l] = System.Runtime.InteropServices.MemoryMarshal.AsBytes(o.AsSpan()).ToArray();
        }
    }
    static float M0Ss(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    static float Norm(float s) { double v = 0; for (int i = 0; i < 64; i++) v += Math.Pow(Math.Abs(Math.Cos((i + .5) / 64 * Math.PI - Math.PI / 2)), 2 * s); return (float)(1 / (v / 64 * Math.Tau)); }

    static Rid Array_(RenderingDevice.DataFormat f, int mips, byte[][] data = null)
    {
        using var t = new RDTextureFormat { Width = N, Height = N, Depth = 1, ArrayLayers = 3, TextureType = RenderingDevice.TextureType.Type2DArray, Format = f, Mipmaps = (uint)mips, UsageBits = Rd.Use }; using var v = new RDTextureView(); return Rd.D.TextureCreate(t, v, data == null ? null : [.. data]);
    }
    static Rid View_(Rid tex, int mip) { using var v = new RDTextureView(); return Rd.D.TextureCreateSharedFromSlice(v, tex, 0, (uint)mip, 1, RenderingDevice.TextureSliceType.Slice2DArray); }

    public void Load()
    {
        var D = Rd.D; const RenderingDevice.DataFormat F4 = RenderingDevice.DataFormat.R32G32B32A32Sfloat, H4 = RenderingDevice.DataFormat.R16G16B16A16Sfloat; _t0 = Array_(F4, 1, _h0); _a = Array_(F4, 1); _b = Array_(F4, 1); _s = Array_(H4, Mips); _d = Array_(H4, Mips);
        for (int i = 0; i < Mips; i++) _v[i] = View_(_s, i); _dv = new Rid[Mips]; for (int i = 0; i < Mips; i++) _dv[i] = View_(_d, i); D.TextureClear(_s, new Color(0, 0, 0, 0), 0, Mips, 0, 3); D.TextureClear(_d, new Color(0, 0, 0, 0), 0, Mips, 0, 3);
        _sh0 = Rd.Compute("sea_water_fft", "#define STEP 0"); _sh1 = Rd.Compute("sea_water_fft", "#define STEP 1"); _sh2 = Rd.Compute("sea_water_fft", "#define STEP 2"); _p0 = D.ComputePipelineCreate(_sh0); _p1 = D.ComputePipelineCreate(_sh1); _p2 = D.ComputePipelineCreate(_sh2);
        _u0 = Rd.Set(_sh0, Rd.Img(0, _t0), Rd.Img(1, _a), Rd.Img(2, _b)); _u1 = Rd.Set(_sh1, Rd.Img(0, _a), Rd.Img(1, _b), Rd.Img(2, _v[0]), Rd.Img(3, _dv[0]));
        Rid Down(Rid[] v, int from) => Rd.Set(_sh2, Rd.Img(0, v[from]), Rd.Img(1, v[from + 1]), Rd.Img(2, v[from + 2]), Rd.Img(3, v[from + 3]), Rd.Img(4, v[from + 4]), Rd.Img(5, v[Math.Min(from + 5, Mips - 1)])); _m1 = Down(_v, 0); _m2 = Down(_v, 4); _n1 = Down(_dv, 0); 
        Slope = RenderingServer.TextureRdCreate(_s, RenderingServer.TextureLayeredType.Layered2DArray); Shift = RenderingServer.TextureRdCreate(_d, RenderingServer.TextureLayeredType.Layered2DArray); for (int i = 0; i < 3; i++) _h0[i] = null;
    }
    Rid[] _dv; Rid _n1;

    // big 战场时间（第 0 层跟着大浪走），small 画面时间（细浪：倍速再快也不乱跳）
    public void Step(double big, double small)
    {
        if (!double.IsNaN(_last) && small > _last && small - _last < .0125) return;                                                                                    // 细浪一秒算八十遍就够了
        float dt = double.IsNaN(_last) ? .02f : (float)Math.Clamp(small - _last, 0, .5); if (dt <= 0 && !double.IsNaN(_last)) return; _last = small; Span<float> p = [(float)big, (float)small, (float)small, 0, Size.X, Size.Y, Size.Z, 1, _j, 2.6f, MathF.Exp(-dt / 2.4f), .92f, 0, 0, 0, 0]; var D = Rd.D; var by = Rd.B<float>(p);
        var l = D.ComputeListBegin(); void Go(Rid pipe, Rid set, uint x, uint y, ReadOnlySpan<byte> pc) { D.ComputeListBindComputePipeline(l, pipe); D.ComputeListBindUniformSet(l, set, 0); D.ComputeListSetPushConstant(l, pc, (uint)pc.Length); D.ComputeListDispatch(l, x, y, 3); D.ComputeListAddBarrier(l); }
        Go(_p0, _u0, 1, N, by); Go(_p1, _u1, N, 1, by); Go(_p2, _m1, N / 32, N / 32, by); Go(_p2, _n1, N / 32, N / 32, by); Go(_p2, _m2, 1, 1, by); D.ComputeListEnd();
    }
    public void Free()
    {
        Rd.FreeRs(ref Slope); Rd.FreeRs(ref Shift); Rd.Free(ref _u0); Rd.Free(ref _u1); Rd.Free(ref _m1); Rd.Free(ref _m2); Rd.Free(ref _n1); Rd.Free(ref _p0); Rd.Free(ref _p1); Rd.Free(ref _p2); Rd.Free(ref _sh0); Rd.Free(ref _sh1); Rd.Free(ref _sh2);
        for (int i = 0; i < Mips; i++) { Rd.Free(ref _v[i]); if (_dv != null) Rd.Free(ref _dv[i]); } Rd.Free(ref _t0); Rd.Free(ref _a); Rd.Free(ref _b); Rd.Free(ref _s); Rd.Free(ref _d);
    }
}
