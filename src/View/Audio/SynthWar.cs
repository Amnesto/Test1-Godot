using System;
using System.Collections.Generic;

namespace Era.View;

// 近现代的声音和建筑、水、火：照 w1_snd.js、w3_snd.js、ruinsnd.js、nv_snd.js 移植，末尾是全部声音的清单
public sealed partial class Syn
{
    // ---------- 枪 ----------
    // 一发无烟火药弹：先一下脆响，再是短促的膛口闷响。b 越大越重
    float[] pop(int sr, float b = 1) { var d = mk(.30f, sr); var k = nz(.28f, sr, t => 1.5f * exp(-t / .0022f) + .7f * exp(-t / (.012f * b)) + .18f * exp(-t / (.055f * b))); float f = rr(6800, 9200) / b; slp(k, sr, t => 900 + f * exp(-t / .016f)); bq(k, sr, 'p', rr(820, 1080) / b, .9f, 6); crackle(k, (int)(sr * .001f), 1.5f); add(d, k, 0); return tone(d, sr, rr(260, 310) / b, rr(112, 135) / b, .010f, .026f * b, .75f); }
    float[] popF(int sr, float b = 1) { var d = mk(.42f, sr); var k = nz(.4f, sr, t => min(1, t / .0015f) * (exp(-t / .014f) + .28f * exp(-t / .07f) + .10f * exp(-t / .2f))); slp(k, sr, t => 560 + 2300 * exp(-t / .05f)); bq(k, sr, 'p', rr(520, 680) / b, 1, 6); add(d, k, 0, 1.7f); return tone(d, sr, 210 / b, rr(100, 118) / b, .016f, .034f, .7f, 0, .002f); }
    // 点射：n 发，间隔 g 秒；机件的咔哒跟在每发后头
    float[] burst(int n, float g, float b, bool far = false)
    {
        int sr = far ? LO : HI; var d = mk(n * g + (far ? .9f : .5f), sr); for (int i = 0; i < n; i++) { float s = (i * g + rr(-.06f, .06f) * g * .5f + .004f) * sr; add(d, far ? popF(sr, b) : pop(sr, b), max(0, s), rr(.82f, 1.05f), rr(.96f, 1.05f)); if (!far) add(d, bq(nz(.016f, sr, t => exp(-t / .0028f)), sr, 'b', rr(2900, 3600), 2), s + g * .5f * sr, .28f); }
        if (far) for (int i = 0; i < n; i++) add(d, popF(sr, b * 1.25f), (i * g + rr(.10f, .16f)) * sr, .24f); else add(d, slp(nz(.4f, sr, t => exp(-t / .10f)), sr, 1400), n * g * sr, .10f); bq(d, sr, 'h', 80); return fade(norm(sat(norm(d), 1.7f)), sr, .0004f, .12f);
    }
    // 消声器减轻膛口爆响。近处另听得见机件声，弹道上的掠过声仍由独立事件处理。
    float[] QuietBurst(string key, bool far)
    {
        var (count, gap) = Burst[key];
        int sr = far ? LO : HI;
        var d = mk(count * gap + .2f, sr);
        for (int i = 0; i < count; i++)
        {
            float start = (i * gap + .004f) * sr;
            var puff = nz(.12f, sr, t => exp(-t / .005f) + .20f * exp(-t / .023f));
            slp(puff, sr, t => 640 + (far ? 1100 : 3100) * exp(-t / .006f));
            tone(puff, sr, 380, 155, .008f, .015f, .32f);
            add(d, puff, start, rr(.8f, 1), rr(.94f, 1.06f));
            if (!far) add(d, bq(nz(.025f, sr, t => exp(-t / .004f)), sr, 'b', rr(2300, 3300), 1.3f), start + .028f * sr, .48f);
        }
        return fade(norm(bq(d, sr, 'h', 100)), sr, .0004f, .06f);
    }
    float[] rifF() { int sr = LO; var d = mk(1.5f, sr); add(d, popF(sr), 0); foreach (var (t, g) in ((float, float)[])[(.12f, .34f), (.27f, .26f), (.46f, .18f), (.72f, .11f)]) add(d, slp(nz(.5f, sr, q => min(1, q / .02f) * exp(-q / .11f)), sr, _ => rr(620, 1100)), (t + R() * .04f) * sr, g); bq(d, sr, 'h', 90); return fade(norm(sat(d, 1.4f)), sr, .001f, .3f); }
    float[] garS() { int sr = HI; var d = mk(.62f, sr); add(d, pop(sr, 1.02f), 0, rr(.88f, 1), rr(.97f, 1.04f)); add(d, pop(sr, 1.02f), rr(.19f, .23f) * sr, rr(.88f, 1), rr(.97f, 1.04f)); add(d, slp(nz(.35f, sr, t => exp(-t / .09f)), sr, 1300), .03f * sr, .12f); bq(d, sr, 'h', 80); return fade(norm(sat(norm(d), 1.6f)), sr, .0004f, .12f); }   // 半自动步枪连着两枪
    float[] clip8() { int sr = HI; float f = rr(3300, 3800); var d = ring(sr, .5f, [(f, .13f, 1), (f * 1.62f, .08f, .6f), (f * 2.31f, .05f, .35f)], .7f); add(d, nz(.02f, sr, t => exp(-t / .002f)), 0, .7f); return fade(norm(d, .8f), sr, .0004f, .1f); }          // 加兰德打空漏夹：“叮”一声弹出来
    // 加特林：一秒几十发，听起来是一声撕布
    float[] gat(float hz, float T, float b, bool far = false) { int sr = LO, n = (int)(T * hz); var d = mk(T + (far ? .9f : .5f), sr); var V = rep(5, () => { var k = nz(.09f, sr, t => exp(-t / .004f) + .3f * exp(-t / .02f)); slp(k, sr, t => (far ? 700 : 1300) + (far ? 2200 : 5200) * exp(-t / .012f)); return tone(k, sr, 190 / b, 86 / b, .006f, .018f, .8f); }); for (int i = 0; i < n; i++) add(d, Pick(V), (i / hz + rr(-.1f, .1f) / hz + .004f) * sr, rr(.8f, 1.05f)); if (far) add(d, slp(nz(T + .7f, sr, t => .5f * sw(t / .05f) * (t < T ? 1 : exp(-(t - T) / .2f))), sr, 700), 0, .6f); return fade(norm(sat(norm(d), 1.9f)), sr, .001f, .2f); }
    float[] agsS() { int sr = LO; var d = mk(1.2f, sr); for (int i = 0; i < 4; i++) { var k = nz(.2f, sr, t => exp(-t / .008f) + .25f * exp(-t / .04f)); slp(k, sr, t => 600 + 2600 * exp(-t / .015f)); tone(k, sr, rr(205, 225), rr(108, 120), .02f, .05f, 1.2f, 0, .001f); add(d, k, (i * .16f + rr(-.01f, .01f) + .01f) * sr, rr(.85f, 1.05f)); } return fade(norm(sat(norm(d), 1.6f)), sr, .0006f, .2f); }   // 自动榴弹发射器：“嗵嗵嗵嗵”

