using System;
using System.Runtime.CompilerServices;
using Godot;

namespace Era.View.Sea;

// 贴着浪面的白沫、航迹、油膜。位置出生时定下，跟着浪起伏由着色器算（和海面同一份浪）
public sealed class Foam
{
    public const int Patch = 0, Blast = 1, Track = 2, Boil = 3, Oil = 4, Ring = 5; Row[] _p; int _h, _n; Row16<Row> _row; Rid _mesh, _mat; Shader _sh; Rnd _r = new(31); public int Drawn, Born;
    public Foam(int n) => _p = new Row[n]; public void Take(Foam o) { int n = Math.Min(_p.Length, o._n); for (int i = 0; i < n; i++) { _p[_h] = o._p[(o._h - n + i + o._p.Length * 2) % o._p.Length]; _h = (_h + 1) % _p.Length; if (_n < _p.Length) _n++; } }
    public void Load(SeaStage s, Aabb box)
    {
        const int N = 8; var v = new Vector3[(N + 1) * (N + 1)]; var ix = new int[N * N * 6]; int k = 0; for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++) v[j * (N + 1) + i] = new(i * 2f / N - 1, j * 2f / N - 1, 0); for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int a = j * (N + 1) + i; foreach (int q in (ReadOnlySpan<int>)[a, a + N + 1, a + 1, a + 1, a + N + 1, a + N + 2]) ix[k++] = q; }
        _mesh = FxMesh.Make(v, ix); _sh = Assets.Gd("sea_fx_foam"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, 10); StubWater.Feed(_mat, s); if (s.Part<SeaWater>() is { } w && RenderingServer.MaterialGetParam(w.Mat, "foam") is { VariantType: Variant.Type.Rid } tx) { RenderingServer.MaterialSetParam(_mat, "ftex", tx); RenderingServer.MaterialSetParam(_mat, "fon", 1); } _row = new Row16<Row>(_mesh, _mat, s.Scenario, 512, box);
    }
    // 中心、朝向（弧度，长的那一边往哪）、半长从 a0 到 a1、半宽从 b0 到 b1、活几秒、浓度、出生时刻；sea：时间按战场的走；run：航迹从这头长到那头要几秒，first：头一截，尾巴上收淡
    public void Add(int kind, float x, float z, float dir, float a0, float a1, float b0, float b1, float life, float a, float t, bool sea = false, int tint = 0, float run = 0, bool first = false) { Born++; ref var q = ref _p[_h]; _h = (_h + 1) % _p.Length; if (_n < _p.Length) _n++; q.A = new(x, z, t, life); q.B = new(a0, a1, b0, b1); q.C = new(dir, kind, a, _r.F()); q.D = new(sea ? 1 : 0, tint, run, first ? 1 : 0); }
    [MethodImpl(Warm.FAST)]
    public void Frame(SeaStage s, float t, float bt)
    {
        RenderingServer.MaterialSetParam(_mat, Sn.Wp, s.PhEye); RenderingServer.MaterialSetParam(_mat, Sn.Mid, s.Mid); RenderingServer.MaterialSetParam(_mat, Sn.Btime, bt); _row.N = 0; for (int i = 0; i < _n; i++) { ref var q = ref _p[i]; float a = (q.D.X > .5f ? bt : t) - q.A.Z; if (a < 0 || a >= q.A.W) continue; float r = MathF.Max(q.B.Y, q.B.W) + 3; var p = new Vector3(q.A.X, 0, q.A.Y); if (!s.Sees(p, r) || r * 620 * s.Fovk < p.DistanceTo(s.Eye)) continue; _row.Add() = q; }
        Drawn = _row.N; _row.Flush();
    }
    public void Free() { _row?.Free(); _row = null; Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); }
}

