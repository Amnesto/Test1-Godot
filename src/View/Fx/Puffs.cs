using System;
using System.Runtime.InteropServices;
using Era.Sim;
using Godot;

namespace Era.View;

// 一粒烟、尘、火交给显卡的 16 个数。出生以后不再改（Shade 除外），怎么动由着色器按时间算
[StructLayout(LayoutKind.Sequential)]
public struct Puff { public float X, Y, Z, T0, Vx, Vy, Vz, Life, S0, S1, Rot, Kind, A, Seed, Shade, Tint; }

// 全部烟尘粒子。分两圈：活得久的（烟、尘）和短命的（土块、火苗、火星），互不挤占；画之前按远近排好
public sealed class Puffs
{
    public const int White = 0, Clod = 1, Wet = 2, Dust = 3, Grey = 4, Yellow = 5, Water = 6, Flame = 7, Earth = 8, Black = 9, Blood = 10, Spark = 11, Ball = 12, Ember = 13, Chip = 14;
    public readonly int NL, NS; public int Drawn, Alive, AliveL; public float Load; public Vector3 Wind;
    readonly Puff[] _p; readonly Puff[] _out; int _hl, _hs, _nl, _ns; readonly ushort[] _key; readonly int[] _idx; const int NB = 4096; readonly int[] _cnt = new int[NB + 1]; readonly float[] _drag = new float[2048], _drift = new float[2048];
    Rid _mesh, _mm, _ins, _rd, _mat; Shader _sh; ImageTexture _sa, _sb, _sd; RenderingDevice _dev; bool _vis; Rnd _r = new(77); int _tick;
    // 太阳方向上的遮挡：记每格的光学厚度。陆战是 4 米格子、3.5 米一层，正好盖住战场；海上战场大，用 Grid 换大格子、跟着镜头走
    const int GW = 330, GL = 9; float GO = -660, GP = -660, GS = 4, GH = 3.5f, _far = 100; bool _roam; public Aabb Box = new(-3000, -500, -3000, 6000, 3000, 6000);
    // cell 格子多大（米），floor 一层多高；reach 最远要排好先后的距离；box 粒子可能出现的范围。在 Load3D 以前叫
    public void Grid(float cell, float floor, float reach, Aabb box) { GS = cell; GH = floor; _far = NB / MathF.Sqrt(reach); Box = box; _roam = true; } readonly float[] _den = new float[GW * GW * GL]; readonly int[] _use = new int[24000]; int _nu; readonly float[] _gy = new float[GW * GW];

    public Puffs(int smoke) { NL = Math.Max(4000, smoke * 3 / 2); NS = Math.Max(3000, smoke * 3 / 4); _p = new Puff[NL + NS]; _out = new Puff[NL + NS]; _key = new ushort[NL + NS]; _idx = new int[NL + NS]; for (int i = 0; i < _p.Length; i++) _p[i].T0 = -1e6f; for (int i = 0; i < 2048; i++) { float a = i / 32f; _drag[i] = (1 - MathF.Exp(-a * 1.6f)) / 1.6f; _drift[i] = a - (1 - MathF.Exp(-a * .8f)) / .8f; _rise[i] = 6 * (1 - MathF.Exp(-a / 12)); } }
    readonly float[] _rise = new float[2048]; static float Up(float vy) => Math.Clamp(vy - 1, 0, 3.5f);      // 灰烟黑烟是热的，出来以后还一直往上走（着色器里同一个式子）

    public void Prepare(LandData L) { for (int j = 0; j < GW; j++) for (int i = 0; i < GW; i++) _gy[j * GW + i] = L.Bare(GO + (i + .5f) * GS, GO + (j + .5f) * GS); }

    public void Load3D(Rid scenario, FxEnv env)
    {
        _dev = RenderingServer.GetRenderingDevice(); _sa = Assets.Tex("tex/smoke_a.webp"); _sb = Assets.Tex("tex/smoke_b.webp"); _sd = Assets.Tex("tex/smoke_d.webp"); _sh = Assets.Gd("fx_puff"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, 20);
        RenderingServer.MaterialSetParam(_mat, "sa", _sa.GetRid()); RenderingServer.MaterialSetParam(_mat, "sb", _sb.GetRid()); RenderingServer.MaterialSetParam(_mat, "sd", _sd.GetRid()); RenderingServer.MaterialSetParam(_mat, "dst", env.Dst); RenderingServer.MaterialSetParam(_mat, "soi", env.Soi);
        _mesh = FxMesh.Quad(1); _mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm, _mesh); RenderingServer.MultimeshAllocateData(_mm, _p.Length, RenderingServer.MultimeshTransformFormat.Transform3D, false, true); _rd = RenderingServer.MultimeshGetBufferRdRid(_mm);
        _ins = RenderingServer.InstanceCreate2(_mm, scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_ins, _mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(_ins, Box); RenderingServer.InstanceSetVisible(_ins, false);
    }
    public Rid Mat => _mat;

