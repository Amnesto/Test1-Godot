using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

public readonly record struct Clip(int S, int N, bool Loop, float V, float T);

// 动作名编成号：每帧要给上万人挑动作，不能拿字符串去查字典。各组动作共用一套号
public static class An
{
    public const int Max = 384; static readonly Dictionary<string, int> _id = []; static readonly string[] _nm = new string[Max];
    public static int Id(string s) { lock (_id) { if (_id.TryGetValue(s, out int i)) return i; if (_id.Count >= Max) throw new Exception("动作名太多"); _nm[_id.Count] = s; _id[s] = _id.Count; return _id.Count - 1; } }
    public static string Name(int i) => i < 0 ? "" : _nm[i];
}

// 一组动作。By 按 An 的号取，N 为 0 表示这组里没有；Wp 是武器骨头（第 19 根）每一帧的 3×4 矩阵，算枪口位置用
public sealed class AnimSet
{
    public string Name; public Rid Tex; public int Frames, Bones; public readonly Dictionary<string, Clip> Clips = []; public readonly Clip[] By = new Clip[An.Max]; public float[] Wp;
    public bool Has(int c) => c >= 0 && By[c].N > 0;
}

// 一个兵种在显卡上的全部东西。Mesh 从细到粗：k1 k0 l0 l1 l2 l3
public sealed class KindAsset
{
    public string Key; public UnitFile U; public AnimSet Anim; public readonly Rid[] Mesh = new Rid[6]; public readonly int[] Tris = new int[6]; public Rid MatNear, MatMid, MatFar; public ImageTexture TA, TB; public bool Ready;
    public KindAsset Base; public int Refs; public bool Big => U.Big; public bool Cav => U.Cav; public float R => U.Big ? 6 : U.Cav ? 3.5f : 2.5f; // Base：带 @ 的变体借用它的网格和贴图
    public float Tip = 1.1f;                                                                             // 手里的长家伙从握把到枪口、矛尖多长
    internal int FineState; internal Rid FineMesh; internal int FineTris; internal double FineUsed; public bool HasFine; // 0 没有 1 正在读 2 读好了等着换上 3 在用
    // 最精细的几档没有时退到下一档
    public int Pick(int t) { while (t < 5 && !Mesh[t].IsValid) t++; while (t > 0 && !Mesh[t].IsValid) t--; return t; }
    public Rid Mat(int tier) => tier <= 3 ? MatNear : tier == 4 ? MatMid : MatFar;
}

public static class Assets
{
    // 兵种、树种在后台并行解包。Godot 数组和网格上传共用一把锁，避免多线程同时进入原生上传接口。
    internal static readonly object MeshUpload = new();
    // 所有加载线程共用一个上传入口。底层函数只借用这三个容器的指针，
    // 包括空的变形数组和 LOD 字典，在原生调用返回前都必须存活。
    internal static void UploadTriangles(Rid mesh, Godot.Collections.Array arrays, RenderingServer.ArrayFormat flags = 0)
    {
        lock (MeshUpload)
        {
            using var shapes = new Godot.Collections.Array();
            using var lods = new Godot.Collections.Dictionary();
            RenderingServer.MeshAddSurfaceFromArrays(mesh, RenderingServer.PrimitiveType.Triangles, arrays, shapes, lods, flags);
            GC.KeepAlive(arrays);
        }
    }
    public static readonly Dictionary<string, AnimSet> Anims = []; static readonly ConcurrentDictionary<string, Task<KindAsset>> _kinds = new(); static readonly Dictionary<string, Shader> _sh = []; static readonly object _lk = new(); static ImageTexture _noise; static int _fine; internal static ImageTexture Noise => _noise;
    static readonly Regex Bare = new("^(rw|eg|ht|my|el|az|zu|gk|mk|pe|ro|ca|se|ga|ri|de)_|_(maa|tlax|nnc)$"), Med = new("^(rw|eg|ht|my|yi|zw|nv|el|ji|cu|jn|bk_kab|gk|mk|pe|qn|zo|ro|ca|se|ga|ri|pa|de|ha|xn|mf|um|vk|ag|nm|tg|cr|ay|mo|sg|en|fq|ot|mg)_");
    static readonly Dictionary<string, float> Mus = new() { ["xb"] = .10f, ["xf"] = .22f, ["xd"] = .05f, ["xu"] = .03f, ["xi"] = .16f, ["xr"] = .14f, ["xj"] = .20f, ["xc"] = .05f, ["va"] = .04f, ["vb"] = .09f, ["vr"] = .05f, ["vc"] = .02f, ["vn"] = .02f, ["za"] = .05f, ["zb"] = .07f, ["zr"] = .08f, ["zc"] = .02f };
    static readonly string[] TierName = ["k1", "k0", "l0", "l1", "l2", "l3"];