    // ---------- 炮、爆炸 ----------
    float[] tube() { int sr = LO; var d = mk(.7f, sr); tone(d, sr, rr(230, 260), rr(128, 146), .03f, .10f, 1.1f, 0, .002f); tone(d, sr, rr(420, 470), rr(300, 330), .02f, .045f, .4f); add(d, slp(nz(.4f, sr, t => exp(-t / .012f) + .25f * exp(-t / .07f)), sr, t => 700 + 2600 * exp(-t / .02f)), 0, 1.3f); return fade(norm(sat(d, 1.6f)), sr, .0008f, .2f); }              // 迫击炮出膛：“咚”的一声空筒响
    float[] heb() // 重炮弹落地：一记重锤，然后闷雷似的翻滚，碎土噼噼啪啪掉下来
    {
        int sr = LO; float T = 3.4f; var d = mk(T, sr); var k = nz(T, sr, t => 1.4f * exp(-t / .010f) + .9f * exp(-t / .09f) + .42f * exp(-t / .42f) + .12f * exp(-t / 1.1f)); slp(k, sr, t => 150 + 4200 * exp(-t / .05f) + 500 * exp(-t / .4f)); wob(k, 900, .5f, 1.5f, .002f); crackle(k, (int)(sr * .003f), 1.8f); add(d, k, 0, 1.5f); tone(d, sr, rr(92, 110), rr(30, 36), .06f, rr(.28f, .38f), 1.35f, 0, .002f);
        for (int j = 0; j < 44; j++) { float u = R(); add(d, bq(nz(.05f, sr, t => exp(-t / .007f)), sr, 'b', rr(700, 3000), 1.2f), sr * (.35f + 2.2f * u * u), rr(.03f, .13f) * (1 - u * .6f)); } bq(d, sr, 'h', 26); return fade(norm(sat(d, 2.3f)), sr, .0005f, .7f);
    }
    float[] gren() { int sr = HI; var d = mk(1.1f, sr); var k = nz(1.05f, sr, t => 1.5f * exp(-t / .004f) + .8f * exp(-t / .03f) + .2f * exp(-t / .16f)); slp(k, sr, t => 420 + 6400 * exp(-t / .028f)); crackle(k, (int)(sr * .0016f), 1.7f); add(d, k, 0, 1.2f); tone(d, sr, rr(170, 200), rr(66, 78), .02f, .09f, 1, 0, .001f); for (int j = 0; j < 10; j++) add(d, bq(nz(.04f, sr, t => exp(-t / .006f)), sr, 'b', rr(1400, 4200), 1.4f), sr * rr(.08f, .6f), rr(.05f, .14f)); return fade(norm(sat(d, 2.2f)), sr, .0004f, .25f); }   // 手榴弹：干脆的一炸
    // 炮弹、炸弹落下来的哨音：越近越低
    float[] fall(float T, float f0, float f1, float fl = 0) { int sr = LO; var d = mk(T, sr); double p = 0, q = 0; float w = rr(5, 8); var n = bq(nz(T, sr), sr, 'b', (f0 + f1) / 2, 1.1f); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, u = t / T, f = f0 + (f1 - f0) * sw(u) * (1 + .012f * sin(W2 * w * t)); p += f / sr; q += f * 2.02f / sr; d[i] = (.55f * S(p) + .16f * S(q) + n[i] * .9f) * (.06f + .94f * u * u) * (fl > 0 ? .6f + .4f * sin(W2 * fl * t) : 1) * sw((1 - u) / .02f); } return norm(d, .8f); }
    float[] bazS() { int sr = HI; float T = 1.5f; var d = mk(T, sr); var k = nz(T, sr, t => 1.3f * exp(-t / .006f) + .95f * sw(t / .01f) * exp(-t / .10f) + .30f * exp(-t / .38f)); slp(k, sr, t => 500 + 5200 * exp(-t / .07f) + 900 * exp(-t / .35f)); add(d, k, 0, 1.3f); tone(d, sr, rr(190, 220), rr(74, 86), .03f, .11f, 1, 0, .001f); add(d, bq(nz(.9f, sr, t => sw(t / .03f) * exp(-t / .26f)), sr, 'b', 2100, .6f), .05f * sr, .7f); return fade(norm(sat(d, 1.9f)), sr, .0005f, .3f); }   // 火箭筒：“呼”地一声窜出去
    float[] rktS() { int sr = LO; float T = 2.1f; var d = nz(T, sr, t => sw(t / .03f) * exp(-t / .62f)); wob(d, 120, .5f, 1.4f, .03f); slp(d, sr, t => 700 + 3600 * exp(-t / .5f)); bq(d, sr, 'p', 420, .8f, 7); add(d, nz(.05f, sr, t => exp(-t / .008f)), 0, 1.6f); return fade(norm(sat(norm(d), 1.8f)), sr, .002f, .5f); }                     // 机翼下的火箭弹：长长一声撕裂
    float[] sirS() { int sr = LO; float T = 4.2f; var d = mk(T, sr); double p = 0, q = 0; for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, u = t / T, f = 290 + 330 * sw(u * 1.15f) - 60 * sw((u - .88f) / .12f), a = sw(t / .5f) * sw((T - t) / .35f); p += f / sr; q += f * 1.006f / sr; d[i] = (tanh(2.2f * S(p)) * .5f + tanh(2.2f * S(q)) * .4f + .25f * S(2 * p)) * a * (.85f + .15f * sin(W2 * 6.3f * t)); } add(d, bq(nz(T, sr, t => .5f * sw(t) * sw((T - t) / .4f)), sr, 'b', 900, .7f), 0, .5f); return fade(norm(sat(d, 1.3f), .85f), sr, .01f, .2f); }   // 斯图卡的“耶利哥号角”
    float[] flkS() { int sr = LO; var d = mk(1.3f, sr); var k = nz(1.2f, sr, t => 1.4f * exp(-t / .005f) + .7f * exp(-t / .04f) + .16f * exp(-t / .3f)); slp(k, sr, t => 260 + 2600 * exp(-t / .03f)); add(d, k, 0, 1.4f); tone(d, sr, 150, 58, .02f, .12f, 1, 0, .002f); return fade(norm(sat(d, 1.9f)), sr, .0006f, .3f); }                         // 高炮弹在天上炸：干闷的一团
    // 导弹出筒：先一声闷响把它推出去，接着发动机点着；飞着的时候嘶嘶地响
    float[] mslS() { int sr = LO; float T = 2.6f; var d = mk(T, sr); add(d, slp(nz(.4f, sr, t => 1.3f * exp(-t / .007f) + .4f * exp(-t / .05f)), sr, t => 600 + 3600 * exp(-t / .03f)), 0, 1.4f); tone(d, sr, 190, 72, .03f, .10f, 1.2f, 0, .001f); var k = nz(T - .12f, sr, t => sw(t / .05f) * (.35f * exp(-t / .9f) + .8f * exp(-t / .22f))); wob(k, 150, .6f, 1.35f, .03f); slp(k, sr, t => 900 + 3200 * exp(-t / .6f)); bq(k, sr, 'p', 520, .8f, 6); add(d, k, .12f * sr, 1.1f); return fade(norm(sat(norm(d), 1.8f)), sr, .0008f, .6f); }
    float[] hissS() { int sr = LO; return rmsTo(lp(bq(nz(1.8f, sr), sr, 'b', 1500, .55f), sr, .2f), .13f); }

    // 四个略微失谐的电机，叠上桨叶切风和高频电流声。整段转数取整数，循环接缝处相位连续。
    float[] FpvHum()
    {
        const float duration = 2;
        var d = bq(nz(duration, LO), LO, 'b', 1440, .84f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / d.Length, air = .68f + .14f * sin(W2 * 7 * t) + .12f * sin(W2 * 19 * t);
            float a = d[i] * air;
            for (int j = 0; j < 4; j++)
            {
                float p = (424 + 5 * j) * t + .23f * j + .12f * sin(W2 * (j + 3) * t + j);
                a += .095f * S(p) + .165f * S(3 * p) + .084f * S(6 * p + .3f) + .034f * S(11 * p);
            }
            d[i] = a;
        }
        return rmsTo(d, .135f);
    }

    // ---------- 金属 ----------
    float[] ring(int sr, float T, (float f, float k, float a)[] L, float g, float at = .0006f) { var d = mk(T, sr); foreach (var (f, k, a) in L) { double p = R(); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, e = exp(-t / k); if (e < 1e-4f) break; p += f / sr; d[i] += S(p) * e * a * min(1, t / at); } } return norm(d, g); }
    float[] ping() { int sr = HI; float f = rr(1700, 2700); var d = ring(sr, .5f, [(f, .05f, 1), (f * 1.47f, .035f, .7f), (f * 2.13f, .02f, .5f), (f * .56f, .03f, .5f)], .7f); add(d, nz(.03f, sr, t => exp(-t / .0016f)), 0); if (R() < .7f) { double p = 0; float s = rr(3600, 2600); int n = (int)(sr * .36f), o = (int)(sr * .02f); for (int i = 0; i < n; i++) { float u = (float)i / n; p += s * (1 - .62f * u) / sr; d[o + i] += S(p) * .18f * sin(PI * min(1, u * 3)) * (1 - u) * (1 + .5f * (R() - .5f)); } } return fade(norm(d), sr, .0003f, .06f); }   // 子弹打在钢板上，弹飞
    float[] clang() { int sr = LO; float f = rr(240, 330); var d = ring(sr, 1.6f, [(f, .34f, 1), (f * 1.58f, .26f, .8f), (f * 2.24f, .17f, .7f), (f * 2.92f, .12f, .55f), (f * 4.1f, .07f, .5f), (f * .5f, .12f, .9f)], .8f); add(d, slp(nz(.5f, sr, t => exp(-t / .012f) + .2f * exp(-t / .08f)), sr, t => 700 + 6000 * exp(-t / .02f)), 0, 1.4f); return fade(norm(sat(norm(d), 1.8f)), sr, .0004f, .3f); }
    float[] debris() { int sr = LO; var d = mk(1.8f, sr); for (int i = 0; i < 22; i++) { float u = R(), f = rr(300, 1300); add(d, ring(sr, .35f, [(f, .05f, 1), (f * 1.6f, .035f, .7f), (f * 2.7f, .02f, .5f)], .8f), sr * (.01f + 1.3f * u * u), rr(.15f, .8f) * (1 - u * .6f)); } add(d, slp(nz(.6f, sr, t => exp(-t / .06f)), sr, 900), 0, 1.6f); return fade(norm(sat(norm(d), 1.5f)), sr, .001f, .3f); }   // 残骸着地、铁皮散架

    // ---------- 机器：循环声 ----------
    // 内燃机：每次点火一个闷脉冲，各缸轻重不一，再带点机械噪声
    float[] engine(float T, float hz, int cyl, float lo, float no, float ro)
    {
        int sr = LO, n = (int)MathF.Round(T * hz); var d = mk(T, sr); var a = new float[cyl]; for (int i = 0; i < cyl; i++) a[i] = rr(1 - ro, 1 + ro); var v = rep(4, () => { var k = nz(.07f, sr, t => min(1, t / .0012f) * (exp(-t / .006f) + .35f * exp(-t / .02f))); slp(k, sr, t => lo + lo * 7 * exp(-t / .006f)); return tone(k, sr, lo * 1.1f, lo * .55f, .006f, .014f, .9f); });
        for (int i = 0; i < n; i++) wrapAdd(d, Pick(v), (i + rr(-.05f, .05f) * ro * 2 + 1) % n / n * T * sr, a[i % cyl] * rr(.88f, 1.1f), rr(.95f, 1.06f)); if (no > 0) { var w = slp(nz(T, sr), sr, 2400); int m = (int)MathF.Round(T * hz / cyl); for (int i = 0; i < w.Length; i++) w[i] *= .6f + .4f * sin(W2 * i / w.Length * m); add(d, w, 0, no); } bq(d, sr, 'h', 38); return rmsTo(lp(d, sr, .2f, false), .17f);
    }
    float[] tracks() // 履带：一节一节铁板拍下去，夹着吱嘎
    {
        int sr = LO, n = 34; float T = 3.2f; var d = mk(T, sr); var K = rep(6, () => { float f = rr(380, 760); var r = ring(sr, .16f, [(f, .022f, 1), (f * 1.7f, .016f, .8f), (f * 2.9f, .010f, .7f)], .7f); return add(r, slp(nz(.08f, sr, t => exp(-t / .012f)), sr, 1600), 0, .9f); }); for (int j = 0; j < 2; j++) for (int i = 0; i < n; i++) wrapAdd(d, Pick(K), (i + j * .43f + rr(-.12f, .12f) + 1) % n / n * T * sr, rr(.4f, 1), rr(.8f, 1.25f));
        for (int j = 0; j < 5; j++) { var q = mk(rr(.12f, .3f), sr); float f = rr(1100, 1900); double p = 0; for (int i = 0; i < q.Length; i++) { float u = (float)i / q.Length; p += f * (1 + .10f * sin(u * 9) + .02f * (R() - .5f)) / sr; q[i] = tanh(3 * S(p)) * sin(PI * u); } wrapAdd(d, q, R() * T * sr, .12f); } return rmsTo(d, .15f);
    }
    // 旋翼：桨叶每秒扫过 hz 次，“啪嗒啪嗒”；底下垫着涡轮的啸叫
    float[] rotor(float hz, float sl, float wh, float wf) { int sr = LO, n = (int)MathF.Round(hz * 3); float T = n / hz; var d = mk(T, sr); for (int i = 0; i < n; i++) { var k = nz(.16f, sr, t => sw(t / .006f) * exp(-t / .030f)); slp(k, sr, t => 240 + 1500 * sl * exp(-t / .014f)); tone(k, sr, rr(84, 92), rr(46, 52), .016f, .05f, 1.5f * sl, 0, .004f); wrapAdd(d, k, (float)i / n * T * sr, (i % 2 > 0 ? .86f : 1) * rr(.94f, 1.05f)); } var w = slp(nz(T, sr), sr, 900); for (int i = 0; i < w.Length; i++) w[i] *= .55f + .45f * cos(W2 * i / w.Length * n); add(d, w, 0, .35f); if (wh > 0) { double c = Math.Round(wf * T), c2 = Math.Round(c * 1.503); for (int i = 0; i < d.Length; i++) { double u = (double)i / d.Length; d[i] += wh * (.10f * S(c * u) + .06f * S(c2 * u)); } } bq(d, sr, 'h', 34); return rmsTo(d, .17f); }
    float[] jetS() { int sr = LO; float T = 4.5f, g = 1, gt = 1; var d = slp(nz(T, sr), sr, 620); bq(d, sr, 'p', 140, .7f, 9); var h = bq(nz(T, sr), sr, 'b', 1500, .5f); for (int i = 0; i < d.Length; i++) { if (i % 340 == 0) gt = rr(.5f, 1.4f); g += (gt - g) * .01f; d[i] = d[i] * g + h[i] * .22f * g; } return rmsTo(lp(d, sr, .5f), .18f); }   // 喷气机：低沉的轰鸣加一层撕裂声
    float[] flameS() { int sr = LO; float T = 1.5f; var d = nz(T, sr, t => sw(t / .05f) * sw((T - t) / .35f)); wob(d, 260, .35f, 1.35f, .012f); slp(d, sr, t => 520 + 1700 * exp(-t / .16f) + 260 * sin(W2 * 7 * t)); bq(d, sr, 'p', 170, .8f, 8); add(d, bq(nz(T, sr, t => sw(t / .02f) * sw((T - t) / .25f)), sr, 'b', 3400, .7f), 0, .10f); return fade(norm(sat(norm(d), 1.8f)), sr, .004f, .1f); }   // 火焰喷射器：点着的油从管子里冲出去，呼噜噜地响
    float[] whistle() { int sr = HI; float T = rr(1, 1.35f), f = rr(2350, 2650), v = rr(26, 32); var d = mk(T, sr); double p = 0, q = 0; var n = bq(nz(T, sr), sr, 'b', f, 2.5f); for (int i = 0; i < d.Length; i++) { float t = (float)i / sr, tr = .5f + .5f * sin(W2 * v * t), e = sw(t / .05f) * sw((T - t) / .07f); p += f * (1 + .018f * tr + .03f * sw(t / .08f) - .03f) / sr; q += f * 1.063f / sr; d[i] = (S(p) * (.55f + .45f * tr) + .35f * S(q) * tr + n[i] * .22f) * e; } return fade(norm(d, .8f), sr, .004f, .03f); }   // 军官的哨子：豆子在里头打滚，一颤一颤
    float[] front() { int sr = LO; float T = 11; var d = mk(T, sr); for (int i = 0; i < 64; i++) { float L = rr(.7f, 1.6f); var k = nz(L, sr, t => sw(t / .05f) * exp(-t / (L * .24f))); slp(k, sr, _ => rr(62, 130)); wrapAdd(d, k, R() * T * sr, rr(.25f, 1) * 9); } bq(d, sr, 'h', 30); return rmsTo(d, .14f); }                     // 十几公里外的炮击：分不出个数，只是滚

    // ---------- 建筑、水、火 ----------
    float[] clack(int sr, float g) { var d = mk(.14f, sr); tone(d, sr, rr(170, 420), rr(90, 200), .012f, rr(.010f, .026f), .7f * g, 0, .001f); return add(d, slp(nz(.09f, sr, t => exp(-t / .012f)), sr, _ => rr(900, 2600)), 0, 1.1f * g); }   // 一块砖石落地：短促的闷响带一点脆
    float[] stone() { int sr = LO; var d = mk(1.5f, sr); tone(d, sr, rr(150, 190), 62, .03f, .09f, 1, 0, .001f); add(d, slp(nz(.4f, sr, t => exp(-t / .022f) + .2f * exp(-t / .12f)), sr, t => 900 + 4200 * exp(-t / .018f)), 0, 1.7f); for (int i = 0; i < 26; i++) { float u = R(); add(d, clack(sr, 1), sr * (.05f + 1.1f * u * u), rr(.08f, .5f) * (1 - u * .7f), rr(.8f, 1.5f)); } return fade(norm(sat(d, 1.7f)), sr, .001f, .3f); }
    float[] crash() // 整面墙、整座房子塌下来
    {
        int sr = LO; float T = 4.4f; var d = mk(T, sr); float G(float x) => exp(-x * x); var b = nz(T, sr, t => min(1, t / .25f) * (G((t - .75f) / .6f) + .35f * exp(-max(0, t - .8f) / .8f))); slp(b, sr, t => 170 + 720 * G((t - .7f) / .5f)); add(d, b, 0, 3.4f); tone(d, sr, 74, 34, .3f, .6f, .9f, .45f, .05f); for (int i = 0; i < 150; i++) { float u = (R() + R() + R()) / 3; add(d, clack(sr, 1), sr * (.08f + 3.1f * u * (.4f + .6f * R())), rr(.12f, .8f), rr(.55f, 1.5f)); }
        for (int i = 0; i < 9; i++) add(d, bq(nz(.09f, sr, q => exp(-q / rr(.005f, .018f))), sr, 'b', rr(420, 1700), 1.3f), sr * rr(.02f, .8f), rr(.4f, 1.1f)); return fade(norm(sat(d, 1.6f)), sr, .004f, 1.1f);
    }
    float[] smash() { int sr = LO; float T = .95f; var d = mk(T, sr); tone(d, sr, 190, 70, .03f, .09f, 1); add(d, slp(nz(.3f, sr, t => exp(-t / .03f)), sr, t => 700 + 2600 * exp(-t / .02f)), 0, 1.1f); for (int i = 0; i < 11; i++) add(d, bq(nz(.05f, sr, t => exp(-t / .006f)), sr, 'b', rr(900, 3200), 1.6f), sr * (.01f + .3f * R() * R()), rr(.3f, .9f)); return fade(norm(sat(d, 1.8f)), sr, .001f, .2f); }          // 实心弹打进木头：闷响加木片崩裂
    float[] splash() { int sr = LO; float T = 2.2f; float G(float t, float m, float s) => exp(-(t - m) * (t - m) / s); var d = nz(T, sr, t => min(1, t / .02f) * (exp(-t / .10f) + .55f * G(t, .55f, .05f) + .35f * exp(-t / .7f))); slp(d, sr, t => 900 + 3600 * exp(-t / .12f) + 1500 * G(t, .6f, .08f)); bq(d, sr, 'h', 140); tone(d, sr, 150, 48, .05f, .14f, .5f); return fade(norm(sat(d, 1.3f)), sr, .002f, .4f); }   // 水柱
    float[] crack() { int sr = LO; float T = 4.2f, t = 0; var d = mk(T, sr); for (int i = 0; i < 34; i++) { add(d, bq(nz(.09f, sr, q => exp(-q / rr(.005f, .016f))), sr, 'b', rr(420, 2300), 1.2f), t * sr, rr(.35f, 1)); t += rr(.012f, .13f) * (1 - i / 60f); } float e = t + .5f; add(d, slp(nz(1.4f, sr, q => min(1, q / .02f) * exp(-q / .35f)), sr, 620), e * sr, 1.3f); tone(d, sr, 96, 40, .1f, .3f, 1, e); add(d, dirt(), (e + .1f) * sr, .6f); return fade(norm(sat(d, 1.5f)), sr, .002f, .5f); }   // 大树、木架折断：先是一串撕裂声，再整根砸下来
    float[] fire() { int sr = LO; float T = 5; var d = nz(T, sr, t => .35f * (.7f + .3f * sin(W2 * t * .8f))); slp(d, sr, 520); for (int i = 0; i < 90; i++) wrapAdd(d, bq(nz(.03f, sr, t => exp(-t / .003f)), sr, 'b', rr(1200, 5000), 1.5f), R() * T * sr, rr(.2f, 1.1f)); return rmsTo(lp(d, sr, .4f), .16f); }

    // ---------- 清单 ----------
    // 点射的发数和每发间隔（秒），和 w1_arms.js 的 BURST 一致
    public static readonly Dictionary<string, (int n, float iv)> Burst = new() { ["lew"] = (4, .11f), ["m08"] = (4, .115f), ["cha"] = (2, .23f), ["bar"] = (3, .11f), ["mp"] = (4, .12f), ["smg"] = (4, .12f), ["vil"] = (8, .042f), ["hmg"] = (5, .115f), ["m34"] = (5, .072f), ["m42"] = (7, .050f), ["gar"] = (1, .2f), ["garS"] = (2, .21f), ["stg"] = (3, .10f), ["pps"] = (6, .066f), ["m16"] = (3, .085f), ["m4sd"] = (3, .085f), ["m250sd"] = (6, .072f), ["m60"] = (5, .105f), ["saw"] = (6, .072f), ["akm"] = (3, .10f), ["ak7"] = (3, .092f), ["pkm"] = (6, .085f), ["sks"] = (1, .2f), ["m50"] = (4, .12f), ["ac"] = (3, .16f), ["mini"] = (34, .016f), ["gat2"] = (30, .02f), ["agsS"] = (4, .16f), ["avc"] = (9, .044f) };
    // 名字、采样率、份数、怎么算、音量是否按循环声归一。前面的先算
    public readonly record struct Item(string Key, int Sr, int N, Func<Syn, float[]> F, bool Loop = false);
    static Item q(string k, int sr, int n, Func<Syn, float[]> f, bool loop = false) => new(k, sr, n, f, loop);
    static Item B(string k, int sr, int n, string b, float w, float k2 = 1, int m = 0) { var (c, iv) = Burst[b]; if (m > 0) c = m; bool far = sr == LO; return new(k, sr, n, s => s.burst(c, iv * k2, w, far)); }
    public static readonly Item[] List =
    [
        q("mus", HI, 6, s => s.musket()), q("musF", LO, 6, s => s.musketFar()), q("can", HI, 4, s => s.cannon()), q("canF", LO, 4, s => s.cannonFar()), q("rifle", HI, 4, s => s.rifle()), q("rifF", LO, 4, s => s.rifF()), q("wind", LO, 1, s => s.wind(), true), q("rattle", LO, 3, s => s.rattle()), q("drA", HI, 3, s => s.drums(true)), q("drT", HI, 3, s => s.drums(false)), q("bass", LO, 2, s => s.bass()), q("tramp", LO, 4, s => s.tramp()),
        q("steel", HI, 5, s => s.steel()), q("sabre", HI, 4, s => s.sabre()), q("wood", HI, 4, s => s.wood()), q("rodU", HI, 2, s => s.rod(true)), q("rodD", HI, 2, s => s.rod(false)), q("flesh", LO, 3, s => s.flesh()), q("body", LO, 3, s => s.body()), q("grunt", LO, 8, s => s.grunt()), q("cry", LO, 9, s => s.cry()), q("yell", LO, 6, s => s.yell()), q("dirt", LO, 3, s => s.dirt()),
        q("trot", LO, 1, s => s.herd(.72f, 4, [0, .02f, .5f, .52f], 11, .9f, 16), true), q("gallop", LO, 1, s => s.herd(.50f, 6, [0, .12f, .30f, .44f], 13, 1.15f, 22), true), q("walk", LO, 1, s => s.herd(1.15f, 2, [0, .25f, .5f, .75f], 9, .6f, 12), true), q("runL", LO, 1, s => s.runLoop(), true), q("hurrah", LO, 3, s => s.hurrah()), q("vive", LO, 3, s => s.vive()), q("roar", LO, 3, s => s.roar()), q("brawl", LO, 2, s => s.brawl(), true),
        q("neigh", LO, 4, s => s.neigh()), q("snort", LO, 3, s => s.snort()), q("horseF", LO, 2, s => s.horseFall()), q("ball", LO, 2, s => s.ball()), q("zip", HI, 4, s => s.zip()), q("groan", LO, 4, s => s.groan()), q("roll", HI, 1, s => s.roll()), q("wheels", LO, 1, s => s.wheels(), true), q("trump", LO, 1, s => s.trump()), q("bugle", LO, 1, s => s.bugle()), q("lark", LO, 3, s => s.lark()),
        q("twang", HI, 4, s => s.twang()), q("whoosh", LO, 3, s => s.whoosh()), q("thud", LO, 3, s => s.thud()), q("conch", LO, 1, s => s.conch()), q("whoop", LO, 2, s => s.whoop()), q("hue", LO, 2, s => s.huehue()), q("tepo", HI, 2, s => s.tepo()), q("gat", LO, 1, s => s.gatling(), true), q("shell", LO, 3, s => s.shellB()), q("horn", LO, 2, s => s.horn()), q("gong", LO, 1, s => s.gong()),
        q("bara", LO, 5, s => s.bara()), q("gruff", LO, 3, s => s.gruff()), q("bigstep", LO, 3, s => s.bigstep()), q("bigfall", LO, 2, s => s.bigfall()), q("elwalk", LO, 1, s => s.elwalk(), true), q("stone", LO, 3, s => s.stone()), q("crash", LO, 2, s => s.crash()), q("smash", LO, 3, s => s.smash()), q("fire", LO, 2, s => s.fire(), true), q("splash", LO, 3, s => s.splash()), q("crack", LO, 2, s => s.crack()), q("rain", HI, 1, s => s.rain(), true),
        // 一战、二战
        B("hmg", HI, 3, "hmg", 1.06f), B("hmgF", LO, 3, "hmg", 1.1f), B("lew", HI, 3, "lew", 1), B("lewF", LO, 2, "lew", 1.04f), q("gren", HI, 3, s => s.gren()), q("heb", LO, 4, s => s.heb()), q("tube", LO, 2, s => s.tube()), q("whis", LO, 3, s => s.fall(1.5f, 1900, 880)), q("flut", LO, 2, s => s.fall(1.2f, 900, 620, 17)), B("cha", HI, 2, "cha", 1.05f), B("smg", HI, 2, "mp", .82f), B("vil", HI, 2, "vil", .78f),
        q("ping", HI, 5, s => s.ping()), q("clang", LO, 3, s => s.clang()), q("tank", LO, 1, s => s.engine(3.2f, 46, 6, 150, .35f, .34f), true), q("trk", LO, 1, s => s.tracks(), true), q("car", LO, 1, s => s.engine(2.6f, 62, 4, 210, .45f, .22f), true), q("aero", LO, 1, s => s.engine(2.8f, 118, 9, 300, .55f, .16f), true), q("flam", LO, 2, s => s.flameS()), q("whst", HI, 2, s => s.whistle()), q("front", LO, 1, s => s.front(), true), q("debr", LO, 2, s => s.debris()),
        B("m34", HI, 3, "m34", 1.02f), B("m42", HI, 3, "m42", 1), B("m42F", LO, 3, "m42", 1.06f, 1.15f, 6), B("stg", HI, 2, "stg", .92f), B("pps", HI, 3, "pps", .80f), B("ac", HI, 2, "ac", 1.42f), B("acF", LO, 2, "ac", 1.5f), q("garS", HI, 3, s => s.garS()), q("clip", HI, 2, s => s.clip8()), q("bazS", HI, 2, s => s.bazS()), q("rktS", LO, 2, s => s.rktS()), q("siren", LO, 1, s => s.sirS()), q("flkS", LO, 3, s => s.flkS()), q("tank2", LO, 1, s => s.engine(2.8f, 74, 12, 190, .40f, .18f), true),
        // 冷战
        B("m16", HI, 3, "m16", .80f), B("akm", HI, 3, "akm", 1), B("ak7", HI, 3, "ak7", .78f), q("arF", LO, 3, s => s.burst(3, .09f, .95f, true)), B("m60", HI, 3, "m60", 1), B("pkm", HI, 3, "pkm", 1.03f), B("saw", HI, 3, "saw", .82f), B("m50", HI, 3, "m50", 1.26f), B("avc", HI, 2, "avc", 1.3f), q("c1", HI, 3, s => s.burst(1, .1f, 1.42f)), q("c1F", LO, 3, s => s.burst(1, .1f, 1.5f, true)), q("mini", LO, 2, s => s.gat(62, .55f, 1)), q("gatF", LO, 2, s => s.gat(62, .55f, 1, true)), q("gat2", LO, 2, s => s.gat(50, .6f, 1.5f)),
        q("agsS", LO, 2, s => s.agsS()), q("rot2", LO, 1, s => s.rotor(10.8f, 1, .3f, 640), true), q("rot4", LO, 1, s => s.rotor(17.5f, .55f, .8f, 880), true), q("rotB", LO, 1, s => s.rotor(11.5f, .8f, .7f, 520), true), q("jet", LO, 1, s => s.jetS(), true), q("mslS", LO, 2, s => s.mslS()), q("hiss", LO, 1, s => s.hissS(), true),
        .. SeaItems(),                                                       // 海战的，在 SynthSea.cs
        // 新音效接在旧清单后，保持旧音效按序号使用的随机种子。
        q("m4sd", HI, 3, s => s.QuietBurst("m4sd", false)), q("m4sdF", LO, 2, s => s.QuietBurst("m4sd", true)),
        q("m250sd", HI, 3, s => s.QuietBurst("m250sd", false)), q("m250sdF", LO, 2, s => s.QuietBurst("m250sd", true)),
        q("fpv", LO, 1, s => s.FpvHum(), true),
    ];
}
