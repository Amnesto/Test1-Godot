using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Era.Io;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Era.View;

// 一个树种在显卡上的全部东西。网格五档：0 整棵 1 叶片拍平 2 减面 3 远处投影用 4 替身（一张永远朝着镜头的方片）
sealed class Species
{
    public const int N = 12, Px = 160, Mips = 6;                         // 替身：半球上 12×12 个角度，每格 160 像素
    public string K; public float H, Cy, Sx, Sy, Rad, Foot; /* 树干半米高处的半径 */ public readonly Rid[] Mesh = new Rid[4]; public readonly int[] Tris = new int[4]; public readonly Rid[] Mat = new Rid[3]; public Rid ImpMat, ShMat, ImC, ImN, RdC, RdN; public bool Leafy;
    ImageTexture _tc, _tn; V[] _vb, _lb; int[] _wi, _li; Vector4 _bark; Vector2 _ring;
    [StructLayout(LayoutKind.Sequential)] struct V { public float X, Y, Z; public sbyte Nx, Ny, Nz, Nw; public float U, W; public byte R, G, B, A; }

    static readonly Dictionary<string, float[]> Bark = new() { ["bamboo"] = [.20f, .27f, .08f, .92f, 2.7f, .5f], ["palm"] = [.23f, .19f, .14f, .60f, 7, .55f], ["aspen"] = [.42f, .41f, .37f, .62f], ["pine"] = [.24f, .125f, .07f, .42f], ["sugi"] = [.19f, .105f, .065f, .45f], ["cypress"] = [.19f, .155f, .12f, .4f], ["olive"] = [.20f, .185f, .155f, .5f], ["larch"] = [.17f, .13f, .10f, .3f], ["thornb"] = [.20f, .17f, .13f, .6f], ["dry"] = [.19f, .15f, .105f, .6f] };
    public static string Leaf(string k) => k switch { "oak2" => "oak", "bush" or "hedge" => "haw", _ => k };

    static (V[] v, int[] i) Read(RMesh m)
    {
        if (m == null || m.Verts == 0) return ([], []); var v = new V[m.Verts]; static sbyte S(float f) => (sbyte)Math.Clamp((int)MathF.Round(f * 127), -127, 127);
        for (int i = 0; i < v.Length; i++) { m.Pos(i, out float x, out float y, out float z); var (nx, ny, nz) = MeshTier.UnOct(m.N[i * 2], m.N[i * 2 + 1], 10); v[i] = new V { X = x, Y = y, Z = z, Nx = S(nx), Ny = S(ny), Nz = S(nz), U = (float)BitConverter.UInt16BitsToHalf(m.X[i * 2]), W = (float)BitConverter.UInt16BitsToHalf(m.X[i * 2 + 1]), R = m.B[i * 4], G = m.B[i * 4 + 1], B = m.B[i * 4 + 2], A = m.B[i * 4 + 3] }; }
        return (v, m.I);
    }
    // tree3.js 的每段木管从 UV.y=0 的一圈开始，索引按相邻两圈间的四边形排列。
    // 将枝根沿枝轴退入母枝半径左右。按索引走，顶点打包重排后也适用。
    static void SeatBranches(V[] v, int[] ix)
    {
        Vector3 P(int i) => new(v[i].X, v[i].Y, v[i].Z);
        for (int a = 0; a + 5 < ix.Length; a += 6)
        {
            if (v[ix[a]].W != 0 || v[ix[a]].U != 0 || v[ix[a + 2]].W <= 0) continue;
            int end = a;
            Vector3 p = Vector3.Zero, q = Vector3.Zero;
            while (end + 5 < ix.Length && v[ix[end]].W == 0 && (end == a || ix[end] == ix[end - 5]))
            {
                p += P(ix[end]); q += P(ix[end + 2]); end += 6;
            }
            int n = (end - a) / 6;
            if (n < 3) continue;
            p /= n; q /= n;
            float r = P(ix[a]).DistanceTo(p);
            if (p.Y > .25f && r > .012f)
            {
                var shift = (p - q).Normalized() * MathF.Min(r * 1.3f, .18f);
                for (int k = a; k <= end; k += 6)
                {
                    ref var b = ref v[ix[k == end ? k - 5 : k]];
                    b.X += shift.X; b.Y += shift.Y; b.Z += shift.Z;
                }
            }
            a = end - 6;
        }
    }

