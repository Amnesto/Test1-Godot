using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

// 整张地图 2048×2048：底色（开方存）、庄稼高矮和垄向、庄稼种类；另有一张高度图。撒草的计算着色器只读这几张
sealed class Soil
{
    public const int S = 2048; public Rid C, M, T, H, Lin, Pt; public Rid TexC; public float Snow; public string Gp;
    int _grid, _rows; Half[] _a, _b, _c; float[] _u; float[] _rib; int[] _ri; float[] _hgt;

    static readonly float[][] CC = [[.33f, .27f, .105f, .1f], [.365f, .285f, .11f, .22f], [.092f, .128f, .034f, 0], [.118f, .138f, .04f, 0], [.15f, .104f, .062f, 1], [.088f, .122f, .036f, .85f], [.355f, .315f, .14f, .15f], [.335f, .268f, .13f, .45f], [.205f, .19f, .066f, .55f], [.11f, .135f, .04f, .75f], [.125f, .15f, .046f, .8f], [.11f, .175f, .04f, .3f], [.135f, .165f, .105f, .2f], [.17f, .15f, .072f, .9f], [.165f, .142f, .064f, 0], [.185f, .165f, .09f, .6f], [.1f, .132f, .04f, .7f]];

    public void Prepare(Stage s, Pak v)
    {
        var L = s.Land; int n = _grid = L.Grid, N = n * n; _rows = L.Rows; _a = new Half[N * 4]; _b = new Half[N * 4]; short[] I(string k) => v != null && v.Has(k) ? L.ExtendField(v.Get<short>(k)) : null; byte[] U(string k) => v != null && v.Has(k) ? L.ExtendField(v.Get(k)) : null; var wood = I("WOOD"); var bog = I("BOG"); var yard = I("YARD"); var pad = I("PAD"); var bush = U("BUSHC"); var rock = U("ROCKC"); var ice = U("ICE");
        IceMask.Fill(L, ice); if (yard == null) { yard = new short[N]; Array.Fill(yard, short.MaxValue); } else yard = (short[])yard.Clone(); L.Tread(yard);
        Parallel.For(0, n, j => { for (int i = j * n; i < j * n + n; i++) { static Half D(short[] a, int i) => (Half)(a == null ? 40 : a[i] / 800f); static Half B(byte[] a, int i) => (Half)(a == null ? 0 : a[i] / 255f); _a[i * 4] = (Half)L.Water[i]; _a[i * 4 + 1] = D(wood, i); _a[i * 4 + 2] = D(yard, i); _a[i * 4 + 3] = B(bush, i); _b[i * 4] = D(bog, i); _b[i * 4 + 1] = B(rock, i); _b[i * 4 + 2] = B(ice, i); _b[i * 4 + 3] = D(pad, i); } });
        _c = new Half[N]; if (L.Churn != null) for (int i = 0; i < N; i++) _c[i] = (Half)L.Churn[i];
        var P = Trees.Pal(s); var D = L.Desc; Gp = D.TryGetProperty("gp", out var gp) ? gp.GetString() : "eu"; var u = new List<float>(); JsonElement? O(string k) => D.TryGetProperty(k, out var e) && e.ValueKind != JsonValueKind.Null ? e : null; float F(JsonElement e, string k, float d) => e.TryGetProperty(k, out var q) && q.ValueKind == JsonValueKind.Number ? q.GetSingle() : d; void V(JsonElement e, float w) { u.Add(e[0].GetSingle()); u.Add(e[1].GetSingle()); u.Add(e[2].GetSingle()); u.Add(w); }
        Snow = F(P, "sn", 0); float pd = O("bogk")?.GetString() switch { "ice" => 1, "mud" => 2, _ => 0 }; V(P.GetProperty("g")[0], TerrainPart.SaltPans(L) ? 1 : 0); V(P.GetProperty("g")[1], 0); V(P.GetProperty("d"), F(P, "dn", .35f)); V(P.GetProperty("s"), Snow); V(P.GetProperty("r"), F(D, "fw", .5f)); V(P.GetProperty("k"), pd); V(P.GetProperty("lf"), F(P, "cw", .35f)); V(P.GetProperty("b"), 0); V(O("so") ?? (P.TryGetProperty("so", out var so) ? so : P.GetProperty("s")), 0); V(P.GetProperty("wt"), 0);
        var nf = O("nf"); for (int i = 0; i < 2; i++) { if (nf is { } q && q.GetArrayLength() > i) for (int k = 0; k < 4; k++) u.Add(q[i][k].GetSingle()); else u.AddRange([1e5f, 1e5f, 1, 1]); }
        var cr = O("cr"); int nc = cr?.GetArrayLength() ?? 0; var cm = P.GetProperty("cm"); (int k, float h) Cr(int i) => nc == 0 ? (3, .2f) : (cr.Value[i < nc ? i : 0][0].GetInt32(), cr.Value[i < nc ? i : 0][1].GetSingle()); for (int i = 0; i < 8; i++) { var (k, h) = Cr(i); for (int c = 0; c < 3; c++) u.Add(CC[k][c] * cm[c].GetSingle()); u.Add(h); } for (int i = 0; i < 8; i++) { var (k, _) = Cr(i); u.AddRange([CC[k][3], k + 1, 0, 0]); }
        float fs = F(D, "fs", 1); u.AddRange([L.Seed, fs == 0 ? 1 : fs, nc > 0 ? F(D, "fl", .5f) : 0, F(D, "gh", .2f), Math.Max(1, nc), L.Churn != null ? 1 : 0, 0, 0]); _u = u.ToArray();
        // 路、墙、沟的带子
        var R = new List<float>(); var X = new List<int>(); void Add(Polyline l, float w, float paved, float kind, float r) { int m = l.N, o = R.Count / 6; for (int i = 0; i < m; i++) { int a = Math.Max(0, i - 1), b = Math.Min(m - 1, i + 1); float vx = l.X[b] - l.X[a], vz = l.Z[b] - l.Z[a], d = MathF.Max(MathF.Sqrt(vx * vx + vz * vz), 1e-6f); for (int q = -1; q <= 1; q += 2) R.AddRange([(l.X[i] - vz / d * q * r) / L.Border, (l.Z[i] + vx / d * q * r) / L.Border, q * r, w, paved, kind]); if (i < m - 1) { int k = o + i * 2; X.AddRange([k, k + 1, k + 2, k + 1, k + 3, k + 2]); } } }
        foreach (var r in L.Roads) Add(r.L, r.W, r.K == "pave" ? 1 : 0, 0, r.W + 8); foreach (var l in L.Lines) Add(l.L, l.W > 0 ? l.W : 2, 0, l.K switch { "h" => .35f, "c" => .6f, "y" => .8f, _ => 1 }, 9);
        // 桥用与路相同的带子，单独标记；两端多留引桥，挡掉坡地挤到桥面上的庄稼。
        foreach (var b in L.Bridges)
        {
            // house.js 的桥板比通行线多伸出 3.5 米，浮桥多 1.5 米。
            float half = b.L + (b.K == "pont" ? 1.5f : 3.5f) + 1.2f;
            float dx = b.Nx * half, dz = b.Nz * half;
            Add(new Polyline([b.X - dx, b.X + dx], [b.Z - dz, b.Z + dz]), b.W / 2, 1, 2, b.W / 2 + .8f);
        }
        _rib = R.ToArray(); _ri = X.ToArray();
        _hgt = new float[_rows * _rows]; for (int j = 0; j < _rows; j++) Array.Copy(L.Hgt, (j + 57) * L.Heights + 57, _hgt, j * _rows, _rows);
    }

