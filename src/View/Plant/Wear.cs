using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Era.Sim;
using Godot;

namespace Era.View;

// 地上的草被踩倒、压倒、炸没、烧掉。图在显存里（格式见 grass_sow），这里只每帧发一串“从哪到哪、多宽、多重”
sealed class Wear
{
    [StructLayout(LayoutKind.Sequential)] struct St { public float X0, Z0, X1, Z1, R, Tread, Gone, Burn; }
    struct Blaze { public float X, Z, R, T0, Last; }
    int DN; const int Max = 2048; public Rid Buf; Rid _q, _sh, _pp, _set; byte[] _init; readonly St[] _st = new St[Max]; int _n, _frame; readonly Queue<St> _more = new(); float[] _mx, _mz; byte[] _dead; readonly List<Blaze> _fire = []; readonly Dictionary<int, (float X, float Z)> _was = []; uint _rnd = 9781;

    // 开战前就有的壕沟、弹坑：里面没草，边上按实际高低长
    public void Prepare(Stage s)
    {
        DN = s.Land.Detail; _init = new byte[DN * DN * 4]; var D = s.Ground.Det; if (D == null) return; Parallel.For(0, DN, j => { var o = MemoryMarshal.Cast<byte, uint>(_init.AsSpan(j * DN * 4, DN * 4)); for (int i = 0; i < DN; i++) { int k = j * DN + i, v = D[k]; if (v == 0) continue; uint gone = v < -14 || v > 26 ? 255u : v < -7 || v > 14 ? 15u : 0; o[i] = gone << 8 | (uint)(sbyte)Math.Clamp(v / 2, -127, 127) << 24; } });
    }
    public void Load()
    {
        var D = Gpu.D; Buf = D.StorageBufferCreate((uint)(DN * DN * 4), _init); _init = null; _q = D.StorageBufferCreate(Max * 32); _sh = Gpu.Compute("grass_sow.gdshaderinc", "#define STAMP\n#define DN " + DN + "\n"); _pp = D.ComputePipelineCreate(_sh); _set = D.UniformSetCreate([Gpu.U(0, RenderingDevice.UniformType.StorageBuffer, Buf), Gpu.U(1, RenderingDevice.UniformType.StorageBuffer, _q)], _sh, 0);
    }
    // 换画质：把旧的那张图拷过来
    public bool From(Wear o) { if (!o.Buf.IsValid) return false; Gpu.D.BufferCopy(o.Buf, Buf, 0, 0, (uint)(DN * DN * 4)); _fire.AddRange(o._fire); return true; }
    float Rnd() { _rnd ^= _rnd << 13; _rnd ^= _rnd >> 17; _rnd ^= _rnd << 5; return (_rnd & 0xffff) / 65536f; }
    public void Add(float x0, float z0, float x1, float z1, float r, float tread, float gone = 0, float burn = 0) { var q = new St { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, R = r, Tread = tread, Gone = gone, Burn = burn }; if (_n < Max) _st[_n++] = q; else if (_more.Count < 20000) _more.Enqueue(q); }
    public void Crater(float x, float z, float r) { Add(x, z, x, z, r * 1.12f, 0, 1); Add(x, z, x, z, r * 1.75f, .75f, .3f); }
    public void Boom(float x, float z, float kg) { float r = MathF.Min(14, 1.6f * MathF.Cbrt(MathF.Max(kg, .05f))); Add(x, z, x, z, r, .8f, 0, .25f); }
    public void Ignite(float x, float z, float r, float t) { for (int i = _fire.Count - 1, n = 0; i >= 0 && n < 24; i--, n++) { var f = _fire[i]; if ((f.X - x) * (f.X - x) + (f.Z - z) * (f.Z - z) < r * r * .25f && f.R >= r * .8f) return; } /* 喷火器一秒好几下，烧在一处的不重复记 */ if (_fire.Count < 256) _fire.Add(new Blaze { X = x, Z = z, R = r, T0 = t, Last = -9 }); }

