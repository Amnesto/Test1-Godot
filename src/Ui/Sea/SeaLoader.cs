using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Era.Sim.Sea;
using Era.View.Sea;
using Godot;

namespace Era.Ui.Sea;

// 在后台把一场海战准备好，主线程每帧只上传一点。做法同陆战的 Loader
public sealed class SeaLoader : ILoad
{
    public readonly SeaMatch Q; public readonly SeaStage Stage; public Exception Err; public bool Ready; readonly SeaStage _old; readonly Task _t; volatile bool _stop; bool _closed; volatile int _done; int _next; volatile string _what = "读取海图";
    // old 不空：同一场仗换画质，画面重建。这时模拟必须停着
    public SeaLoader(Main m, SeaMatch q, SeaStage old = null)
    {
        Q = q; _old = old; Stage = m.MakeSea(); var s = Stage; s.Q.Level = Prefs.Quality; s.Q.Auto = false; if (Prefs.Far > 0) s.Q.Far = Prefs.Far; if (Prefs.Res > 0) s.Q.Scale = Prefs.Res; s.Me = (byte)Math.Max(0, q.Me); s.SeeAll = old?.SeeAll ?? q.Me < 0; s.Shot = m.Args.ContainsKey("shot"); if (old != null) foreach (int i in old.Sel) s.Sel.Add(i); _t = Task.Run(Work);
    }
    void Work()
    {
        if (_old != null) Stage.Open(_old.Host, _old); else { var b = Q.Make(); _done = 1; _what = "舰队进场"; Stage.Open(new SeaHost(b) { Paused = true }); }
        if (_stop) return; _done = 2; _what = "布置海面"; int n = 0; Parallel.ForEach(Stage.Parts, new ParallelOptions { MaxDegreeOfParallelism = 6 }, p => { if (_stop) return; p.Prepare(Stage); _done = 2 + Interlocked.Increment(ref n); });
    }
    public float P => (float)(_done + _next) / (2 + Stage.Parts.Count * 2); public string What => Err != null ? "出错了：" + Err.Message : _t.IsCompleted ? "送进显卡" : _what;
    public void Step(double ms)
    {
        if (Ready || Err != null || !_t.IsCompleted) return; if (_t.IsFaulted) { Err = _t.Exception!.GetBaseException(); GD.PushError(_t.Exception.ToString()); return; }
        var s = Stopwatch.StartNew(); while (_next < Stage.Parts.Count) { Stage.Parts[_next++].Load(Stage); if (s.Elapsed.TotalMilliseconds > ms) return; } Ready = true;
    }
    public bool Drop()
    {
        _stop = true; if (_closed) return true; if (!_t.IsCompleted) return false; if (_old == null && Stage.Host is { } h) { h.Paused = true; if (!h.Idle) return false; } _closed = true;
        for (int i = Stage.Parts.Count - 1; i >= 0; i--) try { Stage.Parts[i].Unload(Stage); } catch (Exception e) { GD.PushError(Stage.Parts[i].GetType().Name + " 没收拾干净：" + e); } return true;
    }
    public void Kill() { while (!Drop()) { RenderingServer.ForceSync(); Thread.Sleep(2); } }
}
