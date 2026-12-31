using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Era.Sim.Sea;

// 海战的步长、节拍和上限。物理常数仍在 C、Drag、Terminal。单位：米、秒、千克、焦、弧度；船的排水量和进水用吨。界面上才换成节、链
public static class SeaC
{
    public const float DT = .1f; public const int HZ = 10;
    public const int MaxFac = 8, MaxShips = 200, PerFac = 56, Groups = 24;                        // 一方最多几条船、几组；全场最多几条
    // 隔几步轮到一次。按船号错开：(步 + 船号) % 几 == 0，见 SeaBattle.Due
    public const int LookEvery = 10, CaptainEvery = 20, ChiefEvery = 100, JudgeEvery = 10, CurveEvery = 50;
    public const float Knot = .5144444f, Lb = .45359237f, Water = 1.025f, Limit = 7200;          // 节→米每秒；磅→千克；一立方米海水几吨；默认时限
    public static readonly float[] Speeds = [1, 5, 10, 20, 30]; public const float Speed0 = 10;  // 倍速档
    public static readonly float[] Limits = [4800, 7200, 10800];
    public const int AmmoBase = 4096;                                                            // 海战弹种的编号从这里起；小于它的是陆战弹药表里的（弓箭、弩、火枪直接用）
}

public static class SeaM // 海上常用的几何
{
    // 看得见的海平线：两边各站多高（米）。光线和雷达波都会往下弯一点，雷达弯得更多
    public static float Horizon(float h1, float h2, bool radar = false) => (radar ? 4120 : 3570) * (MathF.Sqrt(MathF.Max(0, h1)) + MathF.Sqrt(MathF.Max(0, h2)));
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static float Dist(float ax, float az, float bx, float bz) { float x = bx - ax, z = bz - az; return MathF.Sqrt(x * x + z * z); }
    public static float Head(float ax, float az, float bx, float bz) => MathF.Atan2(bx - ax, bz - az);  // 从 a 看 b 的朝向
    public static float Compass(float deg) => C.PI - deg * C.PI / 180;                           // 罗盘方位（度，北 0 东 90）→ 朝向
    public static float ToCompass(float dir) { float d = 180 - dir * 180 / C.PI; return (d % 360 + 360) % 360; }
}

public enum Prop : byte { Oar, OarSail, Sail, Steam, Turbine, Diesel, Nuclear }                   // 推进
public enum Hull0 : byte { Reed, Wood, Composite, Iron, Steel, Stone }                            // 船壳是什么做的；Stone 留给岸炮
public enum Fam : byte { Line, Wood, Iron, Junk, Japan, Galley, Ancient, Long, Cog, Tower, Fang, Reed, Canoe, Raft }   // 外形大类，画面和造型用；规则只许看材料和零件
public enum MountK : byte { Port, Casemate, Pivot, Turret, Open, Ballista, Rail, Tube, Vls, Sam, Ciws, Charge, Hedgehog, AaGun, Rocket }  // 炮座样式：Port 炮门；Rail 反舰导弹架；Tube 鱼雷管；Charge 深弹架和抛射炮
[Flags] public enum Role : byte { No = 0, Ship = 1, Air = 2, Sub = 4, Msl = 8, Men = 16 }           // 能打什么
public enum SState : byte { Ok, Struck, Prize, Sinking, Sunk, Fled, Scuttled }                     // 在打；降旗；归了别人还能再被夺回；正在沉；没了；脱离；自沉
public enum Fate : byte { None, Flood, Capsize, Break, Magazine, Fire, Scuttle, Ram, Rock }       // 怎么没的
public enum Weap : byte { None, Gun, Ballista, Arrow, Small, Ram, Board, Torp, Mine, Charge, Bomb, Missile, Aa, Fire, Magazine, Sea, Self } // 是什么造成的，战报按它分
public enum Post : byte { Guns, Marines, Sail, Oars, Engine, Helm, Magazine, Repair, Air, Command, Count }  // 船上的人在哪干活
