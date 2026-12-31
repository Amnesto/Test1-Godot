using System;
using System.Collections.Generic;
using System.Linq;
using Era.Io;
using Era.Sim;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 一种飞机、直升机、导弹、鱼雷、炸弹画起来要的东西：四档网格、玻璃和机徽那一层。零件的矩阵在 AirBones 里，着色器用陆战机器那一套（rig.gdshaderinc）
// 每架占 Bones 格：0 机身 1 左翼 2 右翼 3 起落架 4 助推器 5 折起来的旋翼，后面依次是螺旋桨、旋翼、尾桨
public sealed class AirKind
{
    public const int WingL = 1, WingR = 2, Gear = 3, Boost = 4, Folded = 5, Prop = 6;
    public readonly AirModel M; public readonly Rid[] Mesh = new Rid[4], Glass = new Rid[4]; public readonly int[] Tris = new int[4]; public readonly int Bones, Rotor, Tail; public float R, KeelY; int _refs; List<(Godot.Collections.Array a, long f, bool glass, int l)> _raw = []; public bool Loaded;
    static readonly Dictionary<string, AirKind> _all = []; static readonly object _lk = new();
    public static AirKind Hold(string look) { lock (_lk) { if (!_all.TryGetValue(look, out var k)) { var m = AirModel.Of(look); if (m == null) return null; k = _all[look] = new AirKind(m); } k._refs++; return k; } }
    public void Release() { lock (_lk) { if (--_refs > 0) return; _all.Remove(M.Look); } for (int i = 0; i < 4; i++) { Rd.FreeRs(ref Mesh[i]); Rd.FreeRs(ref Glass[i]); } foreach (var q in _raw) q.a.Dispose(); _raw = []; }
    AirKind(AirModel m)
    {
        M = m; Rotor = Prop + m.Props.Length; Tail = Rotor + m.Rotors.Length; Bones = Tail + 1; var pk = ShipPack.Open(ShipPack.AirPath(m.Look)); float[] Uv(string n) => pk.J.TryGetProperty(n, out var e) ? [.. e.EnumerateArray().Select(q => q.GetSingle())] : new float[4]; var uv = Uv("uv"); var mk = Uv("mark"); var T = pk.Mesh("M"); var D = pk.Mesh("D"); KeelY = m.Lo.Y; R = MathF.Max(m.Hi.Length(), m.Lo.Length()) + (m.Rotors.Length > 0 ? m.Rotors[0].R : 0);
        for (int l = 0; l < 4 && l < T.Length; l++) { var g = T[l]; bool near = l < 2; Tris[l] = g.Tris; Add(g, false, l, t => !near || g.B[g.I[t] * g.NB + ShipPack.Mat] != 21); var parts = new List<(RMesh, bool)>(); if (near) parts.Add((g, false)); if (near && D.Length > 0) parts.Add((D[0], true)); if (parts.Count > 0) Blend(l, parts); }
        int Bone(RMesh g, int i) { int kd = g.B[i * g.NB + ShipPack.Kind], w = ShipPack.Num(g, i, ShipPack.Which); return kd switch { AirModel.Wing => w == 0 ? WingL : WingR, AirModel.Prop => Prop + w, AirModel.Rotor => Rotor + w, AirModel.Folded => Folded, AirModel.Tail => Tail, AirModel.Gear => Gear, AirModel.Boost => Boost, _ => 0 }; }
        void Fill(RMesh g, int i, bool mark, int o, Vector3[] v, Vector3[] n, byte[] c0, float[] c1, float[] c2, byte[] c3, bool far)
        {
            g.Pos(i, out float x, out float y, out float z); v[o] = new(x, y, z); var (a, b, c) = MeshTier.UnOct(g.N[i * 2], g.N[i * 2 + 1], 10); n[o] = new(a, b, c); c3[o * 4] = (byte)Bone(g, i); if (mark) v[o] += n[o] * .006f; var q = g.B.AsSpan(i * g.NB, g.NB); int mat = q[ShipPack.Mat]; if (far && mat == 21) mat = 6; for (int k = 0; k < 3; k++) c0[o * 4 + k] = (byte)MathF.Round(MathF.Sqrt(q[k] / 255f) * 255); c0[o * 4 + 3] = (byte)mat; float u = g.X[i * g.NX] / 65535f, w = g.X[i * g.NX + 1] / 65535f; int pt = ShipPack.Num(g, i, ShipPack.Part);
            if (mark) { c2[o * 4] = mk[0] + u * mk[1]; c2[o * 4 + 1] = mk[2] + w * mk[3]; c2[o * 4 + 2] = 1; c2[o * 4 + 3] = pt; return; }
            c1[o * 4] = uv[0] + u * uv[1]; c1[o * 4 + 1] = uv[2] + w * uv[3]; var pn = pt < m.Pan.Length ? m.Pan[pt] : new System.Numerics.Vector2(-1, 0); c1[o * 4 + 2] = pn.X; c1[o * 4 + 3] = pn.Y; if (m.Camo == 1) { float d = MathF.Abs(q[0] / 255f - m.CamoA.X) + MathF.Abs(q[1] / 255f - m.CamoA.Y) + MathF.Abs(q[2] / 255f - m.CamoA.Z); if (d < .024f) c3[o * 4 + 1] = 255; }
        }
        void Add(RMesh g, bool mark, int l, Func<int, bool> keep) { int n = g.Verts; var v = new Vector3[n]; var nn = new Vector3[n]; var c0 = new byte[n * 4]; var c1 = new float[n * 4]; var c3 = new byte[n * 4]; for (int i = 0; i < n; i++) Fill(g, i, mark, i, v, nn, c0, c1, null, c3, l >= 2); var I = new List<int>(g.I.Length); for (int t = 0; t < g.I.Length; t += 3) if (keep(t)) { I.Add(g.I[t]); I.Add(g.I[t + 1]); I.Add(g.I[t + 2]); } Put(v, nn, c0, c1, null, c3, [.. I], false, l); }
        void Blend(int l, List<(RMesh g, bool mark)> L)
        {
            var use = new List<(RMesh g, bool mark, int i)>(); var I = new List<int>(); foreach (var (g, mark) in L) { var at = new Dictionary<int, int>(); for (int t = 0; t < g.I.Length; t += 3) { if (!mark && g.B[g.I[t] * g.NB + ShipPack.Mat] != 21) continue; for (int e = 0; e < 3; e++) { int i = g.I[t + e]; if (!at.TryGetValue(i, out int o)) { at[i] = o = use.Count; use.Add((g, mark, i)); } I.Add(o); } } }
            if (I.Count == 0) return; int n = use.Count; var v = new Vector3[n]; var nn = new Vector3[n]; var c0 = new byte[n * 4]; var c1 = new float[n * 4]; var c2 = new float[n * 4]; var c3 = new byte[n * 4]; for (int o = 0; o < n; o++) Fill(use[o].g, use[o].i, use[o].mark, o, v, nn, c0, c1, c2, c3, false); Put(v, nn, c0, c1, c2, c3, [.. I], true, l);
        }
        void Put(Vector3[] v, Vector3[] n, byte[] c0, float[] c1, float[] c2, byte[] c3, int[] I, bool glass, int l)
        {
            const long F4 = (long)Godot.Mesh.ArrayCustomFormat.RgbaFloat; var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = v; a[(int)Godot.Mesh.ArrayType.Normal] = n; a[(int)Godot.Mesh.ArrayType.Custom0] = c0; a[(int)Godot.Mesh.ArrayType.Custom1] = c1; a[(int)Godot.Mesh.ArrayType.Custom3] = c3; a[(int)Godot.Mesh.ArrayType.Index] = I; long f = F4 << (int)Godot.Mesh.ArrayFormat.FormatCustom1Shift; if (c2 != null) { a[(int)Godot.Mesh.ArrayType.Custom2] = c2; f |= F4 << (int)Godot.Mesh.ArrayFormat.FormatCustom2Shift; } else a[(int)Godot.Mesh.ArrayType.Custom2] = new byte[v.Length * 4]; _raw.Add((a, f, glass, l));
        }
    }
    public void Load() { if (Loaded) return; Loaded = true; foreach (var q in _raw) { var m = RenderingServer.MeshCreate(); Assets.UploadTriangles(m, q.a, (RenderingServer.ArrayFormat)q.f); (q.glass ? Glass : Mesh)[q.l] = m; q.a.Dispose(); } _raw = []; }
}

