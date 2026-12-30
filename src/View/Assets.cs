using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Era.Io;
using Era.Sim;
using Godot;

namespace Era.View;

public readonly record struct Clip(int S, int N, bool Loop, float V, float T);

public sealed class AnimSet { public string Name; public Rid Tex; public int Frames, Bones; public Dictionary<string, Clip> Clips = []; }

// 一个兵种在显卡上的全部东西
public sealed class KindAsset
{
    public UnitFile U; public AnimSet Anim; public readonly Rid[] Mesh = new Rid[6]; public readonly int[] Tris = new int[6]; public Rid MatNear, MatMid, MatFar; public ImageTexture TA, TB; public bool Ready;
    // 最精细的几档没有时退到下一档
    public int Pick(int t) { while (t < 5 && !Mesh[t].IsValid) t++; while (t > 0 && !Mesh[t].IsValid) t--; return t; }
}

public static class Assets
{
    public static readonly Dictionary<string, AnimSet> Anims = []; static readonly ConcurrentDictionary<string, Task<KindAsset>> _kinds = new(); static readonly Dictionary<string, Shader> _sh = []; static readonly object _lk = new();
    static readonly Regex Bare = new("^(rw|eg|ht|my|el|az|zu|gk|mk|pe|ro|ca|se|ga|ri|de)_|_(maa|tlax|nnc)$"), Med = new("^(rw|eg|ht|my|yi|zw|nv|el|ji|cu|jn|bk_kab|gk|mk|pe|qn|zo|ro|ca|se|ga|ri|pa|de|ha|xn|mf|um|vk|ag|nm|tg|cr|ay|mo|sg|en|fq|ot|mg)_");
    static readonly Dictionary<string, float> Mus = new() { ["xb"] = .10f, ["xf"] = .22f, ["xd"] = .05f, ["xu"] = .03f, ["xi"] = .16f, ["xr"] = .14f, ["xj"] = .20f, ["xc"] = .05f, ["va"] = .04f, ["vb"] = .09f, ["vr"] = .05f, ["vc"] = .02f, ["vn"] = .02f, ["za"] = .05f, ["zb"] = .07f, ["zr"] = .08f, ["zc"] = .02f };
    static readonly string[] TierName = ["k1", "k0", "l0", "l1", "l2", "l3"];

    public static void Init()
    {
        RenderingServer.GlobalShaderParameterAdd("g_noise", RenderingServer.GlobalShaderParameterType.Sampler2D, Tex("tex/noise.webp", false));
        RenderingServer.GlobalShaderParameterAdd("g_soil", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(.225f, .162f, .099f, 0));
        RenderingServer.GlobalShaderParameterAdd("g_dust", RenderingServer.GlobalShaderParameterType.Vec4, new Vector4(.62f, .52f, .40f, 0));
        foreach (var f in Directory.GetFiles(D("anim"), "*.anim").Order()) LoadAnim(f);
    }

    public static string D(string rel) => Path.Combine(Paths.Data, rel);
    // path 是 data 目录下的相对路径
    public static ImageTexture Tex(string path, bool mip = true) { var im = new Image(); var e = im.LoadWebpFromBuffer(File.ReadAllBytes(D(path))); if (e != Error.Ok) throw new Exception("贴图读不出来 " + path); if (mip) im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }

    static void LoadAnim(string f)
    {
        var b = File.ReadAllBytes(f); int n = BitConverter.ToInt32(b, 4); var js = JsonDocument.Parse(new ReadOnlyMemory<byte>(b, 8, n)).RootElement; int o = 12 + n;
        foreach (var p in js.EnumerateObject())
        {
            var e = p.Value; int off = e.GetProperty("off").GetInt32(), fr = e.GetProperty("frames").GetInt32(), bo = e.GetProperty("bones").GetInt32(), sz = bo * 3 * fr * 8;
            var a = new AnimSet { Name = p.Name, Frames = fr, Bones = bo, Tex = RenderingServer.Texture2DCreate(Image.CreateFromData(bo * 3, fr, false, Image.Format.Rgbah, b.AsSpan(o + off, sz).ToArray())) };
            foreach (var c in e.GetProperty("clips").EnumerateObject()) { var q = c.Value; a.Clips[c.Name] = new Clip(q.GetProperty("s").GetInt32(), q.GetProperty("n").GetInt32(), q.TryGetProperty("loop", out var l) && l.GetInt32() == 1, q.TryGetProperty("v", out l) ? l.GetSingle() : 0, q.TryGetProperty("T", out l) ? l.GetSingle() : 1); }
            Anims[p.Name] = a;
        }
    }

