using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.Intrinsics;
using System.Threading;
using Godot;

namespace Era.View;

public enum Bus : byte { Sfx, Vox, Mus, Amb }

// 一条命令：放一声，或者告诉某个循环声现在该是什么样
public struct Cue { public Wave C; public long Key; public float Delay, Gain, Pan, Lp, Wet, Rate; public Bus Bus; public bool Pri; }   // Delay 秒；Pan −1..1；Lp 低通赫兹；Key 不是 0 就是循环声

// 混音：不靠引擎，全在自己的线程里按 512 个采样一块地算。每个声音一个低通、左右平衡、混响送量；最后是卷积混响、压缩、限幅。
// 参数和网页版 audio.js 的 WebAudio 链条一致。离线检查时直接叫 Block，结果和实际播放一样
public sealed class Mixer
{
    public const int SR = 44100, BL = 512; const int NV = 512, NL = 72, Slots = NV + NL; public const int Cap = 96, CapPri = 128;       // 同时出声的上限：普通、要紧的
    struct V { public Wave C; public double P; public float Rate, RateT, G, GT, Pan, PanT, Lp, LpT, Wet, WetT, b0, b1, a1, a2, z1, z2, Lvl, Fade, F0; public int Delay, Gen; public byte St; public Bus Bus; public bool Pri; public long Key; }   // St 0 空 1 等着 2 在响 3 正在收
    const int W8 = 8, NP = 11; readonly float[] _xb = new float[BL * W8], _acc = new float[BL * W8 * 3], _par = new float[NP * W8]; readonly int[] _lane = new int[W8]; readonly bool[] _done = new bool[W8]; int _nl;   // 八个声音一批：采样按道交错放，三路和（左、右、混响）最后才横着加起来
    readonly V[] _v = new V[Slots]; readonly float[] _l = new float[BL], _r = new float[BL], _w = new float[BL]; readonly Lock _lk = new(); Cue[] _pend = new Cue[1024], _in = new Cue[1024]; int _np, _ni, _gen, _live; readonly Verb _rv = new(); readonly Glue _gl = new();
    public readonly float[] Vol = [1, .85f, .8f, 1]; public float Pre = .8f;                                                            // 各路音量；总音量在压缩之前
    // 统计：正在响、被挤掉、一块算多久（毫秒，平滑）、最高电平、超过 0 分贝的采样数
    public int Live => _live; public int Dropped, Clipped, Started, Skips; public float Ms, Peak; public float Reduce => _gl.Red; volatile bool _stop; Thread _th; AudioStreamPlayer _node; AudioStreamGeneratorPlayback _pb; int _cap;

    // ---- 主线程 ----
    public void Push(in Cue c) { if (_np == _pend.Length) { if (_np >= 8192) { Dropped++; return; } Array.Resize(ref _pend, _np * 2); } _pend[_np++] = c; }
    // 一帧的命令一起交出去。loops 为真：这一帧没提到的循环声就该停了
    public void Flush(bool loops) { lock (_lk) { if (_ni + _np > _in.Length) Array.Resize(ref _in, Math.Max(_ni + _np, _in.Length * 2)); Array.Copy(_pend, 0, _in, _ni, _np); _ni += _np; if (loops) _gen++; } _np = 0; }

    public void Open(Node root)
    {
        var g = new AudioStreamGenerator { MixRate = SR, BufferLength = .25f }; _node = new AudioStreamPlayer { Stream = g, Bus = "Master", Name = "声音" }; root.AddChild(_node); _node.Play(); _pb = (AudioStreamGeneratorPlayback)_node.GetStreamPlayback(); _cap = _pb.GetFramesAvailable(); _stop = false; _th = new Thread(Run) { IsBackground = true, Priority = System.Threading.ThreadPriority.AboveNormal, Name = "混音" }; _th.Start();
    }
    public void Close() { if (_th == null) return; _stop = true; _th.Join(); _th = null; _pb = null; _node.Stop(); _node.QueueFree(); _node = null; }
    void Run()
    {
        var L = new float[BL]; var R = new float[BL]; var o = new Godot.Vector2[BL]; int keep = 2048; int s0 = 0; long calm = 0;          // 先存四十多毫秒；断过就多存一点
        while (!_stop)
        {
            while (_cap - _pb.GetFramesAvailable() < keep && !_stop) { Block(L, R); for (int i = 0; i < BL; i++) o[i] = new Godot.Vector2(L[i], R[i]); if (!_pb.PushBuffer(o)) break; }
            int s = _pb.GetSkips(); if (s > s0) { if (calm++ > 0) { keep = Math.Min(keep + BL, 6144); Skips += s - s0; } s0 = s; } Thread.Sleep(4);
        }
    }