    // 着色器的公用段先在主线程读好、一直留着。后台线程编着色器时引擎会去读 #include；几个线程同时读同一个、主线程又正等着它们，就互相等死（人的着色器加上公用雾以后必现）
    static readonly string[] Incs = ["globals", "tree_env", "sky", "shade", "soldier", "held", "rig", "house", "wire", "debris", "tree", "grass", "crop", "rock", "ground", "flag"]; static readonly List<ShaderInclude> _inc = [];

    public static void Init()
    {
        Globals.Init(); // 后台准备材质时，天空部件可能还没有加载
        foreach (var n in Incs) _inc.Add(ResourceLoader.Load<ShaderInclude>($"res://shaders/{n}.gdshaderinc") ?? throw new Exception("着色器读不出来 " + n));
        _noise = Tex("tex/noise.webp"); RenderingServer.GlobalShaderParameterAdd("g_noise", RenderingServer.GlobalShaderParameterType.Sampler2D, _noise);
        RenderingServer.GlobalShaderParameterAdd("g_soil", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(.225f, .162f, .099f, 0));
        RenderingServer.GlobalShaderParameterAdd("g_dust", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(.62f, .52f, .40f, 0));
        foreach (var f in Directory.GetFiles(D("anim"), "*.anim").Order()) LoadAnim(f);
        if (Engine.GetMainLoop() is SceneTree t) t.Root.TreeExiting += Quit; // 退出时根节点最后离场，这时各部件都已经收拾完了
    }

    public static string D(string rel) => Path.Combine(Paths.Data, rel);
    // path 是 data 目录下的相对路径
    public static ImageTexture Tex(string path, bool mip = true) { var im = new Image(); var e = im.LoadWebpFromBuffer(File.ReadAllBytes(D(path))); if (e != Error.Ok) throw new Exception("贴图读不出来 " + path); if (mip) im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }

    static void LoadAnim(string f)
    {
        var b = File.ReadAllBytes(f); int n = BitConverter.ToInt32(b, 4); var js = JsonDocument.Parse(new ReadOnlyMemory<byte>(b, 8, n)).RootElement; int o = 12 + n;
        foreach (var p in js.EnumerateObject())
        {
            var e = p.Value; int off = e.GetProperty("off").GetInt32(), fr = e.GetProperty("frames").GetInt32(), bo = e.GetProperty("bones").GetInt32(), sz = bo * 3 * fr * 8; if (p.Name is "elj" or "elt") Sink(b.AsSpan(o + off, sz), e.GetProperty("clips").GetProperty("die"), bo);
            var a = new AnimSet { Name = p.Name, Frames = fr, Bones = bo };
            foreach (var c in e.GetProperty("clips").EnumerateObject())
            {
                var q = c.Value; int s = q.GetProperty("s").GetInt32(), count = q.GetProperty("n").GetInt32();
                a.By[An.Id(c.Name)] = a.Clips[c.Name] = new Clip(s, count, q.TryGetProperty("loop", out var l) && l.GetInt32() == 1, q.TryGetProperty("v", out l) ? l.GetSingle() : 0, q.TryGetProperty("T", out l) ? l.GetSingle() : 1);
                ArmMotion.Prepare(a.Name, c.Name, bo, b.AsSpan(o + off + s * bo * 24, count * bo * 24));
            }
            using var im = Image.CreateFromData(bo * 3, fr, false, Image.Format.Rgbah, b.AsSpan(o + off, sz).ToArray());
            a.Tex = RenderingServer.Texture2DCreate(im); if (bo > 19) { a.Wp = new float[fr * 12]; for (int i = 0; i < fr; i++) for (int k = 0; k < 12; k++) a.Wp[i * 12 + k] = (float)BitConverter.ToHalf(b, o + off + (i * bo + 19) * 24 + k * 2); }
            Anims[p.Name] = a;
        }
    }

