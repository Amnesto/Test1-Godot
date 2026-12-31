using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Era.Sim.Sea;

// 海战资料的样子。全是载入以后不再变的东西，哪个线程都能读。数从 data/sea/db.json（船型、国家，网页版导出）和 phys/sea/*.json（真实资料，每个数带出处或标“估”）来。
// 键是网页版的键，不改名；同名两义的字段在这里已经拆开（docs/spec/naval/data.md 3.8）
// 全是 partial：哪一组缺字段，就在自己目录里写 partial 加上，不用等人改这里。结构体要一起写 [StructLayout(LayoutKind.Auto)]，不然编译有警告

public sealed partial class SteelDef { public string Key, Name, Src; public int Id; public float S = 1, OakA, OakB; public bool Wood, Face; }   // S 同样厚度抵得上几成轧制均质装甲；Wood 是木料，用庞赛莱公式，阻力系数是 OakA OakB（0 用 Terminal.Oak，取用一律走 SeaDb.WoodOf）；Face 表面硬化（被帽弹才有效果）
[StructLayout(LayoutKind.Auto)] public partial struct Plate { public byte Place; public short Steel; public float Mm, Z0, Z1, Y0, Y1; public float Back; }                 // Place 见 ArmourAt；Z 船长方向从哪到哪（米，船头为正）；Y 离水线高；Back 背后垫的木头（毫米）
public static class ArmourAt { public const byte Side = 0, Upper = 1, Deck = 2, Bulk = 3, Turret = 4, TurretTop = 5, Barbette = 6, Conning = 7, Bottom = 8, Steering = 9, Shield = 10; }

// 火炮和弩炮一门的本事。弹的物理量在 Shells 里
public sealed partial class SeaGun
{
    public string Key, Name, Src; public int Id; public float Cal, Len, Mass;                      // 口径毫米、身管长米、炮重千克
    public short[] Shells = []; public float Reload = 60, V0Err = .004f, Disp = .001f, ElMax = .35f, ElMin = -.09f, Turn = .1f, Elev = .1f; // 弹种编号；生力时装一发几秒；初速散布（比例）；炮自己的散布（弧度）；仰俯角；转多快、抬多快（弧度每秒）
    public int Burst = 1, Crew = 4, Rounds = 100; public float Rpm; public bool Rifled, Quick, Old, Auto; public Role Roles = Role.Ship; public string Look;   // Burst 一次扣几发；Rpm 自动炮每分钟几发（>0 时按弹束算）；Old 火药以前的器械；Look 画面用哪种炮
}
public sealed partial class TorpDef { public string Key, Name, Src; public int Id; public float W, Dia, V, Run, V2, Run2, Depth = 3, Reli = .9f, Turn = .1f; public bool Wake, Homing, Wire; public float Seek; public byte Fuze; public Role Roles = Role.Ship; } // W 千克 TNT；V 快档米每秒、跑 Run 米；V2 Run2 慢档；Fuze 1 碰炸 2 磁性 3 都有；Seek 自导听多远
public sealed partial class MineDef { public string Key, Name, Src; public int Id; public float W, Depth = 3, Reach = 1.5f, Reli = .85f; public byte Fuze; }                             // Fuze 1 触角 2 磁性 3 音响
public sealed partial class ChargeDef { public string Key, Name, Src; public int Id; public float W, Sink = 3, Range, Min, Gap = 1, Reload, MaxDepth = 200; public int Salvo = 1; public bool Contact; public string Torp; }  // Range 抛多远；Min 最近能抛多近（刺猬弹、火箭深弹）；Salvo 一次几枚，Gap 同一次里相隔几秒，Reload 两次之间几秒；Torp 反潜火箭助飞的是鱼雷
public sealed partial class SeaMsl
{
    public string Key, Name, Src; public int Id; public float V, Range, Min, W, Mass, Rcs = .1f, Thrust, Burn, Turn = 10, Cruise, End, Seek, Cone = .6f, Reli = .9f, Decoy = .3f, Hp = 1, Gap = 5, FloorY, CeilY = 20000, Pk = .6f; // 巡航高、末段高；导引头看多远、张角；可靠率；多容易上当；打飞机的高度范围；Pk 近炸杀伤的底数（几何算完再乘）
    public short Ammo = -1;                                                                         // 战斗部撞上船以后按哪种弹算穿甲（弹种编号，同 SeaGun.Shells）；防空导弹没有
    public byte Guide; public bool Surf, Watch, Sam, Pop; public string Look;                      // Guide 0 主动雷达 1 半主动 2 红外 3 指令 4 反辐射 5 惯导；Surf 潜艇要浮起来打；Watch 要一直照着；Pop 末段跃起
}
public sealed partial class PlaneDef
{
    public string Key, Name, Src; public int Id; public float V, VMax, VStall, Climb, Ceil, Turn, Fuel, Mass, Hp = 1, Span, DeckLength, ParkedSpan, Rcs = 5, Bomb, Radar, DipSonar; public int Crew = 1; public bool Heli, Jet, Night, Float; // 米每秒；续航秒；能带多少千克炸弹；机载雷达看多远（0 没有）
    public short BombAmmo = -1; public int Bombs = 1;                                               // 炸弹按哪种弹算（弹种编号）；一次带几枚
    public byte Roles; public string Gun, Torp, Asm, Aam, Look; public int NAsm, NAam; public float Rearm = 1800;      // Roles 按位：1 战斗 2 俯冲或攻击 4 鱼雷 8 反潜 16 侦察校射
}
public enum SenseK : byte { Eye, Optic, Radar, FireRadar, Esm, Listen, Sonar, Dip }              // 眼睛、测距仪和指挥仪、搜索雷达、火控雷达、电子侦察、听音、主动声呐、吊放
public sealed partial class SensorDef { public string Key, Name, Src; public int Id; public SenseK K; public float Range, Err = .02f, Bear = .01f, Period = 1, MinSize; public bool Night, Air, Sea; } // Range 对标准目标（驱逐舰）；Err 测距误差（比例）；Bear 方位误差（弧度）；多久扫一圈

