using System;
using System.Runtime.InteropServices;
using Era.Sim;
using Godot;
using V4 = System.Numerics.Vector4;

namespace Era.View;

[StructLayout(LayoutKind.Sequential)] public struct Row { public V4 A, B, C, D; }

// 枪口火光、亮点、曳光（发光的小片），加上它们照亮周围用的灯。灯分两份：最亮的 8 盏给烟，最近的十几盏是真的点光源
public sealed class Lamps
{
    struct Fl { public Vector3 P, D, Aim; public float S, I, T0, Life, Seed; public int K, Man; public Vector3 C; }                                // Man 拿枪的人，亮着的时候每帧跟着他的膛口走，−1 不跟；Aim 这一发打去的方向
    struct Lamp { public Vector3 P, C; public float I, R, T0, Life, W; public int K, Key; }                       // K：0 一闪而过 1 火 2 稳定
    readonly Fl[] _f = new Fl[1024]; int _fh; readonly Lamp[] _l = new Lamp[192]; int _ln; Row16<Row> _row; Shader _sh; Rid _mat, _mesh; Rid[] _li, _in; bool[] _on; readonly Vector4[] _lp = new Vector4[8], _lc = new Vector4[8]; Rid _puff; Rnd _r = new(5); readonly int[] _top = new int[24]; bool _day; float _t;
    public int Lit, Streaks;                                                     // 这一帧亮着几盏灯、几道曳光

    public void Load(Rid scenario, FxEnv env, Rid puff, int level, Aabb? box = null)
    {
        _puff = puff; _sh = Assets.Gd("fx_glow"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, 21); _mesh = FxMesh.Quad(1); _row = new Row16<Row>(_mesh, _mat, scenario, 1024, box); int n = level switch { 0 => 4, 1 => 10, 2 => 16, _ => 24 }; _li = new Rid[n]; _in = new Rid[n]; _on = new bool[n];
        for (int i = 0; i < n; i++) { _li[i] = RenderingServer.OmniLightCreate(); RenderingServer.LightSetParam(_li[i], RenderingServer.LightParam.Attenuation, 1.3f); RenderingServer.LightSetParam(_li[i], RenderingServer.LightParam.Specular, .3f); RenderingServer.LightSetShadow(_li[i], false); _in[i] = RenderingServer.InstanceCreate2(_li[i], scenario); RenderingServer.InstanceSetVisible(_in[i], false); }
        for (int i = 0; i < _f.Length; i++) _f[i].T0 = -99;
    }

    // d 方向，s 米，I 亮度；t 可以在将来（一排枪错开几十毫秒）。man 是画面上拿着这支枪的人，aim 打去的方向；life 亮多久，0 按大小定
    public void Flash(Vector3 p, Vector3 d, float s, float I, float t, int man = -1, Vector3 aim = default, float life = 0) { ref var f = ref _f[_fh]; _fh = (_fh + 1) & 1023; f = new Fl { P = p, D = d, Aim = aim, Man = man, S = s * (.8f + .5f * _r.F()), I = I, T0 = t, Life = life > 0 ? life : s > 2 ? .11f : .07f, Seed = _r.F(), K = 0, C = Vector3.One }; if (!_day || s > 1.8f) Light(man >= 0 ? p + d * .25f : p + new Vector3(0, .4f, 0), MathF.Min(9, 1.1f + I * .11f), MathF.Min(420, 9 + s * 20), t, s > 2 ? .16f : .09f, new Vector3(1, .66f, .34f), 0, .35f); }
    // 圆亮点，亮 life 秒
    public void Spot(Vector3 p, float s, float I, Vector3 c, float t, float life = .05f) { ref var f = ref _f[_fh]; _fh = (_fh + 1) & 1023; f = new Fl { P = p, S = s, I = I, T0 = t, Life = life, K = 1, Man = -1, C = c }; }
    void Light(Vector3 p, float I, float r, float t, float life, Vector3 c, int k, float join)
    {
        for (int i = 0; i < _ln; i++) { ref var q = ref _l[i]; if (q.K == k && q.Key == 0 && t - q.T0 < .03f && q.P.DistanceTo(p) < r * join) { q.I = MathF.Min(14, q.I + I * .35f); q.R = MathF.Max(q.R, r); return; } }
        if (_ln < _l.Length) _l[_ln++] = new Lamp { P = p, C = c, I = I, R = r, T0 = t, Life = life, K = k };
    }
    // 持续的光：每帧叫一次，同一个 key 是同一盏
    public void Hold(int key, Vector3 p, float I, float r, Vector3 c, float t, bool flicker = true)
    {
        for (int i = 0; i < _ln; i++) if (_l[i].Key == key) { ref var q = ref _l[i]; q.P = p; q.I = I; q.R = r; q.C = c; q.T0 = t; return; }
        if (_ln < _l.Length) _l[_ln++] = new Lamp { P = p, C = c, I = I, R = r, T0 = t, Life = .3f, K = flicker ? 1 : 2, Key = key };
    }
    public void Begin(FxEnv env, float t) { _t = t; _day = env.SunC.X + env.SunC.Y > 1.2f; _row.N = Streaks = 0; }
    // 从 a（头）拖到 b（尾）的一道光
    public void Streak(Vector3 a, Vector3 tail, float w, float I, Vector3 c) { Streaks++; ref var q = ref _row.Add(); q.A = new V4(a.X, a.Y, a.Z, w); q.B = new V4(tail.X, tail.Y, tail.Z, I); q.C = new V4(c.X, c.Y, c.Z, 2); q.D = default; }
    public void Dot(Vector3 a, float s, float I, Vector3 c) { ref var q = ref _row.Add(); q.A = new V4(a.X, a.Y, a.Z, s); q.B = new V4(0, 0, 1, I); q.C = new V4(c.X, c.Y, c.Z, 1); q.D = default; }

