using System.Numerics;

namespace Era.Sim;

// 发生了什么：画面、声音、界面只靠它知道。P 地点，V 速度或方向，A B 是编号，F 是大小
public enum EvT : byte
{
    None, Shot, Volley, Arrow, Gun, Launch, Throw, Impact, Ricochet, Splash, HitMan, HitShield, Clash, Fall, Boom, Airburst, Fire, FireOut,
    WallHit, PanelFall, RoofFall, Raze, Core, Ignite, Crater, WireCut, PillHit, HullHit, HullPen, HullDead, TrackOff, Cookoff, Bail, AirHit, AirDead, Bomb, Flare, Eject,
    Break, Rally, Charge, General, Msg, Chip, Capture, Over, Horn, Cheer, Scream, Neigh, Trumpet, Door, Kick, TreeFall, FortWall, WallCut, Goal, SideOut, Ladder,
    // ---- 海战，从 Broadside 到 SeaEnd 连续一段，字段含义见 docs/spec/naval/teams.md 第 5 节 ----
    Broadside, ShipHole, ShipHurt, MountOut, Flood, List, MastFall, SailTear, OarShear, RudderOut, EngineOut, Ram, Bump, Aground, Afloat, Grapple, Ungrapple, BoardGo, Taken, Strike, Scuttle, Breakup, Magazine, Sinking, Sunk, Withdrew,
    TorpGo, TorpHit, TorpDud, MineLay, MineBlow, ChargeGo, ChargeBlow, UnderBoom, Dive, Surface, Smoke, Ping, Contact, Lost,
    MslGo, MslHit, MslDead, MslMiss, Chaff, Jam, Lock, Ciws, CatShot, Trap, PlaneLost, Ditch, ManOver, Rescue, Signal, Planks, Split, DeckHit, SeaEnd
}
public enum PlankKind : byte { None, Shot, Blast, Cave, Smash }
public struct Ev
{
    public EvT T;
    public float Time;
    public Vector3 P, V;
    public int A, B, C;
    public float F, G;
    public string S;
    public byte Fac;
    // Planks：F、G 是整片裂损的长、高（米），C 是断肋数。敞口面积只算掉板的部分，弹束按一发报；0 沿用旧画法。
    // HullDead：C 是损失原因，G 为 1 起火、-1 未起火、0 未指定。
    // HullHit、HullPen：C 是车辆部位，G 是命中面。此处记录有效弹种，哑弹没有射流。
    public Contact2 HullKind;
    public PlankKind PlankKind;
    public float PlankArea;
}
// 约定：Shot A=编队 B=人 C=弹种 V=枪口方向；Gun A=编队 B=第几门 C=弹种；Boom F=当量千克 A=弹种；WallHit A=房屋 B=墙面 C=板号 F=破口半径 V=来向；Raze A=房屋；PanelFall A=房屋 B=墙面 C=板号；Msg S=文字 Fac=给谁看（255 都看）；HullHit A=编队 F=口径毫米
// Capture 只说据点：Fac=现在归谁 F=攻方还要守几秒（守方占着是 0）S=名字；Over A=赢家（−1 平局）S=为什么；Goal A=第几个目标（Battle.Goals）B=1 占下 2 争夺 3 争夺停了 4 开始占 Fac=谁 F=占到几成 G=守了几秒 S=名字；SideOut A=垮掉退出的阵营 B=名次（同队还有人在打是 0）F=剩几成 S=怎么回事
// Ladder：A=城墙的哪一段（房屋号）B=1 外侧 −1 里侧 F=沿墙的位置 G=什么时候架好 P=梯子脚
// 破坏类事件要够 LandState.Apply 照做：Crater P=中心 F=半径 G=深；WireCut P F=半径；WallHit A=房屋 B=墙面 C=板号 P=地点 F=洞半径 G=这块剩几成；PanelFall A B C；RoofFall A；Raze A V=倒的方向；Core A=房屋 B=0 外 1 内 C=列号 G=剩几成高；Ignite A=房屋（−1 时看 P）F=火势；FireOut A=房屋（车、飞机、地上的火一律填 −1，看 P；C=编队）；FortWall A=院子 B=边 C=板号 G=剩几成；PillHit A=碉堡 G=剩余；TreeFall A=树干号 V=方向