// 一国海军在一个年代的人的因素。和年代有关的能力都归到这里或者船的 ShipKit 里，不许有“全场的年代”
// 载入以后 phys/sea/people.json 里写了的按字段名盖上来（SeaDb.People），所以要加一个人的因素：用它的那一组在自己目录里写 partial class Navy 加字段，people.json 写同名的键，规则里读 s.K.N.字段
public sealed partial class Navy
{
    public string Nat, Era, Name, Flag, Cry = "roar"; public int I;
    public float AimErr = 1, OpenFire = 1, Crowd = 1;                                              // 三个倍数，乘在 ShipKit 同名的字段上（MakeKit 乘好，规则只读 ShipKit 的）
    public float Skill = .65f, Will = 1.6f, Heart = 1, Reload = 1, Tire = 1.6f, Rig = .2f, Burn = 1, Fist = 0, Board = .2f, Ram = .1f, RamSkill = .5f, Gap = 70, Shy, Range = 1, Small = 1, Asw = 1, Sonar = 1, Pilot = 1, Flak = 1, Repair = 1, Ecm = 1, MslOk = 1, TorpGo = 1, TorpOk = .9f, Homing, Shell = 1; public bool Stun, Reloads; // sk will wl re/mre ft rig fs bd brd rm rs gap shy rf ms(枪弓) as so pi fx rp el ms(导弹) tq hm hx；Reloads 日本的备雷
}

// 一条船的年代参数：从船型、国家、年代在开局时算好，跟着船走。没有某种设备就是 0 或空，不许用默认值顶替
public sealed partial class ShipKit
{
    public string Era; public int EraI; public Navy N; public float Skill = 1;                     // Skill 难度和老练程度
    public float RangeErr = .12f, Spot = .3f, Lead = .3f, Night = .3f;                             // 测距误差（比例）；看水柱校射的本事；估目标航向航速的本事；夜里还剩几成
    public float CommR = 4000, CommT = 60; public bool Radio, Link, Director, Computer;            // 旗语看得见多远；报一条敌情要几秒；无线电；数据链；指挥仪；火控计算机
    public float AimErr = .02f, OpenFire = 1250, Crowd = 420;                                      // 人和瞄具的瞄准误差（弧度，一个标准差；炮自己的散布在 SeaGun.Disp）；自由开火时最远多远开炮（米，还要和炮的射程取小）；这么近以内的敌舰算围住了自己（米）
    public float TorpReload;                                                                       // 鱼雷管打空以后重装几秒；0 是海上不能重装
    public float Pump = 20, FireMen = 1, EffRange = 400, CloseIn = 260;                            // 每小时抽多少吨；救火；舰长觉得打得准的距离；“近了再打”的距离
    public bool Grapples = true, Scuttles;                                                         // 会不会靠帮；没有还手能力时自沉而不是降旗
    public SensorDef[] Sensors = []; public float Ecm, SonarK, AaK = 1;                            // 本舰干扰；声呐；防空火控
}

