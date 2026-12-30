using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Godot;

namespace Era.View;

// 一个实例要送给显卡的数：3×4 矩阵、上一动作那组、动作这组，共 80 字节
[StructLayout(LayoutKind.Sequential)]
public struct Inst
{
    public float Xx, Yx, Zx, Ox, Xy, Yy, Zy, Oy, Xz, Yz, Zz, Oz; // 按行存
    public float Prev, PrevW, Cut, Spare; public float F0, F1, Mix, Tag;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Place(float x, float y, float z, float yaw, float s, float lean = 0)
    {
        var (sn, cs) = MathF.SinCos(yaw); Xx = cs * s; Yx = 0; Zx = sn * s; Ox = x; Xy = 0; Yy = s; Zy = lean * s; Oy = y; Xz = -sn * s; Yz = 0; Zz = cs * s; Oz = z;
    }
}

// 一个兵种一档网格的一批实例。多个线程可以同时往里放
public sealed class Batch
{
    public readonly Rid Mm, Ins; public Inst[] D = new Inst[16]; public int N; int _cap; Rid _rd; readonly RenderingDevice _dev; bool _vis;
    public float R; // 个头，算包围盒用

    public Batch(Rid mesh, Rid mat, Rid scenario, bool shadowOnly, float r)
    {
        _dev = RenderingServer.GetRenderingDevice(); R = r; Mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(Mm, mesh); Ins = RenderingServer.InstanceCreate2(Mm, scenario);
        RenderingServer.InstanceGeometrySetMaterialOverride(Ins, mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(Ins, shadowOnly ? RenderingServer.ShadowCastingSetting.ShadowsOnly : RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(Ins, false);
    }
    public void Reserve(int n) { if (D.Length < n) Array.Resize(ref D, Math.Max(n, D.Length * 2)); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public ref Inst Add() => ref D[Interlocked.Increment(ref N) - 1];

    public void Flush()
    {
        if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(Ins, false); } return; }
        if (N > _cap) { _cap = Math.Max(16, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)N)); RenderingServer.MultimeshAllocateData(Mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); _rd = RenderingServer.MultimeshGetBufferRdRid(Mm); }
        float x0 = 1e9f, y0 = 1e9f, z0 = 1e9f, x1 = -1e9f, y1 = -1e9f, z1 = -1e9f; for (int i = 0; i < N; i++) { ref var q = ref D[i]; x0 = MathF.Min(x0, q.Ox); x1 = MathF.Max(x1, q.Ox); y0 = MathF.Min(y0, q.Oy); y1 = MathF.Max(y1, q.Oy); z0 = MathF.Min(z0, q.Oz); z1 = MathF.Max(z1, q.Oz); }
        RenderingServer.InstanceSetCustomAabb(Ins, new Aabb(x0 - R, y0 - 1, z0 - R, x1 - x0 + 2 * R, y1 - y0 + 1 + R, z1 - z0 + 2 * R));
        _dev.BufferUpdate(_rd, 0, (uint)(N * 80), MemoryMarshal.AsBytes(D.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(Mm, N);
        if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(Ins, true); }
    }
    public void Free() { RenderingServer.FreeRid(Ins); RenderingServer.FreeRid(Mm); }
}

public sealed class KindView
{
    public readonly KindAsset A; public readonly Batch[] View = new Batch[6], Shade = new Batch[6];
    public KindView(KindAsset a, Rid sc)
    {
        A = a; float r = a.U.Big ? 6 : a.U.Cav ? 3.5f : 2.5f; for (int i = 0; i < 6; i++) if (a.Mesh[i].IsValid) { View[i] = new Batch(a.Mesh[i], i <= 3 ? a.MatNear : i == 4 ? a.MatMid : a.MatFar, sc, false, r); if (i >= 2) Shade[i] = new Batch(a.Mesh[i], i <= 3 ? a.MatNear : i == 4 ? a.MatMid : a.MatFar, sc, true, r); }
    }
}

public sealed class Troops
{
    readonly Rid _sc; public readonly Dictionary<string, KindView> K = [];
    public Troops(Rid scenario) { _sc = scenario; }
    public KindView Add(KindAsset a) { if (!K.TryGetValue(a.U.K, out var v)) K[a.U.K] = v = new KindView(a, _sc); return v; }
    public void Begin() { foreach (var v in K.Values) for (int i = 0; i < 6; i++) { if (v.View[i] != null) v.View[i].N = 0; if (v.Shade[i] != null) v.Shade[i].N = 0; } }
    public void Flush() { foreach (var v in K.Values) for (int i = 0; i < 6; i++) { v.View[i]?.Flush(); v.Shade[i]?.Flush(); } }
    public (long tris, int n) Count() { long t = 0; int n = 0; foreach (var v in K.Values) for (int i = 0; i < 6; i++) if (v.View[i] != null) { t += (long)v.View[i].N * v.A.Tris[i]; n += v.View[i].N; } return (t, n); }
    public void Free() { foreach (var v in K.Values) for (int i = 0; i < 6; i++) { v.View[i]?.Free(); v.Shade[i]?.Free(); } K.Clear(); }
}
