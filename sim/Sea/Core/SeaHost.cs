using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Era.Sim.Sea;

// 在后台线程推进海战，给画面前后两份快照。做法和陆战的 SimHost 一样，多一条：算不过来时自己把倍速降下来，Actual 是真正跑到的倍速，界面要照它写
public sealed class SeaHost
{
    public readonly SeaBattle Battle; public SeaSnap A = new(), B = new(); SeaSnap _back = new(); Task _job; bool _told; float _acc, _load = 0; int _batch = 1; double _real, _sim; float _t0;
    public float Speed = SeaC.Speed0, Actual, Alpha, StepMs, WorstMs; public bool Paused; public bool Slow => !Paused && Actual > 0 && Actual < Speed * .93f;  // Slow：跟不上要的倍速
    readonly ConcurrentQueue<Action<SeaBattle>> _q = new(); readonly ConcurrentQueue<Action> _done = new(); public readonly List<Ev> NewEvents = [], Past = []; public Exception Fault;   // NewEvents 这一帧新到的；Past 接手以前就发生了的
    public SeaHost(SeaBattle b) { Battle = b; Actual = Speed; A.Take(b); Past.AddRange(A.Events); A.Events.Clear(); B.Take(b); _t0 = b.T; }
    public bool Idle => _job == null || _job.IsCompleted; public bool Quiet => Paused && Idle && _acc < _batch * SeaC.DT;
    public void Stop() { Paused = true; if (_job is { IsCompleted: false } j) try { j.Wait(); } catch (AggregateException e) { Console.Error.WriteLine("海战线程：" + e.GetBaseException()); } }
    public void Post(Action<SeaBattle> f) => _q.Enqueue(f);                                        // 在下一步开始之前执行
    public void Order(SeaOrder o) => _q.Enqueue(b => b.Order(o));
    public void Ask<T>(Func<SeaBattle, T> f, Action<T> then) => _q.Enqueue(b => { var r = f(b); _done.Enqueue(() => then(r)); }); // 问一句，答案在之后某一帧回到主线程
    void Drain() { while (_q.TryDequeue(out var f)) try { f(Battle); } catch (Exception e) { Console.Error.WriteLine(e); } }

    public void Frame(float dt)
    {
        NewEvents.Clear(); while (_done.TryDequeue(out var d)) d(); if (_job is { IsFaulted: true } j) { _job = null; _told = false; Paused = true; Fault = j.Exception.GetBaseException(); throw new Exception("海战线程出错", j.Exception); }
        if (_told && Idle) { _told = false; B.Orders(_back); }                                       // 停着下的命令办完了：这一份快照不换，只把命令抄给画面看
        // 一步要花 StepMs 毫秒，留两成余地，最多就能跑这么快；慢慢升、马上降
        float can = StepMs > .01f ? SeaC.DT * 800 / StepMs : 999, want = Math.Min(Speed, can); _load = _load <= 0 || want < _load || want >= Speed ? want : M0.Mix(_load, want, .05f); if (!Paused) { _acc += Math.Min(dt, .1f) * _load; _real += Math.Min(dt, .1f); }
        float span = _batch * SeaC.DT;
        if (_acc >= span && Idle)
        {
            if (_job != null) { (A, B, _back) = (B, _back, A); NewEvents.AddRange(B.Events); B.Events.Clear(); _acc = Math.Min(_acc - span, span); _sim += span; }
            _batch = Math.Max(1, (int)MathF.Round(_load / 6)); int n = _batch; _job = Task.Run(() => { long t = Stopwatch.GetTimestamp(); Drain(); double w = 0; for (int i = 0; i < n; i++) { long s = Stopwatch.GetTimestamp(); Battle.Step(); w = Math.Max(w, Stopwatch.GetElapsedTime(s).TotalMilliseconds); } _back.Events.Clear(); _back.Take(Battle); float ms = (float)Stopwatch.GetElapsedTime(t).TotalMilliseconds / n; StepMs = StepMs <= 0 ? ms : M0.Mix(StepMs, ms, .1f); WorstMs = (float)w; });
        }
        else if (Paused && Idle && !_q.IsEmpty) { _told = true; _job = Task.Run(() => { Drain(); Battle.Obey(); _back.Take(Battle); }); }
        if (_real >= .5) { Actual = (float)(_sim / _real); _real = _sim = 0; }
        Alpha = Math.Clamp(_acc / (_batch * SeaC.DT), 0, 1);
    }
}