    public void Frame(Stage s)
    {
        _frame++; while (_more.Count > 0 && _n < Max) _st[_n++] = _more.Dequeue(); var b = s.B; int n = b.X.Length; if (_mx == null || _mx.Length != n) { _mx = new float[n]; _mz = new float[n]; _dead = new byte[n]; Array.Fill(_mx, float.NaN); }
        // 人马分十六批轮着看：走过半米才记一笔。一个人只踩歪一点，后面的人接着踩就全倒了
        const int G = 16; for (int i = _frame % G; i < n; i += G)
        {
            float x = b.X[i], z = b.Z[i]; if (MathF.Abs(x) > DN / 4 || MathF.Abs(z) > DN / 4 || float.IsNaN(x)) continue; bool ride = b.Mnt[i] != Mount.Foot; if (b.Alive[i] == 0) { if (_dead[i] == 0 && !float.IsNaN(_mx[i])) { _dead[i] = 1; var (sn, cs) = MathF.SinCos(b.Dir[i]); float k = ride ? 1.2f : .7f; Add(x - sn * k, z - cs * k, x + sn * k, z + cs * k, ride ? .9f : .5f, .9f); } continue; } if (b.In[i] >= 0 || b.Mnt[i] == Mount.Riding) { _mx[i] = float.NaN; continue; }
            float ox = _mx[i], oz = _mz[i], dx = x - ox, dz = z - oz, d = dx * dx + dz * dz; if (d < .25f) continue; if (float.IsNaN(ox) || d > 400) { ox = x; oz = z; } _mx[i] = x; _mz[i] = z; Add(ox, oz, x, z, ride ? .62f : .40f, .42f + .58f * Rnd());
        }
        // 车辙两道
        for (int i = 0; i < b.Vehs.Count; i++) { var v = b.Vehs[i]; if (v.Dead) continue; Track(i, v.X, v.Z, v.Dir, 1.25f, .42f, 1, v.Un); } for (int i = _frame & 3; i < b.Guns.Count; i += 4) { var g = b.Guns[i]; if (g.Moving && !g.Off) Track(100000 + i, g.X, g.Z, g.Dir, .72f, .26f, .9f, g.Un); }
        // 草着了火，慢慢往外烧，下风头快
        for (int i = _fire.Count - 1; i >= 0; i--) { var f = _fire[i]; float t = s.T - f.T0; if (t - f.Last < .8f) continue; f.Last = t; _fire[i] = f; float k = MathF.Min(1, t / 40), r = f.R * (.25f + .75f * MathF.Sqrt(k)); Add(f.X, f.Z, f.X + s.Wind.X * .5f * f.R * k * .4f, f.Z + s.Wind.Z * .5f * f.R * k * .4f, r, .35f, 0, .5f + .5f * k); if (k >= 1) _fire.RemoveAt(i); }
        if (_n == 0) return; var D = Gpu.D; D.BufferUpdate(_q, 0, (uint)_n * 32, MemoryMarshal.AsBytes(_st.AsSpan(0, _n))); Span<int> pc = [_n, 0, 0, 0]; var l = D.ComputeListBegin(); D.ComputeListBindComputePipeline(l, _pp); D.ComputeListBindUniformSet(l, _set, 0); D.ComputeListSetPushConstant(l, MemoryMarshal.AsBytes(pc), 16); D.ComputeListDispatch(l, (uint)(_n + 31) / 32, 1, 1); D.ComputeListEnd(); _n = 0;
    }
    void Track(int id, float x, float z, float dir, float half, float r, float k, int un)
    {
        if (MathF.Abs(x) > DN / 4 || MathF.Abs(z) > DN / 4) return; if (!_was.TryGetValue(id, out var o) || MathF.Abs(o.X - x) + MathF.Abs(o.Z - z) > 30) { _was[id] = (x, z); return; } float dx = x - o.X, dz = z - o.Z; if (dx * dx + dz * dz < .3f) return; _was[id] = (x, z); var (sn, cs) = MathF.SinCos(dir); for (int q = -1; q <= 1; q += 2) Add(o.X + cs * half * q, o.Z - sn * half * q, x + cs * half * q, z - sn * half * q, r, k);
    }
    public void Free() { foreach (var r in (Rid[])[_set, _pp, _sh, _q, Buf]) if (r.IsValid) Gpu.D.FreeRid(r); _set = _pp = _sh = _q = Buf = default; }
}
