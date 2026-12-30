using System;

namespace Era.View;

// 声音合成：全部由程序算出波形，没有录音文件。照网页版 synth.js 逐个移植，常数一个不改。
// 每个实例带自己的随机数，所以能多线程同时算，同一个种子每次得到一样的声音
public sealed partial class Syn
{
    public const int HI = 44100, LO = 22050; const float W2 = MathF.Tau, PI = MathF.PI; uint _s;
    public Syn(uint seed) { _s = seed * 2654435761u ^ 0x9E3779B9u; if (_s == 0) _s = 1; for (int i = 0; i < 4; i++) Next(); }
    uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
    float R() => (Next() >> 8) * (1f / 16777216f); float N() => R() * 2 - 1; float rr(float a, float b) => a + (b - a) * R(); float gs() => R() + R() + R() + R() - 2; T Pick<T>(T[] a) => a[(int)(R() * a.Length)];
    static float exp(float x) => MathF.Exp(x); static float sin(float x) => MathF.Sin(x); static float cos(float x) => MathF.Cos(x); static float min(float a, float b) => MathF.Min(a, b); static float max(float a, float b) => MathF.Max(a, b); static float tanh(float x) => MathF.Tanh(x); static float sqrt(float x) => MathF.Sqrt(x);
    static float cl(float x, float a, float b) => x < a ? a : x > b ? b : x; static float lerp(float a, float b, float t) => a + (b - a) * t; static float sw(float x) { x = cl(x, 0, 1); return x * x * (3 - 2 * x); } static float S(double p) => MathF.Sin(W2 * (float)(p - Math.Floor(p)));
    static float[] mk(float T, int sr) => new float[(int)(T * sr)];

