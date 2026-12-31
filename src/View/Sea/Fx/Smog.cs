using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Era.Sim;
using Godot;

namespace Era.View.Sea;

// 海上全部半透明的东西：烟、水柱、水沫、火苗、火球、火星。一趟画完，画之前按远近排好，所以烟在水柱前头还是后头不会错。
// 粒子出生以后不再改，怎么动由 shaders/sea_smoke.gdshader 按时间算；这里照同一个式子估出位置，只用来排序、剔除、算烟挡太阳。
// 三圈各用各的：活得久的、短命的（都按画面时间），还有按战场时间走的（烟囱烟、大火的烟，种类加 64）——船在 10 倍速下快 10 倍，它们也得快 10 倍，不然烟带断成一截一截
public sealed class Smog
{
    public const int White = 0, Wood = 3, Grey = 4, Brown = 5, Water = 6, Flame = 7, Black = 9, Spark = 11, Ball = 12, Ember = 13, Chip = 14, Jet = 15, Still = 16, Mist = 17, Sea = 64;
    struct Ring { public Puff[] P; public int H, N; public ref Puff Next() { ref var p = ref P[H]; H = (H + 1) % P.Length; if (N < P.Length) N++; return ref p; } }
    Ring _long, _short, _slow; Puff[] _now = new Puff[7000]; int _nn; Puff[] _out; ushort[] _key; int[] _idx; const int NB = 4096; readonly int[] _cnt = new int[NB + 1]; public int Drawn, Alive, Born;
    Rid _mesh, _mm, _ins, _rd, _mat; Shader _sh; ImageTexture _sa, _sb, _sd; RenderingDevice _dev; bool _vis; Rnd _r = new(77); float _wx, _wy, _wz, _t, _bt; public Vector3 Wind;
    static readonly float[] Ex = Table(); static float[] Table() { var a = new float[1025]; for (int i = 0; i < a.Length; i++) a[i] = 1 - MathF.Exp(-i / 64f); return a; } static float Soak(float x) => Ex[Math.Min(1024, (int)(x * 64))];     // 1 − e^−x

    public Smog(int smoke) { _long.P = new Puff[Math.Max(3000, smoke)]; _short.P = new Puff[Math.Max(2000, smoke / 2)]; _slow.P = new Puff[Math.Max(3000, smoke)]; int n = _long.P.Length + _short.P.Length + _slow.P.Length + 7000; _out = new Puff[n]; _key = new ushort[n]; _idx = new int[n]; }
    // 换画质：把上一份还活着的接过来，烟不会忽然没了
    public void Take(Smog o) { Copy(ref _long, o._long); Copy(ref _short, o._short); Copy(ref _slow, o._slow); static void Copy(ref Ring a, in Ring b) { int n = Math.Min(a.P.Length, b.N); for (int i = 0; i < n; i++) a.Next() = b.P[(b.H - n + i + b.P.Length * 2) % b.P.Length]; } }

