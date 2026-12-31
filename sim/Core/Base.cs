using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace Era.Sim;

// 全局常数。长度米，时间秒，质量千克，角度弧度；x 东 z 南 y 上；朝向 dir 的前方是 (sin dir, cos dir)
public static class C
{
    public const float DT = .05f; public const int HZ = 20; public const float Grav = 9.80665f, Half = 600, Edge = 588, PI = MathF.PI, TAU = MathF.Tau;
}

public static class M0 // 小工具
{
    public static float Wrap(float a) { a %= C.TAU; if (a > C.PI) a -= C.TAU; else if (a <= -C.PI) a += C.TAU; return a; }
    public static float Mix(float a, float b, float t) => a + (b - a) * t;
    public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    public static float Ss(float a, float b, float x) { float t = Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    public static float Hyp(float x, float z) => MathF.Sqrt(x * x + z * z);
    public static float To(float a, float b, float d) { float e = Wrap(b - a); return a + Math.Clamp(e, -d, d); } // 把角度 a 往 b 转，最多转 d
    public static float P20(float p10) => 1 - MathF.Sqrt(MathF.Max(0, 1 - p10));                               // 网页版每 0.1 秒的几率换成每 0.05 秒
}

// 抽签用途。同一刻同一个人的不同用途互不相关
public enum Use : ushort { Misc, Aim, Fire, Reload, Hit, Wound, Blast, Frag, Melee, Block, Move, Morale, Rout, Cover, Think, Ruin, Burn, Crew, Drive, Fly, Missile, Spawn, Ai, Fall, Jam, Stun, Trample, House, Setup, View,
    // 海战。只许在末尾加：数值进了种子
    SeaAim, SeaShot, SeaHit, SeaHarm, SeaFlood, SeaBurn, SeaMag, SeaCrew, SeaBoard, SeaMorale, SeaLook, SeaSonar, SeaTorp, SeaMine, SeaCharge, SeaSmoke, SeaWind, SeaMove, SeaRam, SeaMast, SeaPlane, SeaDeck, SeaFlak, SeaMsl, SeaJam, SeaMind, SeaChief, SeaSetup, SeaFuse, SeaMisc
}

// 按 (种子, 刻, 编号, 用途) 算出来的随机数流：和线程、先后顺序都无关，同一个种子必然重演同一场仗
public struct Rand
{
    ulong _s;
    public Rand(uint seed, int tick, int id, Use use, int n = 0) { _s = Mix(Mix(seed * 0x9E3779B97F4A7C15ul + (uint)tick) ^ ((ulong)(uint)id << 24) ^ ((ulong)use << 8) ^ ((ulong)(uint)n << 40)); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] static ulong Mix(ulong z) { z += 0x9E3779B97F4A7C15ul; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ul; z = (z ^ (z >> 27)) * 0x94D049BB133111EBul; return z ^ (z >> 31); }
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public ulong U() => Mix(_s += 0x9E3779B97F4A7C15ul);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public float F() => (U() >> 40) * (1f / 16777216);       // [0,1)
    public float Tri() => F() + F() - 1;                                                                        // 三角分布 −1..1，标准差 .408
    public float Gauss() { float a = MathF.Sqrt(-2 * MathF.Log(1 - F())); return a * MathF.Cos(C.TAU * F()); }
    public int I(int n) => (int)(F() * n);
    public float R(float a, float b) => a + (b - a) * F();
    public bool P(float p) => F() < p;
}

// data 目录在哪：环境变量 ERA_DATA，否则从程序目录往上找
public static class Paths
{
    static string _d; public static string Data { get => _d ??= Find(); set => _d = value; }
    static string Find() { var e = Environment.GetEnvironmentVariable("ERA_DATA"); if (!string.IsNullOrEmpty(e)) return e; foreach (var s in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }) for (var d = new DirectoryInfo(s); d != null; d = d.Parent) { var p = Path.Combine(d.FullName, "data"); if (File.Exists(Path.Combine(p, "db", "game.json"))) return p; } throw new DirectoryNotFoundException("找不到 data 目录，请设环境变量 ERA_DATA"); }
    public static string Phys => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Data)), "phys"); // 物理数据表跟着代码走，每个工作目录一份，校准时互不影响
    public static string Map(int n) => Path.Combine(Data, "land", $"m{n:d3}.land");
}