    // ---------- 零件 ----------
    // 双二阶滤波，就地。l 低通 h 高通 b 带通 p 峰
    static float[] bq(float[] d, int sr, char ty, float f, float q = .707f, float g = 0)
    {
        f = min(f, sr * .45f); double w = W2 * f / sr, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), A = Math.Pow(10, g / 40), b0, b1, b2, a0 = 1 + al, a1 = -2 * c, a2 = 1 - al;
        if (ty == 'l') { b0 = b2 = (1 - c) / 2; b1 = 1 - c; } else if (ty == 'h') { b0 = b2 = (1 + c) / 2; b1 = -1 - c; } else if (ty == 'b') { b0 = al; b1 = 0; b2 = -al; } else { b0 = 1 + al * A; b1 = a1; b2 = 1 - al * A; a0 = 1 + al / A; a2 = 1 - al / A; }
        b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0; double x1 = 0, x2 = 0, y1 = 0, y2 = 0; for (int i = 0; i < d.Length; i++) { double x = d[i], y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; d[i] = (float)y; } return d;
    }
    // 截止频率随时间变化的低通（两级）
    static float[] slp(float[] d, int sr, Func<float, float> fn) { float a = 0, b = 0, k = 0; for (int i = 0; i < d.Length; i++) { if ((i & 31) == 0) k = 1 - exp(-W2 * min(fn((float)i / sr), sr * .4f) / sr); a += k * (d[i] - a); b += k * (a - b); d[i] = b; } return d; }
    static float[] slp(float[] d, int sr, float f) => slp(d, sr, _ => f);
    float[] nz(float T, int sr, Func<float, float> e) { var d = mk(T, sr); float q = 1f / sr; for (int i = 0; i < d.Length; i++) d[i] = N() * e(i * q); return d; }
    float[] nz(float T, int sr) { var d = mk(T, sr); for (int i = 0; i < d.Length; i++) d[i] = N(); return d; }
    // 正弦下滑：相位积分，避免啁啾伪音
    static float[] tone(float[] d, int sr, float f0, float f1, float tf, float dec, float g, float t0 = 0, float att = .0008f) { double p = 0; int s = (int)(t0 * sr); for (int i = s; i < d.Length; i++) { float t = (float)(i - s) / sr; p += (f1 + (f0 - f1) * exp(-t / tf)) / sr; float e = exp(-t / dec); if (e < 1e-4f) break; d[i] += S(p) * e * min(1, t / att) * g; } return d; }
    static float[] add(float[] d, float[] s, float at, float g = 1, float rate = 1) { int o = (int)at; for (int i = Math.Max(0, -o), n = Math.Min((int)((s.Length - 2) / rate), d.Length - o); i < n; i++) { float x = i * rate; int k = (int)x; d[o + i] += (s[k] + (s[k + 1] - s[k]) * (x - k)) * g; } return d; }
    static float[] wrapAdd(float[] d, float[] s, float at, float g = 1, float rate = 1) { int n = d.Length, a = (int)at; for (int i = 0, m = (int)((s.Length - 2) / rate); i < m; i++) { float x = i * rate; int k = (int)x; d[(a + i) % n] += (s[k] + (s[k + 1] - s[k]) * (x - k)) * g; } return d; }
    static float peak(float[] d) { float m = 0; foreach (float v in d) m = max(m, MathF.Abs(v)); return m; }
    static float[] norm(float[] d, float g = .9f) { float m = peak(d); if (m == 0) m = 1; g /= m; for (int i = 0; i < d.Length; i++) d[i] *= g; return d; }
    static float[] sat(float[] d, float k) { float n = 1 / tanh(k); for (int i = 0; i < d.Length; i++) d[i] = tanh(d[i] * k) * n; return d; }
    static float[] fade(float[] d, int sr, float a = .002f, float b = .03f) { int na = (int)(a * sr), nb = Math.Min(d.Length, (int)(b * sr)); for (int i = 0; i < na; i++) d[i] *= (float)i / na; for (int i = 0; i < nb; i++) d[d.Length - 1 - i] *= (float)i / nb; return d; }
    static float[] rmsTo(float[] d, float g) { double s = 0; foreach (float v in d) s += v * v; s = Math.Sqrt(s / d.Length); if (s == 0) s = 1; float k = (float)(g / s); for (int i = 0; i < d.Length; i++) d[i] = tanh(d[i] * k); return d; }
    // 循环用：首尾叠化。eq 等功率
    static float[] lp(float[] d, int sr, float f = .6f, bool eq = true) { int n = (int)(f * sr); var o = d[..^n]; for (int i = 0; i < n; i++) { float t = (float)i / n; o[i] = o[i] * (eq ? sqrt(t) : t) + d[d.Length - n + i] * (eq ? sqrt(1 - t) : 1 - t); } return o; }
    void crackle(float[] k, int n, float g) { for (int i = 0; i < n; i++) k[i] += (1 - 2f * i / n) * g; }                    // 开头那一下激波
    void wob(float[] b, int every, float lo, float hi, float sp) { float m = 1, mt = 1; for (int i = 0; i < b.Length; i++) { if (i % every == 0) mt = rr(lo, hi); m += (mt - m) * sp; b[i] *= m; } } // 响度慢慢乱晃，像滚雷

    // ---------- 枪炮 ----------
    float[] musket() // 先是火镰一击与引药“嗤”，再是主爆
    {
        int sr = HI; var d = mk(.62f, sr); float t0 = .042f + R() * .02f; int s = (int)(t0 * sr); var fz = nz(t0 + .02f, sr, t => .10f * sw(t / t0) * (1 + .6f * N()) + .32f * exp(-t / .0016f)); bq(fz, sr, 'h', 2600); add(d, fz, 0, .8f);
        var k = nz(.6f, sr, t => 1.25f * exp(-t / .0035f) + .85f * exp(-t / .020f) + .26f * exp(-t / .085f)); float fc = rr(5600, 8200); slp(k, sr, t => 1050 * exp(-t / .4f) + fc * exp(-t / .020f)); bq(k, sr, 'p', rr(620, 900), .9f, 6); crackle(k, (int)(sr * .0013f), 1.5f); add(d, k, s);
        tone(d, sr, rr(260, 320), rr(100, 124), .012f, rr(.026f, .038f), .88f, t0); tone(d, sr, rr(560, 700), rr(240, 300), .006f, .016f, .5f, t0);
        for (int j = 0; j < 4; j++) add(d, slp(nz(.12f, sr, t => exp(-t / .03f)), sr, _ => rr(900, 1700)), s + sr * rr(.04f, .2f), .12f * exp(-j * .4f)); bq(d, sr, 'h', 70); return fade(norm(sat(d, 2.1f)), sr, .001f, .08f);
    }
    float[] musketFar()
    {
        int sr = LO; var d = mk(1.1f, sr); var k = nz(1.05f, sr, t => min(1, t / .002f) * (exp(-t / .018f) + .30f * exp(-t / .10f) + .12f * exp(-t / .28f))); slp(k, sr, t => 620 + 2300 * exp(-t / .06f)); bq(k, sr, 'p', rr(420, 620), .9f, 5); add(d, k, 60, 1.9f); tone(d, sr, 220, rr(98, 120), .02f, .045f, .75f, .003f, .002f);
        for (int j = 0; j < 6; j++) add(d, slp(nz(.25f, sr, t => min(1, t / .01f) * exp(-t / .06f)), sr, _ => rr(600, 1200)), sr * rr(.06f, .6f), .22f * exp(-j * .33f)); bq(d, sr, 'h', 90); return fade(norm(sat(d, 1.4f)), sr, .001f, .15f);
    }
    // 一片排枪：远处分不出单发，只听见一阵噼啪滚过去
    float[] rattle() { var far = new float[5][]; for (int i = 0; i < 5; i++) far[i] = musketFar(); int sr = LO; var d = mk(2.2f, sr); for (int i = 0; i < 30; i++) { float u = R(); add(d, far[i % 5], sr * (.02f + .95f * u * u), rr(.35f, 1), rr(.86f, 1.2f)); } return fade(norm(sat(d, 1.2f)), sr, .001f, .3f); }
    float[] cannon()
    {
        int sr = HI; var d = mk(3, sr); var c = nz(.4f, sr, t => 1.2f * exp(-t / .006f) + .55f * exp(-t / .035f) + .12f * exp(-t / .14f)); slp(c, sr, t => 260 + 7800 * exp(-t / .022f)); crackle(c, (int)(sr * .003f), 1.6f); add(d, c, 0, 1);
        tone(d, sr, rr(125, 150), rr(40, 47), .05f, rr(.24f, .32f), 1.25f, .001f, .002f); tone(d, sr, rr(210, 260), rr(78, 94), .03f, .10f, .75f, .001f); var b = nz(3, sr, t => min(1, t / .012f) * (1.5f * exp(-t / .22f) + .42f * exp(-t / .85f))); slp(b, sr, t => 130 + 900 * exp(-t / .17f)); wob(b, 1024, .45f, 1.5f, .0012f); add(d, b, 0, 3.6f); bq(d, sr, 'p', 210, .8f, 6); bq(d, sr, 'h', 38); return fade(norm(sat(d, 2.6f)), sr, .0005f, .5f);
    }
    float[] cannonFar()
    {
        int sr = LO; var d = mk(4.2f, sr); var b = nz(4.2f, sr, t => min(1, t / .02f) * (1.5f * exp(-t / .20f) + .26f * exp(-t / .85f))); slp(b, sr, t => 110 + 520 * exp(-t / .22f)); wob(b, 1500, .25f, 1.8f, .0011f); add(d, b, 0, 5); tone(d, sr, 110, rr(52, 62), .07f, .26f, .8f, .004f, .012f);
        foreach (float e in (float[])[.42f, .9f, 1.5f]) add(d, slp(nz(.8f, sr, t => min(1, t / .05f) * exp(-t / .2f)), sr, 170), sr * (e + R() * .2f), exp(-e * 1.1f)); bq(d, sr, 'p', 190, .8f, 6); bq(d, sr, 'h', 42); return fade(norm(sat(d, 1.8f)), sr, .001f, .9f);
    }
    // 会移动的共振：b0 b1 是起止频率，q 越大越尖
    static void reso(float[] d, float[] o, int sr, Func<float, float> f, float q, Func<float, float, float, float> mix) { float a = 0, b = 0; for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, w = W2 * f(t) / sr, r = exp(-w / q), y = 2 * r * cos(w) * a - r * r * b + d[i] * (1 - r); b = a; a = y; o[i] = mix(t, y, w); } }
    float[] ball() { int sr = LO; float T = 1.15f; var d = nz(T, sr); var o = mk(T, sr); double p = 0; reso(d, o, sr, t => lerp(1150, 560, sw((t - .35f) / .5f)), 9, (t, y, w) => { float x = (t - .62f) / .20f; p += w / W2 * .55f; return (y * 2.2f + S(p) * .10f * (1 + .5f * sin(t * 190))) * exp(-x * x); }); return norm(o); }
    float[] zip() { int sr = HI; var d = nz(.24f, sr); var o = mk(.24f, sr); float f0 = rr(3600, 5200), f1 = rr(1500, 2300); reso(d, o, sr, t => lerp(f0, f1, sw(t / .2f)), 16, (t, y, _) => y * sw(t / .05f) * exp(-max(0, t - .06f) / .045f)); return norm(o); }
    float[] dirt() { int sr = LO; var d = mk(1.5f, sr); tone(d, sr, 140, 58, .03f, .08f, .9f, 0, .002f); add(d, slp(nz(.6f, sr, t => exp(-t / .05f) + .25f * exp(-t / .2f)), sr, t => 380 + 2400 * exp(-t / .05f)), 0, 1.7f); for (int i = 0; i < 34; i++) { float t = .18f + R(), g = rr(.05f, .3f) * exp(-(t - .18f) * 1.7f); add(d, slp(nz(.05f, sr, u => exp(-u / .008f)), sr, _ => rr(500, 1800)), sr * t, g * 2); } return fade(norm(sat(d, 1.6f)), sr, .001f, .2f); }

    // ---------- 金木相击 ----------
    float[] modal(int sr, float T, (float f, float a, float dc)[] ms, float ck, float ch) { var d = mk(T, sr); foreach (var (f, a, dc) in ms) { float p = R(); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, e = exp(-t / dc); if (e < 1e-3f) break; d[i] += S((double)f * t + p) * a * e * min(1, t / .0004f); } } var k = nz(.03f, sr, t => exp(-t / ck)); bq(k, sr, 'h', ch); return add(d, k, 0, .9f); }
    static readonly float[] MStl = [1, 1.47f, 2.09f, 2.56f, 3.39f, 4.1f, 5.3f], MSab = [1, 1.83f, 2.77f, 3.6f, 4.9f, 6.3f, 7.7f], MWood = [1, 2.3f, 3.9f, 5.6f];
    float[] steel() { float b = rr(1350, 2100); var m = new (float, float, float)[7]; for (int i = 0; i < 7; i++) m[i] = (b * MStl[i] * rr(.97f, 1.03f), rr(.4f, 1) * (i < 2 ? .7f : 1), rr(.018f, .075f) / (1 + i * .12f)); return fade(norm(modal(HI, .32f, m, .0022f, 2200)), HI, .0003f, .05f); }
    float[] sabre() { float b = rr(900, 1300); var m = new (float, float, float)[7]; for (int i = 0; i < 7; i++) m[i] = (b * MSab[i] * rr(.98f, 1.02f), rr(.35f, 1) * (i < 1 ? .4f : 1), rr(.09f, .24f) / (1 + i * .18f)); return fade(norm(modal(HI, .75f, m, .003f, 2600)), HI, .0003f, .12f); }
    float[] wood() { float b = rr(290, 430); var m = new (float, float, float)[4]; for (int i = 0; i < 4; i++) m[i] = (b * MWood[i] * rr(.95f, 1.05f), 1 / (1 + i * .6f), rr(.012f, .028f) / (1 + i * .3f)); return fade(norm(modal(HI, .2f, m, .0018f, 700)), HI, .0003f, .04f); }
    // 通条抽送：金属刮擦上滑或下滑，末尾一声轻响
    float[] rod(bool up) { int sr = HI; float T = .34f; var d = nz(T, sr, t => sw(t / .05f) * sw((T - t) / .06f) * (.7f + .3f * sin(t * 820))); var o = mk(T + .1f, sr); reso(d, o, sr, t => up ? lerp(2100, 4300, t / T) : lerp(4200, 1900, t / T), 14, (_, y, _) => y); norm(o, .5f); add(o, steel(), T * sr * (up ? .9f : .95f), .35f); return fade(norm(o), sr); }
    float[] flesh() { int sr = LO; var d = mk(.34f, sr); tone(d, sr, 170, 84, .02f, .035f, .8f, 0, .002f); add(d, slp(nz(.2f, sr, t => exp(-t / .028f)), sr, t => 300 + 1600 * exp(-t / .02f)), 0, 1.1f); add(d, bq(nz(.12f, sr, t => sw(t / .02f) * exp(-t / .03f)), sr, 'b', 2600, 1.2f), sr * .02f, .5f); return fade(norm(sat(d, 1.5f)), sr); }
    float[] body() { int sr = LO; var d = mk(.75f, sr); foreach (var (t, g) in ((float, float)[])[(0, 1), (.10f + R() * .06f, .6f), (.24f + R() * .1f, .3f)]) { tone(d, sr, 130, 68, .03f, .05f, .7f * g, t, .004f); add(d, slp(nz(.3f, sr, u => exp(-u / .05f)), sr, u => 300 + 1300 * exp(-u / .04f)), sr * t, 1.5f * g); } add(d, steel(), sr * (.12f + R() * .1f), .07f, HI / sr); add(d, wood(), sr * (.10f + R() * .1f), .12f, HI / sr); return fade(norm(sat(d, 1.3f)), sr); }
    float[] horseFall() { int sr = LO; var d = mk(1.3f, sr); foreach (var (t, g) in ((float, float)[])[(0, 1), (.13f, .7f), (.34f, .8f), (.62f, .35f)]) { tone(d, sr, 110, 52, .05f, .10f, .8f * g, t, .006f); add(d, slp(nz(.5f, sr, u => exp(-u / .09f)), sr, u => 220 + 1000 * exp(-u / .07f)), sr * t, 1.9f * g); } return fade(norm(sat(d, 1.6f)), sr, .002f, .2f); }

    // ---------- 脚步与马蹄 ----------
    float[] footfall(int sr, bool run) { var d = mk(.16f, sr); tone(d, sr, rr(120, 165), 86, .02f, .016f, run ? .5f : .3f, 0, .002f); add(d, slp(nz(.12f, sr, t => exp(-t / .018f)), sr, t => 480 + rr(1300, 2200) * exp(-t / .02f)), 0, .95f); add(d, bq(nz(.13f, sr, t => sw(t / .012f) * exp(-t / .032f)), sr, 'b', rr(2300, 3800), .8f), sr * .004f, .42f); return d; }
    void kit(int sr, float[] d, int n, float T, float g) { for (int i = 0; i < n; i++) { float t = R() * T, k = R(); var s = k < .5f ? bq(nz(.03f, sr, u => exp(-u / .004f)), sr, 'b', rr(2500, 6000), 5) : k < .8f ? slp(nz(.05f, sr, u => exp(-u / .009f)), sr, _ => rr(500, 1100)) : bq(nz(.09f, sr, u => sw(u / .03f) * exp(-u / .03f)), sr, 'b', rr(900, 2000), 1); wrapAdd(d, s, t * sr, g * rr(.3f, 1)); } }
    // 一个连同时落脚：几十只脚，前后差几十毫秒，带枪件和弹盒的碰响
    float[] tramp() { int sr = LO; var d = mk(.42f, sr); for (int i = 0; i < 40; i++) add(d, footfall(sr, false), max(0, (.075f + gs() * .030f) * sr), rr(.3f, 1), rr(.8f, 1.2f)); kit(sr, d, 9, .2f, .9f); return fade(norm(sat(d, 1.1f)), sr, .002f, .08f); }
    float[] runLoop() { int sr = LO; float T = 2.8f; var d = mk(T, sr); for (int m = 0; m < 13; m++) { float p = R() * .35f, g = rr(.35f, 1); for (int k = 0; k < 8; k++) wrapAdd(d, footfall(sr, true), (p + k * .35f + gs() * .016f + T) % T * sr, g * rr(.8f, 1.1f), rr(.8f, 1.2f)); } kit(sr, d, 60, T, 1); return rmsTo(d, .17f); }
    float[] hoof(int sr, float h) { var d = mk(.2f, sr); tone(d, sr, rr(135, 175), rr(72, 90), .02f, .026f, .72f * h, 0, .0015f); add(d, slp(nz(.15f, sr, t => exp(-t / .022f)), sr, t => 330 + rr(1100, 1800) * exp(-t / .02f)), 0, 1.35f * h); tone(d, sr, rr(400, 560), rr(300, 380), .01f, .013f, .42f * h, .001f); add(d, bq(nz(.16f, sr, t => sw(t / .02f) * exp(-t / .04f)), sr, 'b', rr(1800, 3200), .8f), sr * .006f, .34f * h); return d; }
    // 马群：每匹马各有相位，蹄序按步态：慢步四拍、快步两拍、跑步三拍带腾空
    float[] herd(float st, int k, float[] beats, int n, float h, int jig) { int sr = LO; float T = st * k; var d = mk(T, sr); for (int m = 0; m < n; m++) { float p = R() * st, g = rr(.35f, 1), q = rr(.88f, 1.12f); for (int j = 0; j < k; j++) foreach (float b in beats) wrapAdd(d, hoof(sr, h), (p + (j + b) * st + gs() * .010f + T) % T * sr, g * rr(.75f, 1.1f), q * rr(.95f, 1.05f)); } for (int i = 0; i < jig; i++) wrapAdd(d, bq(nz(.05f, sr, u => exp(-u / .007f)), sr, 'b', rr(4200, 7500), 9), R() * T * sr, rr(.3f, 1) * 1.6f); kit(sr, d, jig, T, .35f); return rmsTo(d, .17f); }
    float[] wheels() { int sr = LO; float T = 3; var d = mk(T, sr); var n = nz(T, sr, t => .6f + .4f * sin(W2 * t * 3.33f) * sin(W2 * t * 2)); slp(n, sr, 210); for (int i = 0; i < d.Length; i++) d[i] = n[i] * 4; kit(sr, d, 36, T, .8f); for (int i = 0; i < 5; i++) { float f = rr(420, 700), p = 0; var s = mk(.3f, sr); for (int j = 0; j < s.Length; j++) { float t = (float)j / sr; p += f * (1 + .12f * sin(t * 9)) / sr; s[j] = (p % 1 - .5f) * sw(t / .05f) * sw((.3f - t) / .1f) * .3f * (.6f + .4f * sin(W2 * t * 47)); } wrapAdd(d, bq(s, sr, 'b', 900, 2), R() * T * sr, .5f); } return rmsTo(d, .13f); }

    // ---------- 人声：声带脉冲 + 共振峰 ----------
    static float[] Vow(char c) => c switch { 'a' => [740, 1180, 2600, 3500], 'A' => [640, 1040, 2500, 3400], 'o' => [480, 860, 2450, 3300], 'u' => [350, 820, 2250, 3200], 'i' => [310, 2150, 2900, 3600], 'e' => [480, 1780, 2520, 3500], 'E' => [560, 1560, 2450, 3450], 'r' => [430, 1250, 1650, 3200], 'h' => [600, 1300, 2500, 3500], _ => [260, 1000, 2100, 3000] };
    static readonly float[] VB = [70, 95, 150, 220], VG = [1, .72f, .42f, .22f];
    readonly record struct Vo(char V, float T, float A, float N = .12f);
    // f0：随 0..1 的音高函数
    float[] voice(int sr, Vo[] seq, Func<float, float> f0, float tract = 1, float jit = .012f, float rough = 0)
    {
        float T = 0; foreach (var q in seq) T += q.T; var d = mk(T + .05f, sr); double p = R(); float jl = 0, lp = 0, sT = 0, am = 0, na = .1f; int seg = 0; Span<float> z = stackalloc float[8], C = stackalloc float[12], F = stackalloc float[4]; z.Clear(); C.Clear(); var tg = Vow(seq[0].V); for (int k = 0; k < 4; k++) F[k] = tg[k];
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / sr; if ((i & 31) == 0) { while (seg < seq.Length - 1 && t > sT + seq[seg].T) { sT += seq[seg++].T; tg = Vow(seq[seg].V); } var q = seq[seg]; am += ((t > T - .03f ? 0 : q.A) - am) * .10f; na += (q.N - na) * .12f; jl += (N() - jl) * .12f; for (int k = 0; k < 4; k++) { F[k] += (tg[k] * tract - F[k]) * .075f; float w = W2 * F[k] / sr, r = exp(-PI * VB[k] / sr); C[k * 3] = 2 * r * cos(w); C[k * 3 + 1] = -r * r; C[k * 3 + 2] = (1 - r) * VG[k]; } }
            float f = f0(t / T) * (1 + jit * jl * 3 + (rough > 0 ? rough * .10f * N() : 0) + .010f * sin(t * 33 + tract * 9)); p += f / sr; if (p >= 1) p -= 1; const float oq = .58f; float g = p < oq ? sin(PI * (float)p / oq) : 0; g = p < oq ? g * g * (p < oq * .7f ? 1 : 1.6f) : -.10f; float x = g - lp; lp += (g - lp) * .35f; float e = x * (1 - na) * (rough > 0 ? 1 - rough * .45f * (1 + sin(PI * f * t)) : 1) + N() * na * .55f, y = 0;
            for (int k = 0; k < 4; k++) { float v = C[k * 3 + 2] * e + C[k * 3] * z[k * 2] + C[k * 3 + 1] * z[k * 2 + 1]; z[k * 2 + 1] = z[k * 2]; z[k * 2] = v; y += (k & 1) != 0 ? -v : v; } d[i] = y * am;
        }
        return d;
    }
    static Func<float, float> con(float a, float pk, float b, float m = .35f) => t => t < m ? lerp(a, pk, sw(t / m)) : lerp(pk, b, sw((t - m) / (1 - m)));
    float[] crowd(float T, int n, float sp, Func<float, float[]> line) { int sr = LO; var d = mk(T, sr); for (int i = 0; i < n; i++) add(d, norm(line(rr(.86f, 1.14f)), 1), max(0, sp * R() * sr), rr(.35f, 1)); bq(d, sr, 'h', 170); bq(d, sr, 'p', 2300, .9f, -3); return fade(norm(sat(d, 1.3f)), sr, .005f, .12f); }
    float[] hurrah() => crowd(2, 20, .26f, q => { float b = 165 * q * rr(.85f, 1.2f), k = rr(.85f, 1.2f); return voice(LO, [new('h', .07f, .5f, .95f), new('u', .13f * k, .8f), new('r', .05f, .55f), new('a', .62f * k, 1, .10f), new('A', .24f * k, .7f, .2f)], con(b * 1.05f, b * rr(1.35f, 1.6f), b * .95f, .45f), rr(.94f, 1.08f), .016f, rr(0, .35f)); });
    float[] vive() => crowd(2.3f, 20, .24f, q => { float b = 172 * q * rr(.85f, 1.2f), k = rr(.88f, 1.15f); return voice(LO, [new('i', .17f * k, .9f), new('m', .05f, .35f), new('A', .19f * k, 1), new('m', .05f, .12f), new('e', .16f * k, .95f), new('r', .05f, .5f), new('E', .50f * k, 1, .10f), new('E', .14f, .6f, .25f)], con(b * 1.1f, b * 1.45f, b * .98f, .62f), rr(.94f, 1.08f), .016f, rr(0, .35f)); });
    float[] roar() => crowd(3.4f, 24, .9f, q => { float b = 160 * q * rr(.85f, 1.3f), k = rr(.7f, 1.3f); return voice(LO, [new('h', .06f, .5f, .9f), new(R() < .5f ? 'a' : 'A', .9f * k, 1, .12f), new('a', .7f * k, .9f, .16f), new('A', .35f, .5f, .3f)], con(b * 1.1f, b * rr(1.3f, 1.7f), b * .85f, .3f), rr(.92f, 1.1f), .02f, rr(.1f, .6f)); });
    float[] grunt() { float b = rr(120, 165); return fade(norm(voice(LO, [new('h', .035f, .7f, .9f), new("AaoE"[(int)(R() * 4)], rr(.10f, .17f), 1, .2f), new('h', .08f, .35f, .85f)], con(b * 1.05f, b * 1.25f, b * .8f, .3f), rr(.93f, 1.08f), .02f, rr(.2f, .6f))), LO, .002f, .03f); }
    float[] yell() { float b = rr(180, 235); return fade(norm(voice(LO, [new('h', .04f, .6f, .9f), new("aAE"[(int)(R() * 3)], rr(.35f, .6f), 1, .12f), new('A', .15f, .5f, .3f)], con(b, b * 1.45f, b * .9f, .35f), rr(.95f, 1.08f), .018f, rr(.2f, .5f))), LO, .004f, .05f); }
    float[] cry() { float b = rr(150, 220); bool l = R() < .5f; return fade(norm(voice(LO, l ? [new(R() < .5f ? 'a' : 'A', rr(.12f, .2f), 1, .15f), new('A', rr(.2f, .4f), .75f, .22f), new('o', .18f, .35f, .4f)] : [new('h', .03f, .6f, .9f), new('A', .13f, 1, .2f), new('o', .12f, .4f, .5f)], con(b * 1.25f, b * 1.5f, b * .62f, .14f), rr(.93f, 1.08f), .03f, rr(.25f, .7f))), LO, .003f, .06f); }
    float[] groan() { float b = rr(95, 130); return fade(norm(voice(LO, [new('m', .12f, .4f, .2f), new('o', .35f, .9f, .25f), new('A', .45f, .8f, .3f), new('h', .25f, .3f, .8f)], con(b, b * 1.3f, b * .75f, .35f), rr(.93f, 1.05f), .03f, .5f)), LO, .03f, .12f); }
    float[][] rep(int n, Func<float[]> f) { var a = new float[n][]; for (int i = 0; i < n; i++) a[i] = f(); return a; }
    // 白刃混战的底噪：吼叫、闷哼、木石相碰混成一片
    float[] brawl()
    {
        int sr = LO; float T = 6; var d = mk(T, sr); var G = rep(4, grunt); var Y = rep(4, yell); var C = rep(3, cry); var St = rep(3, steel); var K = rep(3, wood); for (int i = 0; i < 30; i++) wrapAdd(d, Pick(G), R() * T * sr, rr(.15f, .5f), rr(.85f, 1.2f)); for (int i = 0; i < 20; i++) wrapAdd(d, Pick(Y), R() * T * sr, rr(.12f, .42f), rr(.85f, 1.2f)); for (int i = 0; i < 7; i++) wrapAdd(d, Pick(C), R() * T * sr, rr(.1f, .3f), rr(.9f, 1.2f));
        for (int i = 0; i < 46; i++) wrapAdd(d, Pick(St), R() * T * sr, rr(.05f, .22f), 2 * rr(.9f, 1.15f)); for (int i = 0; i < 34; i++) wrapAdd(d, Pick(K), R() * T * sr, rr(.12f, .35f), 2 * rr(.9f, 1.15f)); for (int i = 0; i < 60; i++) wrapAdd(d, footfall(sr, true), R() * T * sr, rr(.1f, .4f)); return rmsTo(d, .15f);
    }

    // ---------- 牲口 ----------
    static void form(Span<float> F, int k, int sr, float f, float b, float g) { float r = exp(-PI * b / sr); F[k * 3] = 2 * r * cos(W2 * f / sr); F[k * 3 + 1] = -r * r; F[k * 3 + 2] = (1 - r) * g; }
    static float ring3(Span<float> F, Span<float> z, float x) { float y = 0; for (int k = 0; k < 3; k++) { float v = F[k * 3 + 2] * x + F[k * 3] * z[k * 2] + F[k * 3 + 1] * z[k * 2 + 1]; z[k * 2 + 1] = z[k * 2]; z[k * 2] = v; y += v; } return y; }
    float[] neigh() { int sr = LO; float T = rr(1.15f, 1.6f); var d = mk(T, sr); double p = 0; Span<float> z = stackalloc float[6], F = stackalloc float[9]; z.Clear(); form(F, 0, sr, 1050 * rr(.93f, 1.07f), 130, 1); form(F, 1, sr, 2150 * rr(.93f, 1.07f), 200, .7f); form(F, 2, sr, 3500 * rr(.93f, 1.07f), 320, .4f); float top = rr(1050, 1300), vr = rr(9, 12), na; for (int i = 0; i < d.Length; i++) { float t = i / (sr * T), f = (t < .12f ? lerp(620, top, sw(t / .12f)) : lerp(top, 420, MathF.Pow((t - .12f) / .88f, .8f))) * (1 + sw((t - .15f) / .2f) * .13f * sin(W2 * vr * t * T)); p += f / sr; p -= Math.Floor(p); float am = sw(t / .05f) * sw((1 - t) / .25f) * (1 - .45f * sw((t - .2f) / .2f) * (.5f + .5f * sin(W2 * vr * t * T + 1))); na = .10f + .35f * sw((t - .55f) / .4f); d[i] = ring3(F, z, ((float)p * 2 - 1) * (1 - na) + N() * na) * am; } return fade(norm(d), sr, .005f, .08f); }
    float[] snort() { int sr = LO; float T = rr(.45f, .7f); var d = nz(T, sr, t => sw(t / .05f) * exp(-max(0, t - .08f) / .16f) * (.55f + .45f * sin(W2 * t * rr(26, 28)))); bq(d, sr, 'l', 2600); bq(d, sr, 'h', 260); return fade(norm(d), sr); }
    // 战象：长鸣像铜号吹破了音；低吼在胸腔里滚；落脚是闷的，后头跟着一点尘土
    float[] bara() { int sr = LO; float T = rr(1.1f, 1.9f); var d = mk(T, sr); float f0 = rr(300, 390), top = f0 * rr(1.35f, 1.6f), w = rr(6, 8.5f), na = 0; double p = 0, q = 0; Span<float> z = stackalloc float[6], F = stackalloc float[9]; z.Clear(); form(F, 0, sr, rr(860, 1020), 180, .8f); form(F, 1, sr, rr(1800, 2150), 260, 1.25f); form(F, 2, sr, rr(3000, 3400), 420, .8f); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, u = t / T, f = (u < .16f ? lerp(f0 * .72f, top, sw(u / .16f)) : u < .62f ? lerp(top, top * .93f, (u - .16f) / .46f) : lerp(top * .93f, f0 * .66f, MathF.Pow((u - .62f) / .38f, 1.4f))) * (1 + .018f * sin(W2 * w * t) + .012f * N()); p += f / sr; q += f * .5f / sr; na += (.16f + .26f * sw((u - .6f) / .35f) + (R() < .0008f ? .5f : 0) - na) * .01f; float a = sw(t / .035f) * sw((1 - u) / .18f) * (.82f + .18f * sin(W2 * w * t + 1)), br = tanh(5 * (S(p) + .42f * S(2 * p + .6 / W2) + .30f * S(q))), x = br * (1 - na) + N() * na * 1.4f; d[i] = (.18f * x + ring3(F, z, x * 6)) * a; } bq(d, sr, 'h', 300); bq(d, sr, 'p', 1900, .8f, 7); return fade(norm(sat(norm(d), 1.5f), .75f), sr, .004f, .1f); }
    float[] gruff() { int sr = LO; float T = rr(.7f, 1.1f), p = 0, f0 = rr(34, 46); var d = mk(T, sr); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, u = t / T; p += f0 * (1 + .35f * sin(PI * u)) * (1 + .05f * N()) / sr; p -= (int)p; d[i] = (exp(-p * 7) * 1.6f - .25f + .35f * N()) * sw(u / .12f) * sw((1 - u) / .4f); } bq(d, sr, 'p', 210, 1.2f, 8); bq(d, sr, 'l', 900); return fade(norm(sat(norm(d), 1.6f)), sr, .01f, .1f); }
    float[] bigstep() { int sr = LO; var d = mk(.7f, sr); tone(d, sr, rr(74, 92), rr(36, 44), .05f, .13f, 1, 0, .004f); add(d, slp(nz(.5f, sr, t => sw(t / .008f) * exp(-t / .07f)), sr, t => 260 + 500 * exp(-t / .04f)), 0, 1.6f); add(d, bq(nz(.4f, sr, t => sw(t / .03f) * exp(-t / .10f)), sr, 'b', 2100, .7f), sr * .02f, .10f); return fade(norm(sat(d, 1.3f)), sr, .002f, .12f); }
    float[] bigfall() { int sr = LO; var d = mk(2.2f, sr); foreach (var (t, g) in ((float, float)[])[(0, 1), (.28f, .55f), (.74f, .8f)]) add(d, bigstep(), sr * t, g * 1.1f, .72f); add(d, slp(nz(1.4f, sr, t => sw(t / .1f) * exp(-t / .4f)), sr, 700), sr * .1f, .7f); return fade(norm(sat(d, 1.5f)), sr, .002f, .3f); }
    // 象群走路：每头四拍，慢而沉
    float[] elwalk() { int sr = LO; float T = 4; var d = mk(T, sr); var St = rep(4, bigstep); for (int m = 0; m < 5; m++) { float p = R(), r = rr(.6f, 1); for (int j = 0; j < 16; j++) wrapAdd(d, Pick(St), ((j + p) * .25f + gs() * .03f + T) % T * sr, r * rr(.4f, 1), rr(.9f, 1.15f)); } kit(sr, d, 14, T, .5f); return rmsTo(d, .17f); }

    // ---------- 乐器 ----------
    float[] drum(bool ac) { int sr = HI; var d = mk(.36f, sr); float g = ac ? 1 : .62f; tone(d, sr, rr(218, 232), 178, .012f, .034f, .62f * g); tone(d, sr, 350, 302, .01f, .024f, .42f * g); tone(d, sr, 500, 452, .01f, .016f, .26f * g); var n = nz(.34f, sr, t => min(1, t / .0015f) * (exp(-t / .022f) + .55f * exp(-t / .075f))); bq(n, sr, 'h', 1000); bq(n, sr, 'p', 2600, .8f, 5); bq(n, sr, 'l', 7000); add(d, n, sr * .002f, 1.25f * g); add(d, bq(nz(.01f, sr, t => exp(-t / .0014f)), sr, 'h', 2500), 0, .6f * g); return fade(norm(sat(d, 1.4f), ac ? .9f : .62f), sr, .0003f, .05f); }
    // 几名鼓手一起打，手上差十几毫秒
    float[] drums(bool ac) { var d = mk(.44f, HI); for (int i = 0; i < 4; i++) add(d, drum(ac), HI * (i > 0 ? R() * .020f : .002f), i > 0 ? rr(.5f, .9f) : 1, rr(.95f, 1.05f)); return fade(norm(d, ac ? .9f : .6f), HI, .0003f, .06f); }
    float[] roll() { float T = 1.5f; var d = mk(T, HI); var h = rep(3, () => drum(false)); for (float t = 0; t < T - .2f; t += .036f) for (int k = 0; k < 3; k++) add(d, h[k], HI * (t + R() * .012f), rr(.25f, .5f) * (.45f + .55f * t / T), rr(.95f, 1.06f)); add(d, drum(true), HI * (T - .2f), 1.1f); return fade(norm(d), HI, .001f, .1f); }
    float[] bass() { var d = mk(.6f, LO); tone(d, LO, 125, 68, .03f, .13f, 1, 0, .003f); add(d, slp(nz(.1f, LO, t => exp(-t / .014f)), LO, 1400), 0, 1.4f); return fade(norm(sat(d, 1.6f)), LO, .001f, .1f); }
    // 自然小号、军号：只能吹泛音列。亮度随力度变化
    float[] brass((float h, float t)[] notes, float bas, int n)
    {
        int sr = LO; float T = .4f; foreach (var q in notes) T += q.t; var d = mk(T, sr); for (int v = 0; v < n; v++) { float det = 1 + (v > 0 ? gs() * .004f : 0), t0 = v > 0 ? R() * .035f : 0, g = v > 0 ? .7f : 1; foreach (var (h, dur) in notes) { if (h > 0) { float f = bas * h * det, L = dur * .94f, e = 0; int m = Math.Min(16, (int)(sr * .45f / f)), s = (int)(t0 * sr); double p = 0; for (int i = 0; i < L * sr && s + i < d.Length; i++) { float t = (float)i / sr, tg = t < L - .045f ? min(1, t / .028f) * (.80f + .20f * exp(-t / .07f)) : max(0, (L - t) / .045f) * .8f; e += (tg - e) * .02f; p += f * (1 - .035f * exp(-t / .012f) + (t > .18f ? .004f * sin(W2 * 5.6f * t) : 0)) / sr; if (p > 1) p -= 1; float br = 2.2f + 6.2f * e, y = 0; for (int k = 1; k <= m; k++) y += S(p * k) * exp(-(k - 1) / br) * (k < 3 ? .75f : 1); d[s + i] += y * e * g; } } t0 += dur; } } bq(d, sr, 'p', 1500, .8f, 4); return fade(norm(sat(norm(d), 1.5f)), sr, .002f, .1f);
    }
    float[] trump() => brass([(4, .13f), (4, .13f), (4, .13f), (5, .38f), (4, .13f), (4, .13f), (4, .13f), (5, .38f), (5, .13f), (5, .13f), (5, .13f), (6, .38f), (5, .13f), (6, .13f), (5, .13f), (4, .6f)], 77.8f, 3);
    float[] bugle() => brass([(3, .15f), (4, .15f), (4, .15f), (4, .30f), (4, .15f), (5, .15f), (5, .15f), (5, .30f), (6, .15f), (5, .15f), (4, .15f), (6, .65f)], 116.5f, 2);
    // 弓弦一弹；一阵箭飞过；箭头扎进土里；海螺号；拍着嘴的战吼；木鼓
    float[] twang() { int sr = HI; var d = mk(.34f, sr); float f = rr(120, 165); tone(d, sr, f * 1.5f, f, .02f, .055f, .8f, 0, .001f); tone(d, sr, f * 3.1f, f * 2.02f, .015f, .03f, .4f, 0, .001f); add(d, bq(nz(.12f, sr, t => exp(-t / .010f) + .25f * exp(-t / .05f)), sr, 'b', 1500, .8f), 0, 1.1f); return fade(norm(sat(d, 1.3f)), sr, .0004f, .06f); }
    float[] whoosh() { int sr = LO; float T = rr(.7f, 1); var d = nz(T, sr, t => { float q = sw(t / (T * .45f)); return q * q * sw((T - t) / (T * .5f)); }); bq(d, sr, 'b', rr(1700, 2500), 1.1f); bq(d, sr, 'h', 500); return fade(norm(d), sr, .02f, .1f); }
    float[] thud() { int sr = LO; var d = mk(.16f, sr); tone(d, sr, 210, 120, .01f, .022f, .8f); add(d, bq(nz(.05f, sr, t => exp(-t / .006f)), sr, 'b', 900, .7f), 0, 1.2f); return fade(norm(d), sr, .0005f, .03f); }
    float[] conch() { int sr = LO; float T = 3.1f; var d = mk(T, sr); for (int v = 0; v < 3; v++) { float f0 = rr(172, 190), o = R() * .25f; double p = 0; int s = (int)(o * sr); for (int i = 0; i < (T - o) * sr && s + i < d.Length; i++) { float t = (float)i / sr, e = sw(t / .28f) * sw((T - o - t) / .5f) * (t > 1.05f && t < 1.2f ? .35f : 1), f = f0 * (.93f + .07f * sw(t / .3f)) * (t > 1.12f ? 1.012f : 1) * (1 + .004f * sin(W2 * 4.7f * t)); p += f / sr; d[s + i] += e * (S(p) + .42f * S(2 * p) + .20f * S(3 * p) + .07f * S(5 * p) + .05f * N()) * (v > 0 ? .6f : 1); } } bq(d, sr, 'p', 420, .8f, 4); return fade(norm(sat(norm(d), 1.2f)), sr, .01f, .2f); }
    float[] whoop() => crowd(2.6f, 22, .7f, q => { float b = 240 * q * rr(.8f, 1.35f), k = rr(.8f, 1.2f); var y = voice(LO, [new('a', .12f, .8f, .1f), new("aEA"[(int)(R() * 3)], 1.15f * k, 1, .12f), new('A', .2f, .4f, .3f)], con(b, b * 1.4f, b * 1.05f, .3f), rr(.94f, 1.1f), .016f, rr(0, .4f)); float r = rr(6.2f, 8.4f), h = R(); for (int i = 0; i < y.Length; i++) y[i] *= .38f + .62f * sw(.5f + .9f * sin(W2 * (r * i / LO + h))); return y; });
    float[] huehue() { var d = mk(.8f, LO); tone(d, LO, 150, 84, .03f, .20f, 1, 0, .003f); tone(d, LO, 240, 168, .02f, .07f, .4f, 0, .002f); add(d, slp(nz(.08f, LO, t => exp(-t / .010f)), LO, 1100), 0, 1.2f); return fade(norm(sat(d, 1.5f)), LO, .001f, .12f); }
    float[] tepo() { var d = mk(.3f, HI); float f = R() < .5f ? 392 : 494; tone(d, HI, f * 1.04f, f, .01f, .06f, .9f); tone(d, HI, f * 2.8f, f * 2.7f, .005f, .018f, .35f); add(d, bq(nz(.02f, HI, t => exp(-t / .003f)), HI, 'b', 1900, .8f), 0, .6f); return fade(norm(d, .8f), HI, .0004f, .05f); }
    // 牛角号：低沉的一长声；铜锣
    float[] horn() { int sr = LO; float T = 2.9f; var d = mk(T, sr); for (int v = 0; v < 3; v++) { float f0 = rr(112, 122) * (v == 2 ? 1.5f : 1), o = v * rr(.02f, .10f); double p = 0; int s = (int)(o * sr); for (int i = 0; i < (T - o) * sr && s + i < d.Length; i++) { float t = (float)i / sr, e = sw(t / .22f) * sw((T - o - t) / .55f), f = f0 * (.94f + .06f * sw(t / .25f)) * (1 + .003f * sin(W2 * 5.1f * t)), b = .6f + .4f * sw(t / .7f); p += f / sr; d[s + i] += e * (S(p) + .75f * b * S(2 * p) + .55f * b * S(3 * p) + .34f * b * S(4 * p) + .20f * b * S(5 * p) + .10f * S(7 * p) + .05f * N()) * (v == 2 ? .35f : .8f); } } bq(d, sr, 'p', 520, .9f, 5); bq(d, sr, 'l', 2600); return fade(norm(sat(norm(d), 1.8f)), sr, .01f, .2f); }
    static readonly (float r, float g, float k)[] Gong = [(1, 1, 1.1f), (1.52f, .55f, .8f), (2.03f, .6f, .9f), (2.74f, .45f, .6f), (3.37f, .4f, .5f), (4.19f, .35f, .35f), (5.4f, .28f, .25f), (6.8f, .2f, .18f)];
    float[] gong() { int sr = LO; var d = mk(2.6f, sr); float f = rr(168, 186); foreach (var (r, g, k) in Gong) { float h = R() * 6; double p = 0; for (int i = 0; i < d.Length; i++) { float t = (float)i / sr; p += f * r * (1 + .012f * exp(-t / .12f)) / sr; d[i] += g * exp(-t / k) * (1 - .5f * exp(-t / .03f)) * S(p + h / W2); } } add(d, bq(nz(.12f, sr, t => exp(-t / .02f)), sr, 'b', 2200, .7f), 0, .5f); return fade(norm(sat(norm(d), 1.6f)), sr, .0008f, .3f); }

    // 线膛枪：没有燧石那一下，直接一声脆响带弹丸的尖啸
    float[] rifle() { int sr = HI; var d = mk(.5f, sr); int s = (int)(.004f * sr); var k = nz(.45f, sr, t => 1.5f * exp(-t / .0022f) + .75f * exp(-t / .013f) + .22f * exp(-t / .07f)); float fc = rr(8200, 11500); slp(k, sr, t => 1300 * exp(-t / .35f) + fc * exp(-t / .016f)); bq(k, sr, 'p', rr(1100, 1500), .9f, 5); crackle(k, (int)(sr * .0009f), 1.8f); add(d, k, s); tone(d, sr, rr(330, 400), rr(130, 160), .009f, rr(.018f, .026f), .7f, .004f); add(d, bq(nz(.16f, sr, t => sw(t / .01f) * exp(-t / .05f)), sr, 'b', rr(4200, 5600), 2.2f), s + sr * .012f, .22f); for (int j = 0; j < 4; j++) add(d, slp(nz(.1f, sr, t => exp(-t / .025f)), sr, _ => rr(1200, 2300)), s + sr * rr(.03f, .18f), .12f * exp(-j * .4f)); bq(d, sr, 'h', 90); return fade(norm(sat(d, 2.1f)), sr, .0004f, .08f); }
    // 手摇机枪：一秒十来响，带机件咔嗒声，首尾相接
    float[] gatling() { int sr = LO, n = 13; var d = mk(1.2f, sr); for (int i = 0; i < n; i++) { var k = nz(.30f, sr, t => 1.2f * exp(-t / .004f) + .6f * exp(-t / .020f) + .16f * exp(-t / .08f)); float f = rr(5200, 7600); slp(k, sr, t => 900 + f * exp(-t / .02f)); bq(k, sr, 'p', rr(700, 950), .9f, 5); tone(k, sr, 240, rr(105, 125), .012f, .030f, .8f); wrapAdd(d, k, (i + rr(-.10f, .10f) + 1) * 1.2f / n * sr, rr(.8f, 1.05f), rr(.94f, 1.06f)); wrapAdd(d, bq(nz(.02f, sr, t => exp(-t / .003f)), sr, 'b', 3200, 2), (i + .55f) * 1.2f / n * sr, .30f); } return norm(sat(norm(d), 1.6f), .85f); }
    // 开花弹：空中一声闷炸，碎片四溅
    float[] shellB() { int sr = LO; var d = mk(1.9f, sr); var k = nz(1.8f, sr, t => 1.3f * exp(-t / .008f) + .7f * exp(-t / .06f) + .25f * exp(-t / .32f)); slp(k, sr, t => 240 + 4600 * exp(-t / .045f)); crackle(k, (int)(sr * .002f), 1.4f); add(d, k, 0, 1.2f); tone(d, sr, 150, rr(52, 64), .03f, .16f, 1, 0, .001f); for (int j = 0; j < 16; j++) add(d, bq(nz(.05f, sr, t => exp(-t / .008f)), sr, 'b', rr(900, 3200), 1.2f), sr * rr(.12f, .9f), rr(.05f, .16f)); return fade(norm(sat(d, 2.2f)), sr, .0005f, .3f); }

    // ---------- 环境 ----------
    float[] wind() { int sr = LO; float T = 9, y = 0; var d = mk(T, sr); for (int i = 0; i < d.Length; i++) { y += .05f * (N() - y); d[i] = y; } var h = bq(nz(T, sr), sr, 'b', 2600, .6f); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr; d[i] = d[i] * (2.4f + 1.3f * sin(W2 * t / T * 2) + .8f * sin(W2 * t / T * 5 + 1)) + h[i] * .10f * (1 + .8f * sin(W2 * t / T * 3 + 2)); } return rmsTo(lp(d, sr, .5f, false), .12f); }
    float[] lark() { int sr = LO; var d = mk(3.4f, sr); float t = .05f; while (t < 3.2f) { float f0 = rr(2600, 4600), f1 = f0 * rr(.75f, 1.35f), L = rr(.035f, .11f), g = rr(.3f, 1); int k = 1 + (int)(R() * 3); for (int j = 0; j < k; j++) { double p = 0; int s = (int)(t * sr); for (int i = 0; i < L * sr; i++) { float x = i / (L * sr); p += lerp(f0, f1, x) / sr; if (s + i < d.Length) d[s + i] += S(p) * sin(PI * x) * g; } t += L + rr(.008f, .03f); } t += rr(.01f, .12f); } return fade(norm(d), sr, .05f, .3f); }
    // 雨：细密的沙沙声，夹着近处一滴一滴打在帽檐、叶子上的脆响（网页版没有，这里新加）
    float[] rain() { int sr = HI; float T = 5; var d = nz(T, sr); bq(d, sr, 'h', 700); bq(d, sr, 'l', 6800, .5f); for (int i = 0; i < d.Length; i++) d[i] *= .20f * (1 + .12f * sin(W2 * i / d.Length * 3)); for (int i = 0; i < 900; i++) { float q = R(); wrapAdd(d, bq(nz(.018f, sr, t => exp(-t / .0022f)), sr, 'b', rr(1500, 7200), rr(2, 6)), R() * T * sr, q * q * q * 1.5f + .05f); } for (int i = 0; i < 90; i++) { var k = mk(.05f, sr); tone(k, sr, rr(500, 900), rr(900, 1500), .02f, .010f, 1); wrapAdd(d, k, R() * T * sr, rr(.02f, .12f)); } return rmsTo(lp(d, sr, .5f), .10f); }

    // 混响：2.6 秒的野外回声，前 30 毫秒是空的，几处远山、树林的反射。能量归一
    public float[] impulse(int sr, int ch)
    {
        float T = 2.6f; var d = mk(T, sr); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr; d[i] = t < .03f ? 0 : N() * (exp(-t / .33f) * .55f + exp(-t / .9f) * .16f); }
        foreach (var (t, g) in ((float, float)[])[(.09f, .5f), (.17f, .8f), (.31f, .7f), (.47f, .55f), (.72f, .4f), (1.05f, .25f)]) { int s = (int)((t + (ch > 0 ? .017f : 0) + R() * .02f) * sr); for (int i = 0; i < sr * .03f; i++) d[s + i] += N() * g * exp(-(float)i / sr / .008f); }
        slp(d, sr, t => 500 + 3600 * exp(-t / .35f)); double e = 0; foreach (float v in d) e += v * v; e = 1 / Math.Sqrt(e); for (int i = 0; i < d.Length; i++) d[i] *= (float)e; return d;
    }
}