    public Rid Mat => _mat;
    public void Load(Rid scenario, Aabb box)
    {
        _dev = RenderingServer.GetRenderingDevice(); _sa = Assets.Tex("tex/smoke_a.webp"); _sb = Assets.Tex("tex/smoke_b.webp"); _sd = Assets.Tex("tex/smoke_d.webp"); _sh = Assets.Gd("sea_smoke"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, 20);
        RenderingServer.MaterialSetParam(_mat, "sa", _sa.GetRid()); RenderingServer.MaterialSetParam(_mat, "sb", _sb.GetRid()); RenderingServer.MaterialSetParam(_mat, "sd", _sd.GetRid());
        _mesh = FxMesh.Quad(1); _mm = RenderingServer.MultimeshCreate(); RenderingServer.MultimeshSetMesh(_mm, _mesh); RenderingServer.MultimeshAllocateData(_mm, _out.Length, RenderingServer.MultimeshTransformFormat.Transform3D, false, true); _rd = RenderingServer.MultimeshGetBufferRdRid(_mm);
        _ins = RenderingServer.InstanceCreate2(_mm, scenario); RenderingServer.InstanceGeometrySetMaterialOverride(_ins, _mat); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins, RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(_ins, box); RenderingServer.InstanceSetVisible(_ins, false);
    }
    public void Free() { Rd.FreeRs(ref _ins); Rd.FreeRs(ref _mm); Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); _sa?.Dispose(); _sb?.Dispose(); _sd?.Dispose(); }

    // 起点、初速、寿命、起始大小、最终大小（半径，米）、种类、浓度、出生时刻（可以在将来；种类加了 Sea 就是战场时间）、颜色（0xRRGGBB 开过方的，0 用这一种自己的）
    public void Add(Vector3 p, Vector3 v, float life, float s0, float s1, int kind, float a, float t, int tint = 0)
    {
        Born++; ref var q = ref (kind >= Sea ? ref _slow.Next() : ref life >= 4.5f ? ref _long.Next() : ref _short.Next()); q = new Puff { X = p.X, Y = p.Y, Z = p.Z, T0 = t, Vx = v.X, Vy = v.Y, Vz = v.Z, Life = life, S0 = s0, S1 = s1, Rot = _r.F() * 6.283f, Kind = kind, A = a, Seed = _r.F(), Tint = tint };
    }
    // 检查用：离 c 不到 r 米的地方出生、现在还活着的有几粒
    public int Count(Vector3 c, float r) { int n = 0; foreach (var g in (Ring[])[_long, _short, _slow]) for (int i = 0; i < g.N; i++) { ref var p = ref g.P[i]; float a = (p.Kind >= Sea ? _bt : _t) - p.T0; if (a >= 0 && a < p.Life && new Vector3(p.X - c.X, 0, p.Z - c.Z).Length() < r) n++; } return n; }
    // 检查用：有没有算坏了的粒子（位置、速度、大小、寿命不是正常的数）
    public string Broken() { foreach (var g in (Ring[])[_long, _short, _slow]) for (int i = 0; i < g.N; i++) { ref var p = ref g.P[i]; if (!float.IsFinite(p.X + p.Y + p.Z + p.Vx + p.Vy + p.Vz + p.S0 + p.S1 + p.A + p.T0) || !(p.Life > 0) || p.S0 < 0 || p.S1 < 0 || p.S0 > 2000 || p.S1 > 2000) return $"坏粒子：种类 {p.Kind} 位置 {p.X},{p.Y},{p.Z} 初速 {p.Vx},{p.Vy},{p.Vz} 大小 {p.S0}→{p.S1} 寿命 {p.Life} 浓度 {p.A}"; } return null; }
    // 一根水柱：顶高 H、半宽 W，up 秒冲到顶，dark 被炸药染黑几成，lean 顶上歪出去几米
    public void Spout(Vector3 p, float H, float W, float up, float t, float dark = 0, int tint = 0, Vector2 lean = default, float a = 1)
    {
        Born++; ref var q = ref _long.Next(); q = new Puff { X = p.X, Y = p.Y, Z = p.Z, T0 = t, Vx = lean.X, Vy = H, Vz = lean.Y, Life = up * 2.5f, S0 = W, S1 = dark, Rot = up, Kind = Jet, A = a, Seed = _r.F(), Tint = tint };
    }
    // 只画这一帧的一团：位置、大小由叫的人每帧摆。edge 边上啃掉多少（0 实 .6 快散了）
    public void Now(Vector3 p, float s, float a, float edge, float rot, float seed, float shade, int tint) { if (_nn == _now.Length || a < .004f) return; _now[_nn++] = new Puff { X = p.X, Y = p.Y, Z = p.Z, S0 = s, S1 = edge, Life = 1, Rot = rot, Kind = Still, A = a, Seed = seed, Shade = shade, Tint = tint }; }

    // ---- 烟挡太阳：把烟摊进跟着镜头走的粗格子，每粒往太阳方向走几格 ---- 六帧轮一遍，不会隔几帧卡一下
    const int GW = 240, GL = 10; const float GS = 18, GH = 10; sealed class Grid { public float X, Z; public readonly float[] D = new float[GW * GW * GL]; public readonly int[] Use = new int[30000]; public int N; [MethodImpl(Warm.FAST)] public void Clear() { for (int i = 0; i < N; i++) D[Use[i]] = 0; N = 0; } public void Put(int c, float d) { if (D[c] == 0) { if (N == Use.Length) return; Use[N++] = c; } D[c] += d; } }
    Grid _a = new(), _b = new(); int _ph;
    static int Cell(Grid g, float x, float y, float z) { int i = (int)((x - g.X) / GS), j = (int)((z - g.Z) / GS), l = (int)(y / GH); return (uint)i >= GW || (uint)j >= GW || (uint)l >= GL ? -1 : (l * GW + j) * GW + i; }
    void Splat(float x, float y, float z, float s, float d)
    {
        d *= Math.Min(1, 2.6f * s * s / (GS * GS)); if (d < .003f) return; int c = Cell(_b, x, MathF.Max(0, y), z); if (c < 0) return; if (s < GS) { _b.Put(c, d); return; } _b.Put(c, d * .8f); for (int k = 0; k < 4; k++) { int q = Cell(_b, x + (k == 0 ? GS : k == 1 ? -GS : 0), MathF.Max(0, y), z + (k == 2 ? GS : k == 3 ? -GS : 0)); if (q >= 0) _b.Put(q, d * .5f); }
    }
    // 这一点被别处的烟挡掉几成太阳
    public float Dim(float x, float y, float z, in Vector3 sun) { float tau = 0; for (int k = 1; k <= 6; k++) { int c = Cell(_a, x + sun.X * GS * k, MathF.Max(0, y) + sun.Y * GS * k, z + sun.Z * GS * k); if (c >= 0) tau += _a.D[c]; } return .90f * (1 - MathF.Exp(-tau * .75f)); }

    // 和着色器里同一条式子
    void Where(in Puff p, int kd, float a, out float x, out float y, out float z, out float s)
    {
        float k = a / p.Life; bool sm = kd is White or Wood or Grey or Brown or Black or Mist; s = kd == Jet ? p.Vy : p.S0 + (p.S1 - p.S0) * Soak(k * 3.2f); if (kd == Jet) { x = p.X; y = p.Y + p.Vy * .4f; z = p.Z; return; }
        if (kd is Water or Chip) { x = p.X + p.Vx * a; y = p.Y + p.Vy * a - 4.9f * a * a; z = p.Z + p.Vz * a; return; }
        float dr = sm ? Math.Clamp(5 / p.S1, .35f, 1.6f) : 1.6f, e = Soak(a * dr) / dr; if (!sm) { x = p.X + p.Vx * e + _wx * a * .4f; y = p.Y + p.Vy * e; z = p.Z + p.Vz * e + _wz * a * .4f; return; }
        float w = (a - Soak(a * .8f) / .8f) * (.85f + .3f * p.Seed); x = p.X + p.Vx * e + _wx * w; y = p.Y + p.Vy * e + _wy * w; z = p.Z + p.Vz * e + _wz * w; if (kd is Grey or Black) y += Math.Clamp(p.Vy - 1, 0, 8) * 9 * Soak(a / 14); s *= 1 + k * .55f; y = MathF.Max(y + (s - p.S0) * .3f, s * .46f);
    }

    [MethodImpl(Warm.FAST)]
    public void Frame(SeaStage s, float t, float bt)
    {
        _t = t; _bt = bt; _wx = Wind.X; _wy = Wind.Y; _wz = Wind.Z; if (_ph == 0) { _b.Clear(); _b.X = MathF.Floor(s.Eye.X / GS) * GS - GW * GS / 2; _b.Z = MathF.Floor(s.Eye.Z / GS) * GS - GW * GS / 2; } Array.Clear(_cnt); int n = 0; Alive = 0; float pix = 620 * s.Fovk; var sun = s.Sun;
        Go(s, ref _long, 0, _t, ref n, pix, sun); Go(s, ref _short, 1 << 24, _t, ref n, pix, sun); Go(s, ref _slow, 2 << 24, _bt, ref n, pix, sun);
        for (int i = 0; i < _nn; i++) { ref var p = ref _now[i]; if (i % 6 == _ph) Splat(p.X, p.Y, p.Z, p.S0, p.A * .8f); if (n == _idx.Length || !s.Sees(new Vector3(p.X, p.Y, p.Z), p.S0 * 1.1f)) continue; Key(p.X, p.Y, p.Z, s.Eye, 3 << 24 | i, ref n); }
        if (++_ph == 6) { _ph = 0; (_a, _b) = (_b, _a); } _nn = 0; Drawn = n; if (n == 0) { if (_vis) { _vis = false; RenderingServer.InstanceSetVisible(_ins, false); } return; }
        for (int b = 0; b < NB; b++) _cnt[b + 1] += _cnt[b]; for (int i = 0; i < n; i++) { int q = _idx[i], j = q & 0xffffff; _out[_cnt[_key[i]]++] = (q >> 24) switch { 0 => _long.P[j], 1 => _short.P[j], 2 => _slow.P[j], _ => _now[j] }; }
        RenderingServer.MaterialSetParam(_mat, Sn.Wind, Wind); RenderingServer.MaterialSetParam(_mat, Sn.Btime, bt); _dev.BufferUpdate(_rd, 0, (uint)(n * 64), MemoryMarshal.AsBytes(_out.AsSpan(0, n))); RenderingServer.MultimeshSetVisibleInstances(_mm, n); if (!_vis) { _vis = true; RenderingServer.InstanceSetVisible(_ins, true); }
    }
    void Key(float x, float y, float z, in Vector3 e, int id, ref int n) { float dx = x - e.X, dy = y - e.Y, dz = z - e.Z; int b = NB - 1 - Math.Min(NB - 1, (int)(MathF.Sqrt(MathF.Sqrt(dx * dx + dy * dy + dz * dz)) * (NB / 200f))); _key[n] = (ushort)b; _idx[n++] = id; _cnt[b + 1]++; }
    [MethodImpl(Warm.FAST)]
    void Go(SeaStage s, ref Ring g, int tag, float t, ref int n, float pix, in Vector3 sun)
    {
        var P = g.P; int m = g.N, shade = (_ph + 3) % 6; for (int i = 0; i < m; i++)
        {
            ref var p = ref P[i]; float a = t - p.T0; if (a < 0 || a >= p.Life) continue; Alive++; int kd = (int)p.Kind & 63; Where(p, kd, a, out float x, out float y, out float z, out float r); bool sm = kd is White or Wood or Grey or Brown or Black or Mist;
            if (sm) { int q = i % 6; if (q == _ph) { float k = 1 - a / p.Life; Splat(x, y, z, r, p.A * k * (kd == Mist ? .3f : .9f)); } if (q == shade || a < .05f) { float v = Dim(x, y, z, sun); p.Shade += (v - p.Shade) * (a < .4f ? 1 : .35f); } }
            if (kd == Jet) r *= .8f; else r = MathF.Max(r, .3f) * 1.5f + (kd == Spark ? 1.5f : 0); if (!s.Sees(new Vector3(x, y, z), r)) continue; float dx = x - s.Eye.X, dy = y - s.Eye.Y, dz = z - s.Eye.Z, d2 = dx * dx + dy * dy + dz * dz; if (kd is not (Spark or Ember) && r * pix < .5f * MathF.Sqrt(d2)) continue; if (n == _idx.Length) return;
            int b = NB - 1 - Math.Min(NB - 1, (int)(MathF.Sqrt(MathF.Sqrt(d2)) * (NB / 200f))); _key[n] = (ushort)b; _idx[n++] = tag | i; _cnt[b + 1]++;
        }
    }
    public void Clear() { _long.N = _long.H = _short.N = _short.H = _slow.N = _slow.H = 0; }
}