    // 战象倒下的那段，身子离地还差二十来厘米（网页版靠草挡着）：把象自己的骨头（22 到 47，前面是象夫，后面是背上的人）在着地那一段压下去
    static void Sink(Span<byte> d, JsonElement c, int bo) { int s = c.GetProperty("s").GetInt32(), n = c.GetProperty("n").GetInt32(); for (int i = 0; i < n; i++) { float k = Math.Clamp((i / (float)n - .25f) / .35f, 0, 1); k = k * k * (3 - 2 * k) * .23f; for (int j = 22; j < 48 && j < bo; j++) { var q = d.Slice(((s + i) * bo + j) * 24 + 14, 2); BitConverter.TryWriteBytes(q, (Half)((float)BitConverter.ToHalf(q) - k)); } } }

    // near 2 近 1 中 0 远；kind 0 人 1 马 2 炮
    static Shader Sh(int kind, int near) => Code($"soldier{kind},{near}", $"shader_type spatial;\n#define KIND {kind}\n#define NEAR {near}\n#include \"res://shaders/soldier.gdshaderinc\"\n");
    // 同一段着色器只编一次；退出时统一释放
    internal static Shader Code(string code) => Code(code, code);
    internal static Shader Gd(string n) { lock (_lk) { if (!_sh.TryGetValue("/" + n, out var s)) _sh["/" + n] = s = ResourceLoader.Load<Shader>($"res://shaders/{n}.gdshader") ?? throw new Exception("着色器读不出来 " + n); return s; } } // 着色器文件。几份画面共用一个，谁也不许自己释放
    internal static Shader Code(string key, string code) { lock (_lk) { if (!_sh.TryGetValue(key, out var s)) _sh[key] = s = new Shader { Code = code }; return s; } }

    // 兵种包的名字；“名字@动作组”是同一个人换一组动作（例如炮手骑在拉炮的马上：fr_art@drv）
    public static Task<KindAsset> Kind(string k) => _kinds.GetOrAdd(k, k => Task.Run(() => Load(k)));
    // 有画面要用：读的时候就占着，免得上一仗收场时把刚读好的清掉。用完 Release
    static readonly Dictionary<string, int> _hold = []; static readonly object _kl = new();
    internal static Task<KindAsset> Hold(string k) { lock (_kl) { _hold[k] = _hold.GetValueOrDefault(k) + 1; return Kind(k); } }
    internal static void Release(string k) { lock (_kl) if (_hold.TryGetValue(k, out int n)) { if (n > 1) _hold[k] = n - 1; else _hold.Remove(k); } }
    public static bool Has(string k) { int a = k.IndexOf('@'); return File.Exists(D($"units/{(a < 0 ? k : k[..a])}.u")); }

    static async Task<KindAsset> Load(string k)
    {
        try
        {
            int at = k.IndexOf('@'); if (at >= 0) { var b0 = await Kind(k[..at]); var set = k[(at + 1)..]; var v = new KindAsset { Key = k, U = b0.U, Base = b0, Anim = Anims[set], TA = b0.TA, TB = b0.TB, Tip = b0.Tip }; Interlocked.Increment(ref b0.Refs); for (int i = 1; i < 6; i++) { v.Mesh[i] = b0.Mesh[i]; v.Tris[i] = b0.Tris[i]; } Mats(v, 0, false); v.Ready = true; return v; }
            var raw = File.ReadAllBytes(D($"units/{k}.u")); var a = new KindAsset { Key = k, U = UnitFile.Read(raw) }; var u = a.U; bool stk; using (var h = JsonDocument.Parse(new ReadOnlyMemory<byte>(raw, 8, BitConverter.ToInt32(raw, 4)))) stk = J.B(h.RootElement, "stk"); a.HasFine = File.Exists(D($"fine/{k}.u")); a.Anim = Anims[u.Set]; a.Tip = TipOf(u);
            if (u.Tiers.TryGetValue("l3", out var far) && u.Tiers.TryGetValue("l2", out var mid)) Match(far, mid); Parallel.For(1, 6, i => { if (u.Tiers.TryGetValue(TierName[i], out var t)) { a.Mesh[i] = Mesh(t); a.Tris[i] = t.Tris; } });
            if (u.Color != null) { a.TA = Img(u.Color); a.TB = Img(u.Normal); u.Color = u.Normal = null; }
            Mats(a, u.Gun ? 2 : u.Cav || u.Big ? 1 : 0, stk); u.Tiers.Clear(); a.Ready = true; return a;
        }
        catch (Exception e) { GD.PrintErr("兵种 " + k + ": " + e); throw; }
    }