    // ---- 混音线程 ----
    static void Coef(ref V v) { double w = Math.Tau * Math.Min(v.Lp, SR * .45) / SR, c = Math.Cos(w), al = Math.Sin(w) / 2.07, a0 = 1 / (1 + al); v.b1 = (float)((1 - c) * a0); v.b0 = v.b1 * .5f; v.a1 = (float)(-2 * c * a0); v.a2 = (float)((1 - al) * a0); }   // Q 1.035，就是 WebAudio 的 0.3 分贝
    void Take()
    {
        lock (_lk)
        {
            int gen = _gen; for (int i = 0; i < _ni; i++)
            {
                ref var c = ref _in[i]; if (c.Key != 0)
                {
                    int f = -1, at = -1; for (int k = NV; k < Slots; k++) { if (_v[k].St == 0) { if (f < 0) f = k; } else if (_v[k].Key == c.Key && _v[k].St == 2) { at = k; break; } }
                    if (at >= 0 && _v[at].C != c.C) { _v[at].St = 3; _v[at].Fade = .35f; at = -1; } if (at < 0) { if (f < 0) { Dropped++; continue; } ref var n = ref _v[f]; n = default; n.C = c.C; n.Key = c.Key; n.St = 2; n.Rate = c.Rate; n.Pan = c.Pan; n.Lp = c.Lp; n.Wet = c.Wet; n.P = (c.Key * 7919 & 0xffff) / 65536.0 * (c.C.D.Length - 2); Coef(ref n); Started++; at = f; }
                    ref var v = ref _v[at]; v.GT = c.Gain; v.PanT = c.Pan; v.LpT = c.Lp; v.WetT = c.Wet; v.RateT = c.Rate; v.Bus = c.Bus; v.Gen = gen;
                }
                else { int f = -1; for (int k = 0; k < NV; k++) if (_v[k].St == 0) { f = k; break; } if (f < 0) { Dropped++; continue; } ref var v = ref _v[f]; v = default; v.C = c.C; v.St = 1; v.Delay = (int)(c.Delay * SR); v.G = c.Gain; v.Pan = c.Pan; v.Lp = c.Lp; v.Wet = c.Wet; v.Rate = c.Rate; v.Bus = c.Bus; v.Pri = c.Pri; }
            }
            _ni = 0; for (int k = NV; k < Slots; k++) if (_v[k].St == 2 && _v[k].Gen != gen) { _v[k].St = 3; _v[k].Fade = .5f; }
        }
    }
    // 名额满了：挤掉听起来最轻的一个；新来的比它还轻就不放
    bool Room(int self)
    {
        ref var n = ref _v[self]; if (_live < (n.Pri ? CapPri : Cap)) return true; int q = -1; float m = n.G * .9f; for (int k = 0; k < NV; k++) if (_v[k].St == 2) { float l = _v[k].Lvl * (_v[k].Pri ? 2 : 1); if (l < m) { m = l; q = k; } }
        Dropped++; if (q < 0) return false; _v[q].St = 3; _v[q].Fade = .012f; return true;
    }

