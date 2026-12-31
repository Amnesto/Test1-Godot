using System;
using Godot;

namespace Era.View;

// 有远近左右的声音，不认识部队和船：海战用它，以后别的场面也可以。公式和陆战的 AudioPart 一样；那边另有一份，因为还要管看不见的队该多响。
// 每帧：Open 过以后先 Begin(镜头)，再 Play、Loop 若干次，最后 End；Open 给空就不开声卡，检查时自己叫 Mix.Block
public sealed class Ear
{
    public readonly Mixer Mix = new(); Vector3 _eye, _rt; Rnd _r = new(9); bool _on; float _volT; public float Sound = 340;
    public void Open(Node root) { Bank.Start(); if (root != null) Mix.Open(root); _on = true; } public void Close() { if (!_on) return; _on = false; Mix.Close(); }
    public void Begin(Camera3D cam, float dt) { _eye = cam.GlobalPosition; _rt = cam.GlobalBasis.X; if ((_volT -= dt) <= 0) { _volT = .25f; float a = V("Sfx"), m = V("Music"); Mix.Vol[(int)Bus.Sfx] = a; Mix.Vol[(int)Bus.Vox] = .85f * a; Mix.Vol[(int)Bus.Amb] = a; Mix.Vol[(int)Bus.Mus] = .8f * m; } }
    static float V(string n) { int i = AudioServer.GetBusIndex(n); return i < 0 ? 1 : AudioServer.IsBusMute(i) ? 0 : Mathf.DbToLinear(AudioServer.GetBusVolumeDb(i)); }
    float Pan(Vector3 p, float d) => Math.Clamp((p - _eye).Dot(_rt) / (d + 5), -.88f, .88f);

    // g 音量，refd 多近以内不再变响（米），rate 快慢，var 每次的随机变化，t 再推迟几秒，wet 回声，f 音色上限；nd 不算声速延迟；slow 倍速：声音传过来的时间按画面时间缩短
    public void Play(string k, Vector3 p, float g, float refd = 18, float rate = 1, float var = .14f, float t = 0, float wet = 1, float f = 16000, Bus bus = Bus.Sfx, bool pri = false, bool nd = false, float slow = 1)
    {
        if (!_on) return; float d = p.DistanceTo(_eye), a = g * refd / (refd + d); if (a < .0032f) return; var c = Bank.Get(Bank.Id(k), (int)(_r.F() * 64)); if (c == null) return;
        Mix.Push(new Cue { C = c, Delay = t + (nd ? 0 : d / Sound / slow), Gain = a, Pan = Pan(p, d), Lp = MathF.Max(320, f / (1 + d / 85)), Wet = MathF.Min(1.1f, .10f + d / 330) * wet, Rate = rate * (1 + (_r.F() - .5f) * var), Bus = bus, Pri = pri });
    }
    // 持续的声音：每帧叫一次，不叫就慢慢停。key 自己定，不能是 0；f 音色上限
    public void Loop(long key, string k, Vector3 p, float g, float rate = 1, float refd = 16, Bus bus = Bus.Sfx, float f = 13000)
    {
        if (!_on) return; float d = p.DistanceTo(_eye), a = g * refd / (refd + d * 1.15f); if (a < .003f) return; var c = Bank.Get(Bank.Id(k), 0); if (c == null) return; Mix.Push(new Cue { C = c, Key = key, Gain = a, Pan = Pan(p, d), Lp = MathF.Max(300, f / (1 + d / 80)), Wet = MathF.Min(.9f, .10f + d / 330), Rate = rate, Bus = bus });
    }
    public void Ui(string k, float g, float rate = 1, Bus bus = Bus.Sfx) { if (!_on || Bank.Get(Bank.Id(k), (int)(_r.F() * 64)) is not { } c) return; Mix.Push(new Cue { C = c, Gain = g, Lp = 16000, Wet = .05f, Rate = rate, Bus = bus, Pri = true }); }
    public void End() { if (_on) Mix.Flush(true); }
}
