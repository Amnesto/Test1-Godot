using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Godot;

namespace Era.View;

// 一个实例要送给显卡的数：3×4 矩阵、上一动作那组、动作这组，共 80 字节。士兵和他手里的枪用同一份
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
    public void Place(in Transform3D t, float s) { var b = t.Basis; Xx = b.X.X * s; Yx = b.Y.X * s; Zx = b.Z.X * s; Ox = t.Origin.X; Xy = b.X.Y * s; Yy = b.Y.Y * s; Zy = b.Z.Y * s; Oy = t.Origin.Y; Xz = b.X.Z * s; Yz = b.Y.Z * s; Zz = b.Z.Z * s; Oz = t.Origin.Z; }

    // Spare 里装的个人记号：血 0..7、泥水 0..7、倒下没有、臂章颜色（0 没有，1..8 阵营）
    public static float Mark(int blood, int mud, bool dead, int band) => blood | mud << 3 | (dead ? 64 : 0) | band << 7;
}

// 一个兵种一档网格的一批实例。多个线程可以同时往里放
public sealed class Batch
{
    public readonly Rid Mm, Ins; public Inst[] D = new Inst[16]; public int N; int _cap; Rid _rd; readonly RenderingDevice _dev; bool _vis; Aabb _box;
    public float R; // 个头，算包围盒用

    public Batch(Rid mesh, Rid mat, Rid scenario, bool shadowOnly, float r, bool cast = false) // cast：看得见的同时也投影子
    {
        _dev = RenderingServer.GetRenderingDevice(); R = r; Mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(Mm, mesh); Ins = RenderingServer.InstanceCreate2(Mm, scenario);
        RenderingServer.InstanceGeometrySetMaterialOverride(Ins, mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(Ins, shadowOnly ? RenderingServer.ShadowCastingSetting.ShadowsOnly : cast ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetVisible(Ins, false);
    }
    public void Reserve(int n) { if (D.Length < n) Array.Resize(ref D, Math.Max(n, D.Length * 2)); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public ref Inst Add() => ref D[Interlocked.Increment(ref N) - 1];
    // 单线程用：不够就加长
    public ref Inst Grow() { if (N >= D.Length) Array.Resize(ref D, D.Length * 2); return ref D[N++]; }

    // 包围盒可以在后台线程算；Flush 只在主线程调用
    public void Bound()
    {
        if (N == 0) return; float x0 = 1e9f, y0 = 1e9f, z0 = 1e9f, x1 = -1e9f, y1 = -1e9f, z1 = -1e9f; for (int i = 0; i < N; i++) { ref var q = ref D[i]; x0 = MathF.Min(x0, q.Ox); x1 = MathF.Max(x1, q.Ox); y0 = MathF.Min(y0, q.Oy); y1 = MathF.Max(y1, q.Oy); z0 = MathF.Min(z0, q.Oz); z1 = MathF.Max(z1, q.Oz); }
        _box = new Aabb(x0 - R, y0 - 1, z0 - R, x1 - x0 + 2 * R, y1 - y0 + 1 + R, z1 - z0 + 2 * R);
    }
    public void Push()
    {
        if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(Ins, false); } return; }
        if (N > _cap) { _cap = Math.Max(16, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)N)); RenderingServer.MultimeshAllocateData(Mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, true, true); _rd = RenderingServer.MultimeshGetBufferRdRid(Mm); }
        RenderingServer.InstanceSetCustomAabb(Ins, _box); _dev.BufferUpdate(_rd, 0, (uint)(N * 80), MemoryMarshal.AsBytes(D.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(Mm, N);
        if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(Ins, true); }
    }
    public void Flush() { Bound(); Push(); }
    public void Show(bool v) { if (N > 0 && v != _vis) { _vis = v; RenderingServer.InstanceSetVisible(Ins, v); } }
    // 不动的批次换一档网格，数据不用重传
    public void Swap(Rid mesh, Rid mat, bool cast) { RenderingServer.MultimeshSetMesh(Mm, mesh); RenderingServer.InstanceGeometrySetMaterialOverride(Ins, mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(Ins, cast ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off); }
    public void Free() { RenderingServer.FreeRid(Ins); RenderingServer.FreeRid(Mm); }
}

// 一个兵种的全部批次。View 是看得见的六档；Shade 是只投影子的，按离镜头远近分四圈：
// 引擎按整批的包围盒决定画进哪一级影子图，不分圈的话每个人都要在四级里各画一遍
public sealed class KindView
{
    public const int Rings = 4; static readonly int[] RingTier = [3, 4, 5, 5];
    public readonly KindAsset A; public readonly Batch[] View = new Batch[6], Shade = new Batch[Rings]; readonly Rid _sc;
    public KindView(KindAsset a, Rid sc) { A = a; _sc = sc; for (int i = 1; i < 6; i++) if (a.Mesh[i].IsValid) View[i] = new Batch(a.Mesh[i], a.Mat(i), sc, false, a.R); for (int r = 0; r < Rings; r++) { int t = a.Pick(RingTier[r]); Shade[r] = new Batch(a.Mesh[t], a.Mat(t), sc, true, a.R); } }
    public void Reserve(int n) { for (int i = 1; i < 6; i++) View[i]?.Reserve(n); foreach (var s in Shade) s.Reserve(n); }
    public Batch At(int tier) => View[tier] ?? View[A.Pick(Math.Max(1, tier))];
    public int ShadeTris(int r) => A.Tris[A.Pick(RingTier[r])];