    // near 2 近 1 中 0 远；kind 0 人 1 马 2 炮
    static Shader Sh(int kind, int near)
    {
        var k = kind + "," + near; lock (_lk) { if (!_sh.TryGetValue(k, out var s)) _sh[k] = s = new Shader { Code = $"shader_type spatial;\n#define KIND {kind}\n#define NEAR {near}\n#include \"res://shaders/soldier.gdshaderinc\"\n" }; return s; }
    }

    public static Task<KindAsset> Kind(string k) => _kinds.GetOrAdd(k, k => Task.Run(() => Load(k)));

    static KindAsset Load(string k)
    {
        try
        {
            var a = new KindAsset { U = UnitFile.Read(File.ReadAllBytes(D($"units/{k}.u"))) }; var u = a.U; var fine = D($"fine/{k}.u"); if (File.Exists(fine)) UnitFile.Read(File.ReadAllBytes(fine), u);
            a.Anim = Anims[u.Set]; Parallel.For(0, 6, i => { if (u.Tiers.TryGetValue(TierName[i], out var t)) { a.Mesh[i] = Mesh(t); a.Tris[i] = t.Tris; } });
            if (u.Color != null) { a.TA = Img(u.Color); a.TB = Img(u.Normal); }
            int kind = u.Gun ? 2 : u.Cav || u.Big ? 1 : 0; a.MatNear = Mat(a, kind, 2); a.MatMid = Mat(a, kind, 1); a.MatFar = Mat(a, kind, 0); foreach (var t in u.Tiers.Values) { t.P = null; t.N = null; t.U = null; t.C = t.J = t.W = t.M = null; t.I = null; }
            a.Ready = true; return a;
        }
        catch (Exception e) { GD.PrintErr("兵种 " + k + ": " + e); throw; }
    }

    static ImageTexture Img(byte[] b) { var im = new Image(); if (im.LoadWebpFromBuffer(b) != Error.Ok) throw new Exception("贴图坏了"); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }

    static Color Hex(string s) { var c = new Color(s); return c.SrgbToLinear(); }

    static Rid Mat(KindAsset a, int kind, int near)
    {
        var u = a.U; var m = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Sh(kind, near).GetRid()); void P(string n, Variant v) => RenderingServer.MaterialSetParam(m, n, v);
        P("bn", a.Anim.Tex); if (a.TA != null) { P("ta", a.TA.GetRid()); P("tb", a.TB.GetRid()); }
        if (kind == 0 && u.Skin != null) P("skin", new Vector3(u.Skin[0], u.Skin[1], u.Skin[2])); if (u.Plate != null) P("plate", new Vector4(u.Plate[0], u.Plate[1], u.Plate[2], u.Plate[3]));
        P("moust", Bare.IsMatch(u.K) ? 0f : Mus.GetValueOrDefault(u.K[..2], .46f)); P("iron", Med.IsMatch(u.K) ? 1f : 0f);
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
        var I = new int[t.I.Length]; for (int i = 0; i < I.Length; i += 3) { I[i] = t.I[i]; I[i + 1] = t.I[i + 2]; I[i + 2] = t.I[i + 1]; } // Godot 的正面是顺时针
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = P; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.TexUV] = U; a[(int)Godot.Mesh.ArrayType.Custom0] = t.J; a[(int)Godot.Mesh.ArrayType.Custom1] = t.W; a[(int)Godot.Mesh.ArrayType.Custom2] = t.C; a[(int)Godot.Mesh.ArrayType.Custom3] = t.M; a[(int)Godot.Mesh.ArrayType.Index] = I;
        var m = RenderingServer.MeshCreate(); RenderingServer.MeshAddSurfaceFromArrays(m, RenderingServer.PrimitiveType.Triangles, a); return m;
    }
}