    // 算一块。L、R 各 BL 个采样
    public void Block(float[] L, float[] R)
    {
        long t0 = Stopwatch.GetTimestamp(); Take(); Array.Clear(_acc); int live = 0;
        for (int i = 0; i < Slots; i++)
        {
            ref var v = ref _v[i]; if (v.St == 0) continue; int a = 0; if (v.St == 1) { if (v.Delay >= BL) { v.Delay -= BL; continue; } if (!Room(i)) { v.St = 0; continue; } a = v.Delay; v.Delay = 0; v.St = 2; v.Lvl = v.G; Coef(ref v); Started++; _live++; }
            live++; float g0 = v.G, g1 = g0; if (v.Key != 0) { float k = 1 - MathF.Exp(-BL / (SR * .13f)); g1 = v.St == 3 ? g0 : g0 + (v.GT - g0) * k; v.Pan += (v.PanT - v.Pan) * k; v.Wet += (v.WetT - v.Wet) * k; v.Rate += (v.RateT - v.Rate) * k * .7f; if (MathF.Abs(v.LpT - v.Lp) > v.Lp * .02f) { v.Lp += (v.LpT - v.Lp) * k; Coef(ref v); } }
            if (v.St == 3) { if (v.F0 == 0) v.F0 = g0 + 1e-6f; g1 = MathF.Max(0, g0 - v.F0 * BL / SR / v.Fade); } float b = Vol[(int)v.Bus], ang = (v.Pan + 1) * MathF.PI / 4, cl = MathF.Cos(ang) * b, cr = MathF.Sin(ang) * b, cw = v.Wet * b; v.G = g1; Put(i, a, g0, g1, cl, cr, cw);
        }
        if (_nl > 0) Batch(); Sum(); _live = live; _rv.Run(_w, _l, _r, .5f); _gl.Run(_l, _r, L, R, Pre); for (int i = 0; i < BL; i++) { float p = MathF.Max(MathF.Abs(L[i]), MathF.Abs(R[i])); if (p > Peak) Peak = p; if (p >= 1) Clipped++; }
        Ms += ((float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds - Ms) * .03f;
    }
    // 取一个声音这一块的采样放进自己那一道；位置用 32.32 定点，先算好能连着取几个，里头就不用判断边界
    unsafe void Put(int slot, int a, float g0, float g1, float cl, float cr, float cw)
    {
        ref var v = ref _v[slot]; int n = _nl++, i = 0; _lane[n] = slot; var d = v.C.D; int len = d.Length; ulong inc = (ulong)Math.Max(1, (double)v.Rate * v.C.Sr / SR * 4294967296.0), ph = (ulong)(v.P * 4294967296.0), top = (ulong)(len - 1) << 32; bool lp = v.C.Loop && v.Key != 0, end = false;
        fixed (short* s = d) fixed (float* xb = _xb)
        {
            float* x = xb + n; for (; i < a; i++, x += W8) *x = 0;
            while (i < BL)
            {
                if (ph < top) { int m = (int)Math.Min((ulong)(BL - i), (top - ph + inc - 1) / inc); i += m; for (; m > 0; m--, x += W8, ph += inc) { short* q = s + (ph >> 32); int s0 = q[0]; *x = s0 + (q[1] - s0) * ((int)((uint)ph >> 1) * 4.656612873e-10f); } continue; }
                if (!lp) { end = true; for (; i < BL; i++, x += W8) *x = 0; break; }
                if (ph >= top + (1UL << 32)) { ph -= top + (1UL << 32); continue; } int e = s[len - 1]; *x = e + (s[0] - e) * ((int)((uint)ph >> 1) * 4.656612873e-10f); i++; x += W8; ph += inc;       // 接缝：最后一个和第一个之间
            }
        }
        v.P = ph / 4294967296.0; _done[n] = end; var p = _par; p[n] = v.b0 / 32768; p[W8 + n] = v.b1 / 32768; p[W8 * 2 + n] = v.a1; p[W8 * 3 + n] = v.a2; p[W8 * 4 + n] = v.z1; p[W8 * 5 + n] = v.z2; p[W8 * 6 + n] = g0; p[W8 * 7 + n] = (g1 - g0) / BL; p[W8 * 8 + n] = cl; p[W8 * 9 + n] = cr; p[W8 * 10 + n] = cw; if (_nl == W8) Batch();
    }
    // 八道一起过低通、乘音量、加进总和。滤波每个采样要等上一个，八个声音并排等就不浪费
    unsafe void Batch()
    {
        for (int j = _nl; j < W8; j++) for (int k = 0; k < NP; k++) _par[k * W8 + j] = 0;
        fixed (float* p = _par, xb = _xb, ac = _acc)
        {
            Vector256<float> b0 = Vector256.Load(p), b1 = Vector256.Load(p + W8), a1 = Vector256.Load(p + W8 * 2), a2 = Vector256.Load(p + W8 * 3), z1 = Vector256.Load(p + W8 * 4), z2 = Vector256.Load(p + W8 * 5), g = Vector256.Load(p + W8 * 6), dg = Vector256.Load(p + W8 * 7), cl = Vector256.Load(p + W8 * 8), cr = Vector256.Load(p + W8 * 9), cw = Vector256.Load(p + W8 * 10), pk = Vector256<float>.Zero, tiny = Vector256.Create(1e-12f);
            float* o = ac; for (float* x = xb, e = xb + BL * W8; x < e; x += W8, o += W8 * 3)
            {
                var s = Vector256.Load(x) + tiny; var bs = b0 * s; var y = bs + z1; z1 = b1 * s - a1 * y + z2; z2 = bs - a2 * y; var q = y * g; g += dg; pk = Vector256.Max(pk, Vector256.Abs(q));
                (Vector256.Load(o) + q * cl).Store(o); (Vector256.Load(o + W8) + q * cr).Store(o + W8); (Vector256.Load(o + W8 * 2) + q * cw).Store(o + W8 * 2);
            }
            z1.Store(p + W8 * 4); z2.Store(p + W8 * 5); pk.Store(p);
        }
        for (int j = 0; j < _nl; j++) { ref var v = ref _v[_lane[j]]; v.z1 = _par[W8 * 4 + j]; v.z2 = _par[W8 * 5 + j]; v.Lvl = MathF.Max(_par[j], v.Lvl * .7f); if (_done[j] || v.St == 3 && v.G <= 0 || v.Key == 0 && v.Lvl < 5e-5f) { v.St = 0; v.C = null; } }
        _nl = 0;
    }
    unsafe void Sum() { fixed (float* ac = _acc) { float* o = ac; for (int i = 0; i < BL; i++, o += W8 * 3) { _l[i] = Vector256.Sum(Vector256.Load(o)); _r[i] = Vector256.Sum(Vector256.Load(o + W8)); _w[i] = Vector256.Sum(Vector256.Load(o + W8 * 2)); } } }

    // 卷积混响：降到 22050 赫兹，256 点一段的频域卷积；延迟正好藏在回声开头那 30 毫秒空白里
    sealed class Verb
    {
        const int N = BL / 2, F = N * 2, SR2 = SR / 2; readonly int _p; readonly float[] _hr, _hi, _xr, _xi, _ar = new float[F], _ai = new float[F], _in = new float[F], _cos = new float[F / 2], _sin = new float[F / 2]; readonly int[] _rev = new int[F]; int _k; float _x1, _x2, _y1, _y2, _u1, _u2, _v1, _v2, _pl, _pr; readonly float[] _q = new float[6];
        public Verb()
        {
            for (int s = 0; s < 2; s++) { double o = Math.Tau * 8000 / SR, c = Math.Cos(o), al = Math.Sin(o) / (s == 0 ? 1.0824 : 2.6131), a0 = 1 + al; _q[s * 3] = (float)((1 - c) / 2 / a0); _q[s * 3 + 1] = (float)(-2 * c / a0); _q[s * 3 + 2] = (float)((1 - al) / a0); }   // 八千赫兹四阶低通，防止降采样时高频折下来
            for (int i = 0; i < F / 2; i++) { _cos[i] = MathF.Cos(MathF.Tau * i / F); _sin[i] = -MathF.Sin(MathF.Tau * i / F); } int lg = BitOperations.Log2(F); for (int i = 0; i < F; i++) { int r = 0; for (int b = 0; b < lg; b++) r |= (i >> b & 1) << lg - 1 - b; _rev[i] = r; }
            var l = new Syn(7001).impulse(SR2, 0); var q = new Syn(7002).impulse(SR2, 1); int n = l.Length - N; _p = (n + N - 1) / N; _hr = new float[_p * F]; _hi = new float[_p * F]; _xr = new float[_p * F]; _xi = new float[_p * F]; for (int j = 0; j < _p; j++) { Array.Clear(_ar); Array.Clear(_ai); for (int i = 0; i < N && j * N + i < n; i++) { _ar[i] = l[N + j * N + i]; _ai[i] = q[N + j * N + i]; } Fft(_ar, _ai); Array.Copy(_ar, 0, _hr, j * F, F); Array.Copy(_ai, 0, _hi, j * F, F); }
        }
        void Fft(float[] r, float[] m)
        {
            for (int i = 0; i < F; i++) { int j = _rev[i]; if (j > i) { (r[i], r[j]) = (r[j], r[i]); (m[i], m[j]) = (m[j], m[i]); } }
            for (int h = 1; h < F; h *= 2) { int st = F / 2 / h; for (int k = 0; k < h; k++) { float c = _cos[k * st], s = _sin[k * st]; for (int i = k; i < F; i += h * 2) { int j = i + h; float tr = r[j] * c - m[j] * s, ti = r[j] * s + m[j] * c; r[j] = r[i] - tr; m[j] = m[i] - ti; r[i] += tr; m[i] += ti; } } }
        }
        // w 单声道送进来的，结果乘 g 加到 l、r 上
        public void Run(float[] w, float[] l, float[] r, float g)
        {
            Array.Copy(_in, N, _in, 0, N); float b0 = _q[0], a1 = _q[1], a2 = _q[2], c0 = _q[3], d1 = _q[4], d2 = _q[5];
            for (int i = 0; i < BL; i++) { float x = w[i] + 1e-12f, y = b0 * (x + 2 * _x1 + _x2) - a1 * _y1 - a2 * _y2; _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y; float z = c0 * (y + 2 * _u1 + _u2) - d1 * _v1 - d2 * _v2; _u2 = _u1; _u1 = y; _v2 = _v1; _v1 = z; if ((i & 1) == 0) _in[N + (i >> 1)] = z; }
            Array.Copy(_in, _ar, F); Array.Clear(_ai); Fft(_ar, _ai); if (--_k < 0) _k = _p - 1; Array.Copy(_ar, 0, _xr, _k * F, F); Array.Copy(_ai, 0, _xi, _k * F, F); Array.Clear(_ar); Array.Clear(_ai); int W = Vector<float>.Count;
            for (int j = 0; j < _p; j++) { int x = (_k + j) % _p * F, h = j * F; for (int i = 0; i < F; i += W) { var xr = new Vector<float>(_xr, x + i); var xi = new Vector<float>(_xi, x + i); var hr = new Vector<float>(_hr, h + i); var hi = new Vector<float>(_hi, h + i); (new Vector<float>(_ar, i) + xr * hr - xi * hi).CopyTo(_ar, i); (new Vector<float>(_ai, i) + xr * hi + xi * hr).CopyTo(_ai, i); } }
            for (int i = 0; i < F; i++) _ai[i] = -_ai[i]; Fft(_ar, _ai); float k = g / F; for (int i = 0; i < N; i++) { float a = _ar[N + i] * k, b = -_ai[N + i] * k; l[i * 2] += (_pl + a) * .5f; r[i * 2] += (_pr + b) * .5f; l[i * 2 + 1] += a; r[i * 2 + 1] += b; _pl = a; _pr = b; }
        }
    }

    // 总线：压缩（−20 分贝起，2.6:1，软拐弯，快压慢放）把远近的声音拢在一起，再补回音量；最后限幅，提前一点收，不削顶
    sealed class Glue
    {
        const int S = 16, LA = 5; const float Ceil = .90f, Make = 2.11f; float _db, _g = 1, _rel = 1, _gg = 1; readonly float[] _dl = new float[S * (LA + 1)], _dr = new float[S * (LA + 1)], _rq = new float[LA + 2], _mn = new float[LA]; public float Red;
        public Glue() { Array.Fill(_rq, 1); Array.Fill(_mn, 1); }
        static float Curve(float x) { const float T = -13, K = 14, R = 1 / 2.6f - 1; float o = x - T; return 2 * o <= -K ? 0 : 2 * o >= K ? R * o : R * (o + K / 2) * (o + K / 2) / (2 * K); }   // 该降多少分贝
        public void Run(float[] l, float[] r, float[] L, float[] R, float pre)
        {
            const float ka = 1 - .9556f, kr = .00181f, kl = .0040f; for (int b = 0; b < BL; b += S)                                    // 每 16 个采样（.36 毫秒）更新一次：起 8 毫秒，放 200 毫秒，限幅放 90 毫秒
            {
                float p = 1e-6f; for (int i = b; i < b + S; i++) p = MathF.Max(p, MathF.Max(MathF.Abs(l[i]), MathF.Abs(r[i]))); float t = Curve(20 * MathF.Log10(p * pre)); _db += (t - _db) * (t < _db ? ka : kr); float g = MathF.Pow(10, _db / 20) * Make * pre, dg = (g - _g) / S, q = 0;
                // 压缩后的样本先进延迟线
                Array.Copy(_dl, S, _dl, 0, S * LA); Array.Copy(_dr, S, _dr, 0, S * LA); for (int i = 0; i < S; i++) { _g += dg; float x = l[b + i] * _g, y = r[b + i] * _g; _dl[S * LA + i] = x; _dr[S * LA + i] = y; q = MathF.Max(q, MathF.Max(MathF.Abs(x), MathF.Abs(y))); }
                Array.Copy(_rq, 1, _rq, 0, LA + 1); _rq[LA + 1] = q > Ceil ? Ceil / q : 1; float m = 1; for (int i = 0; i < _rq.Length; i++) m = MathF.Min(m, _rq[i]); _rel = MathF.Min(m, _rel + (1 - _rel) * kl); Array.Copy(_mn, 1, _mn, 0, LA - 1); _mn[LA - 1] = _rel; float a = 0; for (int i = 0; i < LA; i++) a += _mn[i]; a /= LA;
                float gg = _gg, d = (a - _gg) / S; for (int i = 0; i < S; i++) { gg += d; L[b + i] = _dl[i] * gg; R[b + i] = _dr[i] * gg; } _gg = a;
            }
            Red = _db;
        }
    }
}
