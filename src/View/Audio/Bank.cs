using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace Era.View;

public sealed class Wave { public string Key; public int Sr; public short[] D; public bool Loop; public float Sec => (float)D.Length / Sr; }

// 全部声音的波形。第一次启动时多线程算出来（几秒，不挡开场），以十六位波形存进 user://snd.bin，以后直接读；全程序共用一份
public static class Bank
{
    const int Ver = 4; static Task _job; static int _left; static readonly Dictionary<string, int> _ix = []; static readonly Wave[][] _c;
    public static bool Ready => _job is { IsCompleted: true }; public static float Ms; public static bool Cached; public static int Left => _left; public static string File => ProjectSettings.GlobalizePath("user://snd.bin");
    static Bank() { var L = Syn.List; _c = new Wave[L.Length][]; for (int i = 0; i < L.Length; i++) { _ix[L[i].Key] = i; _c[i] = new Wave[L[i].N]; } }

    public static int Id(string key) => _ix.GetValueOrDefault(key, -1);
    public static string Name(int id) => Syn.List[id].Key;
    // 拿这个名字的某一份；还没算好返回空。n 任意数，用来挑份
    public static Wave Get(int id, int n) { if (id < 0) return null; var a = _c[id]; n = (n & 0x7fffffff) % a.Length; for (int i = 0; i < a.Length; i++) { var c = Volatile.Read(ref a[(n + i) % a.Length]); if (c != null) return c; } return null; }
    public static IEnumerable<Wave> All => _c.SelectMany(a => a).Where(c => c != null);
    public static Task Start() { lock (_ix) return _job ??= Begin(File); }
    static Task Begin(string file) => Task.Run(() =>
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); if (Read(file)) { Cached = true; Ms = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; return; }
        var L = Syn.List; var J = new List<(int i, int n)>(); int m = L.Max(l => l.N); for (int n = 0; n < m; n++) for (int i = 0; i < L.Length; i++) if (n < L[i].N) J.Add((i, n)); _left = J.Count; int next = -1;
        void Work() { for (; ; ) { int k = Interlocked.Increment(ref next); if (k >= J.Count) return; var (i, n) = J[k]; Volatile.Write(ref _c[i][n], Make(i, n)); Interlocked.Decrement(ref _left); } }
        var T = new Thread[Math.Clamp(System.Environment.ProcessorCount - 4, 2, 12)]; for (int i = 0; i < T.Length; i++) { T[i] = new Thread(Work, 1 << 20) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "合成声音" }; T[i].Start(); } foreach (var t in T) t.Join(); Ms = (float)System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; Write(file);
    });
    public static Wave Make(int i, int n) { var l = Syn.List[i]; var d = l.F(new Syn((uint)(i * 131 + n * 7919 + 17))); if (l.Loop) { int m = Math.Min(l.Sr / 50, d.Length / 4); float e = d[0] - d[^1]; for (int k = 1; k <= m; k++) { float q = (float)k / m; d[d.Length - 1 - m + k] += e * q * q * (3 - 2 * q); } }   // 头尾对不上的一点差，摊在最后 20 毫秒里，循环时才没有咔哒声
        var s = new short[d.Length]; for (int k = 0; k < d.Length; k++) s[k] = (short)Math.Clamp(MathF.Round(d[k] * 32767), -32768, 32767); return new Wave { Key = l.Key, Sr = l.Sr, D = s, Loop = l.Loop }; }

    // 文件：版本、签名（清单变了就作废）、每段长度、全部样本
    static int Sign() { var h = 17; foreach (var l in Syn.List) { foreach (char c in l.Key) h = h * 31 + c; h = h * 31 + l.Sr + l.N; } return h; }
    static bool Read(string f)
    {
        if (!System.IO.File.Exists(f)) return false; var b = System.IO.File.ReadAllBytes(f); if (b.Length < 12 || BitConverter.ToInt32(b, 0) != Ver || BitConverter.ToInt32(b, 4) != Sign()) return false; int n = BitConverter.ToInt32(b, 8), p = 12 + n * 4, q = 12; long need = p; for (int i = 0; i < n; i++) need += BitConverter.ToInt32(b, 12 + i * 4) * 2L; if (need != b.Length) return false;
        for (int i = 0; i < Syn.List.Length; i++) for (int k = 0; k < Syn.List[i].N; k++, q += 4) { int len = BitConverter.ToInt32(b, q); var d = new short[len]; MemoryMarshal.Cast<byte, short>(b.AsSpan(p, len * 2)).CopyTo(d); p += len * 2; Volatile.Write(ref _c[i][k], new Wave { Key = Syn.List[i].Key, Sr = Syn.List[i].Sr, D = d, Loop = Syn.List[i].Loop }); }
        return true;
    }
    static void Write(string f)
    {
        var a = _c.SelectMany(q => q).ToArray(); string tmp = f + "." + System.Environment.ProcessId; using (var w = new BinaryWriter(System.IO.File.Create(tmp))) { w.Write(Ver); w.Write(Sign()); w.Write(a.Length); foreach (var c in a) w.Write(c.D.Length); foreach (var c in a) w.Write(MemoryMarshal.AsBytes(c.D.AsSpan())); }
        try { System.IO.File.Move(tmp, f, true); } catch (IOException e) { GD.Print("声音缓存没有写成，下次启动再算：" + e.Message); System.IO.File.Delete(tmp); }   // 同时开着两个游戏时可能正被另一个读着
    }

    // 存成普通的 wav，检查用
    public static void Wav(string f, ReadOnlySpan<float> d, int sr, int ch)
    {
        using var w = new BinaryWriter(System.IO.File.Create(f)); int n = d.Length * 2; w.Write("RIFF"u8); w.Write(36 + n); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(sr); w.Write(sr * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16); w.Write("data"u8); w.Write(n); var s = new short[d.Length]; for (int i = 0; i < s.Length; i++) s[i] = (short)Math.Clamp(MathF.Round(d[i] * 32767), -32768, 32767); w.Write(MemoryMarshal.AsBytes(s.AsSpan()));
    }
}
