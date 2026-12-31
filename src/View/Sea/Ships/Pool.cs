using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Era.Sim.Sea;
using Godot;

namespace Era.View.Sea;

// 船的活动部分：一张 1024 宽的浮点图，每条要画的船占连续的一段（次序见 shaders/sea_ship_pool.gdshaderinc）。每帧从头填一遍，只填要画的船
public sealed class ShipPool
{
    const int W = 1024; Vector4[] _d = new Vector4[W * 8]; public int N; int _rows; Rid _rd, _tex; readonly RenderingDevice _dev = RenderingServer.GetRenderingDevice(); readonly List<Rid> _mats = [];
    public ShipPool() => Room(8);
    // 用到这张图的材质都要来登记，图换大了一起换
    public void Use(Rid mat) { _mats.Add(mat); RenderingServer.MaterialSetParam(mat, "pool", _tex); }
    public void Drop(Rid mat) => _mats.Remove(mat);
    void Room(int rows)
    {
        if (rows <= _rows) return; var old = (_tex, _rd); _rows = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)rows); if (_d.Length < _rows * W) Array.Resize(ref _d, _rows * W);
        using var f = new RDTextureFormat { Width = W, Height = (uint)_rows, Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat, UsageBits = RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit }; using var v = new RDTextureView(); _rd = _dev.TextureCreate(f, v); _tex = RenderingServer.TextureRdCreate(_rd); foreach (var m in _mats) RenderingServer.MaterialSetParam(m, "pool", _tex); if (old._tex.IsValid) { RenderingServer.FreeRid(old._tex); _dev.FreeRid(old._rd); }
    }
    public void Begin() => N = 0;
    public int Take(int n) { int o = N; N += n; if (N > _d.Length) Array.Resize(ref _d, Math.Max((N + W - 1) / W * W, _d.Length * 2)); return o; }
    public Span<Vector4> At(int o, int n) => _d.AsSpan(o, n);
    public void Flush() { if (N == 0) return; Room((N + W - 1) / W); if (_d.Length < _rows * W) Array.Resize(ref _d, _rows * W); _dev.TextureUpdate(_rd, 0, MemoryMarshal.AsBytes(_d.AsSpan(0, _rows * W))); }
    public void Free() { if (_tex.IsValid) RenderingServer.FreeRid(_tex); if (_rd.IsValid) _dev.FreeRid(_rd); _tex = _rd = default; }
}

// 一个实例：3×4 矩阵（按行）加 INSTANCE_CUSTOM
[StructLayout(LayoutKind.Sequential)] public struct ShipInst
{
    public Vector4 A, B, C, K;
    public ShipInst(in Transform3D t, Vector4 k) { var b = t.Basis; A = new(b.X.X, b.Y.X, b.Z.X, t.Origin.X); B = new(b.X.Y, b.Y.Y, b.Z.Y, t.Origin.Y); C = new(b.X.Z, b.Y.Z, b.Z.Z, t.Origin.Z); K = k; }
}
