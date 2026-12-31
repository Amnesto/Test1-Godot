using System;
using Era.Sim;
using Era.Sim.Sea;
using Godot;
using Sky = Era.Sim.Sky;

namespace Era.View.Sea;

// 海水的颜色和清不清，跟着地图走
public readonly record struct SeaTint(Vector3 Deep, Vector3 Shoal, float Clear);

// 海面：以镜头脚下为中心一圈圈往外的网格，切成 16 瓣，看不见的瓣不画
public sealed class SeaWater : ISeaPart
{
    const int Fan = 16; Rid _mesh, _mat, _bed, _foam; readonly Rid[] _ins = new Rid[Fan]; Shader _sh; Image _foamIm; byte[] _px; Vector3[] _p; Vector2[] _uv; int[] _ix; float[] _h; SeaRelief _rel; Rid _fine; public SeaFft Fft; int _rings; float _out; readonly Vector4[] _near = new Vector4[16]; readonly Vector4[] _wom = new Vector4[2]; Vector3 _wind;
    readonly System.Collections.Generic.List<(float d, Vector4 v)> _nl = []; public Rid Mat => _mat; public SeaTint Tint;

    public void Prepare(SeaStage s)
    {
        int q = s.Q.Level; _rings = q switch { 0 => 130, 1 => 180, 2 => 240, _ => 440 }; int seg = q switch { 0 => 12, 1 => 20, 2 => 32, _ => 48 }; /* 圈再密也看不出来（明暗是每个像素另算的），三角形细得只有一两个点高时同一个点要算两三遍，显卡白忙 */ _out = MathF.Max(s.Far * 4, 240000); int nr = _rings; _p = new Vector3[(nr + 1) * (seg + 1)]; _uv = new Vector2[_p.Length]; _ix = new int[nr * seg * 6];
        for (int i = 0; i <= nr; i++) for (int j = 0; j <= seg; j++) { float a = (j / (float)seg - .5f) * MathF.Tau / Fan; int o = i * (seg + 1) + j; _p[o] = new(MathF.Sin(a), i == 0 ? 0 : 1, MathF.Cos(a)); _uv[o] = new(i, 0); }
        for (int i = 0, k = 0; i < nr; i++) for (int j = 0; j < seg; j++) { int a = i * (seg + 1) + j, b = a + 1, c = a + seg + 1, d = c + 1; _ix[k++] = a; _ix[k++] = b; _ix[k++] = c; _ix[k++] = b; _ix[k++] = d; _ix[k++] = c; }
        var w = SeaStage.G(s.Env.Wind); _wind = w; Fft = new SeaFft(s.Env.Waves, w, (uint)s.Setup.Seed); _foamIm = SeaFoam.Make(); _px = _foamIm.GetData(); Tint = SeaCoastLook.Water(s); foreach (float k in s.Env.Waves.K) _long = MathF.Max(_long, MathF.Tau / k); _h = s.Map.Max > -30 ? s.Map.H : null; _rel = SeaRelief.Of(s.Map);
    }

