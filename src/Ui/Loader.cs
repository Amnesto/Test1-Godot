using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Ui;

// 在后台把一场仗准备好：建战场、摆部队、各画面部件读文件算数据；主线程每帧只上传一点，窗口不卡死
public sealed class Loader : ILoad
{
    public readonly Match Q; public Stage Stage; public Battle Battle; public Exception Err; public bool Ready; volatile int _done; int _next; volatile string _what = "读取地图"; public static Action<Stage> Extra; readonly Task _t; volatile bool _stop; readonly Stage _old; readonly Stopwatch _sw = Stopwatch.StartNew(); public long Build, Prep, Load; long _t1; bool _closed;
    public Loader(Main m, Match q) { Q = q; Stage = m.MakeStage(); Stage.Q.Level = Prefs.Quality; Stage.Q.Auto = false; if (Prefs.Far > 0) Stage.Q.Far = Prefs.Far; if (Prefs.Res > 0) Stage.Q.Scale = Prefs.Res; Stage.Me = (byte)Math.Max(0, q.Me); Stage.SeeAll = q.Me < 0; Stage.Shot = m.Args.ContainsKey("shot"); Extra?.Invoke(Stage); _t = Task.Run(Work); }
    // 换画质：同一场仗，画面重建。这时模拟必须停着
    public Loader(Main m, Match q, Stage old) { Q = q; _old = old; Battle = old.Host.Battle; Stage = m.MakeStage(); Stage.Q.Level = Prefs.Quality; Stage.Q.Auto = false; Stage.Q.Far = old.Q.Far; Stage.Q.Scale = old.Q.Scale; Stage.Me = old.Me; Stage.SeeAll = old.SeeAll; Stage.Shot = old.Shot; foreach (var i in old.Sel) Stage.Sel.Add(i); Extra?.Invoke(Stage); _t = Task.Run(Work); }
    void Work()
    {
        SimHost h; if (_old != null) { h = _old.Host; Stage.Open(h, _old); } else { Battle = Q.Make(); _done = 1; _what = "部队进场"; h = new SimHost(Battle) { Paused = true }; Stage.Open(h); }
        if (_stop) return; Build = _sw.ElapsedMilliseconds; _done = 2; _what = "布置战场"; var sum = new int[1]; Parallel.ForEach(Stage.Parts, new ParallelOptions { MaxDegreeOfParallelism = 6 }, p => { if (_stop) return; p.Prepare(Stage); Interlocked.Increment(ref sum[0]); _done = 2 + sum[0]; }); Prep = _sw.ElapsedMilliseconds - Build;
    }
    public string Last; readonly List<(string n, double ms)> _up = []; public string Detail() => string.Join(" ", _up.Select(q => $"{q.n.Replace("Part", "")}:{q.ms:F0}")); // 每个部件在主线程上花了多久（毫秒）
    public int Total => 2 + Stage.Parts.Count * 2; public float P => (float)(_done + _next) / Total; public string What => Err != null ? "出错了：" + Err.Message : _t.IsCompleted ? "送进显卡" : _what;
    // 主线程每帧调一次；ms 是这一帧最多花多久
    public void Step(double ms)
    {
        if (Ready || Err != null || !_t.IsCompleted) return; if (_t.IsFaulted) { Err = _t.Exception!.GetBaseException(); GD.PushError(_t.Exception.ToString()); return; } if (_t1 == 0) _t1 = _sw.ElapsedMilliseconds; var s = Stopwatch.StartNew();
        while (_next < Stage.Parts.Count) { var p = Stage.Parts[_next]; Last = p.GetType().Name; long q = Stopwatch.GetTimestamp(); p.Load(Stage); _up.Add((Last, Stopwatch.GetElapsedTime(q).TotalMilliseconds)); _next++; if (s.Elapsed.TotalMilliseconds > ms) return; }
        Load = _sw.ElapsedMilliseconds - _t1; Ready = true;
    }
    // 不要了：已经上传的那几样要卸掉。返回 true 表示收拾完了
    // 读到一半不要了也要每个部件都收：它们在 Prepare 里已经占了模型、开了网格。后台看到 _stop 就不再读下一样
    public bool Drop()
    {
        _stop = true; if (_closed) return true; if (!_t.IsCompleted) return false; if (_old == null && Stage.Host is { } h) { h.Paused = true; if (!h.Idle) return false; } _closed = true;
        for (int i = Stage.Parts.Count - 1; i >= 0; i--) try { Stage.Parts[i].Unload(Stage); } catch (Exception e) { GD.PushError(Stage.Parts[i].GetType().Name + " 没收拾干净：" + e); } return true;
    }
    // 关门时用：等到收完为止
    public void Kill() { while (!Drop()) { RenderingServer.ForceSync(); Thread.Sleep(2); } }
}