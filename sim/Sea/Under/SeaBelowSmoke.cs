using System;
using System.Numerics;

namespace Era.Sim.Sea;

// 烟幕，和所有挡视线的烟团。烟团归这里推进：随风走，越散越大越淡。Cover 问一条视线穿过的烟有多浓
public sealed partial class SeaBelow
{
    const float PuffGap = 4, PuffLife = 260;                                                       // 四秒在船艉吐一团；一团过四分多钟散光
    void Smoke(SeaShip s, SeaOut o)
    {
        ref var e = ref s.Eye; bool on = s.Plan.Smoke && e.SmokeLeft > 0 && s.Alive && s.CanSmoke && !s.Under; if (on != e.Smoke) { e.Smoke = on; if (on) e.SmokeAt = B.Tick; ref var ev = ref o.Say(EvT.Smoke, s.World(s.H.Funnel), s.Id, on ? 1 : 0); ev.Fac = s.Own; }
        if (!on) return; int t = B.Tick - e.SmokeAt; if (t % SeaC.HZ == 0) e.SmokeLeft--; if (t % (int)(PuffGap * SeaC.HZ) != 0) return; var r = B.Rng(s.Id, Use.SeaSmoke); var p = s.World(new Vector3(0, 0, -s.T.L * .5f)); p.Y = 10; o.Cloud.Add(new Cloud { P = p, V = s.Vel * .15f, R = 38 + 8 * r.F(), H = 26, Den = .86f, Life = PuffLife * (.9f + .2f * r.F()), Fac = s.Own, K = 0, Ship = s.Id });
    }

    // ---- 烟团 ----
    const int GN = 48; int[] _cHead = new int[GN * GN], _cAt = new int[8192], _cNext = new int[8192]; (Vector3 P, float R, float Q, float Tau, bool Chaff)[] _puff = new (Vector3, float, float, float, bool)[1024]; int _cN; float _cx, _cz, _cc = 200; bool _grid; int _chaff, _fog, _cloudN;                                      // _puff 是这一步算好的一份：池子收尾时会挪位置，不能记下标
    void CloudStart() => Array.Fill(_cHead, -1);
    void FlyClouds()
    {
        const float h = SeaC.DT; var L = B.Clouds; _grid = false; _chaff = _fog = _cloudN = 0; if (L.N == 0) return; if (_puff.Length < L.N) _puff = new (Vector3, float, float, float, bool)[L.A.Length]; int m = 0; float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, wind = MathF.Sqrt(B.Wind.X * B.Wind.X + B.Wind.Z * B.Wind.Z);
        for (int i = 0; i < L.N; i++)
        {
            ref var c = ref L.A[i]; c.T += h; if (c.R < 1) c.R = 1; if (c.H < 1) c.H = c.R; float was = c.R; c.V *= 1 - .05f * h; c.P += (B.Wind * (c.K == 3 ? 1 : .8f) + c.V) * h;                                  // 贴着水面的风比十米高的小两成；自己带的那点速度二十来秒就没了
            switch (c.K)
            {
                case 0: c.R += 1.75f * h * MathF.Max(0, 1 - c.R / 210); c.H = MathF.Min(60, c.H + .15f * h); break;    // 烟幕：一分多钟散到上百米，最大两百来米，贴着水面
                case 3: c.R += .8f * h; c.P.Y -= .4f * h; c.Den *= 1 - h / 90; break;                   // 箔条慢慢往下飘、散开
                default: float grow = (.5f + .12f * wind) * MathF.Max(.1f, 1 - c.R / 160) * h; c.R += grow; c.H += grow * .7f; c.P.Y += (c.K == 2 ? .8f : .25f) * h; c.Den *= MathF.Pow(was / c.R, 1.4f); break;                                             // 炮烟、黑烟：烟就那么多，摊大了就淡。风大散得快
            }
            float left = c.Life - c.T; if (left < c.Life * .35f) c.Den *= MathF.Max(0, 1 - h / MathF.Max(h, left)); if (c.T >= c.Life) continue; if (c.K == 3) _chaff++; else _fog++; _puff[m++] = (c.P, c.R, 2 * c.R / c.H, -MathF.Log(1 - .985f * M0.Clamp01(c.Den)), c.K == 3); x0 = MathF.Min(x0, c.P.X - c.R); x1 = MathF.Max(x1, c.P.X + c.R); z0 = MathF.Min(z0, c.P.Z - c.R); z1 = MathF.Max(z1, c.P.Z + c.R);
        }
        _cloudN = m; if (m > 24) { _grid = true; _cx = x0; _cz = z0; _cc = MathF.Max(200, MathF.Max(x1 - x0, z1 - z0) / GN + .01f); Array.Fill(_cHead, -1); _cN = 0; for (int i = 0; i < m; i++) { ref var c = ref _puff[i]; int a = Cx(c.P.X - c.R), b = Cx(c.P.X + c.R), d = Cz(c.P.Z - c.R), e = Cz(c.P.Z + c.R); for (int z = d; z <= e; z++) for (int x = a; x <= b; x++) { if (_cN == _cAt.Length) { Array.Resize(ref _cAt, _cN * 2); Array.Resize(ref _cNext, _cN * 2); } _cAt[_cN] = i; _cNext[_cN] = _cHead[z * GN + x]; _cHead[z * GN + x] = _cN++; } } }
    }
    int Cx(float x) => Math.Clamp((int)((x - _cx) / _cc), 0, GN - 1); int Cz(float z) => Math.Clamp((int)((z - _cz) / _cc), 0, GN - 1);