    public void Load()
    {
        var D = Gpu.D; const RenderingDevice.TextureUsageBits smp = RenderingDevice.TextureUsageBits.SamplingBit, sto = smp | RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanCopyFromBit; byte[] By<T>(T[] a) where T : unmanaged => MemoryMarshal.AsBytes(a.AsSpan()).ToArray(); int n = _grid; using var s0 = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Linear, MagFilter = RenderingDevice.SamplerFilter.Linear, MipFilter = RenderingDevice.SamplerFilter.Linear }; Lin = D.SamplerCreate(s0); using var s1 = new RDSamplerState(); Pt = D.SamplerCreate(s1);
        var a = Gpu.Tex(n, n, RenderingDevice.DataFormat.R16G16B16A16Sfloat, smp, data: By(_a)); var b = Gpu.Tex(n, n, RenderingDevice.DataFormat.R16G16B16A16Sfloat, smp, data: By(_b)); var c = Gpu.Tex(n, n, RenderingDevice.DataFormat.R16Sfloat, smp, data: By(_c)); H = Gpu.Tex(_rows, _rows, RenderingDevice.DataFormat.R32Sfloat, smp, data: By(_hgt));
        C = Gpu.Tex(S, S, RenderingDevice.DataFormat.R8G8B8A8Unorm, sto, 4); M = Gpu.Tex(S, S, RenderingDevice.DataFormat.R8G8B8A8Unorm, sto); T = Gpu.Tex(S, S, RenderingDevice.DataFormat.R8Unorm, sto); var l = Gpu.Tex(S, S, RenderingDevice.DataFormat.R8G8B8A8Unorm, smp | RenderingDevice.TextureUsageBits.ColorAttachmentBit); var kill = new List<Rid>();
        { // 带子用取最大值的混合画
            var sh = Gpu.Draw("grass_soil.gdshaderinc"); long vf = D.VertexFormatCreate([new RDVertexAttribute { Location = 0, Format = RenderingDevice.DataFormat.R32G32Sfloat, Offset = 0, Stride = 24, Binding = 0 }, new RDVertexAttribute { Location = 1, Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat, Offset = 8, Stride = 24, Binding = 0 }]); var fb = D.FramebufferCreate([l]);
            const RenderingDevice.BlendFactor one = RenderingDevice.BlendFactor.One; const RenderingDevice.BlendOperation mx = RenderingDevice.BlendOperation.Maximum; using var ras = new RDPipelineRasterizationState(); using var ms = new RDPipelineMultisampleState(); using var ds = new RDPipelineDepthStencilState(); using var bl = new RDPipelineColorBlendState { Attachments = [new RDPipelineColorBlendStateAttachment { EnableBlend = true, SrcColorBlendFactor = one, DstColorBlendFactor = one, SrcAlphaBlendFactor = one, DstAlphaBlendFactor = one, ColorBlendOp = mx, AlphaBlendOp = mx }] };
            var pipe = D.RenderPipelineCreate(sh, D.FramebufferGetFormat(fb), vf, RenderingDevice.RenderPrimitive.Triangles, ras, ms, ds, bl); var dl = D.DrawListBegin(fb, RenderingDevice.DrawFlags.ClearAll, [new Color(0, 0, 0, 0)], 1, 0);
            if (_ri.Length > 0) { var by = By(_rib); var vb = D.VertexBufferCreate((uint)by.Length, by); var va = D.VertexArrayCreate((uint)(_rib.Length / 6), vf, [vb]); var ib = D.IndexBufferCreate((uint)_ri.Length, RenderingDevice.IndexBufferFormat.Uint32, By(_ri)); var ia = D.IndexArrayCreate(ib, 0, (uint)_ri.Length); D.DrawListBindRenderPipeline(dl, pipe); D.DrawListBindVertexArray(dl, va); D.DrawListBindIndexArray(dl, ia); D.DrawListDraw(dl, true, 1); kill.AddRange([ia, ib, va, vb]); }
            D.DrawListEnd(); kill.AddRange([pipe, fb, sh]);
        }
        var cs = Gpu.Compute("grass_soil.gdshaderinc"); var pp = D.ComputePipelineCreate(cs); var ub = D.UniformBufferCreate((uint)_u.Length * 4, By(_u)); const RenderingDevice.UniformType st = RenderingDevice.UniformType.SamplerWithTexture, im = RenderingDevice.UniformType.Image; using var view = new RDTextureView(); var color0 = D.TextureCreateSharedFromSlice(view, C, 0, 0, 1, RenderingDevice.TextureSliceType.Slice2D);
        var set = D.UniformSetCreate([Gpu.U(0, st, Lin, a), Gpu.U(1, st, Lin, b), Gpu.U(2, st, Lin, c), Gpu.U(3, st, Lin, l), Gpu.U(4, im, color0), Gpu.U(5, im, M), Gpu.U(6, im, T), Gpu.U(7, RenderingDevice.UniformType.UniformBuffer, ub)], cs, 0);
        var q = D.ComputeListBegin(); D.ComputeListBindComputePipeline(q, pp); D.ComputeListBindUniformSet(q, set, 0); D.ComputeListDispatch(q, S / 8, S / 8, 1); D.ComputeListEnd(); kill.AddRange([set, pp, cs, ub, a, b, c, l]); foreach (var r in kill) D.FreeRid(r); D.FreeRid(color0); Gpu.Mips(C, S, 4); TexC = RenderingServer.TextureRdCreate(C); _a = _b = _c = null; _hgt = _rib = null; _ri = null;
    }
    public void Free() { if (TexC.IsValid) RenderingServer.FreeRid(TexC); foreach (var r in (Rid[])[C, M, T, H, Lin, Pt]) if (r.IsValid) Gpu.D.FreeRid(r); TexC = C = M = T = H = Lin = Pt = default; }
}