// 船型上写的一条炮位（原始写法，镜像和多座还没展开）。展开成单座在 HullDef.Mounts
public sealed partial class MountSpec { public string Style, Gun, Gun2; public int N = 1; public (float z, float x)[] At = []; public float Dir, Arc = 1.2f, Y, R, Rest, PortY, Base; public bool Mirror = true, Both; public Role Roles = Role.Ship; } // Dir 船头 0、左舷 +90 度（已换成弧度）；Y 炮耳离水；PortY 炮门离水
[StructLayout(LayoutKind.Auto)] public partial struct BatSpec { public int N; public float Lb; public byte Deck; public bool Carr; public string Gun; }        // 舷侧齐射炮：每舷几门、弹重磅、第几层、卡隆
[StructLayout(LayoutKind.Auto)] public partial struct Store { public string Key; public int Mounts, Rounds, Salvo, Channels; }   // 导弹、火箭、近防、深弹：几座、共几枚、一次几枚；Channels 防空导弹同时照得住几个目标（网页版 sam 的第四个数），和 Salvo 不是一回事
[StructLayout(LayoutKind.Auto)] public partial struct AirGroup { public string Plane; public int N; public byte Role; }

public sealed partial class ShipType
{
    public string Key, Name, Text, Src; public int Id; public string[] Eras = [], Nats = [], Names = []; public JsonElement Raw;   // Raw 整条导出的记录，画面字段（lay hu rig pl …）从这里取
    public Prop Prop; public Hull0 Hull; public Fam Fam; public float L, B, Dr, Fb, Disp, Cost; public int Pack = 1, Crew, Marines, Rowers; // Disp 真实满载排水量（吨）；Marines 能打仗的兵；Rowers 桨手
    public float Kt, KtOar, KtSub, MastTop, BoardH, Cover = 1, BowFrac = .3f, RowerK = .4f, RamK, Noise = 1, Deep; public int Screws = 1, Decks; public float[] Oars = [];   // Kt 机器或满帆的真实最高航速（节）；MastTop 主桅顶离水；BoardH 接舷高度；Cover 多少人露在外面；BowFrac 兵里用弓弩的；Deep 潜艇最深；Oars 每列每舷几支桨
    public bool Sub, Nuke, Carrier, Small, Dd, Fixed, FireShip, Corvus, High, WoodSkin, Bulk, OwnOnly, LocalOnly, Scenario; // Fixed 不会动不会沉（岸炮，这一期不用）；Bulk 有水密隔壁；OwnOnly 自动配兵不选；LocalOnly 只在湖上图出现；Scenario 只给剧本用（特拉法加的 s136 这些）：没有国家，也可以没有造价
    public Plate[] Armour = []; public MountSpec[] Mounts = []; public BatSpec[] Bats = []; public Store[] Ssm = [], Sam = [], Ciw = [], Asw = []; public AirGroup[] Air = [];
    public string Torp, Mine, Charge; public int Tubes, Torps, Mines, Charges, Chaff; public float TorpReload, Aa, Ecm, SonarK = 1; public string[] Sensors = [];
    public string Path => System.IO.Path.Combine(Paths.Data, "sea", "ship", Key + ".prc");
}

// 一张海图的说明。高度场由 SeaMap 按 (说明, 半径) 算
public sealed partial class LandPatch { public byte K; public float B, D, X, Z, R, Q = 1, A, N = 260, L = 900, BigL, BigA, H = 60, W = 900, Cliff, Ridge = 1500, Slope = 26, Top; public (float p, float w, float k)[] Bumps = []; } // K 0 海岸 1 岛 2 浅滩；字段照 ai_scen.md 5.3
public sealed partial class SeaMapDef
{
    public string Key, Name, Tip, Bio = "eu"; public int I, Year; public string[] Eras = []; public string[] Nats = [], Who = [], Pos = [], Flags = []; public string No0 = "", No1 = "";
    public float Axis, WindFrom, WindKt, SwellH = 1, SwellL = 80, SwellFrom, Hour = 12, Vis = 0, Base = 60, Sep = 1; public Sky Sky = Sky.Clear; public bool Ocean, Lake; public LandPatch[] Land = []; public JsonElement Raw; // 方位都是罗盘度；Vis 一律是这种天气白天能看多远（米，0 按天气取）：网页版的夜战图写的是当晚能看多远，导出时要换算成白天的，不然夜里的折扣会打两次；Raw 里有镇子、炮台
}