    static void Surf(Rid mesh, V[] v, int[] ix)
    {
        if (ix.Length == 0) return; var map = new int[v.Length]; Array.Fill(map, -1); int n = 0; var I = new int[ix.Length]; foreach (int q in ix) if (map[q] < 0) map[q] = n++; for (int i = 0; i < ix.Length; i += 3) { I[i] = map[ix[i]]; I[i + 1] = map[ix[i + 2]]; I[i + 2] = map[ix[i + 1]]; }
        var P = new Vector3[n]; var N = new Vector3[n]; var U = new Vector2[n]; var C = new Color[n]; for (int i = 0; i < v.Length; i++) { int o = map[i]; if (o < 0) continue; ref var q = ref v[i]; P[o] = new(q.X, q.Y, q.Z); N[o] = new Vector3(q.Nx, q.Ny, q.Nz).Normalized(); U[o] = new(q.U, q.W); C[o] = new(q.R / 255f, q.G / 255f, q.B / 255f, q.A / 255f); }
        lock (Assets.MeshUpload)
        {
            using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.TexUV] = U; a[(int)Godot.Mesh.ArrayType.Color] = C; a[(int)Godot.Mesh.ArrayType.Index] = I; Era.View.Assets.UploadTriangles(mesh, a);
        }
    }

    // 后台线程：读网格、叶子贴图
    public Species(string k)
    {
        K = k; var p = Pak.Read(File.ReadAllBytes(Assets.D($"proc/tree_{k}.prc"))); var L = RMesh.Split(p.Get("M")); var j = p.Json; float F(string s) => j.GetProperty(s).GetSingle(); H = F("h"); Cy = F("cy"); Sx = F("sx"); Sy = F("sy");
        var wood = new (V[] v, int[] i)[4]; var leaf = new (V[] v, int[] i)[4]; for (int i = 0; i < 4; i++) wood[i] = leaf[i] = ([], []); var done = new Dictionary<int, (V[], int[])>();
        foreach (var e in j.GetProperty("parts").EnumerateArray()) { int m = e.GetProperty("m").GetInt32(), l = e.GetProperty("l").GetInt32(); if (!done.TryGetValue(m, out var q)) { done[m] = q = Read(L[m]); if (e.GetProperty("leaf").GetInt32() == 0) SeatBranches(q.Item1, q.Item2); } (e.GetProperty("leaf").GetInt32() == 1 ? leaf : wood)[l] = q; }
        (_vb, _wi) = wood[0]; (_lb, _li) = leaf[0]; Leafy = _li.Length > 0; { float cx = 0, cz = 0, r = 0; int n = 0; foreach (ref readonly var q in _vb.AsSpan()) if (q.Y is > .3f and < .9f && q.X * q.X + q.Z * q.Z < 2) { cx += q.X; cz += q.Z; n++; } if (n > 0) { cx /= n; cz /= n; foreach (ref readonly var q in _vb.AsSpan()) if (q.Y is > .3f and < .9f && q.X * q.X + q.Z * q.Z < 2) r += MathF.Sqrt((q.X - cx) * (q.X - cx) + (q.Z - cz) * (q.Z - cz)); Foot = r / n; } }
        // 保证每格替身容得下伸出树冠的细枝，边缘留出缩小时的滤波余量。
        foreach (var part in new[] { _vb, _lb })
            foreach (ref readonly var point in part.AsSpan())
            {
                float xz2 = point.X * point.X + point.Z * point.Z;
                Sx = MathF.Max(Sx, MathF.Sqrt(xz2));
                Sy = MathF.Max(Sy, MathF.Sqrt(xz2 + (point.Y - Cy) * (point.Y - Cy)));
            }
        Sx *= 1.035f; Sy *= 1.035f; Rad = MathF.Max(Sx, Sy);
        // 拍平档：一张叶片原来 3×3 个点 8 个三角，只留四角。带状的叶子（棕榈、蕨）不是这种排法，用原样
        var flat = _li; if (k is not ("palm" or "fern" or "agave" or "cact") && _li.Length % 24 == 0) { flat = new int[_li.Length / 4]; for (int c = 0, o = 0; c < _li.Length; c += 24) { int a = _li[c], b = _li[c + 7], d = _li[c + 14], e = _li[c + 23]; flat[o++] = a; flat[o++] = b; flat[o++] = d; flat[o++] = d; flat[o++] = b; flat[o++] = e; } }
        for (int i = 0; i < 4; i++)
        {
            var (wv, wi) = i == 0 ? wood[0] : i == 3 && H > 4 ? wood[3] : wood[1]; var (lv, li) = i == 0 ? leaf[0] : i == 1 ? (_lb, flat) : i == 3 ? leaf[3] : leaf[1]; if (wi.Length == 0 && i > 0 && _wi.Length > 0 && H < 4) (wv, wi) = wood[1];
            Mesh[i] = RenderingServer.MeshCreate(); Surf(Mesh[i], wv, wi); Surf(Mesh[i], lv, li); Tris[i] = (wi.Length + li.Length) / 3; _wood[i] = wi.Length > 0;
        }
        if (Leafy) { var n = Leaf(k); (_tc, _tn) = Twig(n); } var bk = Bark.GetValueOrDefault(k); if (bk != null) { _bark = new(bk[0], bk[1], bk[2], bk[3]); if (bk.Length > 4) _ring = new(bk[4], bk[5]); }
    }
    readonly bool[] _wood = new bool[4];

    static readonly Dictionary<string, Task<(ImageTexture, ImageTexture)>> _tw = [];
    static (ImageTexture, ImageTexture) Twig(string n) { Task<(ImageTexture, ImageTexture)> t; lock (_tw) if (!_tw.TryGetValue(n, out t)) _tw[n] = t = Task.Run(() => Make(n)); return t.Result; }
    // 收场时放掉叶子贴图，免得一仗一仗越攒越多。当场释放，不留给垃圾回收：那边的线程可能到引擎关门以后才动手
    public static void Clear() { lock (_tw) { foreach (var t in _tw.Values) try { var (a, b) = t.Result; a?.Dispose(); b?.Dispose(); } catch (AggregateException e) { GD.PrintErr(e.InnerException); } _tw.Clear(); } }
    static Image Webp(string f) { var im = new Image(); if (im.LoadWebpFromBuffer(File.ReadAllBytes(Assets.D(f))) != Error.Ok) throw new Exception("贴图读不出来 " + f); return im; }
    // 颜色和透明度合成一张；缩小各级把透明度放大到覆盖面积不变，远处的树冠才不会变稀
    static (ImageTexture, ImageTexture) Make(string n)
    {
        var c = Webp($"tex/leaf/{n}_c.webp"); var a = Webp($"tex/leaf/{n}_a.webp"); c.Convert(Image.Format.Rgba8); a.Convert(Image.Format.L8); int S = c.GetWidth(); var d = c.GetData(); var al = a.GetData(); if (n is "fir" or "pine" or "sugi") Comb(d, al, S, n == "fir"); else Pierce(d, al, S); for (int i = 0; i < al.Length; i++) d[i * 4 + 3] = al[i]; c = Image.CreateFromData(S, S, false, Image.Format.Rgba8, d); c.GenerateMipmaps(); d = c.GetData();
        const int cut = 117; int o = 0; double want = 0; Span<int> hist = stackalloc int[256]; for (int s = S; s >= 1; s >>= 1) { hist.Clear(); int m = s * s; for (int i = 0; i < m; i++) hist[d[o + i * 4 + 3]]++; if (s == S) { int k = 0; for (int i = cut; i < 256; i++) k += hist[i]; want = k / (double)m; } else { int k = 0, t = 255; while (t > 1 && (k += hist[t]) < want * m) t--; float g = Math.Clamp(cut / (float)t, .6f, 4); for (int i = 0; i < m; i++) { ref byte b = ref d[o + i * 4 + 3]; b = (byte)Math.Min(255, b * g); } } o += m * 4; }
        var nm = Webp($"tex/leaf/{n}_n.webp"); nm.Convert(Image.Format.Rgba8); nm.GenerateMipmaps(); return (ImageTexture.CreateFromImage(Image.CreateFromData(S, S, true, Image.Format.Rgba8, d)), ImageTexture.CreateFromImage(nm));
    }

    // 原图一枝叶子叠成实心一片，远看像一张大叶子：把压在后面的暗叶子抠掉一部分，露出空隙
    static void Pierce(byte[] d, byte[] al, int S)
    {
        const int Q = 4; int n = S / Q; var lum = new float[n * n]; Span<int> hist = stackalloc int[256]; int all = 0; hist.Clear(); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int s = 0, w = 0; for (int j = 0; j < Q; j++) for (int i = 0; i < Q; i++) { int k = (y * Q + j) * S + x * Q + i; if (al[k] < 117) continue; w++; s += d[k * 4] * 3 + d[k * 4 + 1] * 6 + d[k * 4 + 2]; } float v = lum[y * n + x] = w == 0 ? 0 : s / (10f * w); if (w > 0) { hist[(int)v]++; all++; } }
        float cov = all / (float)(n * n), cut = Math.Clamp((cov - .26f) * 1.25f, 0, .42f) * all; if (cut <= 0) return; int c = 0, t = 0; while (t < 255 && (c += hist[t]) < cut) t++; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { int k = y * S + x; if (al[k] == 0) continue; float u = Math.Clamp((x + .5f) / Q - .5f, 0, n - 1.001f), v = Math.Clamp((y + .5f) / Q - .5f, 0, n - 1.001f); int i = (int)u, j = (int)v, o = j * n + i; u -= i; v -= j; float l = (lum[o] * (1 - u) + lum[o + 1] * u) * (1 - v) + (lum[o + n] * (1 - u) + lum[o + n + 1] * u) * v; al[k] = (byte)(al[k] * Math.Clamp((l - t) * .25f + .5f, 0, 1)); }
    }

    // 针叶原图的针密成一块实心，十几米外就像阔叶：沿小枝的走向梳出缝来，缝越往外越宽。杉是中轴两边分叉，松和柳杉从根上散开
    static void Comb(byte[] d, byte[] al, int S, bool feather) => Parallel.For(0, S, y =>
    {
        for (int x = 0; x < S; x++)
        {
            int k = y * S + x; if (al[k] == 0) continue; float u = (x + .5f) / S - .5f, v = (y + .5f) / S, a = MathF.Abs(u), p, g; if (feather) { p = (v + a * (1.25f - 1.15f * Math.Clamp((v - .08f) / .8f, 0, 1))) * 7.5f + (u < 0 ? .45f : 0); g = Math.Clamp((a - .02f) * 4.2f, 0, .74f); } else { float h = .97f - v, r = MathF.Sqrt(u * u + h * h); p = MathF.Atan2(u, h) * 4.6f + .35f * MathF.Sin(r * 9 + u * 4); g = Math.Clamp((r - .26f) * 1.5f, 0, .60f); }
            float w = MathF.Abs(p - MathF.Floor(p) - .5f) * 2 + (d[k * 4 + 1] - 62) * .007f; al[k] = (byte)(al[k] * Math.Clamp((w - g) * 9 + .5f, 0, 1));
        }
    });

    public static string Env => FileAccess.FileExists("res://shaders/globals.gdshaderinc") ? "#define ENVG\n" : ""; // 天空部件的公用天光在不在
    public static Rid Sh(string def) => Assets.Code("shader_type spatial;\n" + Env + string.Concat(def.Split(' ').Select(x => "#define " + x + "\n")) + "#include \"res://shaders/tree.gdshaderinc\"\n").GetRid();

    // 主线程：材质、替身
    public void Upload(Texture2D bark, Vector3 tint, float snow)
    {
        Rid M(string def) { var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Sh(def)); void P(string n, Variant v) => RenderingServer.MaterialSetParam(m, n, v); P("tall", H); P("pine", K == "pine"); P("tint", tint); P("snow", snow); P("bark", bark.GetRid()); P("bkc", _bark); P("ring", _ring); if (Leafy) { P("leaf", _tc.GetRid()); P("leafn", _tn.GetRid()); } P("bd", new Vector4(Cy, Sx, Sy, N)); P("rad", Rad); return m; }
        Mat[0] = M("WOOD"); if (Leafy) { Mat[1] = M("LEAF NEAR"); Mat[2] = M("LEAF"); }
        for (int i = 0; i < 4; i++) { int s = 0; if (_wood[i]) RenderingServer.MeshSurfaceSetMaterial(Mesh[i], s++, Mat[0]); if (Leafy) RenderingServer.MeshSurfaceSetMaterial(Mesh[i], s, Mat[i < 2 ? 1 : 2]); }
        Bake(bark); ImpMat = M("IMP"); ShMat = M("IMP SHADE"); foreach (var m in (Rid[])[ImpMat, ShMat]) { RenderingServer.MaterialSetParam(m, "imc", ImC); RenderingServer.MaterialSetParam(m, "imn", ImN); }
    }

    // 一块画布画完 N×N 个角度
    void Bake(Texture2D bark)
    {
        var D = Gpu.D; const int S = N * Px; const RenderingDevice.TextureUsageBits att = RenderingDevice.TextureUsageBits.ColorAttachmentBit | RenderingDevice.TextureUsageBits.CanCopyFromBit; var F = RenderingDevice.DataFormat.R8G8B8A8Unorm; var x4 = RenderingDevice.TextureSamples.Samples4;
        var c4 = Gpu.Tex(S, S, F, att, 1, x4); var n4 = Gpu.Tex(S, S, F, att, 1, x4); var z4 = Gpu.Tex(S, S, RenderingDevice.DataFormat.D32Sfloat, RenderingDevice.TextureUsageBits.DepthStencilAttachmentBit, 1, x4); var fb = D.FramebufferCreate([c4, n4, z4]); const RenderingDevice.TextureUsageBits fin = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanCopyToBit | RenderingDevice.TextureUsageBits.CanCopyFromBit; RdC = Gpu.Tex(S, S, F, fin, Mips); RdN = Gpu.Tex(S, S, F, fin, Mips);
        var sh = Gpu.Draw("tree_bake.gdshaderinc"); RDVertexAttribute A(uint loc, RenderingDevice.DataFormat f, uint off) => new() { Location = loc, Format = f, Offset = off, Stride = 28, Binding = 0 }; long vf = D.VertexFormatCreate([A(0, RenderingDevice.DataFormat.R32G32B32Sfloat, 0), A(1, RenderingDevice.DataFormat.R8G8B8A8Snorm, 12), A(2, RenderingDevice.DataFormat.R32G32Sfloat, 16), A(3, RenderingDevice.DataFormat.R8G8B8A8Unorm, 24)]);
        using var ras = new RDPipelineRasterizationState(); using var ms = new RDPipelineMultisampleState { SampleCount = x4, EnableAlphaToCoverage = true }; using var ds = new RDPipelineDepthStencilState { EnableDepthTest = true, EnableDepthWrite = true, DepthCompareOperator = RenderingDevice.CompareOperator.Less }; using var bl = new RDPipelineColorBlendState { Attachments = [new RDPipelineColorBlendStateAttachment(), new RDPipelineColorBlendStateAttachment()] };
        var pipe = D.RenderPipelineCreate(sh, D.FramebufferGetFormat(fb), vf, RenderingDevice.RenderPrimitive.Triangles, ras, ms, ds, bl); using var ss = new RDSamplerState { MinFilter = RenderingDevice.SamplerFilter.Linear, MagFilter = RenderingDevice.SamplerFilter.Linear, MipFilter = RenderingDevice.SamplerFilter.Linear, RepeatU = RenderingDevice.SamplerRepeatMode.Repeat, RepeatV = RenderingDevice.SamplerRepeatMode.Repeat }; var smp = D.SamplerCreate(ss);
        var bk = RenderingServer.TextureGetRdTexture(bark.GetRid(), true); var lf = Leafy ? RenderingServer.TextureGetRdTexture(_tc.GetRid(), true) : bk; var set = D.UniformSetCreate([Gpu.U(0, RenderingDevice.UniformType.SamplerWithTexture, smp, lf), Gpu.U(1, RenderingDevice.UniformType.SamplerWithTexture, smp, bk)], sh, 0); var kill = new List<Rid> { pipe, set, smp };
        var dl = D.DrawListBegin(fb, RenderingDevice.DrawFlags.ClearAll, [new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)], 1, 0); D.DrawListBindRenderPipeline(dl, pipe); D.DrawListBindUniformSet(dl, set, 0); Span<float> pc = [Cy, Sx, Sy, N, _bark.X, _bark.Y, _bark.Z, _bark.W, 0, Rad, 0, 0];
        for (int l = 0; l < 2; l++)
        {
            var v = l == 0 ? _vb : _lb; var ix = l == 0 ? _wi : _li; if (ix.Length == 0) continue; var by = MemoryMarshal.AsBytes(v.AsSpan()).ToArray(); var vb = D.VertexBufferCreate((uint)by.Length, by); var va = D.VertexArrayCreate((uint)v.Length, vf, [vb]); var ib = D.IndexBufferCreate((uint)ix.Length, RenderingDevice.IndexBufferFormat.Uint32, MemoryMarshal.AsBytes(ix.AsSpan()).ToArray()); var ia = D.IndexArrayCreate(ib, 0, (uint)ix.Length);
            pc[8] = l; D.DrawListBindVertexArray(dl, va); D.DrawListBindIndexArray(dl, ia); D.DrawListSetPushConstant(dl, MemoryMarshal.AsBytes(pc), 48); D.DrawListDraw(dl, true, N * N); kill.AddRange([ia, ib, va, vb]);
        }
        D.DrawListEnd(); var tc = Gpu.Tex(S, S, F, RenderingDevice.TextureUsageBits.CanCopyToBit | RenderingDevice.TextureUsageBits.CanCopyFromBit | RenderingDevice.TextureUsageBits.ColorAttachmentBit); foreach (var (a, b) in new[] { (c4, RdC), (n4, RdN) }) { D.TextureResolveMultisample(a, tc); D.TextureCopy(tc, b, Vector3.Zero, Vector3.Zero, new Vector3(S, S, 1), 0, 0, 0, 0); Gpu.Mips(b, S, Mips); }
        foreach (var r in kill) D.FreeRid(r); D.FreeRid(fb); foreach (var r in (Rid[])[c4, n4, z4, tc, sh]) D.FreeRid(r); ImC = RenderingServer.TextureRdCreate(RdC); ImN = RenderingServer.TextureRdCreate(RdN); _vb = _lb = null; _wi = _li = null;
    }

    public void Free()
    {
        foreach (var r in Mesh.Concat(Mat).Append(ImpMat).Append(ShMat)) if (r.IsValid) RenderingServer.FreeRid(r); if (ImC.IsValid) { RenderingServer.FreeRid(ImC); RenderingServer.FreeRid(ImN); Gpu.D.FreeRid(RdC); Gpu.D.FreeRid(RdN); }
    }
}
