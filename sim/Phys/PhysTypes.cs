using System.Numerics;

namespace Era.Sim;

// 全年代共用的物理数据类型，见 docs/spec/physics.md。这里不许出现年代
public enum DragShape : byte { Sphere, G1, G7, Const }
public enum Contact2 : byte { Point, Edge, Blunt, Ball, Shot, Rod, Jet, Fragment }       // 怎么碰到护甲：尖、刃、钝、铅丸、实心弹、长杆、射流、破片
public enum Zone : byte { Head, Neck, Thorax, Abdomen, Arms, Legs }
public enum Outcome : byte { None, Stunned, Wounded, Disabled, Dead }                     // Disabled 和 Dead 都算倒下
public enum Guide : byte { None, Mclos, Saclos, Laser, Fire, Ir, Cmd, Fpv }

public sealed class AmmoDef
{
    public string Key, Name; public int Id; public float M, DRef, F, V0; public DragShape Shape; public Contact2 Kind; public float Dc, Q, P0, Vc, TBreak = 99, AFlesh, Cut = 1;
    public short Burst = -1; public byte Fuze; public float Thrust, BurnT; public Guide Guide;       // Fuze：0 没有 1 碰炸 2 延期 3 定时 4 近炸
    public bool Sticks, Smoke, Tracer; public float Sup; public string Look;                          // 扎在身上和地上；黑火药；曳光；一发给附近敌人多少压制；画面用什么模型

    // 以下只有舰炮填，0 是“照旧”：Nx 斜角指数（缺省按 Kind）；CosMin 斜角封底（缺省 .17）；Graze 掠角小于几度时会从薄甲板上擦开；FuzeT 延期秒；FuzeMm 多厚的板才触发引信；Dive 入水以后还能直着走的成色（0 一碰水就翻）
    public float Nx, CosMin, Graze, FuzeT, FuzeMm, Dive;

    // 哑弹保留原来的质量和弹道。车、飞机也会读弹药的装药量，所以给它们同一份无装药的副本。
    internal AmmoDef Inert()
    {
        var a = (AmmoDef)MemberwiseClone(); a.Burst = -1; a.Fuze = 0;
        if (a.Kind == Contact2.Jet) { a.Kind = Contact2.Shot; a.P0 = 0; } // 破甲弹没炸就只有弹体，不产生射流
        return a;
    }
}
public sealed class BurstDef { public string Key; public int Id; public float W, NFrag, FragEff, BallN, BallM, Cone, Fire; public byte Set; }   // W 是 TNT 当量千克；Set 0 钢 1 铸铁 2 大口径炮弹的大块钢片
public sealed class MeleeDef { public string Key; public int Id; public Contact2 Kind; public float Reach, ReachMin, E, EMax, FMax, Dc, Q, Cut, Cycle; public bool Charge, FullReach; }
public sealed class ArmourSet { public string Key; public int Id; public readonly float[] P = new float[6], E = new float[6], B = new float[6], F = new float[6], Cover = new float[6], CoverRear = new float[6], DE = new float[6]; public float Pad, Kg; } // 每个部位的等效软钢毫米：对尖、刃、丸、破片
public sealed class ShieldDef { public string Key; public int Id; public float W, H, P, E, B, Kg, Cover; }
// 一个兵（连同坐骑）的身体：人甲、马甲、盾、体重、尺寸
public sealed class BodyDef { public string Key; public int Id; public Mount Mount; public ArmourSet Man, Beast; public ShieldDef Shield; public float Mass = 80, Scale = 1, Height = 1.72f, R = .265f; }

// 手持或者架设的投射武器：物理量在 Ammo；其余是人的因素，可以按兵种微调
public sealed class WeaponDef
{
    public string Key, Name; public int Id; public AmmoDef Ammo; public float Range, Cycle, Reload, Pa, Sa, Su = .13f, Sm, Er, Noise, WalkF; public int MagN = 1, Per = 1, Per0; public float Rpm, Slow = 1; public bool High, Auto; public float MuzzleY = 1.4f, MuzzleF = .6f; public string Clip, Sound;
    // Pa 真正瞄准的比例；Sa 瞄准的误差弧度；Su 没瞄准的散布；Sm 枪本身的散布；Er 估距误差（比例）；WalkF 走着打的精度；Per 一次扣扳机几发；机枪另有 Rpm 每分钟几发、Per0 网页版一次点射几发（对空仍按它算）、Slow 一次点射连停顿占的时间是网页版的几倍（战果、压制、耗弹都按时间折算）
}

public struct Shot { public Vector3 P, V; public short Ammo; public int Man, Un, Tgt; public byte Fac; public bool Dud; public float Fuse; public int SkipVeh, SkipBox; public byte In; public ushort Track; public float Sup; } // Man −1：车、炮；Tgt 瞄的编队；Fuse>0 定时；Dud 这一发哑火，任何引信都无效
public struct Blow { public int Man, Foe; public short Mel; public float VClose, Skill; public int FoeUnit; }                     // Foe −1 时打 FoeUnit 这辆车
public struct Boom { public Vector3 P, V; public short Burst; public int Man, Un, In; public byte Fac; public float Delay; }        // In 在哪间房里炸，−1 室外
public struct HeatSrc { public Vector3 P; public float R, Kw, Dur; public int Un; public byte Fac; public Vector3 Dir; public float Len; }

// 打在护甲上的东西，箭、枪弹、炮弹、破片、刀都化成它
public struct Threat { public Contact2 Kind; public float E, V, M, Dc, Q, P, CosT, TBreak, AFlesh, Cut; public AmmoDef Ammo; }

public struct HullHit { public int Un, Plane, Part; public float T; public Vector3 P, N; public float Cos; }  // T 线段比例；Part 由载具模块自己定
// 车辆、飞机这类带壳的目标。载具模块和飞机模块各实现一个，登记到 Battle.Hulls
public interface IHulls
{
    bool Ray(Vector3 a, Vector3 b, int skipUnit, out HullHit h);                               // 线段最先碰到哪辆
    void Hit(in HullHit h, ref Threat t, in Shot s, ref Rand r);                               // 打中：结算装甲、部件、乘员；穿过去就在 t 里留下剩余能量，否则 t.E=0
    void Blast(Vector3 p, float w, float nFrag, int byUnit, byte byFac, ref Rand r);            // 附近爆炸，w 千克 TNT
    void Burn(Vector3 p, float r, float kw, float dt, int byUnit, byte byFac, ref Rand rnd);   // 火焰
    float Effect(AmmoDef a, Unit target, float d, float bearing);                              // 这种弹在这个距离打它，一发打坏的机会 0..1
}
