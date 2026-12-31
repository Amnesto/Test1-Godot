using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

// 不用耳朵检查声音：dev=SndTest clips=1 逐个波形量长度、电平、频谱重心、连发的发数和间隔、循环接缝
//   law=1 量混音：音量和距离、声速延迟、低通、左右、混响拖尾、限幅；mix=秒数 scene=… 把 FxTest 的剧本离线混成 wav=文件
//   events=1 每一种事件都发一遍，看有没有声音、有没有出错；看不见的敌人离得远时听不听得到
//   live=5 scene=… 真的开声卡放几秒（总线静音），看有没有断流
//   gen=1 不用缓存，重新合成一遍量时间
public sealed class SndTest : IDev
{
    Main _m; readonly List<string> _bad = []; static readonly System.Globalization.CultureInfo CI = System.Globalization.CultureInfo.InvariantCulture;
    void Ok(bool b, string s) { if (!b) { _bad.Add(s); GD.Print("  不对：" + s); } }

    public void Start(Main m)
    {
        _m = m; if (m.Args.ContainsKey("gen") && File.Exists(Bank.File)) File.Delete(Bank.File); Bank.Start().Wait(); long by = Bank.All.Sum(c => c.D.Length * 2L); GD.Print($"波形 {Bank.All.Count()} 段 {Bank.All.Sum(c => c.Sec):F0} 秒 {by / 1e6:F1} MB  {(Bank.Cached ? "读缓存" : "合成")} {Bank.Ms:F0} ms");
        if (m.Args.ContainsKey("clips")) Clips(); if (m.Args.ContainsKey("law")) Law(); if (m.Args.ContainsKey("events")) Events(); if (m.Args.ContainsKey("mix")) Mix(); if (m.Args.ContainsKey("live")) { AudioServer.SetBusMute(0, true); _live = new FxTest(); _live.Start(m); return; } GD.Print(_bad.Count == 0 ? "声音检查：都对" : $"声音检查：{_bad.Count} 处不对"); m.GetTree().Quit(_bad.Count);
    }
    FxTest _live; double _lt; double _cpu; int _fn;
    public void Frame(double dt)
    {
        if (_live == null) return; _live.Frame(dt); _lt += dt; if (_lt > 1) { _cpu += _m.Stage.Part<AudioPart>().Ms; _fn++; } if (_lt < _m.Num("live", 5)) return; var x = _m.Stage.Part<AudioPart>().Mix; GD.Print($"实放 {_lt:F1} 秒 {_fn} 帧：混音一块 {x.Ms:F3} ms，正在响 {x.Live}，放了 {x.Started}，挤掉 {x.Dropped}，断流 {x.Skips}，峰 {x.Peak:F2}；主线程每帧 {_cpu / _fn:F3} ms，占整帧 {x.Ms / 11.61f * 100:F1}% 个核心"); Ok(x.Skips == 0, "断流"); Close(); _m.GetTree().Quit(_bad.Count);
    }
    public void Close() { _live?.Close(); _live = null; }

