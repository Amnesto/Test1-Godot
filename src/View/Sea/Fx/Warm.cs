using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;

namespace Era.View.Sea;

// 每帧要设的材质参数名。直接写字符串的话每帧都新建一个名字，攒多了要停下来收垃圾
static class Sn { public static readonly StringName Wind = "wind", Btime = "btime", Wp = "wp", Mid = "mid"; }

// 开场时在后台把特效和声音的方法先编译好。不然第一次开炮、第一条船沉的那一帧要现编译一大段，画面会顿十几毫秒
static class Warm
{
    public const MethodImplOptions FAST = MethodImplOptions.AggressiveOptimization;               // 每帧都跑的长循环：一次就编译成最快的，免得跑着跑着停下来换代码
    static readonly Lazy<Task> _job = new(() => Task.Run(() =>
    {
        const BindingFlags All = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; Type[] own = [typeof(SeaFx), typeof(Smog), typeof(Foam), typeof(Trails), typeof(SeaSound), typeof(Ear), typeof(Mixer), typeof(Lamps)];
        var all = own.Concat(own.SelectMany(t => t.GetNestedTypes(All))).Where(t => !t.ContainsGenericParameters).SelectMany(t => t.GetMethods(All)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters).ToArray();
        Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, m => RuntimeHelpers.PrepareMethod(m.MethodHandle));
    }));
    public static Task Go() => _job.Value;
}