    // 最远那档只有一百来个三角，白皮带之类的小东西丢了，和上一档接不上：每个顶点改成上一档同一根骨头附近、朝向相近的那片颜色的平均（按线性亮度算）
    static void Match(MeshTier a, MeshTier b)
    {
        float X(MeshTier t, int v, int c) => t.Min[c] + t.P[v * 3 + c] * t.Ext[c] / 65535; int Bone(MeshTier t, int v) { int k = 0; for (int i = 1; i < 4; i++) if (t.W[v * 4 + i] > t.W[v * 4 + k]) k = i; return t.J[v * 4 + k]; } float L(int v, int c) => MathF.Pow(b.C[v * 4 + c] / 255f, 2.2f);
        var by = new Dictionary<int, List<(Vector3 P, Vector3 N, Vector3 C)>>(); for (int i = 0; i < b.I.Length; i += 3) { int p = b.I[i], q = b.I[i + 1], r = b.I[i + 2]; var P = new Vector3(X(b, p, 0), X(b, p, 1), X(b, p, 2)); var Q = new Vector3(X(b, q, 0), X(b, q, 1), X(b, q, 2)); var R = new Vector3(X(b, r, 0), X(b, r, 1), X(b, r, 2)); int k = Bone(b, p); if (!by.TryGetValue(k, out var l)) by[k] = l = []; l.Add(((P + Q + R) / 3, (Q - P).Cross(R - P) * .5f, new Vector3(L(p, 0) + L(q, 0) + L(r, 0), L(p, 1) + L(q, 1) + L(r, 1), L(p, 2) + L(q, 2) + L(r, 2)) / 3)); }
        for (int v = 0; v < a.Verts; v++)
        {
            if (!by.TryGetValue(Bone(a, v), out var l)) continue; var p = new Vector3(X(a, v, 0), X(a, v, 1), X(a, v, 2)); var (nx, ny, nz) = MeshTier.UnOct(a.N[v * 2], a.N[v * 2 + 1], MeshCodec.NB); var n = new Vector3(nx, ny, nz); var s = Vector3.Zero; float w = 0; foreach (var (P, N, C) in l) { float g = MathF.Max(0, N.Dot(n)) * MathF.Exp(-(P - p).LengthSquared() * 160); s += C * g; w += g; } if (w < 1e-6f) continue; // 半径约 8 厘米
            s /= w; for (int c = 0; c < 3; c++) a.C[v * 4 + c] = (byte)Math.Clamp((int)(MathF.Pow(s[c], 1 / 2.2f) * 255 + .5f), 0, 255);
        }
    }

    // 武器骨头上的点沿枪身（本地 y）伸出去多远。火枪上了刺刀，枪口要往回收
    static float TipOf(UnitFile u)
    {
        if (u.Gun || !u.Tiers.TryGetValue("l0", out var t)) return 1.1f; float hi = .3f, rod = 0; for (int i = 0; i < t.Verts; i++) for (int q = 0; q < 4; q++) if (t.W[i * 4 + q] > 127) { float y = t.Min[1] + t.P[i * 3 + 1] * t.Ext[1] / 65535; if (t.J[i * 4 + q] == 19) hi = MathF.Max(hi, y); else if (t.J[i * 4 + q] == 22 && u.Set == "inf") rod = MathF.Max(rod, y); }
        return rod > .5f ? MathF.Min(hi, rod) : hi;
    }

    static ImageTexture Img(byte[] b) { using var im = new Image(); if (im.LoadWebpFromBuffer(b) != Error.Ok) throw new Exception("贴图坏了"); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }
    static Color Hex(string s) { var c = new Color(s); return c.SrgbToLinear(); }

