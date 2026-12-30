using System;
using System.Threading;

namespace Era.View;

// 把 0..n 切成小块分给线程池和主线程一起做，做完才返回。每帧要用好几次，所以不像 Parallel.For 那样产生垃圾
sealed class Gang
{
    sealed class Hand(Gang g) : IThreadPoolWorkItem { public void Execute() { Interlocked.Increment(ref g._busy); if (Volatile.Read(ref g._open) == 1) g.Work(); Interlocked.Decrement(ref g._busy); } }
    readonly Hand[] _h; Action<int, int> _f; int _n, _grain, _next, _open, _busy; Exception _err;
    public Gang(int hands) { _h = new Hand[hands]; for (int i = 0; i < hands; i++) _h[i] = new Hand(this); }

    void Work() { try { while (true) { int a = Interlocked.Add(ref _next, _grain) - _grain; if (a >= _n) return; _f(a, Math.Min(_n, a + _grain)); } } catch (Exception e) { _err = e; Volatile.Write(ref _next, _n); } }

    // 晚到的帮手发现已经收工就直接回去，所以不用等线程池腾出手来
    public void Run(int n, int grain, Action<int, int> f)
    {
        if (n <= 0) return; _f = f; _n = n; _grain = grain; Volatile.Write(ref _next, 0); int want = Math.Min(_h.Length, (n - 1) / grain); if (want > 0) { Interlocked.Exchange(ref _open, 1); for (int i = 0; i < want; i++) ThreadPool.UnsafeQueueUserWorkItem(_h[i], false); }
        Work(); Interlocked.Exchange(ref _open, 0); var s = new SpinWait(); while (Volatile.Read(ref _busy) > 0) s.SpinOnce(-1); if (_err != null) { var e = _err; _err = null; throw new Exception("画士兵的线程出错", e); }
    }
}