// 零件的矩阵：1536 宽的浮点图，每行 512 根，每根三格（和 rig.gdshaderinc 的取法一致）。第 1 根放天气
public sealed class AirBones
{
    const int Row = 512; M34[] _d = new M34[Row * 4]; public int N = 2; int _rows; Rid _rd, _tex; readonly RenderingDevice _dev = RenderingServer.GetRenderingDevice(); readonly List<Rid> _mats = [];
    public AirBones() { _d[0] = M34.Id; Room(4); }
    public void Use(Rid m) { _mats.Add(m); RenderingServer.MaterialSetParam(m, "bones", _tex); }
    void Room(int rows)
    {
        if (rows <= _rows) return; var old = (_tex, _rd); _rows = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)rows); if (_d.Length < _rows * Row) Array.Resize(ref _d, _rows * Row);
        using var f = new RDTextureFormat { Width = Row * 3, Height = (uint)_rows, Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit }; using var v = new RDTextureView(); _rd = _dev.TextureCreate(f, v); _tex = RenderingServer.TextureRdCreate(_rd); foreach (var m in _mats) RenderingServer.MaterialSetParam(m, "bones", _tex); if (old._tex.IsValid) { RenderingServer.FreeRid(old._tex); _dev.FreeRid(old._rd); }
    }
    public void Begin(float wet, float snow) { N = 2; _d[1] = new M34 { Xx = wet, Yx = snow }; }
    public int Take(int n) { int o = N; N += n; if (N > _d.Length) Array.Resize(ref _d, Math.Max((N + Row - 1) / Row * Row, _d.Length * 2)); _d.AsSpan(o, n).Fill(M34.Id); return o; }
    public Span<M34> At(int o, int n) => _d.AsSpan(o, n);
    public void Flush() { Room((N + Row - 1) / Row); if (_d.Length < _rows * Row) Array.Resize(ref _d, _rows * Row); _dev.TextureUpdate(_rd, 0, System.Runtime.InteropServices.MemoryMarshal.AsBytes(_d.AsSpan(0, _rows * Row))); }
    public void Free() { if (_tex.IsValid) RenderingServer.FreeRid(_tex); if (_rd.IsValid) _dev.FreeRid(_rd); _tex = _rd = default; }
}

