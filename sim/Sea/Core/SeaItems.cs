using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 只加不删的一段。并行段里各船写自己的那份，收拢以后清空；数组只会长大，稳下来就不再分配
public sealed class Lot<T> where T : struct
{
    public T[] A; public int N; public Lot(int cap = 16) => A = new T[cap];
    public ref T Add() { if (N == A.Length) Array.Resize(ref A, N * 2); return ref A[N++]; }
    public void Add(in T v) => Add() = v;
    public ref T this[int i] { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => ref A[i]; }
    public Span<T> Span => A.AsSpan(0, N); public void Clear() => N = 0;
}

public interface IItem { int Id { get; set; } bool Gone { get; } }
// 天上水里飞着跑着的东西各一池。编号递增、从不复用；清掉没了的以后先后不变，所以按编号从小到大排好，画面拿前后两份快照对编号就能插值。
// 加和清都只能在逐个做的那几段；并行段里只许改自己那一格
public sealed class Pool<T> where T : struct, IItem
{
    public T[] A; public int N, Next = 1; public Pool(int cap) => A = new T[cap];
    public ref T Add(in T v) { if (N == A.Length) Array.Resize(ref A, N * 2); ref var q = ref A[N++]; q = v; q.Id = Next++; return ref q; }
    public ref T this[int i] { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => ref A[i]; }
    public Span<T> Span => A.AsSpan(0, N);
    public int Find(int id) { int a = 0, b = N - 1; while (a <= b) { int m = (a + b) >> 1, v = A[m].Id; if (v == id) return m; if (v < id) a = m + 1; else b = m - 1; } return -1; }   // 没有了返回 −1
    public void Sweep() { int m = 0; for (int i = 0; i < N; i++) if (!A[i].Gone) { if (m != i) A[m] = A[i]; m++; } if (m < N) Array.Clear(A, m, N - m); N = m; }
}

// 每一方一格的定长小数组，放在结构体里不分配内存
[InlineArray(SeaC.MaxFac)] public struct PerFac<T> { T _0; }

public enum PoolK : byte { Shot, Torp, Msl, Plane, Mine, Charge, Cloud, Raft }

