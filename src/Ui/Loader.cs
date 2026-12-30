using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Ui;

// 在后台把一场仗准备好：建战场、摆部队、各画面部件读文件算数据；主线程每帧只上传一点，窗口不卡死
public sealed class Loader
{
    public readonly Match Q; public Stage Stage; public Battle Battle; public Exception Err; public bool Ready; volatile int _done; int _next; volatile string _what = "读取地图"; public static Action<Stage> Extra; readonly Task _t; readonly Stage _old; readonly Stopwatch _sw = Stopwatch.StartNew(); public long Build, Prep, Load; long _t1; bool _closed;
    public Loader(Main m, Match q) { Q = q; Stage = m.MakeStage(); Stage.Q.Level = Prefs.Quality; Stage.Q.Auto = false; if (Prefs.Far > 0) Stage.Q.Far = Prefs.Far; if (Prefs.Res > 0) Stage.Q.Scale = Prefs.Res; Stage.Me = (byte)Math.Max(0, q.Me); Stage.SeeAll = q.Me < 0; Stage.Shot = m.Args.ContainsKey("shot"); Extra?.Invoke(Stage); _t = Task.Run(Work); }
    // 换画质：同一场仗，画面重建。这时模拟必须停着
    public Loader(Main m, Match q, Stage old) { Q = q; _old = old; Battle = old.Host.Battle; Stage = m.MakeStage(); Stage.Q.Level = Prefs.Quality; Stage.Q.Auto = false; Stage.Q.Far = old.Q.Far; Stage.Q.Scale = old.Q.Scale; Stage.Me = old.Me; Stage.SeeAll = old.SeeAll; Stage.Shot = old.Shot; foreach (var i in old.Sel) Stage.Sel.Add(i); Extra?.Invoke(Stage); _t = Task.Run(Work); }
    void Work()
    {
        SimHost h; if (_old != null) { h = _old.Host; Stage.Open(h); Stage.Ground = _old.Ground; } else { Battle = Q.Make(); _done = 1; _what = "部队进场"; h = new SimHost(Battle) { Paused = true }; Stage.Open(h); foreach (var e in h.NewEvents) Stage.Ground.Apply(e); }
        Build = _sw.ElapsedMilliseconds; _done = 2; _what = "布置战场"; var sum = new int[1]; Parallel.ForEach(Stage.Parts, new ParallelOptions { MaxDegreeOfParallelism = 6 }, p => { p.Prepare(Stage); Interlocked.Increment(ref sum[0]); _done = 2 + sum[0]; }); Prep = _sw.ElapsedMilliseconds - Build;
    }
    public int Total => 2 + Stage.Parts.Count * 2; public float P => (float)(_done + _next) / Total; public string What => Err != null ? "出错了：" + Err.Message : _t.IsCompleted ? "送进显卡" : _what;
    // 主线程每帧调一次；ms 是这一帧最多花多久
    public void Step(double ms)
    {
        if (Ready || Err != null || !_t.IsCompleted) return; if (_t.IsFaulted) { Err = _t.Exception!.GetBaseException(); GD.PushError(_t.Exception.ToString()); return; } if (_t1 == 0) _t1 = _sw.ElapsedMilliseconds; var s = Stopwatch.StartNew();
        while (_next < Stage.Parts.Count) { Stage.Parts[_next].Load(Stage); _next++; if (s.Elapsed.TotalMilliseconds > ms) return; }
        Load = _sw.ElapsedMilliseconds - _t1; Ready = true;
    }
    // 不要了：已经上传的那几样要卸掉。返回 true 表示收拾完了
    public bool Drop() { if (_closed) return true; if (!_t.IsCompleted) return false; _closed = true; for (int i = _next - 1; i >= 0; i--) Stage.Parts[i].Unload(Stage); return true; }
}