    // 最精细那档读好了就换上；很久没人走近就放掉
    public void Fine(double now)
    {
        if (A.FineState == 2) { A.Mesh[0] = A.FineMesh; A.Tris[0] = A.FineTris; View[0] = new Batch(A.Mesh[0], A.MatNear, _sc, false, A.R); View[0].Reserve(256); A.FineState = 3; }
        else if (A.FineState == 3 && View[0] == null) { View[0] = new Batch(A.Mesh[0], A.MatNear, _sc, false, A.R); View[0].Reserve(256); }
        else if (A.FineState == 3 && A.Refs <= 1 && now - A.FineUsed > 40) { View[0].Free(); View[0] = null; Assets.DropFine(A); }
    }
    public void Free() { for (int i = 0; i < 6; i++) { View[i]?.Free(); View[i] = null; } foreach (var s in Shade) s.Free(); }
}

// 一群士兵：TroopPart 用，界面里摆样子的小场景也能用
public sealed class Troops
{
    readonly Rid _sc; public readonly Dictionary<string, KindView> K = []; readonly List<KindView> _l = []; public IReadOnlyList<KindView> All => _l;
    public Troops(Rid scenario) { _sc = scenario; }
    public KindView Add(KindAsset a) { if (!K.TryGetValue(a.Key, out var v)) { K[a.Key] = v = new KindView(a, _sc); _l.Add(v); a.Refs++; } return v; }
    public void Begin() { double t = Time.GetTicksMsec() * .001; foreach (var v in _l) { v.Fine(t); for (int i = 0; i < 6; i++) if (v.View[i] != null) v.View[i].N = 0; foreach (var s in v.Shade) s.N = 0; } }
    public void Flush() { foreach (var v in _l) { for (int i = 0; i < 6; i++) v.View[i]?.Flush(); foreach (var s in v.Shade) s.Flush(); } }
    public (long tris, int n) Count() { long t = 0; int n = 0; foreach (var v in _l) for (int i = 0; i < 6; i++) if (v.View[i] != null) { t += (long)v.View[i].N * v.A.Tris[i]; n += v.View[i].N; } return (t, n); }
    public void Free() { foreach (var v in _l) { v.Free(); v.A.Refs--; } K.Clear(); _l.Clear(); }
}