// 导弹、火箭、着火的飞机拖的烟带
public sealed class Trails
{
    struct Tail { public Vector3 P, D; public float T, W, Life, A, Dark, Grow, Len; public int At, Was; public bool On; }
    readonly Row[] _p; int _h, _n; Row16<Row> _row; Rid _mesh, _mat; Shader _sh; readonly System.Collections.Generic.Dictionary<int, Tail> _own = []; public int Drawn; readonly System.Collections.Generic.List<int> _gone = [];
    public Trails(int n) { _p = new Row[n]; }
    public void Load(SeaStage s, Aabb box) { _mesh = FxMesh.Quad(1); _sh = Assets.Gd("sea_smoke_trail"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, 19); _row = new Row16<Row>(_mesh, _mat, s.Scenario, 1024, box); }
    // 谁（key）现在在 p，尾巴 w 米粗，活 life 秒。每帧叫；隔一帧没叫就算断了，留下的自己散
    public void To(int key, Vector3 p, float t, float w, float life, float a, float dark = 0, float grow = 1)
    {
        ref var o = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_own, key, out bool had); o.On = true; if (!had) { o.P = p; o.T = t; o.At = o.Was = -1; } if (!had) { o.W = w; o.Life = life; o.A = a; o.Dark = dark; o.Grow = grow; } else if (o.At < 0) { const float e = .12f; o.W += (w - o.W) * e; o.Life += (life - o.Life) * e; o.A += (a - o.A) * e; o.Dark += (dark - o.Dark) * e; o.Grow += (grow - o.Grow) * e; } float d = o.P.DistanceTo(p); if (d < .05f) return;
        var u = (p - o.P) / d; float f = Pack(u); if (o.At < 0) { o.At = _h; _h = (_h + 1) % _p.Length; if (_n < _p.Length) _n++; } if (o.Was >= 0 && _p[o.Was].B.W == o.T) _p[o.Was].D.W = f; ref var q = ref _p[o.At]; q.A = new(o.P.X, o.P.Y, o.P.Z, o.T); q.B = new(p.X, p.Y, p.Z, t); q.C = new(o.W, o.Life, o.Was < 0 ? -o.A : o.A, o.Dark); q.D = new(o.Grow, o.Len, o.Was < 0 ? f : Pack(o.D), f);
        if (t - o.T > MathF.Min(o.Life / 45, .09f) || d > 45) { o.P = p; o.T = t; o.D = u; o.Len += d / (o.W * 58 + 20); o.Was = o.At; o.At = -1; }
    }
    // 朝向压成一个数：八面体展开，每个分量 12 位
    static float Pack(Vector3 v) { v /= MathF.Abs(v.X) + MathF.Abs(v.Y) + MathF.Abs(v.Z); if (v.Y < 0) v = new((1 - MathF.Abs(v.Z)) * (v.X >= 0 ? 1 : -1), v.Y, (1 - MathF.Abs(v.X)) * (v.Z >= 0 ? 1 : -1)); return MathF.Round((v.X * .5f + .5f) * 4095) * 4096 + MathF.Round((v.Z * .5f + .5f) * 4095); }
    [MethodImpl(Warm.FAST)]
    public void Frame(SeaStage s, float t, Vector3 wind)
    {
        _gone.Clear(); foreach (var k in _own.Keys) { ref var o = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrNullRef(_own, k); if (!o.On) _gone.Add(k); o.On = false; } if (!s.Paused) foreach (int k in _gone) { var o = _own[k]; int l = o.At >= 0 ? o.At : o.Was; if (l >= 0 && _p[l].D.X > 0) _p[l].D.X *= -1; _own.Remove(k); }
        RenderingServer.MaterialSetParam(_mat, Sn.Wind, wind); _row.N = 0; for (int i = 0; i < _n; i++) { ref var q = ref _p[i]; float a = t - q.B.W; if (a < 0 || a >= q.C.Y) continue; var m = new Vector3(q.A.X + q.B.X, q.A.Y + q.B.Y, q.A.Z + q.B.Z) * .5f; float r = MathF.Abs(q.A.X - q.B.X) + MathF.Abs(q.A.Y - q.B.Y) + MathF.Abs(q.A.Z - q.B.Z) + q.C.X * 6; if (s.Sees(m, r)) _row.Add() = q; } Drawn = _row.N; _row.Flush();
    }
    public void Free() { _row?.Free(); _row = null; Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); }
}