    public void End(IScene s)
    {
        var tp = (s as Stage)?.Part<TroopPart>(); for (int i = 0; i < _f.Length; i++) { ref var f = ref _f[i]; float a = _t - f.T0; if (a < 0 || a >= f.Life || !s.Sees(f.P, f.S * 2 + 1)) continue; if (f.Man >= 0 && tp != null && tp.Barrel(f.Man, out var gp, out var gd, out _)) { f.P = gp; f.D = FxPart.Along(gd, f.Aim); } float k = a / f.Life; ref var q = ref _row.Add(); q.A = new V4(f.P.X, f.P.Y, f.P.Z, f.S * (.75f + .45f * k)); q.B = new V4(f.D.X, f.D.Y, f.D.Z, f.I * MathF.Max(.2f, 1 - k)); q.C = new V4(f.C.X, f.C.Y, f.C.Z, f.K); q.D = new V4(f.Seed, k, 0, 0); }
        _row.Flush(); int m = 0, nt = 0;
        for (int i = 0; i < _ln; i++) { var q = _l[i]; float a = _t - q.T0; if (a >= q.Life || a < -1) continue; _l[m] = q; ref var w = ref _l[m]; m++; float e = a < 0 ? 0 : q.K == 0 ? q.I * (1 - a / q.Life) : q.K == 1 ? q.I * (.80f + .28f * _r.F()) : q.I; w.W = e; }
        _ln = m; var cp = s.Eye; Span<float> sc = stackalloc float[24];
        for (int i = 0; i < _ln; i++) { ref var q = ref _l[i]; if (q.W <= 0) continue; float d = q.P.DistanceTo(cp), v = q.W * q.R / (12 + d) * (s.Sees(q.P, q.R) ? 1 : .05f); int j = nt; while (j > 0 && sc[j - 1] < v) j--; if (j >= 24) continue; for (int k = Math.Min(nt, 23); k > j; k--) { sc[k] = sc[k - 1]; _top[k] = _top[k - 1]; } sc[j] = v; _top[j] = i; if (nt < 24) nt++; }
        int n8 = Math.Min(8, nt); for (int i = 0; i < n8; i++) { ref var q = ref _l[_top[i]]; _lp[i] = new Vector4(q.P.X, q.P.Y, q.P.Z, q.R); _lc[i] = new Vector4(q.C.X * q.W, q.C.Y * q.W, q.C.Z * q.W, 0); } RenderingServer.MaterialSetParam(_puff, "ln", n8); if (n8 > 0) { RenderingServer.MaterialSetParam(_puff, "lp", _lp); RenderingServer.MaterialSetParam(_puff, "lc", _lc); }
        Lit = 0; for (int i = 0; i < _li.Length; i++)
        {
            bool on = i < nt; if (on) { ref var q = ref _l[_top[i]]; float e = q.W * MathF.Pow(q.R * .21f, 1.3f) * .8f; RenderingServer.LightSetColor(_li[i], new Color(q.C.X, q.C.Y, q.C.Z).LinearToSrgb()); RenderingServer.LightSetParam(_li[i], RenderingServer.LightParam.Energy, e); RenderingServer.LightSetParam(_li[i], RenderingServer.LightParam.Range, q.R); RenderingServer.InstanceSetTransform(_in[i], new Transform3D(Basis.Identity, q.P)); Lit++; }
            if (on != _on[i]) { _on[i] = on; RenderingServer.InstanceSetVisible(_in[i], on); }
        }
    }
    // 检查用：正亮着、跟着人走的枪口火光
    internal void Lights(Action<int, Vector3, float> say) { foreach (ref var f in _f.AsSpan()) if (f.Man >= 0 && _t - f.T0 >= 0 && _t - f.T0 < f.Life) say(f.Man, f.P, f.T0); }
    public void Clear() { _ln = 0; for (int i = 0; i < _f.Length; i++) _f[i].T0 = -99; }
    public void Free() { _row.Free(); RenderingServer.FreeRid(_mesh); RenderingServer.FreeRid(_mat); for (int i = 0; i < _li.Length; i++) { RenderingServer.FreeRid(_in[i]); RenderingServer.FreeRid(_li[i]); } }
}