    // 起点、初速、寿命、起始大小、最终大小、种类、浓度、出生时刻（可以在将来）
    public void Add(float x, float y, float z, float vx, float vy, float vz, float life, float s0, float s1, int kind, float a, float t, int tint = 0)
    {
        int i; if (life >= 4.5f) { i = _hl; _hl = (_hl + 1) % NL; if (_nl < NL) _nl++; } else { i = NL + _hs; _hs = (_hs + 1) % NS; if (_ns < NS) _ns++; }
        ref var p = ref _p[i]; p.X = x; p.Y = y; p.Z = z; p.T0 = t; p.Vx = vx; p.Vy = vy; p.Vz = vz; p.Life = life; p.S0 = s0; p.S1 = s1; p.Rot = _r.F() * 6.283f; p.Kind = kind; p.A = a; p.Seed = _r.F(); p.Shade = 0; p.Tint = tint;
    }
    public void Add(Vector3 p, Vector3 v, float life, float s0, float s1, int kind, float a, float t, int tint = 0) => Add(p.X, p.Y, p.Z, v.X, v.Y, v.Z, life, s0, s1, kind, a, t, tint);

    int Cell(float x, float y, float z) { int i = (int)((x - GO) / GS), j = (int)((z - GP) / GS); if ((uint)i >= GW || (uint)j >= GW) return -1; int c = j * GW + i, l = (int)((y - _gy[c]) / GH); return l < 0 ? c : l >= GL ? -1 : l * GW * GW + c; }

    public void Frame(IScene s, FxEnv env, float t)
    {
        _tick++; bool shade = _tick % 6 == 0; if (shade) { for (int i = 0; i < _nu; i++) _den[_use[i]] = 0; _nu = 0; if (_roam) { GO = MathF.Floor(s.Eye.X / GS) * GS - GW * GS / 2; GP = MathF.Floor(s.Eye.Z / GS) * GS - GW * GS / 2; } } var cam = s.Eye; float wx = env.Wind.X, wy = env.Wind.Y, wz = env.Wind.Z; Array.Clear(_cnt); int n = 0, alive = 0, al = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            int o = pass == 0 ? 0 : NL, m = pass == 0 ? _nl : _ns;
            for (int i = o; i < o + m; i++)
            {
                ref var p = ref _p[i]; float a = t - p.T0; if (a < 0 || a >= p.Life) continue; alive++; if (pass == 0) al++; int q = Math.Min(2047, (int)(a * 32)); float e = _drag[q], x, y, z, k = a / p.Life; int kd = (int)p.Kind; bool sm = kd is 0 or 3 or 4 or 5 or 9;
                if (sm) { float w = _drift[q] * (.75f + .5f * p.Seed); x = p.X + p.Vx * e + wx * w; y = p.Y + p.Vy * e + wy * w; z = p.Z + p.Vz * e + wz * w; if (kd is 4 or 9) y += Up(p.Vy) * _rise[q]; } else if (kd is Clod or Water or Blood or Chip or Wet) { x = p.X + p.Vx * a; y = p.Y + p.Vy * a - 4.9f * a * a; z = p.Z + p.Vz * a; } else { x = p.X + p.Vx * e + wx * a * .4f; y = p.Y + p.Vy * e; z = p.Z + p.Vz * e + wz * a * .4f; }
                if (shade && sm && k > .02f) { float sz = p.S1 * (1 + k * .55f), d = p.A * (1 - k) * sz * sz * .16f; int c = Cell(x, y, z); if (c >= 0) { if (_den[c] == 0 && _nu < _use.Length) _use[_nu++] = c; _den[c] += d; } }
                float r = MathF.Max(p.S0, p.S1) * 1.6f + 2; if (!s.Sees(new Vector3(x, y, z), r)) continue;
                float dx = x - cam.X, dy = y - cam.Y, dz = z - cam.Z; int b = NB - 1 - Math.Min(NB - 1, (int)(MathF.Sqrt(MathF.Sqrt(dx * dx + dy * dy + dz * dz)) * _far)); _key[n] = (ushort)b; _idx[n++] = i; _cnt[b + 1]++;
            }
        }
        Alive = alive; AliveL = al; Load = (float)al / NL; Drawn = n; if (shade) Shade(env, t);
        if (n == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(_ins, false); } return; }
        for (int b = 0; b < NB; b++) _cnt[b + 1] += _cnt[b]; for (int i = 0; i < n; i++) _out[_cnt[_key[i]]++] = _p[_idx[i]];
        _dev.BufferUpdate(_rd, 0, (uint)(n * 64), MemoryMarshal.AsBytes(_out.AsSpan(0, n))); RenderingServer.MultimeshSetVisibleInstances(_mm, n); if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(_ins, true); }
    }

    // 每粒往太阳方向走几格，累加挡在前面的烟；一排人打出来的烟墙背光面会暗下去
    void Shade(FxEnv env, float t)
    {
        var s = env.Sun; float hx = s.X * GS, hy = s.Y * GS, hz = s.Z * GS;
        for (int i = 0; i < _nl; i++)
        {
            ref var p = ref _p[i]; float a = t - p.T0; if (a < 0 || a >= p.Life) continue; int q = Math.Min(2047, (int)(a * 32)); float e = _drag[q], w = _drift[q] * (.75f + .5f * p.Seed), x = p.X + p.Vx * e + env.Wind.X * w, y = p.Y + p.Vy * e + env.Wind.Y * w + ((int)p.Kind is 4 or 9 ? Up(p.Vy) * _rise[q] : 0), z = p.Z + p.Vz * e + env.Wind.Z * w, tau = 0;
            for (int k = 1; k <= 6; k++) { int c = Cell(x + hx * k, y + hy * k, z + hz * k); if (c < 0) { if (y + hy * k > _gy[0] + 400) break; continue; } tau += _den[c]; }
            float v = 1 - MathF.Exp(-tau * .55f); p.Shade += (v * .92f - p.Shade) * (a < .3f ? 1 : .35f);
        }
    }
    public void Clear() { _nl = _ns = _hl = _hs = 0; }
    public void Free() { RenderingServer.FreeRid(_ins); RenderingServer.FreeRid(_mm); RenderingServer.FreeRid(_mesh); RenderingServer.FreeRid(_mat); _sa.Dispose(); _sb.Dispose(); _sd.Dispose(); }
}