    public void Load(SeaStage s)
    {
        void P(string n, Variant v) => RenderingServer.MaterialSetParam(_mat, n, v); var W = s.Env.Waves; float u = MathF.Sqrt(_wind.X * _wind.X + _wind.Z * _wind.Z);
        _mesh = FxMesh.Make(_p, _ix, _uv); _p = null; _ix = null; _uv = null; _sh = Assets.Gd("sea_water"); _mat = RenderingServer.MaterialCreate(); RenderingServer.MaterialSetShader(_mat, _sh.GetRid()); RenderingServer.MaterialSetRenderPriority(_mat, -100); RenderingServer.MeshSurfaceSetMaterial(_mesh, 0, _mat); StubWater.Feed(_mat, s); s.Any<SeaSky>()?.Sky.FeedSky(_mat);
        Fft.Load(); P("fs", Fft.Slope); P("fd", Fft.Shift); P("fz", new Vector4(Fft.Size.X, Fft.Size.Y, Fft.Size.Z, 1)); _foam = RenderingServer.Texture2DCreate(_foamIm); _foamIm.Dispose(); _foamIm = null; P("foam", _foam);
        if (_h != null) { int n = s.Map.N + 1; using var im = Image.CreateFromData(n, n, false, Image.Format.Rf, Rd.B<float>(_h).ToArray()); _bed = RenderingServer.Texture2DCreate(im); P("bed", _bed); P("bedw", new Vector4(-s.Map.W, s.Map.W * 2, n, 1)); _fine = _rel.Tex(); P("fine", _fine); P("finew", new Vector4(-_rel.W, _rel.W * 2, _rel.N + 1, 1)); _h = null; }
        // 白浪盖住几成海面（Monahan）：风大了才有，二十米每秒约一成。风再大时另有细浪的碎沫和顺风的条纹，这里就少给些。门槛是试出来的：随机取几千处，照着色器的算法看盖住多少，凑到该有的那么多
        float k0 = W.K[3], ms = 0; Span<float> wt = stackalloc float[Waves.N]; for (int i = 0; i < Waves.N; i++) { wt[i] = W.A[i] * W.K[i] * MathF.Pow(W.K[i] / k0, .6f) * (i < Waves.Wind ? 1 : .5f); ms += wt[i] * wt[i] * .5f; }
        float sd = MathF.Sqrt(ms), cov = Caps(u), slow = Math.Clamp(Waves.WindTp(u) / 7, .5f, 1.5f);
        ReadOnlySpan<float> ago = [0, .7f, 1.5f, 2.5f, 3.7f, 5.2f, 7, 9.5f]; var lag = new Vector4[48]; for (int i = 0; i < Waves.N; i++) for (int j = 0; j < 8; j++) { var (sn, cs) = MathF.SinCos(W.W[i] * ago[j] * slow); lag[i * 4 + (j >> 2) * 2][j & 3] = cs * wt[i]; lag[i * 4 + (j >> 2) * 2 + 1][j & 3] = sn * wt[i]; } P("lag", lag); P("cov", cov); P("crest", new Vector4(sd, cov < 1e-4f ? 99 : Sill(lag, sd, cov * (1 - .62f * M0.Ss(8.5f, 14, u)), _px), sd * .85f, MathF.Max(.3f, W.Hs * .5f)));
        _px = null; P("wdir", new Vector4(u > .01f ? _wind.X / u : 0, u > .01f ? _wind.Z / u : 1, u, s.Rain)); P("veil", s.Sky switch { Sky.Dull => .85f, Sky.Rain or Sky.Snow => 1f, Sky.Mist => .9f, _ => 0f }); P("deep", Tint.Deep); P("shoal", Tint.Shoal); P("clar", Tint.Clear); P("uw", new Vector3(0, 0, 1));
        for (int i = 0; i < Fan; i++) { _ins[i] = RenderingServer.InstanceCreate2(_mesh, s.Scenario); RenderingServer.InstanceGeometrySetCastShadowsSetting(_ins[i], RenderingServer.ShadowCastingSetting.Off); RenderingServer.InstanceSetCustomAabb(_ins[i], new Aabb(-_out * .22f, -60, -30, _out * .44f, 120, _out + 30)); }
    }
    // 风速 u 米每秒时海面几成是白的（Monahan 1980；狂风里照后来的实测收住）
    public static float Caps(float u) => u < 4 ? 0 : 3.84e-6f * MathF.Pow(u, 3.41f) / (1 + MathF.Pow(u / 27, 3));
    // 白浪的门槛：和 sea_water 里算 vF 的那几句同一套，在几千个随机的地方试，二分到平均盖住 want 成
    static float Sill(Vector4[] lag, float sd, float want, byte[] foam)
    {
        const int M = 3000; (float, float, float) px(ref Rnd q) { int i = (int)(q.F() * .9999f * (foam.Length >> 2)) * 4; return (foam[i] / 255f, foam[i + 2] / 255f, foam[i + 3] / 255f); } var f = new float[M * 8]; var gn = new Vector2[M]; var r = new Rnd(77); for (int m = 0; m < M; m++)
        {
            for (int i = 0; i < Waves.N; i++) { var (s, c) = MathF.SinCos(r.F() * MathF.Tau); for (int j = 0; j < 8; j++) f[m * 8 + j] += s * lag[i * 4 + (j >> 2) * 2][j & 3] + c * lag[i * 4 + (j >> 2) * 2 + 1][j & 3]; }
            var (r1, b1, a1) = px(ref r); var (r2, b2, a2) = px(ref r); gn[m] = new(.8f + .42f * r.F(), a1 * .5f + r2 * .5f - .5f); float late = (b1 * .7f + a2 * .6f) * .75f; for (int j = 0; j < 8; j++) f[m * 8 + j] = Mathf.Lerp(f[m * 8 + j], j < 7 ? f[m * 8 + j + 1] : f[m * 8 + 7] * .8f, late);
        }
        ReadOnlySpan<float> w = [.93f, .80f, .66f, .53f, .45f, .34f, .24f, .15f]; float lo = -1, hi = 6, z = sd * .85f; for (int it = 0; it < 18; it++)
        {
            float h = (lo + hi) * .5f, sum = 0; for (int m = 0; m < M; m++) { float t0 = sd * h + z * (.35f - .55f * gn[m].X - gn[m].Y * 1.7f), a = 0; for (int j = 0; j < 8; j++) a = MathF.Max(a, w[j] * M0.Ss(t0, t0 + z * (j < 4 ? 1 : 1.15f), f[m * 8 + j])); a *= .7f; a = MathF.Max(0, a - .045f) * M0.Ss(0, .06f, a); sum += 2 * a - a * a; } if (sum / M > want) lo = h; else hi = h;
        }
        return sd * hi;
    }

