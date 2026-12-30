using System;
using System.Collections.Generic;
using Era.Sim;
using Godot;

namespace Era.View;

// 声音。全部波形由程序合成（Audio/Synth.cs、SynthWar.cs），第一次启动时后台算好存在 user://（Bank.cs）；
// 混音在自己的线程里（Mixer.cs）；这里决定什么时候、在哪里、放什么：
//   AudioPart.cs     总装、公共接口、声音怎么随距离变
//   Audio/Guns.cs    枪、炮、弓弩、火箭：哪种武器用哪套录音
//   Audio/Field.cs   其他事件；脚步、马蹄、发动机、旋翼、火、混战的持续声
//   Audio/Music.cs   鼓点、号角、呐喊、远处的炮声、风雨鸟
// 声速 340 米每秒：远处的炮先见烟，后听见响。越远越闷、回声越重
public sealed partial class AudioPart : IPart
{
    public static bool Offline;                                                  // 检查用：不开声卡，由调用的人自己叫 Mix.Block
    public Mixer Mix; public float Ms; Stage _s; Rnd _r = new(77); bool _on; float _now, _dt, _volT; Vector3 _eye, _rt; Unit[] _u = []; float[] _ear = []; int _n;   // _now 是真实时间（秒），用来限制频率；_ear 看不见的敌队离我方最近的人多远，看得见的是 0

    // ---- 给别的部件和界面用的接口 ----
    // 在 p 处放一声。g 音量，refd 多近以内不再变响（米），rate 快慢，var 每次的随机变化，t 推迟几秒，wet 回声多少，nd 不算声速延迟，un 是哪一队发出的（看不见的队只有离我方够近才听得到）
    public void Play(string k, Vector3 p, float g, float refd = 18, float rate = 1, float var = .14f, float t = 0, float wet = 1, float f = 16000, Bus bus = Bus.Sfx, bool pri = false, bool nd = false, int un = -1, float loud = 40)
    {
        if (!_on) return; float real = p.DistanceTo(_eye), d = real; if ((uint)un < (uint)_n && _ear[un] > 0) { if (_ear[un] > loud * g * refd) return; d = MathF.Max(d, _ear[un]); }
        float a = g * refd / (refd + d); if (a < .0032f) return; var c = Bank.Get(Bank.Id(k), (int)(R() * 64)); if (c == null) return;
        Mix.Push(new Cue { C = c, Delay = t + (nd ? 0 : real / 340), Gain = a, Pan = Pan(p, real), Lp = MathF.Max(320, f / (1 + d / 85)), Wet = MathF.Min(1.1f, .10f + d / 330) * wet, Rate = rate * (1 + (R() - .5f) * var), Bus = bus, Pri = pri });
    }
    // 持续的声音：每帧叫一次，不叫就慢慢停。key 自己定（别的部件用 1 到 9 亿之间），同一个 key 换了 k 会交叉过渡
    public void Loop(long key, string k, Vector3 p, float g, float rate = 1, float refd = 16, Bus bus = Bus.Sfx, int un = -1, float loud = 40)
    {
        if (!_on) return; float real = p.DistanceTo(_eye), d = real; if ((uint)un < (uint)_n && _ear[un] > 0) { if (_ear[un] > loud * g * refd) return; d = MathF.Max(d, _ear[un]); }
        float a = g * refd / (refd + d * 1.15f); if (a < .003f) return; var c = Bank.Get(Bank.Id(k), 0); if (c == null) return; Mix.Push(new Cue { C = c, Key = key, Gain = a, Pan = Pan(p, real), Lp = MathF.Max(300, 13000 / (1 + d / 80)), Wet = MathF.Min(.9f, .10f + d / 330), Rate = rate, Bus = bus });
    }
    // 界面用：不分远近左右
    public void Ui(string k, float g, float rate = 1, Bus bus = Bus.Sfx) { if (!_on || Bank.Get(Bank.Id(k), (int)(R() * 64)) is not { } c) return; Mix.Push(new Cue { C = c, Gain = g, Lp = 16000, Wet = .05f, Rate = rate, Bus = bus, Pri = true }); }

    float Pan(Vector3 p, float d) => Math.Clamp((p - _eye).Dot(_rt) / (d + 5), -.88f, .88f);
    float R() => _r.F(); float C() => _r.F() - .5f; float D(Vector3 p) => p.DistanceTo(_eye); float D(Vector3 p, int un) => MathF.Max(D(p), (uint)un < (uint)_n ? _ear[un] : 0); static float Cl(float x, float a, float b) => x < a ? a : x > b ? b : x;
    static long Key(char c, int i) => (long)c << 32 | (uint)i;
    Vector3 Ground(float x, float z, float h = 1) => new(x, _s.Ground.Y(x, z) + h, z); Vector3 At(int u, float h = 1.2f) { ref var a = ref _s.A.U[u]; ref var b = ref _s.B.U[u]; return Ground(a.X + (b.X - a.X) * _s.Al, a.Z + (b.Z - a.Z) * _s.Al, h); }

    public void Prepare(Stage s)
    {
        _s = s; _on = !s.Shot || Offline; if (!_on) return; Bank.Start(); Mix = new Mixer(); _u = s.Units; _n = _u.Length; _ear = new float[_n]; PrepGuns(); PrepField();   // 存图的时候不出声
    }
    public void Load(Stage s) { if (_on && !Offline) Mix.Open(s.Root); }
    public void Unload(Stage s) { if (_on && !Offline) Mix.Close(); _on = false; }

    public void Frame(Stage s)
    {
        if (!_on) return; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); _dt = s.Dt; _now += _dt; _eye = s.Eye; _rt = s.Cam.GlobalBasis.X; if (_now >= _volT) { _volT = _now + .25f; Volume(); Ears(); }
        foreach (var e in s.Events) On(e); Guns(); if (!s.Host.Paused) { Marks(); Loops(); Drums(); } Ambient(); Mix.Flush(true); Ms = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
    }
    // 界面把音量放在引擎的 Sfx、Music 两条总线上（总音量在 Master，引擎自己会乘）
    void Volume() { float V(string n) { int i = AudioServer.GetBusIndex(n); return i < 0 ? 1 : AudioServer.IsBusMute(i) ? 0 : Mathf.DbToLinear(AudioServer.GetBusVolumeDb(i)); } float a = V("Sfx"), m = V("Music"); Mix.Vol[(int)Bus.Sfx] = a; Mix.Vol[(int)Bus.Vox] = .85f * a; Mix.Vol[(int)Bus.Amb] = a; Mix.Vol[(int)Bus.Mus] = .8f * m; }
    // 看不见的敌队：我方离它最近的编队有多远。它的声音不会比那里听到的更响，不管镜头飞到哪里
    void Ears()
    {
        var U = _s.B.U; for (int i = 0; i < _n; i++) { if (U[i].State is UState.Gone or UState.Wait || _s.Shown(i)) { _ear[i] = 0; continue; } float b = 1e9f; for (int j = 0; j < _n; j++) if (U[j].N > 0 && U[j].State is UState.Ok or UState.Rout && Mine(j)) { float x = U[j].X - U[i].X, z = U[j].Z - U[i].Z; b = MathF.Min(b, x * x + z * z); } _ear[i] = MathF.Max(1, MathF.Sqrt(b)); }
    }
    bool Mine(int u) { var F = _s.Setup.Factions; int f = _u[u].Fac; return f == _s.Me || F[f].Team >= 0 && F[f].Team == F[_s.Me].Team; }
}