// 特效用的几种小网格
public static class FxMesh
{
    public static Rid Make(Vector3[] v, int[] i, Vector2[] uv = null, Vector3[] n = null, Color[] c = null)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Index] = i; if (uv != null) a[(int)Mesh.ArrayType.TexUV] = uv; if (n != null) a[(int)Mesh.ArrayType.Normal] = n; if (c != null) a[(int)Mesh.ArrayType.Color] = c; var m = RenderingServer.MeshCreate(); Era.View.Assets.UploadTriangles(m, a); return m;
    }
    // 边长 2h 的方片
    public static Rid Quad(float h) => Make([new(-h, -h, 0), new(h, -h, 0), new(h, h, 0), new(-h, h, 0)], [0, 2, 1, 0, 3, 2]);
}

// 一批自己定义格式的实例：3×4 矩阵位置 12 个数 + custom 4 个数，共 64 字节
public sealed class Row16<T> where T : unmanaged
{
    public readonly Rid Mm, Ins; public T[] D; public int N; int _cap; Rid _rd; bool _vis; readonly RenderingDevice _dev;
    public Row16(Rid mesh, Rid mat, Rid scenario, int start = 64, Aabb? box = null)
    {
        if (Marshal.SizeOf<T>() != 64) throw new Exception("实例要 64 字节"); D = new T[start]; _dev = RenderingServer.GetRenderingDevice(); Mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(Mm, mesh); Ins = RenderingServer.InstanceCreate2(Mm, scenario); if (mat.IsValid) RenderingServer.InstanceGeometrySetMaterialOverride(Ins, mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(Ins, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(Ins, box ?? new Aabb(-3000, -500, -3000, 6000, 3000, 6000)); RenderingServer.InstanceSetVisible(Ins, false);
    }
    public ref T Add() { if (N == D.Length) Array.Resize(ref D, D.Length * 2); return ref D[N++]; }
    public void Flush()
    {
        if (N == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(Ins, false); } return; }
        if (N > _cap) { _cap = D.Length; RenderingServer.MultimeshAllocateData(Mm, _cap, RenderingServer.MultimeshTransformFormat.Transform3D, false, true); _rd = RenderingServer.MultimeshGetBufferRdRid(Mm); }
        _dev.BufferUpdate(_rd, 0, (uint)(N * 64), MemoryMarshal.AsBytes(D.AsSpan(0, N))); RenderingServer.MultimeshSetVisibleInstances(Mm, N); if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(Ins, true); }
    }
    public void Free() { RenderingServer.FreeRid(Ins); RenderingServer.FreeRid(Mm); }
}