    static void Mats(KindAsset a, int kind, bool stk) { a.MatNear = Mat(a, kind, 2, stk); a.MatMid = Mat(a, kind, 1, stk); a.MatFar = Mat(a, kind, 0, stk); }
    static Rid Mat(KindAsset a, int kind, int near, bool stk)
    {
        var u = a.U; var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Sh(kind, near).GetRid()); void P(string n, Variant v) => RenderingServer.MaterialSetParam(m, n, v);
        P("bn", a.Anim.Tex); P("bones", kind == 0 && a.Base != null ? 22 : a.Anim.Bones); if (a.TA != null) { P("ta", a.TA.GetRid()); P("tb", a.TB.GetRid()); }
        if ((kind == 0 || (kind == 1 && stk)) && u.Skin != null) P("skin", new Vector3(u.Skin[0], u.Skin[1], u.Skin[2])); if (u.Plate != null) P("plate", new Vector4(u.Plate[0], u.Plate[1], u.Plate[2], u.Plate[3]));
        string look = u.Meta.TryGetProperty("as", out var am) ? am.GetString() : u.K; /* 由别国兵种改出来的，长相规则跟母本 */ P("moust", Bare.IsMatch(look) ? 0f : Mus.GetValueOrDefault(look[..2], .46f)); P("iron", Med.IsMatch(look) ? 1f : 0f); P("strap", stk ? 1f : 0f); P("trou", u.K == "fr_line" ? 1f : .45f); if (u.K == "xb_des") P("drill", true); if (u.Cav && !u.Big) P("horse", true);
        if (u.Meta.TryGetProperty("field", out var field))
        {
            P("tailored", u.Meta.TryGetProperty("outfit", out _));
            P("field", field.GetProperty("block").GetSingle());
            P("fabric", field.GetProperty("colors").EnumerateArray().Select(c => Hex(c.GetString())).Select(c => new Vector3(c.R, c.G, c.B)).ToArray());
            P("moust", .045f);
        }
        if (u.Meta.TryGetProperty("dye", out var d))
        {
            static Vector3[] Seven(JsonElement e) { int n = e.GetArrayLength(); var o = new Vector3[7]; for (int i = 0; i < 7; i++) { var c = Hex(e[i % n].GetString()); o[i] = new Vector3(c.R, c.G, c.B); } return o; }
            P("dc", Seven(d.GetProperty("c"))); P("dt", Seven(d.GetProperty("t"))); bool pair = d.TryGetProperty("pair", out var q) && q.ValueKind != JsonValueKind.False && q.ToString() != "0"; P("db", new Vector4(d.GetProperty("cb").GetSingle(), d.GetProperty("tb").GetSingle(), d.GetProperty("c").GetArrayLength(), pair ? 0 : d.GetProperty("t").GetArrayLength()));
        }
        return m;
    }

    public static Rid Mesh(MeshTier t)
    {
        int n = t.Verts; var P = new Vector3[n]; var N = new Vector3[n]; var U = new Vector2[n]; float kx = t.Ext[0] / 65535, ky = t.Ext[1] / 65535, kz = t.Ext[2] / 65535;
        for (int i = 0; i < n; i++) { P[i] = new Vector3(t.Min[0] + t.P[i * 3] * kx, t.Min[1] + t.P[i * 3 + 1] * ky, t.Min[2] + t.P[i * 3 + 2] * kz); var (x, y, z) = MeshTier.UnOct(t.N[i * 2], t.N[i * 2 + 1], MeshCodec.NB); N[i] = new Vector3(x, y, z); U[i] = new Vector2(t.U[i * 2] / 65535f, t.U[i * 2 + 1] / 65535f); }
        var indices = Flip(t.I);
        lock (MeshUpload)
        {
            using var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.TexUV] = U; a[(int)Godot.Mesh.ArrayType.Custom0] = t.J; a[(int)Godot.Mesh.ArrayType.Custom1] = t.W; a[(int)Godot.Mesh.ArrayType.Custom2] = t.C; a[(int)Godot.Mesh.ArrayType.Custom3] = t.M; a[(int)Godot.Mesh.ArrayType.Index] = indices;
            var m = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(m, a); return m;
        }
    }
    internal static int[] Flip(int[] s) { var I = new int[s.Length]; for (int i = 0; i < I.Length; i += 3) { I[i] = s[i]; I[i + 1] = s[i + 2]; I[i + 2] = s[i + 1]; } return I; } // Godot 的正面是顺时针

    // ---- 最精细那一档：走近了才在后台读，同时只读一个，用不着了就放掉 ----
    public static void WantFine(KindAsset a)
    {
        a.FineUsed = Time.GetTicksMsec() * .001; if (!a.HasFine || a.FineState != 0 || Interlocked.CompareExchange(ref _fine, 1, 0) != 0) return; a.FineState = 1;
        Task.Run(() =>
        {
            try { var u = UnitFile.Read(File.ReadAllBytes(D($"fine/{a.U.K}.u")), new UnitFile()); if (u.Tiers.TryGetValue("k1", out var t)) { a.FineTris = t.Tris; a.FineMesh = Mesh(t); Volatile.Write(ref a.FineState, 2); } else a.HasFine = false; }
            catch (Exception e) { a.HasFine = false; GD.PrintErr("精细模型 " + a.Key + ": " + e.Message); }
            finally { Volatile.Write(ref _fine, 0); }
        });
    }

    // ---- 释放 ----
    static void F(ref Rid r) { if (r.IsValid) RenderingServer.FreeRid(r); r = default; }
    internal static void DropFine(KindAsset a) { if (a.FineState is 2 or 3) { F(ref a.FineMesh); a.Mesh[0] = default; a.Tris[0] = 0; a.FineState = 0; } }
    static void Drop(KindAsset a)
    {
        // 精细网格上传依赖主线程消费渲染队列，退出和切画质时不能只休眠。
        while (Volatile.Read(ref a.FineState) == 1 && a.HasFine) { RenderingServer.ForceSync(); Thread.Sleep(1); }
        F(ref a.MatNear); F(ref a.MatMid); F(ref a.MatFar);
        if (a.Base == null) { DropFine(a); for (int i = 1; i < 6; i++) F(ref a.Mesh[i]); a.TA?.Dispose(); a.TB?.Dispose(); } else a.Base.Refs--; a.TA = a.TB = null; a.Ready = false;
    }
    // 把没人用的兵种从显存里清掉。Troops.Add 记一次使用，Troops.Free 减掉
    public static void Sweep(bool all = false)
    {
        lock (_kl) for (int pass = 0; pass < 2; pass++) foreach (var (k, t) in _kinds.ToArray())
        {
            bool sub = k.Contains('@'); if (sub != (pass == 0)) continue; if (!t.IsCompleted) { if (!all) continue; Join(t); } if (!t.IsCompletedSuccessfully) { _kinds.TryRemove(k, out _); continue; }
            if (!all && (t.Result.Refs > 0 || _hold.ContainsKey(k) || !sub && _kinds.Any(q => !q.Value.IsCompleted && q.Key.StartsWith(k + "@")))) continue; _kinds.TryRemove(k, out _); Drop(t.Result);   // 变体还在读的时候，它借用的那一份也不能动
        }
    }
    // 主线程等一个后台任务。后台可能正等主线程去执行它排进渲染队列的命令，干等就互相等死，所以边等边清队列
    public static bool Join(Task t) { while (!t.IsCompleted) { RenderingServer.ForceSync(); Task.WaitAny([t], 2); } return t.IsCompletedSuccessfully; }
    // g_noise 不撤：引擎关门时自己会清（Main::cleanup 里的 global_shader_parameters_clear），先撤反而让还没放掉的材质报错。
    // 最后收一次垃圾：没人要的贴图、着色器要是留给终结线程，会和引擎关门撞在一起
    static void Quit()
    {
        Sweep(true); foreach (var a in Anims.Values) F(ref a.Tex); Anims.Clear(); lock (_lk) { foreach (var s in _sh.Values) s.Dispose(); _sh.Clear(); foreach (var s in _inc) s.Dispose(); _inc.Clear(); }
        _noise?.Dispose(); _noise = null; GC.Collect(); GC.WaitForPendingFinalizers(); RenderingServer.ForceSync();
    }
}