// 一种机器的几批：四档、玻璃、影子
public sealed class AirSet
{
    public readonly AirKind K; readonly Row16<ShipInst>[] _b = new Row16<ShipInst>[4], _g = new Row16<ShipInst>[4]; readonly Row16<ShipInst> _sh; readonly Rid[] _m = new Rid[3];
    public AirSet(AirKind k, AirBones bo, Rid sc)
    {
        K = k; k.Load(); for (int i = 0; i < 3; i++) { var m = _m[i] = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(m, Assets.Gd(i switch { 0 => "sea_plane", 1 => "sea_plane_far", _ => "sea_plane_mark" }).GetRid()); bo.Use(m); RenderingServer.MaterialSetParam(m, "nz", Assets.Noise.GetRid()); Vector3 V(System.Numerics.Vector3 q) => new(q.X, q.Y, q.Z); RenderingServer.MaterialSetParam(m, "ca", V(k.M.CamoA)); RenderingServer.MaterialSetParam(m, "cb", V(k.M.CamoB)); RenderingServer.MaterialSetParam(m, "cc", V(k.M.CamoC)); RenderingServer.MaterialSetParam(m, "cm", new Vector4(k.M.Camo, k.M.CamoScale, k.M.CamoEdge, k.M.CamoOff)); }
        for (int l = 0; l < 4; l++) { if (k.Mesh[l].IsValid) _b[l] = new(k.Mesh[l], _m[l < 2 ? 0 : 1], sc, 8, Big); if (k.Glass[l].IsValid) _g[l] = new(k.Glass[l], _m[2], sc, 8, Big); } int s = k.Mesh[2].IsValid ? 2 : 0; while (!k.Mesh[s].IsValid && s > 0) s--; _sh = new(k.Mesh[s], _m[1], sc, 8, Big); RenderingServer.InstanceGeometrySetCastShadowsSetting(_sh.Ins, RenderingServer.ShadowCastingSetting.ShadowsOnly);
    }
    static readonly Aabb Big = new(-90000, -4000, -90000, 180000, 16000, 180000);
    public System.Collections.Generic.IEnumerable<Row16<ShipInst>> All() { foreach (var r in _b) if (r != null) yield return r; foreach (var r in _g) if (r != null) yield return r; if (_sh != null) yield return _sh; }
    public void Begin() { for (int l = 0; l < 4; l++) { if (_b[l] != null) _b[l].N = 0; if (_g[l] != null) _g[l].N = 0; } _sh.N = 0; }
    // 玻璃和机徽朝镜头挪一点点，不和机身抢
    public void Add(in Transform3D t, Vector4 c, int l, Vector3 eye, bool shade) { while (l > 0 && _b[l] == null) l--; _b[l].Add() = new ShipInst(t, c); if (_g[l] != null) { const float e = .0012f; _g[l].Add() = new ShipInst(new Transform3D(t.Basis.Scaled(Vector3.One * (1 - e)), t.Origin + (eye - t.Origin) * e), c); } if (shade) _sh.Add() = new ShipInst(t, c); }
    public void Flush() { for (int l = 0; l < 4; l++) { _b[l]?.Flush(); _g[l]?.Flush(); } _sh.Flush(); }
    public void Free() { for (int l = 0; l < 4; l++) { _b[l]?.Free(); _g[l]?.Free(); } _sh.Free(); foreach (var m in _m) RenderingServer.FreeRid(m); K.Release(); }
}