    public void Frame(SeaStage s)
    {
        void P(string n, Variant v) => RenderingServer.MaterialSetParam(_mat, n, v); StubWater.Tick(_mat, s); Fft.Step(s.T, s.Clock);
        P("ring", new Vector4(0, 0, 0, s.Q.Level)); Rings(s); P("rr", _rr); if (s.Q.Level > 0) { Sectors(s); P("sect", _sect); P("sup", _sup); } for (int i = 0; i < Fan; i++) RenderingServer.InstanceSetTransform(_ins[i], new Transform3D(new Basis(Vector3.Up, i * MathF.Tau / Fan), new Vector3(s.Mid.X, 0, s.Mid.Y)));
        float t = s.T; _wom[0] = new(Wrap(_wind.X * .55f * t, 2300 * 610), Wrap(_wind.Z * .55f * t, 2300 * 610), 0, 0); _wom[1] = new(Wrap(_wind.X * .04f * s.Clock, 26000), Wrap(_wind.Z * .04f * s.Clock, 26000), 0, 0); P("wom", _wom);
        _nl.Clear(); for (int i = 0; i < s.Ships.Length; i++) { if (!s.Seen[i]) continue; var o = s.At[i].Origin; float dx = o.X - s.Mid.X, dz = o.Z - s.Mid.Y, d = dx * dx + dz * dz; if (d < 2.5e6f) _nl.Add((d, new(dx, dz, s.Ships[i].H.L * .5f, 0))); } _nl.Sort((a, b) => a.d.CompareTo(b.d)); for (int i = 0; i < 16; i++) _near[i] = i < _nl.Count ? _nl[i].v : default; P("near", _near);
    }
    // 每一圈多远：按在屏幕上隔几个像素来分，远处的三角形不会小到一个像素里挤好几个；画面底边以内的不铺。一百来米以内另外加密四成，船边的水线要跟浮着的船对得上
    void Rings(SeaStage s)
    {
        float wy = s.WaterY(s.Eye.X, s.Eye.Z), h = MathF.Max(1, MathF.Abs(s.Eye.Y - wy)), px = Mathf.DegToRad(s.Cam.Fov) / MathF.Max(600, s.Cam.GetViewport().GetVisibleRect().Size.Y) * (s.Q.Level switch { 0 => 3f, 1 => 2.2f, 2 => 1.6f, _ => 1.1f }), low = MathF.Asin(Math.Clamp(s.Cam.GlobalBasis.Z.Y, -1, 1)); if (s.Eye.Y < wy) low = -low; low += Mathf.DegToRad(s.Cam.Fov * .5f);
        float vis = low > 1.45f ? 0 : low < .02f ? 40 * h : MathF.Max(0, h - s.Env.Waves.Hs * 1.4f) / MathF.Tan(low) * .8f - 3, dead = _long * .5f / .0156f; if (vis < 1) vis = 0; vis = MathF.Min(vis, dead * .3f); float hh = h * h; float Step(float r) { float d2 = hh + r * r, sl = .05f * (1 - Mathf.SmoothStep(dead * .6f, dead * 1.6f, r)) + .002f; return MathF.Max(.0045f * r, px * (1 + 6 * h / MathF.Sqrt(d2)) * d2 / (h + sl * r)) * (.6f + .4f * Mathf.SmoothStep(120, 700, MathF.Sqrt(d2))); }
        float lo = -4, hi = 4; for (int it = 0; it < 14; it++) { float m = (lo + hi) * .5f, k = MathF.Exp(m), r = MathF.Max(vis, k * Step(0)); int i = 1; for (; i < _rings && r < _out; i++) r += k * Step(r); if (r < _out) lo = m; else hi = m; } { float k = MathF.Exp(hi), r = MathF.Max(vis, k * Step(0)); _rr[0].X = 0; for (int i = 1; i < _rr.Length * 4; i++) { _rr[i >> 2][i & 3] = i >= _rings ? _out + (i - _rings) * _out * .1f : MathF.Min(r, _out * (.9f + .1f * i / _rings)); r += k * Step(r); } }
    }
    // 倒影往哪边找、找多远：镜头四周分 128 个方向，记下每个方向上的船和岸最近、最远在哪。空的方向一步都不用走
    void Sectors(SeaStage s)
    {
        Array.Fill(_sn, 1e9f); Array.Fill(_sf, -1); Array.Fill(_su, 0); void Put(float az, float half, float a, float b, float up) { int i0 = (int)MathF.Floor((az - half) / MathF.Tau * SC) - 1, i1 = (int)MathF.Floor((az + half) / MathF.Tau * SC) + 1; if (i1 - i0 >= SC) { i0 = 0; i1 = SC - 1; } for (int i = i0; i <= i1; i++) { int j = ((i % SC) + SC) % SC; _sn[j] = MathF.Min(_sn[j], a); _sf[j] = MathF.Max(_sf[j], b); _su[j] = MathF.Max(_su[j], up); } }
        for (int i = 0; i < s.Ships.Length; i++)
        {
            if (!s.Seen[i]) continue; var o = s.At[i].Origin; var h = s.Ships[i].H; float dx = o.X - s.Mid.X, dz = o.Z - s.Mid.Y, d = MathF.Sqrt(dx * dx + dz * dz), L = h.L * .53f + 1, B = h.B * (s.Ships[i].T.Prop is Prop.Sail or Prop.OarSail ? 1.1f : .6f) + 1; if (d > 3600 + L || o.Y < -60) continue; float up = MathF.Max(h.Top, s.Ships[i].T.MastTop) * 1.1f + 6 + MathF.Max(0, o.Y);
            var f = s.At[i].Basis.Z; float fl = MathF.Max(.01f, MathF.Sqrt(f.X * f.X + f.Z * f.Z)), fx = f.X / fl, fz = f.Z / fl, az = MathF.Atan2(dx, dz), a = fx * dx + fz * dz, b = fz * dx - fx * dz; if (MathF.Abs(a) < L + 4 && MathF.Abs(b) < B + 4) { Put(0, MathF.PI, 0, d + L, up); continue; }
            { float ux = dx / d, uz = dz / d, e = MathF.Abs(fx * ux + fz * uz) * L + MathF.Abs(fz * ux - fx * uz) * B; Put(az, .004f, MathF.Max(0, d - e), d + e, up); }                                                                                                    // 正对船中的方向：按船的长宽算前后多深
            float half = MathF.Asin(MathF.Min(1, (L + B) / MathF.Max(d, L + B))), st = MathF.Tau / SC * .5f; for (float q = az - half; q <= az + half; q += st)
            {
                var (ux, uz) = MathF.SinCos(q); float p = fx * ux + fz * uz, r = fz * ux - fx * uz, t0 = 0, t1 = 1e9f; void Cut(float c, float v, float w, ref float t0, ref float t1) { if (MathF.Abs(v) < 1e-5f) { if (MathF.Abs(c) > w) t1 = -1; return; } float x = (c - w) / v, y = (c + w) / v; if (x > y) (x, y) = (y, x); t0 = MathF.Max(t0, x); t1 = MathF.Min(t1, y); } Cut(a, p, L, ref t0, ref t1); Cut(b, r, B, ref t0, ref t1); if (t1 > t0) Put(q, 0, t0, t1, up);
            }
        }
        if (_rel != null) { for (int n = 0; n < 32; n++) { int i = _sk = (_sk + 1) % SC; var (sa, ca) = MathF.SinCos((i + .5f) * MathF.Tau / SC); float a = 1e9f, b = -1, up = 0; for (float d = 12; d < 3400; d *= 1.13f) if (_rel.Y(s.Mid.X + sa * d, s.Mid.Y + ca * d) is var y and > .8f) { a = MathF.Min(a, d); b = d; up = MathF.Max(up, y); } _lu[i] = up * 1.15f + 25; _ln[i] = b < 0 ? 1e9f : MathF.Max(0, a * .88f - 120); _lf[i] = b * 1.13f; } for (int i = 0; i < SC; i++) if (_lf[i] > 0) Put((i + .5f) * MathF.Tau / SC, 0, _ln[i], _lf[i], _lu[i]); }
        for (int i = 0; i < SC; i++) { _sect[i >> 1][(i & 1) * 2] = _sn[i]; _sect[i >> 1][(i & 1) * 2 + 1] = _sf[i]; _sup[i >> 2][i & 3] = _su[i]; }
    }
    const int SC = 128; readonly float[] _sn = new float[SC], _sf = new float[SC], _ln = new float[SC], _lf = new float[SC], _su = new float[SC], _lu = new float[SC]; readonly Vector4[] _sect = new Vector4[SC / 2], _sup = new Vector4[SC / 4], _rr = new Vector4[170]; int _sk; float _long = 100;
    static float Wrap(float a, float m) => a - MathF.Floor(a / m) * m;
    // 水下部件告诉海面：镜头在水里，水色和浊度、太阳在水里的方向、头顶那圈天多亮
    public void Below(bool on, Vector4 dw, Vector4 dq, float win) { void P(string n, Variant v) => RenderingServer.MaterialSetParam(_mat, n, v); P("uw", new Vector3(0, on ? 1 : 0, win)); P("dw", dw); P("dq", dq); }

    public void Unload(SeaStage s) { for (int i = 0; i < Fan; i++) Rd.FreeRs(ref _ins[i]); Rd.FreeRs(ref _mesh); Rd.FreeRs(ref _mat); Rd.FreeRs(ref _bed); Rd.FreeRs(ref _fine); Rd.FreeRs(ref _foam); Fft?.Free(); Fft = null; _foamIm?.Dispose(); _foamIm = null; }
}
