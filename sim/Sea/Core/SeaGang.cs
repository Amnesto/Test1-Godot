using System;
using System.Threading;

namespace Era.Sim.Sea;

// 并行跑 n 件小活，不分配内存。海战 20 倍速时一秒要开一千多次并行段，Parallel.For 每次都要新建几百字节的东西，积起来会引来垃圾回收的卡顿。
// 主线程自己也干；取活用一个 64 位数：高 32 位是第几轮，低 32 位是下一件，所以上一轮迟到的帮手不会拿到这一轮的活
public sealed class SeaGang
{
    sealed class Hand : IThreadPoolWorkItem { public SeaGang G; public void Execute() => G.Work(); }
    readonly Hand[] _h; Action<int> _f; long _next, _lim; int _done, _step; uint _round; Exception _err;
    public readonly int Hands; public SeaGang(int hands = 0) { Hands = hands > 0 ? hands : Math.Clamp(Environment.ProcessorCount - 2, 1, 12); _h = new Hand[Hands - 1]; for (int i = 0; i < _h.Length; i++) _h[i] = new Hand { G = this }; }

    // step 一次拿几件：活越小越要多拿
    public void Run(int n, Action<int> f, int step = 1)
    {
        if (n <= 0) return; if (n <= step || Hands < 2) { for (int i = 0; i < n; i++) f(i); return; }
        _round++; _f = f; _step = step; _err = null; Volatile.Write(ref _done, 0); long e = (long)_round << 32; Interlocked.Exchange(ref _lim, e | (uint)n); Interlocked.Exchange(ref _next, e); int k = Math.Min(_h.Length, (n + step - 1) / step - 1); for (int i = 0; i < k; i++) ThreadPool.UnsafeQueueUserWorkItem(_h[i], false);
        Work(); var w = new SpinWait(); while (Volatile.Read(ref _done) < n) w.SpinOnce(-1); _f = null; if (_err != null) throw new Exception("并行段出错：" + _err.Message, _err);
    }
    void Work()
    {
        while (true)
        {
            int s = _step; long c = Interlocked.Add(ref _next, s) - s, l = Interlocked.Read(ref _lim); if (c >> 32 != l >> 32) return; int a = (int)c, n = (int)l; if (a >= n || a < 0) return; int b = Math.Min(n, a + s); var f = _f;
            try { for (int i = a; i < b; i++) f(i); } catch (Exception e) { _err ??= e; }
            Interlocked.Add(ref _done, b - a);
        }
    }
}