    // ---- 量 ----
    static float Db(float x) => 20 * MathF.Log10(MathF.Max(1e-9f, x));
    static float Rms(ReadOnlySpan<float> d) { double s = 0; foreach (float x in d) s += x * (double)x; return (float)Math.Sqrt(s / Math.Max(1, d.Length)); }
    static float Top(ReadOnlySpan<float> d) { float m = 0; foreach (float x in d) m = MathF.Max(m, MathF.Abs(x)); return m; }
    // 功率谱重心（赫兹），4096 点窗，全程平均
    static float Centre(float[] d, int sr, out float low)
    {
        const int N = 4096; var pw = new double[N / 2]; for (int o = 0; o < Math.Max(1, d.Length - N / 2); o += N / 2) { var r = new double[N]; var q = new double[N]; for (int i = 0; i < N && o + i < d.Length; i++) r[i] = d[o + i] * (.5 - .5 * Math.Cos(Math.Tau * i / N)); Fft(r, q); for (int i = 1; i < N / 2; i++) pw[i] += r[i] * r[i] + q[i] * q[i]; }
        double s = 0, t = 0, l = 0; for (int i = 1; i < N / 2; i++) { double f = (double)i * sr / N; s += pw[i] * f; t += pw[i]; if (f < 250) l += pw[i]; } low = (float)(l / Math.Max(1e-20, t)); return (float)(s / Math.Max(1e-20, t));
    }
    static void Fft(double[] r, double[] m)
    {
        int n = r.Length; for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { (r[i], r[j]) = (r[j], r[i]); (m[i], m[j]) = (m[j], m[i]); } }
        for (int len = 2; len <= n; len <<= 1) for (int k = 0; k < len / 2; k++) { double a = -Math.Tau * k / len, c = Math.Cos(a), s = Math.Sin(a); for (int i = k; i < n; i += len) { int j = i + len / 2; double x = r[j] * c - m[j] * s, y = r[j] * s + m[j] * c; r[j] = r[i] - x; m[j] = m[i] - y; r[i] += x; m[i] += y; } }
    }
    static float[] F(Wave w) { var d = new float[w.D.Length]; for (int i = 0; i < d.Length; i++) d[i] = w.D[i] / 32768f; return d; }
    // 连发的间隔：包络自相关在 iv 附近的峰
    static float Period(float[] d, int sr, float guess)
    {
        int h = sr / 1000, n = d.Length / h; var e = new float[n]; for (int i = 0; i < n; i++) e[i] = Rms(d.AsSpan(i * h, h)); var g = new float[n]; for (int i = 1; i < n; i++) g[i] = MathF.Max(0, e[i] - e[i - 1]); float best = 0, at = 0; for (float p = guess * .6f; p <= guess * 1.6f; p += .0005f) { double s = 0; int k = 0; float lag = p * 1000; for (int i = 0; i + lag + 1 < n; i++, k++) { int j = (int)(i + lag); float f = i + lag - j; s += g[i] * (g[j] * (1 - f) + g[j + 1] * f); } s /= Math.Max(1, k); if (s > best) { best = (float)s; at = p; } } return at;
    }

    void Clips()
    {
        foreach (var g in Bank.All.GroupBy(c => c.Key))
        {
            var a = g.Select(F).ToArray(); var w = g.First(); float pk = a.Max(d => Top(d)), rms = a.Average(d => Rms(d)), lo = 0, ce = a.Average(d => { float c = Centre(d, w.Sr, out float l); lo += l / a.Length; return c; }), dc = a.Max(d => MathF.Abs(d.Average())); string ex = "";
            if (Syn.Burst.TryGetValue(w.Key, out var b)) { float p = Period(a[0], w.Sr, b.iv); ex = $" 连发 {b.n}×{b.iv:F3}，量得 {p:F3}"; Ok(MathF.Abs(p - b.iv) < b.iv * (b.n < 5 ? .13f : .06f) + .002f, $"{w.Key} 的射速 {p:F3} 应为 {b.iv:F3}"); Ok(w.Sec > b.n * b.iv, w.Key + " 太短，装不下整串"); }
            if (w.Loop) { float seam = a.Max(d => MathF.Abs(d[0] - d[^1])), step = a.Average(d => { double s = 0; for (int i = 1; i < d.Length; i++) s += MathF.Abs(d[i] - d[i - 1]); return (float)(s / d.Length); }); ex += $" 接缝 {seam / step:F1}"; Ok(seam < step * 9 + .004f, w.Key + " 循环接缝有咔哒声"); }
            else Ok(a.All(d => MathF.Abs(d[^1]) < .03f), w.Key + " 结尾没有收到零"); Ok(pk is > .2f and <= 1.0001f, $"{w.Key} 峰值 {pk:F2}"); Ok(dc < .035f, $"{w.Key} 直流 {dc:F3}"); Ok(a.All(d => d.All(float.IsFinite)), w.Key + " 有坏数");
            GD.Print($"{w.Key,-8}{a.Length}×{a.Average(d => (float)d.Length / w.Sr),5:F2}s {w.Sr / 1000}k 峰 {pk:F2} 均 {Db(rms),6:F1}dB 重心 {ce,5:F0}Hz 低频 {lo * 100,3:F0}%{ex}");
        }
    }

    // 混音器：放一个 1000 赫兹的纯音，量出来的和公式比
    void Law()
    {
        var L = new float[Mixer.BL]; var R = new float[Mixer.BL]; Wave Tone(float f, float sec, float a = 1) { var s = new short[(int)(sec * 44100)]; for (int i = 0; i < s.Length; i++) s[i] = (short)(32767 * a * MathF.Sin(MathF.Tau * f * i / 44100)); return new Wave { Key = "t", Sr = 44100, D = s }; }
        (float[] l, float[] r) Run(Mixer x, float sec) { var l = new List<float>(); var r = new List<float>(); for (int i = 0; i < sec * 44100 / Mixer.BL; i++) { x.Block(L, R); l.AddRange(L); r.AddRange(R); } return ([.. l], [.. r]); }
        const float mk = 2.11f * .8f; int lag = 5 * 16; // 小信号的总增益、限幅器的提前量
        foreach (float g in new[] { .1f, .03f, .01f }) { var x = new Mixer(); x.Push(new Cue { C = Tone(1000, .5f), Delay = .25f, Gain = g, Lp = 16000, Rate = 1 }); x.Flush(true); var (l, r) = Run(x, 1); int on = Array.FindIndex(l, v => MathF.Abs(v) > g * mk * .02f); float t = (on - lag) / 44100f, v = Rms(l.AsSpan(on + 4000, 8000)) * MathF.Sqrt(2), want = g * mk * MathF.Sqrt(.5f); GD.Print($"音量 {g}: 开始 {t * 1000:F2} ms（应 250），电平 {v:F4}（应 {want:F4}）左右差 {Db(v / (Rms(r.AsSpan(on + 4000, 8000)) * MathF.Sqrt(2))):F2} dB"); Ok(MathF.Abs(t - .25f) < .0008f, "延迟不对"); Ok(g > .05f || MathF.Abs(v / want - 1) < .04f, "电平不对"); }
        foreach (float d in new[] { 0f, 85, 170, 340, 680 }) { float fc = MathF.Max(320, 16000 / (1 + d / 85)); float G(float f) { var x = new Mixer(); x.Push(new Cue { C = Tone(f, .6f), Gain = .02f, Lp = fc, Rate = 1 }); x.Flush(true); var (l, _) = Run(x, .5f); return Rms(l.AsSpan(6000, 12000)) * MathF.Sqrt(2) / (.02f * mk * MathF.Sqrt(.5f)); } float a = G(200), b = fc < 20000 ? G(fc) : 0; GD.Print($"低通 {d,4} 米: 截止 {fc:F0} Hz，200 Hz {Db(a):F2} dB，截止点 {Db(b):F2} dB"); Ok(MathF.Abs(Db(b) - .3f) < 1.2f, "低通截止点不对"); }
        { var x = new Mixer(); x.Push(new Cue { C = Tone(700, .3f), Gain = .05f, Lp = 16000, Rate = 1, Pan = .88f }); x.Flush(true); var (l, r) = Run(x, .25f); float q = Rms(r.AsSpan(5000, 5000)) / Rms(l.AsSpan(5000, 5000)), w = MathF.Tan(1.88f * MathF.PI / 4); GD.Print($"最右 .88: 右比左大 {Db(q):F1} dB（应 {Db(w):F1}）"); Ok(MathF.Abs(Db(q) - Db(w)) < .3f, "左右不对"); }
        {   // 混响：一声短促的咔，量拖尾衰减 60 分贝要多久、能量
            var c = new Wave { Key = "c", Sr = 44100, D = new short[600] }; var rr = new Random(3); for (int i = 0; i < 600; i++) c.D[i] = (short)(rr.Next(-30000, 30000)); var x = new Mixer(); x.Push(new Cue { C = c, Gain = .001f, Lp = 16000, Rate = 1, Wet = 60 }); x.Flush(true); var (l, r) = Run(x, 3.2f); float A(float t) => Db(Rms(l.AsSpan((int)(t * 44100), 4410))); float a = A(.15f), b = A(1.15f), t60 = 60 / MathF.Max(.1f, a - b); int first = Array.FindIndex(l, 1400, v => MathF.Abs(v) > .0005f); GD.Print($"混响: .15 秒 {a:F1} dB，1.15 秒 {b:F1} dB，衰减 60 dB 要 {t60:F2} 秒；左右相关 {Corr(l, r, 8000, 40000):F2}；最早的回声 {(first - lag) / 44.1f:F0} ms；重心 {Centre(l[6000..60000], 44100, out _):F0} Hz"); Ok(t60 is > .8f and < 4, "混响长度不对"); Ok(MathF.Abs(Corr(l, r, 8000, 40000)) < .3f, "混响左右太像");
        }
        {   // 压住：几十个满幅的声音叠在一起，不许削顶
            var x = new Mixer(); for (int i = 0; i < 60; i++) x.Push(new Cue { C = Tone(60 + i * 37, 1), Gain = .8f, Lp = 16000, Rate = 1, Pri = true, Delay = .2f }); x.Flush(true); var (l, r) = Run(x, 1.4f); GD.Print($"叠 60 个满幅: 峰 {MathF.Max(Top(l), Top(r)):F3}，超 1 的 {x.Clipped} 个，压缩 {x.Reduce:F1} dB"); Ok(x.Clipped == 0 && MathF.Max(Top(l), Top(r)) < .95f, "限幅没压住");
        }
        {   // 忙的时候：96 个声音、40 个循环
            var x = new Mixer(); var all = Bank.All.Where(c => c.Loop).ToArray(); for (int f = 0; f < 300; f++) { for (int i = 0; i < 40; i++) x.Push(new Cue { C = all[i % all.Length], Key = 1 + i, Gain = .05f, Lp = 3000 + i * 100, Rate = 1, Wet = .3f }); for (int i = 0; i < 6; i++) x.Push(new Cue { C = Bank.Get(Bank.Id("canF"), i), Gain = .1f, Lp = 5000, Rate = 1, Wet = .5f, Delay = i * .01f }); x.Flush(true); x.Block(L, R); } GD.Print($"满载 {x.Live} 个声音: 一块（{Mixer.BL / 44.1f:F1} ms）算 {x.Ms:F3} ms，占一个核心 {x.Ms / (Mixer.BL / 44.1f) * 100:F1}%；折合每帧 {x.Ms / (Mixer.BL / 44.1f) * 16.7f:F2} ms，挤掉 {x.Dropped}"); Ok(x.Ms / (Mixer.BL / 44.1f) * 16.7f < 1, "混音太慢");
        }
    }
    static float Corr(float[] a, float[] b, int i, int n) { double x = 0, y = 0, z = 0; for (int k = i; k < i + n; k++) { x += a[k] * b[k]; y += a[k] * a[k]; z += b[k] * b[k]; } return (float)(x / Math.Sqrt(y * z + 1e-20)); }

    // 每一种事件发一遍：在镜头前 20 米；参数取几种常见的
    void Events()
    {
        AudioPart.Offline = true; string sc0 = _m.Arg("scene", "muskets"); _m.Args["parts"] = "Audio"; _m.Args["scene"] = "quiet"; _m.Args["t0"] = "0"; _m.Args["noland"] = "1"; new FxTest().Start(_m); var s = _m.Stage; var a = s.Part<AudioPart>(); var db = PhysDb.Get; var L = new float[Mixer.BL]; var R = new float[Mixer.BL]; var quiet = new HashSet<EvT> { EvT.None, EvT.Msg, EvT.Chip, EvT.Crater, EvT.FireOut, EvT.Fire, EvT.Over }; var sb = new List<string>(); void Bare(int n) { for (int i = 0; i < n; i++) s.Frame(1 / 60.0); }
        Bare(30); var p = Stage.N(s.Eye) + new System.Numerics.Vector3(3, -1, -20); int Am(string k) => db.AmmoBy.TryGetValue(k, out var q) ? q.Id : 0;
        (int st, float top) Fire(params Ev[] E)
        {
            for (int i = 0; i < 260; i++) a.Mix.Block(L, R); int c0 = a.Mix.Started; s.Events.Clear(); int blocks = 90;
            foreach (var e in E) a.On(e);
            if (E.Length == 1 && E[0].T == EvT.Break)
            {
                // 溃退的四声喊从队伍周围发出，最晚等 1.4 秒才喊，另算声速。只交这四声，免把环境声算进去。
                int u = E[0].A; float x = Mathf.Lerp(s.A.U[u].X, s.B.U[u].X, s.Al), z = Mathf.Lerp(s.A.U[u].Z, s.B.U[u].Z, s.Al);
                float far = s.Eye.DistanceTo(new Vector3(x, s.Ground.Y(x, z) + 1.5f, z)) + 12;   // 横纵各偏最多 8 米
                blocks = 1 + (int)((1.4f + far / 340) * Mixer.SR / Mixer.BL); a.Mix.Flush(false);
            }
            else s.Frame(1e-6);
            float m = 0; for (int i = 0; i < blocks; i++) { a.Mix.Block(L, R); m = MathF.Max(m, MathF.Max(Top(L), Top(R))); } return (a.Mix.Started - c0, m);
        }
        Fire(); Fire(); var idle = Fire(); foreach (EvT t in Enum.GetValues<EvT>()) if (t < EvT.Broadside)
        {
            var e = new Ev { T = t, P = p, V = new System.Numerics.Vector3(0, -30, -300), A = 0, B = s.Units[0].O, C = Am("r98"), F = 1, G = 0 }; switch (t) { case EvT.Gun: e.B = 0; e.C = Am("g75"); break; case EvT.Launch: e.C = Am("rpg7"); break; case EvT.Arrow: e.C = Am("arrow"); break; case EvT.Throw: e.C = Am("gren"); break; case EvT.Boom: e.A = Am("h155"); e.B = -1; e.F = 7; e.C = 0; break; case EvT.Impact: e.A = 1; e.C = Am("g6"); break; case EvT.Splash: e.A = 2; e.C = Am("g6"); break; case EvT.Airburst: e.C = Am("shr75"); break; case EvT.HullHit: case EvT.HullPen: case EvT.HullDead: e.F = 88; break; case EvT.Capture: e.Fac = 0; break; case EvT.Ricochet: e.C = Am("g6"); break; case EvT.Clash: e.C = -1; break; }
            Bare(20); var (n, top) = Fire(e); sb.Add($"{t} {n - idle.st}/{top:F2}"); if (!quiet.Contains(t)) Ok(n > idle.st, "事件没有声音：" + t); if (t == EvT.Break) Ok(n == 4, $"溃退应喊四声，实放 {n} 声");
        }
        GD.Print("事件 声数/峰值： " + string.Join("  ", sb));
        // 弹药表里每一种都打一发，确认没有落空的
        int none = 0; foreach (var am in db.Ammo) { var K = am.M * am.V0 * am.V0 > 40000 ? EvT.Gun : EvT.Shot; var (n, _) = Fire(new Ev { T = K, P = p, V = new System.Numerics.Vector3(0, 0, -1), A = 0, B = s.Units[0].O + 1 + am.Id % 8, C = am.Id }); if (n <= idle.st) { none++; GD.Print($"  {am.Key} 没有枪炮声"); } Bare(40); } Ok(none == 0, "有弹药打出去没声音"); GD.Print($"弹药 {db.Ammo.Length} 种都试过");
        // 敌人躲着：镜头贴着它，我方在远处
        int foe = Array.FindIndex(s.Units, u => u.Fac != s.Me); foreach (bool all in new[] { true, false }) { s.SeeAll = all; Bare(40); var q = Stage.N(s.Eye) + new System.Numerics.Vector3(0, 0, -6); var (n, top) = Fire(new Ev { T = EvT.Shot, P = q, V = new System.Numerics.Vector3(0, 0, 1), A = foe, B = s.Units[foe].O + 3, C = Am("r98") }); GD.Print($"敌人开一枪，{(all ? "看得见" : "看不见")}: {n - idle.st} 声 峰 {top:F3}"); }
        s.Close(); _m.Stage = null; AudioPart.Offline = false; _m.Args["scene"] = sc0;
    }

    // 剧本离线混音：画面一帧 1/60 秒，混音跟着走；模拟在后台算，等它算完再往前
    void Mix()
    {
        AudioPart.Offline = true; foreach (string sc in _m.Arg("scene", "muskets").Split('+'))
        {
            _m.Args["parts"] = "Audio"; _m.Args["scene"] = sc; _m.Args["t0"] = "0"; _m.Args["noland"] = "1"; var fx = new FxTest(); fx.Start(_m); var s = _m.Stage; var a = s.Part<AudioPart>(); float sec = _m.Num("mix", 20); int want = (int)(sec * 44100); var o = new List<float>(want * 2); var L = new float[Mixer.BL]; var R = new float[Mixer.BL]; double cpu = 0, worst = 0, blk = 0; int fr = 0, nb = 0, live = 0; var near = new List<float>();
            for (double t = 0; t < sec; t += 1 / 60.0)
            {
                long q0 = Stopwatch.GetTimestamp(); s.Frame(1 / 60.0); double ms = Stopwatch.GetElapsedTime(q0).TotalMilliseconds; fr++; if (t > 1) { cpu += ms; worst = Math.Max(worst, ms); } while (s.Host.Alpha >= 1) { System.Threading.Thread.Sleep(1); s.Frame(0); } while (o.Count < t * 44100 * 2) { long b0 = Stopwatch.GetTimestamp(); a.Mix.Block(L, R); blk += Stopwatch.GetElapsedTime(b0).TotalMilliseconds; nb++; live = Math.Max(live, a.Mix.Live); for (int i = 0; i < Mixer.BL; i++) { o.Add(L[i]); o.Add(R[i]); } }
            }
            var d = o.ToArray(); var mono = new float[d.Length / 2]; for (int i = 0; i < mono.Length; i++) mono[i] = (d[i * 2] + d[i * 2 + 1]) * .5f; float c = Centre(mono, 44100, out float low); string seg = string.Join(" ", Enumerable.Range(0, (int)sec).Select(i => Db(Rms(mono.AsSpan(i * 44100, Math.Min(44100, mono.Length - i * 44100)))).ToString("F0", CI)));
            GD.Print($"{sc}: {sec:F0} 秒 峰 {Top(d):F3} 均 {Db(Rms(d)):F1} dB 重心 {c:F0} Hz 低频 {low * 100:F0}%  放了 {a.Mix.Started} 声 最多同时 {live} 挤掉 {a.Mix.Dropped} 超限 {a.Mix.Clipped}；主线程每帧 {cpu / fr:F3} ms（最慢 {worst:F2}，含模拟快照），混音每帧 {blk / sec / 60:F3} ms"); GD.Print("  每秒电平 " + seg); Ok(a.Mix.Clipped == 0, sc + " 削顶"); Ok(Top(d) > .02f, sc + " 几乎没声"); Ok(blk / sec / 60 < 1, sc + " 混音太慢");
            string f = _m.Arg("wav", ""); if (f != "") Bank.Wav(f.Replace("*", sc), d, 44100, 2); s.Close(); _m.Stage = null;
        }
        AudioPart.Offline = false;
    }
}
