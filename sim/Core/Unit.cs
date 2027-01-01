using System;
using System.Collections.Generic;
using System.Numerics;

namespace Era.Sim;

public enum Cls : byte { Inf, Cav, Art, Gen, Veh, Air }
public enum BigK : byte { No, Elephant, Chariot }
public enum Form : byte { Line, Column, Square, Skirm, Garrison, Battery, Loose }   // Loose：近现代小队，没有队形
public enum UState : byte { Ok, Rout, Gone, Wait }
public enum Ord : byte { Hold, Move, Attack, Bomb, Garrison, Form, Halt, Stance, Floor, Call, Cap, Load, Unload, Pick, Land, Lift, Home }

// 命令。人和电脑指挥官下的命令一样，见 docs/spec/ai_ui.md 第 2 节
public struct Order
{
    public Ord T; public float X, Z, Dir, R; public bool HasDir, Run, Charge, Face, Rev; public int Files, Target, House, Fort, V; public Form Form;  // Target 编队号；V 是姿态、楼层、车辆号等
    public static Order Of(Ord t) => new() { T = t, Target = -1, House = -1, Fort = -1, R = 9 };
    public static Order Move(float x, float z, bool run = false) { var o = Of(Ord.Move); o.X = x; o.Z = z; o.Run = run; return o; }
    public static Order Attack(int id, bool charge = false, bool run = false) { var o = Of(Ord.Attack); o.Target = id; o.Charge = charge; o.Run = run; return o; }
}

// 士气为什么掉：界面用
public enum Why : byte { Cas, Gun, Melee, Tram, Flank, Rear, Charge, Square, Cav, Out, Rout, Gen, Fire, He, Ele, Mad, Guard, Pru, Ammo, Sup, Tank, N }

public readonly record struct Contact(Unit E, float D, bool L);                    // 看见或知道的敌队：中心距离；现在看得见吗

// 兵器开火、近战出手、扔东西：各队在自己的 Out 里排队，再按队号合并，所以能多线程
public sealed class Out
{
    public readonly List<Shot> Shots = []; public readonly List<Blow> Blows = []; public readonly List<Boom> Booms = []; public readonly List<HeatSrc> Heats = []; public readonly List<Ev> Evs = [];
    public void Clear() { Shots.Clear(); Blows.Clear(); Booms.Clear(); Heats.Clear(); Evs.Clear(); }
}

// 一门有架子的炮、机枪、迫击炮
public sealed class GunPiece
{
    public float X, Y, Z, Px, Py, Pz, Dir, Pdir, Pitch, Tm, T0 = -99, Roll, Odo; public int Crew, Burst; public bool Moving, Set, Limbered, Dead; public string Model; public float HookT, TrailV; public object Team; public bool Light; public float LimX, LimZ, LimDir; public uint Nags; public Hand6 Hand; // Hand 见下。Roll 退回的距离；Odo 轮子转过的路；Team 由牵引模块使用；Light 一两个人就能抬走的，不挡路。Lim 前车轴（汽车是后轴）在哪、朝哪；Nags 按位：哪几匹马还活着，最高位是汽车，0 没有车队
}

// 这门炮的第 0 到 5 号活各归谁干：0 炮手 1 副炮手 2 以后是帮手，记的是兵的编号加一，0 没有人（1914 年以后的炮才写）。抬着走的家伙由 0、1 两个人抬
[System.Runtime.CompilerServices.InlineArray(6)] public struct Hand6 { int _a; }

public sealed partial class Unit
{
    public int Id; public byte Fac; public string Kind; public Kind K; public Cls Cls; public BigK Big; public bool Horse, Pike, Spear, HorseArcher; public Era Era; public string Name;
    public int O, N0, N;                                                            // 第一个兵、开战人数、现在人数
    public float X, Z, Dir, Px, Pz, Hw = 1, Hd = 1;                                  // 中心、正面、上一刻、半宽、半深
    public Form Form; public int Files, Ranks; public UState State; public Order Order = Sim.Order.Of(Ord.Hold); public bool Run, Charge, Will = true, Volley;
    // 士气、疲劳、压制：两套规则都有
    public float Morale, MoraleMax, MoraleTrend, Fat, Ammo, Dis, Engaged, Recent, Speed, Still = 9, Seen = 9, Hid, LastHit = -99, ShotT = -99, RoutT, Rallied; public readonly float[] Ledger = new float[(int)Why.N];
    public float Sup, Shock, Cover; public bool Low, Pinned, Danger, Spent;          // 压制 0..100；重火力震荡 0..120（网页版 hs）；在掩体里的比例
    public Unit Tgt; public float TgtD; public bool CanFire, Edge; public float Want = float.NaN;
    public bool GenNear, GenDead; public readonly List<Contact> Near = []; public uint SeenBy;   // SeenBy：哪些阵营现在看得见它，按位
    public GunPiece[] Guns; public VehRec Veh; public AirRec Air; public int RideIn = -1; public List<int> Riders;     // 坐在哪个编队的车里；车上坐着哪些编队
    public Brain Brain; public readonly Out Out = new(); public float Cost = 1; public int Tag, Kills; public bool Extra;   // Tag：剧本用；Kills 放倒了几个敌人（界面和战报用）
    public bool Here => State != UState.Gone && State != UState.Wait && (N > 0 || Cls == Cls.Air);
    public bool Fights => State == UState.Ok && N > 0;
    public float Loss => N0 > 0 ? 1 - (float)N / N0 : 0;
    public void Dm(Why w, float v) { Morale -= v; Ledger[(int)w] += v; }
    // 队列坐标 (a 向左, b 向前) → 地图
    public void Spot(float a, float b, out float x, out float z) { float c = MathF.Cos(Dir), s = MathF.Sin(Dir); x = X + c * a + s * b; z = Z - s * a + c * b; }
}

