using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace Era.View;

// 实例：矩阵、COLOR、INSTANCE_CUSTOM，共 80 字节
[StructLayout(LayoutKind.Sequential)]
public struct RInst { public M34 M; public float C0, C1, C2, C3, X, Y, Z, W; }

// 一种网格的一批实例，只在主线程填
public sealed class RBatch
{
    readonly Rid _mm, _in; RInst[] _d = new RInst[8]; public int N; int _cap; Rid _rd; readonly RenderingDevice _dev = RenderingServer.GetRenderingDevice(); bool _vis; readonly float _r; float _pad;
    public RBatch(Rid mesh, Rid mat, Rid sc, bool shadow, float r)
    {
        _r = r; _mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm, mesh); _in = RenderingServer.InstanceCreate2(_mm, sc); if (mat.IsValid) RenderingServer.InstanceGeometrySetMaterialOverride(_in, mat);
        RenderingServer.InstanceGeometrySetCastShadowsSetting(_in, shadow ? RenderingServer.ShadowCastingSetting.ShadowsOnly : RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(_in, false);
    }
    public ref RInst Add(float pad = 0) { _pad = MathF.Max(_pad, pad); if (N == _d.Length) Array.Resize(ref _d, N * 2); return ref _d[N++]; }
    public void Flush()
    {
        if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(_in, false); } return; }
        if (N > _cap) { _cap = Math.Max(8, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)N)); RenderingServer.MultimeshAllocateData(_mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); _rd = RenderingServer.MultimeshGetBufferRdRid(_mm); }
        var lo = Vector3.One * 1e9f; var hi = -lo; for (int i = 0; i < N; i++) { var o = _d[i].M.O; lo = lo.Min(o); hi = hi.Max(o); }
        // 炮塔与车体共用一个网格，着地后可能相距数米；包围盒需覆盖顶点着色器挪出的部分。
        float r = _r + _pad; _pad = 0;
        RenderingServer.InstanceSetCustomAabb(_in, new Aabb(lo - Vector3.One * r, hi - lo + Vector3.One * (2 * r))); _dev.BufferUpdate(_rd, 0, (uint)(N * 80), MemoryMarshal.AsBytes(_d.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(_mm, N); if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(_in, true); }
    }
    public void Free() { RenderingServer.FreeRid(_in); RenderingServer.FreeRid(_mm); }
}

// 所有机器的骨头矩阵：一张 1536 宽的浮点贴图，每行 512 根，每根三个像素
public sealed class BonePool
{
    const int Row = 512; M34[] _d = new M34[Row * 4]; public int N = 2; Rid _rd, _tex; int _rows; readonly RenderingDevice _dev = RenderingServer.GetRenderingDevice();
    public BonePool() { _d[0] = M34.Id; Room(1); }
    void Room(int rows)
    {
        if (rows <= _rows) return; var old = (_tex, _rd); _rows = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(4, rows)); if (_d.Length < _rows * Row) Array.Resize(ref _d, _rows * Row);
        using var f = new RDTextureFormat { Width = Row * 3, Height = (uint)_rows, Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit }; using var v = new RDTextureView(); _rd = _dev.TextureCreate(f, v); _tex = RenderingServer.TextureRdCreate(_rd); RigLib.SetBones(_tex); if (old._tex.IsValid) { RenderingServer.FreeRid(old._tex); _dev.FreeRid(old._rd); }
    }
    public void Begin(float wet, float snow) { RigLib.SetBones(_tex); N = 2; _d[1] = new M34 { Xx = wet, Yx = snow }; }
    public int Take(int n) { int o = N; N += n; if (N > _d.Length) Array.Resize(ref _d, Math.Max(N, _d.Length * 2)); return o; }
    public Span<M34> At(int o, int n) => _d.AsSpan(o, n);
    public void Flush() { Room((N + Row - 1) / Row); if (_d.Length < _rows * Row) Array.Resize(ref _d, _rows * Row); _dev.TextureUpdate(_rd, 0, MemoryMarshal.AsBytes(_d.AsSpan(0, _rows * Row))); }
    public void Free() { RigLib.DropBones(_tex); if (_tex.IsValid) RenderingServer.FreeRid(_tex); if (_rd.IsValid) _dev.FreeRid(_rd); }
}

// 一种模型的五档网格和三档影子
public sealed class RigView
{
    public readonly RigModel M; readonly RBatch[] _v = new RBatch[RigModel.NL], _g = new RBatch[RigModel.NL], _s = new RBatch[RigModel.NL]; public int Used;
    public RigView(RigModel m, Rid sc)
    {
        M = m; for (int l = 0; l < RigModel.NL; l++) { if (m.Mesh[l].IsValid) { _v[l] = new RBatch(m.Mesh[l], l < 3 ? m.MatNear : m.MatFar, sc, false, m.R); if (l >= 1) _s[l] = new RBatch(m.Mesh[l], m.MatFar, sc, true, m.R); } if (m.Blend[l].IsValid) _g[l] = new RBatch(m.Blend[l], m.MatBlend, sc, false, m.R); }
    }
    // l 看得见的档，−1 不画；s 影子用哪档，−1 没有影子
    public void Add(int l, int s, in RInst q, float pad = 0) { if (l >= 0) { if (_v[l] != null) _v[l].Add(pad) = q; if (_g[l] != null) _g[l].Add(pad) = q; } if (s > 0 && _s[s] != null) _s[s].Add(pad) = q; Used++; }
    public void Begin() { Used = 0; for (int l = 0; l < RigModel.NL; l++) { if (_v[l] != null) _v[l].N = 0; if (_g[l] != null) _g[l].N = 0; if (_s[l] != null) _s[l].N = 0; } }
    public void Flush() { for (int l = 0; l < RigModel.NL; l++) { _v[l]?.Flush(); _g[l]?.Flush(); _s[l]?.Flush(); } }
    public long Tris() { long t = 0; for (int l = 0; l < RigModel.NL; l++) if (_v[l] != null) t += (long)_v[l].N * M.Tris[l]; return t; }
    public string Lods() { var s = ""; for (int l = 0; l < RigModel.NL; l++) s += (_v[l]?.N ?? 0) + (l < RigModel.NL - 1 ? "/" : ""); return s; }
    public void Free() { for (int l = 0; l < RigModel.NL; l++) { _v[l]?.Free(); _g[l]?.Free(); _s[l]?.Free(); } }
}