// 下面这些都是 partial，缺字段的在自己目录里加；快照整件照抄，加的字段画面自然看得到。Auto 是给编译器看的：结构体的字段写在几个文件里时没有先后
// 一发炮弹、弩矢、火罐，或者一束小弹丸。N > 1 是一束：一条轨迹，落点按 Spread（弧度，一个标准差）散开，算期望再抽样
[StructLayout(LayoutKind.Auto)] public partial struct SeaShot : IItem
{
    public int Id { get; set; } public bool Gone => Dead; public bool Dead, Dud, Wet;             // Wet 已经入水
    public Vector3 P, V, P0; public short Ammo, Mount; public byte Fac; public Weap Arm; public int Ship, Tgt, Plane; public float Wait, Fuse, T, Spread; public int N; // Ship 谁打的（−1 飞机），Plane 哪架飞机打的（−1 不是）；Mount 那条船的第几座；Wait 这一步里推迟几秒才出膛；Fuse>0 剩几秒炸；T 飞了多久；P0 出膛的地方（画面和战报算距离）
}
[StructLayout(LayoutKind.Auto)] public partial struct Torp : IItem
{
    public int Id { get; set; } public bool Gone => Dead; public bool Dead, Armed, Homing, Lock, Wake; public Vector3 P, V; public short Def; public byte Fac, Seen; public int Ship, Tgt; public float Run, Depth, Dir, Want, Speed, T; public int N; // Run 跑了多远；Seen 哪些队发现了它；Wake 看得见气泡
}
[StructLayout(LayoutKind.Auto)] public partial struct Msl : IItem
{
    public Vector3 Aim; public short Mount;                                                         // Aim 现在正往哪一点飞（提前点、中段转弯点、箔条假目标，世界坐标）；Mount 从那条船的第几座发射的，没了以后凭它还制导通道（−1 飞机打的）
    public int Id { get; set; } public bool Gone => Dead; public bool Dead, Sam, Seek, Fooled, Dud; public byte Stage, Fac, Seen; public Vector3 P, V; public short Def; public int Ship, Plane, Tgt, TgtMsl, TgtPlane; public float T, Fuel, Dir, Hp; // Stage 0 助推 1 巡航 2 末段；Seek 导引头开机；Tgt 船号，TgtMsl、TgtPlane 是另外两池里的编号（没有就是 −1）
}
public enum PlaneS : byte { Deck, Taxi, Climb, Cruise, Attack, Away, Home, Circle, Land, Fall, Dip } // Dip 直升机吊放声呐
// P V Dir Pitch Bank 永远是世界坐标，停在甲板上也是（母舰一动就要跟着算）。DeckP DeckDir 是船坐标，只在 S 是 Deck、Taxi 时有意义：画面照它摆在 S.At[Home] 上，不拿 P 插值，不然船一摇飞机就在甲板上滑
[StructLayout(LayoutKind.Auto)] public partial struct Craft : IItem
{
    public Vector3 To, DeckP; public float DeckDir; public short Spot;                              // To 正在去的航点、巡逻圈的圆心（世界坐标）；Spot 占着甲板第几个停机位（−1 没有）
    public int Id { get; set; } public bool Gone => Dead; public bool Dead, Heli, Lead, Smoke; public PlaneS S; public byte Fac, Seen, Role, Hurt; public short Def, Wing; public Vector3 P, V; public float Dir, Pitch, Bank, Fuel, Hp, T; public int Home, Ship, Foe, Ammo, Load; // Role 0 战斗 1 俯冲 2 鱼雷 3 反潜；Home 母舰；Ship 目标船；Foe 目标飞机编号；Load 还带着几件弹
}
[StructLayout(LayoutKind.Auto)] public partial struct Mine : IItem { public int Id { get; set; } public bool Gone => Dead; public bool Dead; public Vector3 P; public short Def; public byte Fac, Seen; public int Ship; public float T; }
[StructLayout(LayoutKind.Auto)] public partial struct Charge : IItem { public int Id { get; set; } public bool Gone => Dead; public bool Dead, Wet, Contact; public Vector3 P, V; public short Def; public byte Fac; public int Ship; public float Set, T; } // 深弹、刺猬弹、反潜火箭；Set 定深米；Contact 碰上才炸
[StructLayout(LayoutKind.Auto)] public partial struct Cloud : IItem { public int Id { get; set; } public bool Gone => T >= Life; public Vector3 P, V; public float R, H, Den, T, Life; public byte Fac, K; public int Ship; } // 遮挡视线的一团：K 0 烟幕 1 炮烟 2 船火的黑烟 3 箔条（只挡雷达）；R 半径 H 高 Den 浓度 0..1
[StructLayout(LayoutKind.Auto)] public partial struct Raft : IItem { public int Id { get; set; } public bool Gone => Men <= 0; public Vector3 P, V; public int Ship, Men, By; public float T, Dir; public byte Fac, K; } // 落水的人、救生艇：K 0 水里的人 1 救生艇 2 漂着的大块残骸（Men 记 1）；Ship 从哪条船上来；By 正被哪条船捞
// 两条船钩在一起：Pa Pb 钩住的地方（各自的船坐标）、钩了多久、还拉得住几成、这一步各过去几个人。
// OnA 是 A 的人还有几个在 B 的甲板上，OnB 反过来：谁家的人从哪条船来只有这里说得清。钩子断了（Dead）人还在对面的，这一条留到两个数都归零再删
[StructLayout(LayoutKind.Auto)] public partial struct Link { public int A, B; public Vector3 Pa, Pb; public float T, Hold; public int GoA, GoB, OnA, OnB; public bool Corvus, Dead; }
public struct Touch { public int A, B; public Vector3 P, N; public float V, Deep; public bool Bow; }   // 这一步碰上了：地点、从 A 指向 B 的法线、相对速度、压进去多深、是不是 A 的船头顶上去的

// 对一条船造成的一件伤害。谁都不许直接改别人的船：往自己的 Out 里放一条，这一步末尾按船收拢，每条船一次结算完。先打中先算的便宜就没有了
public enum HarmK : byte
{
    Hole,       // 破口：Y 高在哪，A 面积（平方米），水线下的灌水
    Blast,      // 在 Comp 舱里炸了：A 千克 TNT
    Frag,       // 破片、木片扫过 Comp：A 等效杀伤力（焦），B 几块
    Mount,      // 打在 Idx 这座炮上：A 穿进去的能量（焦），B 爆炸千克
    Engine, Rudder, Magazine, Command,  // 打进要害：A 能量，B 千克
    Mast,       // Idx 桅：A 能量
    Sail,       // Idx 桅的帆：A 撕掉几成
    Oars,       // A 左舷（+）右舷（−）断几成，写在 A 里带符号
    Heat,       // 点火：A 千瓦秒；Comp −1 是露天
    Men,        // 直接杀伤：A 几个人，Idx 是 Post（−1 不挑）
    Water,      // 水下爆炸：A 千克，B 离船壳几米，C 装药在龙骨下多深（负的在侧面）
    Shock,      // 撞上来的动量：A 千焦，V 方向
    Part,       // 上层建筑零件 Idx：A 能量，B 千克
    Break       // 龙骨断在 A（船长的比例 −1..1）
}
[StructLayout(LayoutKind.Auto)] public partial struct Harm { public HarmK K; public Weap Arm; public byte Fac; public short Comp, Idx, Ammo; public int Ship, By, ByPlane; public float A, B, C, Time; public Vector3 P, V; } // Ship 挨打的；By 打人的船（−1 没有）；P 船坐标里的地点；V 船坐标里的方向；Time 这一步里第几秒。Arm = Fire 只给已经着起来的火：火罐、火船点着的那一下写打过来的兵器，“多久没人打伤过人”（B.LastHarm）靠它分