// 一支队伍的脑子。只写自己编队和自己士兵的状态；要伤人只能往 U.Out 里放东西
public abstract class Brain
{
    public readonly Battle B; public readonly Unit U; protected Brain(Battle b, Unit u) { B = b; U = u; }
    public abstract void Deploy();                                                  // 开战前按 U.X,Z,Dir,Form 摆好每个兵
    public abstract bool Cmd(in Order o);                                           // 下命令，不能执行返回 false
    public abstract void Think();                                                   // 串行，按队号：命令、寻路、选目标、士气、溃散
    public virtual void Men() { }                                                   // 并行：每个兵走位、姿势。写 M.X/Z/Dir/V（碰撞由 Bodies 统一处理），读别人只读 P 开头的上一刻
    public virtual void Act() { }                                                   // 并行：装填、瞄准、开火、出手，结果放进 U.Out
    public virtual void OnLoss(in Loss l) { }                                       // 自己人倒下之后（已经从 N 里扣掉）
    public virtual void OnHurt(int man, Outcome o, Cause c) { }                      // 受伤、被打晕
    public virtual void OnPress(float v, bool heavy, float fromX, float fromZ, int byUnit) { } // 子弹擦过、炮弹落在旁边：压制
    public virtual void OnBreakFriend(Unit f) { }                                   // 旁边的友军溃了
    public virtual void OnGeneralDead(Unit g) { }
}

public readonly record struct Loss(int Man, Cause By, int ByMan, int ByUnit, byte ByFac, float FromX, float FromZ, Zone Zone, bool Dead); // ByFac 255：环境

public sealed class Faction
{
    public byte I; public int Team; public string Name, Nation; public Era Era; public bool Human; public float Hue; public float HomeX, HomeZ, HomeDir; // HomeDir 从自家边缘朝向战场中心
    public readonly List<Unit> Units = []; public Commander Cmd; public float Str = 1, Str0; public int Kills, Lost; public bool Out; public float R, G, B;
}

// 电脑指挥官
public abstract class Commander { public readonly Battle B; public readonly Faction F; public float Skill = 1; protected Commander(Battle b, Faction f) { B = b; F = f; } public virtual void Deploy() { } public abstract void Step(); } // 每秒一次

// 载具和飞机：公共部分是画面和别的模块要用的；内部状态由各自模块用 partial 补充
public sealed partial class VehRec
{
    public string Key; public float X, Y, Z, Px, Py, Pz, Dir, Pdir, Pitch, Roll, Ppitch, Proll, Sp, Hw, Hl, Hh, Mass, OdoL, OdoR; public bool Dead, Burning, Immobile, Open; public float FireT = -1, DeadT = -1, Mob = 1, Hp = 1; public byte TrackL, TrackR; // 0 好 1 伤 2 断
    public readonly float[] Tur = new float[8], TurP = new float[8], El = new float[8], ShotT = [-99, -99, -99, -99, -99, -99, -99, -99]; // 第 i 件武器：方位、上一刻方位、仰角、上次开火
    public readonly List<(Vector3 p, Vector3 n, float r)> Holes = [];                // 车体坐标里的弹孔
}
public sealed partial class AirRec
{
    public string Key; public readonly List<Plane> Planes = [];
    public sealed partial class Plane { public float X, Y, Z, Px, Py, Pz, H, P, R, Ph, Pp, Pr, V, Rotor; public bool Dead, Burning, Gone, Gear; public uint Cut; public float ShotT = -99, DeadT = -1, Hp = 1; public int Bombs, Rockets; } // 航向、俯仰、滚转；Cut 按位：掉了哪些部件
}