    // 视线穿过这一团走了直径的几成，乘上穿过正中心时的光学厚度。烟团当作扁的椭球；k 是进去的地方（线段的比例）
    float Through(int i, Vector3 a, Vector3 d, bool radar, out float k)
    {
        k = 0; ref var c = ref _puff[i]; if (c.Chaff != radar) return 0; float q = c.Q, ox = a.X - c.P.X, oy = (a.Y - c.P.Y) * q, oz = a.Z - c.P.Z, dy = d.Y * q, A = d.X * d.X + dy * dy + d.Z * d.Z, b = ox * d.X + oy * dy + oz * d.Z, e = ox * ox + oy * oy + oz * oz - c.R * c.R, s = b * b - A * e; if (s <= 0 || A < 1e-6f) return 0;
        s = MathF.Sqrt(s); float t0 = MathF.Max(0, (-b - s) / A), t1 = MathF.Min(1, (-b + s) / A); if (t1 <= t0) return 0; k = t0; return (t1 - t0) * MathF.Sqrt(A) / (2 * c.R) * c.Tau;
    }
    public override float Cover(Vector3 a, Vector3 b, bool radar)
    {
        int n = _cloudN; if (n == 0 || (radar ? _chaff : _fog) == 0) return 0; var d = b - a; float sum = 0; if (!_grid) { for (int i = 0; i < n; i++) sum += Through(i, a, d, radar, out _); return 1 - MathF.Exp(-sum); }
        // 沿着视线一格一格走。一团占好几格，只在视线进它的那一格里算，不会算重
        float w = _cc * GN, lo = 0, hi = 1; if (!Clip(a.X - _cx, d.X, w, ref lo, ref hi) || !Clip(a.Z - _cz, d.Z, w, ref lo, ref hi)) return 0; float px = a.X - _cx + d.X * lo, pz = a.Z - _cz + d.Z * lo; int x = Math.Clamp((int)(px / _cc), 0, GN - 1), z = Math.Clamp((int)(pz / _cc), 0, GN - 1), ex = Math.Clamp((int)((a.X - _cx + d.X * hi) / _cc), 0, GN - 1), ez = Math.Clamp((int)((a.Z - _cz + d.Z * hi) / _cc), 0, GN - 1), sx = d.X > 0 ? 1 : -1, sz = d.Z > 0 ? 1 : -1;
        float ix = MathF.Abs(d.X) > 1e-6f ? _cc / MathF.Abs(d.X) : 1e9f, iz = MathF.Abs(d.Z) > 1e-6f ? _cc / MathF.Abs(d.Z) : 1e9f, tx = ix > 1e8f ? 1e9f : ((x + (sx > 0 ? 1 : 0)) * _cc - (a.X - _cx)) / d.X, tz = iz > 1e8f ? 1e9f : ((z + (sz > 0 ? 1 : 0)) * _cc - (a.Z - _cz)) / d.Z, t = lo;
        for (int g = 0; g < GN * 2 + 2; g++)
        {
            float end = MathF.Min(tx, tz); bool last = x == ex && z == ez || end >= hi; for (int q = _cHead[z * GN + x]; q >= 0; q = _cNext[q]) { float v = Through(_cAt[q], a, d, radar, out float k); if (v > 0 && (k >= t || g == 0) && (k < end || last)) sum += v; }
            if (last || sum > 6) break; t = end; if (tx < tz) { x += sx; tx += ix; } else { z += sz; tz += iz; } if ((uint)x >= GN || (uint)z >= GN) break;
        }
        return 1 - MathF.Exp(-sum);
    }
    public float Slow(Vector3 a, Vector3 b, bool radar) { var d = b - a; float sum = 0; for (int i = 0; i < _cloudN; i++) sum += Through(i, a, d, radar, out _); return 1 - MathF.Exp(-sum); }   // 自检用：老老实实一团一团算，和走格子的对
    static bool Clip(float o, float d, float w, ref float lo, ref float hi) { if (MathF.Abs(d) < 1e-6f) return o >= 0 && o <= w; float a = -o / d, b = (w - o) / d; if (a > b) (a, b) = (b, a); lo = MathF.Max(lo, a); hi = MathF.Min(hi, b); return lo <= hi; }
}
